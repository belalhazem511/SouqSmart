# First-Admin bootstrap tool — progress log

Branch: `backend-implementation`. Start HEAD: `47127ab` (S11 part 6 docs, docs only; final S11
code `24c85ef`). No push, no merge, no history rewrite (the owner pushes). Nothing applied to any
hosted database; CI not run or claimed (the owner checks GitHub Actions).

Do NOT start S12 or S13 here. This task only builds the first-Admin bootstrap tool.

## Step 0 — orientation and baseline (2026-12-31, local disposable PostgreSQL 16.4, host checked LOCAL)

- Read: `docs/handoff/README.md`, `docs/handoff/phase-6-s11-implementation.md`,
  `docs/handoff/phase-6-s11-hardening6-progress.md`, `docs/database/production-apply-runbook.md`,
  `AGENTS.md`, `docs/backend/04-implementation-slices.md`, `docs/handoff/s11-persistence-audit.md`.
- HEAD `47127ab` on `backend-implementation`; `git status` clean except the untracked
  `Souq-Smart-S5-Continuation-Handoff.md` (untouched).
- Local PostgreSQL 16.4 started at `/d/tmp/pg16work` (port 55434); fresh database
  `souqsmart_s0base`; all 15 migrations applied from zero.
- Migrations: 31 files in `Persistence/Migrations` = 15 pairs + snapshot. Tables after migrating
  from zero: 78 in `public` (77 application tables + `__EFMigrationsHistory`).
- Build `dotnet build SouqSmart.slnx -c Release --nologo` (from `apps/api`): 0 warnings, 0 errors.
- **Baseline failure found and explained (test-only time bomb, not product code):** on 2026-12-31
  six `S11/Database/AfterSalesConcurrencyTests` failed because the class used a fixed seed
  `Now = 2026-12-18` while the return window is decided on the database clock; 14 days after a
  delivery seeded at `Now - 1 day` is 2026-12-31 09:00 UTC, which had passed. Seed clock changed to
  `DateTimeOffset.UtcNow` (like `ConsultationConcurrencyTests`/`MoneyPersistenceTests`). No product
  code changed. After the fix: full suite **639/639**, `Category=Database` **220/220**
  (= `database-test-baseline.txt`), `has-pending-model-changes` clean.
- Route count: 160 (unchanged; asserted by the existing route tests and sweep).
- Decisions recorded from the owner prompt: 1 CLOSED, 2 CLOSED, 3 OPEN/CLOSED (who decides
  returns stays OPEN; hybrid behind configuration recommended; no behaviour change; money gated;
  S11 migration FROZEN, new migration only, none expected here), 4 CLOSED (first-Admin tool is a
  one-time operator tool, not an API feature and not a route).

Commit log (updated after every commit):

1. `1098f81` `test: anchor after-sales concurrency seed time to the current clock` — fixed the
   fixed-date seed in `S11/Database/AfterSalesConcurrencyTests.cs`. Worktree
   `/d/tmp/wt-bootstrap-1`: build 0 warnings / 0 errors; `AfterSalesConcurrencyTests` 15/15.
2. `feat(admin-bootstrap): guarded one-time first-Admin tool` (this commit) — design
   `docs/backend/admin-bootstrap.md`; shared password rule `Common/Validation/PasswordRules.cs`
   used by `RegisterUserValidator` and the tool; `AdminBootstrap.cs` (validation, outcomes,
   `IAdminBootstrapStore`, `AdminBootstrapService`, audit constants);
   `Persistence/Stores/AdminBootstrapStore.cs` (one transaction, transaction-scoped advisory lock,
   database clock, privileged-role and email guards, `UserAccount.Register` +
   `MarkEmailVerified`, `UserRole.Assign`, `AuditLog.Record`);
   `AdminBootstrap/AdminBootstrapCli.cs` + `AdminBootstrapConsole.cs` (env/prompt input, local host
   guard with REMOTE flag + interactive phrase, output and exit codes);
   `DatabaseConnection` exposes `IsLocalHost`/`IsLocalConnection` (migration guard unchanged);
   `tools/Souq.AdminBootstrap` console project (references Application and Infrastructure only);
   `apps/api/SouqSmart.slnx` includes it for build only; `apps/api/.dockerignore` adds `tools`;
   unit tests `AdminBootstrapCliTests` (guards/input/output, no database) and meta tests
   `AdminBootstrapIsolationTests` (no project reference, no Docker/publish inclusion, no API route).
   Worktree build/test result: `/d/tmp/wt-bootstrap-2` build **0 warnings / 0 errors**; full
   suite **661/661** (639 existing + 22 new non-database tests).
3. `test(admin-bootstrap): real PostgreSQL, parallel lock and real API 2FA proofs` (this commit)
   — `AdminBootstrap/AdminBootstrapTestSupport.cs` (fresh disposable database per test, built-tool
   process runner, real API host with cookie jar); `AdminBootstrapDatabaseTests.cs` (7 real
   PostgreSQL tests, `[Trait("Category","Database")]`); `AdminBootstrapApiTests.cs` (1 real-API
   end-to-end test, same trait); `database-test-baseline.txt` 220 -> **228** with a note
   (deliberate: 7 + 1 new database tests; the inventory test confirms the trait count equals
   228). Worktree build/test result: `/d/tmp/wt-bootstrap-3` build **0 warnings / 0 errors**;
   full suite **669/669**.
4. `test(admin-bootstrap): clone a migrated template database per test` (this commit) —
   `AdminBootstrapTemplate` (`IClassFixture`) migrates one template per test class and each test
   clones it with `CREATE DATABASE ... TEMPLATE`, instead of migrating 15 migrations eight times
   per run. Same assertions, same fresh zero-account database per test; no product code change.
   Worktree `/d/tmp/wt-bootstrap-4` build **0 warnings / 0 errors**; `FullyQualifiedName~AdminBootstrap`
   **29/30** — the new real-API test failed in the clean worktree with `DATABASE_URL is required`.
   Root cause: in the main checkout `apps/api/.env` happens to exist and is loaded by
   `DotEnvFile.LoadIfPresent()`, so `DatabaseConnection.Resolve` found a value before
   `WebApplicationFactory`'s `ConfigureAppConfiguration` ran; a clean worktree (and CI) has no
   `.env`. This was a real test-isolation bug, not a product bug.
5. `test(admin-bootstrap): set runtime database variable before the test API host starts`
   (this commit) — `AdminBootstrapApiHost` now sets `DATABASE_URL`/`DIRECT_URL` in the process
   environment in its constructor (same pattern as `S11RealPostgresHost`) and still pins the
   `DbContext` to the same disposable clone in `ConfigureTestServices`. Isolated
   `FullyQualifiedName~AdminBootstrap` in the main checkout: **30/30**. Worktree
   `/d/tmp/wt-bootstrap-5` build **0 warnings / 0 errors**; `FullyQualifiedName~AdminBootstrap`
   **30/30** in the clean worktree.
6. `test: freeze the TOTP replay boundary test clock` (this commit) — first final-gate pass:
   build 0/0, full suite 1 **669/669**, `Category=Database` **228/228** = baseline, model clean;
   full suite 2 **668/669** — `AuthPersistenceTests.Two_factor_code_used_in_its_step_stays_refused_after_the_step_boundary`
   failed (`AttemptCount` 1, expected 0). Explanation: the test captured real `UtcNow` to choose
   `previousStep`, then seeded the user (PBKDF2 + DB writes) and logged in; if the real 30-second
   step crossed in that ~4 s, the previous-step code fell outside the ±1 TOTP window and was
   counted as an invalid attempt instead of a replay. A pre-existing time-boundary flake in an
   S11 test, not a product defect (the product behaviour asserted by the test is unchanged).
   Fix (test-only): `S11RealPostgresHost` registers a `SwitchableClock` (passes through to real
   time by default); this one test freezes it at `2026-06-01T12:00:00Z`, seeds `lastUsedStep =
   currentStep - 1` and checks the previous-step code is refused with `AttemptCount = 0`, then the
   current-step code signs in. Named test **PASS**; `FullyQualifiedName~AdminBootstrap` **30/30**.
   Worktree `/d/tmp/wt-bootstrap-6` build **0 warnings / 0 errors**; named boundary test +
   `FullyQualifiedName~AdminBootstrap` **31/31** in the clean worktree.

### Rate-limit exact boundary (optional item)

Not added; reason documented precisely in `docs/backend/admin-bootstrap.md` (no TimeProvider
hook on `TokenBucketRateLimiterOptions`, `RateLimitPartition` or `RateLimiterOptions`; the
configured bucket keeps `AutoReplenishment = true` and the framework creates its own limiter;
manual `TryReplenish()` would need a production DI change or would test only the standalone
primitive). Rate limits stay a known local-only limit; no sleeps added.

### Mutation proofs M50–M55 (all KILLED, restored PASS)

Each proof: back up the source file, apply the named mutation with
`/d/tmp/mutate-bootstrap.mjs`, rebuild (mutation build exit 0), run the named test, restore the
file, rebuild, rerun the named test. Logs in `/d/tmp/mut-bootstrap` (temporary).

| # | Protection disabled | Named test | Mutation result | Restored |
|---|---|---|---|---|
| M50 | "an Admin already exists" guard in `AdminBootstrapStore` | `AdminBootstrapDatabaseTests.Second_run_refuses_and_changes_nothing` | **FAIL** (1 failed) | PASS |
| M51 | remote-host guard in `AdminBootstrapCli` | `AdminBootstrapCliTests.Remote_host_without_the_flag_is_refused_before_anything_is_attempted` | **FAIL** (1 failed) | PASS |
| M52 | `pg_advisory_xact_lock` removed from `AdminBootstrapStore` | `AdminBootstrapDatabaseTests.Eight_simultaneous_store_calls_create_exactly_one_admin` | **FAIL** (1 failed) | PASS |
| M53 | password printed in the success output line of `AdminBootstrapCli` | `AdminBootstrapDatabaseTests.First_run_creates_one_verified_admin_through_the_domain_with_clean_audit_and_output` | **FAIL** (1 failed) | PASS |
| M54 | the tool pre-enrols a second factor in `AdminBootstrapStore` | `AdminBootstrapApiTests.Bootstrapped_admin_is_blocked_before_2fa_enrolment_then_reaches_an_admin_route` | **FAIL** (1 failed) | PASS |
| M55 | existing-email guard removed from `AdminBootstrapStore` | `AdminBootstrapDatabaseTests.Existing_email_refuses_without_granting_admin_or_resetting_the_password` | **FAIL** (1 failed) | PASS |

Source grep after the run: no mutation marker remains. The tool behaviour is unchanged.

## Ready-to-use S13 prompt (Admin oversight & reporting)

> Continue the SouqSmart backend on branch `backend-implementation` (do not rename it). Do NOT
> touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`, and do not edit or recreate
> the S11 migration or the first-Admin bootstrap tool. Never run `git push`, merge or rewrite
> history; the owner pushes. Never open, print or copy a `.env`; never print a connection string,
> host, project ref, email, password or token. Use ONLY the disposable local PostgreSQL: before
> every database command check the effective host from the process environment and print only
> `LOCAL` or `REMOTE`; stop on `REMOTE`; pass the local connection string explicitly in the
> process environment. Never claim CI passed (the owner checks GitHub Actions). Small logical
> commits; build EACH code commit in a temporary git worktree (0 warnings / 0 errors plus the
> tests that exist at that point); update `docs/handoff/admin-bootstrap-progress.md` (or the new
> S13 progress file) after every commit; stop at a commit boundary if the usage limit is close.
>
> Read first: `docs/handoff/README.md`, `docs/handoff/admin-bootstrap-progress.md`,
> `docs/handoff/phase-6-s11-implementation.md`, `docs/handoff/s11-persistence-audit.md`,
> `docs/backend/04-implementation-slices.md` section S13, the S13 route contracts, and
> `AGENTS.md`.
>
> **Scope (S13 per `04-implementation-slices.md`):** Admin oversight & reporting, pure projections
> over existing tables; **0 entities, NO migration**. 8 routes: `GET /admin/dashboard`,
> `GET /admin/users`, `PATCH /admin/users/:id/status`, `GET /admin/orders`, `GET /admin/quotations`,
> `GET /admin/returns`, `GET /admin/reports`, `GET /admin/audit-logs`. Read-only plus account
> status; every other mutation already lives in its owning slice. Prove INV-05 (role changes need
> superadmin + 2FA; if no role-change route ships, assert the rule and document that), INV-07
> (every admin read is audited), and RACE-18 (a suspended user's next request fails). Dashboard
> queue counts MUST equal the `totalCount` of the corresponding list route under the same filters
> (reconciliation test). Reports MUST reconcile with settlement formulas (INV-46) or the route is
> not shipped. Every admin read writes ONE audit row per request (batched, not per row). `staff`
> sees masked email, no phone and no documents. Do not invent prices, rates or policy values; any
> undecided policy answers `403 POLICY_TBD` / `403 FEATURE_DISABLED` behind config.
>
> **Standards you must carry:** database-clock decisions (no real wall clock for a window or
> expiry); HTTP tests on real PostgreSQL (`WebApplicationFactory` on a fresh disposable database)
> for EVERY route; a real-PostgreSQL read-back test registered in
> `S11/PersistenceReadbackRegistry.cs` for every mutating route BEFORE it ships (the meta-test
> fails on a missing row/test; the frozen PART 6 gap baseline may only shrink, never grow; close
> any gaps in the area this slice touches); authorization sweep over all routes (160 existing +
> 8 new); time-boundary and single-use atomicity tests for anything with expiry or one-time use
> (20 parallel HTTP calls behind a start gate, exact boundary -1 tick / exact / +1 tick); mutation
> proofs for every protection (reintroduce the defect, show the named test FAIL, restore, show
> PASS); a real-API smoke in a separate process (redacted output); soak on the final commit
> (database tests of the new slice x100 with per-run progress and captured failures, full suite
> x5, once with `DOTNET_PROCESSOR_COUNT=1`, no sleeps, no retries, no skips); mechanical coverage
> re-measure from `/openapi/v1.json` and `docs/api/endpoint-registry.md`; baseline and CI
> `Category=Database` exact-count gate updated deliberately and explained. Add the S13 rows to
> the README index and the launch-blocker list; report implemented / verified (commands) / NOT
> verified / divergences. Keep the launch blockers: upload 503 (OD-25); no payment provider;
> notifications are a log adapter only; return decisions pending the owner and refunds gated;
> offer PDF Arabic; pinned packages receive no security patches; rate limits verified only locally
> (forwarded headers behind a proxy); 37 persistence read-back gaps = pre-launch gate "persistence
> audit PART 6"; production apply pending; first-Admin bootstrap tool built, not yet run against
> production; return window and warranty rules may be affected by consumer-protection law (the
> owner should consult a lawyer).

## Second ready-to-use S12 prompt (Marketing, subscriptions & content)

> Continue the SouqSmart backend on branch `backend-implementation` (do not rename it). Do NOT
> touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`. Never run `git push`, merge
> or rewrite history; the owner pushes. Never open, print or copy a `.env`; never print a
> connection string, host, project ref, email, password or token. Use ONLY the disposable local
> PostgreSQL: before every database command check the effective host from the process environment
> and print only `LOCAL` or `REMOTE`; stop on `REMOTE`; pass the local connection string
> explicitly in the process environment. Never claim CI passed (the owner checks GitHub Actions).
> Small logical commits; build EACH code commit in a temporary git worktree (0 warnings / 0 errors
> plus the tests that exist at that point); update the progress handoff after every commit; stop
> at a commit boundary if the usage limit is close.
>
> **Do not rebuild or rerun the first-Admin bootstrap tool:** it is done in its own task and
> documented in `docs/handoff/admin-bootstrap-progress.md` (`tools/Souq.AdminBootstrap`; runbook
> section 12). The S11 migration stays FROZEN; any schema change must be a new migration with RLS
> in the same migration.
>
> Read first: `docs/handoff/README.md`, `docs/handoff/admin-bootstrap-progress.md`,
> `docs/handoff/phase-6-s11-implementation.md`, `docs/handoff/s11-persistence-audit.md`,
> `docs/backend/04-implementation-slices.md` section S12, the S12 route contracts, and `AGENTS.md`.
>
> **Scope (S12 per `04-implementation-slices.md`):** 5 entities (`Promotion`,
> `AdvertisingCampaign`, `SubscriptionPlan`, `CompanySubscription`, `ContentSection`) and 10 routes
> (`GET /promotions`, `GET /subscription-plans`, `GET /vendor/promotions`,
> `POST /vendor/promotions`, `PATCH /vendor/promotions/:id`, `GET /vendor/subscription`,
> `POST /vendor/subscription`, `GET /vendor/campaigns`, `POST /vendor/campaigns`,
> `PATCH /vendor/campaigns/:id`) in ONE new migration
> `MarketingSubscriptionsAndContent` with RLS on every new table in the same migration. Every
> feature is OFF at launch: each gated route answers `403 FEATURE_DISABLED` when its flag
> (`subscriptions.enabled` OD-01, `campaigns.enabled` OD-02/OD-03, `promotions.paid_placements`) is
> off, and `403 POLICY_TBD` where the policy is not decided; until OD-01, OD-02 and OD-03 close,
> never invent a price, commission, subscription rate or campaign rate. A vendor promotion is
> `Draft`/`PendingApproval`, never auto-active for a curated placement. Ending a promotion must
> not change any placed order snapshot. No billing engine, ad analytics, CMS page builder or SMS.
>
> **Standards you must carry:** database-clock decisions (no real wall clock for a window or
> expiry); HTTP tests on real PostgreSQL (`WebApplicationFactory` on a fresh disposable database)
> for EVERY route; a real-PostgreSQL read-back test registered in
> `S11/PersistenceReadbackRegistry.cs` for every mutating route BEFORE it ships (the meta-test
> fails on a missing row/test; the frozen PART 6 gap baseline may only shrink, never grow; close
> any gaps in the area this slice touches); authorization sweep over all routes (160 existing +
> 10 new); time-boundary and single-use atomicity tests for anything with expiry or one-time use
> (20 parallel HTTP calls behind a start gate, exact boundary -1 tick / exact / +1 tick); mutation
> proofs for every protection (reintroduce the defect, show the named test FAIL, restore, show
> PASS); a real-API smoke in a separate process (redacted output); soak on the final commit
> (S12 database tests x100 with per-run progress and captured failures, full suite x5, once with
> `DOTNET_PROCESSOR_COUNT=1`, no sleeps, no retries, no skips); mechanical coverage re-measure
> from `/openapi/v1.json` and `docs/api/endpoint-registry.md`; baseline and CI
> `Category=Database` exact-count gate updated deliberately and explained. Add the S12 rows to the
> README index and the launch-blocker list; report implemented / verified (commands) / NOT
> verified / divergences. Keep the launch blockers: upload 503 (OD-25); no payment provider;
> notifications are a log adapter only; review moderation and ticket assignment missing (S13);
> return decisions pending the owner and refunds gated; consultations without admin/provider
> routes (S13); offer PDF Arabic; pinned packages receive no security patches; rate limits
> verified only locally (forwarded headers behind a proxy); 37 persistence read-back gaps =
> pre-launch gate "persistence audit PART 6"; production apply pending; first-Admin bootstrap
> tool built, not yet run against production; return window and warranty rules may be affected by
> consumer-protection law (the owner should consult a lawyer).

## Final gate (code commit `279dcae`, local disposable PostgreSQL 16.4 only, host checked LOCAL)

Run from `apps/api` with `SOUQSMART_TEST_DATABASE` set to the local PostgreSQL in the process
environment. Two complete passes:

| Check | Pass 1 | Pass 2 |
|---|---|---|
| `dotnet build SouqSmart.slnx -c Release --nologo` | exit 0, **0 warnings, 0 errors** | exit 0, **0 warnings, 0 errors** |
| `dotnet test tests/SouqSmart.Tests -c Release --no-build --nologo` | exit 0, **669/669** | exit 0, **669/669** |
| `dotnet test ... --filter "Category=Database"` | exit 0, **228/228** = baseline **228** | exit 0, **228/228** = baseline **228** |
| `dotnet ef migrations has-pending-model-changes --project src/Infrastructure/SouqSmart.Infrastructure --startup-project src/Presentation/SouqSmart.API` with local `DIRECT_URL` | exit 0, *No changes have been made to the model since the last migration.* | exit 0, same |

Raw tails are in `/d/tmp/gate-bootstrap/final/` (temporary; deleted at cleanup). Full logs:
build1/build2, full1/full2 (Duration 2 m 33 s / 2 m 7 s), db1/db2 (Duration 1 m 50 s / 54 s),
model1/model2. `git diff` for the final gate is empty on code/tests; only documentation files
were modified after `279dcae`.

## 100-run loop of the new bootstrap tests

**100/100 runs green, 0 failures.** Four parallel workers, 25 runs each (100 total), every run
`dotnet test tests/SouqSmart.Tests -c Release --no-build --nologo --filter "FullyQualifiedName~AdminBootstrap"`
on the built assembly: each run `exit=0`, **Passed 30 / Failed 0 / Skipped 0** (`Duration` 58 s –
1 m 59 s depending on host load; per-worker logs `/d/tmp/loop-bootstrap/worker1..4.log`,
per-run logs `logs/<worker>-<run>.log`, now deleted at cleanup). Failure directory stayed empty;
no re-run, retry, skip or sleep was used. No failure occurred in the loop. The only failure seen
in this task was in the first final-gate pass (the pre-existing TOTP boundary test flake fixed in
`279dcae`), after which the final gate was run twice green and this loop ran on the final code.

## Real smoke (built tool + separate API process, redacted output)

Run locally against a disposable database cloned from the migrated baseline (`souqsmart_s0base`),
host checked LOCAL; temp script `/d/tmp/run-bootstrap-smoke.sh` (not committed). Results:

```
tool exit=0
tool output: Admin created. Enrol 2FA through the API before using admin routes. (sentinels absent)
api ready (pid recorded, log not printed)
smoke login-before-enrolment status=200 setupOnly=true sessionCookie=present
smoke admin-route-before-enrolment status=403
smoke 2fa-setup status=200 secret=redacted
smoke 2fa-enable status=200 recoveryCodesCount=10 sessionRevoked=true
smoke login-after-enrolment status=200 challengeRequired=true session=null
smoke verify-2fa status=200 adminRole=true sessionCookie=present
smoke admin-route-after-enrolment status=200 body=redacted
SMOKE OK
api stopped
api log sentinels absent
AdminBootstrapped|system:admin-bootstrap|UserAccount|t
0        -- audit rows whose data contains a sentinel or '@'
1        -- accounts with two_factor_enabled
1        -- Admin role rows
smoke-db=dropped
```

The tool was the built `tools/Souq.AdminBootstrap/bin/Release/net10.0/Souq.AdminBootstrap.dll`;
the API was a separate `SouqSmart.API.dll` process on a local port, stopped after the smoke. No
email, password, secret, token, connection string or host is printed. The smoke database was
dropped.

## Implemented

- `tools/Souq.AdminBootstrap` console project (references Application + Infrastructure only; no
  project references it; in `apps/api/SouqSmart.slnx` for build only; `tools` added to
  `apps/api/.dockerignore`; API csproj unchanged).
- `docs/backend/admin-bootstrap.md` design: domain/hasher reuse, one transaction, advisory lock,
  DB clock, guards, audit, input, remote mode, exit codes, rate-limit boundary decision.
- Application: `PasswordRules.MustMeetPasswordPolicy` shared with registration;
  `AdminBootstrap.cs` (validation, outcomes, `IAdminBootstrapStore`, `AdminBootstrapService`, audit
  constants).
- Infrastructure: `AdminBootstrapStore` (transaction, `pg_advisory_xact_lock`, `SELECT now()`,
  `UserAccount.Register` + `MarkEmailVerified`, one Admin `UserRole`, one `AuditLog` with
  `ActorUserId = null`, `ActorRole = system:admin-bootstrap`, `Action = AdminBootstrapped`,
  `EntityType = UserAccount`, `EntityId = user id`, `Data = {"emailVerified":true,"emailVerification":"operator-mailbox"}`);
  `AdminBootstrapCli` and `AdminBootstrapConsole` (env `SOUQ_ADMIN_EMAIL`, hidden prompt twice,
  non-interactive `SOUQ_ADMIN_INITIAL_PASSWORD` only when not attached to a terminal and cleared,
  local-host guard with `SOUQ_ALLOW_REMOTE_MIGRATE=yes` + interactive `REMOTE` phrase, short output,
  exit codes 0/2/3/1); `DatabaseConnection.IsLocalHost`/`IsLocalConnection` reused.
- Tests: `AdminBootstrapCliTests` (unit: input, guards, output, exit codes, fake sentinel remote
  host never connects), `AdminBootstrapIsolationTests` (meta: no project reference, no Docker/publish
  inclusion, no API route), `AdminBootstrapDatabaseTests` (7 real-PostgreSQL tests: creation and
  hash verify, sentinel scan over audit/tool output/logs, second run/row-count unchanged, existing
  email refused, weak password, mismatch, 8 simultaneous store calls), `AdminBootstrapApiTests`
  (1 real-API test: sign-in, setup-only and 403 before enrolment, real TOTP enrolment computed by
  the test, 2FA challenge, admin route 200, audit row). Baseline 220 -> 228 deliberately.
- Docs: runbook section 12; AGENTS.md operator rule; README row; persistence audit note (no new
  gaps, 37 unchanged); launch blocker changed to "tool built, not yet run against production" in
  `phase-6-s11-implementation.md` and `pr-body-backend-implementation.md`, all other blockers kept;
  S13 prompt and second S12 prompt in this file.

## Verified (commands actually run)

- Local PostgreSQL 16.4 disposable only; host printed `LOCAL` in every DB command.
- `dotnet build SouqSmart.slnx -c Release --nologo` from `apps/api`: 0 warnings / 0 errors
  (final gate passes 1 and 2; every code/test commit built in a temp worktree).
- `dotnet test tests/SouqSmart.Tests -c Release --no-build --nologo` with local
  `SOUQSMART_TEST_DATABASE`: 669/669 twice (final gate), 639/639 baseline before bootstrap.
- `--filter "Category=Database"`: 228/228 twice = `database-test-baseline.txt` (228) after a
  deliberate 220 -> 228 update; `DatabaseTestInventoryTests` passes.
- `dotnet ef migrations has-pending-model-changes ...` with local `DIRECT_URL`: clean twice.
- New tests: `--filter "FullyQualifiedName~AdminBootstrap"` 30/30 (both worktrees and main);
  100-run loop result below.
- Mutation proofs M50–M55: all KILLED (mutation build exit 0, named test FAIL, restore PASS).
- Real smoke: built tool + separate API process, redacted output above (SMOKE OK).
- Worktree builds: `1098f81` (AfterSalesConcurrencyTests 15/15), `3fc2b94` (full 661/661),
  `2f4a16e` (full 669/669), `6bafe90` (29/30, exposed test-isolation bug), `c4fc180` (30/30),
  `279dcae` (31/31: boundary test + AdminBootstrap); all builds 0 warnings / 0 errors.
- Meta/PR-body scan: `grep` on `docs/handoff/pr-body-backend-implementation.md` for
  `password|secret|Host=|postgres://|postgresql://|DATABASE_URL|DIRECT_URL|supabase|project.?ref|connection string|email`
  matched only the sentence that says no connection string/host/project reference/password is in
  the branch or description; no secret, host, project ref or connection string is present.
- Only Docker files in the repo: `apps/api/Dockerfile` and `apps/api/.dockerignore`; `tools` is in
  `.dockerignore`, and the isolation meta-test checks the API output directory and Docker context.

## NOT verified

- CI was not run; nothing claims CI passed (the owner checks GitHub Actions).
- The tool has not been run against any hosted/production database. The remote mode was proven
  only with a fake sentinel host that never connects (unit test).
- No migration was added; the existing model has no must-change-password flag (documented gap).
- Rate-limit exact boundary tests were not added (precise reason in
  `docs/backend/admin-bootstrap.md`; kept as a known local-only limit).
- Real email delivery / verification of the operator mailbox is out of scope; the account is
  marked verified with the operator-mailbox audit note.

## Divergences / notes

- The one-time guard refuses any account with role `Admin` **or** `SuperAdmin` (stricter than the
  wording "Admin role"; safer because both are privileged roles) — documented in the design and
  covered by the guard query.
- The pre-enrolment admin-route response is the existing contract refusal `403` from a setup-only
  session (`activeRole = TwoFactorSetup`, zero roles/permissions); the test asserts the status
  `403`, not a specific error code (no new code invented).
- `AfterSalesConcurrencyTests` fixed-date seed was changed to current clock (test-only time bomb
  fix; no product change). `AuthPersistenceTests` TOTP boundary test was frozen with a test-only
  `SwitchableClock` (pre-existing step-boundary flake; no product change).
- No `must-change-password` flag exists, so none was set; no migration added in this task (S11
  migration remains frozen).
- Cleanup: local PostgreSQL stopped, temp worktrees/scripts/logs/test databases removed, smoke API
  stopped, smoke database dropped; `git status` clean except untracked
  `Souq-Smart-S5-Continuation-Handoff.md`.
