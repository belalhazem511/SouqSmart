# Contract — Authentication & accounts (17 routes)

Owner module: `01-domain-model-authentication.md`, `01-domain-model-customers.md`, `01-domain-model-proposed-additions.md` (`CompanyMembership`).
Transport-neutral (OD-41 open): "session" below means *the authenticated identity established by whatever transport Phase 3 chooses*. No cookie or token header is specified.

Entities: `UserAccount`, `Role`, `UserRole`, `Session`, `VerificationToken`, `CustomerProfile`, `BusinessProfile`, `CompanyMembership`, `Company`, `AuditLog`.

Shared DTOs:

- `AuthResultDto` — `{ user: IdentityDto, session: SessionDto, links: { verifyEmail?: true, twoFactorRequired?: true } }`
- `IdentityDto` — `{ id, email, displayName, roles: string[], activeMode: "Customer"|"Vendor", emailVerified: bool, twoFactorEnabled: bool, company?: { id, nameEn, nameAr, status } }`
- `SessionDto` — `{ sessionId, issuedAt, expiresAt, activeMode }` (never contains a credential)
- `ProfileDto` — `{ id, email, displayName, phone, preferredLocale, customer?: CustomerProfileDto, business?: BusinessProfileDto, createdAt }`

---

#### `POST /auth/register`

| Field | Value |
|---|---|
| Purpose | Register an individual, business or vendor account |
| Access | `anonymous` |
| Request | `RegisterRequest` — `email`, `password` (min 8, no composition rule beyond length + breach check), `displayName`, `phone?`, `accountType: "Individual"\|"Business"\|"Vendor"`, `preferredLocale: "ar"\|"en"`, `company?: { nameEn, nameAr, companyTypeId, taxId?, commercialRegister? }`, `acceptTerms: true`, `guardian?: { name, contact, consentReference }` (**TBD(OD-04)** — required only for under-18 when policy is approved; otherwise the field is rejected) |
| Response | `201 AuthResultDto` with `links.verifyEmail = true`; **no session is issued** before email verification |
| Status codes | `201`, `400`, `409`, `429`, `403` |
| Error codes | `VALIDATION_ERROR`, `EMAIL_ALREADY_REGISTERED`, `POLICY_TBD` (guardian consent not approved), `RATE_LIMITED` |
| Page / sort / filter | n/a |
| Idempotency | Not keyed; uniqueness of normalized email is the guard (INV-04 family) |
| Transitions | `UserAccount`: `Draft → PendingVerification`; a `Vendor` also creates `Company` `— → Draft` + `CompanyMembership` `Owner` (INV-04) |
| Entities touched | `UserAccount` (create), `VerificationToken` (create), `Role`/`UserRole` (assign default), `CustomerProfile`/`BusinessProfile` (create), `Company` + `CompanyMembership` (vendor), `AuditLog` |
| INV / RACE | INV-01, INV-04, INV-05 (no privileged role at register); RACE-18 (no role granted from input) |

Notes: `accountType` never grants a role by itself — a `Vendor` gets `vendor` only after company approval. Email is stored lowercase-trimmed and unique. The response must not reveal whether the email existed on a *later* resend (see `resend-code`).

---

#### `POST /auth/login`

| Field | Value |
|---|---|
| Purpose | Authenticate by email and password |
| Access | `anonymous` |
| Request | `LoginRequest` — `email`, `password`, `requestedMode?: "Customer"\|"Vendor"` |
| Response | `200 AuthResultDto`; for an admin without a second factor: `200` with `links.twoFactorRequired = true` and **no session** |
| Status codes | `200`, `400`, `401`, `403`, `409`, `423`, `429` |
| Error codes | `INVALID_CREDENTIALS`, `EMAIL_NOT_VERIFIED`, `ACCOUNT_SUSPENDED`, `TWO_FACTOR_REQUIRED`, `COMPANY_NOT_ACTIVE` (requested `Vendor` mode on a non-approved company), `ROLE_SWITCH_NOT_PERMITTED`, `RATE_LIMITED` |
| Page / sort / filter | n/a |
| Idempotency | Not keyed; a second successful login creates an additional `Session` (multi-device) |
| Transitions | `UserAccount`: `Active` (unchanged); `Session`: `— → Active`; failed attempts increment a lockout counter (5 failures → `423` for 15 min, configuration) |
| Entities touched | `UserAccount` (read, `LastLoginAt`), `Session` (create), `UserRole` (read), `CompanyMembership` (read), `AuditLog` |
| INV / RACE | INV-05, INV-06; RACE-18 (mode validated against current roles every request) |

Notes: identical `401 INVALID_CREDENTIALS` for unknown email and wrong password (no enumeration). `ACCOUNT_SUSPENDED` is returned only after a correct password. `requestedMode` is a *request*, not an authorization: a user without an active vendor membership gets `403 ROLE_SWITCH_NOT_PERMITTED`.

---

#### `POST /auth/google`

| Field | Value |
|---|---|
| Purpose | Google authentication / account link |
| Access | `anonymous` (or `customer` to link an existing account) |
| Request | `GoogleAuthRequest` — `idToken`, `requestedMode?`, `acceptTerms?: true` (required only when the call creates an account) |
| Response | `200 AuthResultDto`; `201 AuthResultDto` when a new account was created |
| Status codes | `200`, `201`, `400`, `401`, `403`, `409`, `429` |
| Error codes | `VALIDATION_ERROR`, `INVALID_CREDENTIALS` (token invalid/audience mismatch), `EMAIL_NOT_VERIFIED`, `ACCOUNT_SUSPENDED`, `TWO_FACTOR_REQUIRED` (admin), `ROLE_SWITCH_NOT_PERMITTED`, `RATE_LIMITED` |
| Page / sort / filter | n/a |
| Idempotency | Provider token is single-use; repeat call with the same token fails at the provider, not here |
| Transitions | `Session`: `— → Active`; new account: `UserAccount` `— → Active` with `EmailVerifiedAt` set from the verified provider claim |
| Entities touched | `UserAccount` (read/create), `UserRole`, `Session`, `AuditLog` |
| INV / RACE | INV-01, INV-05; linking requires the same verified email (no takeover), audited |

Notes: a Google identity matching an existing password account **links** only when the provider asserts `email_verified`; otherwise `409 EMAIL_ALREADY_REGISTERED` with instructions to sign in with the password first. An admin account can never be created through Google (privileged roles are granted, never self-service).

---

#### `POST /auth/verify-email`

| Field | Value |
|---|---|
| Purpose | Verify email with the emailed code |
| Access | `anonymous` (the code is the credential) |
| Request | `VerifyEmailRequest` — `email`, `code` (6 digits) |
| Response | `200 AuthResultDto` (a session **is** issued here) |
| Status codes | `200`, `400`, `404`, `409`, `429` |
| Error codes | `VALIDATION_ERROR`, `CODE_INVALID_OR_EXPIRED`, `NOT_FOUND` (no pending verification), `RATE_LIMITED` |
| Page / sort / filter | n/a |
| Idempotency | Code consumption is a conditional `Pending → Used` update; a replay returns `400 CODE_INVALID_OR_EXPIRED` |
| Transitions | `UserAccount`: `PendingVerification → Active`; `VerificationToken`: `Pending → Used` |
| Entities touched | `UserAccount`, `VerificationToken`, `Session` (create), `AuditLog` |
| INV / RACE | INV-01; RACE for double-submit handled by the conditional token update (single use) |

Notes: attempts are capped per token (5) then the token is invalidated; `resend-code` is required to continue.

---

#### `POST /auth/resend-code`

| Field | Value |
|---|---|
| Purpose | Resend the verification code |
| Access | `anonymous` |
| Request | `ResendCodeRequest` — `email`, `purpose: "EmailVerification"` |
| Response | `202 Accepted` with empty body |
| Status codes | `202`, `400`, `429` |
| Error codes | `VALIDATION_ERROR` (unknown purpose), `RATE_LIMITED` |
| Page / sort / filter | n/a |
| Idempotency | Naturally idempotent per window; one active token per `(user, purpose)` — a new one supersedes the old |
| Transitions | `VerificationToken`: previous `Pending → Superseded`, new `— → Pending` |
| Entities touched | `VerificationToken`, `AuditLog` |
| INV / RACE | INV-01 |

Notes: **always `202`**, even for an unknown or already-verified email — this route must not be an enumeration oracle. Limit: 3 per 15 min per email + per IP.

---

#### `POST /auth/forgot-password`

| Field | Value |
|---|---|
| Purpose | Start password recovery |
| Access | `anonymous` |
| Request | `ForgotPasswordRequest` — `email` |
| Response | `202 Accepted` with empty body |
| Status codes | `202`, `400`, `429` |
| Error codes | `VALIDATION_ERROR`, `RATE_LIMITED` |
| Page / sort / filter | n/a |
| Idempotency | Per window; new token supersedes the old |
| Transitions | `VerificationToken`: `— → Pending` (`PasswordReset`); previous `Pending → Superseded` |
| Entities touched | `VerificationToken`, `AuditLog` |
| INV / RACE | INV-01 |

Notes: always `202` (no enumeration). Token TTL 30 min, single use. Sending is outboxed (OD-38), so a failure to email never leaks as a `5xx`.

---

#### `POST /auth/reset-password`

| Field | Value |
|---|---|
| Purpose | Reset the password with a recovery code |
| Access | `anonymous` |
| Request | `ResetPasswordRequest` — `email`, `code`, `newPassword` |
| Response | `204 No Content` |
| Status codes | `204`, `400`, `409`, `429` |
| Error codes | `VALIDATION_ERROR`, `CODE_INVALID_OR_EXPIRED`, `RATE_LIMITED` |
| Page / sort / filter | n/a |
| Idempotency | Token single use (conditional `Pending → Used`) |
| Transitions | `VerificationToken`: `Pending → Used`; **all `Session` rows: `Active → Revoked`** (`RevokedReason = "PasswordReset"`) |
| Entities touched | `UserAccount` (password hash), `VerificationToken`, `Session`, `AuditLog` |
| INV / RACE | INV-05, INV-06; revocation takes effect on the next request (RACE-18) |

Notes: revoking every session is mandatory and is the reason this route is not merely an update. The password hash is never returned or logged.

---

#### `POST /auth/2fa/setup`

| Field | Value |
|---|---|
| Purpose | Start second-factor enrolment for the caller (accepted PA-08, minimum form) |
| Access | any authenticated caller, for **its own** account only |
| Request | none |
| Response | `200` — `{ secret, otpAuthUri }`; the secret is shown **once** |
| Status codes | `200`, `401`, `409` |
| Error codes | `UNAUTHORIZED`, `TWO_FACTOR_ALREADY_ENABLED` |
| Page / sort / filter | n/a |
| Idempotency | Not keyed. A repeat call before enabling replaces the pending secret; after enabling it is `409` |
| Transitions | `UserAccount`: `TwoFactorEnabled=false`, secret stored protected |
| Entities touched | `UserAccount`, `AuditLog` |
| INV / RACE | INV-05; the route never accepts an account id, so a caller cannot enrol for someone else |

A privileged account without an enabled factor signs in with a **setup-only session**: `activeRole = "TwoFactorSetup"`, no roles, no permissions. The only routes such a session may call are this one and `enable`.

#### `POST /auth/2fa/enable`

| Field | Value |
|---|---|
| Purpose | Confirm the first code, enable the second factor, and issue the recovery codes (accepted PA-09) |
| Access | the caller's setup-only or normal session |
| Request | `{ code }` (TOTP, 6 digits) |
| Response | `200` — `{ recoveryCodes: string[] }` (10 codes, shown **once**, `Cache-Control: no-store`); every session of the user is revoked |
| Status codes | `200`, `400`, `401`, `409` |
| Error codes | `VALIDATION_ERROR`, `TWO_FACTOR_INVALID`, `TWO_FACTOR_ALREADY_ENABLED` |
| Page / sort / filter | n/a |
| Idempotency | A code is accepted once per 30-second step; a second call is `409` |
| Transitions | `UserAccount.TwoFactorEnabled = true`; sessions `Active → Revoked` (`TwoFactorEnrolled`); `TwoFactorRecoveryCode`: the previous set is **deleted** and 10 new rows are inserted |
| Entities touched | `UserAccount`, `Session`, `TwoFactorRecoveryCode`, `AuditLog` |
| INV / RACE | INV-05, INV-06 |

#### `POST /auth/recover-2fa`

| Field | Value |
|---|---|
| Purpose | Sign in with one recovery code instead of the authenticator |
| Access | `anonymous`, bound to a pending login challenge (the password is already verified) |
| Request | `{ challengeId, recoveryCode }` |
| Response | `200 AuthResultDto` + session cookie |
| Status codes | `200`, `400`, `401`, `429` |
| Error codes | `VALIDATION_ERROR`, `CODE_INVALID_OR_EXPIRED`, `TWO_FACTOR_INVALID`, `ACCOUNT_SUSPENDED`, `RATE_LIMITED` |
| Idempotency | Each code is single use, consumed by one conditional `UPDATE`; a concurrent second call loses |
| Transitions | `TwoFactorRecoveryCode.ConsumedAt` set; **all `Session` rows `Active → Revoked`** (`TwoFactorRecovered`); one new session |
| Entities touched | `TwoFactorRecoveryCode`, `Session`, `UserAccount` (last login), `AuditLog` |
| INV / RACE | INV-05, INV-06 |

Notes: an unknown, expired or used challenge and a wrong, used or unknown code give the same `401 TWO_FACTOR_INVALID` / `400 CODE_INVALID_OR_EXPIRED`, so the route is not an enumeration oracle. The remaining unused codes stay valid; enabling 2FA again rotates the whole set. The audit entry records `TwoFactorRecovered` with the number of codes left and never a code or a hash.

Recovery codes are issued by this route. An operator reset remains possible for a lost authenticator **and** a lost code set; see `docs/operations/admin-bootstrap.md`.

#### `POST /auth/verify-2fa`

| Field | Value |
|---|---|
| Purpose | Verify the admin second factor and complete login |
| Access | `anonymous` + a pending-2FA challenge from `/auth/login` |
| Request | `VerifyTwoFactorRequest` — `challengeId`, `code` (TOTP 6 digits at 30 s step, one step of drift) |
| Response | `200 AuthResultDto` (the privileged session) |
| Status codes | `200`, `400`, `401`, `409`, `423`, `429` |
| Error codes | `TWO_FACTOR_INVALID`, `CODE_INVALID_OR_EXPIRED` (challenge expired), `ACCOUNT_SUSPENDED`, `RATE_LIMITED` |
| Page / sort / filter | n/a |
| Idempotency | A TOTP code is accepted once per time step (replay of the same code → `401`); challenge single use |
| Transitions | `Session`: `— → Active` (privileged); failed attempts lock the challenge at 5 |
| Entities touched | `UserAccount` (2FA secret read, `LastUsedStep`), `Session`, `AuditLog` |
| INV / RACE | **INV-05** — a privileged session is impossible without this step |

Notes: invariant INV-05 is enforced by the login handler and by an authorization policy, not by the UI. The challenge id is opaque and bound to the user; it is never a session.

---

#### `POST /auth/logout`

| Field | Value |
|---|---|
| Purpose | End the current session |
| Access | `customer` / `vendor` / `admin` (any authenticated) |
| Request | `LogoutRequest` — `allDevices?: bool` (default `false`) |
| Response | `204 No Content` |
| Status codes | `204`, `401` |
| Error codes | `UNAUTHORIZED` |
| Page / sort / filter | n/a |
| Idempotency | Idempotent: logging out an already-revoked session is `204` |
| Transitions | `Session`: `Active → Revoked` (`RevokedReason = "Logout"`), or all sessions when `allDevices` |
| Entities touched | `Session`, `AuditLog` |
| INV / RACE | INV-06; revocation is effective on the next request (RACE-18) |

---

#### `GET /auth/me`

| Field | Value |
|---|---|
| Purpose | Current identity, roles and company context |
| Access | `customer` / `vendor` / `admin` / `staff` |
| Request | none |
| Response | `200 IdentityDto` + `permissions: string[]` (derived capability tokens for UI gating) |
| Status codes | `200`, `401` |
| Error codes | `UNAUTHORIZED`, `ACCOUNT_SUSPENDED` |
| Page / sort / filter | n/a |
| Idempotency | safe |
| Transitions | none |
| Entities touched | `UserAccount`, `UserRole`, `CompanyMembership`, `Company` (read) |
| INV / RACE | INV-06, INV-02, INV-03; RACE-18 (revalidated per request) |

Notes: `permissions` is advisory for rendering; every route re-checks server-side. Cache: `private, no-store`.

---

#### `GET /account/profile`

| Field | Value |
|---|---|
| Purpose | View the caller's profile |
| Access | `customer` / `business` / `vendor` |
| Request | none |
| Response | `200 ProfileDto` (includes `customer` or `business` sub-object; never company financial fields) |
| Status codes | `200`, `401`, `404` |
| Error codes | `UNAUTHORIZED`, `NOT_FOUND` |
| Page / sort / filter | n/a |
| Idempotency | safe |
| Transitions | none |
| Entities touched | `UserAccount`, `CustomerProfile`, `BusinessProfile`, `Address` (count only) |
| INV / RACE | INV-07 (own row only) |

---

#### `PATCH /account/profile`

| Field | Value |
|---|---|
| Purpose | Update the caller's profile |
| Access | `customer` / `business` / `vendor` |
| Request | `UpdateProfileRequest` — any of `displayName`, `phone`, `preferredLocale`, `customer?: { fullNameAr, fullNameEn, birthDate? }`, `business?: { companyNameAr, companyNameEn, taxId, industry? }`; email and roles are **not** patchable here |
| Response | `200 ProfileDto` + `ETag` |
| Status codes | `200`, `400`, `401`, `403`, `412`, `428` |
| Error codes | `VALIDATION_ERROR`, `CONCURRENCY_CONFLICT`, `PRECONDITION_REQUIRED` |
| Page / sort / filter | n/a |
| Idempotency | Naturally idempotent |
| Transitions | none (profile edits are not state) |
| Entities touched | `UserAccount`, `CustomerProfile`/`BusinessProfile`, `AuditLog` |
| INV / RACE | INV-07; `If-Match` optional here (last-write-wins acceptable, doc §8) |

Notes: changing email is a separate verified flow, deliberately not in the registry (flagged in `02-proposed-additions.md`). Guardian/consent fields are `TBD(OD-04)`.

---

#### `POST /account/switch-role`

| Field | Value |
|---|---|
| Purpose | Switch the authorized buyer/seller mode |
| Access | `customer` + `vendor` (must hold both) |
| Request | `SwitchRoleRequest` — `mode: "Customer"\|"Vendor"`, `companyId?` (only to disambiguate **among companies the caller already belongs to**; never an authorization input) |
| Response | `200 AuthResultDto`-lite — `{ sessionId, activeMode, company?: { id, nameEn, nameAr, status, roles: string[] } }` |
| Status codes | `200`, `400`, `401`, `403`, `409` |
| Error codes | `ROLE_SWITCH_NOT_PERMITTED`, `MEMBERSHIP_REQUIRED`, `COMPANY_NOT_ACTIVE` |
| Page / sort / filter | n/a |
| Idempotency | Idempotent (switching to the current mode is a no-op `200`) |
| Transitions | `Session.ActiveMode` server-side state only |
| Entities touched | `Session`, `CompanyMembership`, `Company`, `AuditLog` |
| INV / RACE | **INV-03, INV-06** — mode is server state, revalidated per request; RACE-18 (membership revoked mid-flight → `403`) |

Notes: this route is the only sanctioned way to obtain vendor context. A client-sent `companyId` that the caller is not a member of returns `403 MEMBERSHIP_REQUIRED`, not `404`, because the caller is legitimately allowed to ask.

---

#### `POST /account/deactivate`

| Field | Value |
|---|---|
| Purpose | Deactivate (not delete) an account |
| Access | `customer` / `business` / `vendor` |
| Request | `DeactivateAccountRequest` — `reason?`, `password` (re-authentication) |
| Response | `202 Accepted` — `{ status: "Deactivated", graceEndsAt }` |
| Status codes | `202`, `400`, `401`, `403`, `409` |
| Error codes | `INVALID_CREDENTIALS`, `ACCOUNT_DEACTIVATION_BLOCKED` (owner with an open vendor obligation, open order, or unsettled balance), `POLICY_TBD` (retention/anonymisation period, **TBD(OD-04)**) |
| Page / sort / filter | n/a |
| Idempotency | Idempotent while already `Deactivated` (`202`) |
| Transitions | `UserAccount`: `Active → Deactivated`; every `Session`: `Active → Revoked`; `CompanyMembership`: `Active → Suspended` (not deleted) |
| Entities touched | `UserAccount`, `Session`, `CompanyMembership`, `AuditLog` |
| INV / RACE | INV-04 (an owner must transfer ownership first), INV-07, INV-21 family |

Notes: **no row is deleted.** Order/finance history stays readable to admin. The anonymisation period after deactivation is `TBD(OD-04)` and is configuration — the contract fixes only `graceEndsAt` as a field. A vendor owner must transfer ownership or the company must be archived first (`ACCOUNT_DEACTIVATION_BLOCKED`).

---

## Rate limits (implemented, Phase 5.2)

Two token buckets guard the credential routes: `register`, `login`, `google`, `verify-email`,
`resend-code`, `forgot-password`, `reset-password`, `verify-2fa`, `recover-2fa`, `2fa/setup` and
`2fa/enable`.

| Bucket | Partition | Default | Implemented in |
|---|---|---|---|
| Address | SHA-256 of `Connection.RemoteIpAddress` | 5 per minute, burst 10 | `AuthIpRateLimitMiddleware` |
| Account | session user id when authenticated, otherwise the `email` in the body, **per endpoint** | 5 per minute, burst 10 | endpoint metadata `auth-account` |

The policies below cover the rest of the API; the credential buckets above stay the strictest.

- Rejection: `429` with `{ statusCode: 429, code: "RATE_LIMITED", errorMessage }` in the caller's
  locale, a `Retry-After` header in seconds, and `Cache-Control: no-store`. The body is identical
  whether or not the account exists.
- `X-Forwarded-For` is **ignored** unless `RateLimits:TrustForwardedFor=true`, and that is only
  correct behind a proxy that overwrites the header.
- Configuration, never a literal in a handler: `RateLimits:Enabled`,
  `RateLimits:TrustForwardedFor`, `RateLimits:Ip:{Burst,TokensPerMinute}` and
  `RateLimits:Account:{Burst,TokensPerMinute}`.
- `GET /auth/me` and `POST /auth/logout` are not limited.
- Counters are in memory, so a limit is per instance (ADR-13). A shared counter is future work.

### The non-credential policies (added in S5 hardening)

Every other route is covered too, so a public deployment cannot be flooded through the catalog.
The same envelope and `Retry-After` apply.

| Policy | Routes | Partition | Default |
|---|---|---|---|
| `catalog-search` | `GET /search`, `POST /products/compare` | address | 60 per minute, burst 120 |
| `catalog-read` | public catalog reads: products, categories, brands, companies, `POST /compatibility/check` | address | 300 per minute, burst 600 |
| `authenticated-write` | vendor catalog writes and imports, brand/category requests | session user id, else address | 120 per minute, burst 240 |
| global fallback | every route without a named policy | session user id, else address | 600 per minute, burst 1200 |

`RateLimits:CatalogRead`, `:CatalogSearch`, `:Writes` and `:Fallback` take `{Burst, TokensPerMinute}`.
`GET /api/v1/health` and `/api/v1/health/ready` are exempt from the fallback, so a throttled client
can never make the platform look unhealthy. The fallback is partitioned per caller: one busy client
cannot throttle everyone else.

**Debt for S6:** payment webhooks must get their own policy (per provider, high ceiling, never
block a verified event — queue instead), and the limiter counters are still in memory, so a
multi-instance deployment needs a shared store.
- **Known divergence:** `02-api-contract.md` §9 fixes per-route quotas (for example "3 per 15 min"
  for `resend-code`). One pair of buckets now covers all of them at 5/min with a burst of 10, and
  the numbers are configuration. Route-specific quotas are deferred; the number above is the one
  in force, and it is not more permissive than §9 for `login`.
