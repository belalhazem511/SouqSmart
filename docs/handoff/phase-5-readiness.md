# Phase 5.1 — S1 readiness verification and hardening

Status: **COMPLETE** · Date: 2026-12-08 · Branch `backend-implemenation` · Base `49dbdc9`
Scope: verify and harden **S1 only**. S2 is not started.

---

## 1. Change plan (written before any edit)

**Task:** verify the S1 migration against a real PostgreSQL, add database integration tests, close the 2FA bootstrap dead end, and fix confirmed S1 defects.

**Feature / owner:** Authentication & platform (S1) · backend.

**Requirement / acceptance criteria:** Phase 5.1 instruction §2–§7.

**Files:**

| Action | Path | Responsibility and reason |
|---|---|---|
| CREATE | `docs/handoff/phase-5-readiness.md` | this plan and the verification record |
| MODIFY | `apps/api/src/Core/SouqSmart.Domain/Entities/UserAccount.cs` | replay guard, enrolment state, operator reset |
| MODIFY | `apps/api/src/Core/SouqSmart.Domain/Entities/Session.cs` | setup-only active role constant, new revocation reason |
| MODIFY | `apps/api/src/Infrastructure/.../Configurations/IdentityConfigurations.cs` | map `two_factor_last_used_step` |
| REGENERATE | `apps/api/src/Infrastructure/.../Migrations/2026*_InitialIdentityAndPlatform.*` | the migration was never applied anywhere; regeneration keeps "one migration for S1" true |
| MODIFY | `apps/api/src/Core/SouqSmart.Application/Features/Authentication/Login.cs` | remove the timing oracle; setup-only session instead of a dead end |
| CREATE | `apps/api/src/Core/SouqSmart.Application/Features/Authentication/TwoFactorEnrollment.cs` | `2fa/setup`, `2fa/enable` (PA-08/PA-09 minimum) |
| MODIFY | `apps/api/src/Core/SouqSmart.Application/Features/Authentication/VerifyTwoFactor.cs` | one code per 30 s step |
| MODIFY | `apps/api/src/Core/SouqSmart.Application/DependencyInjection.cs` | **register the authorization behavior** (defect F0) |
| MODIFY | `.../Common/Abstractions/ISessionPolicy.cs`, `Infrastructure/Security/SessionPolicy.cs` | remove the unused absolute lifetime |
| MODIFY | `apps/api/src/Presentation/SouqSmart.API/Security/SessionAuthenticationHandler.cs` | setup-only sessions carry no role and no permission |
| MODIFY | `apps/api/src/Presentation/SouqSmart.API/Controllers/AuthController.cs` | two routes |
| MODIFY | `.../Middlewares/GlobalExceptionHandlingMiddleware.cs`, `Domain/Localization/ErrorCodes.cs`, `ErrorMessages.cs` | `TWO_FACTOR_ALREADY_ENABLED` → 409, both locales |
| CREATE | `apps/api/tests/SouqSmart.Tests/S1/Database/PostgresFixture.cs` | disposable database from `SOUQSMART_TEST_DATABASE` |
| CREATE | `apps/api/tests/SouqSmart.Tests/S1/Database/PersistenceConstraintTests.cs` | 12 real-database tests |
| CREATE | `apps/api/tests/SouqSmart.Tests/S1/TwoFactorEnrollmentTests.cs` | bootstrap, enrolment, replay |
| MODIFY | `apps/api/tests/SouqSmart.Tests/S1/{S1TestHost,AuthenticationFlowTests,AuthorizationTests,SchemaAndRoutesTests}.cs` | shared TOTP helper, 22 routes, new anonymous routes, replay guard |
| MODIFY | `docs/backend/contracts/authentication.md`, `05-decision-resolution.md`, `04-implementation-slices.md`, `04-acceptance-matrix.md`, `04-delivery-plan.md`, `02-traceability.md`, `02-proposed-additions.md` | contract and counts 183 → 185, S1 20 → 22 |
| MODIFY | `docs/handoff/{phase-5-s1-implementation,phase-5-progress,README}.md` | results |

**Existing code reused:** `IIdentityStore`, `ITotpService`, `ISecretProtector`, `AuthCookies`, the S1 test host. **No package added.** **One column added.**

---

## 2. Database verification — **VERIFIED**

No Docker, no WSL distribution and no PostgreSQL service exist on this machine. A **portable
PostgreSQL 16.4** was downloaded to `%TEMP%\souqsmart-pg`, initialised with `--auth=trust`, and
started on `127.0.0.1:55432`. It is a user-level process in the temp folder: no installer, no
service, no administrator rights, no system setting changed, and `apps/api/.env` was never read.

| Check | Result |
|---|---|
| Empty database migrated | **yes** — new database `souqsmart_s1_empty`, `database update` applied `20261208223053_InitialIdentityAndPlatform` |
| Tables created | **12** + `__EFMigrationsHistory` |
| Unique indexes | `ix_user_accounts_email`, `ix_user_accounts_phone` (partial), `ix_sessions_token_hash`, `ix_roles_code`, `ix_user_roles_user_role`, `ix_customer_profiles_user_id`, `ix_business_profiles_customer_profile_id`, `ix_business_profiles_tax_number` (partial), `ux_addresses_default_shipping` (partial) |
| Other partial indexes | `ix_notifications_user_unread` |
| Check constraints | `ck_user_accounts_preferred_language`, `ck_user_accounts_email_lower` |
| Foreign keys | **9** |
| Role seed | **7** rows: Admin, BusinessBuyer, Customer, ServiceProvider, Staff, SuperAdmin, Vendor |
| Second migrate run | “No migrations were applied. The database is already up to date.” |
| Pending model changes | “No changes have been made to the model since the last migration.” |
| Schema matches the model | yes — the SQL in `migrations script` and the applied database agree |

The instance is disposable and is stopped after this pass. **Nothing was applied to the hosted database.**

## 3. Database integration tests — **VERIFIED (12/12)**

`SOUQSMART_TEST_DATABASE` points at a maintenance database; the fixture creates a uniquely named
database, applies the migrations, and drops it with `WITH (FORCE)` at the end. No shared database
is touched.

```
SOUQSMART_TEST_DATABASE='Host=127.0.0.1;Port=55432;Database=postgres;Username=postgres' \
dotnet test apps/api/SouqSmart.slnx -c Release --filter "Category=Database"
  -> Passed!  Failed: 0, Passed: 12, Total: 12
```

Covered: duplicate email (documented code), lowercase email check, unique-nullable phone, language
check constraint, persisted and idempotent session revocation, token supersede, role seed and
`(user_id, role_id)` uniqueness, FK rejection and cascade, one default address per owner, rollback,
migration/table/history shape, and the persisted 2FA step guard.

The in-memory HTTP tests stay as they are: they prove routing, middleware and handlers, and they are
**not** counted as database proof.

## 4. 2FA enrolment and admin bootstrap

| Question | Answer before this pass | Answer after |
|---|---|---|
| How is the first Admin created? | Only by direct SQL on `user_roles` | same (role grant is an operator action), and it is now **usable**: the admin signs in, enrols, and continues |
| How does that Admin enrol in 2FA? | **Impossible** — no route, and login refused the account outright | `POST /auth/2fa/setup` then `POST /auth/2fa/enable` from a **setup-only session** |
| Recovery if the authenticator is lost? | none | operator `UPDATE user_accounts SET two_factor_enabled = false, two_factor_secret_encrypted = NULL, two_factor_last_used_step = NULL`; then the setup flow again. Self-service recovery codes stay **open** |
| Can an attacker exploit enrolment or recovery? | no route, so no | enrolment acts only on the caller's own account, needs a valid session, and a wrong code leaves 2FA off; a replay of the same step is refused |
| Can a user enrol 2FA for another account? | no route | no — the handler reads the user id from the session, never from the request |

INV-05 is **not** weakened. A privileged account without a factor receives a session whose
`activeRole` is `TwoFactorSetup`, with **no role and no permission**: the two enrolment routes are
the only calls it can make, and `/account/profile` answers `403`. The setup session is revoked the
moment 2FA is enabled.

## 5. Security review — findings

| # | Severity | Finding | File | State |
|---|---|---|---|---|
| **F0** | **critical** | `AuthorizationBehavior` was written but **never registered**, so every `IRequirePermission` check was skipped. The deny-by-default rule was not enforced; only `[Authorize]` and the few handler-level checks worked | `Application/DependencyInjection.cs` | **fixed** — registered before validation; the setup-only test now proves `403` |
| F1 | blocker | A privileged account could never sign in, and there was no enrolment route | `Login.cs` | **fixed** |
| F2 | medium | A TOTP code was accepted twice inside the same 30 s step | `VerifyTwoFactor.cs`, `UserAccount` | **fixed** — `two_factor_last_used_step` |
| F3 | low | Unknown email answered without a hash computation (timing oracle) | `Login.cs` | **fixed** — a hash is computed and discarded |
| F4 | low | `AbsoluteSessionLifetime` declared and never used | `ISessionPolicy` | **removed** |
| F5 | medium | No rate limiting, so the contract's `429` never occurs and login/code guessing is unthrottled | `Extensions.cs` | **fixed in Phase 5.2** — token buckets per address and per account |
| F6 | medium | No self-service recovery codes | — | **fixed in Phase 5.2** — 10 single-use hashed codes, `POST /auth/recover-2fa`; operator reset stays as the last resort |
| F7 | low | `verify-email` answers `404 NOT_FOUND` for an unknown email (account enumeration) | `VerifyEmail.cs` | **accepted** — the contract specifies `404`; revisit with rate limiting |
| F8 | low | `PATCH /account/profile` and address updates return no `ETag` | controllers | **accepted** — no client depends on it yet |
| F9 | low | `register` ignores a `guardian` block instead of raising `POLICY_TBD` (OD-04 open) | `RegisterUser.cs` | **accepted**, recorded |
| F10 | low | Cookies are not `__Host-` prefixed; `SameSite=Lax` allows top-level cross-site GET | `AuthCookies.cs` | **accepted** |
| F11 | info | CSRF applies only to requests that carry a session cookie, so login CSRF is not covered | `CsrfMiddleware.cs` | **accepted** — login CSRF needs an attacker-controlled account and yields no privilege |

Checked and found correct: PBKDF2-SHA256 210 000 iterations with per-hash salt and constant-time
compare; `httpOnly` + `Secure` (default) + `SameSite=Lax` session cookie with only the SHA-256 hash
stored; revocation on logout, reset and deactivation is immediate (no cache); CSRF double submit in
constant time plus Origin/Referer check; CORS with an explicit origin list and credentials;
AES-256-GCM with a mandatory 32-byte key and fail-closed construction; passwords and codes never
returned or logged (`LoggingVerificationCodeSender` logs the code only when
`Auth:LogVerificationCodes=true`, default false); request logging records method, path and status
only; foreign rows answer `404` with the same body as a missing row.

## 6. Contract consistency

| Route | Contract | Implementation | Verdict |
|---|---|---|---|
| 10 original auth routes | method, path, status codes, envelope | match | **consistent** |
| `POST /auth/2fa/setup`, `/auth/2fa/enable` | added in this pass | match | **consistent** |
| 4 address routes, 2 notification routes, 2 profile routes | method, path, envelope | match | **consistent** |

Known, documented divergences (unchanged since Phase 5, now repeated in `contracts/authentication.md`):
address `governorate`/`city` are names, not `{id,nameAr,nameEn}`; notifications use page numbers,
not a cursor; no `ETag`; `guardian` is ignored; `429` never occurs.

## 7. Quality gates

| Gate | Command | Result |
|---|---|---|
| Release build | `dotnet build apps/api/SouqSmart.slnx -c Release` | **0 warnings, 0 errors** |
| Full suite, with a database | `SOUQSMART_TEST_DATABASE=... dotnet test ... -c Release` | **133 passed, 0 failed** |
| Suite without a database, DB tests excluded | `dotnet test ... --filter "Category!=Database"` | **121 passed, 0 failed** |
| Suite without a database, unfiltered | `dotnet test ...` | **24 failures by design** — the fixture refuses to run and prints the exact variable to set. A skipped test would be a false pass |
| Migration on an empty database | `dotnet ef database update` | applied, verified above |
| Second migrate run | same command | no changes |
| Pending model changes | `dotnet ef migrations has-pending-model-changes` | none |

## 8. Remaining blockers before S2

1. **Rate limiting** (F5) — the contract promises `429`; nothing throttles login, resend or verify.
2. **Recovery codes** (F6) — a lost authenticator needs an operator SQL reset.
3. **Admin creation is still an operator SQL step** — acceptable, but it must be written down.
4. The disposable PostgreSQL lived in `%TEMP%`; CI needs a real database service (Testcontainers or a service container) before these tests can run automatically.
