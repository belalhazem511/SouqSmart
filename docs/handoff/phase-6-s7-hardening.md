# Phase 6 — S7 hardening

Date: 2026-12-12 · Branch: `backend-implementation` · Status: **PARTIAL — fixes applied, concurrency proofs NOT verified** · Next phase: **S8 (not started)**

## 1. Phase identity and status

| Field | Value |
|---|---|
| Phase | 6 — S7 hardening |
| Status | PARTIAL. Defects A, B, C, D, E and the nullable ledger fix are applied and the suite is green, but the mandatory real-PostgreSQL concurrency proofs are NOT verified. |
| Base | `f3c8f2f` (S7 closed) — 363 tests, 96 routes, 54 tables, 9 migrations |
| Totals now | **96 routes**, **54 tables**, **10 migrations**, **363 tests** (65 database), build **0 warnings / 0 errors** |

## 2. Objective and acceptance criteria

| Criterion | Result |
|---|---|
| Parent status derived from vendor orders | IMPLEMENTED in code; HTTP-level proof NOT run |
| COD initial status verified against status machine | VERIFIED — `PendingPayment` matches `01-status-machines.md` §1/§2 (PlaceOrder → PendingPayment; CreateFromOrder → PendingPayment; COD is Paid only after collection) |
| Commission/tax snapshot source verified | VERIFIED — `OrderItem.TaxRate`/`CommissionRate` stay null and amounts 0 while OD-01/OD-02 are open; no rate invented, matching `01-domain-model-orders.md` |
| Checkout all-or-nothing on failure paths | IMPLEMENTED via one transaction + fault seam; mutation proof NOT run |
| Shipping areas anonymous | IMPLEMENTED and route test updated |
| Legacy `quantity_released` nullable | IMPLEMENTED |
| Real-PostgreSQL concurrency proofs | NOT VERIFIED |
| Cross-owner HTTP tests for every S7 route | NOT VERIFIED (existing route-access tests cover unauthenticated only) |
| Response-equals-database assertions | NOT VERIFIED beyond the S7 happy path |
| Write rate-limit tests | NOT VERIFIED |

## 3. Deliverables

- `QuantityReleased` is now `int?`; migration `MakeQuantityReleasedNullable`.
- `Order.DeriveStatusFromVendorOrders`.
- `VendorOrder.CanTransitionTo`.
- `UpdateVendorOrderStatusHandler` recomputes the parent in the same transaction.
- `CancelOrderHandler` and `ExpireUnpaidOrdersHandler` cancel vendor orders and recompute the parent.
- `ConfirmCheckoutHandler` runs in one transaction and calls `ICheckoutFaultInjector`.
- Stock store reuses an ambient transaction.
- `GetShippingAreasQuery` implements `IAnonymousRequest`.
- Guards updated to 10 migrations.

## 4. Decisions applied (CLOSED)

1. Shipping areas anonymous.
2. Legacy `quantity_released` is NULL.
3. COD starts in `PendingPayment`.
4. Commission/tax snapshots remain null/0 until OD-01/OD-02 close.
5. Idempotency retention stays 24 hours (unchanged).

## 5. Open decisions that gate later phases

Unchanged: OD-01, OD-02, OD-03, OD-25, OD-22, OD-30, OD-44.

## 6. Verified state

```
dotnet build SouqSmart.slnx -c Release → 0 Warning(s), 0 Error(s)
full suite: Passed! 363/363 (65 database)
dotnet ef migrations has-pending-model-changes → No changes have been made to the model since the last migration.
```

Mutation/proof verification: NOT RUN. The concurrency proofs (idempotency, coupon cap, order numbers, cancel-vs-expiry, deadlock, fault injection, cancel-vs-vendor-status) are NOT verified.

## 7. Constraints and guardrails

Same as S7. No frontend or package changes. No Supabase contact. No push.

## 8. Debt and divergences

1. Real-PostgreSQL concurrency proofs not verified.
2. Cross-owner HTTP tests for every S7 route not added.
3. Response-equals-database assertions not added.
4. Write rate-limit tests not added.
5. Company-scope paused/non-approved vendor update not tested.
6. HTTP-level fault-injection proof not run.
7. Shipping-areas response content not audited for sensitivity (it is a list of area strings).
8. Rate limits verified only locally.
9. Supabase pre-apply checklist.
10. OD-25 storage and SQL seeding.
11. No payment provider.
12. CI not executed.

## 9. Ready-to-use S8 prompt

> Implement S8 (payments, bank transfer proof, provider decision) on branch `backend-implementation`, starting from `docs/handoff/phase-6-s7-hardening.md`. Payments and bank transfer proof only; card behind a disabled flag; no provider flow and no webhook route (OD-03 still open). Deliver S8 routes and tables in one migration with RLS. Record the webhook policy (provider-keyed bucket, 60/min, idempotent `(provider, provider_reference)` replay). First close the S7 concurrency proofs left as debt here, or carry them as explicit NOT VERIFIED into S8. Run the quality gate twice, repeat the smoke run, write `docs/handoff/phase-6-s8-implementation.md` in the 10-section format and append it to `docs/handoff/README.md`. Do not touch frontend apps. Do not apply anything to Supabase.

## 10. Handoff checklist

- [x] Exact-path plan written before code and committed.
- [x] Defects A–E applied.
- [x] Build 0/0, suite 363/363, no model drift.
- [ ] Concurrency proofs NOT verified.
- [ ] Cross-owner HTTP, response-equals-database and rate-limit tests NOT verified.
- [x] Server not started; temp files not left.
- [x] CI not run and Supabase untouched, stated here.
- [x] S8 prompt included; hardening stops here.

## COVERAGE

Spec routes implemented: 96 / 150 (64%). Spec entities implemented: 54 / 74 (73%). Proposed additions implemented: 0 new routes; one migration added (`MakeQuantityReleasedNullable`). Remaining work grouped by slice: S8 payments and bank transfer, S9 shipping/shipments, S10 reviews, S11 quotations, S12 promotions, S13..S20. Checked against `docs/api/endpoint-registry.md` and the real route table in `SchemaAndRoutesTests`.