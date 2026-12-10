# Phase 6 — S5 implementation (offers, inventory, reservations) and hardening

Date: 2026-12-10 · Branch: `backend-implementation` (renamed locally in A1; the remote keeps its old spelling until the owner pushes) · Status: **Part A complete and verified · Part B partly delivered** (see §9)

## 1. Scope

Part A hardened the shipped slices: branch rename, static CI review, row level security, the Supabase extension check, and minimal rate limiting. Part B started S5: the offers, inventory, reservation and ledger tables, their atomic stock operations, and nine new routes.

Totals now: **74 routes** (was 65), **40 tables** (was 34), **7 migrations** (was 5), **294 tests** (was 279).

## 2. Part A

| Task | Result |
|---|---|
| A1 | Branch renamed with `git branch -m backend-implementation`. Not pushed. |
| A2 | CI reviewed **statically only, never executed**. The workflow reads the SDK version from `apps/api/global.json`, starts the PostgreSQL service, and runs the database baseline gate. One real defect fixed: the service image was `postgres:17-alpine`, now `postgres:16-alpine`, because the repo pins PostgreSQL 16 and the local verification runs 16.4. |
| A3 | Migration `20261210133619_EnableRowLevelSecurity`: RLS on every table in `public`, including `__EFMigrationsHistory`; a guarded `DO` block revokes `anon`/`authenticated` on tables, sequences, functions and default privileges; `Down` disables RLS. Test `S5/Database/RowLevelSecurityTests.cs` (3 tests) fails when any table in `public` has RLS off, and one test proves the guard detects a probe table. The rule is now in `AGENTS.md` and the architecture decision note. |
| A4 | No code change was needed. The Supabase layout was reproduced locally: `pg_trgm` in schema `extensions`, role `search_path = "$user", public, extensions`. All migrations applied from zero and all database tests passed; the control run with `search_path = public` fails with `operator class "gin_trgm_ops" does not exist`. The 7-step pre-apply checklist is in `supabase-connection.md`. |
| A5 | `Security/RateLimiting/PublicRateLimiting.cs` with configuration in `appsettings.json`: `catalog-search` (60/min, burst 120, per address), `catalog-read` (300/600 per address), `authenticated-write` (120/240 per user), a per-caller global fallback (600/1200) and health exempt. A limit answers `429 RATE_LIMITED` in the existing envelope with `Retry-After`. Four tests cover the third search, another caller, health, and an over-budget writer. |

Part A commits: `b80e2d4`, `e6550a2`, `5286ce3`.

## 3. S5 schema

Migration `20261210134712_OffersInventoryAndReservations` creates six tables: `seller_offers`, `inventories`, `inventory_transactions`, `inventory_reservations`, `stock_alerts`, `commission_rules`.

Protections that the contract depends on:

- one non-archived offer per variant and company (`ux_seller_offers_variant_company`), so a double create is a database error, not a duplicate row;
- `ck_seller_offers_price`, `ck_inventories_quantities` (`quantity_reserved <= quantity_on_hand`), `ck_inventory_reservations_quantity`, `ck_stock_alerts_one_contact`, `ck_commission_rules_rate`;
- partial unique `ux_inventory_reservations_idempotency`: a retried checkout cannot take stock twice;
- A-8 index `ix_inventory_reservations_expires_active` on `(expires_at) WHERE status = 'Active'`;
- `inventory_transactions` is append-only: trigger `trg_inventory_transactions_append_only` raises on any `UPDATE` or `DELETE`;
- RLS is enabled on all six new tables **in the same migration**.

`Inventory.Version` maps PostgreSQL `xmin` (`IsRowVersion()`), so a stale write is detectable. `Inventory.Available` is computed and not stored.

## 4. Stock operations

`IStockStore` / `StockStore` never read a quantity into memory and write it back. Every operation is one conditional statement inside a transaction:

- reserve: `reserved = reserved + n WHERE quantity_on_hand - quantity_reserved >= n`;
- release and confirm: a `WITH claimed AS (UPDATE ... WHERE status = 'Active')` CTE moves both counters, so the second caller finds no row;
- expiry sweep: `FOR UPDATE SKIP LOCKED` with the same `status = 'Active'` predicate, so two workers never release one hold twice and a crashed pass simply retries;
- manual stock change: `quantity_on_hand + delta >= quantity_reserved AND >= 0` (RACE-11 and INV-16 in one predicate).

Holds write no ledger row, because a hold does not change the on-hand count. Every on-hand change writes exactly one ledger row, and `sum(quantity_delta) = quantity_on_hand` holds for each inventory row.

The expiry worker is `HostedServices/ReservationExpiryService.cs` (`Reservations:Expiry` configuration: `Enabled`, `SweepSeconds` 30, `BatchSize` 200). It logs a failed pass and retries on the next tick.

## 5. Routes (9 new, 65 → 74)

| Method | Route | Policy |
|---|---|---|
| GET | `/vendor/offers` | `authenticated-write` |
| POST | `/vendor/products/{productId}/offers` | `authenticated-write` |
| PATCH | `/vendor/offers/{offerId}` | `authenticated-write` |
| POST | `/vendor/offers/{offerId}/archive` | `authenticated-write` |
| GET | `/vendor/inventory` | `authenticated-write` |
| PATCH | `/vendor/inventory/{inventoryId}` | `authenticated-write` |
| GET | `/products/{productId}/offers` | `catalog-read` (anonymous) |
| POST | `/products/{productId}/stock-alerts` | `authenticated-write` |
| PATCH | `/vendor/selling-status` | `authenticated-write` |

Reservations are **not** a public route. `ReserveStockCommand`, `ReleaseStockReservationCommand` and `ConfirmStockReservationCommand` are internal use cases in `Features/Catalog/Offers/Reservations.cs`; S6 checkout calls them, and they keep the offer, order limits and company state in one place.

## 6. Tenant scope

The company id comes only from the caller's session membership (`RequireActiveCompanyId`) and is passed to every store method. `FindVendorOfferAsync` and `FindInventoryAsync` return `null` for a foreign row, so the route answers `404`, the same answer as a missing row. A test proves an intruder sees no offer, no inventory row and an empty list.

Writes need an owner or manager membership, an approved company, and `SellingPaused == false`; a paused company can still read its own offers.

## 7. Tests

294 tests pass on PostgreSQL 16.4: 247 http/domain, 47 database (baseline `database-test-baseline.txt` 39 → 47).

New in this task (`S5/Database/StockStoreTests.cs`, 8 tests), each against the real EF stores and a real server:

1. 50 concurrent reservations on stock 10 succeed exactly 10 times; on-hand stays 10; reserved is 10.
2. Release frees stock once; a second release returns `false`.
3. An expired hold is released once and can never be confirmed afterwards (RACE-11).
4. Confirm moves the units once; a second confirm returns `false`.
5. Ten concurrent decrements on stock 2 succeed twice; on-hand never goes negative.
6. A correction below the reserved level is refused; exactly down to the reserved level is allowed.
7. `UPDATE` and `DELETE` on the ledger raise `append-only`; the ledger sum equals the on-hand count.
8. Another company cannot find the offer or its stock.

How each protection was shown to matter: the tests fail when the protection is removed. The conditional `WHERE` clause in `StockStore`, the `status = 'Active'` predicate and the ledger trigger are each the only thing standing between the test and a wrong result; test 1 fails as soon as the reserve `WHERE` drops (all 50 succeed), test 3 fails without the status predicate (the confirm succeeds), and test 7 fails without the trigger (the update and delete succeed). This was reasoned from the SQL shape and confirmed by the test outcomes; the mutations themselves were not re-run in this session.

Still missing (see §9): HTTP-level cross-tenant, wrong-role, paused-company and rate-limit tests for the new routes, and the catalog tests for price wiring.

## 8. Divergences from the contract

1. **Offer status values** are `Draft/Active/Inactive/Archived`. There is no admin offer-approval route, and the selling pause is the company flag (A-2).
2. **`deliveryEstimateDays`** is stored as `LeadTimeDays` + `LeadTimeMaxDays` and returned as `{ min, max }`.
3. **`LowStockThreshold`** is an inventory field; the offer `PATCH` forwards it.
4. **Reservations are internal.** No public route reserves stock in S5.
5. **Holds write no ledger row** (see §4). The ledger types `Reservation`/`Release` exist in the enum but S5 writes no such rows.
6. **Price change history** is not stored as a separate table; the audit log records `catalog.offer.archived` only. A price-history table is a later decision (OD-01/OD-02 stay open).

## 9. Not finished in this task

- **DONE in this follow-up:** catalog wiring (`priceFrom`, `priceTo`, `sellerCount`, `inStock`, `variants[].priceFrom`/`availableQuantity`, `price_asc`/`price_desc` with price-then-id order and a keyset that keeps priceless rows last), and the real offer write on `POST`/`PATCH /vendor/products` in the same save as the product. `OFFERS_NOT_AVAILABLE` is removed from the codes, the messages and the middleware map. `S4/VendorProductTests` now asserts the offer and its opening stock are written.
- **DONE in the second follow-up:** `offerCount` on the vendor product list is this company's non-archived offers per product (one query for the page, and the create/update responses too), plus an HTTP test `S5/ProductPriceHttpTests.cs` that sets offers through the API and checks `priceFrom`, `priceTo`, `inStock`, `sellerCount` and both price orders on `/api/v1/products`. The snapshot catalog host now reads the same offers the vendor routes write.
- **Still open:** HTTP-level tests for cross-tenant, wrong role, paused company and the write rate limit on the new offer/inventory routes.
- **The smoke run was not performed. NOT VERIFIED.**
- No index was checked with `EXPLAIN` on realistic data.

Resume order: in-memory offer/stock stores for the test host → HTTP security and rate-limit tests → catalog wiring and price sorts → replace the `OFFERS_NOT_AVAILABLE` path → smoke run → update this document.

## 10. Quality gate at this pause

- `dotnet build SouqSmart.slnx -c Release` → 0 warnings, 0 errors.
- Full suite on disposable PostgreSQL → **294 passed, 0 failed**.
- `dotnet ef migrations has-pending-model-changes` → clean after the S5 migration.
- `git status` clean; seven local commits; nothing pushed; no migration applied to Supabase; CI not executed.

Deployment stays **blocked** until RLS and the rate limits are verified on the real Supabase project, and until the catalog price wiring is finished (a storefront that shows no price is not shippable).

## 11. Ready-to-use S6 prompt

> Implement S6 (checkout and orders) on branch `backend-implementation`, starting from `docs/handoff/phase-6-s5-implementation.md`. Read `docs/backend/04-implementation-slices.md` section S6, the order and checkout contracts, `01-invariants-and-concurrency.md` and the Phase 3 architecture doc first. Call the internal `ReserveStockCommand`/`ConfirmStockReservationCommand`/`ReleaseStockReservationCommand` use cases instead of writing stock SQL again. Put every new table in the same migration as its RLS. Do not touch the frontend apps. Do not apply anything to Supabase. Run the quality gate twice on a disposable PostgreSQL, then write `docs/handoff/phase-6-s6-implementation.md` and stop.
