# First-Admin bootstrap tool (design)

Status: implemented (operator-only console tool). Not an API feature and not a route.

## Purpose

A fresh SouqSmart database has the seven system roles seeded by migration but no account holding
`Admin`. Every admin route requires a session with the `Admin` role and an enrolled second factor.
The bootstrap tool creates the **one first Admin account** so the operator can sign in through the
API and enrol 2FA. Creating any further admin is a different feature (admin route, S13).

## Location and isolation

- Console project `tools/Souq.AdminBootstrap/Souq.AdminBootstrap.csproj`, outside `apps/api`.
- It references `SouqSmart.Application` and `SouqSmart.Infrastructure` (the same domain entities,
  `IPasswordHasher`/`Pbkdf2PasswordHasher` and persistence the API uses). **No project references
  the tool.** The API csproj is unchanged.
- The project is listed in `apps/api/SouqSmart.slnx` so the normal build compiles it, but no
  publish output and no Docker build context contains it: the only Dockerfile builds the API
  project from context `apps/api`; `apps/api/.dockerignore` also lists `tools` as a defensive
  exclusion. A meta-test fails if a csproj references the tool, if a Dockerfile/Docker context
  mentions it, or if the API publish output contains a `Souq.AdminBootstrap` file.
- The reusable code lives in:
  - `apps/api/src/Core/SouqSmart.Application/Features/Authentication/AdminBootstrap.cs` — result
    types, validation (shared password policy), the one use-case service.
  - `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Stores/AdminBootstrapStore.cs`
    — the transaction, advisory lock, database-clock read and entity writes.
  - `apps/api/src/Infrastructure/SouqSmart.Infrastructure/AdminBootstrap/AdminBootstrapCli.cs` —
    the console-safe flow (input, guards, output, exit codes) with an injectable console/env so it
    is testable without a terminal.

## Input

| Input | Rule |
|---|---|
| Email | Process environment variable `SOUQ_ADMIN_EMAIL` only. Never a command-line argument, file or prompt. |
| Password | Interactive terminal: hidden prompt (no echo), entered twice; a mismatch is refused. Non-interactive process (input or output redirected): `SOUQ_ADMIN_INITIAL_PASSWORD` only, read once, the environment variable is then cleared from the process and the temporary buffer is wiped. |
| Command-line arguments | Refused (exit 3). Values are never printed. |
| Policy | The same rules as `POST /auth/register`: valid email (<= 320), password 8..128 characters. The shared extension `PasswordRules.MustMeetPasswordPolicy` is used by both `RegisterUserValidator` and the bootstrap validator. A weak password is refused (exit 3). |

The email is normalised with `UserAccount.NormalizeEmail` (trim + lower case). The password is
hashed only by `IPasswordHasher.Hash` (`Pbkdf2PasswordHasher`); the tool never hashes by itself.
The plaintext password, the email local part and the email are never printed, logged, written to
a file or put in an audit row. Output is a fixed line; no input value is interpolated.

.NET strings are immutable; "cleared from memory" is implemented as: the password variable is
removed from the process environment (`Environment.SetEnvironmentVariable(name, null)`) right
after reading, the character buffer used by the hidden prompt is cleared, and the secret is never
copied to output, files or logs. The short-lived string handed to the hasher cannot be overwritten
in place in .NET; no reference to it is kept.

## Database connection and host guard

- Connection comes only from the process environment, through the same variables the migrations
  use: `DIRECT_URL` first, else `DATABASE_URL`, parsed by the repository's `DatabaseConnection`
  (URL or Npgsql key/value form, Supabase TLS defaults unchanged).
- A local host (`127.0.0.1`, `localhost`, `::1` — exact host match, brackets stripped) is allowed.
  A host that merely contains `localhost` elsewhere (for example `localhost.example.invalid`) is
  **not** local (`DatabaseConnection.IsLocalConnection`).
- Any other host is refused (exit 2) with a message that names only the flag
  `SOUQ_ALLOW_REMOTE_MIGRATE` and the word `REMOTE`; no host, user or password is printed. Nothing
  is opened or attempted.
- A deliberate REMOTE run needs both: `SOUQ_ALLOW_REMOTE_MIGRATE=yes` in that one shell **and** an
  interactive confirmation phrase (`REMOTE`) typed at the console. Without a terminal, or with a
  different phrase, the tool refuses and changes nothing. The prompt names only the flag and the
  word `REMOTE`. The agent rule remains: never run this tool against a hosted database.

## One-time rule and atomicity

- Inside one transaction the tool takes a transaction-scoped advisory lock
  (`pg_advisory_xact_lock(hashtextextended('admin.bootstrap', 0))`). The lock serialises
  concurrent tool processes: the second one waits, then sees the committed first admin.
- After the lock it checks, on the database:
  1. **any account holding a privileged role (`Admin` or `SuperAdmin`)** -> refuse, exit 2,
     nothing written. The tool never grants Admin to an existing account and never resets a
     password.
  2. **the normalised email already exists** -> refuse, exit 2, nothing written.
- Only if both checks pass it creates the account, grants `Admin`, marks the email verified and
  writes the audit row, all in the same transaction, then commits. Any failure rolls back the
  whole transaction.
- Parallel invocations (a start gate, in-process separate connections and separate processes) are
  proven to create exactly one Admin; the losers exit with the refusal code 2.

## Account the tool creates

Built with the domain code, identical to an account created through the API:

- `UserAccount.Register(normalizedEmail, hash, "Platform", "Administrator", AccountType.Individual, "en", dbNow)`
  — `AccountType` is onboarding intent only and grants nothing (INV-01/INV-05).
- Roles: exactly one `UserRole` for the seeded `Admin` role (`RolesSeed.IdFor(RoleCodes.Admin)`).
- Email marked verified with `UserAccount.MarkEmailVerified(dbNow)`: the operator controls the
  mailbox. This is recorded in the audit data (`emailVerified` true, reason `operator-mailbox`).
- No 2FA secret is generated, stored or printed; `TwoFactorEnabled` stays false and
  `TwoFactorSecretEncrypted` stays null. The account gets a setup-only session at sign-in and can
  only call the two enrolment routes. Admin permissions do not work until the admin enrols 2FA
  through the real API flow; the next sign-in then requires the TOTP challenge.
- **Documented gap:** the model has **no** `must-change-password` flag. The tool does not add one
  and this task adds **no migration**. The S11 migration stays frozen. Adding a forced password
  change would be a separate schema change with its own migration and tests.

## Audit

One `AuditLog` row written in the same transaction, constructed by `AuditLog.Record`:

- `Action = "AdminBootstrapped"`, `EntityType = "UserAccount"`, `EntityId = user.Id`
- `ActorUserId = null`, `ActorRole = "system:admin-bootstrap"` (system actor, not a user row)
- `CreatedAt` = database clock (`SELECT now()` inside the transaction), the same value used for
  the account timestamps
- `Data = {"emailVerified":true,"emailVerification":"operator-mailbox"}` — no email, password,
  secret or hash.

## Output and exit codes

Only one short line per result. No stack trace and no exception message that could contain values.

| Exit | Meaning | Example line |
|---:|---|---|
| 0 | Created the first Admin | `Admin created. Enrol 2FA through the API before using admin routes.` |
| 2 | Refused by a guard (Admin exists, email exists, remote/flag/confirmation, missing or invalid connection setting) | `Refused: an Admin account already exists.` |
| 3 | Validation error (arguments given, missing/invalid email, weak password, confirmation mismatch) | `Validation error: Password must be at least 8 characters.` |
| 1 | Unexpected exception — reported by **type name only** | `Unexpected error: InvalidOperationException.` |

## Verification plan

- Unit tests (no database): arguments refused, weak password, missing/invalid email, mismatched
  confirmation, remote host without flag / with flag but no confirmation / with wrong phrase,
  host containing `localhost` elsewhere, IPv6 loopback allowed, non-interactive password variable
  cleared, interactive prompt ignores the variable, output never contains a sentinel value, and
  the isolation meta-test (no csproj reference, no Docker/publish inclusion).
- Real PostgreSQL tests (fresh disposable database per test, fresh `DbContext` read-back):
  creation with a verifiable PBKDF2 hash and clean audit/output scan; second run refuses and
  changes nothing (row counts equal); existing email refuses without granting Admin; weak
  password refuses; mismatched confirmation refuses; 8 parallel invocations with a start gate
  create exactly one Admin; real-API sign-in, pre-enrolment 2FA-required `403`, real TOTP
  enrolment, admin route `200`, audit row exists.
- Mutation proofs (recorded in `docs/handoff/admin-bootstrap-progress.md`): remove the
  "an Admin already exists" guard; remove the remote-host guard; remove the advisory lock;
  put the password in an output line (the scan test must fail); let the tool mark 2FA enabled or
  enroll a secret (the 2FA-before-permissions test must fail).

## Optional item — rate-limit exact boundary

Not added. The framework limiter cannot be driven deterministically here without changing
production DI:

- `AuthRateLimiting.Bucket` returns `TokenBucketRateLimiterOptions` with `AutoReplenishment = true`
  and the endpoint policies use `RateLimitPartition.GetTokenBucketLimiter(key, factory)`, which
  creates the framework `TokenBucketRateLimiter` internally.
- The .NET 10 ref API exposes only the `TokenBucketRateLimiter(TokenBucketRateLimiterOptions)`
  constructor plus the older `TryReplenish()`; there is no public `TimeProvider` parameter on
  `TokenBucketRateLimiterOptions`, `RateLimitPartition`, or `RateLimiterOptions`. The replenishment
  timer therefore uses system time and cannot be advanced from a test.
- Setting `AutoReplenishment = false` and calling `TryReplenish()` by hand would require
  constructing the limiter and plugging a custom `PartitionedRateLimiter` into the middleware
  (a production DI change), or testing only the standalone framework primitive rather than the
  configured bucket and the HTTP pipeline.

The existing tests keep the bucket window open (`ReplenishmentSeconds = 86400`, no sleeps). Rate
limits remain verified only locally (single process; forwarded headers behind a proxy not
verified), a launch blocker. Exact last-permit / first-denied / first-permit-after-replenishment
tests stay a known limit.

## Change plan (exact paths)

Task: build the first-Admin bootstrap tool.
Feature / owner: identity bootstrap (operator tool, no API route).

Files:
- CREATE `docs/backend/admin-bootstrap.md` — this design and change plan.
- CREATE `docs/handoff/admin-bootstrap-progress.md` — progress log, updated after every commit.
- MODIFY `apps/api/src/Core/SouqSmart.Application/Features/Authentication/RegisterUserValidator` scope in `RegisterUser.cs` — use the shared password policy extension (no behaviour change).
- CREATE `apps/api/src/Core/SouqSmart.Application/Common/Validation/PasswordRules.cs` — the registration password rule shared with the tool.
- CREATE `apps/api/src/Core/SouqSmart.Application/Features/Authentication/AdminBootstrap.cs` — input validation, outcomes, `IAdminBootstrapStore`, `AdminBootstrapService`, audit constants.
- CREATE `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Stores/AdminBootstrapStore.cs` — one transaction, advisory lock, database clock, guards, domain entity writes, audit.
- MODIFY `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/DatabaseConnection.cs` — expose `IsLocalHost` and `IsLocalConnection` for reuse by the tool.
- CREATE `apps/api/src/Infrastructure/SouqSmart.Infrastructure/AdminBootstrap/AdminBootstrapCli.cs` — input/guard/output/exit-code flow with injectable console and environment.
- CREATE `apps/api/src/Infrastructure/SouqSmart.Infrastructure/AdminBootstrap/AdminBootstrapConsole.cs` — real terminal console (hidden password).
- CREATE `tools/Souq.AdminBootstrap/Souq.AdminBootstrap.csproj` — the console project.
- CREATE `tools/Souq.AdminBootstrap/Program.cs` — thin entry point.
- MODIFY `apps/api/SouqSmart.slnx` — compile the tool in the normal solution build.
- MODIFY `apps/api/.dockerignore` — defensive `tools` exclusion.
- CREATE `apps/api/tests/SouqSmart.Tests/AdminBootstrap/AdminBootstrapCliTests.cs` — unit tests of guards, input and output.
- CREATE `apps/api/tests/SouqSmart.Tests/AdminBootstrap/AdminBootstrapIsolationTests.cs` — meta-test: no reference, no Docker/publish inclusion.
- CREATE `apps/api/tests/SouqSmart.Tests/AdminBootstrap/AdminBootstrapDatabaseTests.cs` — real PostgreSQL creation, refusals, parallel invocations, audit/secret scan.
- CREATE `apps/api/tests/SouqSmart.Tests/AdminBootstrap/AdminBootstrapApiTests.cs` — real API sign-in, 2FA flow (real TOTP computed by the test), admin route.
- CREATE `apps/api/tests/SouqSmart.Tests/AdminBootstrap/AdminBootstrapTestSupport.cs` — fresh disposable database per test, tool process runner, API host.
- MODIFY `apps/api/tests/SouqSmart.Tests/S11/Database/AfterSalesConcurrencyTests.cs` — anchor the seed clock to `UtcNow` (the 14-day return window is on the database clock; fixed date expired on 2026-12-31).
- MODIFY `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt` — new database test count with a note (deliberate).
- MODIFY `docs/database/production-apply-runbook.md`, `AGENTS.md`, `docs/handoff/README.md`, `docs/handoff/s11-persistence-audit.md`, `docs/handoff/phase-6-s11-implementation.md`, `docs/handoff/pr-body-backend-implementation.md` — operator steps, rules, launch blocker update, S12/S13 prompts.

Existing code to reuse: `UserAccount.Register`/`MarkEmailVerified`/`NormalizeEmail`, `UserRole.Assign`, `AuditLog.Record`, `Pbkdf2PasswordHasher`, `RolesSeed`, `DatabaseConnection`, `S1TestHost.TotpCode`, `S11RealPostgresHost` patterns, `GlobalExceptionHandlingMiddleware` error mapping (unchanged).

Dependencies / API / DB / security impact: no package added, no route, no API surface change, no
schema change, no migration. One new console project under `tools/`. The previous unresolved gap
"must-change-password flag" is documented, not implemented.

Verification: build 0 warnings / 0 errors; full suite twice; `Category=Database` exact baseline;
`has-pending-model-changes` clean; 100+ run loop of the bootstrap tests; mutation proofs;
built-tool smoke + separate API process; soak cleaned up.

Out of scope: S12 and S13 slices; creating further admins; any migration; rate-limiter redesign.
