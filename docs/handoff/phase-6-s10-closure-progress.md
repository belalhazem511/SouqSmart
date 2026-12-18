# Phase 6.12 — S10 closure progress log

Date: 2026-12-18. Branch: `backend-implementation`. No push, no merge, no history rewrite.
This file is updated after every closure commit.

## Baseline (before any change)

- Fresh disposable PostgreSQL 16.4 at 127.0.0.1:55433 (`/tmp/s10close`), host check printed LOCAL.
- Migrations applied from zero to local database `s10baseline`: 14 migrations (last
  `20261217154900_InstallationAndConsultation`), 71 public tables (70 application +
  `__EFMigrationsHistory`).
- `dotnet build SouqSmart.slnx -c Release`: 0 warnings / 0 errors.
- Non-database tests: 374 passed. Database tests: 119 passed. Total 493.
- `has-pending-model-changes`: clean. Route guard: 139 routes. Table guard: 70 tables.

## Migration applied on the remote test project (item 0a)

- Migration file `20261217154900_InstallationAndConsultation.cs` (and its Designer and the model
  snapshot) were added in the existing S10 commit `f229965`; git history has no other commit for
  them. File modification time: 2026-12-17 17:49 +0200 (migration generated). The review fixes
  after the opencode session touched handlers/stores/settings/tests on 2026-12-18 12:28–12:44;
  the migration/Designer/snapshot files were not modified after 2026-12-17 17:49.
- Local model matches the migration (`has-pending-model-changes` clean). No corrective migration
  is planned. The owner should verify the remote schema with the read-only SQL in
  `docs/database/production-apply-runbook.md` §5. If the remote schema differs, the fix is a new
  corrective migration tested on disposable local PostgreSQL.

## File plan for closure changes

- MODIFY `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/DatabaseConnection.cs` — refuse non-local migrations unless `SOUQ_ALLOW_REMOTE_MIGRATE=yes`.
- MODIFY `apps/api/tests/SouqSmart.Tests/DatabaseConnectionTests.cs` — guard tests (local allowed, remote refused, flag allows, sentinel not leaked, IPv6 loopback, localhost lookalike is remote).
- MODIFY `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Stores/InstallationStore.cs` — capacity counts active appointments only.
- MODIFY `apps/api/tests/SouqSmart.Tests/S10/InMemoryInstallationStore.cs` — same capacity rule for HTTP tests.
- MODIFY `apps/api/tests/SouqSmart.Tests/S10/Database/InstallationConcurrencyTests.cs` — terminal statuses never block a future window (database test).
- MODIFY `apps/api/tests/SouqSmart.Tests/S10/S10RouteAccessTests.cs` — wrong-role 403 for all 14 routes, body-id checks, vendor/provider/admin scope checks.
- MODIFY `apps/api/tests/SouqSmart.Tests/S10/S10RateLimitTests.cs` — 429 on every S10 route bucket.
- CREATE `apps/api/tests/SouqSmart.Tests/S10/S10ResponseEqualityTests.cs` — every S10 write response equals the stored row.
- MODIFY `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt` — 119 → 120.
- MODIFY `docs/database/production-apply-runbook.md` — guard flag rules, persistent env warning, test-project migration state, updated counts.
- MODIFY `AGENTS.md` — migration guard and environment rules.
- MODIFY `docs/handoff/phase-6-s10-implementation.md` — closure sections (sweep table 139, coverage, mutation table with guard, dependency/license report, launch blockers, final gate).
- MODIFY `docs/handoff/README.md` — row 6.12 closure summary.
- CREATE/MODIFY `docs/handoff/phase-6-s10-closure-progress.md` — this log.

## Commit log

- `2b689f7` — fix(installations): terminal appointment statuses never block provider slots (InstallationStore, InMemoryInstallationStore, Database test, baseline 120).
- `402c7ec` — fix(installations): persist technician name on provider completion (entity, handler, response-equality test).
- `1968ccf` — test(s10): cover route roles, body ids and every rate limit bucket.
- `25a33e1` — feat(database): refuse remote migrations without SOUQ_ALLOW_REMOTE_MIGRATE (guard, tests, AGENTS.md, runbook).
- Worktree builds (temporary git worktrees, Release): `2b689f7` 0 warnings / 0 errors; `402c7ec` 0/0; `1968ccf` 0/0; `25a33e1` 0/0.
- Worktree tests (full suite on local PostgreSQL): `2b689f7` 494/494; `402c7ec` 495/495; `1968ccf` 499/499; `25a33e1` 521/521. All passed.
- Soak (2026-12-18T11:44:30Z–12:13:08Z, local PG only): S10 DB loop 100/100 runs passed (15/15 each), full suite 5/5 runs passed (521/521 each), single-CPU run passed 521/521; 0 failures; failure directory empty.
- Final gate: build 0 warnings / 0 errors; full suite twice 521/521 each; `has-pending-model-changes` clean.
- Docs commit: this file, S10 handoff and README (next commit).
