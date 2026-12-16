# Phase 6.10 — the second CI run and the confirmation-race fix

**Status:** COMPLETE · **Date:** 2026-12-16 · **Branch:** `backend-implementation` · **Base commit:** `62fb643`

## 1. Phase identity and status

Follow-up to S8. No new slice was started. This fixes the one database test that failed on the
second real GitHub Actions run, after the stock-code fix (`phase-6-ci-first-run.md`) was pushed.

## 2. What CI reported

The database step ran 87 tests: **86 passed, 1 failed**; the checkout last-unit test now passes.

```text
SouqSmart.Tests.S8.Database.FinanceConcurrencyTests
  .Twenty_concurrent_confirmations_write_one_transition_one_ledger_row_and_one_audit
Expected attempts.Count(result => result is null) to be 1 because exactly one confirmation may win, but found 2.
```

## 3. Root cause

`ConfirmTransferHandler` (`Features/Finance/FinanceQueries.cs`) reads the payment, checks
`IsCapturable`, then calls `PaymentCapture.ApplyAsync`. That helper does the real decision with one
conditional statement (`TryMarkPaymentPaidAsync`: `Pending|Authorized → Paid`) and returns `false`
when another writer already captured the row.

The handler **ignored that return value**. A parallel confirmation that read the row before the
winner committed passed the `IsCapturable` check, lost the conditional update, then still wrote a
`TransferConfirmed` audit row, committed, and answered success. The sequential repeat is refused
correctly because it reads `Paid`; only the race window leaked a second success.

Locally the same test failed **25 of 25** runs before the fix, with 19–20 "winners" instead of 1
(the slower the winner's transaction, the more racers read `Pending` first).

## 4. Decision: production code changed

RACE-04 and INV-41 give one capture winner. The contract treats a repeat confirmation as
`409 ILLEGAL_STATE_TRANSITION` (the handler already throws that when the payment is not capturable).
So the loser of the race must get the same answer, not a second success.

Fix: keep the `bool` returned by `PaymentCapture.ApplyAsync`; if it is `false`, throw
`BusinessRuleException(ErrorCodes.IllegalStateTransition)` before the audit row is written. The
transaction rolls back, no second audit row, no second response. No HTTP status, envelope, route or
schema change.

Other callers of `PaymentCapture.ApplyAsync` were checked and left as they are:

- `PaymentWebhookHandler`: ignores the result on purpose. RACE-04 says a duplicate webhook is
  acknowledged as success and changes nothing; it writes no audit row on this path.
- `VendorOrder` COD delivery (`VendorOrders.cs`): the delivery transition is already conditional;
  if the capture loses to a parallel path, no side effect happens and the delivery still commits.

## 5. Fragile tests found and fixed

None. The failing test was correct and was not weakened. It already asserted one winner, one `Sale`
ledger row, one `TransferConfirmed` audit row, one invoice and the `Paid` states. No other test in
the suite ignores a conditional-write result this way (the checkout handler was fixed in 6.9; the
vendor-order and coupon paths check their results).

## 6. CI conditions checked

Same workflow as 6.9 (`.github/workflows/api.yml`, `postgres:16-alpine`, one throw-away database per
run, serial `PostgresCollection`). The local loop on a fresh PostgreSQL 16.4 used the same isolated
per-provider contexts and fixed clock as CI.

## 7. Loop results (fresh PostgreSQL 16.4 on port 55436, throw-away database per run)

| Run | Result |
|---|---|
| Single test before the fix, 25 runs | 25 failed (19–20 nulls instead of 1) |
| Single test after the fix, 25 runs | 25 passed, 0 failed |
| Database tests (`Category=Database`) after the fix | 87/87 passed |
| Full suite after the fix, 2 runs | 428/428 each, 0 failed |

## 8. Verified state

- `dotnet build -c Release`: 0 warnings, 0 errors.
- Database tests: 87, matching `database-test-baseline.txt`.
- `git status`: clean except the untracked `Souq-Smart-S5-Continuation-Handoff.md`.
- No `.env` file opened, no hosted database contacted, no schema or migration change.

## 9. Explicitly not done

- No new slice, no frontend or `packages/*` change.
- No change to the webhook or COD capture paths.
- Nothing pushed by this work; the user pushes.

## 10. Next actions

1. Push `backend-implementation` and re-run CI.
2. The database step should pass 87/87. If anything fails, record the message verbatim in a new
   handoff row (6.11).
