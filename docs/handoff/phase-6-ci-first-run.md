# Phase 6.9 — the first real CI run and the stock-code fix

**Status:** COMPLETE · **Date:** 2026-12-13 · **Branch:** `backend-implementation` · **Base commit:** `ecdc4d1`

## 1. Phase identity and status

Follow-up to S8. No new slice was started. The work fixes the one database test that failed on the
first real GitHub Actions run, audits the sibling race tests for the same class of assumption, and
re-runs the quality gate. Nothing was pushed.

## 2. What CI reported

CI has now run **once**. Result of that run: **86 of 87 database tests passed, 1 failed**; every
other job and step was green.

The failure:

```text
SouqSmart.Tests.S7.Database.CheckoutConcurrencyTests
  .Two_customers_racing_for_the_last_unit_have_one_winner_and_no_leaked_reservation
Expected the failed attempt's code to be "INSUFFICIENT_STOCK" but it was "OUT_OF_STOCK".
```

The test passed locally and on the disposable cluster, so it was a real flaky test, not a CI
misconfiguration.

## 3. Root cause

Checkout has two stock-failure paths, and which one the loser reaches depends on timing:

| Path | Where | Code |
|---|---|---|
| Read-based check | `CartAccess.EnsureQuantity` reads `quantity_on_hand - quantity_reserved` from the offer rows loaded at the start of the confirm | `OUT_OF_STOCK` |
| Conditional update | `StockStore.CreateReservationAsync` runs `UPDATE … WHERE quantity_on_hand - quantity_reserved >= n`; 0 rows → `ReserveStockCommand` throws | `INSUFFICIENT_STOCK` |

If the loser loads the offer rows **after** the winner commits, the read already sees zero available
and the request stops at `OUT_OF_STOCK`. If it loads them **before**, the read passes and the
conditional update is the one that loses, so the request stops at `INSUFFICIENT_STOCK`. Both are
clean `409` business errors; nothing leaks, and exactly one buyer always wins.

Measured on a fresh PostgreSQL 16.4 with a temporary probe (100 races per shape, since removed):

| Racers for the last unit | Runs | `INSUFFICIENT_STOCK` | `OUT_OF_STOCK` | Winners |
|---|---|---|---|---|
| 2 | 100 | 95–98 | 2–5 | exactly 1 in every run |
| 8 | 100 | 199 (of 700 losers) | 501 (of 700 losers) | exactly 1 in every run |

So the code was timing-dependent, and the CI failure was the rarer `OUT_OF_STOCK` branch.

## 4. Decision: production code changed

The contract decides it. `docs/backend/contracts/cart-checkout.md` lists only `OUT_OF_STOCK` for
`POST /checkout/confirm`; `docs/backend/04-acceptance-matrix.md` (RACE-01) and
`docs/backend/04-implementation-slices.md` say the last-unit race answers `409 OUT_OF_STOCK`;
`docs/backend/02-api-contract.md` does not list `INSUFFICIENT_STOCK` at all — that code belongs to
the S5 vendor stock-correction path. The checkout was leaking an internal code, so this is case (b),
an inconsistency, not two equally valid answers.

Fix, in `apps/api/src/Core/SouqSmart.Application/Features/Orders/Checkout.cs`: the confirm handler
catches the hold's `INSUFFICIENT_STOCK` and rethrows `OUT_OF_STOCK`. The HTTP status is unchanged
(`409` for both), the error envelope is unchanged, and the internal `ReserveStockCommand` keeps its
own code for its own callers. A caller can no longer learn which of the two paths lost the race.

Failing test first: the assertion was changed to `OUT_OF_STOCK` before the fix; it failed **5 of 5**
runs with `but "INSUFFICIENT_STOCK" has a length of 18`. After the fix it passed 99/100, 40/40 and
the final loop below.

## 5. Fragile tests found and fixed

| Test | Fragile assumption | Fix |
|---|---|---|
| `S7/Database/CheckoutConcurrencyTests.Two_customers_racing_for_the_last_unit…` | The loser must get one specific code, although two paths can answer | Production code now answers one code; the test asserts exactly `OUT_OF_STOCK` and keeps every other assertion (one winner, one failure, clean business error, zero leaked reservations, on-hand 0, reserved 0, one order, one reservation, loser's cart still `Active`) |

Audited and left unchanged, because they assert invariants rather than interleavings:

- `S5/Database/StockStoreTests`: 50 reservations on 10 units → exactly 10 winners; 10 decrements on
  2 units → exactly 2 winners; confirm-vs-expire → exactly one settlement, with the on-hand count
  asserted per outcome.
- `S6/Database/CartPersistenceTests.Twenty_parallel_merges_have_exactly_one_winner` → one winner.
- `S7/Database/CheckoutConcurrencyTests`: 20 confirms on one key replay one order; 20 keys convert
  the cart once (losers are `CART_EMPTY` by the claim, not by timing); 50 order numbers are distinct;
  opposite-order carts never deadlock; the coupon test uses a `Barrier` start gate and asserts three
  winners and `COUPON_EXHAUSTED` losers; the vendor-transition race asserts one winner and the
  parent derived from whichever transition won.
- `S8/Database/FinanceConcurrencyTests`: one capture out of twenty, one payment out of twenty
  initiations, webhook replay, retention counts — all invariant-based.
- `S1/Database/PersistenceConstraintTests.Only_one_concurrent_caller_consumes_a_recovery_code` →
  one winner.

No test in the suite uses `Task.Delay`, `Thread.Sleep` or wall-clock time; every worker test uses
the fixed clock. No test was deleted, skipped or wrapped in a retry.

## 6. CI conditions checked

`.github/workflows/api.yml` runs `postgres:16-alpine` as a service, sets
`SOUQSMART_TEST_DATABASE` to the maintenance database, runs `--filter "Category=Database"` first and
then `Category!=Database`. The fixture creates one throw-away database per run and drops it, and
every database test sits in the single `PostgresCollection`, so xunit runs them serially — there is
no cross-test interference from parallelism, and local runs use the same shape.

One real gap was found and fixed: `tests/SouqSmart.Tests/database-test-baseline.txt` still said
**80** although S8 had added 7 database tests (87). The gate compares with `>=`, so it passed
silently and would have hidden the loss of those 7 tests. The file now says 87 and names S8.

Mutation proof: with the stock guard (`AND quantity_on_hand - quantity_reserved >= {quantity}`)
removed from `StockStore.CreateReservationAsync`, the test failed **3 of 3** runs — the second buyer
no longer got a clean business code, and the database refused the over-reservation, so the attempt
came back as `UNEXPECTED`. The guard was restored and the test passed again.

## 7. Loop results (fresh PostgreSQL 16.4 on port 55435, throw-away database per run)

| Run | Result |
|---|---|
| Single test, 100 sequential runs after the fix (first loop) | 99 passed, **1 failed**, cause not captured |
| Single test, 40 sequential runs with failure output captured | 40 passed, 0 failed |
| Single test, 100 sequential runs with failure output captured | 100 passed, 0 failed |
| Single test, 100 runs under CPU pressure (beside five full-suite runs) | 100 passed, 0 failed |
| Full suite, 5 sequential runs | 428/428 each, 0 failed |
| Full suite with `DOTNET_PROCESSOR_COUNT=1` | 428/428, 0 failed |

Total after the fix: 339 of 340 single-test runs passed. The one failure was in the first loop,
which captured only the pass/fail flag, not the message; 3 later loops (240 runs, one of them under
load) did not reproduce it. It is recorded here as an open observation, not as a passing check.

## 8. Verified state

- Branch `backend-implementation`, HEAD before this work `ecdc4d1`; two local commits added.
- `dotnet build -c Release`: **0 warnings, 0 errors**.
- Full suite on disposable PostgreSQL 16.4: **428/428**, five times in a row, plus once on one core.
- Database tests: **87**, matching `database-test-baseline.txt` (now 87).
- `dotnet ef migrations has-pending-model-changes`: "No changes have been made to the model since
  the last migration."
- `git status`: clean except the untracked `Souq-Smart-S5-Continuation-Handoff.md` copy.
- Nothing pushed. No `.env` file was opened. No hosted database was contacted.

## 9. Explicitly not done

- No push, merge or history rewrite.
- No new slice, no schema change, no migration.
- No change to `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`.
- No real Supabase contact; no `.env` file read.

## 10. Next actions

1. Read the loop results in §7–§8 before trusting the fix on CI.
2. Re-run CI on the branch; the database step should now pass with 87 tests.
