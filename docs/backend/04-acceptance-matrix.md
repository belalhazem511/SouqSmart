# Phase 4 — Acceptance matrix

Status: **plan** · Date: 2026-12-08 · Companion: `04-implementation-slices.md`

A slice is **done** only when every row marked for it passes. Tests are named by the invariant or race they prove, so a failing test points at a Phase 1 rule, not at a vague "feature".

Column meaning: **RACE** = the race-condition tests from `01-invariants-and-concurrency.md` §10; **AUTHZ** = the authorization tests from `03-authorization-architecture.md` §8; **MONEY** = the money-invariant tests (INV-30…INV-48); **CONTRACT** = the route/OpenAPI checks from `03-openapi-strategy.md` §12.

---

## 1. Tests required in every slice (baseline)

| # | Test | Proves |
|---|---|---|
| B-1 | Build with `TreatWarningsAsErrors=true` → 0 warnings | G-05 closed in S1 and kept closed |
| B-2 | The 63 pre-existing tests still pass | no regression in the shell |
| B-3 | Every route served by this slice appears in the generated OpenAPI artifact, and no route is served without a `contracts/*.md` entry | ADR-08 coverage gate |
| B-4 | Every non-public route returns `401` for an anonymous caller (table-driven from the contract's Access column) | a forgotten `[Authorize]` cannot ship |
| B-5 | Every `409`/`412` path leaves the row unchanged (read-before/read-after) | no partial writes on refusal |
| B-6 | Both error shapes match the envelope (`ErrorResponse` / `ValidationErrorResponse`) | ADR-14 |
| B-7 | No new dependency on `Infrastructure` from `Application`, or on anything from `Domain` | ADR-01 |
| B-8 | Migration applies on an empty Testcontainers database and reverses (where the posture allows) | `04-migration-sequence.md` §7 |
| B-9 | The slice's audit rows are written in the same transaction as the change | OD-22 |

---

## 2. By slice

### S1 — Identity & platform

| Kind | Test | Proves |
|---|---|---|
| AUTHZ | Admin without 2FA receives a challenge and **no session**; with a valid TOTP a privileged session is issued | INV-05 |
| AUTHZ | Role removed from a user → the next request with the old session is `403` | INV-06, RACE-18 |
| AUTHZ | User A reads/updates user B's profile or address → `404` with an identical body to a non-existent id | INV-07 |
| AUTHZ | Unsafe request without a valid CSRF token → `403`; with a wrong `Origin` → `403` | ADR-04 CSRF |
| CONTRACT | Registration returns `201` with **no** session; verification issues one; resend/forgot always `202` (no enumeration) | `contracts/authentication.md` |
| CONTRACT | Password reset revokes every session; suspension revokes every session | Phase 2 + INV-05 |
| MONEY | — | |
| Other | File asset cannot be attached by a user who does not own it | OD-25 ownership |
| Other | Readiness fails when the job heartbeat is stale (sweeper infrastructure base) | ADR-06 |

### S2 — Companies & vendor onboarding

| Kind | Test | Proves |
|---|---|---|
| AUTHZ | Member of company A reads/writes B's company, documents, application → `404` (identical body) | INV-02 |
| AUTHZ | A request body or query containing `companyId` is rejected; a header is ignored | INV-03 |
| AUTHZ | Second active owner for one company → constraint violation mapped to `409` | INV-04 |
| AUTHZ | Non-owner cannot submit an application (`403`) | Phase 2 contract |
| AUTHZ | `PATCH /vendor/profile` while `PendingReview` → `409` | Phase 2 contract |
| CONTRACT | Approve requires all required documents; missing → `409 DOCUMENT_REQUIRED` | status machine §11 |
| CONTRACT | Reject requires reason in both languages; second reject → `409` | Phase 2 contract |
| Other | `sessions.active_company_id` cannot be set to a company the user is not a member of | A-6 |
| RACE | Membership revoked while a vendor request is in flight → transaction re-check fails, rolls back | RACE-18 |

### S3 — Catalog core

| Kind | Test | Proves |
|---|---|---|
| Other | Archived product/category/brand hidden publicly, visible to admin | INV-08 |
| Other | Duplicate `sku` → `409`; duplicate `barcode` → `409` | INV-11 |
| Other | Second default variant / second primary image → constraint violation | INV-12 |
| Other | `attr.<code>` filter matches only when **one** variant satisfies all attribute predicates; a product appears once | `02-catalog-filtering.md` §3 |
| Other | Cursor replayed with different filters → `400 INVALID_CURSOR`; unknown attribute → `400 INVALID_FILTER` | Phase 2 contract |
| CONTRACT | Facet counts exclude that facet's own filter; counts are products, not variants | `02-catalog-filtering.md` §6 |
| CONTRACT | `GET /brands/:id/products` and `GET /products?brandId=` return identical sets | Phase 2 contract |
| CONTRACT | `GET /companies/:id/products` lists only published products with an offer from that company | INV-13 read |
| Other | Arabic and English both required before publish is possible; missing language is a field error, not a copy | OD-17 |

### S4 — Catalog governance, review & import

| Kind | Test | Proves |
|---|---|---|
| Other | A new product cannot be published without an approved review revision | **INV-15** |
| Other | Approval fails with `409` when the product changed after the review snapshot (hash) | status machine §12 |
| Other | Rejecting a revision of a live product leaves the live values | Phase 2 contract |
| Other | Compatibility without evidence → `Unknown`; `Conditional` requires both condition texts; `ProductCompatibility` has no write route | **INV-18, INV-19** |
| Other | Import preview writes no product; confirm is idempotent per job; a row failure does not roll back the batch | Phase 2 contract |
| AUTHZ | A vendor cannot submit a product for a company it does not belong to; brand/category request is company-scoped | INV-02 |
| Other | Duplicate brand/category request returns the existing id, not a second row | Phase 2 contract |

### S5 — Offers, inventory & reservations

| Kind | Test | Proves |
|---|---|---|
| RACE | Concurrent offer creation for the same variant+company → exactly one active offer | INV-13 |
| RACE | `setQuantity` below reserved → `409 STOCK_CORRECTION_BELOW_RESERVED`, values unchanged | **RACE-11**, INV-16 |
| Other | Every quantity change writes exactly one `InventoryTransaction`; `available` is computed, never stored | INV-17 |
| Other | `PATCH /vendor/offers/:id` cannot change quantity; `DELETE` archives and refuses with active reservations | Phase 2 contract, OD-21 |
| Other | Selling pause hides offers without changing `CompanyStatus` | Phase 2 contract |
| AUTHZ | Cross-company offer/inventory write → `404`; `companyId` in body rejected | INV-02, INV-03 |
| Other | The expiry partial index is used by the sweeper query (EXPLAIN assertion) | A-8 |

### S6 — Cart, wishlist & coupons

| Kind | Test | Proves |
|---|---|---|
| RACE | Double merge of the same guest cart → quantities added once, guest cart `Converted` | **RACE-16** |
| Other | Cart with both `user_id` and guest token → constraint violation | INV-20 |
| Other | Guest cart cannot reach checkout (`401`/`403`) | INV-21 |
| Other | Duplicate line for the same offer merges quantity, never two rows | INV-22 |
| Other | An archived/out-of-stock offer shows a warning; the item is not silently removed or substituted | INV-24 |
| Other | No cart route changes `Inventory.QuantityReserved` | INV-23 |
| Other | Second coupon refused (`COUPON_NOT_STACKABLE`); remove is idempotent | OD-32 default |

### S7 — Checkout, orders & fulfilment

| Kind | Test | Proves |
|---|---|---|
| RACE | **Last unit**: two concurrent confirms → one `201`, one `409 OUT_OF_STOCK`, reserved = 1, on-hand unchanged | **RACE-01** |
| RACE | Expiry sweep vs payment confirm → exactly one terminal outcome; no negative reserved | **RACE-02** |
| RACE | Same `Idempotency-Key` twice → one order, replayed `201`; different body → `409`; concurrent → `409 IN_PROGRESS` | **RACE-03** |
| RACE | Coupon cap 1 with two concurrent checkouts → one success | **RACE-08** |
| RACE | Price changed between cart and checkout → `409 PRICE_CHANGED` with the delta, no order | **RACE-09** |
| RACE | Offer archived before confirm → item rejected, no substitution | **RACE-10** |
| RACE | Parallel checkouts → unique, monotonic order numbers | **RACE-14** |
| RACE | Cancel racing expiry → stock released once | **RACE-17** |
| MONEY | `GrandTotal = Subtotal − Discount + Tax + Shipping`; totals equal the sum of rounded lines | **INV-30** |
| MONEY | Commission deducted from vendor payable, never added to the customer total; `commission ≤ subtotal − discount` | **INV-31** |
| MONEY | Every `OrderItem` snapshot survives a later catalog price/name change | **INV-32** |
| MONEY | One order has ≥ 1 vendor order; one vendor order per company | INV-33, INV-34 |
| MONEY | Parent status always equals the derived value (generated-data reconciliation) | **INV-36** |
| MONEY | Cancel before payment releases reservations and cancels the group; cancel after payment is `409 CANCEL_NOT_ALLOWED` | Phase 2 contract |
| AUTHZ | Customer reads another customer's order → `404`; vendor reads another company's vendor order → `404` | INV-07, INV-02 |
| CONTRACT | `ETag`/`If-Match` enforced on order/vendor-order transitions (`412`/`428`) | ADR-10 |
| Other | Reservation expiry job: batch claim, idempotent release, lag metric, heartbeat health | ADR-05 |
| Other | Payment-window expiry cancels a `PendingPayment` order and releases stock exactly once | status machine §1 |

### S8 — Payments, finance & settlements

| Kind | Test | Proves |
|---|---|---|
| MONEY | One `Paid` group per order; a second group cannot become `Paid` | **INV-40** |
| MONEY | Capture requires a verified callback and the exact amount | **INV-41** |
| MONEY | Replay the same webhook 10× concurrently → one `Paid`, one ledger row, one order transition | **INV-42, RACE-04** |
| MONEY | Capture after cancel → rejected and recorded for reconciliation; no order paid | **RACE-05** |
| MONEY | Parallel full refunds → one completes, sum never exceeds captured | **INV-44, RACE-12** |
| MONEY | Ledger is append-only: no update/delete path exists; corrections are new rows | **INV-45** |
| MONEY | `Settlement.NetPayable` formula; unique `(company, period)`; payout needs `Approved` + superadmin + unique reference | **INV-46, INV-47, RACE-13** |
| MONEY | Invoice is never deleted; a wrong invoice is `Void` + a new one | **INV-48** |
| MONEY | No card field exists anywhere (schema or API); logs redact provider payloads | **INV-43** |
| MONEY | Settlement/report totals reconcile with the ledger | INV-46 |
| AUTHZ | A vendor sees only its own settlements/transactions; refund/approval routes are admin/superadmin | INV-02, ADR-09 |
| AUTHZ | Transfer proof is the customer's; confirmation is admin-only | INV-41 |
| CONTRACT | Unknown provider → `404` without echoing the value; unknown event → `200` | Phase 2 §12 |

### S9 — Quotations

| Kind | Test | Proves |
|---|---|---|
| RACE | Two accepts in parallel for two valid offers → one accepted offer, one order | **RACE-06, INV-52** |
| RACE | Submit at the expiry boundary → no offer becomes `Submitted` on an expired request | **RACE-07** |
| MONEY | Accept-offer conversion is idempotent by key; one order per request | **INV-53** |
| AUTHZ | A vendor without a recipient row cannot read the request (`404`); another vendor's offer, price and version are invisible | **INV-50, INV-55** |
| AUTHZ | PDF route re-checks ownership on every call; a `Draft` offer has no customer PDF | INV-55 |
| Other | Only the latest version is acceptable; accepting a superseded/expired/withdrawn offer fails with its specific code | **INV-51, INV-54** |
| Other | Rejecting/withdrawing marks the correct version terminal without mutating a submitted row | INV-51 |
| Other | A `GET` never flips `Submitted → Viewed` | Phase 2 amendment 4 |
| Other | The vendor sees area, not street address or phone, before acceptance | Phase 2 amendment 5 |

### S10 — Installation & consultation

| Kind | Test | Proves |
|---|---|---|
| Other | Installation requires delivered items; uncovered area → `AREA_NOT_COVERED` | Phase 2 contract, OD-05 |
| Other | Provider cannot complete without evidence; customer confirm cannot complete without provider evidence | **INV-62** |
| AUTHZ | A provider sees only its own assignments (`404` for others) | INV-62 |
| Other | Rescheduling creates a new appointment; the old one is `Rescheduled`; appointment rows are never mutated in place | Amendment 3 |
| Other | Address is snapshotted; editing the source address changes nothing | INV-38 |

### S11 — After-sales, reviews & support

| Kind | Test | Proves |
|---|---|---|
| RACE | Two parallel returns for the same item → total never exceeds ordered | **RACE-15, INV-60** |
| MONEY | Refund is created only after inspection approval; amount computed server-side from snapshots | **INV-61** |
| Other | A review requires a delivered, non-fully-refunded item; a second review for the same item is `409` | **INV-63** |
| Other | Messages are append-only; an internal staff message is invisible to customer/vendor | **INV-64** |
| Other | Ticket status and `LastMessageAt` update in the same transaction as the message; a closed ticket refuses a public message | **INV-65** |
| AUTHZ | Conversations are participant-only; staff read only where assigned | INV-07 |
| Other | Return window is evaluated from configuration (or the feature is off) | OD-04, `TBD` |

### S12 — Marketing, subscriptions & content

| Kind | Test | Proves |
|---|---|---|
| Other | Every gated route returns `403 FEATURE_DISABLED` with the flag off, and `403 POLICY_TBD` when a required price is `null` | ADR-13, OD-01/02 |
| Other | A vendor promotion never auto-activates into a curated placement | Phase 2 contract |
| Other | Ending a promotion does not change any placed order's discount snapshot | INV-32 |
| Other | Plan entitlement keys are a closed set; adding an unknown key is rejected | Phase 2 contract |
| Other | Subscription creation with `price = null` creates nothing | OD-01 |

### S13 — Admin oversight

| Kind | Test | Proves |
|---|---|---|
| CONTRACT | Dashboard queue count equals the corresponding list route's `totalCount` under the same filters | `contracts/admin.md` |
| MONEY | Reports reconcile with the settlement formula (or the report is not shipped) | INV-46 |
| AUTHZ | `staff` sees masked email, no phone, no documents; money widgets are `admin` only | ADR-09 |
| AUTHZ | A role change requires superadmin; removing the last superadmin is `409` | INV-05 |
| Other | Every admin read writes exactly one audit row per request (batched) | OD-22 |
| Other | A suspended user's next request fails | RACE-18 |

---

## 3. Cross-slice suites (run in CI from S1 onward)

| Suite | Content | Grows with |
|---|---|---|
| Anonymous route matrix | every route × anonymous caller → `401` except the public list | each slice |
| Contract coverage | served routes ⊆ documented routes; missing implementations reported | each slice |
| Migration chain | apply all → reverse all → apply all on an empty container | each slice |
| Architecture | dependency-direction assertions (ADR-01) | once |
| Snapshot immutability | catalog change after placement does not alter historical orders | S7 (then permanent) |
| Money invariants | totals, commission, rounding, ledger append-only | S7, S8 |

## 4. Definition of "slice complete"

A slice is complete when: **B-1…B-9 pass**, every row marked for it in §2 passes, its one migration is reviewed and applies cleanly, its routes appear in the OpenAPI artifact, and its decision dependencies in `04-delivery-plan.md` §5 are either closed or explicitly accepted as a documented gap.

A **wave** is complete when all its slices are complete. No wave is declared done on build success alone.

---

## 5. Phase 5 additions

Rows added when the decisions were finalised (S1 is implemented in Phase 5; the rest are forward requirements).

| # | Slice | Test | Proves |
|---|---|---|---|
| A-9-1 | S1 | A `Staff` user cannot call a capability marked admin-only (`403`, and no side effect) | A-9: Staff is not a silent Admin |
| A-9-2 | S1 | `GET /auth/me` returns the union of the caller's role permissions, and no permission the roles do not grant | A-9: effective permissions are computed, not client-supplied |
| A-9-3 | S1 | A `Staff` caller cannot switch to a company context (`403`) | A-9: no company scope for staff |
| A-9-4 | S1 | Two users with the same `Staff` role in different sessions get identical, isolated permission sets | INV-02/INV-03 |
| AM-01-1 | S5 | Reserve → fulfil decrements both columns exactly once; reserve → cancel decrements only `reserved` | AM-01 |
| AM-01-2 | S7 | Fulfilment of an already-fulfilled line returns `409` and changes no quantity | AM-01, RACE-13 |
| PA-55-1 | S2 | Declare → complete → read returns a private asset with `scanStatus`; a second user gets `404` | `contracts/files.md` |
| PA-55-2 | S2 | A declared MIME outside the purpose allow-list returns `415`; oversize returns `413` | `contracts/files.md` |
| PA-55-3 | S2 | No response contains a storage credential; the read URL expires | ADR-12 |
| PA-03-1 | S2 | `POST /vendor/application/reopen` moves `Rejected → Draft`; a second call returns `409` | A-1 modified |
| PA-22-1 | S9 | Assign moves `Submitted → Open`; an unassigned offer stays invisible | PA-22 |
| 2FA-1 | S1 | A privileged account without a factor gets a setup-only session with **no** role and **no** permission; `/account/profile` is `403` | INV-05 |
| 2FA-2 | S1 | `2fa/setup` returns a secret once; `2fa/enable` with the right code enables and revokes the setup session; the next sign-in is a challenge | INV-05 |
| 2FA-3 | S1 | `2fa/enable` with a wrong code is `401` and leaves the account unenrolled; `2fa/setup` when enabled is `409` | INV-05 |
| 2FA-4 | S1 | The same TOTP code, used for a second challenge inside one 30 s step, is refused | contract §`verify-2fa` |
| 2FA-5 | S1 | Enrolment returns 10 recovery codes once, stores only hash-bound values, and a later setup call is `409` | ADR-15 |
| 2FA-6 | S1 | A recovery code signs the user in once, revokes every other session, and reusing it is `401` | ADR-15, contract §`recover-2fa` |
| RL-1 | S1 | Requests inside the token bucket get the normal answer; the next one is `429 RATE_LIMITED` with `Retry-After` | ADR-13 |
| RL-2 | S1 | Buckets are isolated per account and per address; a spoofed `X-Forwarded-For` does not help | ADR-13 |
| RL-3 | S1 | A throttled unknown account and a throttled real account get the same body and status | ADR-13 |
| DB-1 | S1 | Duplicate email/phone are refused by the database with the documented codes | `PersistenceConstraintTests` |
| DB-2 | S1 | Unique, partial and check constraints exist on a real PostgreSQL after `database update` | `PersistenceConstraintTests` |
| DB-3 | S1 | Session revocation and token supersede are persisted; a rolled-back transaction leaves no row | `PersistenceConstraintTests` |
