# Phase 3 — Authorization architecture

Status: **decision** (ADR-09) · Date: 2026-12-08 · Owner: platform · Slices: **S1…S10** (each slice registers its policies)

Inputs: `01-invariants-and-concurrency.md` (INV-02…INV-08, INV-50, INV-55, INV-62, INV-64, RACE-18), `01-domain-model-authentication.md` (roles), `01-domain-model-companies.md` (`CompanyMembership`), `02-api-contract.md` §2, `02-admin-operation-matrix.md`, `contracts/*.md` (per-route access column).

**Nothing here is implemented.** No policy, handler or attribute exists.

---

## 1. Authentication vs authorization

| | Authentication | Authorization |
|---|---|---|
| Question | *Who is calling?* | *May this caller do this to this row?* |
| Implemented by | ADR-04 (cookie session, `Session` row) | this document |
| Output | `CallerContext { UserId, Roles[], ActiveMode, CompanyId?, Permissions[] }` or anonymous | allow / deny, or "not found" |
| Failure | `401 UNAUTHORIZED` | `403 FORBIDDEN`, or `404 NOT_FOUND` when denying would leak existence |

Hard separation: authentication never decides permissions; authorization never re-reads credentials. The `CallerContext` is built once per request by the authentication middleware and immutable afterwards — a handler cannot "become" another user, and a permission check cannot be satisfied by a token claim alone if the database disagrees (RACE-18 re-check).

---

## 2. Three layers of authorization

| Layer | Enforces | Example | Where |
|---|---|---|---|
| **1. Route/role** | coarse capability | only a vendor member may call `/vendor/*` | endpoint metadata + `AuthorizationBehavior` |
| **2. Resource/ownership** | this caller may act on *this* row | this vendor order belongs to the caller's company | policy handler / repository scope |
| **3. Domain** | the state makes it legal | a `Completed` order cannot be cancelled | aggregate guard (also a `409`) |

Layer 3 is not authorization in the security sense but it is the same decision chain: a caller who passes 1 and 2 can still be refused by the aggregate. The distinction matters for status codes: layer 1/2 → `401`/`403`/`404`; layer 3 → `409`.

---

## 3. Roles, capabilities and the `staff` gap

Phase 1's `Role.Code` catalogue is `Customer`, `BusinessBuyer`, `Vendor`, `Admin`, `SuperAdmin`, `ServiceProvider`. Phase 2's contract names seven actors, adding `staff`.

**Decision (ADR-09):** the contract's `staff` actor is a **capability subset of `Admin`**, not a new Phase 1 role. Phase 1 has no `Staff` role row, so the distinction must be made explicit in one of two ways:

- **(a) Add a `Staff` row to the existing `Role` catalogue** — a data insert, no schema change, reuses `UserRole` assignment. **Recommended.**
- **(b) Keep `Admin` and add an explicit boolean flag** — a boolean that duplicates a role, and a second place where "who is staff" lives.

The permission catalogue (§6) is then identical for both, and only the granted set differs. Recorded as amendment **A-9** and an open question for S1 (handoff §5). No Phase 1 document is edited in Phase 3.

What Phase 3 fixes is the **contract-level rule**, because the API contract already promises it:

| Actor | Read | Write | Money | PII |
|---|---|---|---|---|
| `staff` | admin read subsets (tickets, conversations, orders masked, companies) | support actions only (assign/resolve ticket, reply) | none | masked email, no phone, no documents |
| `admin` | all admin reads | catalog/company/product/promotion decisions, settlements draft | read + draft | full email, documents |
| `superadmin` | all | destructive or irreversible: role changes, commission rules, plan pricing, reinstate/archive, settlement approve, force-cancel | full | full |

Recorded as an **open implementation question for S1** (handoff §5): either add a `Staff` role row (a `Role` insert, no schema change) or model staff as `Admin` + an explicit `IsStaff` flag. Recommended: add the `Staff` role row — it keeps the model honest and avoids a boolean that duplicates a role. No Phase 1 document is edited in Phase 3; the amendment is listed as A-9.

---

## 4. Company context — the single most important rule

```mermaid
flowchart TD
    A["Request to /vendor/offers"] --> B{"authenticated?"}
    B -->|no| B1["401 UNAUTHORIZED"]
    B -->|yes| C{"Vendor role + membership?"}
    C -->|no| C1["403 MEMBERSHIP_REQUIRED"]
    C -->|yes| D{"session company active and approved?"}
    D -->|"not approved / suspended"| D1["403 COMPANY_NOT_ACTIVE"]
    D -->|yes| E["CallerContext.CompanyId set from membership"]
    E --> F["query scoped: WHERE company_id = context.CompanyId"]
    F --> G{"row found?"}
    G -->|"yes (own)"| H["allow"]
    G -->|"no row (missing OR other company)"| I["404 NOT_FOUND — identical response"]
```

Rules, each traceable to an invariant:

1. **No client-supplied company id** in a command or query for vendor routes (INV-03). The value comes from `CallerContext`.
2. The context is set only by `POST /account/switch-role`, validated against an **active** `CompanyMembership` (INV-04: at most one active owner per company; one membership per user+company).
3. Queries scope by company **before** applying user filters (INV-07), so a filter cannot widen the set.
4. A row of another company returns **`404`**, never `403` (INV-02). The denial path and the not-exist path must be indistinguishable in status, body shape and timing (no "fast 404 vs slow 403" oracle).
5. A suspended or archived company fails **writes** with `403 COMPANY_NOT_ACTIVE`; reads of its own historical orders remain allowed.
6. An admin acting on a company uses `/admin/*`; an admin session never silently becomes a vendor membership.

---

## 5. Resource authorization matrix

Rows are modules; columns are the decision, not the HTTP status. `own` = caller's row only; `company` = scoped by membership; `all` = cross-tenant (audited); `—` = no access.

| Module / resource | anon | customer | business | vendor (member) | provider | staff | admin | superadmin |
|---|---|---|---|---|---|---|---|---|
| Public catalog (`/products`, `/brands`, `/categories`, `/search`) | R published | R | R | R | R | R | R all | R all |
| Offers / inventory (public view) | R active | R | R | R company | — | R | R all | R all |
| Vendor offers / inventory (`/vendor/*`) | — | — | — | **RW company** | — | — | R all | RW all |
| Cart, wishlist, addresses | — | **RW own** | **RW own** | RW own (as buyer) | — | — | — | — |
| Checkout / orders | — | **RW own** | **RW own** | R own (as buyer) | — | R masked | R all | RW force-cancel |
| Vendor orders (fulfilment) | — | — | — | **RW company** | — | R masked | R all | RW |
| Payments | — | R own | R own | R status own order | — | — | R all, confirm transfer | RW |
| Refunds | — | R own | R own | R company order | — | — | RW | RW |
| Settlements | — | — | — | **R company** | — | — | R + draft | **RW approve/pay** |
| Quotations (customer side) | — | **RW own** | **RW own** | — | — | R | R all | R all |
| Quotation offers (vendor side) | — | R own request's offers | R own | **RW own company's offers** | — | — | R all | R all |
| Installations | — | **RW own** | RW own | R own order's | **RW assigned** | R | RW assign | RW |
| Consultations | — | **RW own** | RW own | — | RW assigned | R | RW | RW |
| Returns | — | **RW own** | RW own | **RW company** | — | R | RW decide | RW |
| Reviews | R published | **RW own** | RW own | R + reply own company | — | R | RW hide | RW hide |
| Support tickets / conversations | — | **RW own** | RW own | RW own order thread | — | **RW assigned/all** | RW | RW |
| Notifications | — | RW own | RW own | RW own | RW own | RW own | RW own | RW own |
| Promotions (public) | R active | R | R | R own | — | R | RW approve | RW |
| Campaigns / subscriptions | — | — | — | **RW company (owner)** | — | — | R | RW |
| Audit logs | — | — | — | — | — | — | R scoped | **R all** |
| Users / roles | — | R self | R self | R self | R self | R masked | RW status | RW roles |
| Companies (admin) | — | — | — | R own | R own | R masked | RW review | RW suspend/archive |

Everyone can always read **their own** identity (`GET /auth/me`) and their own notifications; nothing else is implicitly granted.

---

## 6. Policies — how they are organized

```
SouqSmart.Application/Common/Authorization/
    CallerContext.cs              (UserId, Roles, ActiveMode, CompanyId, Permissions)
    Permissions.cs                (static string catalogue, no magic strings in handlers)
    [Command|Query]AuthorizationRequirement.cs   (declared per use case)
SouqSmart.Application/Features/<Context>/<Module>/Authorization/
    <Resource>AuthorizationHandler.cs            (ownership / company scope)
SouqSmart.API/Authorization/
    PolicyDefinitions.cs           (name → requirement mapping, registered once)
    CompanyContextMiddleware.cs    (resolves + validates membership, ADR-04 §7.2)
```

Rules:

1. **A permission string is declared once** (`Permissions.VendorOfferWrite`) and referenced by requirement + `GET /auth/me`. No string literals in handlers.
2. **Requirements are declared on the use case**, not sprinkled in the handler body, so `AuthorizationBehavior` can deny before any work happens and the OpenAPI document can be generated from the same metadata.
3. **Resource handlers fetch the row themselves** and return `NotFound` when the row exists but is not the caller's — the single place that implements the "404 not 403" rule.
4. **Ownership is a query scope first, a check second.** The preferred pattern is `WHERE user_id = @caller` in the query (so an unfiltered read is impossible); a post-fetch check is the fallback for aggregates that must be loaded to decide (e.g. an order whose ownership depends on a vendor sub-order).
5. **No `[Authorize(Roles = "...")]` string lists on controllers.** One policy name per route, defined centrally; otherwise a renamed role silently opens or closes an endpoint.
6. **Deny by default**: a use case with no declared requirement is rejected in development (`InvalidOperationException`) so a forgotten attribute cannot ship as "public". This is the single most valuable authorization test.

---

## 7. Admin and staff: audit requirements

Every `/admin/*` call — including reads — writes an `AuditLog` row with `actorId`, `action`, `entityType`, `entityId` (when applicable), filters used for lists, and `correlationId` (Phase 2 `contracts/admin.md`). Additional rules:

| Rule | Detail |
|---|---|
| Reviewer separation | the creator of a review request can never approve it (`CompanyApprovalReview.ReviewerId != submitterId`) |
| No self-escalation | a `superadmin` cannot remove the last active `superadmin`, nor change their own roles |
| Money actions | approval of settlement / commission rules / plan pricing is `superadmin` and captures before+after values |
| PII reads | `admin` sees full email and documents; `staff` sees masked email, no phone, no documents — enforced at projection level, not by post-filtering |
| Audit immutability | no route writes, edits or deletes `AuditLog`; retention is `TBD(OD-22)` |

---

## 8. Cross-company isolation — the tests that prove it

Authorization without tests is a claim. Per slice, minimum:

1. **Positive**: a member of company A reads/writes A's rows.
2. **Negative read**: a member of B reads A's row → `404`, body identical to a non-existent id.
3. **Negative write**: a member of B patches A's row → `404`, and the row is unchanged.
4. **Forged context**: a request carrying a `companyId`/`userId` field is rejected by validation (`400`), and a request carrying one in a header is ignored.
5. **Role removed mid-session**: membership revoked, next request → `403` (RACE-18).
6. **Suspended company**: write → `403 COMPANY_NOT_ACTIVE`, own historical read still `200`.
7. **Admin scope**: an `admin` cannot approve a settlement; `staff` cannot read documents.
8. **Anonymous**: every non-public route returns `401` (a matrix-driven test over the endpoint list, so a new endpoint cannot be accidentally public).

Test 8 is the one that scales: enumerate endpoints, assert the anonymous expectation per route from `contracts/*.md`, so the contract's Access column becomes executable.

---

## 9. Gaps and follow-ups

| ID | Gap | Owner |
|---|---|---|
| G-13 | `staff` has no role row in Phase 1; contract promises a narrower actor | S1 (amendment A-9) |
| G-12 | `Session` has no `ActiveCompanyId`; company context has nowhere durable to live | S1 (amendment A-6, ADR-04 §7.2) |
| G-14 | No `permissions` catalogue exists; `GET /auth/me` cannot return the Phase 2 field today | S1 |
| G-15 | No endpoint-metadata source for OpenAPI security + anonymous test matrix | S1 + ADR-08 |
| G-16 | Admin read auditing is a performance cost (one extra insert per read); accepted, must be batched per request, not per row | S7 |

---

## 10. Non-goals

- No ABAC engine, no policy-as-code DSL, no external authorization service (OpenFGA/Oso/Cedar). The decision surface is small and explicit.
- No row-level security in the database for now (OD-27 closed as app-layer authoritative; RLS is defence-in-depth to be re-evaluated before production).
- No per-field authorization beyond the documented PII masks.
