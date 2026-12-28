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
