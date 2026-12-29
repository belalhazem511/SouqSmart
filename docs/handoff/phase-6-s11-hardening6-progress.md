# Phase 6 — S11 hardening PART 6 progress (time-boundary and atomicity audit)

Branch: `backend-implementation`. Start HEAD: `3eb7478` (S11 part 5 end, S11 COMPLETE per owner
decision 3). No push, no merge, no history rewrite (the owner pushes).

Scope of part 6: Step 1 move the soak tool to `tools/soak`; Step 2 TOTP atomicity on real
PostgreSQL; Step 3 time-boundary audit of every one-time or expiring mechanism with tests and
mutation proofs; Step 4 re-soak only if product code changed; then finish docs, the S12 prompt
and a pull request from `backend-implementation` into `main` (not merged).

## Step 0 — resume baseline on `3eb7478` (local disposable PostgreSQL 16.4, host checked LOCAL)

- HEAD `3eb7478`, branch `backend-implementation`, `git status` clean except the untracked
  `Souq-Smart-S5-Continuation-Handoff.md` (left untouched).
- Build `dotnet build SouqSmart.slnx -c Release`: **0 warnings, 0 errors**.
- Full suite `dotnet test tests/SouqSmart.Tests -c Release --no-build`: **617/617**.
- `--filter "Category=Database"`: **201/201** = `database-test-baseline.txt` (201).
- Migrations: 31 files in `Persistence/Migrations` = 15 pairs + snapshot (15 migrations).
- 160 routes, 78 tables, `has-pending-model-changes` clean: recorded at part 4/5 on unchanged
  schema code; re-measured in Step 3/4 where the full check runs.

## Step 1 — soak tool moved out of the API folder (commit "chore(tools): move the soak runner to tools/soak")

- `git mv apps/api/soak/soak-s11.sh tools/soak/soak-s11.sh` (normal move commit, no history
  rewrite). `apps/api/soak` no longer exists and no soak file is tracked under `apps/api`.
- Script now derives the API folder from its own location
  (`REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"`, `API_DIR="$REPO_ROOT/apps/api"`),
  so it is not tied to one absolute path.
- Secret check: `grep -niE "password|secret|Host=|postgres://|DATABASE_URL|supabase|@domain"` on
  the script gives one match — the `sed` expression that READS the host name out of the process
  environment variable `SOUQSMART_TEST_DATABASE` to decide LOCAL or REMOTE. The script holds no
  connection string, host, project ref or password and reads the database connection only from
  the process environment.
- Remote refusal: `SOUQSMART_TEST_DATABASE=...remote... bash tools/soak/soak-s11.sh db 1` →
  prints `DB HOST REMOTE - STOP`, exit 2, no test runs.
- `bash -n tools/soak/soak-s11.sh` syntax ok.
- No csproj or solution file references the tool (`grep soak --include=*.csproj --include=*.slnx
  --include=*.props` = no matches). The single Dockerfile is `apps/api/Dockerfile` with build
  context `apps/api`, so `tools/` is outside every Docker build context; `apps/api/.dockerignore`
  now also lists `soak` as a defensive exclusion. The API publish output cannot contain the
  tool because it is not referenced by any project.
- Docs updated to the new path: `phase-6-s11-hardening5-progress.md`,
  `phase-6-s11-implementation.md`, `README.md`; no `apps/api/soak` remains in `docs/handoff`.
- Docs/tooling commit only (no C# change): no build run for this commit.

## Step 2 — TOTP atomicity on real PostgreSQL (commit "fix(auth): TOTP replay guard is one conditional UPDATE")

Defect (found test-first): `UserAccount.TryConsumeTwoFactorStep` was a read-then-write in memory
(load account, compare `TwoFactorLastUsedStep`, save). With concurrent requests both loaded the
old step and both won. `VerifyTwoFactorHandler` and `EnableTwoFactorHandler` now call the new
`IIdentityStore.TryConsumeTwoFactorStepAsync(userId, step, now)` which is ONE conditional UPDATE
in `IdentityStore`:

```sql
UPDATE user_accounts SET two_factor_last_used_step = @step, updated_at = @now
WHERE id = @userId AND (two_factor_last_used_step IS NULL OR two_factor_last_used_step < @step)
```

It returns true only when exactly one row was affected. The guard stays on the account row, so it
is per credential and never shared between users. The domain method stays only for seeding and
the S1 in-memory store (`InMemoryIdentityStore` implements the new port method the same way).

Tests (new `S11/Database/TwoFactorAtomicityTests.cs`, 4 tests, real PostgreSQL, real HTTP host,
real parallel tasks with a `TaskCompletionSource` start gate; 20 challenges seeded directly because
a fresh login supersedes earlier 2FA challenges):

| # | Test | Proof |
|---|---|---|
| 1 | `Twenty_concurrent_verifications_of_one_code_mint_exactly_one_session` | exactly 1 × 200 (with session cookie), 19 × 401 `TWO_FACTOR_INVALID`; 1 session row, 1 `TwoFactorVerified` audit, stored step = matched code step, 1 of 20 challenges Used and 19 Pending with AttemptCount >= 1 |
| 2 | `Code_from_an_earlier_step_is_refused_and_the_plus_minus_one_window_cannot_reuse_a_consumed_step` | stored step S: S-1 code refused, S code refused, S+1 code (inside +1 window) accepted once and moves the guard to S+1; then S-1, S and S+1 codes are all refused and the guard stays S+1 |
| 3 | `Two_factor_guard_is_stored_per_account_and_not_shared_between_users` | two accounts, same TOTP secret: A consumes step S, B still succeeds with the same code, A's own replay is refused; both rows hold step S separately |
| 4 | `Twenty_concurrent_enrolment_confirmations_enable_two_factor_once_and_issue_one_recovery_set` | 20 sessions of one enrolling user, 20 parallel `POST /auth/2fa/enable`: exactly 1 × 200 with one recovery set (`RecoveryCodeGenerator.CodeCount`), 19 losers are 401 or 409 (never 200/500); 2FA enabled, one recovery set, one `TwoFactorEnabled` audit, every session revoked by enrolment, stored step = matched code step |

Test-first evidence: before the fix tests 1 and 4 FAILED ("expected winners to contain a single
item, but found 20"); after the fix 4/4 pass three times in a row.

**Mutation proofs (all KILLED, restored PASS):**

- **M40** `VerifyTwoFactorHandler` back to `user.TryConsumeTwoFactorStep(step, now)` → test 1
  FAIL (more than one winner), restore PASS.
- **M41** `EnableTwoFactorHandler` back to `user.TryConsumeTwoFactorStep(step, now)` → test 4
  FAIL, restore PASS.
- **M42** `IdentityStore` UPDATE without the step condition (`WHERE id = @userId` only) → all 4
  tests FAIL, restore PASS.

Baseline `database-test-baseline.txt` 201 → **205** (+4 tests, note added). Build 0 warnings /
0 errors; full suite **621/621**; `Category=Database` **205/205**. No schema change, no new route,
no registry row change. Both handlers changed product code, so Step 4 re-soak is required.

## Step 3 — time-boundary audit of every one-time or expiring mechanism

Method: grep of `ExpiresAt`, `ValidUntil`, `Lifetime`, `TTL`, `Window`, `Tolerance`,
`LockoutUntil`, `DateTime.UtcNow`, `DateTimeOffset.UtcNow`, `Task.Delay`, `TimeSpan.From`, then
reading every decision site. Decisions inside a transaction use the database clock
(`GetTransactionNowAsync`); request-level decisions use `IClock` / `TimeProvider`; "tick" =
1 microsecond (the smallest `timestamptz` step).

### Audit table

| Mechanism | Clock | Boundary rule | Tests | Defects found |
|---|---|---|---|---|
| Email verification code (24 h, 6 digits, 5 attempts) | `IClock` | usable while `Pending` and `ExpiresAt > now` (exclusive); 5th failure invalidates | `TimeBoundaryAuditTests.Verification_token_expiry_boundary_is_exclusive`, `Expired_email_code_and_expired_session_are_refused_on_the_host`, `Twenty_concurrent_email_verifications_create_one_session_and_consume_the_token_once`; `AuthPersistenceTests` | **consume was read-then-write: 20 parallel submissions all succeeded (20 sessions). Fixed: one conditional UPDATE (`TryConsumeVerificationTokenAsync`), M43** |
| Password reset code (30 min, 6 digits) | `IClock` | same as above, exclusive | `Twenty_concurrent_password_resets_change_the_password_once_and_consume_the_token_once`; `AuthPersistenceTests` | **same consume race: 20 parallel resets all succeeded. Fixed, M44** |
| 2FA login challenge (5 min) | `IClock` | `Pending && ExpiresAt > now`; single use; a new login supersedes older challenges | `AuthPersistenceTests` (verify-2fa, replay, unknown challenge); parallel tests seed 20 challenges directly | none (challenge consume is not the single-use gate: the TOTP step / recovery code update decides first) |
| TOTP code (30 s step, ±1 window) | `IClock` | matched code step consumed once; guard on the account row: `last_used_step < step` conditional UPDATE; earlier or equal step refused | `TwoFactorAtomicityTests` (4 tests: 20 parallel verify, window reuse, per account, 20 parallel enable); `AuthPersistenceTests` boundary test | part 5: clock step instead of matched step (`f36ad66`); part 6: read-then-write guard (`00ef159`, M40–M42) |
| 2FA recovery code (no expiry, single use) | `IClock` for `ConsumedAt` | conditional UPDATE `ConsumedAt IS NULL` | `AuthPersistenceTests.Recovery_code_consumes_once...`; `Twenty_concurrent_two_factor_recoveries_with_one_recovery_code_mint_exactly_one_session` | none (already atomic) |
| Session (default 7 days) | `IClock` at creation; `IsActive(now)` on every request | active while `RevokedAt is null && ExpiresAt > now` (exclusive); no idle timeout and no rotation in v1 | `Session_expiry_boundary_is_exclusive`; `Expired_email_code_and_expired_session_are_refused_on_the_host`; `AuthPersistenceTests` logout | none |
| Account lockout (5 failures → 15 min) | `IClock` | locked while `LockoutUntil > now` (exclusive) | `Lockout_boundary_is_exclusive`; `AuthPersistenceTests` failed login | none |
| Guest cart token and cart expiry (default lifetime days) | `IClock` / database clock | cart expired when `ExpiresAt <= now` (inclusive) | `Reservation_import_job_and_cart_expiry_boundaries_are_inclusive`; S6 cart tests | none |
| Idempotency record retention (24 h) | clock at creation; purge `ExpiresAt < cutoff` | expired after retention; purge job | S7/S8 tests (`PurgeExpiredIdempotency`, idempotency replays in `MoneyPersistenceTests`) | none |
| Payment window expiry | `TimeProvider` + database clock in the worker | window expires at `ExpiresAt`; S8 worker and crash-recovery tests | `S8/Database` payment window tests | none |
| Quotation request / offer expiry | database clock in the transaction; `TimeProvider` in handlers | offer `ValidUntil <= now` refused (inclusive); sweep uses `ExpiresAt < now` | S9 slow-clock accept / fast-clock expiry tests | none |
| Inventory reservation (15 min TTL) | `TimeProvider` in handler; database clock in worker | `IsExpired`: `IsActive && now >= ExpiresAt` (inclusive) | `Reservation_import_job_and_cart_expiry_boundaries_are_inclusive`; S5 reservation expiry tests | none |
| Import preview lifetime | `TimeProvider` / clock | `now >= ExpiresAt` (inclusive) unless confirmed | `Reservation_import_job_and_cart_expiry_boundaries_are_inclusive` | none |
| Company badge expiry | **was `DateTimeOffset.UtcNow`** → `IClock` | visible while `ExpiresAt is null || ExpiresAt > now` (exclusive) | `Company_badge_visibility_uses_the_injected_clock_at_the_exact_boundary` | **wall-clock decision in `CompanyStore.ListBadgesAsync`. Fixed, M45** |
| Return window (days) and review edit window (days) | database clock (`GetTransactionNowAsync`) | return closed when `now > deliveredAt + days` (open at the exact boundary); review editable while `now <= CreatedAt + days`; 0 days → `POLICY_TBD` | existing `AfterSalesConcurrencyTests`; return create/review edit tests | none; `GetReturnHandler` passed `DateTimeOffset.UtcNow` but the detail builder does not use it — now passes `IClock` (no behaviour change) |
| Duplicate ticket / message / reschedule windows (seconds) | database clock | duplicate refused while `now - latest.CreatedAt <= window` (inclusive) | existing S10/S11 duplicate tests | none |
| Webhook timestamp tolerance (300 s) | `TimeProvider` clock in the webhook handler | rejected when `abs(now - timestamp) > tolerance` (allowed at exactly the tolerance) | `MoneyPersistenceTests` stale/tampered webhook tests | none |
| Rate-limit buckets (token bucket, seconds) | ASP.NET limiter wall clock, process local | 429 + `Retry-After` | S1/S5 429 tests | verified locally only (known launch blocker: forwarded headers behind a proxy not verified) |
| Signed PDF / attachment download URL | `IQuotationSettings` lifetime (≤ 300 s); storage is not configured (OD-25) | upload/download answers 503 | none (feature unavailable) | none; stays launch blocker OD-25 |
| File completion timestamp | **was `DateTimeOffset.UtcNow`** → `IClock` | write-only timestamp, not a boundary decision | no HTTP test (route answers 503 without storage) | changed for clock consistency |
| Cursor tokens | keyset only, not signed, no expiry | no time rule | `CursorPaginationTests`, S11 cursor audit | none |
| Remember-device tokens | do not exist | — | — | none |
| `OrderItem.CreatedAt` default and birthdate validator | `DateTimeOffset.UtcNow` / `DateTime.UtcNow` | write default / input validation (not a window) | existing order and profile validation tests | reviewed, not an expiry decision; left unchanged |

### New tests (9, `S11/Database/TimeBoundaryAuditTests.cs`) and fixes

- Exact boundary rules on the domain with an explicit clock value (one microsecond before, at,
  and one microsecond after the boundary): session (exclusive), verification token (exclusive,
  `Consume` at the boundary throws), lockout (exclusive), reservation / import job / cart
  (inclusive).
- Host tests: an email code one second past expiry is refused (400 `CODE_INVALID_OR_EXPIRED`,
  no session, email not verified); a session past `ExpiresAt` gets 401 on `/auth/me`.
- Single-use secrets with 20 parallel HTTP calls and a start gate: email verification, password
  reset, 2FA recovery — each gives exactly one success.
- Badge store boundary with a fixed clock (expiry -1 tick visible, exact hidden, +1 tick hidden).

Test-first evidence: before the fix `Twenty_concurrent_email_verifications...` and
`Twenty_concurrent_password_resets...` FAILED (20 of 20 succeeded). After the fix all 13 boundary + atomicity tests pass in a row (both test classes run together, 3 consecutive full runs).

**Mutation proofs (all KILLED, restored PASS):**

- **M43** `VerifyEmailHandler` back to `token.Consume(now)` → parallel email verification test
  FAIL, restore PASS.
- **M44** `ResetPasswordHandler` back to `token.Consume(now)` → parallel password reset test
  FAIL, restore PASS.
- **M45** `CompanyStore` badge filter back to `DateTimeOffset.UtcNow` → badge boundary test FAIL
  ("collection is empty"), restore PASS.

Baseline 205 → **214** (+9 tests, note added). Build 0 warnings / 0 errors; full suite **630/630**; `Category=Database` **214/214**; worktree at `8c8af13`: build 0/0, **630/630**.

## Step 3 follow-up — boundary loop run 49 found a third defect (commit `fef4cfb`)

The 100-run loop (`tools/soak/soak-s11.sh boundary 100`, filter `TimeBoundaryAuditTests` +
`TwoFactorAtomicityTests`, one progress line per run, stops on the first failure) ran 48 green
runs on `8c8af13`, then **run 49 FAILED** (12:28:47 UTC, 435 ms):

`Twenty_concurrent_password_resets_change_the_password_once_and_consume_the_token_once`:
`Expected token.Status to be VerificationTokenStatus.Used, but found Invalidated`.

- **Cause:** the single-use consume was atomic (one winner), but the losing requests still
  counted a failed attempt with `token.RegisterFailedAttempt(now)` + `SaveChanges` on a
  read-then-write entity. A loser could load `attempt_count = 4`, bump it to 5 in memory and
  save `status = Invalidated` over the `Used` row the winner had just committed. Concurrent
  failures also overwrote the counter instead of adding to it.
- **Fix (`fef4cfb`):** new `IIdentityStore.RegisterFailedTokenAttemptAsync(tokenId, now)` —
  ONE conditional UPDATE that only matches `status = Pending`:
  `attempt_count = attempt_count + 1`, `status = Invalidated` when the new count reaches
  `VerificationToken.MaxAttempts` (5), `updated_at = now`. A `Used`, `Superseded` or
  `Invalidated` token is never overwritten. `VerifyEmailHandler` and `ResetPasswordHandler`
  use it in both failure branches (wrong/expired code and lost consume race).
- **Deterministic regression test:**
  `Failed_attempt_never_overwrites_a_consumed_verification_token` (token seeded with
  `attempt_count = 4`, consumed once → `Used`; one wrong attempt → 400, token stays `Used`
  with `AttemptCount = 4`, `ConsumedAt` set, still one session). Before the fix it FAILED
  (`Invalidated`).
- **Mutation proof M46:** `VerifyEmailHandler` back to `token.RegisterFailedAttempt(now)` +
  `SaveChanges` → the new test FAIL (`Invalidated`), restore PASS.
- Baseline 214 → **215**; build 0/0; full suite **631/631**; `Category=Database` **215/215**.
- The loop was restarted from run 1 on `fef4cfb` (the earlier 48 green runs belong to
  `8c8af13` and do not count). Attempt-1 progress and the run 49 log were kept in
  `/d/tmp/s11-boundary-attempt1-*` until cleanup.

## Step 3 boundary loop result on `fef4cfb`: 100 / 100 green

Restarted from run 1 on `fef4cfb` after the run 49 fix. Phase `boundary` (14 tests: 10
`TimeBoundaryAuditTests` + 4 `TwoFactorAtomicityTests`) ran 100 runs: every run
`exit=0 total=14 passed=14 failed=0`, 12:36:24Z .. 13:09:14Z, no retry, no skip. Progress
lines: `/d/tmp/s11-boundary-progress.txt` (scratch). The earlier attempt on `8c8af13`
(48 green runs, run 49 failure) was explained and fixed in `fef4cfb`.

## Step 1 (part 6 resumption) — the checks the first session skipped (`fef4cfb` → `24c85ef`)

Resumed at `76f2e6f` (docs only above `fef4cfb`), `git status` clean except the untracked
`Souq-Smart-S5-Continuation-Handoff.md`; local PostgreSQL up; the `db` soak had 54/100 runs on
`fef4cfb` (0 bad) but its process had died with the earlier session, and Step 1 changes code and
tests, so those runs do not count for the new final commit (kept as
`/d/tmp/s11-soak-db-fef4cfb-progress.txt`, scratch).

### (a) Builds and tests in temporary worktrees

| Commit | Worktree build | Full suite |
|---|---|---|
| `fef4cfb` (part 6 code before Step 1) | 0 warnings / 0 errors | 631/631 |
| `e0326b0` (Step 1 challenge fix + new tests) | 0 warnings / 0 errors | 638/638 |
| `24c85ef` (Step 1 soak fix, final code) | 0 warnings / 0 errors | 639/639 |

### (b) Model drift

`dotnet ef migrations has-pending-model-changes --project src/Infrastructure/SouqSmart.Infrastructure
--startup-project src/Presentation/SouqSmart.API` (local): **"No changes have been made to the
model since the last migration."** No entity and no migration file changed in part 6.

### (c) Challenge-token atomicity — defect found and fixed

The claim was right: `challenge.Consume(now)` was read-then-write in `VerifyTwoFactorHandler` and
`RecoverTwoFactorHandler`. The TOTP step guard and the recovery-code consume run first, but they
guard *different* credentials: the code of step S-1 and the code of step S are both valid inside
the +-1 window, and a recovery code is valid regardless, so two requests could each pass their
credential gate and then both consume the same pending challenge and both mint a session.

New tests in `S11/Database/TwoFactorAtomicityTests.cs` (real PostgreSQL, real HTTP host, one
pending challenge, `TaskCompletionSource` start gate):

| Test | Inputs on ONE challenge | Result |
|---|---|---|
| `Twenty_concurrent_verifications_of_one_challenge_with_two_valid_steps_mint_exactly_one_session` | previous-step and current-step codes | exactly one session, challenge Used once |
| `Recovery_code_and_totp_code_on_one_challenge_mint_exactly_one_session` | one recovery code vs one TOTP code | exactly one session |
| `Many_distinct_valid_credentials_on_one_challenge_mint_exactly_one_session` | 18 distinct recovery codes + both steps (wide race) | exactly one session |
| `Replays_of_a_valid_code_do_not_burn_the_challenge_for_the_next_valid_code` | 12 replays, then the next valid code | replays 401, challenge stays Pending, next code 200 |

The wide test exists because the two-step race alone is too narrow to hit on every run: only two
requests can pass the step guard. Eighteen distinct recovery codes make the race wide.

Fix: the challenge is consumed by the existing atomic token update
(`TryConsumeVerificationTokenAsync`: `status = Pending AND expires_at > now` → Used, one row), used
by both handlers instead of `challenge.Consume`. The credential is consumed before the challenge on
purpose: a wrong code never burns the login challenge. The failed-attempt counter is also atomic
(`RegisterFailedTokenAttemptAsync`, only a Pending row), so a loser never overwrites the winner's
Used row.

**Soak run 2 then found a second defect (fix in `24c85ef`):** a *valid* code that lost the race
counted as a failed attempt, so twelve replays of a consumed step reached the five-attempt limit
and invalidated the challenge; the next valid code was then refused with 400 and no session existed
(`winners ... collection is empty`). A replay of a valid code is not a wrong code. Only a code
that does not verify counts now; a refused replay leaves the challenge Pending and uncounted. The
deterministic test above reproduces it, and two existing assertions were changed deliberately:
`AuthPersistenceTests` (a replayed code leaves `AttemptCount = 0`) and
test 1 of `TwoFactorAtomicityTests` (the 19 losers stay Pending with `AttemptCount = 0`).

### (d) Webhook tolerance and rate-limit windows

`S11/WebhookToleranceBoundaryTests.cs` (3 unit tests, no database): with the verifier's explicit
`now`, skew of exactly 300 s is accepted on both sides, 301 s is refused, 299 s is accepted; the
tolerance is read from configuration and a 0 falls back to 300; a non-integer timestamp, a missing
timestamp and a signature made for another timestamp are refused. "Tick" is one **second** here
because `X-Payment-Timestamp` is an integer count of unix seconds, not a microsecond.

Rate limits: the ASP.NET Core token bucket uses the framework's own monotonic clock and exposes no
injectable clock, so a deterministic "window start / last tick / first tick of the next window"
test is **not possible** for the 429 buckets; the 429 behaviour itself is proven end to end in
S1/S5/S9, and the forwarded-header gap stays a launch blocker. The application-level window that
does own a clock is the support duplicate-message window (429 `RATE_LIMITED`, database clock):
`S11/Database/WindowBoundaryTests.cs` proves `CreatedAt >= now - window` is **inclusive at the
start** (a message one microsecond before the start is outside; at the start and one microsecond
after it is inside).

Counts after Step 1: full suite **639**; `Category=Database` **220** = `database-test-baseline.txt`
(215 → 219 in `e0326b0` with +3 challenge tests and +1 window test, 219 → 220 in `24c85ef` with
the replay test). Mutation proofs **M47, M48, M49** (see `s11-mutation-proofs.md`, totals 44).

## Step 4 — re-soak and final gate on the final code `24c85ef`

The re-soak restarted from run 1 on `24c85ef` (the Step 1 code and test changes invalidate every
earlier run). Attempt 1 on `e0326b0` stopped at run 2 with the replay defect above; its evidence is
`/d/tmp/s11-soak-db-attempt1-progress.txt` and `/d/tmp/soak/db-run2.log` (scratch). The `db` phase
runs **99** tests per run (94 + 3 challenge tests + 1 window test + 1 replay test).

| Phase | Runs | Result | Window (UTC) |
|---|---|---|---|
| `db` (S11 database tests, 99 per run) | 100 / 100 | every run `exit=0 total=99 passed=99 failed=0`, 0 bad, no retry, no skip | 2026-12-28T16:19:34Z .. 2026-12-29T13:28:44Z |
| `full` (full suite, 639 per run) | 5 / 5 | every run `exit=0 total=639 passed=639 failed=0` | 2026-12-29T13:29Z .. 13:36Z |
| `single` (`DOTNET_PROCESSOR_COUNT=1`, 639) | 1 / 1 | `exit=0 total=639 passed=639 failed=0` | 2026-12-29T13:37Z .. 13:40Z |
| `boundary` (18 tests per run: 10 time-boundary + 8 atomicity) | 100 / 100 | every run `exit=0 total=18 passed=18 failed=0`, 0 bad, no retry, no skip | 2026-12-29T13:41Z .. 14:13Z |

Note: PostgreSQL and the soak process stopped once between runs 27 and 28 when the earlier session
ended; the cluster was restarted and the script resumed at run 28 with the same progress file. No
run was lost or repeated. A docs-only commit (`a15f45f`) landed during the soak and changed no code
or test file.

Detailed per-run lines: `/d/tmp/s11-soak-db-progress.txt`, `/d/tmp/s11-soak-full-progress.txt`,
`/d/tmp/s11-soak-single-progress.txt`, `/d/tmp/s11-boundary-progress.txt` (scratch). The earlier
boundary loop on `fef4cfb` is archived at `/d/tmp/s11-boundary-fef4cfb-progress.txt`.

### Boundary loop result on `24c85ef`: 100 / 100 green

The `boundary` loop (18 tests: 10 `TimeBoundaryAuditTests` + 8 `TwoFactorAtomicityTests`) ran on
`24c85ef` because the two Step 1 fixes changed product code; the part 6 loop on `fef4cfb` does not
cover them. 100 runs, every run `exit=0 total=18 passed=18 failed=0`, 0 bad, no retry, no skip,
2026-12-29T13:41Z .. 14:13Z. Progress lines: `/d/tmp/s11-boundary-progress.txt` (scratch).

### Final gate, twice, on `24c85ef` (no code or test change after it)

Run from `apps/api` with the local disposable PostgreSQL (host checked LOCAL in each DB command;
the `dotnet ef` command needs `DIRECT_URL` in the process environment).

| Check | Pass 1 | Pass 2 |
|---|---|---|
| `dotnet build SouqSmart.slnx -c Release --nologo` | 0 warnings / 0 errors | 0 warnings / 0 errors |
| `dotnet test tests/SouqSmart.Tests -c Release --no-build --nologo` (twice per pass) | 639/639 | 639/639 |
| `--filter "Category=Database"` (= `database-test-baseline.txt` 220) | 220/220 | 220/220 |
| `dotnet ef migrations has-pending-model-changes` | "No changes have been made to the model since the last migration." | same |
| `git status` | clean except the untracked `Souq-Smart-S5-Continuation-Handoff.md` | same |

One operator error on the second pass is recorded for honesty: the first attempt of the second
full-suite run started without `SOUQSMART_TEST_DATABASE` in that shell, so 440 database tests
failed with "SOUQSMART_TEST_DATABASE is not set" (the suite refuses to pass unverified routes).
The command was re-run with the local variable set and gave 639/639. No code or test changed.

Result: Step 1, Step 2, Step 3 and Step 4 are green on `24c85ef`, which is the final code of
part 6. README row 6.18 and the S11 handoff are set to COMPLETE for it.

## Original Step 4 resume instructions (kept for reference)

Steps 2 and 3 changed product code (`00ef159`, `8c8af13`, `fef4cfb`), so the full re-soak and the
final gate must run on the final commit (no code or test edits while a soak runs). Resume with the
same prompt; the soak tool appends one line per run and resumes at the next run number:

1. Boundary loop (if not at 100): `cd apps/api && export SOUQSMART_TEST_DATABASE="<local>" &&
   SOAK_PROGRESS=/d/tmp/s11-boundary-progress.txt bash /d/SouqSmart/tools/soak/soak-s11.sh boundary 100`
   (14 tests per run; progress `/d/tmp/s11-boundary-progress.txt`).
2. Database soak x100: `SOAK_PROGRESS=/d/tmp/s11-soak-db-progress.txt bash tools/soak/soak-s11.sh db 100`
   (all S11 database tests; expected total = the baseline at that commit).
3. Full suite x5: `SOAK_PROGRESS=/d/tmp/s11-soak-full-progress.txt bash tools/soak/soak-s11.sh full 5`;
   single CPU once: `SOAK_PROGRESS=/d/tmp/s11-soak-single-progress.txt bash tools/soak/soak-s11.sh single 1`.
4. Final gate twice: `dotnet build SouqSmart.slnx -c Release --nologo` (0 warnings / 0 errors),
   `dotnet test tests/SouqSmart.Tests -c Release --no-build --nologo` (631 expected at `fef4cfb`),
   `--filter "Category=Database"` equal to `database-test-baseline.txt` (215 at `fef4cfb`),
   `has-pending-model-changes` clean (no entity or migration change in part 6:
   `git diff 3eb7478..HEAD --name-only -- apps/api/src/Core/SouqSmart.Domain/Entities
   apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Migrations` = empty).
5. Then record results in this file, set README row 6.18 and the S11 handoff to COMPLETE for the
   final commit only if the soak and gate pass, and finish (cleanup, PR body).
