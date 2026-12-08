# Phase 5 handoff — Decision resolution and S1 implementation

## 1. Scope completed

| Item | Result |
|---|---|
| Decision finalisation | A-1…A-9 decided; PA-55…PA-57 accepted as baseline; all eight blocking proposal groups decided (33 routes accepted, 29 deferred) |
| Phase 4 plan updated | route counts 150 → **183**, slice ownership, gates, acceptance rows |
| Slice implemented | **S1 only** — Identity & platform foundation. No S2+ entity, route, table or handler exists |
| Commit | one commit on `backend-implemenation`, local, not pushed |

**Not started:** S2 (companies), vendor mode, catalog, orders, payments, files upload routes.

## 2. Final decisions

| Ref | Decision |
|---|---|
| **A-7** | Reservation lifecycle: confirm **reserves** (`QuantityReserved += q`), cancel/expiry **releases**, fulfilment decrements **both** columns in one statement. `Available = OnHand − Reserved`, never stored. Recorded as **AM-01**; Phase 1 text untouched. |
| **A-8** | Partial index `(expires_at) WHERE status='Active'` — S5 migration task (**AM-02**). |
| **A-9** | `Staff` is a first-class role with its own permission subset; no Admin inheritance; no company scope. Implemented in S1: role row, catalogue, `/auth/me` projection, tests (**AM-03**). |
| **A-6** | `Session.ActiveCompanyId` needs `Company`; deferred to S2. `switch-role` ships customer-mode only. |
| **A-1** | **MODIFIED** — the combined `Rejected → Draft → PendingReview` is replaced by the explicit `PA-03` reopen route (accepted, S2). |
| **A-2…A-5** | **ACCEPTED** as written. |
| **PA-55…PA-57** | **ACCEPTED** as baseline routes, written into `contracts/files.md`, scheduled to **S2** (no S1 consumer). |
| **Eight groups** | All **ACCEPT** with the minimum route set: PA-03, PA-15…20, PA-22, PA-25…29, PA-30…35, PA-36…41, PA-42…46, PA-55…57. Full table in `05-decision-resolution.md` §4. |
| **G-01 / G-05 / G-10** | Closed in S1: shared 404 envelope, warnings as errors, unique violation → documented `409`. |

Route count: 150 baseline + 33 accepted = **183 official**. Migrations stay **12** — every accepted route reads or writes a table an existing slice already creates.

## 3. Files created and modified

### Documentation (new)

`docs/backend/05-decision-resolution.md` · `docs/backend/01-amendments.md` · `docs/backend/contracts/files.md` · `docs/handoff/phase-5-progress.md` · `docs/handoff/phase-5-s1-implementation.md`

### Documentation (modified)

`open-decisions.md` (Phase 5 closure table) · `02-traceability.md` (183) · `02-proposed-additions.md` (accepted banner) · `04-implementation-slices.md` (+33 routes) · `04-dependency-graph.md` §7 · `04-delivery-plan.md` §10 · `04-acceptance-matrix.md` §5

### Code (new)

| Area | Files |
|---|---|
| Domain | `Entities/` 12 entities + `AuditableEntity`; `Enums/` 4; `Security/RoleCodes.cs`, `Security/Permissions.cs`; `Exceptions/BusinessRuleException.cs` |
| Application | `Common/Abstractions/` 11 ports; `Common/Authorization/UseCaseAuthorization.cs`; `Common/Behaviors/AuthorizationBehavior.cs`; `Features/Authentication/` 8 files; `Features/Accounts/` 5; `Features/Addresses/` 3; `Features/Notifications/` 1 |
| Infrastructure | `Persistence/Configurations/` 3 files (12 configurations); `Persistence/Stores/` 2; `Security/` 6; `Persistence/RolesSeed.cs`; `Persistence/UniqueViolationMapper.cs`; `Persistence/Migrations/` 3 |
| API | `Controllers/` 3; `Security/` 5 (`SessionAuthenticationHandler`, `CsrfMiddleware`, `AuthCookies`, `HttpCallerContextAccessor`, `ClientFingerprint`) |
| Tests | `S1/S1TestHost.cs` + `AuthenticationFlowTests`, `AuthorizationTests`, `SecurityPrimitiveTests`, `SchemaAndRoutesTests` |

### Code (modified)

`Directory.Build.props` (warnings as errors) · `ErrorCodes.cs`, `ErrorMessages.cs` (+13 codes, both locales) · `GlobalExceptionHandlingMiddleware` (status by code) · `RouteNotFoundHandler` (G-01) · `Extensions.cs` (auth, CORS, CSRF, headers) · `SouqSmartDbContext` (12 `DbSet`s + unique-violation mapping) · `Infrastructure/DependencyInjection.cs` · `Infrastructure.csproj` (pinned `EntityFrameworkCore.Relational` 10.0.15) · `GlobalExceptionHandlingMiddlewareTests` (404 test now asserts the shared envelope).

## 4. Database schema and migration

**Migration:** `20261208220524_InitialIdentityAndPlatform` (one migration, as planned), in `Persistence/Migrations/`.

| Table | Purpose | Key constraints |
|---|---|---|
| `user_accounts` | login identity | unique `email`; unique `phone` where not null; `preferred_language in ('ar','en')`; `email = lower(email)` |
| `roles` | 7 seeded roles incl. `Staff` | unique `code` |
| `user_roles` | role assignment | unique `(user_id, role_id)`; FKs restrict |
| `sessions` | server-side session | unique `token_hash`; index `(user_id, expires_at)`; cascade from user |
| `verification_tokens` | one-time codes / 2FA challenge | index `(user_id, purpose, status)`; cascade from user |
| `customer_profiles` | buyer profile | unique `user_id` |
| `business_profiles` | business buyer | unique `customer_profile_id`; unique tax number where not null |
| `addresses` | owner addresses | **one default shipping per owner** (partial unique); customer owner only in S1 |
| `audit_logs` | append-only | indexes on `created_at`, `actor_user_id` |
| `system_settings` | runtime settings | PK `key` |
| `notifications` | in-app | index `(user_id, created_at)`; partial index for unread |
| `file_assets` | private objects (routes in S2) | index `owner_user_id`, `scan_status` |

Verified without a database: model table set, 9 unique indexes, 4 partial indexes, 2 check constraints, 7 seed rows; `dotnet ef migrations script` produces **12 `CREATE TABLE`** statements; `has-pending-model-changes` reports **none**.

**Not verified:** applying the migration to a real PostgreSQL instance. No server and no Docker are available here, and Testcontainers is not installed. Run `dotnet ef database update` against a scratch database before S2. Nothing was applied to the hosted database.

## 5. API routes implemented (22 after Phase 5.1; 20 at the S1 commit)

| Method | Path | Access | Notes |
|---|---|---|---|
| POST | `/api/v1/auth/register` | anonymous | `201`, **no session**, `links.verifyEmail`; `409` on duplicate email/phone |
| POST | `/api/v1/auth/login` | anonymous | `200` + cookie; `401` invalid/email-not-verified; `403` suspended; `423` locked; admin → `links.twoFactorRequired` and **no cookie** |
| POST | `/api/v1/auth/google` | anonymous | `400 OAUTH_NOT_CONFIGURED` until a client id exists (PA-08-class gap) |
| POST | `/api/v1/auth/verify-email` | anonymous | `200` + session; replay → `400 CODE_INVALID_OR_EXPIRED` |
| POST | `/api/v1/auth/resend-code` | anonymous | always `202` |
| POST | `/api/v1/auth/forgot-password` | anonymous | always `202` |
| POST | `/api/v1/auth/reset-password` | anonymous | `204`; revokes every session |
| POST | `/api/v1/auth/verify-2fa` | anonymous + challenge | `200` + privileged session |
| POST | `/api/v1/auth/logout` | session | `204`; `allDevices` supported |
| GET | `/api/v1/auth/me` | session | identity + **effective permissions**; `Cache-Control: no-store` |
| GET/PATCH | `/api/v1/account/profile` | session | own row only |
| POST | `/api/v1/account/switch-role` | session | customer mode only; `403` without `account.switch.customer`; vendor → `403 ROLE_SWITCH_NOT_PERMITTED` |
| POST | `/api/v1/account/deactivate` | session | soft; revokes all sessions |
| GET/POST | `/api/v1/account/addresses` | session | first address becomes default |
| PATCH/DELETE | `/api/v1/account/addresses/{id}` | session | foreign id → `404` (same body as missing); delete is a soft archive |
| GET | `/api/v1/notifications` | session | page-numbered, `unreadCount` |
| PATCH | `/api/v1/notifications/{id}/read` | session | idempotent; foreign id → `404` |

## 6. Authentication and authorization behaviour

- **Transport (ADR-04):** `ss_session` cookie, `HttpOnly`, `SameSite=Lax`, `Secure` by default (config `Auth:CookieSecure`). Only a SHA-256 hash of the secret is stored.
- **Verification per request:** roles and permissions are read on **every** request. There is **no 30-second revocation cache** — revocation and role removal are immediate, which is stricter than the ADR and simpler to prove. Cost: one indexed session lookup plus one role join per request.
- **2FA (INV-05):** an account holding `Admin`/`SuperAdmin` with a secret gets a challenge and **no session**; without a secret it gets `403` (fail closed). TOTP is RFC 6238, 30 s step, ±1 step.
- **Authorization (ADR-09):** `AuthorizationBehavior` runs before every handler. A request must be `IRequirePermission`, `IRequireAuthenticatedCaller` or `IAnonymousRequest`; anything else throws, so a new use case cannot run unguarded.
- **CSRF:** double submit (`X-CSRF-TOKEN` = `ss_csrf` cookie) **plus** an Origin/Referer check, for unsafe methods on a request that carries a session cookie. Failure → `403 CSRF_FAILED`.
- **CORS:** policy `web` from `Web:AllowedOrigins`, credentials allowed, empty list → no cross-origin access.
- **Passwords:** PBKDF2-HMAC-SHA256, 210 000 iterations, per-password salt, constant-time compare. Never logged, never returned.
- **Secrets:** the TOTP secret is sealed with AES-256-GCM using `Auth:SecretEncryptionKey` (32 bytes, base64). A missing or short key fails closed at first use.

## 7. Tests executed and exact results

```
dotnet build apps/api/SouqSmart.slnx -c Release
  -> 0 Warning(s), 0 Error(s)   (TreatWarningsAsErrors = true)

dotnet test  apps/api/SouqSmart.slnx -c Release --no-build
  -> Passed!  Failed: 0, Passed: 115, Skipped: 0, Total: 115
```

63 pre-existing tests still pass; **70 are new** (verified again in Phase 5.1: 133 total, 12 of them against a real PostgreSQL). Coverage of the S1 acceptance rows:

| Acceptance area | Tests |
|---|---|
| Authentication / session lifecycle | register, verify, login, logout, replay, password reset |
| Session revocation | logout → `401` on the next request; reset and deactivation revoke every session |
| Active role | customer mode issued; vendor refused with `ROLE_SWITCH_NOT_PERMITTED` |
| Company isolation | not applicable in S1 (no company) — enforced from S2 |
| Staff role (A-9) | permission set has no `admin.*`, no `account.switch.*`; `switch-role` → `403`; `/auth/me` shows only staff capabilities |
| Unauthorized / forbidden | 12 protected routes answer `401` anonymously; CSRF missing/foreign origin → `403` |
| Validation | short password returns the `ValidationErrorResponse` envelope with the field |
| Error contract | shared envelope for 400/401/403/404/409; fallback 404 uses `ROUTE_NOT_FOUND` |
| Database constraints | verified on the model (unique email, unique token hash, one default address); **not** executed against PostgreSQL |
| Concurrency owned by S1 | token single-use and 5-attempt invalidation, lockout after 5 failures, replay rejection |
| Testcontainers | **not installed**; HTTP tests run on in-memory ports with the real pipeline |

B-8 (migration applies and reverses on a fresh database) stays **unexecuted**.

## 8. Known gaps and deferred work

| # | Gap | Owner |
|---|---|---|
| 1 | **No DB-level integration tests** — Testcontainers is not installed. Adding `Testcontainers.PostgreSql` requires approval; until then B-8 and the constraint tests stay model-level | S2 prep |
| 2 | ~~2FA enrolment missing~~ — **closed in Phase 5.1**: `2fa/setup` and `2fa/enable`, plus a setup-only session. Recovery codes remain open | Phase 5.1 |
| 3 | **Google sign-in returns `OAUTH_NOT_CONFIGURED`** — no verifier, no client id (OD-37) | with provider work |
| 4 | **No rate limiting** on auth routes; the contract lists `429` | S2 |
| 5 | **Email is not delivered** — the sender logs that a code was issued (never the code unless `Auth:LogVerificationCodes=true`) | S12 / OD-37 |
| 6 | **No outbox** — codes are stored and sent inline; ADR-07 lands with the first cross-service event | S7 |
| 7 | **No UoW/transaction behavior** — each handler performs one `SaveChanges`; multi-aggregate atomicity is not needed yet | first slice that needs it (S7) |
| 8 | **Address DTO returns `governorate`/`city` as names**, not `{id,nameAr,nameEn}`; Phase 1 stores `varchar(100)` | S7 with the shipping lookup |
| 9 | **Notification list is page-numbered**, not a cursor page | with the cursor helper |
| 10 | **Session cookie `Secure` needs HTTPS**; behind a proxy, forwarded headers are not configured | deploy work |
| 11 | **AES key management** — one static `Auth:SecretEncryptionKey`; no rotation, no KMS | deploy work |
| 12 | **`Register` ignores a `company` block** — vendor company data is collected by the vendor application in S2 | S2 |

## 9. Risks and required follow-up

| # | Risk | Impact | Mitigation |
|---|---|---|---|
| R1 | Migration never ran on a real PostgreSQL | first `database update` may surface provider-only issues | apply to a scratch database before S2; S2's migration depends on this one |
| R2 | Per-request session lookup with no cache | extra database round trip per request | measure in S2; add a short cache if it matters (ADR-04 allows 30 s) |
| R3 | No rate limiting on login/verify | credential stuffing, code brute force | S2, before public exposure |
| R4 | 2FA gaps (no enrolment) | an admin cannot sign in | decide PA-08 before the first admin account |
| R5 | `Auth:SecretEncryptionKey` in configuration | losing it makes stored TOTP secrets unreadable | record the key in the deploy secret store |
| R6 | CSRF token is session-scoped, not per-request | standard double-submit limit | accept; revisit if the SPA needs rotation |

## 10. Exact instructions for S2

## 11. Phase 5.1 update (read this before S2)

| Item | Change |
|---|---|
| Routes | **+2**: `POST /auth/2fa/setup`, `POST /auth/2fa/enable` → S1 has **22**; official total **185** |
| Schema | one column: `user_accounts.two_factor_last_used_step`; the S1 migration was regenerated because no database had it |
| Tests | **133 passed** with a database; **121 passed** without one (`--filter Category!=Database`) |
| Defect fixed | **F0 (critical)**: `AuthorizationBehavior` was never registered, so permission checks did not run. It is registered now, before validation |
| 2FA bootstrap | closed: a privileged account without a factor gets a setup-only session (no role, no permission), enrols, then is challenged |
| Still open | rate limiting (`429`), recovery codes, operator-only admin creation |

Full detail: `phase-5-readiness.md`.

```text
Start Phase 6: implement slice S2 (Companies & vendor onboarding) only.

Read first, in this order:
1. AGENTS.md, docs/handoff/README.md, docs/handoff/phase-5-s1-implementation.md
2. docs/backend/05-decision-resolution.md (S2 owns PA-03 and PA-55…PA-57)
3. docs/backend/04-implementation-slices.md §S2 and docs/backend/04-acceptance-matrix.md §S2 (+ §5 PA rows)
4. docs/backend/04-migration-sequence.md migration 2
5. docs/backend/contracts/companies.md, docs/backend/contracts/files.md (accepted in Phase 5)
6. docs/backend/01-domain-model-companies.md and 01-status-machines.md §11

Before code:
- Apply the S1 migration to a scratch database and record the result (open gap 1).
- Decide the test-database strategy: Testcontainers needs approval to add the package.
- Produce the exact-path change plan AGENTS.md requires.

Scope:
- 7 tables + the sessions.active_company_id column (A-6), one migration CompaniesAndMembership.
- 15 routes: the 11 baseline + PA-03 reopen + PA-55…PA-57 files.
- Vendor mode in POST /account/switch-role, validated against an active membership.
- File uploads: private storage adapter, MIME/size allow-list, scan state, ownership re-check.
- Rate limiting on the auth routes (S1 gap 4).

Rules:
- Reuse the S1 ports and the authorization behavior; do not introduce a second pattern.
- No table from S3+; no cross-slice handler calls.
- Keep INV-02 (foreign row → 404), INV-03 (never trust companyId from the request), INV-04 (one owner).

Quality gate: 0 warnings, 0 errors; the 115 S1 tests plus the new S2 tests pass; migration
consistency checked; git status shows only the planned files.

Finish with docs/handoff/phase-6-s2-companies.md, append it to docs/handoff/README.md,
commit as feat(backend): implement slice s2, then stop and wait for "start S3".
```
