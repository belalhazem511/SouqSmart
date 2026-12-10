# Phase 6 — S5 progress log (resume point)

Status: **IN PROGRESS** · Date: 2026-12-10 · Branch: `backend-implementation` (renamed from `backend-implemenation` in A1) · Base commit: `14df192`

Baseline confirmed before any change: build 0/0, **279 tests**, 65 routes, 34 tables, 5 migrations, clean tree (route/table/migration counts come from the guard tests).

## Decisions closed by the owner (record in the handoff)

1. **No migration is applied to Supabase now.** `CatalogGovernance` and every earlier migration stay unapplied until the RLS migration (A3) and the extension check (A4) are done and the owner approves in a separate task. The agent never contacts the real database.
2. **Offer fields on S4 create/update keep `400 OFFERS_NOT_AVAILABLE`** until S5 replaces them with the real write (done in Part B).
3. **Import rows stay in the request body** until OD-25 (storage) closes.
4. **Rate limits are built now (A5), not in S13.** Debt rule: no public deployment before RLS and rate limits are verified.

## Change plan — PART A (housekeeping and hardening)

Task: branch rename, CI review, RLS, Supabase extension check, minimal rate limiting.
Feature / owner: Platform (database security, CI, HTTP edge), backend only.
Requirement: the owner's instruction block of 2026-12-10, Part A (A1…A5).

Files:
- A1 — no file. `git branch -m backend-implementation` (local only, not pushed).
- A2 — MODIFY `.github/workflows/api.yml` — service image to `postgres:16-alpine` so the CI database matches the pinned PostgreSQL 16 of the repo and the local verification; nothing else changes (SDK pin, database gate and filters already correct).
- A3 — CREATE `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Migrations/<ts>_EnableRowLevelSecurity.cs` (+ designer, snapshot) — enable RLS on all 34 tables and `__EFMigrationsHistory`, no policies; guarded `DO` block revoking from `anon`/`authenticated` when those roles exist; revoke on sequences and functions. CREATE `apps/api/tests/SouqSmart.Tests/S5/Database/RowLevelSecurityTests.cs` — fails if any public table has `relrowsecurity = false`, plus a probe that proves the guard detects an uncovered table. MODIFY `AGENTS.md`, `docs/backend/architecture/03-architecture.md`, `docs/database/supabase-connection.md` — the per-migration RLS convention and the pre-apply checklist. MODIFY `apps/api/tests/SouqSmart.Tests/{S2,S3,S4}/Database/*.cs`, `database-test-baseline.txt` — migration count 5 → 6.
- A4 — likely no production code change (verification + documentation); if the reproduction fails, CREATE one migration `HardenSearchPath` with schema-qualified operator class / function `SET search_path`. MODIFY `docs/database/supabase-connection.md`.
- A5 — CREATE `apps/api/src/Presentation/SouqSmart.API/Security/RateLimiting/PublicRateLimiting.cs` — the catalog-read, catalog-search, authenticated-write and global-fallback policies, all from configuration. MODIFY `AuthRateLimiting.cs` (shared options/envelope reuse) if needed, `Extensions.cs`/`DependencyInjection.cs` (register, global limiter, health exemption), the controllers that carry a policy, `appsettings*.json`. CREATE `apps/api/tests/SouqSmart.Tests/S5/PublicRateLimitingTests.cs`. MODIFY the debt list docs.

Verification: build 0/0 after each commit; full suite twice on the disposable PostgreSQL; `has-pending-model-changes` clean; RLS guard test green; the 429 tests green.

Out of scope: any Supabase contact, RLS policies (deny-all by design), CI execution.

## Change plan — PART B (S5 offers, inventory, reservations)

Task: implement S5 only — 9 routes (65 → 74), 6 tables (34 → 40), one migration `OffersInventoryAndReservations`.
Feature / owner: Sales + Stock + Finance (commission read), backend only.
Requirement: `04-implementation-slices.md` §S5, `contracts/vendor-catalog.md` offers/inventory, `contracts/catalog.md` `GET /products/:id/offers` and stock alerts, INV-13…INV-17, RACE-01/RACE-11, A-8.

Files:
- CREATE `apps/api/src/Core/SouqSmart.Domain/Enums/OffersEnums.cs` — `OfferStatus`, `InventoryReason`, `ReservationStatus`, `StockAlertStatus`.
- CREATE `apps/api/src/Core/SouqSmart.Domain/Entities/{SellerOffer,Inventory,InventoryTransaction,InventoryReservation,StockAlert,CommissionRule}.cs`.
- MODIFY `Domain/Entities/Product.cs` (offer publish guard reads product status), `Domain/Localization/{ErrorCodes,ErrorMessages}.cs`, `Domain/Security/Permissions.cs`.
- CREATE `apps/api/src/Core/SouqSmart.Application/Common/Abstractions/IOffersStore.cs` — port incl. conditional stock update and the reservation primitives.
- CREATE `apps/api/src/Core/SouqSmart.Application/Features/Catalog/Offers/{OffersDtos,VendorOffers,VendorInventory,ProductOffers,StockAlerts,SellingStatus,ReservationService}.cs`.
- MODIFY `Features/Catalog/{CatalogFiltering,CatalogProducts,CatalogStore port, CatalogMapping}.cs` — `price_asc`/`price_desc`, price/stock projection on catalog rows, offers count.
- MODIFY `Features/Catalog/Governance/VendorProducts.cs` — accept price/quantity and write the offer + initial stock in the same transaction (replaces `400 OFFERS_NOT_AVAILABLE`).
- CREATE `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Configurations/OffersConfigurations.cs` — 6 mappings, checks `price > 0`, `compare_at_price > price`, `min_order_quantity >= 1`, `quantity_reserved <= quantity_on_hand`, `>= 0`, row version, partial uniques, the A-8 expiry index.
- CREATE `Persistence/Migrations/<ts>_OffersInventoryAndReservations.cs` (+ designer, snapshot) — RLS enabled on the 6 new tables in the same migration.
- CREATE `Persistence/Stores/OffersStore.cs`; MODIFY `Persistence/Stores/CatalogStore.cs` (price join, no N+1), `DependencyInjection.cs`.
- CREATE `Presentation/Controllers/{VendorOffers,VendorInventory}Controller.cs`; MODIFY `ProductsController.cs` (`GET /products/:id/offers`, `POST /products/:id/stock-alerts`), `VendorController.cs` (`PATCH /vendor/selling-status`).
- CREATE tests `tests/SouqSmart.Tests/S5/{S5TestHost,VendorOfferTests,VendorInventoryTests,ProductOffersTests,ReservationConcurrencyTests,SellingStatusTests}.cs` and `S5/Database/{OffersConstraintTests,ReservationRaceTests}.cs`; MODIFY `S1/SchemaAndRoutesTests.cs` (40 tables, 74 routes, later-slice guard → S6), `database-test-baseline.txt`.

Existing code to reuse: `GovernanceSupport.RequireCompanyAsync`, `ICallerContextAccessor`, `IRequirePermission`/`IAnonymousRequest`, `AuditLog.Record`, `Notification.Create`, `CatalogFiltering`/`CatalogMapping`, `UniqueViolationMapper`, the rate-limit attributes from A5.

Dependencies / API / DB / security impact: 6 new tables and their constraints/indexes; new routes under `/vendor/offers`, `/vendor/inventory`, `/vendor/selling-status`, `/products/:id/offers`, `/products/:id/stock-alerts`; price/stock columns join the public catalog response (no schema change to S3 tables); no commission or tax constant.

Verification: build 0/0, full suite twice on the disposable PostgreSQL, RLS guard green, concurrency tests with real parallel requests, smoke run with the real API, `has-pending-model-changes` clean.

Out of scope: cart, checkout, orders (S6); the reservation expiry worker (S7) — only the table, index and the internal release/confirm use case; coupon; commission editing; PA-51…PA-53.

## Commits (planned)

Part A: A1+A2 `ci:`/`chore:` → A3 `feat(backend): enable row level security` → A4 (only if a fix is needed) → A5 `feat(api): rate limit the public and vendor surfaces` → docs.
Part B: domain+EF+migration → use cases+store → controllers/routes → tests → docs/handoff.

## Progress

- [x] Step 0 orientation; baseline confirmed (279 tests, build 0/0).
- [x] A1 branch renamed to `backend-implementation` (local, not pushed).
