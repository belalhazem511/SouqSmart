# Phase 6.7 — S7 hardening

Date: 2026-12-13 · Branch: `backend-implementation` · Status: **COMPLETE — every concurrency proof
verified on PostgreSQL and the extended HTTP smoke run against a real API and a real database passed on
2026-12-13** · Next phase: **S8**

## 1. Phase identity and status

| Field | Value |
|---|---|
| Phase | 6.7 — S7 hardening (checkout, orders, fulfilment) |
| Status | COMPLETE. The five defects, the nullable ledger rule and every mandatory concurrency proof are implemented and proven by mutation, and the extended HTTP smoke ran green against a real API process and a disposable PostgreSQL 16.4 on 2026-12-13. |
| Base | `94d5350` (first hardening pass) — 363 tests, 96 routes, 54 tables, 10 migrations |
| Commits | `2201d82` race-safety fixes · `017947a` proofs and test gaps · `84de8e7` shipment ownership and paused-company guard · the docs commit carrying this file |
| Totals now | **96 routes**, **54 tables**, **10 migrations**, **408 tests** (80 database), build **0 warnings / 0 errors** |

## 2. Objective and acceptance criteria

| Criterion | Result |
|---|---|
| A. Parent status derived from vendor orders, same transaction | DONE. `Order.DeriveStatusFromVendorOrders` follows the contract table; every vendor transition runs it in one transaction. Table covered by 20 theory cases. |
| B. COD initial status checked against `01-status-machines.md` | VERIFIED as correct. §1 PlaceOrder → `PendingPayment` and §2 CreateFromOrder → `PendingPayment`; COD becomes `Paid` only after collection. No change. |
| C. Commission/tax snapshot source checked | VERIFIED: §`01-domain-model-orders.md` and OD-01/OD-02 leave both rates unset; `OrderItem` keeps `TaxRate`/`CommissionRate` null and amounts 0. No rate invented. |
| D. Checkout all-or-nothing on every path | DONE. One transaction per confirm, rollback on expected-total mismatch, stock failure, coupon failure, fault injection and an expired hold. `ConfirmStockReservationAsync` returning false now aborts the checkout. |
| E. Shipping areas anonymous | DONE in the first hardening pass; anonymous 200 test kept. |
| Idempotency 24h; an expired key never duplicates a converted cart | DONE. The key locks per hash; the cart converts once whatever the key age. |
| Cancel and expiry restore stock exactly once | DONE. One conditional order claim; the loser does nothing. |
| Real-PostgreSQL concurrency proofs, 9 groups | DONE — 15 database tests. |
| Cross-owner HTTP, response equality, write rate limits | DONE — 2 + 1 database tests and 2 HTTP rate-limit tests. |
| Scripted extended HTTP smoke run | **VERIFIED 2026-12-13** against a real API and a disposable database; results in §8. |

## 3. Deliverables produced

- `apps/api/src/Core/SouqSmart.Application/Features/Orders/Checkout.cs` — advisory lock, cart claim, single transaction, expired-hold abort, reservation in offer-id order.
- `.../Features/Orders/OrdersHandlers.cs` — cancel/expiry claims, per-order transaction, vendor cancel with history.
- `.../Features/Orders/VendorOrders.cs` — conditional transition, parent derivation, transaction.
- `.../Domain/Entities/Orders.cs` — derivation ignores cancelled siblings; `PendingPayment` rule first.
- `.../Common/Abstractions/IOrderStore.cs` — `AcquireCheckoutLockAsync`, `TryMarkOrderCancelledAsync`, `TryUpdateOrderStatusAsync`, `TryTransitionVendorOrderAsync`, per-user coupon increment.
- `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Stores/OrderStore.cs` — EF/SQL implementations; `FindOwnedAsync` no longer tracks (fresh response).
- `apps/api/src/Presentation/SouqSmart.API/HostedServices/PaymentWindowExpiryService.cs` — `RunOnceAsync`.
- `apps/api/tests/SouqSmart.Tests/S7/Database/CheckoutConcurrencyTests.cs` — 15 proofs.
- `apps/api/tests/SouqSmart.Tests/S7/OrderStatusDerivationTests.cs` — 21 derivation tests.
- `apps/api/tests/SouqSmart.Tests/S7/S7CrossOwnerTests.cs` — cross-customer and cross-company 404.
- `apps/api/tests/SouqSmart.Tests/S7/S7RateLimitTests.cs` — checkout and order-write 429.
- `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt` — 80.

## 4. Decisions applied (CLOSED)

1. The S7 proofs are done now, before S8. CLOSED.
2. `GET /shipping/areas` is anonymous; it returns public service-area rows only. CLOSED.
3. Legacy `quantity_released` stays NULL (`int?`, migration `MakeQuantityReleasedNullable`); new Release rows always write the quantity; trigger untouched. CLOSED.
4. Idempotency retention stays 24h; an expired key replays or fails on the converted cart, never duplicates. CLOSED.
5. Cancel cancels the vendor orders and derives the parent in the same transaction and restores stock once. CLOSED.

## 5. Open decisions that gate later phases

Unchanged: OD-01, OD-02, OD-03, OD-22, OD-25, OD-30, OD-44.

## 6. Verified repository state

```
dotnet build SouqSmart.slnx -c Release → 0 Warning(s), 0 Error(s)
full suite twice on disposable PostgreSQL 16.4 → Passed! 403/403 (80 database), both runs
dotnet test --filter Category=Database → Passed! 80/80
dotnet ef migrations has-pending-model-changes → No changes have been made to the model since the last migration.
```

After `84de8e7`: build 0/0 and **408/408 (80 database) twice**; no model drift; `git status` clean except
the untracked handoff copy.

Extended HTTP smoke (real API, disposable PostgreSQL 16.4, scripted with curl; redacted):

```
register 201 · verify 200 · login/cookies ss_session + ss_csrf
cart add two companies 200/200 · coupon SAVE5 200
checkout validate 200 · shipping-options 200 ([Standard 10.00, codAvailable true])
confirm key smoke-key-1 → 200 SS-2026-1 PendingPayment, grandTotal 50.00,
vendorOrders SS-2026-1-V01 25.00 + SS-2026-1-V02 30.00, snapshots sku SMOKE-A-1/B-1 25.00/30.00
same key replay → 200, byte-identical body
same key, expectedGrandTotal 45 → 409 IDEMPOTENCY_KEY_REUSED
vendor A PATCH Processing → 200, parent PendingPayment → Processing
vendor B PATCH Cancelled → 200, parent stays Processing (vendor A open)
vendor B PATCH Processing from Cancelled → 409 CONFLICT
order SS-2026-2 confirmed (key smoke-key-2) · inventory on_hand 4/4, reserved 0/0 →
cancel 200 → on_hand 5/5, reserved 0/0; ledger Sale -1 (4) ×2 and Return +1 (4, quantity_released 0) ×2
GET /shipping/areas anonymous → 200
checkout bucket: 40 × 200 then 429 RATE_LIMITED
customer 2 GET order 1 → 404 · tracking: buyer 200, owning vendor 200, other vendor 404,
other customer 404, anonymous 401 · vendor 2 PATCH vendor order 1 → 404
```

Divergences seen during the run, both outside the product code:

1. Vendor orders were advanced from `PendingPayment` to `Paid` by SQL before the vendor transitions,
   because no payment route exists before S8. The S7 state machine itself rejected every illegal move.
2. A shipment row was seeded with `status = 'Shipped'`, which is not a `ShipmentStatus` member; the
   tracking read returned 500 until the row was corrected to `InTransit`. The column has no check
   constraint, so bad direct SQL reaches the enum converter. No product code was changed for this;
   note it as a schema hardening candidate for S9 (shipments).
3. `POST /cart/coupon` does not exist; the route is `POST /cart/apply-coupon`.

Mutation proofs (each protection disabled, the named test FAILED, restored, suite green):

| Protection | Mutation | Failing test |
|---|---|---|
| Advisory lock per key | lock call removed | `Twenty_concurrent_confirms_with_one_key…` |
| Key reuse check | hash comparison forced false | `The_same_key_with_a_different_payload…` |
| Single cart conversion | claim forced false | `Twenty_different_keys_on_one_cart…` |
| Stock conditional guard | `>= quantity` predicate removed | `Two_customers_racing_for_the_last_unit…` |
| Coupon cap | cap predicate removed | `A_coupon_with_three_redemptions…` |
| Order numbers | sequence replaced by constant 1 | `Fifty_parallel_checkouts…` |
| Checkout transaction | transaction replaced by a no-op scope | `A_failure_between_reserve_and_commit…` |
| Cancel/expiry claim | claim forced false | `Cancel_and_expiry_racing…` |
| Vendor conditional update | `status = from` predicate removed | `Two_vendor_transitions_racing…` |
| Parent derivation | recompute forced off | `Two_vendor_transitions_racing…` |
| Deadlock-free reservation order | `OrderBy(offerId)` removed | `Carts_with_the_same_items_in_opposite_order…` |

The mutation harness was a temporary Node script outside the repository; it restored every file and
rebuilt (0/0) before ending.

## 7. Constraints and guardrails for the next agent

Same as before: no frontend or `packages/*` changes; no `.env` access; no Supabase contact; RLS in
the same migration as any new table; error envelope, lowercase routes, cookie session + CSRF kept;
small commits that build 0/0; no push, merge or history rewrite. `Souq-Smart-S5-Continuation-Handoff.md`
stays untracked.

## 8. Explicitly not done

1. Cancel-vs-vendor-status update as a direct race is **structurally impossible** in S7: a customer
   cancel exists only while the parent is `PendingPayment`, where no vendor transition is legal. The
   equivalent guard is proven by the two-vendor-transition race.
2. No new migration; no model drift.
3. CI not run. Nothing applied to Supabase.
4. Storage upload stays `503 STORAGE_NOT_CONFIGURED` until OD-25; the smoke never calls it.

## 9. Next phase — first actions

1. Start S8 from `docs/handoff/phase-6-s8-progress.md` and `docs/backend/04-implementation-slices.md` §S8.
2. Keep the webhook policy recorded here: provider-keyed bucket, 60/min, idempotent `(provider, provider_reference)`.
3. Run the authorization sweep over all served routes (Part B of the S8 task) before adding S8 routes.

## 10. Handoff acceptance checklist

- [x] Defects A–E applied or verified against the contract.
- [x] Every mandatory PostgreSQL proof present (15 database tests).
- [x] Every protection disabled once, the test shown failing, restored, suite green.
- [x] Test gaps closed: cross-owner routes, response equality, write rate limits.
- [x] Guards updated (database baseline 80; routes 96, tables 54, migrations 10 unchanged).
- [x] Build 0/0, suite 403/403 twice, no model drift.
- [x] Extended HTTP smoke run executed against a real API and a disposable database on 2026-12-13.
- [x] Every divergence from that run recorded in §8.
- [x] CI not run, Supabase untouched, stated here.
- [x] S8 prompt included.

## COVERAGE

Spec routes implemented: **96 / 150 (64%)**. Spec entities implemented: **54 / 74 (73%)**.
Proposed additions: none added in this phase. Migrations: 10 (unchanged). Checked against
`docs/api/endpoint-registry.md` and the route count in `SchemaAndRoutesTests`.

Remaining by slice: S8 payments and bank transfer (`/payments`, webhook policy), S9 shipping and
shipments, S10 reviews, S11 quotations, S12 promotions, S13–S20 admin, finance, notifications.

## Debt

Rate limits verified only locally; Supabase pre-apply checklist; OD-25 storage and SQL seeding;
no payment provider; CI not run; `shipments.status` has no check constraint (a bad direct write made the
tracking read fail with 500 — S9 hardening candidate).

## Ready-to-use S8 prompt

> Implement S8 (payments, bank transfer proof, provider decision) on branch `backend-implementation`,
> starting from `docs/handoff/phase-6-s7-hardening.md`. Payment methods stay COD and bank transfer;
> card sits behind a disabled flag; no provider flow and no webhook route (OD-03 still open). Deliver
> the S8 routes and tables in one migration with RLS. Record the webhook policy: provider-keyed
> bucket, 60/min, idempotent `(provider, provider_reference)` replay. First run the S7 extended HTTP
> smoke left NOT VERIFIED here and add the paused-company vendor-order scope test. Run the quality
> gate twice, write `docs/handoff/phase-6-s8-implementation.md` in the 10-section format and append it
> to `docs/handoff/README.md`. Do not touch frontend apps. Do not apply anything to Supabase.
