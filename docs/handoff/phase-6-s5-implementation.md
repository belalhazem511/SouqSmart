# Phase 6 — S5 implementation (offers, inventory, reservations)

Date: 2026-12-11 · Branch: `backend-implementation` (renamed locally only; the remote keeps its old spelling until the owner pushes) · Status: **COMPLETE** across several sessions · Next phase: **S6 (not started)**

## 1. Phase identity and status

| Field | Value |
|---|---|
| Phase | 6 — S5 offers, inventory and reservations, plus the Part A hardening |
| Status | COMPLETE. Part A and Part B delivered; both smoke-run defects fixed; test gaps closed |
| Sessions | 2026-12-10 (A and B), 2026-12-10 later (price wiring, HTTP security, RACE-02), 2026-12-11 (smoke run, defect fixes, extended smoke, handoff) |
| Branch | `backend-implementation` (local; nothing pushed) |
| Base before S5 | commit `b80e2d4`'s parent line, 279 tests, 65 routes, 34 tables, 5 migrations |
| Commits this session | `88a4324` (defect 1), `776335f` (defect 2), `a456a01` (code logging), `5e4b87b` (access tests), plus the docs commit that carries this file |
| Next phase | S6 — cart, wishlist, coupons, checkout, orders, fulfilment |

Totals now: **74 routes**, **40 tables**, **7 migrations**, **337 tests** (279 HTTP/domain + 58 database), **0 warnings / 0 errors**.

## 2. Objective and acceptance criteria

| Criterion | Result |
|---|---|
| Offers, inventory, reservations, ledger and stock alerts exist with their constraints | MET — 6 tables in one migration with RLS in the same migration |
| Stock can never oversell under concurrency | MET — conditional SQL, 11 PostgreSQL stock tests including 50 concurrent holds on 10 units |
| Every on-hand change has exactly one ledger row and the ledger reconciles | MET — append-only trigger; `sum(delta) = on-hand` asserted after adjust, confirm and release |
| A hold expires exactly once; a payment at the boundary wins or loses cleanly | MET — RACE-02 test, RACE-17 test, RACE-11 guard |
| The catalogue shows a price and stock from active offers | MET — `priceFrom`/`priceTo`/`sellerCount`/`inStock`/`variants[].availableQuantity`, `price_asc`/`price_desc` |
| The vendor product routes write the offer and opening stock atomically | MET |
| Every write route answers with the row the database holds | MET — 2 real-PostgreSQL and 5 snapshot-host tests; two defects found by the smoke run and fixed |
| Tenant isolation on every vendor route | MET — foreign row is 404 with the same body as a missing row |
| Rate limits answer the shared `429` envelope with `Retry-After` | MET — including a write-budget test on the offers route |
| Verification codes can never be logged in production | MET — startup fails; settings state false; 3 tests |
| The expiry worker actually runs in the real host | MET — defect 2 fixed; integration test through the real DI container |

## 3. Deliverables produced

Schema and persistence

- `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Migrations/20261210134712_OffersInventoryAndReservations.cs` — 6 tables, RLS in the same migration, append-only ledger trigger, partial unique indexes, A-8 expiry index.
- `.../Stores/StockStore.cs` — conditional reserve/release/confirm/record; the sweep settles one hold per transaction and writes one `Release` ledger row.
- `.../Stores/OffersStore.cs` — vendor-scoped reads (all reads that feed a response are no-tracking), public active-offer projection, page-sized offer counts.
- `apps/api/src/Core/SouqSmart.Application/Common/Abstractions/{IStockStore,IOffersStore}.cs` — ports plus `ExpirySweepResult`.

Application

- `Features/Catalog/Offers/{VendorOffers,VendorInventory,PublicOffers,Reservations}.cs` — 9 routes' use cases, DTOs, and the internal reserve/confirm/release/expire commands.
- `Features/Catalog/Governance/VendorProducts.cs` — offer writes on `POST`/`PATCH /vendor/products`, `OfferCount`.
- `Common/Authorization/UseCaseAuthorization.cs` — `IInternalSystemRequest`; `Common/Behaviors/AuthorizationBehavior.cs` accepts it.

Presentation

- `Controllers/{VendorOffersController,VendorInventoryController,VendorController,ProductsController}.cs`.
- `HostedServices/ReservationExpiryService.cs` — public `RunOnceAsync`, per-failure logging, capped backoff.
- `Extensions/Extensions.cs` — production guard for `Auth:LogVerificationCodes`.

Tests

- `S5/` — `VendorOfferHttpSecurityTests` (7), `VendorInventoryHttpSecurityTests` (5), `PublicOfferHttpTests` (6), `ProductPriceHttpTests` (1), `PublicRateLimitingTests` (4), `S5RouteAccessTests` (3), `VendorWriteResponseTests` (5), `InternalSystemRequestTests` (2).
- `S5/Database/` — `StockStoreTests` (11), `CatalogPriceTests` (2), `RowLevelSecurityTests` (3), `VendorWriteResponseTests` (2), `ReservationExpiryServiceTests` (4).
- `S1/VerificationCodeLoggingTests.cs` (3).

### COVERAGE (verified mechanically)

| Measure | Count | How it was checked |
|---|---|---|
| Spec routes implemented | **74 / 150** (49%) | `S1/SchemaAndRoutesTests` asserts exactly 74 endpoints on the real host; `docs/api/endpoint-registry.md` has 150 route rows (`grep -c` on the table). |
| Spec entities implemented | **40 / 74** tables (54%) | Schema guard asserts 40 `public` tables; 7 migration files; 37 domain entity source files (several tables carry more than one entity, e.g. `product_media`). |
| Migrations | **7** against 12 planned in the delivery plan | migration folder count. |
| Proposed additions implemented | PA-15…PA-20 (brand/category requests), PA-55…PA-57 (files), A-2 (selling pause), A-6 (re-validated company context), A-8 (partial expiry index), A-9 (Staff role). PA-58 and the rest remain open. | contracts and code search |
| Remaining routes, grouped by slice | S6 cart/wishlist/coupons · S7 checkout/orders/fulfilment · S8 payments/finance/settlements · S9 quotations · S10 installation/consultation · S11 after-sales/reviews/support · S12 marketing/subscriptions/content · S13 admin oversight/reporting | `docs/backend/04-implementation-slices.md` |

## 4. Decisions and defaults applied

1. `price_asc`/`price_desc` order by the cheapest eligible offer, then product id; priceless products last; the keyset key is the price string or `"none"`. Final for S5.
2. Price sorts are mirrored in the snapshot catalog host with all non-archived active offers; the paused-company exclusion is proven only on PostgreSQL.
3. Public card offer count is `sellerCount` (distinct approved, unpaused companies); vendor `OfferCount` is the company's own non-archived offers. Final.
4. New products' offers start `Draft`; a top-level price targets the default variant; `initialQuantity` on an existing offer is a receipt, never a reset. Final.
5. Holds write no ledger row. **Expiry and release write one `Release` row with delta 0** so "one row per release" (RACE-17) and `sum(delta) = on-hand` both hold. This differs from the design doc's `-qty` example and is recorded as a divergence below.
6. The expiry sweep is an `IInternalSystemRequest`: a compile-time marker, accepted without a caller, implemented only by `ExpireReservationsCommand`, never reachable from HTTP (guard test). Final.
7. `Auth:LogVerificationCodes` is false everywhere and a Production host refuses to start with it on. Final.
8. Every read that feeds a write response is no-tracking, because the atomic writes bypass the change tracker. Final.
9. EF price queries keep the anonymous projection inside one method; projecting to a record before ordering does not translate. Final for now.

## 5. Open decisions that gate the next phase

- **OD-25 storage** — no provider chosen; uploads answer `503 STORAGE_NOT_CONFIGURED`. Blocks a normal vendor onboarding and product creation with media.
- **OD-03 payment provider** — no provider; S6/S7 can model COD and bank transfer only, card stays off.
- **OD-04 tax and return windows** — both flags must stay off until values are approved.
- **OD-01 / OD-02 / OD-05 pricing, promotions, paid services** — off.
- **New: webhook rate-limit policy** — S8 needs a decision on the payment webhook bucket (provider-keyed, IP allowlist, idempotent replay). Not needed for S6 but decide before S8.

## 6. Verified repository state

Commands run in this session, on a fresh PostgreSQL 16.4 cluster (port 55434, all 7 migrations from zero):

```
dotnet build SouqSmart.slnx -c Release
  → Build succeeded. 0 Warning(s), 0 Error(s)

SOUQSMART_TEST_DATABASE='Host=127.0.0.1;Port=55434;Database=...' dotnet test SouqSmart.slnx -c Release --no-build
  → run 1: Passed! 337/337, 0 failed
  → run 2: Passed! 337/337, 0 failed
  (58 database tests; baseline file 58)

dotnet ef migrations has-pending-model-changes
  → No changes have been made to the model since the last migration.
```

Smoke run (real API + fresh database): register → verify → login → vendor switch → two products with offers → prices ascending/descending correct → inventory +5 returns **10** and the database agrees (2 ledger rows, sum 10) → one already-expired reservation released by the worker (reserved back to 0, exactly one `Release` row, ledger sum still equals on-hand, **no** `UnAuthorizedException`, no sweep failure) → a second sweep changed nothing → archive drops the product's price and stock → pause blocks writes with `403 SELLING_PAUSED` → anonymous vendor route 401 → `/search` 429 at request 130 with `Retry-After: 60`.

Not verified: CI was never executed. Nothing was applied to the real Supabase project. No `EXPLAIN` on realistic data.

## 7. Constraints and guardrails

- Never touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*` from the backend stream.
- Never open or print `apps/api/.env`; never write real credentials, refs or hosts.
- Never apply a migration to Supabase; local disposable PostgreSQL only.
- Keep the error envelope, lowercase routes, cookie session + CSRF, and the RLS-in-the-same-migration rule.
- Keep `IInternalSystemRequest` closed: one implementer, no controller surface, guard test updated on purpose.
- Quality gate: build 0/0, full suite twice on disposable PostgreSQL, `has-pending-model-changes` clean, baseline updated with the tests.
- No push, merge, force-push or history rewrite.

## 8. Explicitly not done (debt)

1. **Onboarding cannot be done end-to-end without SQL seeding.** Admin approval needs mandatory 2FA, and product creation needs media while uploads answer `503 STORAGE_NOT_CONFIGURED` (OD-25). The smoke run seeds company, roles, category, file assets and publication with SQL. No seed tool was built, deliberately.
2. **The design doc's ledger shape differs.** Expiry writes `Release` with delta 0 rather than `-qty`, because S5 writes no `Reservation` row on hold. Changing this is an S6/S8 decision; the reconciliation invariant and one-row-per-release rule both hold today.
3. **Admin offer approval does not exist.** Draft/Active/Inactive/Archived only; the selling pause is the company flag.
4. **Price history is not a table**; only `catalog.offer.archived` is audited.
5. **No index was checked with `EXPLAIN`** on realistic data.
6. **CI is configured but never executed**; the database baseline gate is reviewed statically only.
7. **Nothing is applied to Supabase**; RLS and rate limits are verified on local PostgreSQL only. Deployment stays blocked until the pre-apply checklist runs on the real project.
8. **Concurrent reservations are database-test-only** — no public reservation route until S6.

## 9. Next phase — first actions (ready-to-use S6 prompt)

> Implement S6 (cart, wishlist, coupons, checkout, orders) on branch `backend-implementation`, starting from `docs/handoff/phase-6-s5-implementation.md`. Read `docs/backend/04-implementation-slices.md` §S6 and §S7, the cart/checkout and orders contracts, `docs/backend/01-invariants-and-concurrency.md` (RACE-03, RACE-04, RACE-07, RACE-09, RACE-10, RACE-14), and `docs/backend/architecture/03-transactions-and-concurrency.md` first. Call the internal `ReserveStockCommand`, `ConfirmStockReservationCommand` and `ReleaseStockReservationCommand` use cases instead of writing stock SQL again; they must keep the `IInternalSystemRequest`/permission boundary (no HTTP route may reserve stock directly except through checkout). The payment provider is still undecided (OD-03): model cash on delivery and bank transfer, keep the card flag off, and do not invent a provider flow. A webhook route needs a rate-limit policy decision before S8, so record it as an open decision if S6 touches it. Put every new table in the same migration as its RLS, update `database-test-baseline.txt` deliberately, run the quality gate twice on a disposable PostgreSQL, repeat the smoke run style (real API, real database, redacted output), then write `docs/handoff/phase-6-s6-implementation.md` in the 10-section format and append it to `docs/handoff/README.md`. Do not touch the frontend apps. Do not apply anything to Supabase.

## 10. Handoff acceptance checklist

- [x] Both smoke-run defects reproduced, fixed, proven to fail without the fix, and covered by tests that resolve the real layer.
- [x] Every S5 write route asserted to answer with the stored row.
- [x] Every S5 vendor route has 401, wrong-role and tenant/pause coverage.
- [x] Write rate limit proven on an S5 write route.
- [x] Real-PostgreSQL concurrency tests named in the progress log.
- [x] Verification-code logging refused in Production; settings verified false.
- [x] Extended smoke run on a fresh database with redacted output; server and database stopped; temp files deleted.
- [x] Build 0/0, full suite twice (337/337), no model drift, baseline 58.
- [x] Totals and coverage checked against the route guard, the schema guard, the migration folder and `docs/api/endpoint-registry.md`.
- [x] CI not executed and nothing applied to Supabase, stated here.
- [x] Ready-to-use S6 prompt included.
