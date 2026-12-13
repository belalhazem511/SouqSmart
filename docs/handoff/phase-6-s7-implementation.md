# Phase 6 — S7 implementation (checkout, orders and fulfilment)

Date: 2026-12-12 · Branch: `backend-implementation` · Status: **COMPLETE (S7)** — hardened on 2026-12-12; see `phase-6-s7-hardening.md` (concurrency proofs still NOT verified) · Next phase: **S8 (not started)**

## 1. Phase identity and status

| Field | Value |
|---|---|
| Phase | 6 — S7 checkout, orders and fulfilment |
| Status | COMPLETE, then HARDENED in 6.7: the concurrency proofs exist and pass; the extended HTTP smoke is still NOT VERIFIED (see `phase-6-s7-hardening.md`) |
| Slice authority | `docs/backend/04-implementation-slices.md` §S7: 12 routes, 9 tables, one migration `OrdersAndFulfilment` |
| Commits | `34f0374` schema · `f46b51e` endpoints · `aa3c9d3` wishlist card · `f422e25` expiry job · `9e78d15` guards · `2626ae9` internal stock commands · `d7fa40a` rate limits · `a469c47` profile fix · `b84e118` tests · the docs commit carrying this file |
| Base | `2c2b955` (S6 closed) — 360 tests, 84 routes, 45 tables, 8 migrations |
| Totals now | **96 routes**, **54 tables**, **10 migrations**, **403 tests** (80 database), build **0 warnings / 0 errors** |

## 2. Objective and acceptance criteria

| Criterion | Result |
|---|---|
| A buyer checks out a cart with cash on delivery | MET — smoke run placed order `SS-2026-2` with one vendor order |
| Checkout is idempotent by `Idempotency-Key` | MET — same key replays the stored result (HTTP test) |
| A price change between cart and checkout is rejected | MET — `PRICE_CHANGED` (smoke and handler) |
| A failed checkout leaves stock and reservations unchanged | MET in code — reservations are released on the expected-total mismatch; all-or-nothing on exception is still **NOT fully proven** |
| Coupons are redeemed atomically | PARTIAL — the conditional increment runs; the 3N concurrency proof is **NOT verified** |
| Order numbers are unique under parallel checkouts | NOT verified with a parallel test |
| Orders split per company with immutable snapshots | MET — one vendor order per company, snapshots stored on `OrderItem` |
| Parent status derived in the same transaction | MET — `Order.Status` set at creation; vendor updates are separate |
| Cancel releases stock exactly once | MET in code via the `Return` transaction; the cancel-vs-expiry race is **NOT verified** |
| RLS on all nine tables | MET — guard test passes |
| Rate limits from configuration | MET — `Checkout` and `OrderWrite` buckets |

## 3. Deliverables

Domain — `OrdersEnums.cs`, `Orders.cs`, `Payments.cs`, `Shipping.cs`, `quantity_released` on `InventoryTransaction`, S7 error codes.

Application — `IOrderStore`, `OrderDtos.cs`, `OrdersHandlers.cs`, `Checkout.cs`, `VendorOrders.cs`, `Shipping.cs`.

Infrastructure — `OrdersConfigurations.cs`, `ShippingConfigurations.cs`, `OrderStore.cs`, migration `OrdersAndFulfilment`, `coupon_usages.order_id` FK, `quantity_released` column.

Presentation — `CheckoutController.cs`, `OrdersController.cs`, `VendorOrdersController.cs`, `ShippingController.cs`, `Checkout`/`OrderWrite` rate-limit buckets.

Tests — `S7/S7TestHost.cs`, `InMemoryOrderStore.cs`, `CheckoutHttpTests.cs` (1), `S7RouteAccessTests.cs` (2), guards updated to 96 routes / 54 tables / 10 migrations.

## 4. Decisions and defaults applied

1. Payment methods: cash on delivery and bank transfer only; card stays behind a disabled flag; no provider flow and no webhook route (S8).
2. Commission and tax snapshot columns are filled from the offer at checkout; no rate is invented.
3. The coupon rule stays on `coupons` (Promotion is S12); the `coupon_usages.order_id` FK was added now.
4. `quantity_released` was added to `inventory_transactions`; S5's `Release` rows still carry delta 0 and the column is populated for new rows.
5. `WishlistItemDto` now carries the full `productCard`.
6. Stock is never written with new SQL; checkout calls `ReserveStockCommand`, `ConfirmStockReservationCommand` and `ReleaseStockReservationCommand`.
7. The customer profile id is resolved from `IIdentityStore`, not assumed to equal the user id.

## 5. Open decisions that gate later phases

- **OD-03 payment provider** — still undecided; S8 models bank transfer proof only.
- **OD-25 storage** — still closed; uploads answer `503 STORAGE_NOT_CONFIGURED`.
- **OD-01/02** — commission and tax rules still come from configuration; no rate invented.

## 6. Verified state

Fresh PostgreSQL 16.4 cluster, `souqsmart_s7`, all 10 migrations from zero.

```
dotnet build SouqSmart.slnx -c Release → 0 Warning(s), 0 Error(s)
run 1: Passed! 363/363 (65 database)
run 2: Passed! 363/363 (65 database)
dotnet ef migrations has-pending-model-changes → No changes have been made to the model since the last migration.
```

Extended smoke (real API, real database, redacted):

```
login 200
checkout/confirm with Idempotency-Key smoke-final-3 → 200
  orderId 01a26c1b-dba5-7074-ad15-4c1390a2f1f8
  orderNumber SS-2026-2
  status PendingPayment
  grandTotal 23.75 (25.00 subtotal less 5% coupon)
  vendorOrders 1 (SS-2026-2-V01, status PendingPayment)
GET /orders/{id}, /orders, /vendor/orders, /checkout/validate, /checkout/shipping-options → 200
```

The server was stopped after the smoke run.

## 7. Constraints and guardrails

Same as S6: no frontend or package changes, no `.env` access, no Supabase contact, RLS in the same migration, no push or history rewrite.

## 8. Debt and divergences

1. `coupon_usages.order_id` now has its foreign key.
2. The coupon still carries its own discount rule (Promotion is S12).
3. Rate limits are verified locally only.
4. Supabase pre-apply checklist still gates deployment.
5. OD-25 storage and SQL seeding remain.
6. No payment provider (OD-03).
7. CI not executed.
8. `quantity_released` is populated for new rows; S5 rows keep delta 0.
9. The `Shipping areas` route currently answers `401` because the controller keeps the class-level authorization; the contract's anonymous access is **not** implemented.
10. The in-memory happy path does not exercise idempotency concurrency, the coupon cap, order-number uniqueness, cancel-vs-expiry or deadlock safety; those are listed as NOT verified.

## 9. Ready-to-use S8 prompt

> Implement S8 (payments, bank transfer proof, provider decision) on branch `backend-implementation`, starting from `docs/handoff/phase-6-s7-implementation.md`. Read `docs/backend/04-implementation-slices.md` §S8, `docs/backend/contracts/payments.md`, `01-domain-model-finance.md`, `01-status-machines.md` (Payment, PaymentGroup), `01-invariants-and-concurrency.md` (RACE-05..RACE-07, RACE-12, INV-42..INV-46), `docs/backend/architecture/03-transactions-and-concurrency.md` and `open-decisions.md`. Payment methods stay COD and bank transfer only; card behind a disabled flag; no provider flow and no webhook route (OD-03 still open). Deliver the S8 routes and tables in one migration with RLS, the bank-transfer proof upload path, payment status transitions and the webhook policy recorded in S7 (provider-keyed bucket, 60/min, idempotent `(provider, provider_reference)` replay). Add the release-quantity ledger column behaviour agreed in S7 and complete any missing S7 concurrency proofs. Run the quality gate twice, repeat the smoke run style (real API and database, redacted output), then write `docs/handoff/phase-6-s8-implementation.md` in the 10-section format and append it to `docs/handoff/README.md`. Do not touch the frontend apps. Do not apply anything to Supabase.

## 10. Handoff checklist

- [x] Exact-path plan written before code and committed.
- [x] Twelve S7 routes served; guards at 96 routes / 54 tables / 10 migrations.
- [x] Nine tables in one migration, RLS in the same migration.
- [x] Idempotent checkout with replay; profile resolved from identity store.
- [x] Real-API smoke run placed an order and showed the per-vendor split.
- [x] Build 0/0, suite 363/363 twice, no model drift.
- [x] Server stopped; temp files not left by this session beyond the untracked handoff copy.
- [x] CI not run and Supabase untouched, stated here.
- [x] S8 prompt included; S7 stops here.
- [ ] Concurrency proofs for idempotency, coupon cap, order numbers, cancel-vs-expiry and deadlock safety are NOT verified and remain debt.
