# Admin bootstrap — creating and protecting the first administrator

**Audience:** the operator (platform owner) who provisions the first Admin account.
**Scope:** S1 (identity and platform). Nothing here is a public API route.
**Status:** operational procedure. It changes no code and no schema.

> This document contains **no credentials and no secrets**. Values marked `<...>` come from the
> secret store (or the shell) at the time of the operation and are never written down.

---

## 1. What may and may not exist

| Rule | Reason |
|---|---|
| There is **no** public admin-registration endpoint, and none may be added | a public route that mints privileged accounts is an unauthenticated escalation |
| An Admin is a normal verified `user_accounts` row plus a `user_roles` row | the role grant is the only privileged step, and it is an operator action |
| The operator never sets a password hash by hand | the hash format is owned by the application; a hand-made hash drifts from PBKDF2 policy |
| The second factor is mandatory for a privileged role (INV-05) | a stolen password alone must not reach an admin session |
| Every step is recorded in `audit_logs` (`AdminRoleGranted`, `TwoFactorEnabled`) | the grant must be attributable |

## 2. Prerequisites

1. The API is deployed and `/api/v1/health/ready` answers `200`.
2. The operator has an interactive session with the database **as the migration role** (the only
   role that may write `user_roles`), and a separate session as an ordinary admin-console user for
   the HTTP steps.
3. `Auth:SecretEncryptionKey` is set for the environment (32 bytes, base64) and is stored in the
   secret manager, not in the repository. Without it, 2FA enrolment cannot protect a secret.

## 3. Provision the account (one time)

**Step 1 — the person registers through the public flow.** `POST /api/v1/auth/register` with the
real address, then `POST /api/v1/auth/verify-email` with the code from the mailbox. The account is
now `Active` and verified, with the `Customer` role only. No privilege exists yet.

**Step 2 — the operator checks the row before granting:**

```sql
SELECT id, email, status, email_verified_at, two_factor_enabled
FROM user_accounts
WHERE email = '<the admin e-mail>';          -- exactly one row, status = Active, verified
```

**Step 3 — the operator grants the role inside one transaction, with the reason recorded:**

```sql
BEGIN;

INSERT INTO user_roles (id, user_id, role_id, created_at)
SELECT gen_random_uuid(), u.id, r.id, now()
FROM user_accounts u
CROSS JOIN roles r
WHERE u.email = '<the admin e-mail>'
  AND r.code = 'Admin'
  AND NOT EXISTS (SELECT 1 FROM user_roles x WHERE x.user_id = u.id AND x.role_id = r.id);

INSERT INTO audit_logs (id, action, entity_type, entity_id, data, created_at)
SELECT gen_random_uuid(), 'AdminRoleGranted', 'UserAccount', u.id::text,
       '{"ticket":"<change or approval reference>"}', now()
FROM user_accounts u
WHERE u.email = '<the admin e-mail>';

COMMIT;
```

The grant is idempotent (`NOT EXISTS`) and touches one row. A second run inserts nothing.

**Step 4 — confirm the grant:**

```sql
SELECT r.code FROM user_roles ur JOIN roles r ON r.id = ur.role_id
JOIN user_accounts u ON u.id = ur.user_id
WHERE u.email = '<the admin e-mail>';        -- Customer, Admin
```

## 4. Establish the password

The password is chosen **by the admin**, never by the operator:

1. The admin uses `POST /api/v1/auth/forgot-password` and `POST /api/v1/auth/reset-password` with
   the code from the mailbox. The new password is typed by the admin, in their own browser.
2. The operator never sees, sends or stores it. There is no shared bootstrap password and no
   "temporary password" column.

If the mailbox is not reachable yet, stop: do not insert a password hash by hand. Fix delivery
first (see the handoff blocker "no email delivery").

## 5. Enrol the second factor

1. The admin signs in with e-mail and password. Because the role is privileged and no factor is
   enrolled, the response contains a **setup-only session**: `activeRole = "TwoFactorSetup"`, no
   roles and no permissions. Every other route answers `403`.
2. `POST /api/v1/auth/2fa/setup` returns `{ secret, otpAuthUri }` **once**. The admin scans the URI
   into the authenticator.
3. `POST /api/v1/auth/2fa/enable` with the current 6-digit code returns
   `{ recoveryCodes: [...] }` — ten single-use codes, shown **once**.
4. The admin stores the codes offline (printed sheet in a safe, or a password manager). The API
   cannot show them again. The setup session ends here; the next sign-in is a normal 2FA sign-in.

A second `2fa/setup` after enrolment answers `409 TWO_FACTOR_ALREADY_ENABLED`.

## 6. Assign further permissions

Permissions are derived from roles, not granted one by one:

| Need | Action |
|---|---|
| Another administrator | repeat §3 for that account, then §4–§5 |
| Support staff (no admin capability) | grant `Staff` the same way; `Staff` holds no admin permission (A-9) |
| Revoke a privilege | `DELETE FROM user_roles WHERE user_id = '<id>' AND role_id = (SELECT id FROM roles WHERE code = 'Admin');` and revoke the sessions in the same statement batch (§7) |
| Role change without waiting for expiry | revoking the sessions is required; a live session revalidates roles on the next request (INV-06) |

## 7. Protect, rotate and revoke

| Risk | Control |
|---|---|
| The operator session is stolen | use a named operator account, MFA on the database console, and an allow-listed network path; never run §3 from a shared shell |
| The grant is silent | the `audit_logs` row in the same transaction; review `AdminRoleGranted` weekly |
| The admin leaves | remove the `user_roles` row **and** `UPDATE sessions SET revoked_at = now(), revoked_reason = 'RevokedByUser' WHERE user_id = '<id>' AND revoked_at IS NULL;` |
| A recovery code leaks | enabling 2FA again rotates the whole set; or clear the factor (below) |
| The encryption key rotates | secrets protected with the old key cannot be read; re-enrol the factor for every admin after a key rotation |

## 8. Recover access when the authenticator (and the codes) are lost

Only an operator can do this, and only after identity verification out of band (call-back to the
number on file, plus a second approver).

```sql
BEGIN;

UPDATE user_accounts
SET two_factor_enabled = false,
    two_factor_secret_encrypted = NULL,
    two_factor_last_used_step = NULL
WHERE email = '<the admin e-mail>';

DELETE FROM two_factor_recovery_codes
WHERE user_id = (SELECT id FROM user_accounts WHERE email = '<the admin e-mail>');

UPDATE sessions SET revoked_at = now(), revoked_reason = 'TwoFactorRecovered'
WHERE user_id = (SELECT id FROM user_accounts WHERE email = '<the admin e-mail>')
  AND revoked_at IS NULL;

INSERT INTO audit_logs (id, action, entity_type, entity_id, data, created_at)
SELECT gen_random_uuid(), 'TwoFactorResetByOperator', 'UserAccount', id::text,
       '{"approver":"<second approver>","ticket":"<reference>"}', now()
FROM user_accounts WHERE email = '<the admin e-mail>';

COMMIT;
```

Then the admin signs in (setup-only session), repeats §5, and stores a new set of codes.

**Order matters:** clearing the factor while the account still has the `Admin` role means the next
sign-in produces a setup-only session, not an admin session. That is the intended safe state.

## 9. Checklist for a new environment

- [ ] `Auth:SecretEncryptionKey` set from the secret store, 32 bytes
- [ ] `RateLimits` reviewed for the environment (`TokensPerMinute`, `Burst`, `TrustForwardedFor`)
- [ ] first account registered and verified through the public flow
- [ ] `AdminRoleGranted` audit row present
- [ ] 2FA enrolled, ten recovery codes stored offline
- [ ] ordinary staff account created with `Staff`, not `Admin`
- [ ] a refused route checked: an anonymous `GET /api/v1/auth/me` answers `401`
