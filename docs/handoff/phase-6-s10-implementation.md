# Phase 6.12 — S10 Installation & consultation (closure handoff)

## 1. Phase identity and status

- Phase: 6.12 — S10 Installation & consultation (implementation + closure).
- Status: **COMPLETE** (closure, 2026-12-18). S11 not started.
- Branch: `backend-implementation` (not renamed, not pushed, not merged).
- Base commit: `cc6dbdd`. Commits made for S10: one commit on this branch after the owner asked to push and open a pull request; not merged.
- Next phase: S11 (after-sales, reviews and support); see §9.

## 2. Objective and acceptance criteria

S10 implements installation and consultation per `docs/backend/04-implementation-slices.md` §S10 (8 routes, 4 entities, one migration `InstallationAndConsultation`) plus accepted PA-30…PA-35 (6 admin/provider routes) → 14 routes, 139 total.

| Criterion | State |
|---|---|
| 14 routes (8 slice + PA-30…PA-35), error envelope, cookie session + CSRF, permissions | **IMPLEMENTED, VERIFIED** (route guard 139, HTTP tests, smoke) |
| 4 tables + RLS in the same migration, 2 sequences, partial unique index | **IMPLEMENTED, VERIFIED** (table guard 70, migration count 14, `RowLevelSecurityTests`) |
| Create installation: idempotent per open item set, advisory lock + partial unique index, delivered items only, area coverage, provider availability | **IMPLEMENTED, VERIFIED** (DB Proof1 ×2, mutation M1, HTTP, smoke) |
| Admin assign: verified approved provider, coverage, slot capacity, provider schedule advisory lock | **IMPLEMENTED, VERIFIED** (DB Proof2 ×2, mutation M2, HTTP, smoke) |
| Provider start/complete/fail scoped to own assignment; complete requires owned evidence file | **IMPLEMENTED, VERIFIED** (DB Proof3 ×3, mutations M3/M4, HTTP, smoke) |
| Customer confirm requires provider evidence (INV-62), idempotent, rating updates provider once | **IMPLEMENTED, VERIFIED** (DB Proof4 ×2, mutation M4, HTTP, smoke) |
| Reschedule: old appointment `Rescheduled`, new row `Requested`, request `Assigned`, provider notified | **IMPLEMENTED, VERIFIED** (DB Proof2/Proof3, HTTP, smoke) |
| Consultation create: duplicate open request within window → 409 with existing id; channel feature gate; expiry worker via real DI with database clock | **IMPLEMENTED, VERIFIED** (DB 4 tests, mutations M5/M6/M7, HTTP, smoke) |
| Vendor read access on `GET /installations/:id` (active company context + `VendorCatalogRead`) | **IMPLEMENTED, VERIFIED** (`S10RouteAccessTests`) |
| Mandatory PostgreSQL proofs + mutation proof for every protection | **VERIFIED** (table in §6) |
| Security tests for all 14 routes + authorization sweep | **VERIFIED** (sweep table in §6) |
| Real-API smoke on disposable PostgreSQL | **VERIFIED 2026-12-18** (34/34 checks, redacted in §6) |
| Final quality gate | **VERIFIED** (build 0/0, 493/493 tests: 119 database + 374 non-database) |

## 3. Deliverables produced

Domain: `apps/api/src/Core/SouqSmart.Domain/Enums/InstallationEnums.cs`, `Entities/Installation.cs`, `Entities/Consultation.cs`, `Security/Permissions.cs`, `Localization/ErrorCodes.cs`, `ErrorMessages.cs`, `Exceptions/AppException.cs`.

Infrastructure: `Configuration/InstallationSettings.cs`, `Configuration/ConsultationSettings.cs`; `Persistence/Configurations/InstallationConfigurations.cs`, `ConsultationConfigurations.cs`; `Persistence/SouqSmartDbContext.cs`; `Persistence/UniqueViolationMapper.cs`; `Persistence/Migrations/20261217154900_InstallationAndConsultation.cs` (+ designer, snapshot); `Persistence/Stores/InstallationStore.cs`, `ConsultationStore.cs`; `DependencyInjection.cs`.

Application: `Common/Abstractions/IInstallationStore.cs`, `IConsultationStore.cs`, `IInstallationSettings.cs`; `Common/Models/DocumentRefDto.cs`, `StatusEventDto.cs`; `Features/Installations/{InstallationDtos,InstallationRequests,InstallationProvider,InstallationAssignment}.cs`; `Features/Consultations/{ConsultationDtos,ConsultationRequests,ConsultationExpiry}.cs`.

API: `Controllers/InstallationsController.cs`, `ConsultationsController.cs`, `AdminInstallationsController.cs`, `ProviderInstallationsController.cs`; `HostedServices/ConsultationExpiryService.cs`; `Extensions/Extensions.cs`; `Middlewares/GlobalExceptionHandlingMiddleware.cs`; `Security/RateLimiting/{AuthRateLimiting,PublicRateLimiting}.cs`; `appsettings.json`.

Tests: `apps/api/tests/SouqSmart.Tests/S10/Database/InstallationConcurrencyTests.cs` (10 PostgreSQL tests), `S10/Database/ConsultationConcurrencyTests.cs` (4); `S10/{InMemoryInstallationStore,InMemoryConsultationStore,S10TestHost,S10TestSupport,S10InstallationHttpTests,S10ConsultationHttpTests,S10RouteAccessTests,S10RateLimitTests}.cs` (23 non-database tests); `S1/SchemaAndRoutesTests.cs` (70 tables, 139 routes); `S5/InternalSystemRequestTests.cs` (7 internal requests); `S2/S3/S4/Database/*ConstraintTests.cs` (14 migrations, last `InstallationAndConsultation`); `Authorization/AuthorizationSweepTests.cs` (admin assign added); `GlobalUsings.cs`; `database-test-baseline.txt` (119).

Docs: `docs/backend/01-amendments.md` (AM-04), `docs/handoff/phase-6-s10-implementation.md`, `docs/handoff/README.md` (row 6.12).

14 routes: `GET/POST /api/v1/installations`; `GET /api/v1/installations/{id}`; `POST /api/v1/installations/{id}/{reschedule,confirm}`; `GET/POST /api/v1/consultations`; `GET /api/v1/consultations/{id}`; `GET /api/v1/admin/installations`; `POST /api/v1/admin/installations/{id}/assign`; `GET /api/v1/provider/installations`; `POST /api/v1/provider/installations/{id}/{start,complete,fail}`.

## 4. Decisions and defaults applied

- **AM-04**: `InstallationAppointmentStatus` = `Requested | Scheduled | InProgress | Completed | Failed | Cancelled | Rescheduled`; `ConsultationTopic` = `Design | ProductSelection | Installation | Other`. `Confirmed` and `NoShow` are not used.
- **Database clock**: every decision timestamp (create, assign, reschedule, confirm, start, complete, fail, consultation create and expiry) comes from `store.GetTransactionNowAsync` (`SELECT now()` inside the transaction), matching S9. Application clock is used only for non-decision timestamps.
- **Locks**: advisory lock on `(customer, open item-set key)` for create idempotency; advisory lock on `(provider, schedule)` for assign/reschedule slot capacity; `FOR UPDATE` row lock on the installation request for every transition; advisory lock on `(customer, topic)` for consultation duplicate check. Partial unique index is the final backstop for one open request per item set.
- **Slot rules**: 1–3 preferred windows, `from < to`, inside working hours 8–20 UTC, capacity `SlotCapacityPerWindow = 1`; overlapping appointments count unless `Cancelled`, `Rescheduled` or `Failed` (a `Completed` appointment still occupies its window). Explicit assign start/end must be on the same UTC date and inside working hours.
- **Evidence**: provider `complete` requires an `evidenceFileId` owned by the provider; customer `confirm` refuses without provider evidence (`409 INSTALLATION_COMPLETION_EVIDENCE_REQUIRED`, INV-62). File upload is still `503` (OD-25), so the smoke seeded the `file_assets` row by SQL.
- **Consultation**: `Phone` enabled; `Video` and `InPerson` disabled → `403 FEATURE_DISABLED`; paid disabled (if enabled without approved pricing → `409 POLICY_TBD`); duplicate open request for the same topic within 300 s → `409 CONFLICT` with `detail` = existing id; expiry window 1440 min; worker sweep 60 s, batch 200, backoff 900 s.
- **Permissions**: `installation.read/write` (customer/business), `provider.installation.read/write` (ServiceProvider), `consultation.read/write` (customer/business), `admin.installations.read/manage` (Admin/SuperAdmin). Admin consultation read uses `admin.installations.read/manage` because no admin consultation permission exists.
- **Rate limits**: `installation-create` (10/min, burst 20), `installation-write` (30/min, burst 60), `consultation-create` (10/min, burst 20), `consultation-write` (30/min, burst 60).
- **Review fixes applied after the opencode session** (all covered by tests): database clock in installation and consultation handlers; vendor read access on `GET /installations/:id`; `ValidateWindows` end-hour boundary; reschedule notifies the assigned provider; reassign marks an old `Scheduled` appointment `Rescheduled`; `allowedActions`/`canConfirm` aligned with handlers; input length validation; `IConsultationStore.ClearChanges()` in the expiry catch so a failed `SaveChanges` cannot poison the batch.

## 5. Open decisions that gate the next phase

- OD-01 commission rate, OD-02 tax rate, OD-04 invoice content/tax presentation, OD-05 fulfilment responsibility and installation pricing, OD-25 storage — all still OPEN. S10 invented no price, no rate and stored no file. No decision blocks starting S11.

## 6. Verified repository state

Environment: disposable PostgreSQL 16.4 at `127.0.0.1:55433` (data `C:/Users/ehaby/AppData/Local/Temp/s10smoke/data`, started by the opencode session), database `postgres` for tests, `s10smoke` for the real-API smoke. The local cluster was stopped and the temp data, smoke script and mutation scripts were deleted after verification. No `.env` was opened.

**Deviation to note**: the first `dotnet ef database update` was run without overriding `DIRECT_URL`; the design-time factory loaded `.env` and applied migration `20261217154900_InstallationAndConsultation` to the configured test project (the database in `.env`), not to the local disposable database. The migration is additive (4 tables, RLS, 2 sequences, 1 partial unique index). No tests or other commands were run against that project; the local smoke used explicit `DIRECT_URL`/`DATABASE_URL` environment variables. The owner should confirm the test project state before the next rehearsal.

Commands and raw results (`apps/api`):

- `dotnet build SouqSmart.slnx -c Release` → `0 Warning(s)`, `0 Error(s)`, `Build succeeded.`
- `SOUQSMART_TEST_DATABASE='Host=127.0.0.1;Port=55433;Database=postgres;Username=postgres' dotnet test -c Release --no-build --nologo --filter "Category=Database"` → `Passed! - Failed: 0, Passed: 119, Skipped: 0, Total: 119`
- `dotnet test -c Release --no-build --nologo --filter "Category!=Database"` → `Passed! - Failed: 0, Passed: 374, Skipped: 0, Total: 374`
- `dotnet ef migrations has-pending-model-changes --project src/Infrastructure/SouqSmart.Infrastructure --startup-project src/Infrastructure/SouqSmart.Infrastructure` → `No changes have been made to the model since the last migration.`
- Migrations folder: 14 migrations (15 `.cs` incl. snapshot). Route guard 139, table guard 70. Git: S10 files committed on `backend-implementation`; `Souq-Smart-S5-Continuation-Handoff.md` stays untracked.
- CI exact-count gate values (`.github/workflows/api.yml` + `tests/SouqSmart.Tests/database-test-baseline.txt`): baseline **119** (was 105). GitHub Actions was NOT run and is not claimed.

### Mutation proofs (protection disabled → named test FAILED → restored → passes)

Every mutation was applied to a temporary copy, the named test run, the file restored, the restore build passed with 0 warnings / 0 errors, and the S10 database tests passed again (14/14).

| # | Protection | Exact way disabled | Failing test |
|---|---|---|---|
| M1 | Create idempotency item-set advisory lock | `AcquireItemSetLockAsync` call removed in `CreateInstallationHandler` | `Proof1_concurrent_duplicate_open_installation_requests_create_one_row_and_return_it` (1/1 failed) |
| M2 | Provider schedule advisory lock | schedule advisory lock removed in `InstallationStore` | `Proof2_concurrent_assignments_to_the_same_provider_and_slot_book_at_most_capacity` (1/1 failed) |
| M3 | Row lock on installation request | `FOR UPDATE` removed from `LockRequestAsync` | `Proof3_concurrent_provider_start_has_one_winner_only` (3/3 failed; a barrier decorator was added to make the race deterministic) |
| M4 | Evidence required before customer confirmation | evidence check removed in `ConfirmInstallationHandler` | `Proof4_customer_confirmation_without_provider_evidence_is_refused_and_writes_nothing` (1/1 failed) |
| M5 | Expiry age guards | age guards removed from the expiry list and conditional update | `Proof3_the_real_di_expiry_worker_uses_database_time_and_expires_once` (1/1 failed) |
| M6 | Expiry worker database clock | `GetTransactionNowAsync` replaced with application clock `+30d` in list and per-row paths | `Proof3_the_real_di_expiry_worker_uses_database_time_and_expires_once` (1/1 failed) |
| M7 | Conditional expiry status guard | status predicate removed from the conditional expiry update | `Proof2_expiry_versus_a_concurrent_schedule_has_exactly_one_winner` (3/5 runs failed; race-dependent) |

### Real-API smoke (disposable PostgreSQL, API on 127.0.0.1:4020, DB `s10smoke`, scripted with Bun fetch; redacted)

Seeding: roles, provider, approved company, delivered order/vendor order/items and one evidence `file_assets` row by SQL; customer, other customer, provider and admin accounts registered and email-verified through the API (dev code delivery log, operator opt-in, Development only). Output (all checks passed):

```
API up
users registered and verified
seeded
PASS create installation 201
PASS create status Requested
PASS create reference IR-
PASS replay returns 200 same id
PASS customer list total 1
PASS customer detail 200
PASS provider phone hidden before assign
PASS other customer 404
PASS anonymous 401
PASS admin list total 1
PASS admin assign 200 Scheduled
PASS provider phone revealed after assign
PASS provider list total 1
PASS provider start 200 InProgress
PASS provider complete 200
PASS appointment Completed, request InProgress
PASS customer confirm 200 Completed
PASS provider rating updated
PASS second installation 201
PASS second assign 200
PASS second start 200
PASS confirm without evidence 409
PASS reschedule 200 Assigned
PASS old appointment Rescheduled, new Requested
PASS consultation create 201
PASS consultation reference CR-
PASS consultation duplicate 409 with detail id
PASS consultation list total 1
PASS consultation detail 200
PASS other customer consultation 404
PASS video channel 403 FEATURE_DISABLED
PASS log has no street address
PASS log has no session token
PASS log has no evidence id
RESULT pass=34 fail=0
```

Divergences/notes: the smoke seeded the evidence file asset because upload is `503` (OD-25); the second installation used a different window because slot capacity counts the first (Completed) appointment; admin used the verified session with the Admin role added by SQL (no 2FA enrolment in the smoke); the dev-only verification-code log prints the email + code when `Auth:LogVerificationCodes=true` (refused in Production at startup).

### Authorization sweep over all 139 routes

Composition: 125 pre-S10 served routes = sweep table in `docs/handoff/phase-6-s9-implementation.md` §6; 14 S10 routes = `S10RouteAccessTests` (401 without session, wrong-role 403 matrix, foreign customer 404, provider scoping, vendor read access, admin 2FA rule, rate-limit buckets 429) plus `S10InstallationHttpTests`, `S10ConsultationHttpTests`, `S10RateLimitTests`, and `AuthorizationSweepTests` (admin assign added).

| Route group (served count) | Sweep evidence |
|---|---|
| auth (13), account (8), notifications (2), files (3) | S1/S2 suites + S9 sweep table |
| companies (3), admin/companies (5), vendor/profile (2), vendor/documents (1), vendor/application (2) | S2 suites + S9 sweep table |
| products (6), categories (2), brands (2), search (1), compatibility (1) | S3 suites + S9 sweep table |
| vendor/products (6), vendor/offers (3), vendor/inventory (2), vendor/selling-status (1), vendor/brand-requests (1), vendor/category-requests (1), admin/products (3), admin/brand-requests (3), admin/category-requests (3) | S4/S5 suites + S9 sweep table |
| cart (7), wishlist (3) | S6 suites + `AuthorizationSweepTests` |
| checkout (3), orders (5), vendor/orders (3), shipping (1), shipments (1) | S7 suites + `AuthorizationSweepTests` |
| payments (4), webhooks (1), vendor/settlements (1), vendor/transactions (1), admin/payments (2), admin/settlements (2) | S8 `S8RouteAccessTests` + S8 handoff §6 |
| quotations (9), quotation-offers (1), vendor/quotation-requests (2), vendor/quotation-offers (2), property-types (1), room-types (1), admin/quotations (1) | S9 `S9RouteAccessTests` + `S9QuotationFlowHttpTests` + `S9RateLimitTests` |
| installations (5), consultations (3), admin/installations (2), provider/installations (4) = 14 | `S10RouteAccessTests`, `S10InstallationHttpTests`, `S10ConsultationHttpTests`, `S10RateLimitTests`, `AuthorizationSweepTests` |

Counts: 125 + 14 = 139. Holes found and fixed during S10 review: vendor read access missing on `GET /installations/:id`; `allowedActions`/`canConfirm` disagreed with handlers; reschedule did not notify the provider; reassign left an old `Scheduled` appointment active; `ValidateWindows` rejected a window ending exactly at the end hour; input lengths were not validated; a failed expiry `SaveChanges` could poison the batch.

### COVERAGE

- **Routes**: 139 served routes of the 150-row endpoint registry (`docs/api/endpoint-registry.md`) = **93%**. The served route table is the 139-entry `ExpectedRoutes` guard in `SchemaAndRoutesTests`.
- Matching against the registry: 118 of 150 registry rows match a served route by method and path shape; 32 registry rows are not served; 21 served routes are accepted proposals/renamed routes outside the registry shape (for example `auth/2fa/setup`, `auth/recover-2fa`, `quotation-offers/{id}/pdf`, `admin/quotations/{id}/assign`, `admin/installations/{id}/assign`, `provider/installations/{id}/start`).
- Not served (32 registry rows) grouped by the real slice names:
  - **S11 After-sales, reviews & support (14)**: `GET /products/{id}/reviews`, `GET /companies/{id}/reviews`, `POST /returns`, `GET /returns/{id}`, `GET /warranties`, `POST /reviews`, `PATCH /reviews/{id}`, `GET/POST /support/tickets`, `GET /support/tickets/{id}`, `GET/POST /conversations`, `GET/POST /conversations/{id}/messages`.
  - **S12 Marketing, subscriptions & content (10)**: `GET /promotions`, `GET /subscription-plans`, `GET/POST /vendor/promotions`, `PATCH /vendor/promotions/{id}`, `GET/POST /vendor/subscription`, `GET/POST /vendor/campaigns`, `PATCH /vendor/campaigns/{id}`.
  - **S13 Admin oversight (8)**: `GET /admin/dashboard`, `GET /admin/users`, `PATCH /admin/users/{id}/status`, `GET /admin/orders`, `GET /admin/quotations`, `GET /admin/returns`, `GET /admin/reports`, `GET /admin/audit-logs`.
- **Entities**: 70 tables shipped of the 74 spec entities = **95%**. S10 added 4 (`service_providers`, `installation_requests`, `installation_appointments`, `consultation_requests`). Remaining: S11 = 7, S12 = 5, S13 = 0; the planned remainder exceeds 74 because the 70 shipped tables include accepted proposal tables.

## 7. Constraints and guardrails for the next agent

- Do not touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`; never open `.env`; never contact or migrate real Supabase; `Souq-Smart-S5-Continuation-Handoff.md` stays untracked; no rename/push/merge/history rewrite; never claim CI passed (owner confirms GitHub Actions).
- Keep database-clock decisions, advisory/row locks, RLS in the same migration, config-driven rate limits, real-DI workers, and the evidence-before-confirmation rule (INV-62). Do not invent pricing, tax, commission or storage policy (OD-01/02/04/05/25).
- Quality gate for every commit: Release build 0 warnings / 0 errors; relevant tests pass; database-test-baseline updated in the same commit only after a real PostgreSQL run; CI exact-count gate follows the baseline.

## 8. Explicitly not done / divergences

- NOT VERIFIED: GitHub Actions (owner confirms; never claimed). S10 changes are committed on `backend-implementation` and not merged. The S10 migration was applied once to the configured test project by the design-time factory (see §6 deviation); no other Supabase contact.
- Contract divergences kept: admin consultation read uses `admin.installations.read/manage` (no admin consultation permission or admin consultation routes in the slice); vendor list is not served (vendor read is `GET /installations/:id` only); `GET /installations/:id` provider phone is revealed only after an appointment is `Scheduled`; explicit assign start/end must be on the same UTC date; a `Completed` appointment still counts toward slot capacity; consultation duplicate returns `409 CONFLICT` with `detail` = existing id; `Video`/`InPerson` channels return `403 FEATURE_DISABLED`; `satisfied=false` confirmation records a failure and notifies admin (no refund/re-visit policy invented); no pricing fields; no storage (evidence file asset must already exist and be owned by the provider).
- Debt: rate limits verified locally/tests/smoke only; Supabase pre-apply checklist is operator-run; OD-25 storage closed; OD-01/02/04/05 open; no dev-only seeder exists in the repository (smoke seeded by SQL); no admin consultation queue; no consultant assignment route; consultation cancel has no route (contract gap); provider notifications written for assign/reschedule only.

## 9. Next phase — first actions

Ready-to-use S11 prompt: "Start S11 (After-sales, reviews & support) on the current branch (`backend-implementation`; do not rename, push, merge or rewrite history). Do not redo S1..S10. Never touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`, never open `.env`, never contact real Supabase. Gate: read `docs/handoff/phase-6-s10-implementation.md` and confirm its checks; run the full suite on a fresh disposable PostgreSQL 16.4 (expected 493 tests, 119 database). Authority: `docs/backend/04-implementation-slices.md` §S11, its contract and domain docs. Follow the existing rules: RLS in the same migration, config-driven rate limits, real-DI workers with a controllable database clock, mandatory PostgreSQL proofs with barrier tests and a mutation proof for every protection, HTTP access tests for every route, authorization sweep extension, CI exact-count gate (baseline file exact match), documented contract divergences, no invented policy (OD-01/02/04/05/25 untouched), redacted real-API smoke, 10-section handoff + README row, stop with at most 5 blocking questions."

## 10. Handoff acceptance checklist

- [x] Build 0 warnings / 0 errors; 493/493 tests (119 database + 374 non-database); no model drift; S10 changes committed on `backend-implementation`.
- [x] Mandatory proofs + mutation table (M1–M7) recorded.
- [x] Real-API smoke on disposable PostgreSQL, redacted, 34/34 checks.
- [x] Review fixes after the opencode session recorded and covered by tests.
- [x] Sweep table (139 routes), CI exact-count value (119), COVERAGE against endpoint registry and route guard, AM-04 recorded.
- [x] Temp files and disposable cluster cleaned up; S10 set to COMPLETE; S11 not started.

### Blocking questions (≤ 5; each with recommended answer)

1. **Commit S10**: resolved — the owner asked to commit, push and open a pull request. The S10 changes are committed on `backend-implementation` and pushed; the PR is open against the default branch.
2. **Test project migration**: the S10 migration was applied to the configured test project by the design-time factory (see §6). Recommended: owner confirms the test project state; no further action unless the owner wants the migration rolled back there.
3. **Admin consultation routes**: no admin consultation queue or permission exists. Recommended: add with the S13 admin oversight slice; not blocking S11.
4. **Evidence upload**: `POST /files` is still `503` (OD-25), so provider evidence cannot be uploaded through the API yet. Recommended: keep closed until OD-25 is decided; tests and smoke seed the file asset row.
5. **Slot capacity and Completed appointments**: a `Completed` appointment still occupies its window. Recommended: keep until real scheduling data exists; it does not block S11.
