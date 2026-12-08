# Phase 2 handoff — API contract

## 1. Phase identity and status

| Field | Value |
|---|---|
| Phase | 2 — API contract (documentation only) |
| Status | **COMPLETE** — pending user acceptance |
| Date | 2026-12-08 |
| Branch | `backend-implemenation` (unchanged; not renamed, not pushed) |
| Base | Phase 1 commit `09672cf docs(backend): add phase 1 domain model` |
| Commit made in this phase | `docs(backend): add phase 2 api contract` (docs only, local) |
| Next phase | Phase 3 — architecture & cross-cutting concerns (only after the user says "start Phase 3") |
| Sessions | **Phase 2 was completed across two sessions.** The first session finished Phase 1 and ended at the usage limit **before writing any Phase 2 file**: `docs/backend/contracts/` was empty, no `02-*.md` existed, HEAD was the Phase 1 commit. The audit at the start of session 2 therefore found all 11 modules MISSING (0 of 150 routes). Session 2 wrote the entire phase: the global contract, 11 module contract files, the admin matrix, the proposed-addition catalogue, the filtering contract, traceability, the decision closures and this handoff. No Phase 1 document was rewritten; five documented amendments are listed in §4. |

## 2. Objective and acceptance criteria

Document the complete REST contract for the Souq Smart backend — every spec route with its full field set, the global conventions, the admin operation matrix, the additions the spec lacks, and route↔entity traceability — **without writing any code**, so Phase 3 can design architecture and cross-cutting concerns against a reviewed contract.

Acceptance criteria — all met:

- [x] Global conventions: base path, roles, company context, pagination, sorting, filtering, error envelope (the existing `apps/api` one, preserved), error catalogue, validation, idempotency, concurrency, caching, rate limits, AR/EN, money/date, files/PDF, webhooks.
- [x] Every one of the **150** spec routes documented with method, path, purpose, access, request DTO, response DTO, status codes, error codes, pagination/filter/sort, idempotency, status transitions, entities touched and INV/RACE references.
- [x] Routes documented **exactly once**, path spelling identical to the registry (mechanically verified, §6).
- [x] Admin operation matrix for all **13** admin groups — never blanket CRUD; orders/financial records never deleted.
- [x] **62** proposed additions, clearly marked NOT in the spec, including vendor application revision, admin review of profiles/brand/category requests, shipment and installation management, refund processing, support moderation, stock-alert, import-job and file-asset routes.
- [x] Traceability: route→entities and entity→routes for all **81** entities, gaps flagged, totals 150 spec + 62 proposed.
- [x] Catalog filtering contract including the jsonb variant-attribute syntax and the Phase 3 indexing implication (OD-44 stays open).
- [x] Order-status consistency rule: parent status derived from vendor orders, same transaction, triggering routes listed exhaustively.
- [x] Commercial/legal policy (OD-01…OD-06) marked `TBD` / feature-gated, never invented.
- [x] OD-09…OD-14, OD-20, OD-32, OD-33 CLOSED-DEFAULT; OD-42, OD-43 closed in the log.
- [x] No C#, DTO class, controller, entity, EF configuration or migration. No database change.
- [x] Build 0 warnings / 0 errors; 63/63 tests green; `git status` shows only planned docs.

## 3. Deliverables produced (exact paths)

All new. 16 files created + 2 modified. Documentation only.

| Action | Path | Contents |
|---|---|---|
| CREATE | `docs/backend/02-api-contract.md` | 14 sections: base path/versioning, identity & transport-neutral roles, company-context rule, pagination (offset + cursor), sorting, filtering, error envelope, error-code catalogue, validation, idempotency, concurrency (ETag/If-Match + `xmin`, justified), caching & rate limits, files/PDFs, localization/money/dates, webhooks, route-level rules, `TBD` markers |
| CREATE | `docs/backend/contracts/authentication.md` | 14 routes |
| CREATE | `docs/backend/contracts/catalog.md` | 13 routes |
| CREATE | `docs/backend/contracts/companies.md` | 11 routes |
| CREATE | `docs/backend/contracts/vendor-catalog.md` | 11 routes |
| CREATE | `docs/backend/contracts/cart-checkout.md` | 10 routes |
| CREATE | `docs/backend/contracts/orders-payments.md` | 15 routes + the parent-order status derivation rule and its triggering routes |
| CREATE | `docs/backend/contracts/quotations.md` | 16 routes |
| CREATE | `docs/backend/contracts/fulfilment.md` | 10 routes (shipping, installation, consultation) |
| CREATE | `docs/backend/contracts/customer-services.md` | 21 routes |
| CREATE | `docs/backend/contracts/marketing.md` | 10 routes (mostly feature-gated) |
| CREATE | `docs/backend/contracts/admin.md` | 19 routes |
| CREATE | `docs/backend/02-admin-operation-matrix.md` | 13 groups × L/D/C/U/A with who, guard, uniqueness and audit; explicit prohibition table for order/financial records; unique-constraint map; reviewer separation |
| CREATE | `docs/backend/02-proposed-additions.md` | 62 proposed routes in 13 groups, each with the gap it closes; 7 explicitly rejected proposals |
| CREATE | `docs/backend/02-catalog-filtering.md` | Query syntax, `attr.<code>=<op>:<value>` over jsonb, variant-level AND semantics, canonical attribute shape, sorting, facets, Phase 3 indexing requirements |
| CREATE | `docs/backend/02-traceability.md` | 150-route→entity table, 81-entity→route table, gap flags (11 entities without a direct route, 5 routes without an owning entity), cross-checks, error-code usage audit |
| MODIFY | `docs/backend/open-decisions.md` | Gates for OD-09…OD-14, OD-20, OD-32, OD-33 set to CLOSED-DEFAULT; OD-42/OD-43 set to CLOSED; 11 decision-log rows appended; current-state paragraph updated |
| MODIFY | `docs/handoff/README.md` | Phase 2 index row appended |
| CREATE | `docs/handoff/phase-2-api-contract.md` | This handoff |
| CREATE | `docs/handoff/phase-2-progress.md` | Living resume file kept (not deleted) |

## 4. Decisions and defaults applied

| ID | Applied answer | Final? |
|---|---|---|
| OD-09 | Phase 2 contract is the reviewed baseline; each slice finalises its own route set against it | **CLOSED-DEFAULT** |
| OD-10 | Additions only through the register + change plan; 62 catalogued, none implemented | **CLOSED-DEFAULT** |
| OD-11 | Explicit per-resource admin matrix; destructive ops `superadmin` + audit; no blanket CRUD | **CLOSED-DEFAULT** |
| OD-12 | View→route mapping is many-to-many; the 57-view table is frontend-owned against this contract | **CLOSED-DEFAULT** |
| OD-13 | URL version only; additive changes inside v1; `Deprecation`/`Sunset` headers, 90-day window | **CLOSED-DEFAULT** |
| OD-14 | OpenAPI is canonical; client types generated; CI drift check | **CLOSED-DEFAULT** |
| OD-20 | Mixed: offset for admin/stable/"my" lists, cursor for catalog search, messages, audit, feeds | **CLOSED-DEFAULT** |
| OD-32 | Code + percentage/fixed, scope, limits, per-user cap, **no stacking**, usage via `CouponUsage` | **CLOSED-DEFAULT** |
| OD-33 | Time-boxed; one accepted offer (partial unique index); versioned offers; signed PDFs; assigned-only visibility | **CLOSED-DEFAULT** |
| OD-42 | State names in `01-status-machines.md` are the working vocabulary | **CLOSED** |
| OD-43 | `InventoryReservation` approved; entities total 81 | **CLOSED** |
| OD-44 | Stays **open**; the filtering contract is written to survive either storage choice | Open |
| OD-41 | Auth documented transport-neutral; never names cookies or headers | Open — Phase 3 |

Design choices recorded in the contracts (implementation, not policy):

- **Concurrency:** `ETag`/`If-Match` backed by PostgreSQL `xmin` plus a projected `version` field; `412` = stale copy, `409` = business rule refuses. Stock is explicitly *not* protected by ETag (RACE-01 needs a conditional `UPDATE`).
- **Idempotency:** `Idempotency-Key` + `IdempotencyRecord`, scope = route template + principal, request-hash mismatch → `409`, 24 h retention (7 days for webhooks), replay adds `Idempotent-Replay: true`, validation failures are not stored.
- **Error envelope:** unchanged from `apps/api` (`statusCode`, `code`, `errorMessage`, `detail`, plus `errors[]` for validation). New codes are namespaced and must be added to `ErrorCodes` + `ErrorMessages` in the owning slice.
- **Money:** JSON number, `decimal(18,2)`, `{ amount, currency }`, never a string or float; ISO 8601 UTC dates.
- **Files:** uploads are out of band (declare → signed target → `FileAssetId`); PDFs/downloads return a ≤5-minute signed URL with ownership re-checked every call.

**Documented amendments to Phase 1** (no Phase 1 file was rewritten; each is a deliberate, reasoned change):

1. `POST /vendor/application` performs `Rejected → Draft → PendingReview` as one audited operation, because §11 requires `Reopen` and the registry has no reopen route (fix proposed as PA-03).
2. Vendor selling pause is a `SellingPaused` **flag**, not a `CompanyStatus` transition — a vendor pause must be reversible without admin action while `Suspend` is policy.
3. `InstallationAppointment` gains `Requested`/`Scheduled`/`InProgress`/`Completed`/`Failed`/`Cancelled`/`Rescheduled`; Phase 1 §9 only enumerates request states. This extends the appointment, not the request.
4. `GET /quotations/:id/offers` does not perform `Submitted → Viewed`; a `GET` must not mutate, so the transition moves to `/compare` and proposed `GET /quotation-offers/:id`.
5. Vendors see only the **area** of a quotation address until their offer is accepted — stricter than the spec's silence, flagged as a privacy decision for review.

## 5. Open decisions that gate the next phase

**Blocking Phase 3:** OD-23 (concurrency & reservation expiry), OD-24 (idempotency mechanism), OD-25 (file/media storage), OD-27 (RLS / DB privilege model), OD-28 (Arabic search), OD-34 (returns/refunds/warranty), OD-35 (shipments), OD-36 (installation/consultation lifecycle), OD-37 (notifications/email/SMS), OD-38 (outbox & background jobs), OD-39 (CORS/headers/rate limits), OD-40 (testing strategy), and **OD-41 (auth transport — cookie session vs JWT for three frontends on likely different origins)**. OD-41 is the single most consequential: it decides CSRF, CORS, revocation and the admin-2FA flow.

Open but not blocking the *design* of Phase 3: OD-44 (jsonb variant attributes — Phase 5 catalog slice), OD-01…OD-06 (commercial/legal policy — every affected field is `TBD` and feature-gated), OD-07 (launch sequencing), OD-22 (audit retention/redaction), OD-30 (compatibility model).

## 6. Verified repository state

| Item | Verified value |
|---|---|
| Branch / HEAD at start | `backend-implemenation` / `09672cf` |
| Working tree before writing | clean |
| Files created / modified | 16 created, 2 modified (docs only) |
| Route coverage (mechanical) | `150` expected rows extracted from `docs/api/endpoint-registry.md`; **`missing=0`**; **`150`** `#### \`METHOD /path\`` headers across `docs/backend/contracts/` — each route exactly once |
| Proposed routes | **62** (grep of `PA-` rows in `02-proposed-additions.md`) |
| Total routes documented | **212** (150 spec + 62 proposed) |
| Entities traced | **81 / 81** |
| Controllers / entities / `DbSet<>` / migrations | still **0 / 0 / 0 / 0** — no code was added |
| Build | `dotnet build apps/api/SouqSmart.slnx -c Release` → **0 warnings, 0 errors** (run at the end of this phase) |
| Tests | `dotnet test apps/api/SouqSmart.slnx -c Release --no-build` → **63 passed, 0 failed, 0 skipped** |
| Database | untouched; no connection attempted |
| Secrets | `apps/api/.env` was not opened, printed or copied; no host, ref, credential or URL appears in any new file |
| Untouched paths | `apps/storefront`, `apps/admin`, `apps/company`, `packages/*` — no edit |

## 7. Constraints and guardrails for the next agent

- Plan mode stays active. Start Phase 3 **only** when the user says "start Phase 3".
- Read `AGENTS.md`, then this handoff, then `02-api-contract.md` and the module contract for whatever you touch. Produce the exact-path change plan before any tracked file changes.
- The contract is the source of truth for route shapes. Changing a documented route requires editing the owning `contracts/*.md` **and** recording why here — never silently.
- Never modify `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`.
- Never open, print, copy or commit `apps/api/.env`; redact hosts/refs/passwords as `<redacted>`.
- No migration applied to the hosted database without explicit approval; no push, merge, force-push or history rewrite; do not rename the branch.
- Backend stack stays ASP.NET Core 10 / EF Core 10 + Npgsql / MediatR-CQRS / `/api/v1`. The existing error envelope and `PaginatedResponse` are **not** replaced.
- Commercial/legal policy is never invented: `TBD(OD-0x)` and `FEATURE_DISABLED` are the correct answers until the decision closes.

## 8. Explicitly not done

- No C# type, DTO, validator, handler, controller, route, policy or middleware.
- No entity, enum, `DbSet<>`, EF configuration or migration; no `InitialCreate`.
- No OpenAPI document generated (OD-14 fixes OpenAPI as the source; generation is a Phase 5/CI task).
- No database change, seed, or connection.
- No frontend or `packages/*` change; the 57 reference-view→route table (OD-12) is not filled.
- No implementation of any of the 62 proposals; they are proposals.
- No closure of OD-41 (auth transport) or OD-44 (variant attributes).
- No commercial, tax, commission, settlement, returns-window, privacy or guardian-consent policy decided.
- No rate-limit, CORS or storage implementation — documented as Phase 3 work.

## 9. Next phase — first actions

Phase 3 is **architecture and cross-cutting concerns**: auth transport, persistence conventions, outbox/jobs, concurrency and idempotency implementation, storage, search, testing strategy. It consumes this contract; it must not reshape it silently.

Ready-to-use prompt for the next agent:

```text
Start Phase 3 of the Souq Smart backend: architecture and cross-cutting concerns (documentation/decision records only; no production code until the user says "start Phase 5").

Read first, in this order:
1. docs/handoff/README.md and docs/handoff/phase-2-api-contract.md
2. docs/backend/02-api-contract.md and docs/backend/02-traceability.md
3. docs/backend/contracts/orders-payments.md, contracts/admin.md, 02-admin-operation-matrix.md
4. docs/backend/01-domain-model.md, 01-status-machines.md, 01-invariants-and-concurrency.md
5. docs/backend/open-decisions.md — OD-23, OD-24, OD-25, OD-27, OD-28, OD-34…OD-41 are open and block this phase

Deliver:
1. An ADR set under docs/architecture/ for: persistence & EF Core conventions (Npgsql, xmin concurrency, snake_case tables, per-slice migrations), CQRS/MediatR pipeline, validation, error envelope mapping, outbox + hosted workers, object storage, search, testing.
2. ADR for auth transport (OD-41). Compare httpOnly cookie + server-side Session vs JWT access + refresh for THREE separate first-party frontends (storefront, admin, company) that will likely live on DIFFERENT origins. Cover: SameSite=None vs Lax, CORS with credentials, CSRF strategy (double-submit vs SameSite), revocation latency, admin 2FA challenge flow, cross-origin logout, mobile/native future, XSS token-theft exposure, and the operational cost of refresh-token rotation. Decide with a recommendation and record the rejected option's failure mode. Do not change the Phase 2 contract's transport-neutral wording until the decision is recorded here.
3. Design the InventoryReservation expiry job (OD-23/OD-38/OD-43): TTL configuration, the conditional release query (Active → Released only, RACE-02/RACE-17), batch sizing, idempotency, clock skew vs expires_at, interaction with checkout confirm, how a late confirm loses cleanly, observability (counters: expired, released, raced), and the test that proves double-release cannot happen.
4. Design idempotency (OD-24) storage and lifecycle, webhook idempotency, and rate limiting (OD-39) with concrete limits from 02-api-contract.md §9.
5. Storage (OD-25) and search (OD-28) decisions, including the indexing plan required by 02-catalog-filtering.md §7 and the jsonb→normalised fallback trigger.
6. Testing strategy (OD-40): Testcontainers PostgreSQL, migration tests, contract tests from OpenAPI, the race tests named in 01-invariants-and-concurrency.md, and the current 63 unit tests kept green.

Rules:
- Documents and decisions only. No C#, controller, entity, EF configuration or migration.
- No behaviour change to any Phase 2 route without editing the owning contract doc and recording it.
- No push, merge, history rewrite or database change. Never open apps/api/.env.

Quality gate before the single commit:
- dotnet build apps/api/SouqSmart.slnx -c Release -> 0 warnings, 0 errors
- dotnet test apps/api/SouqSmart.slnx -c Release --no-build -> 63 passed
- git status shows only the planned docs

Finish with docs/handoff/phase-3-architecture.md in the fixed 10-section format, append it to docs/handoff/README.md, commit as docs(backend): add phase 3 architecture, then stop and wait for "start Phase 4".
```

## 10. Handoff acceptance checklist

- [x] All 150 spec routes documented exactly once, paths identical to the registry (mechanically verified: `missing=0`, `headers=150`).
- [x] Every route carries method, path, purpose, access, request DTO, response DTO, status codes, error codes, pagination/filter/sort, idempotency, transitions, entities, INV/RACE.
- [x] Global conventions cover base path, roles, company context, pagination, sort, filter, error envelope (preserved from `apps/api`), error catalogue, validation, idempotency, concurrency (with justification), rate limits, caching, AR/EN, money/dates, files/PDF, webhooks.
- [x] Admin matrix covers all 13 groups with who/guard/uniqueness/audit and explicit prohibition of order/financial deletion.
- [x] 62 additions catalogued and marked NOT in the spec; 7 rejected proposals listed with reasons.
- [x] Traceability totals: 150 spec + 62 proposed = 212 routes; 81/81 entities; 11 entities without a direct route flagged (3 deliberate, 5 blocking).
- [x] Filtering contract includes jsonb syntax, variant-level AND semantics, facets and the Phase 3 indexing requirement.
- [x] Order status derivation rule written once, with the exhaustive list of triggering routes.
- [x] OD-09…OD-14, OD-20, OD-32, OD-33 CLOSED-DEFAULT; OD-42/OD-43 closed; OD-41/OD-44 left open and named.
- [x] No code, migration, database, secret or frontend change; build 0/0 and 63/63 tests verified in §6.
- [x] `docs/handoff/README.md` updated; `phase-2-progress.md` retained.
