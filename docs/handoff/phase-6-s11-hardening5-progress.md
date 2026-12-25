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
