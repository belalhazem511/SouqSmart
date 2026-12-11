# Phase 6 — S5 progress log (resume point)

Status: **PART A COMPLETE · PART B IN PROGRESS** · Date: 2026-12-10 · Branch: `backend-implementation` (renamed from `backend-implemenation` in A1, local only, not pushed)

Baseline at start: build 0/0, 279 tests, 65 routes, 34 tables, 5 migrations, clean tree.
Now: build 0/0, **286 tests** (247 http/domain + 39 database), **65 routes** (S5 routes not added yet), **40 tables**, **7 migrations**.

## Owner decisions recorded as CLOSED

1. **No migration is applied to Supabase now.** Blocked until the RLS migration (A3) and the extension check (A4) are done and the owner approves in a separate task. The agent never touched the real database.
2. **Offer fields on S4 create/update keep `400 OFFERS_NOT_AVAILABLE`** until Part B replaces it with the real offer write. Part B has **not** replaced it yet.
3. **Import rows stay in the request body** until OD-25 (storage) closes — accepted.
4. **Rate limits are built now (A5), not S13.** Debt rule: no public deployment before RLS and rate limits are verified on Supabase.

## PART A — DONE and verified

| Task | State | Evidence |
|---|---|---|
| A1 branch rename | done | `git branch -m backend-implementation`; the remote tracking branch keeps its old name until the owner pushes |
| A2 CI review | reviewed **statically, not executed** | `.github/workflows/api.yml`: SDK from `apps/api/global.json` (matches the pin), PostgreSQL service present, database baseline gate enforced, filters match the local commands. One defect fixed: service image `postgres:17-alpine` → `postgres:16-alpine` (repo pins 16; local verification is 16.4) |
| A3 RLS | done | migration `20261210133619_EnableRowLevelSecurity`: RLS on every public table incl. `__EFMigrationsHistory`, guarded `DO` block revoking `anon`/`authenticated` on tables, sequences, functions and default privileges; `RowLevelSecurityTests` (3 tests, one proves the guard detects an uncovered table); convention in `AGENTS.md` + `03-architecture-decisions.md`; pre-apply checklist in `supabase-connection.md` |
| A4 extension/search_path | done, **verified** | reproduced the Supabase layout on PostgreSQL 16.4: `pg_trgm` in schema `extensions`, role `search_path = "$user", public, extensions`; all migrations applied from zero and **39/39 database tests passed**. Control run with `search_path = public` fails with `operator class "gin_trgm_ops" does not exist`. No code change was needed; the requirement is documented as a pre-apply step |
| A5 rate limits | done | `PublicRateLimiting.cs` + config in `appsettings.json`: `catalog-search` (60/min burst 120, per address), `catalog-read` (300/600 per address), `authenticated-write` (120/240 per user), per-caller global fallback (600/1200), health exempt; same `429 RATE_LIMITED` envelope + `Retry-After`; 4 tests (third search 429, another caller unaffected, health exempt, writer over budget 429) |

Part A commits: `b80e2d4` (ci), `e6550a2` (RLS + A4 docs), `5286ce3` (rate limits), plus `89b900b` (this plan).

## PART B — IN PROGRESS (resume here)

Done and committed (`d07440f`):
- 6 domain entities (`SellerOffer`, `Inventory`, `InventoryTransaction`, `InventoryReservation`, `StockAlert`, `CommissionRule`) and `OffersEnums.cs`.
- EF configurations with INV-13/INV-14/INV-16 constraints, the A-8 `(expires_at) WHERE status='Active'` index and the idempotency-key partial unique.
- Migration `20261210134712_OffersInventoryAndReservations`: 6 tables, the ledger **append-only trigger**, RLS on all 6 new tables in the same migration.
- Error codes/messages (`PRODUCT_NOT_PUBLISHED`, `SELLING_PAUSED`, `STOCK_CORRECTION_BELOW_RESERVED`, `INSUFFICIENT_STOCK`, `STOCK_ALERT_EXISTS`) with status mapping; schema guard 40 tables; migration-count guards 7; RLS guard green.

Written but **not wired** (compiles, 0 warnings):
- `Application/Common/Abstractions/IOffersStore.cs` (offer/inventory read + write port, public offer projection).
- `Application/Common/Abstractions/IStockStore.cs` (atomic reserve/release/confirm/expire/record-stock contract).
- `Infrastructure/Persistence/Stores/OffersStore.cs` (EF port: vendor-scoped reads, public active-offer projection).

Not started:
- `OffersStore` registration in `DependencyInjection.cs`; `StockStore` (the conditional-SQL implementation of `IStockStore`, incl. `UPDATE … WHERE quantity_on_hand - quantity_reserved >= n`, the release/confirm/expire CTEs, and the ledger rows in one transaction).
- Handlers: `Features/Catalog/Offers/{VendorOffers,VendorInventory,ProductOffers,StockAlerts,SellingStatus}.cs` + DTOs; the internal reservation use case S6 will call.
- Controllers/routes (9): `VendorOffersController`, `VendorInventoryController`, `GET /products/{id}/offers`, `POST /products/{id}/stock-alerts`, `PATCH /vendor/selling-status`. Route guard 65 → 74.
- Catalog carry-overs: `price_asc`/`price_desc` back in `CatalogFiltering.Sorts`; `priceFrom`/`priceTo`/`offerCount`/`inStock`/`availableQuantity` wired to offers+inventory (no N+1); `POST`/`PATCH /vendor/products` writing the offer + initial stock in one transaction (removing `400 OFFERS_NOT_AVAILABLE`).
- Tests: `S5/{S5TestHost,VendorOfferTests,VendorInventoryTests,ProductOffersTests,ReservationRaceTests,SellingStatusTests}.cs`, `S5/Database/{OffersConstraintTests,...}` incl. the 50-concurrent-reservations-on-10 race; baseline update.
- Smoke run (real API + curl/PowerShell) and `phase-6-s5-implementation.md`.

Resume order: `StockStore` → register both stores → handlers → controllers → catalog wiring → tests → smoke → handoff.

## Quality gate at this pause

- `dotnet build apps/api/SouqSmart.slnx -c Release` → **0 warnings, 0 errors**.
- Full suite on the disposable PostgreSQL → **286 passed, 0 failed**.
- `dotnet ef migrations has-pending-model-changes` → clean (checked after the S5 migration was added).
- `git status` clean after the pause commit.
- CI **not executed**; nothing applied to Supabase.

## Follow-up (2026-12-10, later session)

Catalog wiring and the offer write are done: `priceFrom`/`priceTo`/`sellerCount`/`inStock`/`variants[].availableQuantity`, `price_asc`/`price_desc`, and `POST`/`PATCH /vendor/products` writing the offer plus opening stock in one save. `OFFERS_NOT_AVAILABLE` is removed everywhere. 296 tests pass (49 database). Still open: HTTP-level cross-tenant tests for the new routes, and the smoke run.

## Follow-up 2 (2026-12-10)

`offerCount` on the vendor product list now counts this company's non-archived offers (one query per page, and in the create/update responses). The snapshot catalog host reads the offers the vendor routes write, so `S5/ProductPriceHttpTests` drives the real API: create offers over HTTP, then read `/api/v1/products` for `priceFrom`, `priceTo`, `inStock`, `sellerCount` and both price sorts. 297 tests pass.

## Follow-up 3 (2026-12-10) — RACE-02 confirm boundary

Found during the S5 resume audit: `StockStore.ConfirmReservationAsync` claimed an `Active` hold without checking `expires_at > now`, so a payment arriving after the TTL but before the 30-second sweeper could still consume stock. The design (RACE-02) requires both predicates. The claim is now `WHERE id = … AND status = 'Active' AND expires_at > {now}`.

Database tests added (`S5/Database/StockStoreTests`, S5 count 13 → 16, total 49 → 52):

- `An_idempotency_key_returns_the_same_hold_and_reserves_once` — a retried hold is the same hold and the units are reserved once.
- `A_hold_past_its_ttl_is_refused_before_the_sweeper_runs` — confirm after the TTL fails while the row is still `Active`; the sweep releases it afterwards.
- `Confirm_and_expire_racing_have_exactly_one_winner` — payment and sweep run concurrently at the boundary; exactly one settles the hold and the stock stays consistent.
- `Fifty_concurrent_reservations_on_ten_units_succeed_exactly_ten_times` now counts only its own inventory, because the shared fixture also holds the idempotency test's live reservation.

Evidence: focused `StockStoreTests` **11/11**; Release build **0 warnings / 0 errors**; full suite **300/300** (52 database).

Commit: `704b78a` `fix(stock): refuse a confirmation after the hold expired`.

## Follow-up 4 (2026-12-10) — S5 HTTP security tests

The 9 S5 routes now have HTTP-level coverage on the snapshot host. Before the tests could exist, `PATCH /vendor/inventory/{id}` was unreachable because no test host registered `IStockStore`, and the in-memory offers port did not model company status or the public projection.

Test support (not production behaviour):

- `S5/InMemoryStockStore.cs` — the snapshot `IStockStore`: a hold needs free stock, a confirm refuses an expired hold (mirrors RACE-02), a release settles once, and a correction below reserved returns `null` so the handler answers 409.
- `S5/InMemoryOffersStore.cs` — company lookup, a real `FindPurchasableOfferAsync` (active offer + published product + active variant + approved/unpaused company + inventory), and a public list that hides unapproved/paused companies; the stock-alert lookup now matches the EF store's normalized e-mail.
- `S3/S3TestHost.cs` registers `IStockStore` and constructs the offers store with the company lookup; `S4/S4TestHost.cs` is unsealed so the tight rate-limit host can derive from it.

Production change, one rule, more specific code: `OffersSupport.RequireSellerAsync` now resolves the company through the read gate and then applies the write checks itself, so an approved but paused company receives `403 SELLING_PAUSED` (the code the offer contract documents) instead of the broader `403 COMPANY_NOT_ACTIVE`. Membership, approval and pause are all still enforced; no check was removed.

Tests added (18):

- `S5/VendorOfferHttpSecurityTests` (7) — foreign offer absent from the list and PATCH/archive 404 with a body identical to a missing id; anonymous 401 and customer 403; unapproved company reads but cannot write (`COMPANY_NOT_ACTIVE`); paused company reads but offer/stock writes are `SELLING_PAUSED`; duplicate variant 409; offer on a draft product 409 `PRODUCT_NOT_PUBLISHED`; the write bucket answers 429 `RATE_LIMITED` with `Retry-After`.
- `S5/VendorInventoryHttpSecurityTests` (5) — foreign inventory absent and PATCH 404 with missing-row parity; unapproved/paused cannot write; a correction below reserved is 409 `STOCK_CORRECTION_BELOW_RESERVED` with no ledger row; a successful adjustment writes exactly one ledger row.
- `S5/PublicOfferHttpTests` (6) — public list is cheapest first, `inStockOnly` filters, variant filter, paused company disappears from the public list while its vendor row remains; anonymous stock alert 201, duplicate 409 `STOCK_ALERT_EXISTS`, missing contact 400, in-stock 409 `CONFLICT`, cross-product 404.

Evidence: focused S5 HTTP classes **18/18**; S5 non-database **23/23**; Release build **0 warnings / 0 errors**; full suite **318/318** (52 database).

Remaining: protection-removal matrix, smoke run, final quality gate and honest S5 handoff. Next step: run the protection-removal matrix.

Divergences: none. HTTP-level concurrent reservations remain database-test-only (no reservation route until S6), as planned.

Commit: `7c0f6a9` `test(s5): cover the offers and stock routes over http`.

## Follow-up 5 (2026-12-10) — protection-removal matrix

Each protection was removed on its own, the proving test was run against a fresh disposable database (or the snapshot host for the rate limit), and then the protection was restored and the same test was run again. Every removal produced the expected failure; every restore produced a pass. `git status` was clean after the matrix, so no protection is left removed.

| Protection | Where it was removed | Test run | Result removed → restored |
|---|---|---|---|
| Conditional reserve (`quantity_on_hand - quantity_reserved >= n`) | `StockStore.CreateReservationAsync` | `Fifty_concurrent_reservations_on_ten_units_succeed_exactly_ten_times` | failed → passed |
| Idempotency pre-check | `StockStore.CreateReservationAsync` | `An_idempotency_key_returns_the_same_hold_and_reserves_once` | failed (retry hit the unique key) → passed |
| Conditional decrement (`>= reserved`, `>= 0`) | `StockStore.TryRecordStockAsync` | `Concurrent_decrements_never_go_below_zero` | failed → passed |
| Confirm boundary `expires_at > now` (RACE-02) | `StockStore.ConfirmReservationAsync` | `A_hold_past_its_ttl_is_refused_before_the_sweeper_runs` | failed (`True` instead of `False`) → passed |
| Release claim `status = 'Active'` | `StockStore.ReleaseSql` | `A_release_is_idempotent_and_frees_the_stock_once` | failed → passed |
| Ledger append-only trigger | migration `OffersInventoryAndReservations` | `The_ledger_is_append_only_and_reconciles_with_the_on_hand_count` | failed (no exception on UPDATE) → passed |
| Company scope on vendor offer read | `OffersStore.FindVendorOfferAsync` | `Another_company_cannot_read_or_find_the_offer_or_its_stock` | failed (foreign row returned) → passed |
| Write rate limit | `[EnableRateLimiting]` on `VendorOffersController` | `The_offer_write_budget_is_enforced_with_the_shared_envelope` | failed (200 instead of 429) → passed |

Evidence after restore: S5 database suite **16/16**; working tree clean. Next step: smoke run on the disposable cluster.

## Follow-up 6 (2026-12-11) — smoke defect 1: stale inventory response

`PATCH /vendor/inventory/{id}` answered with the quantity from before the change (`5` while the row was `10`). The stock write is conditional SQL, which the EF change tracker never sees; `OffersStore.FindInventoryAsync` loaded the row tracked, so the handler's final read returned the cached, pre-update entity.

Fix: `FindInventoryAsync` now reads with `AsNoTracking()`; the threshold path still uses the tracked `FindInventoryByOfferAsync`, so the only mutation that needs tracking keeps it.

Tests added (7):

- `S5/Database/VendorWriteResponseTests` (2, real PostgreSQL): drives the real `UpdateVendorInventoryHandler` through real `OffersStore` + `StockStore` and asserts the response equals a fresh database read (quantity, reserved, available, xmin version), exactly one new ledger row, and a ledger sum equal to on-hand; the second test covers `setQuantity` with a threshold change.
- `S5/VendorWriteResponseTests` (5, snapshot host): "response equals stored row" for offer create, offer update, archive, stock adjust and the product create that writes an offer plus opening stock.

The real-PostgreSQL test was run with the fix removed: `Expected response.QuantityOnHand to be 9 ... but found 4` — the old behaviour. Fix restored, same test passes.

Evidence: build 0 warnings / 0 errors; full suite **325/325** (54 database); baseline 52 → 54.

## Follow-up 7 (2026-12-11) — smoke defect 2: the expiry worker could not run

`ReservationExpiryService` sent `ExpireReservationsCommand` through MediatR. The authorization behavior runs first and needs a caller; a background worker has none, so every sweep threw `UnAuthorizedException` and no hold was ever released.

Fix: an explicit internal path. `IInternalSystemRequest` is a compile-time marker that the authorization behavior accepts without a caller. Only `ExpireReservationsCommand` implements it, and `InternalSystemRequestTests` (2) fails if another request takes the marker or if any controller accepts or returns one. No route, header or body can select it.

The sweep now also matches the design doc more closely:

- releases the reserved units with a guarded `quantity_reserved >= qty` update and writes **one** ledger `Release` row per release. The row has delta 0 because on-hand does not change, so `sum(delta) = on-hand` still holds;
- settles each reservation in its own transaction, so one bad row is reported in `ExpirySweepResult.FailedReservationIds` and the rest of the batch still runs;
- keeps the `Active` + `expires_at <= clock` claim, so a confirmed hold is never released (RACE-02) and a second pass does nothing (RACE-17);
- the hosted service backs off 30 s → 60 s → 120 s (cap 5 min), logs once per failure streak, logs one warning per failing reservation id (never once per tick), and never crashes the host.

Why the old tests missed it: every stock test called `StockStore.ExpireDueReservationsAsync` directly. The broken layer was the hosted service → MediatR → authorization pipeline, which no test resolved.

Missing layer added (`S5/Database/ReservationExpiryServiceTests`, 4, real PostgreSQL): builds the real DI graph (application pipeline, EF stock store, real hosted service) with a controlled clock and proves: expired hold released with stock restored and one ledger row; non-expired hold untouched; second pass releases nothing; confirmed hold never released; ledger sum reconciles.

Proof against the old behaviour: with `IInternalSystemRequest` removed from the command, `The_hosted_service_releases_an_expired_hold_and_restores_the_stock` fails (nothing released); with the marker restored it passes.

Evidence: build 0 warnings / 0 errors; full suite **331/331** (58 database); baseline 54 → 58.

## Follow-up 8 (2026-12-11) — verification codes in logs

The smoke run enabled `Auth:LogVerificationCodes` to read an email code. The flag was unset everywhere (so false by default), but nothing stopped a production host from starting with it on. `appsettings.json` now states `"Auth": { "LogVerificationCodes": false }`, and `RegisterAllServices` throws at startup when the environment is Production and the flag is true. Development keeps the opt-in the smoke run needs.

Tests (`S1/VerificationCodeLoggingTests`, 3): production + flag → `InvalidOperationException`; development + flag starts and resolves the sender; the two committed settings files never enable the flag (read from the build output).

Evidence: focused tests 3/3; build 0 warnings / 0 errors.

## Follow-up 9 (2026-12-11) — remaining S5 access tests

The smoke run's gap list is now closed, and most of it already had coverage (recorded here so it is not re-written):

- cross-tenant, unauthenticated, wrong-role, paused-company and write-rate-limit tests for the offer and inventory routes: `S5/VendorOfferHttpSecurityTests` (7), `S5/VendorInventoryHttpSecurityTests` (5), `S5/PublicOfferHttpTests` (6), `S5/PublicRateLimitingTests` (4);
- concurrency on real PostgreSQL: `S5/Database/StockStoreTests` — `Fifty_concurrent_reservations_on_ten_units_succeed_exactly_ten_times`, `Concurrent_decrements_never_go_below_zero`, `A_release_is_idempotent_and_frees_the_stock_once`, plus the RACE-02 boundary and confirm/expire race.

New (`S5/S5RouteAccessTests`, 3): every S5 vendor route answers 401 without a session and 403 for a customer with no company context; pausing company A leaves company B fully able to write, while A's own offer write is `SELLING_PAUSED`.

Evidence: focused 3/3; build 0 warnings / 0 errors.

## Follow-up 10 (2026-12-11) — extended smoke run and S5 close

Fresh PostgreSQL 16.4 cluster (port 55434), new `souqsmart_smoke` database, all 7 migrations from zero, real API on port 4100 (`Reservations:Expiry:SweepSeconds=5` so one pass is observable). Redacted output:

```
register 201 · verify-email 200 · login 200 · switch-role Vendor 200
POST /vendor/products 201 (offerCount 1) ×2, then offers activated
price_asc : widget-two 80 | widget-one 120   inStock=true sellerCount=1
price_desc: widget-one 120 | widget-two 80
PATCH /vendor/inventory +5 → response quantityOnHand=10 ; database 10 ; ledger rows 2 ; sum 10
expired reservation seeded: before status=Active reserved=2 release_rows=0
after first sweep:          status=Expired reserved=0 release_rows=1 ; ledger sum=10 = on_hand
after second sweep:         status=Expired reserved=0 release_rows=1
UnAuthorizedException in log: 0 ; expiry sweep failures in log: 0
archive 200 → widget-two from=null inStock=false sellers=0 ; widget-one unchanged
pause 200 → write 403 SELLING_PAUSED → resume 200
anonymous /vendor/offers 401 ; /search first 429 at request 130 with Retry-After: 60
```

Server and database stopped, temporary files deleted (`/d/tmp/s5smoke`, `/tmp/s5fix`).

Final gate: build 0 warnings / 0 errors; full suite **337/337 twice** (58 database); `has-pending-model-changes` clean; baseline file 58. CI not executed; nothing applied to Supabase.

`phase-6-s5-implementation.md` was rewritten in the 10-section format with both defects, the coverage table (74/150 routes, 40/74 tables, 7/12 migrations), the debt list and the ready-to-use S6 prompt. `docs/handoff/README.md` row 6.4 is now COMPLETE.

## Follow-up 11 (2026-12-11) — owner answers after S5 close

The owner answered the five questions at the S5 boundary:

1. The root `.env.example` change with Cloudinary values was **reverted**; the project has no Cloudinary dependency. No tracked file mentions Cloudinary. The values were never committed, but they existed in the working tree, so rotating that key and secret is still advisable.
2. `Souq-Smart-S5-Continuation-Handoff.md` stays **untracked**; the official handoff is `docs/handoff/phase-6-s5-implementation.md`.
3. OD-25 storage stays **closed for now**: uploads keep failing closed with `503 STORAGE_NOT_CONFIGURED`, and S6 keeps the documented SQL seeding step for smoke runs.
4. The expiry ledger row stays **delta 0** for S5 (one row per release, `sum(delta) = on-hand`); revisit only if S6 starts writing hold rows.
5. The S8 payment webhook will use a **provider-keyed bucket, 60/min, with the idempotent `(provider, provider_reference)` replay**; record it as decided when S8 starts.

`git status` after the revert shows only the untracked handoff copy.
