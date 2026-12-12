# Souq Smart Backend — Resume Interrupted S5 Session

You are continuing an ongoing backend engineering project: **Souq Smart**.

You are taking over from another AI session that has been working on this repository through multiple phases and implementation slices.

Your job is to understand the existing work, preserve it, and continue from the EXACT point where the previous session stopped.

**Do not restart the project. Do not redo completed phases. Do not start S6.**

---

# 1. Project Background

The project is a backend system built using:

- ASP.NET Core
- C#
- PostgreSQL
- Entity Framework Core
- CQRS
- MediatR
- Repository and Unit of Work patterns
- FluentValidation
- Cookie-based authentication
- Session-based identity
- Role and permission-based authorization
- Company-scoped authorization
- Background services

The architecture and implementation have been developed incrementally through:

| Phase | Scope | Status |
|---|---|---|
| Phase 0 | Discovery | Complete |
| Phase 1 | Domain model | Complete |
| Phase 2 | API contracts | Complete |
| Phase 3 | Architecture and ADRs | Complete |
| Phase 4 | Implementation slicing | Complete |
| Phase 5 / S1 | Identity and platform foundation | Complete |
| Phase 6 / S2 | Companies and memberships | Complete |
| Phase 6 / S3 | Catalog core | Complete |
| Phase 6 / S4 | Catalog governance | Complete |
| Phase 6 / S5 | Offers, inventory and reservations | In progress |
| Phase 6 / S6 | Checkout and payments | Not started |

The implementation follows the documented architecture. Do not introduce competing patterns.

# 2. Git and Repository Context

The intended local branch name is:

`backend-implementation`

Important historical commits:

- `49dbdc9` — S1 implementation
- `c851c47` — S1 database and security readiness
- `fdd4a14` — S1 final security hardening
- `f317e03` — S2 implementation
- S4 implementation was committed and pushed in the earlier session.
- S5 has several incremental local commits.

Latest known S5 commits:

- `d07440f`
- `15da8a7`
- `772fcbe`
- `37fcfd9`
- `9fa4d95`
- `b3300eb`
- `3f73d7e` — catalog price wiring and real offer writes
- `516be3c` — offerCount wiring and HTTP catalog price test

**The last known HEAD is `516be3c`, but verify it. Never assume the repository has not advanced.**

The user handles pushing. Do not push, merge, rebase, force-push or rewrite history.

# 3. Mandatory First Step: Repository Audit

Before modifying anything:

Read:

1. `AGENTS.md`
2. `docs/handoff/README.md`
3. `docs/handoff/phase-6-s4-implementation.md`
4. `docs/handoff/phase-6-s5-progress.md`
5. `docs/handoff/phase-6-s5-implementation.md`
6. `docs/backend/04-implementation-slices.md`, especially S5.
7. Relevant S5 domain models, status machines, invariants and concurrency documents.
8. `docs/backend/contracts/vendor-catalog.md`
9. `docs/backend/contracts/catalog.md`
10. `docs/backend/05-decision-resolution.md`
11. Relevant Phase 3 reservation-expiration architecture.

Inspect:

- `git status --short`
- `git branch --show-current`
- `git log --oneline -15`
- Existing S5 commits.
- Existing migrations.
- Existing test infrastructure.
- Current PostgreSQL processes and temporary database directories.
- Any changes or processes left by the interrupted smoke-test attempt.

Do not overwrite user changes or assume the working tree is clean.

Report:

- Current branch and HEAD.
- Working-tree status.
- Latest commits.
- Completed S5 functionality.
- Existing test counts.
- Missing functionality and tests.
- Whether the previous smoke-test PostgreSQL setup is still running.
- Exact next implementation steps.

Then continue without waiting for approval.

# 4. Current S5 Implementation Status

The following work has already been implemented.

## A. S5 infrastructure

- Six S5 tables.
- Domain entities.
- EF Core configurations.
- `OffersInventoryAndReservations` migration.
- RLS enabled on the new tables.
- Append-only inventory ledger trigger.
- Reservation expiration index.
- Offer/inventory read ports.
- Atomic stock store.
- DI registrations.

## B. Stock and reservations

`StockStore` implements atomic database operations for:

- Reserve.
- Release.
- Confirm.
- Expire.

Operations use conditional SQL inside transactions.

A reservation hold changes reserved quantity, not on-hand quantity.

The reservation expiry worker:

`ReservationExpiryService`

- Runs every 30 seconds.
- Uses `FOR UPDATE SKIP LOCKED`.
- Supports concurrent workers.
- Must not release stock twice.

## C. S5 routes

All nine planned S5 routes have been implemented.

They cover:

- Vendor offer listing.
- Offer creation.
- Offer updates.
- Offer archiving.
- Inventory listing.
- Inventory adjustment.
- Public product offers.
- Stock alerts.
- Selling status.

The route guard currently expects 74 routes.

## D. Catalog price wiring — COMPLETE

The following have been implemented:

- `priceFrom`
- `priceTo`
- `offerCount`
- `sellerCount`
- `inStock`
- `availableQuantity`
- Variant-level price information.
- `price_asc`
- `price_desc`

Public catalog prices use only eligible offers from approved, non-paused companies and non-archived offers.

Price sorting uses the cheapest eligible offer, then product ID as a stable tie-breaker.

The HTTP-level test in:

`S5/ProductPriceHttpTests.cs`

creates offers through the API and verifies the catalog price surface and sorting.

Do not redo this functionality.

## E. Real offer writes — COMPLETE

`POST /vendor/products` and `PATCH /vendor/products` now write offers and initial inventory inside one transaction.

The old `OFFERS_NOT_AVAILABLE` error has been removed.

Opening stock is recorded exactly once in the inventory ledger.

The S4 regression test was updated accordingly.

## F. Offer count — COMPLETE

`offerCount` is calculated from the vendor's non-archived offers.

The implementation uses one query per page, not one query per product.

The HTTP test verifies the vendor offer count.

Important distinction:

- `sellerCount` = number of distinct selling companies.
- `offerCount` = number of offers belonging to the current vendor.

Do not confuse these fields.

# 5. Latest Verified Results

After commit `516be3c`, the previous session reported:

- Release build: 0 warnings, 0 errors.
- Full suite: 297 passed, 0 failed.
- EF pending model changes: clean.
- Git working tree: clean.
- Route count: 74.
- Table count: 40.
- Migration count: 7.

These are historical results, not automatically verified current results. Re-run the relevant checks after auditing the repository.

The PostgreSQL environment used is a disposable local PostgreSQL 16.4 instance.

Never use the real Supabase database.

# 6. Exact Remaining S5 Work

Continue with these remaining items.

## Task 1 — Finish the smoke test

This was the exact point where the previous AI stopped.

The previous message was:

"I'll set up a new disposable cluster on port 55433 and read the remaining route details meanwhile."

First determine whether that cluster was actually created or is still running.

Do not blindly create another instance if one already exists.

If the setup was interrupted, safely create a fresh disposable PostgreSQL 16.4 instance.

Apply all migrations from zero.

Start the actual API against this disposable database.

Run the scripted smoke sequence using curl or PowerShell:

1. Log in as a vendor.
2. Create an offer.
3. Read the public catalog and verify its price.
4. Adjust inventory.
5. Attempt concurrent reservations.
6. Archive the offer.
7. Hit `/api/v1/search` enough times to trigger HTTP 429.

Capture redacted output.

Stop the API and database afterwards.

Never use real credentials in logs or output.

If the smoke test cannot be executed, explicitly report NOT VERIFIED and explain why.

## Task 2 — Complete HTTP authorization tests

The previous session identified remaining missing tests for:

- Cross-tenant isolation.
- Wrong-role access.
- Unauthenticated access.
- Paused-company behavior.
- Write rate limiting.

Add tests covering EVERY vendor offers/inventory route.

Required scenarios:

**Cross-tenant isolation**

Company A must not be able to:

- Read company B's offer.
- Update company B's offer.
- Archive company B's offer.
- Read company B's inventory.
- Adjust company B's inventory.

A foreign resource must return the same externally observable response as a missing resource.

**Authentication and authorization**

Test:

- Unauthenticated requests.
- Customer attempting vendor operations.
- Wrong role.
- Company membership validation.
- Paused company attempting to publish or maintain purchasable offers.
- Non-approved company behavior.

Company scope must come exclusively from `CompanyMembership` and validated session context.

Never trust a company ID supplied by the client.

**Rate limiting**

Test at least one new offer/inventory write route.

Verify HTTP 429 and the existing error envelope.

Use the existing in-memory test hosts where appropriate, but do not make tests pass through artificial shortcuts that bypass the real authorization or application pipeline.

## Task 3 — Protection-removal verification

The existing PostgreSQL concurrency tests cover:

- 50 simultaneous reservations on stock of 10: exactly 10 succeed.
- Double release.
- Double confirmation.
- Expiration versus confirmation.
- Concurrent decrements.
- Inventory corrections below reserved quantity.
- Append-only ledger.
- Ledger reconciliation.
- Cross-company resource isolation.

However, the previous session did NOT actually rerun the tests after temporarily removing each protection.

Do not claim mutation verification was performed.

For each critical protection, demonstrate that its corresponding test fails when the protection is temporarily disabled, then restore the implementation and verify that the test passes.

At minimum cover:

- Atomic conditional stock updates.
- Reservation idempotency.
- Expiry/confirmation race.
- Ledger immutability.
- Cross-tenant authorization.
- Rate limiting.

Never leave a protection disabled.

# 7. S5 Architectural and Business Rules

Preserve all existing decisions.

### Inventory

- Available quantity = on-hand quantity minus reserved quantity.
- Reservations do not decrement on-hand.
- Fulfilment decrements both on-hand and reserved atomically.
- Cancellation/expiration releases reserved quantity.
- Never allow negative inventory.
- Use deterministic locking order for multi-item operations.

### Reservations

- TTL-based expiration.
- Idempotent creation and release.
- RACE-11 must be handled deterministically.
- An expired reservation cannot be confirmed.
- Crashed workers must not leave stock locked forever.
- Multiple workers must not release the same reservation twice.

### InventoryTransaction

- Immutable ledger.
- No UPDATE or DELETE.
- Exactly one ledger entry per applicable stock change.
- Ledger totals must reconcile with inventory.

### Offers

- Follow existing uniqueness rules.
- Archive must never delete history.
- Enforce minimum-order requirements.
- Paused or non-approved companies cannot publish or maintain purchasable offers.
- No invented commission, tax or pricing policies.

OD-01 and OD-02 remain configurable and feature-gated.

Money uses:

- `numeric(18,2)`
- EGP
- Line-level rounding.

# 8. Existing Security and Infrastructure Decisions

These are important and must not be reversed.

- Cookie-based authentication, not JWT.
- HttpOnly secure cookies.
- Server-side session validation.
- CSRF double-submit protection and Origin validation.
- Company context from validated membership.
- Staff is a separate role, not an Admin.
- Admin permissions remain separate.
- Deny-by-default authorization.
- Existing error envelope.
- Lowercase API routes.
- RLS enabled on application tables.
- Future migrations creating tables must enable RLS in the same migration.
- PostgreSQL 16.
- Supabase extensions must be configured with the documented `extensions` schema and appropriate search path.
- CI uses a PostgreSQL service, but static review is not the same as a verified successful CI execution.

**Never claim that anything has been applied to Supabase. Nothing should be applied to Supabase in this task.**

# 9. Strict Project Restrictions

Never:

- Touch `apps/storefront`.
- Touch `apps/admin`.
- Touch `apps/company`.
- Touch `packages/*`.
- Open, print, copy or modify `apps/api/.env`.
- Use production or hosted Supabase databases.
- Introduce real credentials, secrets, hosts or private URLs into files or output.
- Implement S6.
- Change S1–S4 business behavior.
- Add unnecessary packages.
- Push or merge.

The user handles pushing.

Keep all commits local.

# 10. Incremental Git and Progress Management

Continue with small logical commits.

Each commit must:

- Have a clear scope.
- Build with zero warnings and zero errors.
- Pass the tests available at that checkpoint.
- Be reviewed before committing.

Update:

`docs/handoff/phase-6-s5-progress.md`

after every commit.

The progress document must always contain:

- Completed work.
- Commit hash.
- Test results.
- Remaining work.
- Exact next step.
- Known divergences.

Do not write enormous files in one operation.

Do not redo existing functionality just to make the work appear new.

# 11. Final Quality Gates

Before declaring S5 complete:

1. Release build: 0 warnings, 0 errors.
2. Full test suite against disposable PostgreSQL 16.4.
3. Run the full test suite twice.
4. Verify migration application from an empty database.
5. Verify second migration run is a no-op.
6. Verify EF pending model changes are clean.
7. Verify RLS coverage for every application table.
8. Verify route count: 74.
9. Verify table count: 40.
10. Verify migration count.
11. Verify all vendor route authorization tests.
12. Verify stock concurrency tests.
13. Verify protection-removal tests.
14. Complete the real API smoke test, or explicitly report NOT VERIFIED.
15. Inspect the complete Git diff.
16. Verify no restricted files were modified.
17. Verify the working tree is clean after committing.

CI must be described honestly. Do not claim a CI execution succeeded unless an actual GitHub Actions run confirms it.

# 12. Final S5 Handoff

Update:

`docs/handoff/phase-6-s5-implementation.md`

Use the established handoff format.

Update:

`docs/handoff/README.md`

Change the S5 status from PARTIAL to COMPLETE only after all required work is genuinely complete.

Include:

- All nine S5 routes.
- Updated total route count.
- Updated table and migration counts.
- All migration names.
- Stock and reservation architecture.
- Catalog pricing behavior.
- Offer write behavior.
- Security and authorization coverage.
- PostgreSQL concurrency test results.
- Protection-removal test results.
- Smoke-test output.
- CI status.
- All known contract divergences.
- Remaining technical debt.

Preserve these known follow-ups:

1. Public deployment is blocked until RLS and rate limits are verified on Supabase.
2. Supabase pre-apply checklist: RLS bypass role, extensions schema, backup and rollback plan.
3. Import parsing still depends on OD-25.
4. S6 needs a dedicated webhook rate-limit policy.
5. Any remaining unverified security or operational behavior must be explicitly listed.

Prepare a ready-to-use S6 continuation prompt in the handoff.

# 13. Stop Condition

When S5 is genuinely complete:

- Commit all remaining work locally.
- Do not push.
- Do not merge.
- Do not start S6.

Report:

1. Final commits.
2. Implemented functionality.
3. Routes and tables.
4. Migration details.
5. Build and test results.
6. PostgreSQL smoke-test results.
7. Authorization and concurrency verification.
8. CI status.
9. Remaining risks.
10. S6 handoff prompt.

Then STOP and wait for my explicit instruction:

`start S6`

---

**MOST IMPORTANT INSTRUCTION:**

Continue from the current repository state, not from this historical summary.

The latest known commit is `516be3c`. The last AI session had just started preparing the S5 smoke test using disposable PostgreSQL on port `55433`.

Audit that exact point first, preserve all completed work, and continue with the unfinished S5 tasks.

Do not waste time reimplementing catalog pricing, offerCount, offer writes, S1–S4, or the already completed S5 Part A.


---

# 14. Latest Read-Only Audit and Approved Execution Plan (Authoritative Update)

This section is the latest handoff from the previous session. It supplements and, where there is a conflict, supersedes historical status or plans above. Re-audit the repository and processes before acting; these are observed facts from the audit, not permission to assume the state has not changed.

## 14.1 Audit — read-only, latest session

| Item | Verified state |
|---|---|
| Branch / HEAD | `backend-implementation` @ `516be3c` · working tree **clean** |
| Recent commits | `516be3c` offerCount → `e779578` (S4 tests); S5 commits present (`d07440f`, `15da8a7`, `772fcbe`, `3f73d7e`, `9fa4d95`, `b3300eb`, `37fcfd9`, `516be3c`) |
| Migrations | 7 real migrations (15 files: 7 + designers + snapshot), last `20261210134712_OffersInventoryAndReservations` |
| Guards | `S1/SchemaAndRoutesTests.cs:213` asserts **74 endpoints**; baseline file: DB tests S1=15, S2=7, S3=7, S4=7, S5=13 (**49**); RLS guard 3, stock store 8, catalog price 2 |
| S5 tests today | `S5/ProductPriceHttpTests.cs` is the **only** S5 HTTP test (1 test). No HTTP test for the other 8 S5 routes; no DB idempotency test; no pre-sweep expiry-confirm test |
| Test host | `S4TestHost → S3TestHost`; `IOffersStore` registered in `S3TestHost:496`; **`IStockStore` is not registered in any test host** → `PATCH /vendor/inventory/{id}` cannot be driven over HTTP yet |
| PostgreSQL | Disposable cluster still running from `%TEMP%\s5smoke\pgsql` on **127.0.0.1:55433**, fresh (`postgres` database only), `pg.log` empty — interrupted smoke setup, safe to reuse |
| `.env` | Exists and was **not opened**. `DotEnvFile` uses `Env.NoClobber()`, so an explicit `DATABASE_URL`/`DIRECT_URL` wins over it — smoke can be run without touching it |
| Docs | `phase-6-s5-progress.md` shows 297 tests, "still open: HTTP cross-tenant tests, smoke"; `phase-6-s5-implementation.md` says smoke **NOT VERIFIED**; README row 6.4 = PARTIAL |

## 14.2 Two real gaps found behind the "done" notes

1. **RACE-02 is not fully protected.** `StockStore.ConfirmReservationAsync` claims with `WHERE id = … AND status = 'Active'` (`StockStore.cs:126`) but **not** `AND expires_at > now`, while the design requires both (`01-invariants-and-concurrency.md` RACE-02). A payment landing after the TTL but before the 30-second sweeper can still consume stock. The current test only confirms *after* the sweeper ran.
2. **Reservation idempotency has no DB test.** The pre-check in `StockStore.cs:35-46` and the partial unique index are untested at DB level, so Task 3 cannot yet be proven by protection removal.

## 14.3 Approved change plan

**Task:** Finish S5 — smoke test, S5 route security tests, protection-removal proof, and handoff.

**Feature / owner:** Catalog — offers, inventory, reservations (S5).

**Acceptance criteria:** S5 completion gates: Release build with zero warnings/errors; full suite twice on PostgreSQL 16.4; migrations from an empty DB plus a no-op second run; EF model clean; 74 routes; 40 tables; 7 migrations; every vendor route authorization test; stock races; protection-removal proof; smoke run or explicit `NOT VERIFIED`; clean tree; documentation updated.

### Production fix

- **MODIFY** `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Stores/StockStore.cs`
- Add `AND expires_at > {now}` to the atomic confirm claim (RACE-02).
- No API or schema change.

### Test infrastructure (tests only)

- **CREATE** `apps/api/tests/SouqSmart.Tests/S5/InMemoryStockStore.cs`
  - In-memory `IStockStore`; implement `TryRecordStockAsync` via `Inventory.RecordStock` and reservation operations via domain methods, enabling inventory PATCH HTTP tests.
- **MODIFY** `apps/api/tests/SouqSmart.Tests/S3/S3TestHost.cs`
  - Register `IStockStore` next to the existing `IOffersStore` registration.
- **MODIFY** `apps/api/tests/SouqSmart.Tests/S4/S4TestHost.cs`
  - Remove `sealed` so a tight-rate-limit S5 host can derive from it.

### Database tests

**MODIFY** `apps/api/tests/SouqSmart.Tests/S5/Database/StockStoreTests.cs`:

- Same idempotency key returns the same hold and reserves only once.
- Confirmation after TTL but before the sweeper is refused; stock remains untouched.
- Confirm-versus-expire race has exactly one winner; reserved quantity never becomes negative.

**MODIFY** `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt`:

- S5 baseline 13 → 16.
- Total baseline 49 → 52.

Do not adjust the baseline unless the actual tests exist and pass.

### HTTP security tests — cover every S5 route

**CREATE** `apps/api/tests/SouqSmart.Tests/S5/VendorOfferHttpSecurityTests.cs`:

- List isolation across companies.
- PATCH/archive of a foreign offer returns 404 with a body identical to a missing ID.
- Creation against a draft/unknown product is refused.
- 401 anonymous.
- 403 customer / no vendor membership.
- 403 non-approved (`COMPANY_NOT_ACTIVE`) and paused (`SELLING_PAUSED`) writes while reads still return 200.
- 429 on an offer write with the `RATE_LIMITED` envelope and `Retry-After`.

**CREATE** `apps/api/tests/SouqSmart.Tests/S5/VendorInventoryHttpSecurityTests.cs`:

- List isolation.
- Foreign inventory PATCH returns 404 identical to a missing resource.
- 401/403 cases.
- Paused-company write returns 403.
- Correction below reserved returns 409 `STOCK_CORRECTION_BELOW_RESERVED`.
- Successful correction writes exactly one ledger row.

**CREATE** `apps/api/tests/SouqSmart.Tests/S5/PublicOfferHttpTests.cs`:

- `GET /products/{id}/offers` visibility and eligibility.
- `POST /products/{id}/stock-alerts`: anonymous 201, duplicate 409 `STOCK_ALERT_EXISTS`, missing identity rejected.

Reuse `S4TestHost` / `S4TestSupport` sign-in and company seeding (`SeedCompanyAsync`, `SeedCompanyProduct`), the `PublicRateLimitingTests` tight-host pattern, and `PostgresFixture`. Inspect their actual signatures before use. Do not bypass the real authorization/application pipeline or weaken production authorization to make tests pass.

### Documentation

- **MODIFY** `docs/handoff/phase-6-s5-progress.md` after **every commit**.
- **MODIFY** `docs/handoff/phase-6-s5-implementation.md` with final evidence and known risks.
- **MODIFY** `docs/handoff/README.md`; change row 6.4 to COMPLETE only if every gate passes.
- **MODIFY** `docs/backend/contracts/vendor-catalog.md` and `docs/backend/contracts/catalog.md` with truthful “S5 verified over HTTP” notes only when the HTTP tests genuinely verify the relevant behavior. No new routes or contract changes are planned.

### Dependencies and impact

- No new dependency.
- No new route.
- No schema or migration change planned.
- One SQL predicate hardening; tests otherwise.
- No Supabase access and no `.env` access.

### Verification

- Release build with 0 warnings / 0 errors.
- Full suite twice with `SOUQSMART_TEST_DATABASE` pointing to disposable PostgreSQL at `127.0.0.1:55433`.
- `Category=Database` twice.
- Migrations from an empty DB; second run is a no-op.
- `dotnet ef migrations has-pending-model-changes`.
- 74-route / 40-table / 7-migration guards.
- Protection-removal runs.
- Real API smoke on the disposable cluster.
- Full Git diff review and clean tree after commits.

**Out of scope:** S6 checkout/reservation routes, Supabase apply, CI execution, and pushing.

## 14.4 Protection-removal matrix

For each protection: make a temporary, narrowly scoped change; run the named test and prove it fails; restore the protection immediately; rerun and prove it passes. Never commit a protection-removal mutation.

| Protection | Temporarily remove at | Test that must fail |
|---|---|---|
| Conditional reserve | `StockStore.cs` reserve `WHERE … >= {quantity}` | `Fifty_concurrent…` |
| Conditional decrement | `TryRecordStockAsync` two predicates | `Concurrent_decrements…`, correction-below-reserved |
| Idempotency | Pre-check block `StockStore.cs:35-46` | New idempotency test |
| Confirm status + expiry | `status='Active' AND expires_at > {now}` | confirmed-once, expired-hold, pre-sweep, race |
| Release status | `WHERE … status='Active'` | Release idempotent |
| Ledger trigger | Trigger block in `20261210134712…` | Append-only test |
| Tenant scope | Company filters in `OffersStore` | DB tenant test + HTTP isolation tests |
| Rate limit on S5 writes | `[EnableRateLimiting]` on offer/inventory controllers | S5 429 test |

If a protection cannot be safely removed and restored in isolation, document that limitation rather than pretending the mutation test passed. Verify the final source is restored before any commit.

## 14.5 Smoke plan — disposable services only

Reuse `%TEMP%\s5smoke` PostgreSQL cluster on port 55433:

1. Inspect the existing cluster and process before doing anything. Reuse it if healthy; otherwise stop only the disposable process and safely recreate it.
2. Create disposable database `souqsmart_smoke`.
3. Apply all migrations from zero.
4. Seed one approved vendor and a second vendor for cross-tenant checks using local `psql` and a PowerShell PBKDF2 hash compatible with `Pbkdf2PasswordHasher`. Use a random password and never print it.
5. Run the API on port 4010 with an explicit disposable `DATABASE_URL`; `Env.NoClobber()` means this takes precedence over `.env`. Never open, print, copy, or modify `.env`.
6. Exercise login / switch-company, create / patch / archive offer, inventory adjustment, vendor `offerCount`, public `price_asc` / `priceFrom` / `inStock`, public offers, stock alert 201 → 409, paused-selling offer visibility, cross-tenant 404, and search until HTTP **429**.
7. Capture redacted output.
8. Stop the API and disposable PostgreSQL cluster.

**Important correction to the older smoke checklist:** concurrent reservations have **no HTTP route in S5** (reservation routes belong to S6). Do not invent or call a reservation HTTP endpoint. Prove reservation concurrency through the database tests and report that scope accurately.

If the smoke test cannot be completed, mark it **NOT VERIFIED**, state the exact blocker, and leave S5 PARTIAL if the completion gates require it.

## 14.6 Local-only commit sequence

1. `fix(stock): refuse a confirmation after the hold expired`
2. `test(api): prove the s5 vendor routes are scoped and guarded`
3. `test(api): cover the s5 public offer and stock-alert routes`
4. `docs(handoff): close the s5 offers, inventory and reservations slice`

After each commit:

- Inspect the complete staged diff.
- Run the relevant Release build and tests.
- Update `docs/handoff/phase-6-s5-progress.md` with commit hash, tests, completed work, remaining work, exact next step, and divergences.
- Commit locally only. Never push.

## 14.7 Explicit instruction to the receiving build agent

You are the next AI/build agent taking over this exact Souq Smart repository task. **Continue the work; do not merely summarize this file, rewrite the plan, or ask the user to repeat it.**

Start by re-auditing the live repository, Git state, PostgreSQL processes, and interrupted smoke setup. Treat the latest audit in Section 14.1 as a historical observation that must be revalidated. Then execute the approved plan in order, beginning with the RACE-02 production fix and its database tests.

Preserve all completed S1–S4 and S5 work. Do not redo catalog price wiring, `offerCount`, offer writes, or completed S5 Part A. Make incremental local commits and update the progress document after every commit. Run the tests and smoke checks for real; report exact commands and results. Never claim verification that did not occur.

All restrictions in the earlier sections remain binding: no touching restricted app/package paths, no `.env` access, no real Supabase, no push/merge/rebase/force-push/history rewrite, no S6 implementation. Finish S5 only, update the handoff and README based on actual evidence, prepare the S6 continuation prompt, then stop and wait for the user's explicit instruction: `start S6`.
