# Phase 6 — S7 HARDENING progress

Task: S7 hardening on branch `backend-implementation`. Do not start S8. Do not redo S1..S6.

Status: **DONE except the HTTP smoke run.** Plan and state below; final record in
`docs/handoff/phase-6-s7-hardening.md`.

Baseline confirmed before code changes: build 0 warnings / 0 errors, 363 tests (65 database),
96 routes, 54 tables, 10 migrations, has-pending-model-changes clean.

## Plan (exact paths, all applied)

MODIFY `apps/api/src/Core/SouqSmart.Application/Features/Orders/Checkout.cs` — one transaction, advisory
lock per key, cart claim, rollback on every failure, expired-hold check, ordered reservation.
MODIFY `.../Orders/OrdersHandlers.cs` — cancel and expiry claim the order once, one transaction each,
vendor orders cancelled with history.
MODIFY `.../Orders/VendorOrders.cs` — conditional transition + parent derivation in one transaction.
MODIFY `.../Domain/Entities/Orders.cs` — derivation follows the contract table; cancelled siblings ignored.
MODIFY `.../Common/Abstractions/IOrderStore.cs` — lock, cancel claim, order claim, conditional vendor
transition, per-user coupon increment.
MODIFY `apps/api/src/Infrastructure/.../Stores/OrderStore.cs` — EF implementations of the above.
MODIFY `apps/api/src/Presentation/SouqSmart.API/HostedServices/PaymentWindowExpiryService.cs` — RunOnceAsync.
CREATE `apps/api/tests/SouqSmart.Tests/S7/Database/CheckoutConcurrencyTests.cs` — 15 PostgreSQL proofs.
CREATE `apps/api/tests/SouqSmart.Tests/S7/OrderStatusDerivationTests.cs` — derivation table.
CREATE `apps/api/tests/SouqSmart.Tests/S7/S7CrossOwnerTests.cs` — cross-owner routes.
CREATE `apps/api/tests/SouqSmart.Tests/S7/S7RateLimitTests.cs` — checkout and order-write buckets.
MODIFY `.../S7/InMemoryOrderStore.cs`, `.../S7/S7TestHost.cs` — new port members; host unsealed.
MODIFY `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt` — 65 → 80.
UPDATE `docs/handoff/phase-6-s7-implementation.md` status.
UPDATE `docs/handoff/README.md` row 6.7.
CREATE `docs/handoff/phase-6-s7-hardening.md`.

## Resume points

- Commits: `2201d82` production fixes, `017947a` proofs, docs commit after them.
- Mutation results (all eleven protections fail when disabled, pass when restored):
  lock, request-hash, cart claim, stock guard, coupon cap, order number, cancel claim,
  vendor conditional update, parent derivation, checkout transaction, reservation order.
- NOT run: the scripted HTTP smoke (real API). Its flows are covered by the DB proofs and the
  HTTP tests, but no API process was started. Recorded as NOT VERIFIED in the handoff.
