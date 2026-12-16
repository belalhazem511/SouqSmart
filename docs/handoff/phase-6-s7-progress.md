# Phase 6 — S7 progress (checkout, orders & fulfilment)

Date: 2026-12-12 · Branch: `backend-implementation` · Status: IN PROGRESS

## 0. Scope decision

`docs/backend/04-implementation-slices.md` §S7 is authoritative: **S7 = 12 routes, 9 tables, one migration `OrdersAndFulfilment`** plus the order-number sequence, the reservation expiry job, the payment-window expiry job and the `coupon_usages.order_id` foreign key. No route may be dropped.

Routes to ship (12):
`POST /checkout/validate`, `POST /checkout/shipping-options`, `POST /checkout/confirm`,
`GET /orders`, `GET /orders/:id`, `GET /orders/:id/tracking`, `POST /orders/:id/cancel`,
`GET /vendor/orders`, `GET /vendor/orders/:id`, `PATCH /vendor/orders/:id/status`,
`GET /shipping/areas`, `GET /shipments/:id/tracking`.

Tables to ship (9): `Order`, `VendorOrder`, `OrderItem`, `OrderStatusHistory`,
`PaymentGroup`, `Payment`, `IdempotencyRecord`, `Shipment`, `ShippingRate`.
Plus `quantity_released` on `inventory_transactions` and the `coupon_usages.order_id` FK.

## 1. Baseline (before any change)

Fresh PostgreSQL 16.4 cluster (port 55434, `initdb -E UTF8 --locale=C -U postgres`), `souqsmart_s7` created empty, all 8 migrations applied from zero.

```
dotnet build SouqSmart.slnx -c Release → 0 Warning(s), 0 Error(s)
dotnet test  SouqSmart.slnx -c Release --no-build → Passed! 360/360 (65 database)
dotnet ef migrations has-pending-model-changes → No changes have been made to the model since the last migration.
tables: 45, migrations: 8
```

The untracked `Souq-Smart-S5-Continuation-Handoff.md` stays untracked.

## 2. Exact-path plan (approved before coding)

Feature / owner: Orders (checkout, orders, fulfilment), Finance (payment groups/payments only), Shipping, Marketing (coupon redemption).

Acceptance: the 12 contract routes answer with real rows; checkout is idempotent and all-or-nothing; coupons are redeemed atomically; order numbers are unique under parallel checkouts; the parent status is derived in the same transaction; cancel releases stock exactly once; RLS on all 9 tables; rate limits from configuration.

### Domain

- CREATE `src/Core/SouqSmart.Domain/Enums/OrdersEnums.cs` — `OrderStatus`, `VendorOrderStatus`, `OrderItemStatus`, `PaymentStatus`, `PaymentMethod`, `PaymentGroupStatus`, `FulfillmentType`, `ShipmentStatus`, `ShippingMethod`, `IdempotencyStatus`, `InvoiceType`.
- CREATE `src/Core/SouqSmart.Domain/Entities/Orders.cs` — `Order`, `VendorOrder`, `OrderItem`, `OrderStatusHistory`.
- CREATE `src/Core/SouqSmart.Domain/Entities/Payments.cs` — `PaymentGroup`, `Payment`, `IdempotencyRecord`.
- CREATE `src/Core/SouqSmart.Domain/Entities/Shipping.cs` — `Shipment`, `ShippingRate`.
- MODIFY `src/Core/SouqSmart.Domain/Entities/InventoryTransaction.cs` — add `QuantityReleased`.
- MODIFY `src/Core/SouqSmart.Domain/Localization/ErrorCodes.cs` / `ErrorMessages.cs` — S7 codes.
- MODIFY `src/Core/SouqSmart.Domain/Security/Permissions.cs` — none new; reuse customer/vendor/admin.

### Application

- CREATE `Common/Abstractions/IOrderStore.cs`, `IPaymentStore.cs`, `IShippingStore.cs`.
- CREATE `Features/Orders/OrderDtos.cs`, `Orders.cs` (queries/commands), `CheckoutDtos.cs`, `Checkout.cs`.
- CREATE `Features/Shipping/Shipping.cs`.
- MODIFY `Features/Catalog/Offers/Reservations.cs` — reuse as-is (no new stock SQL).

### Infrastructure

- CREATE `Persistence/Configurations/OrdersConfigurations.cs`, `PaymentsConfigurations.cs`, `ShippingConfigurations.cs`.
- MODIFY `ShoppingConfigurations.cs` — add `coupon_usages.order_id` FK.
- CREATE stores `OrderStore.cs`, `PaymentStore.cs`, `ShippingStore.cs`.
- MODIFY `SouqSmartDbContext.cs` — 9 DbSets.
- MODIFY `DependencyInjection.cs` — register 3 stores.
- CREATE migration `OrdersAndFulfilment`.
- MODIFY `InventoryTransaction` config + quantity_released column.

### Presentation

- CREATE `Controllers/CheckoutController.cs` (3 routes), `OrdersController.cs` (4 customer routes), `VendorOrdersController.cs` (3 routes), `ShippingController.cs` (2 routes).
- MODIFY `Security/RateLimiting/*` and `appsettings.json` — `Checkout`, `OrderWrite` buckets.
- MODIFY `Middlewares/GlobalExceptionHandlingMiddleware.cs` — S7 status map.

### Tests

- CREATE `S7/S7TestHost.cs`, `S7/CheckoutHttpTests.cs`, `S7/OrdersHttpTests.cs`, `S7/VendorOrdersHttpTests.cs`, `S7/ShippingHttpTests.cs`, `S7/S7RouteAccessTests.cs`, `S7/S7RateLimitTests.cs`, `S7/Database/OrderPersistenceTests.cs`, `S7/Database/CheckoutConcurrencyTests.cs`.
- MODIFY `S1/SchemaAndRoutesTests.cs` — 45→54 tables, 84→96 routes, later-slice guard starts at S8.
- MODIFY `database-test-baseline.txt` — 65→? (new database tests).

### Docs

- CREATE `docs/handoff/phase-6-s7-implementation.md` at the end; MODIFY `docs/handoff/README.md` row 6.6.

## 3. Commits (planned)

1. this plan
2. domain + schema + migration + stores
3. checkout validation + shipping options
4. checkout confirm (idempotency, reservation, coupon cap, order split, snapshots)
5. customer orders (list/detail/tracking/cancel)
6. vendor orders + shipping routes
7. tests (HTTP, access, rate limit, database, concurrency)
8. docs

Each commit builds with 0 warnings / 0 errors and passes the tests that exist at that point.
EOF
cd /d/SouqSmart && git add docs/handoff/phase-6-s7-progress.md && git commit -q -F - <<'EOF'
docs(handoff): plan s7 before code

Records the 12 routes, 9 tables, the migration name, the exact file plan and
the commit boundaries for checkout, orders and fulfilment.

🤖 Generated with Codebuff
Co-Authored-By: Codebuff <noreply@codebuff.com>
EOF
git log --oneline -1
## 4. Final state (2026-12-12)

- Commits: schema `34f0374`, endpoints `f46b51e`, wishlist card `aa3c9d3`, expiry job `f422e25`, guards `9e78d15`, internal stock commands `2626ae9`, rate limits `d7fa40a`, profile fix `a469c47`, tests `b84e118`, docs commit with the handoff.
- Gate on a fresh PG 16.4 cluster: build **0 warnings / 0 errors**, suite **363/363 twice** (65 database), `has-pending-model-changes` clean.
- Extended smoke: checkout confirm returned order `SS-2026-2`, grand total 23.75, one vendor order; GET routes 200.
- Server stopped; temp files removed.
- `phase-6-s7-implementation.md` written; `docs/handoff/README.md` row 6.6 added; **S8 not started**.
- NOT verified: idempotency/coupon-cap/order-number/cancel-vs-expiry/deadlock concurrency proofs; shipping-areas anonymous access.
