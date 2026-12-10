# Phase 3 — Architecture decision records

Status: **decision set** · Date: 2026-12-08 · Format follows the register's rule: every ADR maps to an `OD-xx`, cites what it closes, and never reuses an ID.

Reading order for a new engineer: ADR-01 → ADR-02 → ADR-03 (how the code is shaped), then ADR-04 → ADR-09 (who may do what), then ADR-05 → ADR-14 (how it stays correct under failure).

## Index

| ADR | Title | OD | Status |
|---|---|---|---|
| ADR-01 | Layered architecture and dependency direction | — (confirms AGENTS.md §2.1) | Accepted (existing) |
| ADR-02 | CQRS with MediatR and ordered pipeline behaviors | OD-09 family | Accepted |
| ADR-03 | Unit of Work and one transaction per command | — (enables OD-23/24) | Accepted |
| ADR-04 | **Authentication transport: httpOnly cookie + server-side session** | **OD-41** | **Accepted — closes OD-41** |
| ADR-05 | Reservation expiry: database-claim sweep | OD-23, OD-43 | Accepted — closes OD-23 |
| ADR-06 | Background processing: in-process hosted workers | OD-38 | Accepted — closes OD-38 |
| ADR-07 | Outbox/inbox with idempotent consumers | OD-38 | Accepted — closes OD-38 |
| ADR-08 | OpenAPI 3.1 generated from code, contract-checked in CI | OD-14 | Accepted — confirms OD-14 |
| ADR-09 | Authorization: permission catalogue + resource handlers + company context | OD-11, OD-19 | Accepted |
| ADR-10 | Concurrency: Read Committed + conditional updates + targeted row locks | OD-23 | Accepted — closes OD-23 |
| ADR-11 | Idempotency records for critical commands | OD-24 | Accepted — closes OD-24 |
| ADR-12 | Object storage + `pg_trgm` search | OD-25, OD-28 | Accepted — closes OD-25, OD-28 |
| ADR-13 | CORS allow-list and built-in rate limiting | OD-39 | Accepted — closes OD-39 |
| ADR-14 | One error envelope (and the fallback 404 fix) | — (G-01) | Accepted |

Closures recorded in `docs/backend/open-decisions.md` in the same phase; this file explains **why**, that file records **what and when**.

---

## ADR-01 — Layered architecture and dependency direction

**Status:** Accepted (existing, confirmed)

**Context.** The solution already has `SouqSmart.Domain`, `SouqSmart.Application`, `SouqSmart.Infrastructure`, `SouqSmart.API` and `SouqSmart.Tests`, with `Directory.Build.props` pinning `net10.0`. `AGENTS.md` §2.1 makes this layout mandatory.

**Decision.** Keep the four layers and their references exactly as they are. `API → Application`, `API → Infrastructure` (composition only), `Infrastructure → Application` (implements ports), `Application → Domain`. `Domain` references nothing. Feature-first namespaces inside each project (`Features/<Context>/<Module>/...`), not one folder per layer per feature.

**Alternatives considered.** Vertical-slice projects per module (too many assemblies, cross-module invariants would need distributed transactions); single project (loses the compile-time dependency guard).

**Consequences.** Contracts stay testable without a database; the domain cannot accidentally depend on EF Core. Cost: a port + adapter pair for everything external, and mapping between domain and DTOs.

**Security.** No direct data access from the presentation layer; every query passes through an application use case where authorization is declared.

**Performance.** One extra call layer per request (negligible); projection queries stay in infrastructure so they can be tuned without touching handlers.

**Implementation.** No change needed. Phase 5 adds an architecture test that fails on a forbidden reference (G-09).

---

## ADR-02 — CQRS with MediatR and ordered pipeline behaviors

**Status:** Accepted

**Context.** MediatR 12.4.1 is registered with two behaviors (logging, validation). The contract requires idempotency, authorization and transactional execution.

**Decision.** Keep one model and one database. Commands mutate and return authoritative minimal representations; queries project and never mutate. Behavior order (outermost first): `Authorization` → `Validation` → `Idempotency` → `Transaction`. Registration order in MediatR 12 is significant, so the order is asserted by a test rather than assumed.

**Alternatives considered.** Full CQRS with a read database (consistency problem for money and stock); no MediatR (handlers called directly from controllers, losing the pipeline); a custom dispatcher (re-implements MediatR).

**Consequences.** Every use case is one class with one reason to change; cross-cutting rules live in one place. Cost: indirection, and a strict rule that a query must not mutate (which forced the `Viewed` transition to move off a GET in Phase 2).

**Security.** Authorization is a pipeline step, so a handler cannot forget it; a handler without a declared requirement throws in development.

**Performance.** One extra object allocation chain per request; queries bypass the transaction behavior so they never hold a connection open.

**Implementation.** Add three behaviors, register in the documented order, add a test that asserts the order and a test that a handler without a requirement fails at startup in development.

---

## ADR-03 — Unit of Work and one transaction per command

**Status:** Accepted

**Context.** Checkout, quotation acceptance and refunds write 4–10 rows that must be atomic (INV-30…INV-42, INV-52). Today there is no UoW and no transaction behavior.

**Decision.** Introduce `IUnitOfWork` (scoped) with `SaveChangesAsync`/`Begin`/`Commit`/`Rollback`, plus thin module repositories where a lock or a specific load is needed. `TransactionBehavior` wraps commands only. Outbox rows are written through the UoW so they cannot be forgotten. Nested `Begin` throws.

**Alternatives considered.** `DbContext` injected directly into handlers (works, but scatters `SaveChanges` and makes the boundary invisible); repository-per-entity (ceremony, and a "god repository" appears anyway); EF's implicit transaction per `SaveChanges` (insufficient: several `SaveChanges` would commit separately).

**Consequences.** One commit point per command; the pipeline owns failure semantics. Cost: handlers must not call `SaveChanges` themselves.

**Security.** Domain events and outbox rows cannot commit without their aggregate change.

**Performance.** Transaction held for the handler's duration only; no external calls inside it, so no long-held locks.

**Implementation.** `Infrastructure/Persistence/UnitOfWork.cs` + `TransactionBehavior`; a test that two writes in one command either both apply or neither.

---

## ADR-04 — Authentication transport (OD-41)

**Status:** **Accepted — closes OD-41**

**Context.** Three first-party Next.js frontends, likely cross-origin; `Session` already stores `TokenHash`/`RevokedAt`; INV-05/06 demand immediate revocation and role revalidation; RACE-18 expects next-request effect.

**Decision.** **httpOnly `__Host-` cookie carrying an opaque session secret, validated against the `Session` row on every request**, `SameSite=Lax`, CORS with an exact origin allow-list, CSRF by double-submit token **plus** `Origin` validation. Full comparison, weighted matrix and trigger conditions in `03-authentication-architecture.md`.

**Alternatives considered.** JWT access + refresh (B2) — rejected for this product because it delays revocation, adds key/rotation/reuse-detection machinery, and still needs the `Session` table, while its advantages (arbitrary domains, native clients) are not requirements. Access token in `localStorage` (B1) — rejected outright: XSS-exfiltratable. Centralized identity service (Duende/OpenIddict/Keycloak) — rejected: a new deployment unit and its operations for one first-party API with one database; identity is isolated in its own context so extraction stays possible.

**Consequences.** Cross-site hosting is not possible without re-opening this ADR (§6.1 lists the triggers). CSRF must be implemented centrally and fail closed. Cookie-based sessions need a deliberate domain plan.

**Security.** Session secret never touches JS; revocation is immediate (≤30 s cached, instant on the acting instance); admin 2FA gates session creation (INV-05); password reset revokes all sessions.

**Performance.** One indexed lookup per request, cached ≤30 s; `LastSeenAt` write throttled to once a minute.

**Implementation.** Cookie middleware + session validator, CSRF middleware, CORS policy from configuration, one session-table index usage test, plus the endpoint-level anonymous matrix test.

---

## ADR-05 — Reservation expiry: database-claim sweep

**Status:** Accepted — closes OD-23

**Context.** Reservations hold stock with a TTL; three failure modes (double release, release of paid stock, leak) are concurrency bugs (RACE-01/02/11/17).

**Decision.** A hosted worker polls every 30 s and **claims** due reservations with a single `UPDATE … WHERE status='Active' AND expires_at <= now() … FOR UPDATE SKIP LOCKED LIMIT 200 RETURNING …`, then restores stock and writes one ledger row **in the same transaction**. `expires_at` is computed by the database.

**Alternatives considered.** Quartz.NET (job store + clustering for one loop); Hangfire (second schema + dashboard); `pg_cron`/triggers (business logic in SQL, untestable); per-reservation timers (die with the process); a global advisory lock (serialises workers, buys nothing over `SKIP LOCKED`).

**Consequences.** Exactly-once release with no distributed lock; batch rollback on failure is safe because the claim rolls back too. Cost: up to 30 s of extra hold after expiry (irrelevant against a 15-minute TTL).

**Security.** No external call from the sweeper, so no credential path; no client-facing route exposes reservations.

**Performance.** Partial index on `(expires_at) WHERE status='Active'`; batches of 200; p99 batch target < 100 ms.

**Implementation.** `ReservationExpiryJob` on the shared worker base; metrics and alerts per `03-inventory-reservation-expiry.md` §8; race tests for RACE-02 and RACE-17 under two concurrent workers.

---

## ADR-06 — Background processing: in-process hosted workers

**Status:** Accepted — closes OD-38

**Context.** Five recurring jobs are needed (reservation sweep, payment-window expiry, outbox dispatch, cleanup, return-window completion). No job infrastructure exists; the deployment is one API process.

**Decision.** One `BackgroundService` base (interval, jitter, bounded batch, backoff, structured log, heartbeat) and one loop per job, all inside the API process. Correctness under multiple instances comes from claim semantics, not from single-instance assumptions.

**Alternatives considered.** Quartz/Hangfire (packages, stores, dashboards — rejected for now); a separate worker process (an extra deployment unit with no current need); cloud scheduler calling an endpoint (needs auth surface and does not fit local dev).

**Consequences.** A stopped API stops the jobs — mitigated by the readiness heartbeat check. Scaling the API scales the workers, which is safe but may be wasteful; that is the accepted trade.

**Security.** Jobs run with the application's own privileges, never a user's; they never read a request's credentials.

**Performance.** Each loop is a bounded query; all loops are idle-cheap when there is nothing to do.

**Implementation.** `BackgroundJobs/JobBase.cs` + five jobs, each with an interval from configuration and a health heartbeat.

---

## ADR-07 — Outbox/inbox with idempotent consumers

**Status:** Accepted — closes OD-38

**Context.** Email, PDFs, payment callbacks and notifications must not be lost, and must not double-apply on retry. There is no broker.

**Decision.** Transactional outbox (`OutboxMessage`, written in the aggregate's transaction) + a dispatcher claiming rows with `SKIP LOCKED`; **at-least-once** delivery; every consumer idempotent by a stable message id; inbound webhooks deduped by unique provider reference (plus `IdempotencyRecord`). Attempts capped, then `Dead` with the last error, never deleted.

**Alternatives considered.** Fire-and-forget tasks (`Task.Run`) — lost on restart, invisible failures; broker (new infrastructure); polling the domain tables for "things that look unsent" (no record of intent, cannot retry precisely).

**Consequences.** No lost messages, at the cost of possible duplicates that consumers must absorb. Ordering is not guaranteed.

**Security.** Message payloads carry ids, not secrets; provider credentials stay in the adapter.

**Performance.** One extra row per side effect in the same transaction (cheap); dispatch is batched and off the request path.

**Implementation.** `OutboxMessage` configuration, `OutboxDispatcherJob`, `IOutboxWriter` used by handlers, idempotency keys per consumer.

---

## ADR-08 — OpenAPI 3.1 generated from code, checked in CI

**Status:** Accepted — confirms OD-14

**Context.** `AddOpenApi()` already serves a document; there is no schema discipline, no security documentation, no artifact, no CI gate, and the UI is public.

**Decision.** Target OpenAPI **3.1.0**, one document for `v1`, generated from controllers + XML docs; the runtime document contains **implemented routes only**; a checked-in artifact and four CI gates (version, validity, drift, route coverage) keep it aligned with `contracts/*.md`; client types are generated from the artifact; docs UI is development/staging only.

**Alternatives considered.** Spec-first generation (hand-maintained YAML → controllers) — drift moves to the other side and the contract already exists in Markdown; publishing unimplemented routes (a client would call `404`s); `ProblemDetails` (a second error shape).

**Consequences.** The contract and the document can temporarily differ; the coverage report makes that difference explicit instead of pretending otherwise.

**Security.** Security schemes are declared only when implemented; the docs UI is not exposed in production.

**Performance.** Generation is a build-time cost only.

**Implementation.** Phase 5: XML docs on, `ENABLE_API_DOCS` gate, artifact + coverage generator, CI steps. Not in this phase.

---

## ADR-09 — Authorization: permission catalogue, resource handlers, company context

**Status:** Accepted — closes the authorization part of OD-11/OD-19

**Context.** Seven contract actors, six Phase 1 roles, one company-membership model, INV-02/03/07 and RACE-18 to enforce.

**Decision.** Coarse route requirements declared per use case; resource handlers that fetch the row and return `404` for another tenant's row; company id from `CallerContext` only; a single permission catalogue; deny-by-default for undeclared use cases. `staff` is a capability subset of `Admin` (amendment A-9: add a `Staff` role row in S1).

**Alternatives considered.** `[Authorize(Roles=...)]` strings (silent breakage on rename); ABAC policy engine (overkill for a fixed decision surface); DB row-level security as the primary control (the API connects with a privileged role today — OD-27).

**Consequences.** Every module must declare its requirements; a missing declaration fails loudly. Cost: one extra query for resource-based checks (often merged into the main query).

**Security.** The "404 not 403" rule prevents existence leaks; forged company ids are validation errors, not silently ignored.

**Performance.** Ownership is applied as a query predicate where possible, so the check costs nothing extra.

**Implementation.** `Permissions`, requirements per use case, handlers per resource, an endpoint matrix test for anonymous expectations and cross-company `404`s.

---

## ADR-10 — Concurrency: Read Committed + conditional updates + targeted row locks

**Status:** Accepted — closes OD-23 (with ADR-05)

**Context.** 18 documented races; counters (stock, coupon usage, refund remainder, return quantity) and business decisions (quotation accept) behave differently under contention.

**Decision.** PostgreSQL default **Read Committed**. Counters change via conditional `WHERE`-guarded updates (0 rows = refusal). Business decisions that two humans can genuinely trigger concurrently take a short `FOR UPDATE` (quotation request, payment for refunds, order item for returns). Uniqueness is enforced by constraints. Optimistic `xmin`/ETag for human edits (`412`). No blanket `Serializable`.

**Alternatives considered.** `Serializable` everywhere (retry storms, `40001` leaking to clients, worse error semantics); table locks (throughput collapse); application locks (ineffective across instances); longer row locks (lock convoy).

**Consequences.** Each race needs a deliberate mechanism, documented per RACE id; a reviewer can check the table in `03-transactions-and-concurrency.md` §6.

**Security.** No weakening: guards are in SQL, so a bypassed handler still cannot corrupt stock.

**Performance.** Conditional updates are single-row, index-backed; row locks are held for one transaction on one row.

**Implementation.** Guards inside aggregate methods + the same predicate in SQL (belt and braces), one test per race asserting the losing path gets 0 rows.

---

## ADR-11 — Idempotency records for critical commands

**Status:** Accepted — closes OD-24

**Context.** Retries on checkout, payments, refunds, accept-offer and settlement creation can duplicate money.

**Decision.** `Idempotency-Key` header + `IdempotencyRecord` unique on `(scope, key_hash)`, request hash, stored response, 24 h/7 day retention; mismatch → `409`; concurrent duplicate → `409`; validation failures are not stored. Webhooks use provider references instead.

**Alternatives considered.** Client-side dedupe only (untrustworthy); unique constraints alone (they prevent duplicates but cannot replay the original response, so the client cannot distinguish success from conflict).

**Consequences.** Clients must send the header on the documented routes; the API can replay a `201` safely.

**Security.** Scope includes the principal, so one user's key cannot collide with another's.

**Performance.** One insert + one read per keyed request; the table is small because records expire.

**Implementation.** `IdempotencyBehavior`, table configuration, cleanup job, tests for replay/mismatch/in-progress.

---

## ADR-12 — Object storage and `pg_trgm` search

**Status:** Accepted — closes OD-25 and OD-28

**Context.** Documents, images, proofs and PDFs must be stored privately and served briefly; Arabic/English search must work on PostgreSQL without a new engine.

**Decision (storage).** Private object storage behind `IFileStorage`, `FileAsset` metadata, signed upload/read URLs (≤5 min), scan state, no public documents. **The storage vendor is a deployment configuration, not an architectural choice** — no SDK type escapes the adapter. Decision (search): `pg_trgm` GIN indexes on normalized `name_ar`/`name_en` plus a normalized search column; no external engine until volume proves otherwise.

**Alternatives considered.** DB `bytea` (bloats the database, no CDN path); local disk (lost on redeploy, no scaling); public buckets (document leak); external search engine (a new service to operate for a catalog that has no traffic yet); full-text with Arabic configuration (PostgreSQL's Arabic support is weaker than normalization + trigram for typo-tolerant matching).

**Consequences.** Provider-agnostic storage means the adapter is checked by integration tests, not by the vendor's SDK. Search quality is "good enough to start", measured later.

**Security.** Signed URLs are not authorization; every read re-checks ownership. Search indexes contain no PII.

**Performance.** Trigram indexes cost write time and disk; limited to name columns. Filtering on jsonb attributes has its own plan (`02-catalog-filtering.md` §7).

**Implementation.** `IFileStorage` + `FileAsset` configuration; normalized columns + GIN indexes in the catalog migration; query path in the catalog slice.

**Implementation status after S2 (2026-12-08) — four separate things, often confused:**

| Layer | State after S2 |
|---|---|
| **Storage architecture** (this ADR) | **Decided and closed.** Private storage behind `IFileStorage`, `FileAsset` metadata, signed URLs ≤5 min, scan state, ownership re-checked on every read, no public documents. |
| **Storage provider** (S3-compatible or another vendor) | **Not selected, and not an open decision.** The decision text above makes the vendor deployment configuration: no business rule, route or test depends on the answer. OD-25 stays closed. |
| **Deployment configuration** | **Empty in S2.** No endpoint, bucket or credential is configured, so `DependencyInjection` registers `UnconfiguredFileStorage`. Nothing is read from configuration yet. |
| **Upload implementation** | **Route contract complete, not usable end to end.** The three routes validate (purpose, MIME, size), check ownership and isolation, then fail closed with `503 STORAGE_NOT_CONFIGURED` before writing a row. The same pattern as `/auth/google` → `OAUTH_NOT_CONFIGURED`. |

Consequences for later slices: a deployment that configures a provider replaces one adapter registration and needs no route, DTO or handler change; until then every route that would hand out a signed URL answers `503`. S2 therefore does **not** deviate from this ADR and **no superseding ADR is required**. Selecting a commercial provider is a project requirement that does not exist yet.

---

## ADR-13 — CORS allow-list and built-in rate limiting

**Status:** Accepted — closes OD-39

**Context.** Three frontends on known origins; auth endpoints are brute-forceable; no CORS policy or limiter exists.

**Decision.** CORS with an explicit origin list from configuration and `AllowCredentials`; never `AllowAnyOrigin` with credentials. Rate limiting with the **built-in** ASP.NET Core rate limiter, partitioned per IP / identity / account, with the limits already fixed in `02-api-contract.md` §9. In-memory counters, single instance; a distributed counter (Redis) is a future ADR, not an assumption.

**Alternatives considered.** Wildcard CORS (illegal with credentials, and unsafe); a gateway-level limiter (no gateway today); a third-party limiter package (the framework's is sufficient).

**Consequences.** With more than one instance, limits become per-instance — documented, accepted, and revisited when scaling.

**Security.** Brute-force and enumeration are bounded; the login limit is per IP **and** per account.

**Performance.** Negligible per-request cost; rejected requests are cheap.

**Implementation.** `AddCors` from configuration, `AddRateLimiter` policies per route group, `429` + `Retry-After`, tests for the auth limits.

**Implemented in Phase 5.2.** Two token buckets (`RateLimits:Ip` and `RateLimits:Account`, 5 per minute, burst 10) guard every credential route. The framework's endpoint limiters allow one policy per action, so the address bucket runs in `AuthIpRateLimitMiddleware` and the account bucket as endpoint metadata. `X-Forwarded-For` is ignored unless `RateLimits:TrustForwardedFor=true`. See `contracts/authentication.md`.

---

## ADR-14 — One error envelope (and the fallback 404 fix)

**Status:** Accepted

**Context.** `GlobalExceptionHandlingMiddleware` produces `{ statusCode, code, errorMessage, detail }` (+`errors[]`), while `RouteNotFoundHandler` produces `{ message, error, statusCode }`. Two shapes for one API contradicts `02-api-contract.md` §4.

**Decision.** Keep the existing envelope as the only error shape. Align the fallback 404 to it with `code = ROUTE_NOT_FOUND` and the human text in `detail`. New codes are added to `ErrorCodes` + `ErrorMessages` (ar/en) by the slice that raises them. `ProblemDetails` is not adopted.

**Alternatives considered.** Adopt `ProblemDetails` (a rewrite of a working, tested middleware and a break for every client); keep both shapes (drift, and a generated client cannot type errors).

**Consequences.** One schema in OpenAPI, one thing for clients to parse. The existing middleware tests stay valid; the fallback test changes.

**Security.** `detail` never carries secrets, stack traces or SQL; `500` hides the cause and logs the correlation id.

**Performance.** None.

**Implementation.** Phase 5: change the fallback body + its test; add `ROUTE_NOT_FOUND` to the catalogue (it already exists in `ErrorCodes`).

---

## ADR-15 — Single-use hashed recovery codes for the second factor

**Status:** Accepted — closes the last S1 authentication gap (Phase 5.2)

**Context.** Without a recovery path, a lost authenticator needs an operator to edit the database. Self-service recovery must not weaken INV-05: possession of a code must still be paired with the password.

**Decision.** At enrolment the API issues **10** codes of ten symbols from a 30-symbol alphabet (no `0/O/1/I`), about 49 bits each. Only `SHA-256(userId + normalisedCode)` is stored, in `two_factor_recovery_codes`. A code is consumed by one conditional `UPDATE ... WHERE consumed_at IS NULL` whose affected-row count must be 1, so a race has exactly one winner. `POST /auth/recover-2fa` requires a pending login challenge (password already checked), revokes **every** session, and issues one new session. Enabling 2FA again deletes the previous set.

**Alternatives considered.** Plaintext codes (a database read would become a login); bcrypt per code (a slow hash on a route that is already rate-limited, for a 49-bit secret); emails as the only recovery (depends on email delivery, which is still a logging stub); operator-only reset (no self-service, and an operations burden that ends in shared passwords).

**Consequences.** A user loses one code per use and keeps the rest; there is no "view codes again" route, so the client must show them once. When all ten are gone, the operator reset in `docs/operations/admin-bootstrap.md` applies.

**Security.** Single use, per-user hash binding, no plaintext at rest, no code in the audit log, bounded by the same rate limits as login, and every existing session ends on success.

**Performance.** One extra row read/update on a route that runs rarely.

**Implementation.** `TwoFactorRecoveryCode`, `RecoveryCodeGenerator`, `IIdentityStore.TryConsumeRecoveryCodeAsync`, `RecoverTwoFactorHandler`, migration `TwoFactorRecoveryCodes`, `RecoveryCodeTests` + three database tests.

---

## Implementation note — row level security (added 2026-12-10, slice S5 hardening)

Supabase exposes the `public` schema through PostgREST, so a table without RLS is reachable with the
public `anon` key, past every check this API performs. Migration `EnableRowLevelSecurity` turns RLS
on for every table in `public` (including `__EFMigrationsHistory`) with **no policies**, and revokes
`anon`/`authenticated` privileges on the schema's tables, sequences and functions when those roles
exist. The API connects with a role that bypasses RLS, so application access is unchanged.

Convention: **the migration that creates a table enables RLS on it in the same migration.**
`RowLevelSecurityTests` fails the build if any public table has `relrowsecurity = false`.
Extensions live in `extensions` on Supabase, so that schema must be on the role's `search_path`
before the first migration; the pre-apply checklist is in `docs/database/supabase-connection.md`.

---

## Summary of what Phase 3 decided

| Area | Decision |
|---|---|
| Shape | Four layers, feature-first, CQRS with four ordered behaviors, one transaction per command |
| Identity | Cookie session + server-side `Session`; CSRF double-submit + Origin; 2FA gates privileged sessions; company context from membership (needs `ActiveCompanyId`, amendment A-6) |
| Correctness | Read Committed + conditional updates + three targeted row locks + `xmin` ETags + idempotency records |
| Background | In-process hosted workers with database claims; transactional outbox; idempotent consumers |
| Data | Private object storage via `FileAsset`; `pg_trgm` search; jsonb attribute filtering per Phase 2 |
| Exposure | CORS allow-list, built-in rate limits, docs UI off in production, OpenAPI 3.1 artifact gated in CI |
| Errors | One envelope, fallback aligned, codes added per slice |
