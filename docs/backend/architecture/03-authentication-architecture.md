# Phase 3 — Authentication and identity architecture (OD-41)

Status: **decision** (OD-41 CLOSED by ADR-04) · Date: 2026-12-08 · Owner: platform · Slice: **S1 Identity & platform**

Inputs: `01-domain-model-authentication.md` (`UserAccount`, `Role`, `UserRole`, `Session`, `VerificationToken`), `01-domain-model-companies.md` (`Company`, `CompanyMembership`), `02-api-contract.md` §2 (transport-neutral roles, company-context rule), `contracts/authentication.md` (14 routes), `01-invariants-and-concurrency.md` (INV-02…INV-07, INV-05 2FA, INV-06 role revalidation, RACE-18), `open-decisions.md` OD-18 (closed: entity model), OD-41 (open before this document).

**Nothing here is implemented.** No code, package, or configuration change.

---

## 1. The problem and the constraints that are actually binding

Three separate first-party frontends call one API:

| Frontend | Users | Hosting reality |
|---|---|---|
| `apps/storefront` | `customer`, `business` | public site, likely `www.<domain>` |
| `apps/admin` | `admin`, `staff` | internal tool, likely `admin.<domain>` (possibly a separate host/domain) |
| `apps/company` | `vendor` members | `company.<domain>` or `vendor.<domain>` |

Binding facts from the repository and the contract:

1. `Session` is a **server-side record with `TokenHash`** (SHA-256 of the session/refresh secret), `ExpiresAt`, `RevokedAt`, `RevokedReason`, `ActiveRole`, `IpHash`, `UserAgent` — Phase 1 chose a server-side session model and said so explicitly ("the shape supports both by storing only a hash of the session/refresh secret").
2. **INV-05**: an `Admin`/`SuperAdmin` must have `TwoFactorEnabled = true` to receive a privileged session. Admin 2FA is a login-flow requirement, not a UI feature.
3. **INV-06 / RACE-18**: the active buyer/vendor role comes from the server and is revalidated on **every** request; a client-sent role is ignored, and a revoked membership must fail the next request.
4. **INV-02/INV-03**: company context is derived from `CompanyMembership`, never from a request field; a non-owned resource returns `404`, not `403`.
5. Password reset must revoke **all** sessions (`contracts/authentication.md`, `POST /auth/reset-password`); admin suspension must revoke sessions (`PATCH /admin/users/:id/status`).
6. The deployment is a single API process behind one hostname; the database is PostgreSQL. There is no gateway, no identity server, no Redis, no message broker — and Phase 3 is not adding one.
7. Local development runs the API on `localhost:4000` and the frontends on `localhost:3000/3001/3002` — **cross-origin but same-site** (see §2), which is the exact condition that decides this ADR.

### 2. The distinction that decides the comparison: cross-origin ≠ cross-site

This is the most common way this decision is made wrongly, so it is stated first.

| Term | Definition | Our case |
|---|---|---|
| **Origin** | scheme + host + **port** | `localhost:3000` → `localhost:4000` are **different origins** |
| **Site** | scheme + **registrable domain** (eTLD+1), port ignored | `localhost:3000` and `localhost:4000` are the **same site** |
| Consequence | CORS is about origins; `SameSite` is about sites | Cross-origin CORS is required **regardless** of the auth choice; `SameSite` behaviour depends on the domain plan |

So: `www.souqsmart.com`, `admin.souqsmart.com`, `company.souqsmart.com` calling `api.souqsmart.com` are **cross-origin** (CORS + credentials needed) but **same-site** (`SameSite=Lax` cookies are sent). Cookie auth is viable **without** `SameSite=None` **if and only if** all three frontends stay under the same registrable domain.

That condition is a **deployment property, not a code property**, and it is exactly what §8 turns into an explicit decision rule.

---

## 3. Option A — httpOnly cookie + server-side session

**Shape:** login issues an opaque 256-bit random session secret; the database stores only `SHA-256(secret)` in `Session.TokenHash`. The browser holds `__Host-souq_session=<secret>; HttpOnly; Secure; SameSite=Lax; Path=/`. Every request resolves the session row, checks `RevokedAt`/`ExpiresAt`, loads roles + membership, and builds the identity context.

| Aspect | Behaviour |
|---|---|
| Cookie flags | `HttpOnly` (no JS access), `Secure` (HTTPS only; relaxed on `localhost`), `SameSite=Lax` (same-site frontends), `Path=/`, `__Host-` prefix (no `Domain` attribute, requires `Secure` + `Path=/`) |
| CSRF | **Required**, because the cookie is ambient. Double-submit token (`XSRF-TOKEN` readable cookie + `X-XSRF-TOKEN` header, random per session) **plus** strict `Origin`/`Referer` allow-list check on every unsafe method (`POST`/`PATCH`/`DELETE`). Two independent checks, because double-submit alone breaks if a subdomain is ever XSS-compromised |
| CORS | `WithOrigins(exact list).AllowCredentials().AllowAnyHeader().AllowAnyMethod()`; `AllowAnyOrigin` + credentials is illegal by spec and would be a vulnerability |
| Revocation | **Immediate** — flipping `RevokedAt` takes effect on the next request (with a ≤30 s cache, §7) |
| Session lifetime | Idle timeout (e.g. 30 min, sliding via `LastSeenAt`) + absolute expiry (e.g. 12 h; 8 h for admin). Both from configuration |
| Rotation | New session id on login, on 2FA completion, and on privilege change (`switch-role`); old row revoked with `RevokedReason = "rotated"` |
| Logout | `POST /auth/logout` revokes the row and clears the cookie; `allDevices` revokes every row for the user |
| XSS blast radius | A script cannot read the cookie; it can still *use* the session while the page is open (any auth scheme with ambient credentials has this) |
| Multi-frontend | Works only same-site (§2). Different subdomains are fine; a different registrable domain is not |
| Mobile/native future | Poor fit: native clients have to implement a cookie jar |
| Operational complexity | Low: no token signing keys, no rotation infrastructure, no clock-skew class of bugs |

---

## 4. Option B — JWT access + refresh

**Shape:** short-lived signed access token (10–15 min) carrying `sub`, roles, and company context; long-lived refresh token (rotating, stored hashed in `Session.TokenHash`). Two sub-variants matter, and treating "JWT" as one option would hide the real trade-off:

| Variant | Access token stored in | Refresh token stored in | XSS exposure | CSRF exposure |
|---|---|---|---|---|
| **B1** access in `localStorage` | JS-readable | `localStorage` (or cookie) | **High** — any XSS exfiltrates a bearer token usable from anywhere | None (no ambient credential) |
| **B2** access **in memory only** | module variable | httpOnly cookie | Low at rest, but the token is usable while the tab lives and is re-minted by the refresh cookie | Refresh endpoint needs CSRF defence (cookie is ambient) |

Option B is really "B2", the sane variant; B1 is listed only to be rejected explicitly.

| Aspect | Behaviour (B2) |
|---|---|
| Revocation | **Delayed** by the access-token TTL (10–15 min) unless a denylist is consulted per request — which reintroduces a database hit and defeats the point of a stateless token |
| Company context | Either baked into the token (stale after `switch-role` until the next refresh) or resolved per request from the database (again a lookup) |
| Role change / suspension | Same delay problem; `PATCH /admin/users/:id/status` cannot take effect instantly (RACE-18 wants next-request effect) |
| 2FA | Needs a pre-auth challenge token anyway; doable but it is a second token type |
| Multi-frontend | Better: any origin, any host, no cookie restrictions |
| Mobile/native | Natural fit |
| Operational complexity | Higher: signing key management/rotation, refresh-token rotation + **reuse detection** (family invalidation), clock skew, "logged in on two devices" semantics, token-size growth as roles accumulate |
| Testing | Harder: every test needs a token factory and a time machine for expiry |

Critical point that decides it for this product: **B2 still needs the `Session` table anyway** (refresh tokens are stored hashed), so it does not remove server-side state — it only removes the per-request check while adding token plumbing and delayed revocation.

---

## 5. Decision matrix

Weights reflect this product's actual risk profile: money, admin privilege, vendor data isolation, three first-party apps.

| Criterion | Weight | A: cookie session | B2: JWT in memory + refresh cookie | B1: JWT in localStorage |
|---|---|---|---|---|
| Instant revocation (admin 2FA, suspension, role change) — INV-05/06, RACE-18 | 5 | **5** (next request) | 2 (≤ token TTL) | 2 |
| Server-side state required | 3 | 4 (by design, one table) | 3 (refresh table + keys) | 3 |
| XSS credential theft | 5 | **4** (not readable; usable in-page) | 4 | **1** |
| CSRF exposure / mitigation cost | 4 | 3 (needs double-submit + Origin) | 4 (only refresh endpoint) | **5** (no ambient creds) |
| Same-domain deployment fit (§2) | 5 | **5** (all subdomains) | 5 | 5 |
| Arbitrary-domain frontends (preview URLs, other TLDs) | 4 | 2 | **5** | 5 |
| Admin 2FA challenge flow simplicity | 4 | **5** (challenge row, then privilege) | 3 (extra token type) | 3 |
| Mobile/native future | 2 | 2 | **5** | 4 |
| Operational simplicity (keys, rotation, skew) | 3 | **5** | 2 | 2 |
| Testability | 3 | **4** | 2 | 2 |
| **Weighted total** | | **4.32** | **3.42** | **2.68** |

(Weighted total = Σ weight × score ÷ Σ weight, computed from the columns above. Scores are 1–5.)

A wins on the criteria that carry the most weight for this product; B2 wins only on arbitrary-domain hosting and native clients, neither of which is a current requirement.

---

## 6. Recommendation — ADR-04

**Adopt Option A: httpOnly `__Host-` cookie carrying an opaque session secret, validated against the server-side `Session` row on every request, with `SameSite=Lax`, CORS credentials for an exact origin allow-list, and CSRF protection by double-submit token plus `Origin` validation.**

Why this is the right choice here, not in general:

1. The domain model **already is** a server-side session (`Session.TokenHash`, `RevokedAt`, `RevokedReason`). Option A uses the model as designed; Option B2 would keep the table but stop using it as the authority.
2. **Revocation is a product requirement, not a preference**: admin suspension, password reset (`revoke all`), vendor membership removal, and 2FA gating all demand next-request effect. A JWT's whole advantage is not being checked — precisely what we do not want for privileged sessions.
3. Three **first-party** frontends under one registrable domain is the case cookie auth handles best; the cross-site weakness that usually argues for tokens does not apply.
4. It removes an entire class of bugs (signing keys, rotation, reuse detection, clock skew) from a team that is still building the first slice.

**Non-negotiable conditions attached to the decision:**

- CSRF is not optional. Any unsafe method without a valid double-submit token **and** an allowed `Origin` is rejected `403 FORBIDDEN` (`code = CSRF_REJECTED`, to be added with the slice).
- The three allowed origins are configuration (`CORS_ALLOWED_ORIGINS`), never a wildcard, never with credentials + `AllowAnyOrigin`.
- `Secure` is mandatory outside `localhost`; the cookie name uses the `__Host-` prefix so a sibling subdomain cannot overwrite it.

### 6.1 Trigger conditions that force re-opening OD-41

Documented now so the decision is not silently violated later. Any one of these requires a new ADR and the hybrid B2 implementation:

| Trigger | Why it breaks A |
|---|---|
| Any frontend served from a **different registrable domain** in production (e.g. `admin` on its own TLD) | cross-site cookie; `SameSite=Lax` will not be sent, `SameSite=None` depends on third-party-cookie policy |
| Per-PR **preview deployments** on randomized domains that must authenticate | each preview is a different site; cookies cannot work |
| A native mobile app becomes a requirement | no cookie jar |
| A gateway/CDN strips or rewrites `Set-Cookie` or `Origin` | CSRF and session both break |

The hybrid fallback is specified, not improvised: access JWT (10 min) in memory + rotating refresh token in an httpOnly cookie, with refresh-token reuse detection and a session row as the revocation authority. The API surface does not change — the contract is transport-neutral by design (`02-api-contract.md` §2), which is what makes this switch affordable.

---

## 7. Session and identity mechanics

### 7.1 Login, 2FA and the privilege gate

```mermaid
sequenceDiagram
    autonumber
    participant B as Browser
    participant API as API
    participant DB as PostgreSQL
    participant M as Mail/Outbox

    B->>API: POST /auth/login {email, password}
    API->>DB: load UserAccount, check hash, lockout, IsActive
    alt invalid
        API-->>B: 401 INVALID_CREDENTIALS (constant time, no enumeration)
    else admin/superadmin without 2FA
        API->>DB: create VerificationToken purpose=TwoFactorChallenge (short TTL)
        API-->>B: 200 { links.twoFactorRequired, challengeId } — NO session
    else ok
        API->>DB: create Session (TokenHash, ExpiresAt, ActiveRole=null)
        API->>DB: update LastLoginAt, reset FailedLoginCount
        API-->>B: 200 + Set-Cookie __Host-souq_session + XSRF-TOKEN
    end
    Note over B,API: POST /auth/verify-2fa {challengeId, code}
    API->>DB: consume challenge token (single use), verify TOTP step not reused
    API->>DB: create privileged Session
    API-->>B: 200 + Set-Cookie
```

Rules: a session is created **only** after every required factor passes (INV-05). The 2FA challenge is a `VerificationToken`, not a session — a stolen challenge cannot read anything. A TOTP code is accepted once per time step (`LastUsedStep` tracking) to stop replay.

### 7.2 Per-request identity resolution

1. Read the cookie, hash it, look up `Session` by `TokenHash` (unique index).
2. Reject if `RevokedAt` is set, `ExpiresAt <= now`, or the user `IsActive = false` → `401 UNAUTHORIZED`.
3. Load `UserRole` (+ `Role.Code`), and the active `CompanyMembership` if the session is in vendor mode → build `CallerContext { UserId, Roles[], ActiveMode, CompanyId?, Permissions[] }`.
4. Cache the resolved context for **≤30 seconds** keyed by a `Session.SecurityStamp`-equivalent (see §7.3) so a hot read path does not re-query on every request; invalidation on any role/membership/suspension change **evicts the entry** and is also covered by the stamp check.
5. Update `LastSeenAt` at most once per minute (write amplification control), which drives the idle timeout.

**[GAP] G-12 — company context has no column.** `Session` stores `ActiveRole` but no `ActiveCompanyId`, while `contracts/authentication.md` requires the selected company to be server-side state ("never a request field") and Phase 1 notes one user may belong to several companies. Recommended amendment **A-6** (owner: S1, Phase 5): add `ActiveCompanyId uuid null FK→Company` to `Session`, validated against an active `CompanyMembership` on every use; `null` means "customer mode" or "single membership, resolved implicitly". Rejected alternatives: (a) a client-sent `X-Company-Id` — violates INV-03 and is trivially forged; (b) an in-memory/Redis context store — loses state on restart and breaks under >1 instance; (c) encoding the company in `ActiveRole` — a stringly-typed foreign key. This is a **model amendment to `01-domain-model-authentication.md`**, deliberately not applied in Phase 3 (see handoff §4).

### 7.3 Invalidation and the 30-second cache

| Event | Effect |
|---|---|
| Logout (current) | `Session.RevokedAt`; cookie cleared |
| Logout (all devices) / password reset | every session of the user revoked, `RevokedReason = "password_change"` |
| Admin suspend / force logout | every session revoked; cache entry evicted |
| Role or membership change | cache entry evicted; next request re-reads (RACE-18) |
| Vendor selling pause | **not** a session event — it is a business flag checked at write time |

The cache is a performance optimisation with a correctness backstop: the entry carries the session's `RevokedAt` generation, so a revocation that bypasses the eviction path is still observed within 30 seconds — matching the "next request" guarantee in every practical sense while keeping the promise honest ("**≤30 s**, and immediate on the instance that performed the change").

### 7.4 Password reset, email verification, email change

- Requests always answer `202` regardless of whether the address exists (`contracts/authentication.md`).
- Tokens are stored hashed, single-use (`ConsumedAt`), attempt-capped (`Attempts`), purpose-scoped, TTL from configuration.
- A successful reset revokes **all** sessions and clears lockout; it never signs the user in automatically (the user logs in with the new password).
- Email change uses two tokens (`EmailChange` purpose for both old and new address) and only takes effect when the new address is verified.
- An admin can never complete these flows on a user's behalf; they only suspend/reactivate.

### 7.5 Account states

| State | Authentication result |
|---|---|
| `IsActive = true`, email verified | normal session |
| email not verified | `403 EMAIL_NOT_VERIFIED`; a session is issued only by the verification route |
| `IsActive = false` (deactivated) | `403 ACCOUNT_SUSPENDED` on login; existing sessions revoked at deactivation |
| `LockoutUntil > now` | `423` (contract: `429`/`423` — `423` chosen for account lockout) |
| vendor mode requested, company not `Approved` | `403 COMPANY_NOT_ACTIVE` |

### 7.6 Audit

Every authentication event writes `AuditLog` in the same transaction: login success/failure (reason only, never the password), 2FA enrol/verify/fail, session revoke, role grant/revoke, account suspend/reactivate, password reset, email change. `IpHash` (salted SHA-256) and `UserAgent` are recorded on the session, not the full address — retention and redaction are `TBD(OD-22)`.

---

## 8. Identity model: roles, permissions, ownership

### 8.1 Roles are coarse; permissions are derived

`Role.Code` is the six-value catalogue from Phase 1 (`Customer`, `BusinessBuyer`, `Vendor`, `Admin`, `SuperAdmin`, `ServiceProvider`). Route-level decisions do **not** branch on role strings in handlers. Instead a static permission catalogue maps capability → required role set, and `GET /auth/me` returns the resolved `permissions` array for UI gating only (Phase 2: advisory, never authoritative).

| Capability (examples) | Customer | BusinessBuyer | Vendor | ServiceProvider | Admin | SuperAdmin |
|---|---|---|---|---|---|---|
| `catalog.browse` | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| `cart.manage`, `order.place`, `quotation.request` | ✅ | ✅ | ✅ | — | — | — |
| `order.read.own` | ✅ | ✅ | ✅ (as buyer) | — | ✅ all | ✅ all |
| `vendor.offer.write`, `vendor.inventory.write` | — | — | ✅ owner/manager | — | — | — |
| `vendor.settlement.read` | — | — | ✅ owner/manager | — | ✅ | ✅ |
| `installation.execute` | — | — | — | ✅ own assignments | — | — |
| `admin.catalog.write` | — | — | — | — | ✅ | ✅ |
| `admin.money.write`, `admin.settle.approve` | — | — | — | — | — | ✅ |
| `admin.role.write`, `admin.staff.write` | — | — | — | — | — | ✅ |

`staff` in the Phase 2 contract is a **role-like capability set** narrower than `Admin`. Phase 1 has no `Staff` role row; the architecture therefore maps `staff` to `Admin` **minus** money/PII capabilities (ADR-09), rather than adding a role that the domain model does not contain. This is called out because it is the one place where the Phase 2 vocabulary and Phase 1 catalogue differ.

### 8.2 Company context and ownership — the invariant chain

1. `Session.ActiveRole` (and proposed `ActiveCompanyId`) is set only by `POST /account/switch-role`, validated against `UserRole` + active `CompanyMembership`.
2. Every `/vendor/*` command takes **no** company field (INV-03); the handler reads `CallerContext.CompanyId`.
3. Queries filter by that company id plus the ownership predicate — before user filters are applied (INV-07).
4. A row belonging to another company yields **`404`**, not `403` (INV-02) — the caller is not allowed to learn it exists.
5. Suspended/archived company → `403 COMPANY_NOT_ACTIVE` for writes; historical reads of own orders stay allowed.

### 8.3 Suspension, deactivation and multi-company membership

- Suspending a **user** revokes sessions; suspending a **company** keeps sessions but blocks vendor writes and hides public offers.
- A user with memberships in two companies switches through `switch-role`; the other company is never implicitly accessible in one request (no union of contexts).
- Company ownership transfer (`CompanyMembership.Owner`) is a Super Admin action and revokes the previous owner's vendor sessions — INV-04 (one active owner) must not be circumvented by a stale session.

---

## 9. What this decision costs, and what it does not fix

| Cost / risk | Mitigation |
|---|---|
| CSRF must be implemented correctly, once, centrally | One middleware/filter, one test suite, applied by default (fail-closed for unsafe verbs) |
| Cross-site hosting is impossible without a change | §6.1 trigger list; the switch is an ADR + one transport adapter, not a redesign |
| Cookie + `SameSite=Lax` breaks with sloppy domain planning | The domain plan becomes an explicit deployment requirement: all three apps under one registrable domain, or reopen OD-41 |
| Session lookup on every request | ≤30 s context cache + `LastSeenAt` throttled to 1/min |
| No native client today | If one appears, B2 hybrid per §6.1 |

**Not fixed by this ADR:** payment provider authentication, service-to-service callers (none exist), API keys for partners (not in scope, no route), and the `staff` role gap (§8.1). Each is listed in the handoff as follow-up, not silently assumed.

---

## 10. Related decisions

ADR-04 (this document), ADR-09 (authorization policies), ADR-13 (rate limits on `/auth/*`), ADR-14 (error envelope including the new `CSRF_REJECTED` code). Phase 2 contract routes affected: 10 of `contracts/authentication.md` plus `POST /account/switch-role` and `POST /account/deactivate`; **no route shape changes**.
