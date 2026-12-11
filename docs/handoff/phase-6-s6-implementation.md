# Phase 6 — S6 implementation (cart, wishlist, coupons)

Date: 2026-12-11 · Branch: `backend-implementation` · Status: **COMPLETE** (S5 accepted before it) · Next phase: **S7 (not started)**

## 1. Phase identity and status

| Field | Value |
|---|---|
| Phase | 6 — S6 cart, wishlist and coupon application |
| Status | COMPLETE. Ten routes delivered, five tables in one migration, tests, smoke run and gate green |
| Slice authority | `docs/backend/04-implementation-slices.md` §S6: 10 routes, 5 tables, one migration `CartWishlistAndCoupons` |
| Sessions | 2026-12-11 |
| Branch | `backend-implementation` (local; nothing pushed) |
| Base | `e1e6ffe` (S5 closed) — 337 tests, 74 routes, 40 tables, 7 migrations |
| Commits | `88a33e3` plan · `4b7b2f2` schema + ports · `e1ddc13` routes · `4b296d9` tests · `e18eac0` behaviour fixes · the docs commit carrying this file |
| Next phase | S7 — checkout, orders and fulfilment (not started) |

Totals now: **84 routes**, **45 tables**, **8 migrations**, **360 tests** (295 HTTP/domain + 65 database), **0 warnings / 0 errors**.

## 2. Objective and acceptance criteria

| Criterion (slice document) | Result |
|---|---|
| A buyer assembles a cart (guest or user) | MET — guest cart keyed only by the httpOnly `ss_cart` token hash; user cart by the session user |
| Guest cart → login merge adds quantities once; a second merge is a no-op | MET — conditional `Active → Converted`; HTTP smoke showed `items=2` after the second merge; 20 parallel merges gave exactly one winner |
| An archived/unavailable offer shows a warning, not a silent removal | MET — `CART_ITEM_UNAVAILABLE` / `OUT_OF_STOCK` / `MIN_QUANTITY_NOT_MET` / `MAX_QUANTITY_EXCEEDED` / `PRICE_CHANGED` warnings; unavailable lines are never charged |
| A second coupon is refused (`COUPON_NOT_STACKABLE`); removal is idempotent | MET — HTTP tests and smoke; removing twice answers `200` |
| No cart route reserves stock | MET — no stock write is reachable from the cart; reservations stay S5/S7 |
| RLS on every new table in the same migration | MET — `RowLevelSecurityTests` passes over all 45 tables |
| Write rate limit from configuration | MET — `RateLimits:CartWrite` and `RateLimits:CouponApply`; a 429 carries `Retry-After` |
| Owner isolation | MET — a foreign cart is absent and a foreign wishlist row is `404`, never `403` |

### Scope boundary — what belongs to S7

The slice document puts checkout and orders in S7. These 12 routes are **not served** and were verified absent in the smoke run: `POST /checkout/validate`, `POST /checkout/shipping-options`, `POST /checkout/confirm`, `GET /orders`, `GET /orders/:id`, `GET /orders/:id/tracking`, `POST /orders/:id/cancel`, `GET /vendor/orders`, `GET /vendor/orders/:id`, `PATCH /vendor/orders/:id/status`, `GET /shipping/areas`, `GET /shipments/:id/tracking`.

The checkout-specific requirements in the brief therefore carry into S7 rather than being dropped: idempotent confirm with `IdempotencyRecord` (RACE-03), all-or-nothing reservation with release on failure, coupon redemption cap under 3N concurrency (RACE-08), unique order numbers under parallel checkouts (RACE-14), per-vendor split with immutable snapshots (INV-30…INV-38), parent-status derivation in the same transaction (INV-36), and cancel-restores-stock exactly once (RACE-17).

## 3. Deliverables

Domain

- `apps/api/src/Core/SouqSmart.Domain/Enums/ShoppingEnums.cs` — `CartStatus`, `CouponStatus`, `CouponDiscountType`.
- `.../Entities/Shopping.cs` — `Cart` (owner XOR, status, expiry, coupon), `CartItem` (one per offer, positive quantity, display snapshot), `WishlistItem` (one per user+variant, `PriceWhenAdded`).
- `.../Entities/Coupon.cs` — `Coupon` (code, status, caps, expiry, order-level discount) and `CouponUsage`.
- `.../Localization/ErrorCodes.cs`, `ErrorMessages.cs` — 11 new codes with English and Arabic messages.
- `.../Security/Permissions.cs` — `cart.read`, `cart.write`, `wishlist.read`, `wishlist.write`.

Application

- `Common/Abstractions/ICartStore.cs` — owner-scoped cart port, `CartOfferRow`, conditional merge.
- `Common/Abstractions/IWishlistStore.cs` — wishlist rows plus the price/stock reads.
- `Features/Shopping/CartDtos.cs` — the contract DTOs.
- `Features/Shopping/Cart.cs` — 7 use cases, `CartTokens.Hash`, `CartAccess` guards, `CartMapping` read model.
- `Features/Shopping/Wishlist.cs` — 3 use cases and the opaque cursor.

Infrastructure

- `Persistence/Configurations/ShoppingConfigurations.cs` — 5 tables and every constraint (XOR, one active cart per user, unique guest hash, unique `(cart, offer)`, coupon code, `(coupon, order)`).
- `Persistence/Stores/CartStore.cs`, `WishlistStore.cs` — EF ports; `ExecuteUpdate` for the merge.
- `Persistence/Migrations/20261211185637_CartWishlistAndCoupons.cs` — 5 tables + RLS in the same migration.
- `Persistence/SouqSmartDbContext.cs`, `DependencyInjection.cs` — wiring.

Presentation

- `Controllers/CartController.cs` (7 routes), `Controllers/WishlistController.cs` (3 routes).
- `Security/AuthCookies.cs` — `ss_cart` httpOnly token.
- `Security/RateLimiting/{AuthRateLimiting,PublicRateLimiting}.cs`, `appsettings.json` — the two buckets.
- `Middlewares/GlobalExceptionHandlingMiddleware.cs` — the new codes map to `409`.

Tests

- `S6/S6TestHost.cs` — in-memory cart/wishlist ports and a controllable `TimeProvider`.
- `S6/CartHttpTests.cs` (7), `S6/WishlistHttpTests.cs` (4), `S6/S6RouteAccessTests.cs` (4), `S6/CartRateLimitTests.cs` (1), `S6/S6TestSupport.cs`.
- `S6/Database/CartPersistenceTests.cs` (7, real PostgreSQL).
- `S1/SchemaAndRoutesTests.cs` — 40→45 tables, 74→84 routes, later-slice guard now starts at S7.
- `S2/S3/S4` database guards — migration count 7→8 and newest migration name.
- `database-test-baseline.txt` — 58→65 with the S6 breakdown.

### COVERAGE (checked mechanically)

| Measure | Count | How |
|---|---|---|
| Spec routes implemented | **84 / 150** (56%) | `SchemaAndRoutesTests` asserts 84 endpoints on the host; `docs/api/endpoint-registry.md` has 150 route rows |
| Spec entities implemented | **45 / 74** tables (61%) | schema guard lists 45 tables; 8 migrations; the S6 five are `carts`, `cart_items`, `wishlist_items`, `coupons`, `coupon_usages` |
| Migrations | **8** of 12 planned | migration folder |
| Proposed additions implemented | PA-15…PA-20, PA-55…PA-57, A-2, A-6, A-8, A-9 (carried from earlier slices; no new plan addition in S6) | contract and code search |
| Remaining routes | S7 checkout/orders/fulfilment (12) · S8 payments/finance (11) · S9 quotations · S10 installation/consultation · S11 after-sales/reviews/support · S12 marketing/subscriptions/content · S13 admin oversight | `04-implementation-slices.md` |

## 4. Decisions and defaults applied

1. One coupon per cart (OD-32 default, no stacking). The same code re-applied is a `200`; a different code is `409 COUPON_NOT_STACKABLE`.
2. Cart prices are display-only (`UnitPriceSnapshot`); the read model re-prices from the live offer and adds `PRICE_CHANGED` as a non-blocking warning (INV-23).
3. An unavailable line stays visible and is excluded from the subtotal (INV-24). No silent substitution, no silent drop.
4. The guest token is a 32-byte random value in an httpOnly, `Lax`, 30-day cookie; only its SHA-256 is stored, and a unique index makes one cart per token (INV-20).
5. A merge is `Active → Converted` by conditional update; the loser returns the user cart unchanged (RACE-16).
6. The cart read is available to a signed-in caller with `cart.read` and to a guest token holder; staff without the capability is refused.
7. `GET /cart` with no session and no token answers an **empty** `CartDto`, per the contract, not `401`.
8. Coupon validation at cart time is advisory; it never consumes a redemption. `RedeemedCount` moves only at order placement (S7, RACE-08).
9. Coupon discount is order-level: percentage with optional cap, or a fixed amount, rounded and capped at the subtotal.
10. New business codes answer `409` through the shared status table; unknown codes stay `500` on purpose.

## 5. Open decisions that gate later phases

- **OD-03 payment provider** — undecided; S7 can model COD and bank transfer only, card stays behind a flag.
- **OD-25 storage** — still closed; uploads answer `503 STORAGE_NOT_CONFIGURED`, so smoke runs seed catalog data with SQL.
- **OD-01/02/04 commercial rules** — commission and tax snapshots must come from configuration; no rate is invented in S6.
- **New (S7):** the payment-webhook rate-limit policy is recorded (provider-keyed 60/min, idempotent replay), but its route is S8.

## 6. Verified state

Fresh PostgreSQL 16.4 cluster (`initdb -E UTF8 --locale=C`), `souqsmart_s6` created empty, all 8 migrations from zero; `souqsmart_smoke6` for the smoke run.

```
dotnet build SouqSmart.slnx -c Release
    → 0 Warning(s), 0 Error(s)

run 1: Passed! 360/360 (65 database)
run 2: Passed! 360/360 (65 database)

dotnet ef migrations has-pending-model-changes
    → No changes have been made to the model since the last migration.
```

Extended smoke (real API, real database, redacted):

```
register 201 · verify 200 · login 200
products 200: smoke-widget-b from=80 | smoke-widget-a from=120
guest add 200 → owner=Guest items=2 subtotal=240
merge 200 → owner=User items=2 subtotal=240 ; second merge 200 → still items=2
add second company → groups=2 subtotal=320 itemCount=3 (Company A: SMOKE-A x2 | Company B: SMOKE-B x1)
apply SAVE10 → discount=32 grand=288 ; SAVE20 → 409 COUPON_NOT_STACKABLE
db: cart_items 2,2,1 with the guest row in the Converted cart ; one Active cart
wishlist add 201 · repeat 200 · list 1 · delete 204
anonymous wishlist 401 · anonymous cart read 200 (empty)
coupon delete 200 · item delete 204
first 429 at cart write 12 with Retry-After: 60 and code RATE_LIMITED
/checkout/validate, /checkout/shipping-options, /checkout/confirm, /orders → 404 (S7)
```

Protection-removal proofs (run, observed, restored): removing `Status == Active` from the merge update made the parallel merge test find **20 winners instead of 1**; removing the stacking branch made the second coupon answer **200 instead of 409**. Both files were restored from backups and the suite passed again.

Not verified: CI never executed; nothing applied to Supabase; no checkout/order checks, because those routes are S7; `EXPLAIN` on cart reads was not run.

## 7. Constraints and guardrails

- Never touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`.
- Never open `apps/api/.env` or any `.env`; no real credentials, hosts or URLs in files or output.
- Never apply a migration to Supabase; the local cluster is disposable.
- Keep the error envelope, lowercase routes, cookie session + CSRF, RLS-in-the-migration and S1–S5 behaviour.
- No push, merge, force-push or history rewrite.
- Gate: build 0/0, full suite twice on disposable PostgreSQL, no model drift, baseline updated deliberately.

## 8. Debt and divergences

1. **`coupon_usages.order_id` has no foreign key yet.** The `orders` table is S7; the column, its unique `(coupon_id, order_id)` and its index exist now. S7 adds the FK.
2. **The coupon carries its own discount rule** (`discount_type`, `discount_value`, `max_discount_amount`, `min_order_amount`). The domain document puts those on `Promotion`, which is S12. The columns move to `Promotion` with an FK in S12; until then an operator must configure the coupon.
3. **`WishlistItemDto` returns the product summary fields, not a full `productCard`.** The card projection stays in the catalog read model; this keeps S6 from duplicating the S3 card builder.
4. **S5's `Release` ledger rows have delta 0 and no released quantity.** Proposed fix: add `quantity_released` (or a signed `-qty` with a matching hold row) in S7 when checkout writes the hold side; until then `sum(delta) = on-hand` holds but the row cannot say how many units were freed.
5. **Rate limits are verified locally only.** The pre-apply checklist for Supabase (RLS bypass role, `extensions` on `search_path`, backup, rollback) still gates deployment.
6. **Onboarding and the smoke catalog still need SQL seeding** because admin approval needs 2FA and uploads fail closed (OD-25).
7. **Payments have no provider** (OD-03); S7 can only model COD and bank transfer.
8. **CI is configured but never executed.**

## 9. Ready-to-use S7 prompt

> Implement S7 (checkout, orders and fulfilment) on branch `backend-implementation`, starting from `docs/handoff/phase-6-s6-implementation.md`. Read `docs/backend/04-implementation-slices.md` §S7, `docs/backend/contracts/cart-checkout.md` and `orders-fulfilment.md`, `01-domain-model-orders.md`, `01-status-machines.md` (Order, VendorOrder), `01-invariants-and-concurrency.md` (INV-30…INV-38, INV-40, RACE-01/02/03/08/09/10/14/17), `docs/backend/architecture/03-transactions-and-concurrency.md` and `open-decisions.md`. Build the 12 S7 routes and the 9 S7 tables in one migration with RLS in the same migration (`OrdersAndFulfilment` plus the order-number sequence). Call the existing internal `ReserveStockCommand`, `ConfirmStockReservationCommand` and `ReleaseStockReservationCommand`; no new stock SQL. `POST /checkout/confirm` requires `Idempotency-Key` and `IdempotencyRecord`: same key and same body replays `201` with `Idempotent-Replay: true`, a different body is `409 IDEMPOTENCY_KEY_REUSED`, and a concurrent duplicate is `409 IDEMPOTENCY_IN_PROGRESS`. Checkout is all-or-nothing: any failed reservation releases everything already held and creates no order. Re-validate price (`409 PRICE_CHANGED`), offer status, company approval/pause and coupon inside the transaction. Enforce the coupon cap with a conditional increment plus unique `(coupon_id, order_id)`, and prove 3N concurrent redemptions of a limit-N coupon succeed exactly N times on real PostgreSQL. Order and vendor-order numbers come from a sequence with a unique index; prove parallel checkouts never collide. Keep order/item snapshots immutable, derive the parent `Order.Status` from its vendor orders in the same transaction, and release stock exactly once on cancel (racing the expiry sweep). Payment methods: COD and bank transfer only, card behind a disabled flag, no provider flow and no webhook route. Add the `coupon_usages.order_id` foreign key and decide the release-quantity ledger column here. Add `Checkout` and `Order` rate-limit buckets from configuration. Tests: real-PostgreSQL parallel checkout, last-unit race, double submit, coupon cap, unique numbers, cancel-vs-expiry, response-equals-database on every write, cross-owner HTTP on every customer order route, and a hosted-service/DI test with a controllable clock for any new worker. Run the quality gate twice, repeat the smoke run style (real API and database, redacted output), then write `docs/handoff/phase-6-s7-implementation.md` in the 10-section format and append it to `docs/handoff/README.md`. Do not touch the frontend apps. Do not apply anything to Supabase.

## 10. Handoff checklist

- [x] Exact-path plan written before code and committed.
- [x] Ten S6 routes served; the 12 S7 routes verified absent.
- [x] Five tables in one migration, RLS in the same migration, constraints tested on PostgreSQL.
- [x] Guest cart privacy, merge-once (RACE-16), one coupon per cart, owner isolation, rate limit, response-equals-database.
- [x] Protection-removal proofs run and recorded.
- [x] Build 0/0, suite 360/360 twice, no model drift, baseline 65.
- [x] Smoke run on a fresh database; server and database stopped; temp files deleted.
- [x] CI not run and Supabase untouched, stated here.
- [x] Totals and coverage checked against the guards and the endpoint registry.
- [x] S7 prompt included; S6 stops here.
