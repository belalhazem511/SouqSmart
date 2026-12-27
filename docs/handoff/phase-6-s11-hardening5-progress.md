# Phase 6 — S11 hardening PART 5 progress (soak closure and read-back gaps)

Branch: `backend-implementation` (local only). S11 stays HARDENED until A–E of part 5 are proven.
Part 4 ended at `3a1c0d5` (S11 HARDENED: soak E not completed, 66 read-back gaps).

## Owner decisions (recorded)

1. Finish the soak BEFORE S12, on the FINAL commit, and repeat the final gate before any COMPLETE
   claim. **CLOSED.**
2. Close the 66 read-back gaps BEFORE any S12 feature, in this order: (a) auth and account,
   (b) cart, checkout, orders and payments (money paths), (c) everything else. **CLOSED.**
3. First Admin creation: do NOT build it now. It is the FIRST task of S12: a one-time CLI or dev
   tool, not referenced by the API project and excluded from publish output, refuses a non-local
   database unless `SOUQ_ALLOW_REMOTE_MIGRATE=yes` is set in that shell, takes the email and the
   initial password from the process environment or a hidden prompt (never command-line arguments,
   never logged or written to a file), idempotent, writes an audit entry, creates the account with
   the Admin role and forces 2FA enrolment before any admin permission works. The gap stays
   documented until then. **CLOSED.**
4. Who decides returns stays OPEN (hybrid behind configuration recommended; no behaviour change;
   money stays gated `POLICY_TBD` / `FEATURE_DISABLED`). The S11 migration is FROZEN (new
   migration only). **OPEN / CLOSED.**

## Step 0 — baseline (local disposable PostgreSQL 16.4, host checked LOCAL, fresh database from zero)

Build 0 warnings / 0 errors; `has-pending-model-changes`: no changes; 15 migrations (31 files in
`Persistence/Migrations` = 15 pairs + snapshot); 78 tables; 0 without RLS; 160 routes (part 4
measure); database tests 174/174; full suite 589/589. Baseline matches part 4.

## A — gap list truly frozen (commit "S11 part 5 A+C+D")

- `S11/PersistenceReadbackFrozenGaps.cs` (new): the exact 66 gap keys, generated from the registry
  rows that are gaps, and `Maximum = 66` (never increases).
- `S11/PersistenceReadbackRegistry.cs`: `KnownGapCount` removed; the frozen file is the one source.
- `S11/PersistenceReadbackMetaTests.cs`: now fails when (a) a served mutating route has no
  registry row (existing), (b) a route is registered as a gap that is not in the frozen baseline,
  (c) the frozen baseline is longer than `Maximum`, (d) the baseline holds a key that is no longer
  a registry gap, (e) a covered entry names no existing `[Fact]` carrying the Database trait
  (existing). To cover a route: set the registry test name AND delete the key from the frozen file
  in the same commit.
- **Mutation proof M31:** `PATCH api/v1/reviews/{id:guid}` set to a gap → meta-test **FAIL**
  ("found at least one item {PATCH api/v1/reviews/{id:guid}}"); restored → PASS.

## C — CI exact-count gate without namespaces

- `.github/workflows/api.yml`: the `database_classes` check (namespace string `*.Database.`) is
  removed. The gate now relies only on the `--filter "Category=Database"` run and the exact
  equality of total / executed / failed against `database-test-baseline.txt`. A moved test keeps
  its place; a test that loses the trait drops out of the run and the equality fails.
- `tests/SouqSmart.Tests/S11/DatabaseTestInventoryTests.cs` (new unit test, no Database trait):
  reads the same baseline file and counts the assembly's `[Fact]` methods whose class carries
  `[Trait("Category","Database")]`; it must equal the baseline integer. A lost trait or a new
  database test without a baseline update fails in the unit part of the suite, before CI.
- **Mutation proof M32:** Database trait removed from `CodOrderTests` → inventory test **FAIL**
  ("found 172, expected 176") and `--filter "Category=Database"` gave **172** (baseline 176 would
  fail the gate); restored → PASS. CI was NOT run.
- Local reproduction of the gate on the final tree: `--filter "Category=Database"` gives 176 =
  baseline 176 (run in the final gate).

## D — COD failure paths (real API on PostgreSQL)

- `CodOrderTests.Cod_order_cannot_be_delivered_twice_and_captures_payment_exactly_once`: a second
  `Delivered` by the vendor and a customer cancel after delivery are both refused (400/409); the
  payment stays Paid with the same timestamp, one Sale ledger row, one invoice, stock 4/0, vendor
  order Delivered, parent order Delivered.
- `CodOrderTests.Cod_order_cancel_is_refused_after_processing_and_there_is_no_delivery_failure_transition`:
  there is NO delivery-failed/refused state in `VendorOrderStatus` (checked by the test) — recorded
  as a gap; a customer cancel after `Processing` is refused; an unknown status string is 400; rows
  unchanged (order not cancelled, vendor order Processing, stock 4/0 with no Return transaction,
  payment Pending, no Sale row, no invoice).
- **Defect found and fixed (failing test first):** an unknown status string on
  `PATCH /api/v1/vendor/orders/{id}/status` answered **500 SERVER_ERROR** because the handler used
  `Enum.Parse`. `UpdateVendorOrderStatusHandler` now uses `Enum.TryParse` (rejects numeric
  strings too) and throws `VALIDATION_ERROR` (400). **Mutation proof M33:** restore `Enum.Parse` →
  the named test **FAIL** ("found 500"); restored → PASS.
- Baseline 174 → **176** (+2 COD tests).

## Worktree verification

- `f820593` (A+C+D): temporary worktree build **0 warnings / 0 errors**, full suite **592/592**
  (176 database + 416 non-database).
- `bbb7063` (B(a) account): temporary worktree build **0 warnings / 0 errors**, full suite
  **596/596** (180 database + 416 non-database).
- `21751ab` (B(a) auth): temporary worktree build **0 warnings / 0 errors**, full suite
  **605/605** (189 database + 416 non-database).

## B — closing the read-back gaps (order: (a) auth and account, (b) money, (c) rest)

### Group (a) — account: 6 routes closed (commit "S11 part 5 B(a): account read-back tests")

`S11/Database/AccountPersistenceTests.cs` (4 tests, real PostgreSQL, fresh `DbContext` read-back):

| Route | Test | Negative cases |
|---|---|---|
| `PATCH /api/v1/account/profile` | `Profile_patch_is_stored_and_an_invalid_patch_changes_nothing` | locale `fr` → 400, stored row unchanged |
| `POST /api/v1/account/addresses` | `Addresses_create_update_default_archive_and_refusals_are_stored` | — |
| `PATCH /api/v1/account/addresses/{id:guid}` | same | another user's address → 404; unknown id → 404; row unchanged |
| `DELETE /api/v1/account/addresses/{id:guid}` | same | another user's address → 404; row not archived |
| `POST /api/v1/account/switch-role` | `Switch_role_stores_the_active_role_and_company_and_refuses_a_non_member` | non-member company → 4xx (observed 404), session unchanged |
| `POST /api/v1/account/deactivate` | `Deactivate_marks_the_account_and_revokes_the_sessions_in_postgresql` | revoked session answers 401 after |

Read-back notes: address delete is a soft archive (`ArchivedAt` set, default cleared); switching
role writes `sessions.active_role` / `active_company_id`; deactivation sets
`user_accounts.deactivated_at` and revokes every session. No defect found in these routes.

Registry: 6 rows now covered, removed from `PersistenceReadbackFrozenGaps` (66 → 60, Maximum set
to 60). Baseline 176 → 180. Meta-test + inventory test pass.

### Group (a) — auth: 10 routes closed (commit "S11 part 5 B(a): auth read-back tests")

`S11/Database/AuthPersistenceTests.cs` (9 tests, real PostgreSQL, fresh `DbContext` read-back):

| Route | Test | Negative cases |
|---|---|---|
| `POST auth/register` | `Register_stores_the_account_role_profile_and_token_and_refuses_a_duplicate` | duplicate email 409, weak password 400, no extra row |
| `POST auth/verify-email` | `Verify_email_marks_the_account_consumes_the_token_and_creates_a_session` | wrong code 400, token still Pending (1 attempt), no session |
| `POST auth/resend-code` | `Resend_code_supersedes_the_old_token_and_answers_the_same_for_unknown_or_verified_emails` | verified and unknown email both 202, no new token |
| `POST auth/login` | `Login_stores_the_session_and_a_wrong_password_counts_a_failed_attempt` | wrong password 401 + count 1, vendor mode 403, no session |
| `POST auth/logout` | `Logout_revokes_the_caller_session_or_every_session_with_all_devices` | anonymous 401, single-device leaves the other session |
| `POST auth/forgot-password` | `Forgot_and_reset_password_replace_the_hash_and_revoke_all_sessions` | — |
| `POST auth/reset-password` | same | wrong code 400, hash and sessions unchanged |
| `POST auth/verify-2fa` | `Two_factor_login_accepts_one_totp_code_once_and_rejects_a_replay` | replay of the same time step 401, unknown challenge 400 |
| `POST auth/recover-2fa` | `Recovery_code_consumes_once_revokes_old_sessions_and_rejects_reuse` | reused code 401, no new session |
| `POST auth/google` | `Google_sign_in_answers_not_configured_and_writes_nothing` | empty token 400, no user/session/audit row written |

Read-back notes: register stores only the PBKDF2 hash, the Customer role and one
`email_verification` token hash; verify-email consumes the token and starts the first session;
reset-password replaces the hash and revokes every session (`PasswordReset`); verify-2fa stores the
used TOTP step so a replay in the same window is refused; recover-2fa consumes the recovery code and
revokes every old session (`TwoFactorRecovered`); google writes nothing in S1. No defect found.

**Mutation proofs:** M34 (remove `token.Consume` in VerifyEmail) → named test **FAIL**
("found Pending"); M35 (remove `session.Revoke` in Logout) → named test **FAIL**
("RevokedAt found null"); both restored → PASS.

Registry: 10 rows now covered, removed from `PersistenceReadbackFrozenGaps` (60 → 50, Maximum set
to 50). Baseline 180 → 189. Meta-test + inventory test pass; `--filter "Category=Database"` gives
189/189. Group (a) is CLOSED.

### Remaining gaps (50) — next in this order

- **(b) money — 13:** `DELETE cart/coupon`, `DELETE cart/items/{itemId:guid}`,
  `PATCH cart/items/{itemId:guid}`, `POST cart/apply-coupon`, `POST cart/merge`,
  `POST checkout/shipping-options`, `POST checkout/validate`,
  `POST admin/payments/{id:guid}/confirm`, `POST admin/settlements`, `POST payments`,
  `POST payments/{id:guid}/retry`, `POST payments/{id:guid}/transfer-proof`,
  `POST webhooks/payments/{provider}`. Strictest checks: totals, snapshots, stock, ledger rows,
  idempotency records read back and equal to the response.
- **(c) rest — 37:** see `S11/PersistenceReadbackFrozenGaps.cs`.

## E — soak on the final commit: NOT RUN YET

Not started in this session (the gap list is not closed, and nothing may change after the soak).
The next session runs it on the final commit with per-run progress written after every run
(run number, pass/fail counts, failing test names, start/end time, failing test duration from the
trx), at least 100 S11+persistence database runs, full suite 5 times and once with
`DOTNET_PROCESSOR_COUNT=1`, then the final gate twice. **E is NOT proven; S11 stays HARDENED.**

## Session cleanup (so the next session starts fresh)

Local PostgreSQL stopped, temporary files/worktrees removed, `souqsmart_p5_base` dropped.

## Status at the end of this session

Commits on `backend-implementation`: `f820593` (A+C+D), `bbb7063` (B(a) account 6 routes),
`21751ab` (B(a) auth 10 routes), plus this docs update. Proven: A, C, D, and 16 of the 66 gaps;
group (a) auth and account is closed. NOT done: 50 gaps (13 money, 37 rest), E soak, coverage
re-measure, final gate twice, the 10-section implementation rewrite / README / S12 prompt for
part 5. **S11 stays HARDENED.**

Resume: send the same part 5 prompt. Step 0 baseline is now 605 tests (database 189, baseline
file 189), 66 → 50 gaps, build 0/0. Next commit should close the money group, then the rest.
Worktree check: `git worktree add --detach /d/tmp/wt5-<c> <c>`, build Release, full suite,
remove the worktree.

---

# Session 2 (continuation) — owner decisions update, money group closed, soak

## Owner decisions replaced / added (recorded)

2. *(replaces "close all 66 before S12")* The 13 MONEY routes get read-back tests NOW. The 37
   remaining non-money gaps do NOT block S12: they stay in the frozen gap baseline (it may only
   shrink) and become the named **pre-launch gate "persistence audit PART 6"**. Every later slice
   must also close the read-back tests of the routes in the area it touches. **CLOSED.**
3. *(replaces "close all 66 before S12")* S11 may be set to COMPLETE when A, C, D, E and the 13
   money routes are proven; the 37 are a pre-launch blocker, not a reason to keep S11 HARDENED.
   **CLOSED.**
4. First-Admin bootstrap tool: own small task right after S11 / FIRST task of the S12 prompt (same
   requirements as decision 3 of session 1: one-time CLI/dev tool, not referenced by the API
   project, excluded from publish, refuses a non-local database unless
   `SOUQ_ALLOW_REMOTE_MIGRATE=yes`, email and password from env or hidden prompt, never args/logs/
   files, idempotent, audit entry, Admin role, forces 2FA before any admin permission). **CLOSED.**
5. Who decides returns stays OPEN; S11 migration FROZEN (new migration only). **OPEN / CLOSED.**

## Step 0 — resume verification (HEAD `4393439`, local disposable PostgreSQL 16.4, host LOCAL)

- Commits since the last tested commit `21751ab`: `4393439` docs only (progress + worktree result
  recorded; built and tested as `21751ab` in its worktree, docs commit itself has no code).
- Fresh local PostgreSQL started on the disposable cluster; build **0 warnings / 0 errors**; full
  suite **605/605** (database 200? no: 189 at that point) on HEAD before any change.
- Counts re-checked: 15 migrations (31 files in `Persistence/Migrations` = 15 pairs + snapshot),
  78 tables, 160 routes, 50 gaps.

## B(b) — money group closed (commit `acdd1ab`)

`S11/Database/MoneyPersistenceTests.cs` (11 tests, real PostgreSQL through the real
`WebApplicationFactory` host, fresh `DbContext` read-back, real HMAC webhook verifier with a
test-only secret in the in-memory test config):

| Route(s) | Test | Strict checks |
|---|---|---|
| `PATCH cart/items/{itemId}`, `DELETE cart/items/{itemId}` | `Cart_lines_can_be_updated_removed_and_refusals_leave_the_rows_unchanged` | quantity stored = response; out-of-stock 409, zero 400, foreign PATCH 404, foreign DELETE 204 and row intact; delete removes the row once |
| `POST cart/apply-coupon`, `DELETE cart/coupon` | `Cart_coupon_is_applied_replaced_refused_and_removed_in_postgresql` | `carts.coupon_id` stored; discount/grand total = response; invalid / expired / second coupon refused with `carts` unchanged; `RedeemedCount` stays 0; delete clears the column; anonymous 401 |
| `POST cart/merge` | `Cart_merge_moves_guest_lines_once_and_marks_the_guest_cart_converted` | guest cart status `Converted` once; Sum/Max/KeepUser quantities; second merge no change; unknown strategy 400; anonymous 401 |
| `POST checkout/validate`, `POST checkout/shipping-options` | `Checkout_validation_and_shipping_options_answer_without_writing_any_row` | totals and item lines; seeded rate returned; order/payment/idempotency/audit/reservation counts, cart item, stock and cart status unchanged |
| `POST admin/payments/{id}/confirm` | `Bank_transfer_confirmation_captures_once_and_writes_payment_order_ledger_invoice_and_audit` | proof required first; 20 concurrent confirmations -> exactly one 200 and 19 x 409; payment Paid with `TRANSFER:BANK-REF-1`, `ReceivedById` admin, paidAt = row; group/order/vendor order Paid; one Sale ledger row; one invoice; one audit; stock 4/0; second confirm 409 no extra rows |
| `POST admin/settlements` | `Settlement_draft_stores_the_ledger_totals_and_a_second_period_is_refused` | Draft row equals response; gross 100, commission 10, refund 5, adjustment 2, net 87; duplicate period 409; bad period 400; unknown company 404; forbidden 403; anonymous 401; ledger untouched |
| `POST payments` | `Payment_initiation_creates_one_attempt_and_replays_the_same_key` | payment row + `payments.initiate` idempotency record (Completed, 201, ResourceType Payment, ResourceId) equal the response; replay same result no second row; key reuse 409; Card 409; amount mismatch 409; unknown method 400; foreign order 404; 20 concurrent same-key -> one payment, one record |
| `POST payments/{id}/retry` | `Payment_retry_creates_one_new_attempt_and_refuses_a_pending_one` | pending 409; failed -> new Pending row (same method/amount) linked to a `payments.retry` record; original stays Failed; replay; key reuse 409; foreign 404; **unknown/numeric method 400 (defect fix)** |
| `POST payments/{id}/transfer-proof` | `Transfer_proof_is_stored_with_its_audit_row_and_refusals_write_nothing` | trimmed reference, date, declared amount, bank, submittedAt = row; one `TransferProofSubmitted` audit; `payments.transfer-proof` record (202); replay same submittedAt; key reuse 409; amount mismatch 409 no write; COD 409; foreign 404; 20 concurrent same-key -> one audit, one record |
| `POST webhooks/payments/{provider}` | `Payment_webhook_rejects_tampered_stale_or_unknown_requests_and_writes_nothing` and `Payment_webhook_capture_applies_once_and_stores_provider_ledger_and_invoice` | missing/wrong/unknown-provider/stale/tampered 401; bad JSON and missing event id 400; unknown type 200 no write; amount mismatch 409 rollback; capture -> Paid, Provider `test`, ProviderReference, ProviderEventId, group/order/vendor order Paid, one Sale row, one invoice, `webhook.test` record; replay once; `payment.failed` -> Failed + `PaymentFailedByWebhook`; late capture -> Adjustment only; 20 concurrent same event -> one Sale/invoice/record |

Defect found (failing test first): `POST /payments/{id}/retry` with an unknown or numeric method
answered **500 SERVER_ERROR**. Fixed in `RetryPaymentValidator` (method must be null or one of the
four names) and `RetryPaymentHandler` (`Enum.TryParse` + numeric-string rejection -> 400
`VALIDATION_ERROR`). Mutation proofs: **M36** (fix reverted -> FAIL 500, restored PASS), **M37**
(webhook amount guard removed -> mismatch 200, FAIL, restored PASS), **M38** (`cart.ApplyCoupon`
removed -> coupon not stored, FAIL, restored PASS). All recorded in `s11-mutation-proofs.md`.

Registry: 13 rows covered; `PersistenceReadbackFrozenGaps`: 50 -> **37** (Maximum 37); baseline
189 -> **200**. On the commit tree: full suite **616/616** and `Category=Database` **200/200**.
Worktree at `acdd1ab`: build **0 warnings / 0 errors**, full suite **616/616**.
Test-host config added (test-only, in memory): `Payments:Webhook:Secret`/`Providers`/
`ToleranceSeconds` and larger bursts for CartWrite, CouponApply, Checkout, PaymentWrite, Webhook.

## Coverage re-measured (mechanical, final code)

The built API was started once on a disposable local database (`Development`, local
`DATABASE_URL` passed in the process environment), `/openapi/v1.json` was fetched and a Node
script matched the 150 `| METHOD | /path |` rows of `docs/api/endpoint-registry.md` after
normalising parameters (`:id`, `{id}`, `{id:guid}` -> `{}`) and stripping the `/api/v1` prefix:

- **130 / 150** registry rows matched (87%); **160** routes served (never used as spec coverage);
  **30** served routes outside the registry shape (accepted proposals / renames); **20** registry
  rows not served = 2 S5 vendor-offer shape divergence + 10 S12 + 8 S13.
- **Spec entities 69 / 74** and **15 migrations / 78 tables** unchanged: `git diff 3a1c0d5..HEAD`
  touches no file under `Domain/Entities` or `Persistence/Migrations` (only `Payments.cs` and
  `VendorOrders.cs` changed in `apps/api/src`).
- No route was added in part 5, so the route numbers equal part 4.

## E — soak on the final code (commit `acdd1ab` code; started 2026-12-27 11:37 UTC)

Script: `apps/api/soak/soak-s11.sh` (tracked). It checks the host (LOCAL / stop on REMOTE), runs
with `--no-build`, captures output + trx per run, and appends one line after EVERY run to
`/d/tmp/s11-soak-progress.txt` (phase, run, exit, total/passed/failed, start/end UTC, failing test
names, failing durations from the trx, trx and log paths). A failure stops the loop without retry;
a re-run resumes at the next recorded run number. Failures also copy the tail of the PostgreSQL
log.

- Phase `db`: the 79 tests of `SouqSmart.Tests.S11.Database` (S11 HTTP, read-back, registry meta,
  inventory, cursor, onboarding, governance, COD, auth, account, money) x **100 runs**.
- Phase `full`: full suite x **5**; phase `single`: full suite once with `DOTNET_PROCESSOR_COUNT=1`.

### Run 32 FAILED — real defect found and fixed (commit `f36ad66`)

`phase=db run=32 exit=1 total=79 passed=78 failed=1` at 12:01:55 UTC, failing test
`AuthPersistenceTests.Two_factor_login_accepts_one_totp_code_once_and_rejects_a_replay`:
`Expected replay.StatusCode to be 401, but found 200` (trx duration 1.35 s, test ran at 12:01:30
UTC, on a 30-second boundary).

- **Cause:** the replay guard stored `now.ToUnixTimeSeconds() / 30` (the *clock* step). A code
  generated and used at the end of step N was still inside the ±1 TOTP window after the boundary
  (clock step N+1), so `TryConsumeTwoFactorStep(N+1)` saw `N+1 > N` and accepted the SAME code
  again. A replay of a TOTP code was possible inside the drift window, i.e. the replay
  protection was incomplete. This is a wall-clock-boundary defect (criterion D class).
- **Fix (`f36ad66`):** `ITotpService.TryVerify(...)` now reports the step of the matched code
  (`TotpService` returns `counter + offset`); `VerifyTwoFactorHandler` and
  `EnableTwoFactorHandler` consume that matched step. Same behavior for every in-window use,
  but step N can only be consumed once whatever the clock does.
- **Regression test:** `AuthPersistenceTests.Two_factor_code_used_in_its_step_stays_refused_after_the_step_boundary`
  (seeds the account with a used previous step, sends the previous step's code while it is still
  inside the window -> 401 `TWO_FACTOR_INVALID`, no session, attempt registered, stored step
  unchanged; a fresh-step code still signs in). Deterministic: no wall-clock boundary needed.
- **Mutation proof M39:** revert to the clock step -> the new test FAILS (200), restore -> PASS.
- **Baseline:** 200 -> **201** (`database-test-baseline.txt` updated in the same commit). Full
  suite on the fixed tree **617/617**, `Category=Database` **201/201**, build 0 warnings / 0
  errors.
- **Soak restarted from run 1 on `f36ad66`** (final code = `f36ad66`): the earlier 13-31 green
  runs belong to `acdd1ab` binaries and no longer count.

### Results on the final code `f36ad66` (script `apps/api/soak/soak-s11.sh`)

Every run was started with the local connection string in the process environment only, host
checked and printed as LOCAL. One line per run is in `/d/tmp/s11-soak-progress.txt` (scratch; not
committed); trx + log per run in `/d/tmp/soak`. No retry, no skip, no added sleep.

- **Phase `db` — 100 / 100 runs, 0 failures.** Runs 1..100, 2026-12-27 12:11:11Z .. 13:36:25Z,
  every run `exit=0 total=80 passed=80 failed=0` (the 79 S11 database tests plus the new TOTP
  boundary test). Run 32 — the position that failed on `acdd1ab` — is green here.
- **Phase `full` — 5 / 5 runs, 0 failures.** Runs 1..5, 13:36:38Z .. 13:46:05Z, every run
  `exit=0 total=617 passed=617 failed=0`.
- **Phase `single` — 1 / 1 run, 0 failures.** `DOTNET_PROCESSOR_COUNT=1`, 13:46:33Z .. 13:50:09Z,
  `exit=0 total=617 passed=617 failed=0` (3 m 36 s).

### Final gate, run twice on `f36ad66` (after the soak, nothing changed between the runs)

| Gate | Command | Result |
|---|---|---|
| 1 | `dotnet build SouqSmart.slnx -c Release` | 0 warnings, 0 errors |
| 1 | `dotnet test tests/SouqSmart.Tests -c Release --no-build` | **617 / 617** (1 m 25 s) |
| 1 | `--filter "Category=Database"` | **201 / 201** = `database-test-baseline.txt` |
| 2 | same full suite | **617 / 617** (1 m 37 s) |
| 2 | same `Category=Database` filter | **201 / 201** |

**E is PROVEN. S11 is COMPLETE per owner decision 3** (A, C, D, E and the 13 money routes are
proven; the 37 non-money gaps stay as the pre-launch gate "persistence audit PART 6").
`git status` is clean except the untracked `Souq-Smart-S5-Continuation-Handoff.md` (not part of
this work and left untouched).

### Part 5 commit list

`f820593` (A+C+D), `bbb7063` (account read-back), `21751ab` (auth read-back), `acdd1ab` (money
read-back + retry fix), `f36ad66` (TOTP replay fix found by soak run 32), `0fb3b44` (docs, PART 6
list, M31-M39, soak runner), and the final results commit (this text). CI was NOT run; the owner
checks GitHub Actions.

