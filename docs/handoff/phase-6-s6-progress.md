# Phase 6 — S6 progress (cart, wishlist, coupons)

Date: 2026-12-11 · Branch: `backend-implementation` · Status: IN PROGRESS

## 0. Scope decision

`docs/backend/04-implementation-slices.md` §S6 is authoritative: **S6 = 10 routes, 5 tables, one migration `CartWishlistAndCoupons`**. It covers the cart (7 routes), the wishlist (3 routes) and coupon *definition + application to the cart*. The slice's non-goals put checkout, orders, reservations, coupon redemption and the expiry job in S7.

Left for S7, exactly as the slice document lists (12 routes): `POST /checkout/validate`, `POST /checkout/shipping-options`, `POST /checkout/confirm`, `GET /orders`, `GET /orders/:id`, `GET /orders/:id/tracking`, `POST /orders/:id/cancel`, `GET /vendor/orders`, `GET /vendor/orders/:id`, `PATCH /vendor/orders/:id/status`, `GET /shipping/areas`, `GET /shipments/:id/tracking` — plus `Order`, `VendorOrder`, `OrderItem`, `OrderStatusHistory`, `PaymentGroup`, `Payment`, `IdempotencyRecord`, `Shipment`, `ShippingRate`, the order-number sequence, checkout idempotency (RACE-03), the coupon cap at redemption (RACE-08), order splitting and the parent-status derivation.

Consequence recorded in the handoff: the checkout idempotency, order-split, coupon-redemption and order-number concurrency requirements from the S6 brief are **carried into the S7 prompt**, because their routes do not exist in this slice. Building them now would add the nine S7 tables and 12 S7 routes to S6, which the slice document forbids.

## 1. Baseline (before any change)

Fresh PostgreSQL 16.4 cluster (port 55434, `initdb -E UTF8 --locale=C`), `souqsmart_s6` created empty, all 7 migrations applied from zero.

```
dotnet build SouqSmart.slnx -c Release → 0 Warning(s), 0 Error(s)
dotnet test  SouqSmart.slnx -c Release --no-build
  → Passed! 337/337 (58 database)
tables: 40 (+ __EFMigrationsHistory = 41)
migrations: 7
```

The WIN1252 default encoding of a Windows `initdb` cannot store the Arabic seeds, so the cluster is created with UTF8 explicitly. This is a local-environment fact, not a code change.

## 2. Exact-path plan (approved before coding)

Feature / owner: Shopping (cart, wishlist) and Marketing (coupon definition and usage tracking), slice S6.

Acceptance: the 10 contract routes answer with the real rows; a guest cart merges once; an unavailable item stays visible with a reason; one coupon per cart with `COUPON_NOT_STACKABLE`; no cart route touches stock; RLS on all 5 tables; rate limits from configuration.

### Domain

- CREATE `src/Core/SouqSmart.Domain/Enums/ShoppingEnums.cs` — `CartStatus`, `CartOwnerType`, `CouponStatus`, `CouponDiscountType`.
- CREATE `src/Core/SouqSmart.Domain/Entities/Shopping.cs` — `Cart` (XOR owner, status machine, coupon), `CartItem` (one line per offer, quantity > 0, display snapshot), `WishlistItem` (one row per user+variant, `PriceWhenAdded` snapshot).
- CREATE `src/Core/SouqSmart.Domain/Entities/Coupon.cs` — `Coupon` (code, status, caps, expiry, discount rule), `CouponUsage` (append-only, unique coupon+order).
- MODIFY `src/Core/SouqSmart.Domain/Security/Permissions.cs` — add `cart.read`, `cart.write`, `wishlist.read`, `wishlist.write` to the customer set.

### Application

- CREATE `src/Core/SouqSmart.Application/Common/Abstractions/ICartStore.cs` — cart, item, coupon and availability reads/writes; `CartOfferRow`; conditional `TryMarkConvertedAsync` for RACE-16.
- CREATE `src/Core/SouqSmart.Application/Common/Abstractions/IWishlistStore.cs` — wishlist rows and the product/variant/offer reads the card needs.
- CREATE `src/Core/SouqSmart.Application/Features/Shopping/CartDtos.cs` — `CartDto`, `CartGroupDto`, `CartItemDto`, `CartSummaryDto`, `CartWarningDto`, `AppliedCouponDto`.
- CREATE `src/Core/SouqSmart.Application/Features/Shopping/Cart.cs` — `GetCartQuery`, `AddCartItemCommand`, `UpdateCartItemCommand`, `RemoveCartItemCommand`, `MergeCartCommand`, validation, availability re-check (INV-23/24), coupon application (one per cart).
- CREATE `src/Core/SouqSmart.Application/Features/Shopping/Wishlist.cs` — `ListWishlistQuery`, `AddWishlistItemCommand`, `RemoveWishlistItemCommand`.
- MODIFY `src/Core/SouqSmart.Domain/Localization/ErrorCodes.cs` — `CART_EMPTY`, `CART_ITEM_UNAVAILABLE`, `MIN_QUANTITY_NOT_MET`, `MAX_QUANTITY_EXCEEDED`, `COUPON_INVALID`, `COUPON_EXPIRED`, `COUPON_EXHAUSTED`, `COUPON_NOT_STACKABLE`, `OFFER_NOT_ACTIVE`, `NOT_FOUND`.
- MODIFY `src/Core/SouqSmart.Domain/Localization/ErrorMessages.cs` — one message per new code.

### Infrastructure

- MODIFY `src/Infrastructure/SouqSmart.Infrastructure/Persistence/SouqSmartDbContext.cs` — 5 `DbSet`s.
- CREATE `src/Infrastructure/SouqSmart.Infrastructure/Persistence/Configurations/ShoppingConfigurations.cs` — tables, XOR check, partial unique active cart per user, unique guest token hash, unique `(cart, offer)`, quantity checks, coupon code unique, usage unique, all indexes from the migration sequence.
- CREATE `src/Infrastructure/SouqSmart.Infrastructure/Persistence/Stores/CartStore.cs` — EF cart/coupon port; conditional `ExecuteUpdate` for the merge.
- CREATE `src/Infrastructure/SouqSmart.Infrastructure/Persistence/Stores/WishlistStore.cs` — EF wishlist port.
- CREATE `src/Infrastructure/SouqSmart.Infrastructure/Persistence/Migrations/<timestamp>_CartWishlistAndCoupons.cs` — 5 tables + RLS in the same migration (generated by `dotnet ef`).
- MODIFY `src/Infrastructure/SouqSmart.Infrastructure/DependencyInjection.cs` — register the two stores.

### Presentation

- CREATE `src/Presentation/SouqSmart.API/Controllers/CartController.cs` — 7 routes, lowercase, cookie session + CSRF, `ETag` on item update.
- CREATE `src/Presentation/SouqSmart.API/Controllers/WishlistController.cs` — 3 routes.
- MODIFY `src/Presentation/SouqSmart.API/Security/AuthCookies.cs` — guest cart cookie `ss_cart` (httpOnly, Lax, 30 days).
- MODIFY `src/Presentation/SouqSmart.API/Security/RateLimiting/PublicRateLimiting.cs` — `cart-write` and `coupon-apply` policies from configuration.
- MODIFY `src/Presentation/SouqSmart.API/Security/RateLimiting/AuthRateLimiting.cs` — `CartWrite`, `CouponApply` buckets in `RateLimitOptions`.
- MODIFY `src/Presentation/SouqSmart.API/appsettings.json` — the two buckets.

### Tests

- CREATE `tests/SouqSmart.Tests/S6/S6TestHost.cs` — host with in-memory cart/wishlist ports that mirror the EF scoping rule.
- CREATE `tests/SouqSmart.Tests/S6/CartHttpTests.cs` — guest cart, add/update/remove, unavailable item keeps a warning, merge once, second coupon refused, remove idempotent, no stock write.
- CREATE `tests/SouqSmart.Tests/S6/WishlistHttpTests.cs` — add idempotent, own-only, list, delete.
- CREATE `tests/SouqSmart.Tests/S6/S6RouteAccessTests.cs` — every route 401 unauthenticated (except the guest cart read), cross-owner 404, wrong role 403, response-equals-database for writes.
- CREATE `tests/SouqSmart.Tests/S6/CartRateLimitTests.cs` — the configured cart write bucket answers 429 with `Retry-After`.
- CREATE `tests/SouqSmart.Tests/S6/Database/CartPersistenceTests.cs` — real PostgreSQL: XOR check, partial unique active cart, unique `(cart, offer)`, guest token unique, double merge (RACE-16) adds quantities once, RLS on all 5 tables.
- MODIFY `tests/SouqSmart.Tests/S1/SchemaAndRoutesTests.cs` — 40 → 45 tables, 74 → 84 routes, later-slice guard now starts at S7 (`/checkout`, `/orders` still forbidden, `/cart` allowed).
- MODIFY `tests/SouqSmart.Tests/database-test-baseline.txt` — new database-test count, explained in the header.

### Docs

- CREATE `docs/handoff/phase-6-s6-progress.md` (this file), updated after every commit.
- CREATE `docs/handoff/phase-6-s6-implementation.md` at the end; MODIFY `docs/handoff/README.md` row 6.5.

### Divergences to record (decided before coding)

1. `coupon_usages.order_id` has **no FK yet**: the `orders` table arrives in S7, so the FK and its index are added by the S7 migration. The column and its unique `(coupon_id, order_id)` exist now.
2. `coupons` keeps the promotion rule columns (`discount_type`, `discount_value`, `max_discount_amount`, `min_order_amount`) that the domain document puts on `Promotion`, because `promotions` is S12 and the cart must return a real `discount`. The columns move to `Promotion` in S12 with an FK.
3. `wishlist_items` follows the domain document (unique `user_account_id` + `product_variant_id`) and resolves a missing `variantId` to the product's default variant, as the contract's optional `variantId` implies.
4. `WishlistItemDto` returns the product summary fields (id, slug, both names, image, current price, stock) instead of a full `productCard`; the card projection stays in the catalog read model.

## 3. Commits

| # | Commit | Content | Gate |
|---|---|---|---|
| 1 | this file | plan | n/a |
| 2 | domain + schema | enums, entities, permissions, codecs, configs, DbContext, migration, stores | build 0/0, suite green |
| 3 | cart + wishlist HTTP | ports wired, use cases, controllers, guest cookie, rate limits | build 0/0, suite green |
| 4 | coupons | apply/remove, validation, cart summary discount | build 0/0, suite green |
| 5 | tests | S6 HTTP, access, rate limit, database tests, guards, baseline | build 0/0, suite green twice |
| 6 | docs | implementation handoff + README row | n/a |

## 3.1 Commit log (updated as work completed)

- `4b7b2f2` schema + persistence ports (5 tables, RLS in the migration, migration guards 7→8).
- `e1ddc13` cart, wishlist and coupon routes (10 routes, 74→84 guard).
- `docs(handoff): plan s6 before code` — this plan, committed before any source change.

### Stage 5 — tests (commit next)

- CREATED `tests/SouqSmart.Tests/S6/S6TestHost.cs` — in-memory cart/wishlist ports, a controllable `TimeProvider`, coupon seeding.
- CREATED `tests/SouqSmart.Tests/S6/CartHttpTests.cs` (7), `WishlistHttpTests` (4), `S6RouteAccessTests` (4), `CartRateLimitTests` (1), `S6TestSupport.cs`.
- CREATED `tests/SouqSmart.Tests/S6/Database/CartPersistenceTests.cs` (7, real PostgreSQL).
- MODIFIED `database-test-baseline.txt` 58 → 65 with the per-class breakdown.
- Suite: **360/360** (65 database), build 0 warnings / 0 errors.

### Protection-removal proofs (run, observed, restored)

1. **RACE-16 conditional merge.** Removed `Status == Active` from `CartStore.TryMarkConvertedAsync`; `Twenty_parallel_merges_have_exactly_one_winner` failed with `Expected wins to be 1 ... but found 20`. Restored with a backup copy and the test passed.
2. **One coupon per cart.** Removed the `COUPON_NOT_STACKABLE` branch from `ApplyCouponHandler`; `One_coupon_per_cart_and_the_summary_uses_the_coupon_rule` failed with `Expected 409 ... but found 200`. Restored and the test passed.
3. The database constraint tests are themselves the protection: dropping a check or unique index makes the insert succeed and the `ThrowAsync` assertion fail.

### Carried to S7 (not skipped)

The checkout-specific requirements in the brief — idempotent `POST /checkout/confirm` (RACE-03), all-or-nothing reservation with release on failure, coupon redemption cap under 3N concurrency (RACE-08), order-number uniqueness under parallel checkouts (RACE-14), parent-order derivation and cancel-restores-stock — have **no S6 route** and are written into the S7 prompt instead of being built here.

## 4. Final state (2026-12-11)

- Commits: `88a33e3` plan · `4b7b2f2` schema+ports · `e1ddc13` routes · `4b296d9` tests · `e18eac0` behaviour fixes · docs commit with the handoff.
- Gate on a fresh PG 16.4 cluster: build **0 warnings / 0 errors**, suite **360/360 twice** (65 database), `has-pending-model-changes` clean.
- Extended smoke: guest cart → merge (second merge no-op) → two-company split (subtotal 320) → `SAVE10` discount 32 → `SAVE20` 409 → wishlist add/repeat/list/delete → anonymous checks → coupon and item delete → first 429 at cart write 12 with `Retry-After: 60`; the four S7 checkout/order routes answered 404 as expected.
- Server stopped, database stopped, `/d/tmp/s6smoke` and `/tmp/s6pg` deleted, no listeners on 4100/55434.
- `phase-6-s6-implementation.md` written; `docs/handoff/README.md` row 6.5 added; **S7 not started**.

## 5. Owner answers at the S6 boundary (2026-12-11)

1. **S7 is one slice**: all 12 checkout/order routes and the 9 tables in one migration, as the slice document says.
2. **Coupon discount rule stays on `coupons`** until S12; the columns move to `Promotion` then.
3. **`quantity_released` is added in the S7 migration** to the inventory ledger, so S5's delta-0 `Release` rows can also say how many units were freed.
4. **`WishlistItemDto` gains the full `productCard` in S7**, using the existing catalog card builder.
5. The untracked `Souq-Smart-S5-Continuation-Handoff.md` stays untracked.

S6 is closed. S7 has not started.
