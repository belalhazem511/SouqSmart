# Domain model — Authentication

Spec module: Authentication · Entities: **5** · Slice: **S1 Identity & platform** · Owner: platform
Cross-refs: `01-domain-model.md` (conventions), `01-status-machines.md` (company application, not user), `open-decisions.md` (OD-18 entity model closed; OD-41 transport open).

```mermaid
erDiagram
    UserAccount ||--o{ Session : owns
    UserAccount ||--o{ UserRole : has
    Role ||--o{ UserRole : grants
    UserAccount ||--o{ VerificationToken : receives
    UserAccount ||--o| CustomerProfile : profile
    UserAccount ||--o{ CompanyMembership : member_of
```

## UserAccount (`user_accounts`)

One login identity for individual, business and vendor users. Roles are assigned through `UserRole`; `AccountType` is only the onboarding intent and is never used for authorization.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | Guid v7 |
| Email | varchar(320) | no | UQ | — | Unique on `lower(email)`; trimmed |
| EmailVerifiedAt | timestamptz | yes | — | null | Set only by a consumed verification token |
| PasswordHash | varchar(512) | yes | — | null | Null for Google-only accounts |
| FirstName | varchar(100) | no | — | — | Not translated |
| LastName | varchar(100) | no | — | — | Not translated |
| Phone | varchar(32) | yes | UQ | null | E.164; partial unique where not null |
| PhoneVerifiedAt | timestamptz | yes | — | null | |
| PreferredLanguage | varchar(2) | no | — | `ar` | Check `ar`/`en` |
| AccountType | varchar(20) | no | IX | `Individual` | `Individual`, `Business`, `Vendor`; onboarding only |
| IsActive | boolean | no | IX | `true` | False after deactivation |
| DeactivatedAt | timestamptz | yes | — | null | Account deletion/erasure policy is OD-04; no hard delete |
| TwoFactorEnabled | boolean | no | — | `false` | Mandatory for Admin/Super Admin (enforced in auth) |
| TwoFactorSecretEncrypted | varchar(512) | yes | — | null | Encrypted at rest with the app key; never logged |
| TwoFactorRecoveryCodesHash | jsonb | yes | — | null | Hashes only |
| FailedLoginCount | int | no | — | `0` | Reset on success |
| LockoutUntil | timestamptz | yes | — | null | |
| LastLoginAt | timestamptz | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | Common columns |
| CreatedBy / UpdatedBy | uuid | yes | FK→UserAccount | null | System/seed rows may be null |

Constraints and indexes: unique `(email)` case-insensitive; unique `(phone)` where not null; index `(account_type)`, `(is_active)`; check `preferred_language in ('ar','en')`.

Ownership and access: platform-owned identity. A user reads/updates own profile fields; Admin reads all and may deactivate; Super Admin manages roles. Password hash, 2FA secret and recovery hashes are never returned by any API.

## Role (`roles`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Code | varchar(40) | no | UQ | — | `Customer`, `BusinessBuyer`, `Vendor`, `Admin`, `SuperAdmin`, `ServiceProvider` |
| NameAr / NameEn | varchar(100) | no | — | — | Display only |
| DescriptionAr / DescriptionEn | varchar(300) | yes | — | null | |
| IsSystem | boolean | no | — | `true` | System roles cannot be deleted |
| CreatedAt | timestamptz | no | — | — | |

Constraints: unique `code`; check code is a known value (Phase 5 may keep this in code only).

Access: every authenticated user reads the role catalogue; only Super Admin creates/updates roles. No role row is hard-deleted.

## UserRole (`user_roles`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| UserId | uuid | no | FK→UserAccount | — | Cascade restrict |
| RoleId | uuid | no | FK→Role | — | |
| AssignedAt | timestamptz | no | — | now | |
| AssignedBy | uuid | yes | FK→UserAccount | null | Null for seed |
| ExpiresAt | timestamptz | yes | — | null | Optional temporary grant |

Constraints: unique `(user_id, role_id)`; index `(role_id)`.

Access: user reads own; Admin reads all; Super Admin writes.

## Session (`sessions`)

Server-side session/refresh record. The **transport** (httpOnly cookie vs JWT access + refresh) is deferred to Phase 3 (OD-41); this shape supports both by storing only a hash of the session/refresh secret.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| UserId | uuid | no | FK→UserAccount | — | |
| TokenHash | varchar(128) | no | UQ | — | SHA-256 of the cookie/refresh secret; never the secret |
| ActiveRole | varchar(40) | yes | — | null | Last selected role for buyer/seller switching; revalidated against roles on use |
| CreatedAt | timestamptz | no | — | now | |
| LastSeenAt | timestamptz | yes | — | null | |
| ExpiresAt | timestamptz | no | IX | — | Absolute expiry |
| RevokedAt | timestamptz | yes | — | null | |
| RevokedReason | varchar(200) | yes | — | null | `logout`, `password_change`, `admin_revoke` |
| IpHash | varchar(64) | yes | — | null | Hashed, not raw |
| UserAgent | varchar(512) | yes | — | null | Truncated |

Constraints: unique `(token_hash)`; index `(user_id, expires_at)`; index `(expires_at)` for cleanup.

Access: user reads/revokes own sessions; Admin revokes any; Super Admin for staff. Session rows are never deleted by business code; cleanup job removes expired rows after a retention window (Phase 3).

## VerificationToken (`verification_tokens`)

One table for all short-lived tokens, distinguished by purpose.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| UserId | uuid | no | FK→UserAccount | — | |
| Purpose | varchar(30) | no | IX | — | `EmailVerification`, `PasswordReset`, `EmailChange`, `PhoneVerification` |
| TokenHash | varchar(128) | no | UQ | — | Hash only |
| ExpiresAt | timestamptz | no | — | — | |
| ConsumedAt | timestamptz | yes | — | null | Single use |
| Attempts | int | no | — | `0` | Max attempts enforced in handler |
| CreatedAt | timestamptz | no | — | now | |

Constraints: unique `(token_hash)`; index `(user_id, purpose)`; expired/consumed tokens rejected.

Access: never listed through an API. Consumed only by the verification/reset endpoints using the raw token from the email link.

## Module access matrix

| Entity | Anonymous | Customer / Business | Vendor | Admin | Super Admin | Service provider |
|---|---|---|---|---|---|---|
| UserAccount | register only | R/W own (except security fields) | R/W own | R all, W status | R/W | R/W own |
| Role | — | R | R | R | R/W | R |
| UserRole | — | R own | R own | R | R/W | R own |
| Session | — | R/W own | R/W own | R all, W revoke | R/W | R/W own |
| VerificationToken | consume (raw token) | consume | consume | — | — | — |

Security notes: no raw token or secret is stored; 2FA is required for admin roles at authorization time, not only in the UI; role switching never trusts a client-supplied role id.
