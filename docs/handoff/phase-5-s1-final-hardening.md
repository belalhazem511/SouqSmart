# Phase 5.2 — S1 final security readiness

Status: **COMPLETE** · Date: 2026-12-08 · Branch `backend-implemenation` · Base `c851c47`
Scope: close the four S1 readiness gaps. **S2 is not started.**

---

## 1. Implementation plan (written before any edit)

**Task:** add rate limiting, 2FA recovery codes, an admin bootstrap procedure, and CI database integration.

**Feature / owner:** Authentication & platform (S1) · backend.

**Audit result:** HEAD `c851c47`, tree clean; no rate limiting and no recovery code exists in code; one migration; CI is `.github/workflows/api.yml` (ubuntu-latest, build + test, no database service); `docker-compose.yml` already runs `postgres:17-alpine`, so CI can use the same image without Testcontainers.

**Files:**

| Action | Path | Responsibility and reason |
|---|---|---|
| CREATE | `docs/handoff/phase-5-s1-final-hardening.md` | this plan and the record |
| CREATE | `apps/api/src/Presentation/SouqSmart.API/Security/RateLimiting/AuthRateLimiting.cs` | the two policies, partitions, 429 envelope, `Retry-After` |
| MODIFY | `apps/api/src/Presentation/SouqSmart.API/Extensions/Extensions.cs` | register the limiter, `UseRateLimiter()` after authentication |
| MODIFY | `apps/api/src/Presentation/SouqSmart.API/Controllers/AuthController.cs` | limit attributes, `recover-2fa`, `2fa/enable` returns the codes |
| MODIFY | `apps/api/src/Core/SouqSmart.Domain/Localization/{ErrorCodes,ErrorMessages}.cs` | `RATE_LIMITED`, both locales |
| CREATE | `apps/api/src/Core/SouqSmart.Domain/Entities/TwoFactorRecoveryCode.cs` | one single-use hashed code |
| CREATE | `apps/api/src/Core/SouqSmart.Domain/Security/RecoveryCodeGenerator.cs` | generation, normalisation, hashing |
| MODIFY | `apps/api/src/Core/SouqSmart.Application/Common/Abstractions/IIdentityStore.cs` + `Infrastructure/.../Stores/IdentityStore.cs` | replace, atomic consume, count unused |
| MODIFY | `apps/api/src/Infrastructure/.../Persistence/SouqSmartDbContext.cs` | `DbSet` |
| CREATE | `apps/api/src/Infrastructure/.../Persistence/Configurations/RecoveryCodeConfiguration.cs` | snake_case table, unique `(user_id, code_hash)` |
| CREATE | `apps/api/src/Infrastructure/.../Persistence/Migrations/*_TwoFactorRecoveryCodes.cs` | **second S1 migration** — see §3 |
| MODIFY | `apps/api/src/Core/SouqSmart.Application/Features/Authentication/TwoFactorEnrollment.cs` | enable returns the codes once |
| CREATE | `apps/api/src/Core/SouqSmart.Application/Features/Authentication/RecoverTwoFactor.cs` | `recover-2fa` use case |
| CREATE | `apps/api/tests/SouqSmart.Tests/S1/RateLimitingTests.cs` | 429, `Retry-After`, partition isolation, spoofing |
| CREATE | `apps/api/tests/SouqSmart.Tests/S1/RecoveryCodeTests.cs` | success, wrong code, reuse, concurrency, sessions, audit |
| MODIFY | `apps/api/tests/SouqSmart.Tests/S1/Database/PersistenceConstraintTests.cs` + `S1TestHost.cs` | recovery table, atomic consume, test limits |
| MODIFY | `.github/workflows/api.yml` | PostgreSQL 17 service, disposable database, mandatory database tests |
| CREATE | `docs/operations/admin-bootstrap.md` | operational procedure, no secrets |
| MODIFY | `docs/backend/contracts/authentication.md`, `05-decision-resolution.md`, `04-implementation-slices.md`, `04-migration-sequence.md`, `02-traceability.md`, `04-acceptance-matrix.md`, `docs/backend/architecture/03-architecture-decisions.md` | contract, counts, ADR-15/ADR-16 |
| MODIFY | `docs/handoff/{phase-5-progress,phase-5-s1-implementation,README}.md` | results |

**Existing code to reuse:** `IIdentityStore`, `ITotpService`, `VerificationToken` challenge, `Session`, `AuditLog`, `AuthCookies`, the S1 test host.

**Dependencies / API / DB / security impact:** one new table, one new route (`POST /auth/recover-2fa`), one changed response (`2fa/enable` now returns the codes), no new package.

**Verification:** release build; unit suite; database suite on a fresh disposable PostgreSQL; migration on an empty database; `has-pending-model-changes`; CI file lint by inspection (CI cannot run here).

**Out of scope:** S2, any future-slice table or route, production database configuration.

---

## 2. Rate limiting design

- Two named policies from ASP.NET Core's built-in limiter (`Microsoft.AspNetCore.RateLimiting`, part of the shared framework — **no package**).
- **Per IP**: fixed window, 60 requests per minute by default. Partition = SHA-256 of `Connection.RemoteIpAddress`. `X-Forwarded-For` is **ignored** unless `RateLimits:TrustForwardedFor=true`, so a spoofed header cannot create a fresh partition.
- **Per account**: sliding window, 10 requests per 5 minutes. Partition = authenticated user id when a session is resolved, otherwise the normalised `email` in the request body (buffered, capped), otherwise the IP. The request body is never trusted as an identity — it is only a bucket key, and the same answer (`429 RATE_LIMITED`) is returned whether or not the account exists, so the limiter adds no enumeration signal.
- Rejection: `429` with `ErrorResponse { code: "RATE_LIMITED" }`, a `Retry-After` header in seconds, and no account-specific detail.
- Applied to: register, login, google, verify-email, resend-code, forgot-password, reset-password, verify-2fa, recover-2fa, 2fa/setup, 2fa/enable. **Not** applied to `GET /auth/me` or `logout`.
- Tests run with generous limits (`S1TestHost`), and a dedicated host with tiny limits proves the behaviour.

## 3. Recovery codes design

- 10 codes, `xxxxx-xxxxx`, 30-symbol alphabet without look-alikes → ~49 bits each.
- Stored as `SHA-256(userId + normalisedCode)` hex. Plaintext is returned **once**, in the `2fa/enable` response, and never again.
- Consumption is one `UPDATE ... WHERE consumed_at IS NULL` (`ExecuteUpdateAsync`) whose affected-row count must be 1, so two concurrent requests cannot both win.
- `POST /auth/recover-2fa` is bound to a pending login challenge (password already verified) and refuses unknown, consumed or expired codes with the same `401 TWO_FACTOR_INVALID`.
- Success revokes **every** session, issues a new privileged session, and writes `TwoFactorRecovered` to the audit log without any code.
- Enabling 2FA replaces the whole set (rotation); the older rows are deleted.
- **Second S1 migration, documented:** the first migration is already applied on the disposable databases used for verification and must not be rewritten. `TwoFactorRecoveryCodes` adds one table and no column, so it is a pure append.

## 4. Admin bootstrap

`docs/operations/admin-bootstrap.md`: provision a verified user through the normal registration, grant the role with a single reviewed SQL statement run by an operator with the migration credentials, establish the password through the standard reset flow (never a shared secret), enrol 2FA, and record the event. Recovery: an operator clears the factor (SQL) after identity verification; or the admin uses a recovery code. No public admin-registration route exists.

## 5. CI

`.github/workflows/api.yml` gains a `postgres:17-alpine` service with a health check, a job step that creates the disposable database, `SOUQSMART_TEST_DATABASE` in the environment, and a dedicated `dotnet test --filter Category=Database` step so a database test that does **not** run fails the build.

---

## 6. Results

### 6.1 Rate limiting — **implemented**

| Item | Detail |
|---|---|
| Framework | `Microsoft.AspNetCore.RateLimiting` (shared framework, **no package**) |
| Buckets | token bucket, 5 per minute with a burst of 10, per **address** and per **account** |
| Endpoints | register, login, google, verify-email, resend-code, forgot-password, reset-password, 2fa/setup, 2fa/enable, verify-2fa, recover-2fa |
| Not limited | `GET /auth/me`, `POST /auth/logout` |
| Rejection | `429`, `{statusCode:429, code:"RATE_LIMITED", errorMessage}` in ar/en, `Retry-After`, `Cache-Control: no-store` |
| Partitioning | authenticated session user id; otherwise the `email` or `challengeId` of a buffered JSON body, **per endpoint**; otherwise the address |
| Proxy handling | `X-Forwarded-For` ignored unless `RateLimits:TrustForwardedFor=true` |
| Configuration | `RateLimits:Enabled`, `:TrustForwardedFor`, `:Ip:{Burst,TokensPerMinute}`, `:Account:{Burst,TokensPerMinute}` |
| Tests | 10 (`RateLimitingTests.cs`): inside the limit, over the limit, envelope + `Retry-After`, unknown vs real account identical, account isolation, per-endpoint isolation, case-insensitive e-mail, per-user bucket on `2fa/setup`, address window, spoofed header, non-JSON body fallback, unthrottled read routes |

One implementation note: the framework allows **one** `[EnableRateLimiting]` attribute per action, so the address bucket runs in `AuthIpRateLimitMiddleware` and the account bucket as endpoint metadata. Both use the framework's limiter.

### 6.2 Recovery codes — **implemented**

| Item | Detail |
|---|---|
| Table | `two_factor_recovery_codes` (migration `20261208230622_TwoFactorRecoveryCodes`) |
| Codes | 10 per user, `xxxxx-xxxxx`, 30-symbol alphabet without `0/O/1/I`, ~49 bits each |
| Storage | `SHA-256(userId + normalisedCode)` hex; unique `(user_id, code_hash)`; partial index on unused rows |
| Issue | `POST /auth/2fa/enable` returns `{ recoveryCodes }` **once**, `Cache-Control: no-store`; the previous set is deleted |
| Use | `POST /auth/recover-2fa` with `{ challengeId, recoveryCode }`; the password was already verified by the challenge |
| Atomicity | one `UPDATE ... WHERE consumed_at IS NULL` (`ExecuteUpdateAsync`), affected rows must be 1 |
| Sessions | every session revoked (`TwoFactorRecovered`), then one new session |
| Audit | `TwoFactorRecovered` with the number of codes left; no code, no hash |
| Enumeration | unknown/used/expired challenge and wrong code give the documented generic answers; the route is rate-limited |
| Tests | 6 HTTP (`RecoveryCodeTests`) + 3 database (`PersistenceConstraintTests`) covering success, wrong code, reuse, concurrency, session revocation, audit |

INV-05 is unchanged: a code never replaces the password.

### 6.3 Admin bootstrap — **documented**

`docs/operations/admin-bootstrap.md`: provision through the public flow, grant the role with one reviewed SQL transaction that also writes the audit row, let the admin set its own password through the reset flow, enrol 2FA, store the ten codes offline, rotate/revoke, and recover with an operator reset that requires a second approver. No public admin route, no credentials in the document.

### 6.4 CI — **configured, not executed**

`.github/workflows/api.yml` now runs a `postgres:17-alpine` service (health-checked), sets `SOUQSMART_TEST_DATABASE`, runs `--filter "Category=Database"` as its own step, and fails when the TRX report shows fewer than 15 database tests. The unit step runs `--filter "Category!=Database"`. **No CI run has happened for this commit**, so CI is configured, not proven.

### 6.5 Verification

| Gate | Command | Result |
|---|---|---|
| Release build | `dotnet build apps/api/SouqSmart.slnx -c Release` | **0 warnings, 0 errors** |
| Full suite, disposable PostgreSQL 16.4 | `SOUQSMART_TEST_DATABASE=... dotnet test -c Release` | **154 passed, 0 failed** |
| Database suite alone | `--filter "Category=Database"` | **15 passed** |
| Suite without a database | `--filter "Category!=Database"` | **139 passed** |
| Migration on a **fresh** database | `dotnet ef database update` on `souqsmart_s1_fresh` | both migrations applied |
| Schema | `psql` | 14 tables (13 + history), 2 history rows, 10 FKs, 7 roles, recovery indexes present |
| Second migrate run | same command | “No migrations were applied” |
| Pending model changes | `dotnet ef migrations has-pending-model-changes` | “No changes have been made to the model” |
| Workflow syntax | `npx js-yaml .github/workflows/api.yml` | parses |

### 6.6 Deferred security work

1. **Distributed counters** — limits are per instance (ADR-13).
2. **Per-route quotas** of `02-api-contract.md` §9 — one pair of buckets is in force; recorded as a divergence in the contract.
3. **No email delivery** — a code, a reset link and any future recovery e-mail only reach the log.
4. **`verify-email` 404** for an unknown address stays as the contract specifies; rate limiting now bounds it.
5. **Recovery codes cannot be re-displayed** — intentional; the operator reset is the fallback.
6. **No CSRF on anonymous calls** — unchanged, and now bounded by the limiters.
