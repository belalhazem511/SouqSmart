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
   Worktree build/test result recorded after this commit.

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
