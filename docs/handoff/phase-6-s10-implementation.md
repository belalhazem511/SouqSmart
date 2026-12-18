# Phase 6.12 — S10 Installation & consultation (closure handoff)

## 1. Phase identity and status

- Phase: 6.12 — S10 Installation & consultation (implementation + closure).
- Status: **COMPLETE** (closure, 2026-12-18). S11 not started.
- Branch: `backend-implementation` (not renamed, not pushed, not merged, no history rewrite).
- Base commit: `cc6dbdd`. S10 implementation commit: `f229965` (migration, domain, handlers,
  controllers, expiry worker, tests, docs). Closure commits on this branch: `2b689f7` (slot
  capacity fix + proof), `402c7ec` (technician name fix + response equality), `1968ccf` (route role,
  body-id and rate-limit tests), `25a33e1` (remote migration guard + runbook/AGENTS), plus the docs
  commit recorded in `docs/handoff/phase-6-s10-closure-progress.md`.
- Next phase: S11 (after-sales, reviews and support); see §9.

## 2. Objective and acceptance criteria

S10 implements installation and consultation per `docs/backend/04-implementation-slices.md` §S10
(8 routes, 4 entities, one migration `InstallationAndConsultation`) plus accepted PA-30…PA-35
(6 admin/provider routes) → 14 routes, 139 total.

| Criterion | State |
|---|---|
| 14 routes (8 slice + PA-30…PA-35), error envelope, cookie session + CSRF, permissions | **IMPLEMENTED, VERIFIED** (route guard 139, HTTP tests, smoke) |
| 4 tables + RLS in the same migration, 2 sequences, partial unique index | **IMPLEMENTED, VERIFIED** (table guard 70, migration count 14, `RowLevelSecurityTests`, local 71/71 RLS) |
| Create installation: idempotent per open item set, advisory lock + partial unique index, delivered items only, area coverage, provider availability | **IMPLEMENTED, VERIFIED** (DB Proof1 ×2, mutation M1, HTTP, smoke) |
| Admin assign: verified approved provider, coverage, slot capacity, provider schedule advisory lock | **IMPLEMENTED, VERIFIED** (DB Proof2 ×2, mutation M2, HTTP, smoke) |
| Provider start/complete/fail scoped to own assignment; complete requires owned evidence file | **IMPLEMENTED, VERIFIED** (DB Proof3 ×3, mutations M3/M4, HTTP, smoke) |
| Customer confirm requires provider evidence (INV-62), idempotent, rating updates provider once | **IMPLEMENTED, VERIFIED** (DB Proof4 ×2, mutation M4, HTTP, smoke) |
| Reschedule: old appointment `Rescheduled`, new row `Requested`, request `Assigned`, provider notified | **IMPLEMENTED, VERIFIED** (DB Proof2/Proof3, HTTP, smoke) |
| Consultation create: duplicate open request within window → 409 with existing id; channel feature gate; expiry worker via real DI with database clock | **IMPLEMENTED, VERIFIED** (DB 4 tests, mutations M5/M6/M7, HTTP, smoke) |
| Vendor read access on `GET /installations/:id` (active company context + `VendorCatalogRead`) | **IMPLEMENTED, VERIFIED** (`S10RouteAccessTests`) |
| Mandatory PostgreSQL proofs + mutation proof for every protection | **VERIFIED** (§6 mutation table M1–M7 + G1 guard) |
| Security tests for all 14 routes + authorization sweep over all 139 routes | **VERIFIED** (139-route sweep table in §6) |
| Provider `technicianName` accepted and stored; every write response equals the stored row | **IMPLEMENTED, VERIFIED** (`402c7ec`, `S10ResponseEqualityTests` found the defect first) |
| Slot capacity: terminal statuses never block a future window | **IMPLEMENTED, VERIFIED** (`2b689f7`, failing-first DB test; rule in §4) |
| Remote-apply guard for `dotnet ef` and `db:migrate*` scripts | **IMPLEMENTED, VERIFIED** (`25a33e1`, 22 guard tests + mutation G1, runbook/AGENTS) |
| Soak: S10 DB tests ×100, full suite ×5 + `DOTNET_PROCESSOR_COUNT=1` | **VERIFIED** (§6, local PostgreSQL only) |
| Dependency and license report for S10 additions | **VERIFIED** (no package added in S10 or closure; §6) |
| Coverage mechanically against `docs/api/endpoint-registry.md` and the real route table | **VERIFIED** (116/150 registry rows matched, 139 served routes, 23 served outside registry; §6) |
| Logical closure commits, each built and tested in a temporary git worktree | **VERIFIED** (§6 worktree table) |
| Final quality gate | **VERIFIED** (build 0/0, full suite twice, `has-pending-model-changes` clean; §6) |

## 3. Deliverables produced

Domain: `apps/api/src/Core/SouqSmart.Domain/Enums/InstallationEnums.cs`, `Entities/Installation.cs`
(`TechnicianName` now persisted on completion), `Entities/Consultation.cs`,
`Security/Permissions.cs`, `Localization/ErrorCodes.cs`, `ErrorMessages.cs`,
`Exceptions/AppException.cs`.

Infrastructure: `Configuration/InstallationSettings.cs`, `Configuration/ConsultationSettings.cs`;
`Persistence/DatabaseConnection.cs` (migration guard in `ResolveForMigrations`);
`Persistence/Configurations/InstallationConfigurations.cs`, `ConsultationConfigurations.cs`;
`Persistence/SouqSmartDbContext.cs`; `Persistence/UniqueViolationMapper.cs`;
`Persistence/Migrations/20261217154900_InstallationAndConsultation.cs` (+ designer, snapshot);
`Persistence/Stores/InstallationStore.cs` (capacity counts active appointments only),
`ConsultationStore.cs`; `DependencyInjection.cs`.

Application: `Common/Abstractions/IInstallationStore.cs`, `IConsultationStore.cs`,
`IInstallationSettings.cs`; `Common/Models/DocumentRefDto.cs`, `StatusEventDto.cs`;
`Features/Installations/{InstallationDtos,InstallationRequests,InstallationProvider,InstallationAssignment}.cs`;
`Features/Consultations/{ConsultationDtos,ConsultationRequests,ConsultationExpiry}.cs`.

API: `Controllers/InstallationsController.cs`, `ConsultationsController.cs`,
`AdminInstallationsController.cs`, `ProviderInstallationsController.cs`;
`HostedServices/ConsultationExpiryService.cs`; `Extensions/Extensions.cs`;
`Middlewares/GlobalExceptionHandlingMiddleware.cs`; `Security/RateLimiting/{AuthRateLimiting,PublicRateLimiting}.cs`;
`appsettings.json`.

Tests: `apps/api/tests/SouqSmart.Tests/S10/Database/InstallationConcurrencyTests.cs` (11 PostgreSQL
tests, including terminal-status capacity), `S10/Database/ConsultationConcurrencyTests.cs` (4);
`S10/{InMemoryInstallationStore,InMemoryConsultationStore,S10TestHost,S10TestSupport,S10InstallationHttpTests,S10ConsultationHttpTests,S10RouteAccessTests,S10RateLimitTests,S10ResponseEqualityTests}.cs`
(28 non-database tests); `DatabaseConnectionTests.cs` (guard tests);
`S1/SchemaAndRoutesTests.cs` (70 tables, 139 routes); `S5/InternalSystemRequestTests.cs`;
`S2/S3/S4/Database/*ConstraintTests.cs` (14 migrations, last `InstallationAndConsultation`);
`Authorization/AuthorizationSweepTests.cs`; `GlobalUsings.cs`; `database-test-baseline.txt` (120).

Docs: `docs/backend/01-amendments.md` (AM-04), `docs/database/production-apply-runbook.md`
(guard, flag rules, persistent-env rules, test-project state, 14/71 counts),
`docs/handoff/phase-6-s10-implementation.md`, `docs/handoff/phase-6-s10-closure-progress.md`,
`docs/handoff/README.md` (row 6.12), `AGENTS.md` (migration guard and frozen migrations).

14 routes: `GET/POST /api/v1/installations`; `GET /api/v1/installations/{id}`;
`POST /api/v1/installations/{id}/{reschedule,confirm}`; `GET/POST /api/v1/consultations`;
`GET /api/v1/consultations/{id}`; `GET /api/v1/admin/installations`;
`POST /api/v1/admin/installations/{id}/assign`; `GET /api/v1/provider/installations`;
`POST /api/v1/provider/installations/{id}/{start,complete,fail}`.

## 4. Decisions and defaults applied

- **AM-04**: `InstallationAppointmentStatus` = `Requested | Scheduled | InProgress | Completed | Failed | Cancelled | Rescheduled`; `ConsultationTopic` = `Design | ProductSelection | Installation | Other`. `Confirmed` and `NoShow` are not used.
- **Database clock**: every decision timestamp (create, assign, reschedule, confirm, start, complete, fail, consultation create and expiry) comes from `store.GetTransactionNowAsync` (`SELECT now()` inside the transaction), matching S9. Application clock is used only for non-decision timestamps.
- **Locks**: advisory lock on `(customer, open item-set key)` for create idempotency; advisory lock on `(provider, schedule)` for assign/reschedule slot capacity; `FOR UPDATE` row lock on the installation request for every transition; advisory lock on `(customer, topic)` for consultation duplicate check. Partial unique index is the final backstop for one open request per item set.
- **Slot capacity rule (closure `2b689f7`)**: only active appointment statuses count toward a provider's capacity: `Requested`, `Scheduled`, `InProgress`. `Completed`, `Failed`, `Cancelled` and `Rescheduled` never count and never block any window, including a future window. A window is bound to a **UTC calendar date** plus UTC time range (`PreferredWindowInput(Date, From, To)` → `StartUtc`/`EndUtc` on that date); preferred windows are 1–3, `from < to`, inside working hours 8–20 UTC; capacity default `SlotCapacityPerWindow = 1`; overlap test is `scheduled_start < window_end AND scheduled_end > window_start`; explicit assign start/end must be on the same UTC date.
- **Evidence**: provider `complete` requires an `evidenceFileId` owned by the provider; customer `confirm` refuses without provider evidence (`409 INSTALLATION_COMPLETION_EVIDENCE_REQUIRED`, INV-62). File upload is still `503` (OD-25), so tests and smoke seed the `file_assets` row by SQL.
- **Provider completion fields (closure `402c7ec`)**: `notes` → `completion_notes`, `technicianName` → `technician_name` (was dropped before the closure fix).
- **Consultation**: `Phone` enabled; `Video` and `InPerson` disabled → `403 FEATURE_DISABLED`; paid disabled (if enabled without approved pricing → `409 POLICY_TBD`); duplicate open request for the same topic within 300 s → `409 CONFLICT` with `detail` = existing id; expiry window 1440 min; worker sweep 60 s, batch 200, backoff 900 s.
- **Permissions**: `installation.read/write` (customer/business), `provider.installation.read/write` (ServiceProvider), `consultation.read/write` (customer/business), `admin.installations.read/manage` (Admin/SuperAdmin). Admin consultation read uses `admin.installations.read/manage` because no admin consultation permission exists. Staff holds no S10 permission (403 on all 14 routes). Vendor keeps customer permissions and can read `GET /installations/:id` only for its own vendor order. Admin holds all permissions but has no provider row (provider mutations answer 404).
- **Rate limits**: `installation-create` (10/min, burst 20), `installation-write` (30/min, burst 60), `consultation-create` (10/min, burst 20), `consultation-write` (30/min, burst 60); list/detail routes use `authenticated-write`.
- **Remote-apply guard (closure `25a33e1`)**: `DatabaseConnection.ResolveForMigrations` accepts only exact hosts `127.0.0.1`, `localhost`, `::1` (all hosts in a multi-host string must be local). Anything else is refused unless the process environment has `SOUQ_ALLOW_REMOTE_MIGRATE=yes` (trimmed, case-insensitive). The refusal message names only `SOUQ_ALLOW_REMOTE_MIGRATE`, never a host, user or password. `dotnet ef` design-time commands and the `db:migrate*` scripts use this path; runtime `DatabaseConnection.Resolve` is unchanged. The flag is for one deliberate remote apply in that shell only and is removed afterwards; `DIRECT_URL` and `DATABASE_URL` are never persistent user environment variables.
- **Frozen migration**: `20261217154900_InstallationAndConsultation.cs`, its Designer and the model snapshot were generated 2026-12-17 17:49 +0200 and not changed by the later review fixes (handler/store/test files changed 2026-12-18 12:28–12:44). Git history has one commit adding them (`f229965`). Local model matches the migration (`has-pending-model-changes` clean). The remote test project has the 13 rehearsal migrations (last `20261217125509_RevokePublicFunctionExecute`) plus `InstallationAndConsultation` applied (14 history rows; deviation in §8). No corrective migration is planned; the owner verifies the remote schema read-only with runbook §5 (including 6b). If the remote differs, the fix is a new corrective migration tested on local PostgreSQL.
- **Review fixes applied after the opencode session** (all covered by tests): database clock in installation and consultation handlers; vendor read access on `GET /installations/:id`; `ValidateWindows` end-hour boundary; reschedule notifies the assigned provider; reassign marks an old `Scheduled` appointment `Rescheduled`; `allowedActions`/`canConfirm` aligned with handlers; input length validation; `IConsultationStore.ClearChanges()` in the expiry catch so a failed `SaveChanges` cannot poison the batch.

## 5. Open decisions and launch blockers

Open decisions (unchanged): **OD-01** commission rate, **OD-02** tax rate, **OD-04** invoice content/tax presentation, **OD-05** fulfilment responsibility and installation pricing, **OD-25** storage. S10 invented no price, no rate and stored no file. No decision blocks starting S11.

**Launch blockers (must be resolved before production launch):**

1. **Provider completion needs an evidence file, but upload answers 503 (OD-25).** Installations cannot be completed through the API in production until OD-25 storage is decided and `POST /files/uploads` works. Tests and smoke seed the file asset row by SQL.
2. **Consultations have no admin or provider route to answer them.** There is no admin consultation queue, no consultant assignment/complete/cancel route and no provider consultation surface. A consultation stays `Requested` until it expires.
3. **Vendor and provider notifications for quotation and installation events.** Vendor notifications are not written for quotation events (S9); provider notifications exist for installation assign/reschedule only; customer/admin notifications cover the rest. Decide the full notification matrix before launch.
4. **Offer PDF Arabic support.** The quotation offer PDF (on-demand, hand-written, no dependency) is English/ASCII only.
5. **Pinned packages receive no security patches.** NuGet and pnpm versions are pinned; there is no automated dependency-update process. Review before launch.
6. **Rate limits are verified only locally.** Forwarded-header handling behind a production proxy (`RateLimits:TrustForwardedFor`) is off by default and not verified against the real proxy.
7. **Production apply is pending.** The runbook was rehearsed on the empty test project only; nothing has been applied to production. The owner runs the production apply with the guard flag only in that shell.

## 6. Verified repository state

Environment: fresh disposable local PostgreSQL 16.4 at `127.0.0.1:55433` (`/tmp/s10close`), started for
this closure; database `s10baseline` for migration check, database `postgres` as the test fixture
maintenance database. Every database command printed `LOCAL` from the effective process environment
before it ran, with `DIRECT_URL`/`DATABASE_URL` passed explicitly. No `.env` was opened. No hosted
database was contacted. The cluster was stopped and temp files deleted after the final gate.

**Baseline (before any change):** migrations applied from zero to `s10baseline`: 14 migrations (last
`20261217154900_InstallationAndConsultation`), 71 public tables (70 application +
`__EFMigrationsHistory`), RLS on 71/71, 0 policies, 150 unique indexes (31 partial), 0 invalid
indexes. `dotnet build SouqSmart.slnx -c Release` → 0 warnings / 0 errors. Non-database tests
374/374, database tests 119/119 (493 total). `has-pending-model-changes`: `No changes have been
made to the model since the last migration.` Route guard 139, table guard 70.

**Closure checks (raw results):**

- `dotnet build SouqSmart.slnx -c Release` → `0 Warning(s)`, `0 Error(s)`, `Build succeeded.`
- Guard tests: `DatabaseConnectionTests` plus the slot capacity proof: 72/72 passed at the time of
  the guard change; full non-database suite passes in the soak/gate runs below.
- Slot capacity failing-first proof: the new PostgreSQL test
  `Slot_capacity_ignores_terminal_statuses_and_never_blocks_a_future_window` failed before the fix
  (`assign.Ok` false, `APPOINTMENT_SLOT_UNAVAILABLE`) and passes after it. Existing DB S10 tests
  14 + new 1 = 15.
- Technician name defect: `S10ResponseEqualityTests.Every_s10_write_response_matches_the_stored_rows`
  failed first (`appointments[1].TechnicianName` expected `"Tech One"`, found null); fixed in
  `402c7ec`; test passes.
- Migrations folder: 14 migrations. Schema: 70 tables (+ history), 139 routes.
- CI exact-count gate values (`.github/workflows/api.yml` reads `tests/SouqSmart.Tests/database-test-baseline.txt`):
  baseline **120** (was 119; S10 closure adds the terminal-status PostgreSQL test). GitHub Actions
  was NOT run and is not claimed.

### Mutation proofs (protection disabled → named test FAILED → restored → passes)

M1–M7 were proved during S10 implementation (recorded below, restored and re-run). **G1** is the new
closure guard mutation.

| # | Protection | Exact way disabled | Failing test |
|---|---|---|---|
| M1 | Create idempotency item-set advisory lock | `AcquireItemSetLockAsync` call removed in `CreateInstallationHandler` | `Proof1_concurrent_duplicate_open_installation_requests_create_one_row_and_return_it` (1/1 failed) |
| M2 | Provider schedule advisory lock | schedule advisory lock removed in `InstallationStore` | `Proof2_concurrent_assignments_to_the_same_provider_and_slot_book_at_most_capacity` (1/1 failed) |
| M3 | Row lock on installation request | `FOR UPDATE` removed from `LockRequestAsync` | `Proof3_concurrent_provider_start_has_one_winner_only` (3/3 failed; a barrier decorator made the race deterministic) |
| M4 | Evidence required before customer confirmation | evidence check removed in `ConfirmInstallationHandler` | `Proof4_customer_confirmation_without_provider_evidence_is_refused_and_writes_nothing` (1/1 failed) |
| M5 | Expiry age guards | age guards removed from the expiry list and conditional update | `Proof3_the_real_di_expiry_worker_uses_database_time_and_expires_once` (1/1 failed) |
| M6 | Expiry worker database clock | `GetTransactionNowAsync` replaced with application clock `+30d` in list and per-row paths | `Proof3_the_real_di_expiry_worker_uses_database_time_and_expires_once` (1/1 failed) |
| M7 | Conditional expiry status guard | status predicate removed from the conditional expiry update | `Proof2_expiry_versus_a_concurrent_schedule_has_exactly_one_winner` (3/5 runs failed; race-dependent) |
| G1 | Remote-apply guard (`DatabaseConnection.GuardMigrations`) | changed `if (hosts.Length > 0 && hosts.All(IsLocalHost))` to `if (hosts.Length > 0 || hosts.All(IsLocalHost))` (every host treated as local) | `ResolveForMigrations_RemoteOrLookalikeHost_IsRefusedWithoutTheFlag` (8/8 failed); restored and rebuilt → 8/8 passed |

### Soak and repeated runs (local PostgreSQL 16.4 only)

- S10 database tests in a loop of 100 runs (`FullyQualifiedName~SouqSmart.Tests.S10.Database`,
  15/15 tests per run): **100/100 runs passed, 0 failures** (each run 15/15; failure directory empty).
- Full suite 5 times in a row: **5/5 runs passed, 521/521 each (401 non-database + 120 database), 0 failures**.
- Full suite once with `DOTNET_PROCESSOR_COUNT=1`: **passed 521/521 in 3 m 2 s, 0 failures**.
- Any single failure: none skipped, none retried; failure output (test log, TRX, PostgreSQL log)
  would be captured under `/tmp/s10close/soak/failures` (deleted with temp files at the end).
- No sleeps were added to any test; concurrency tests assert invariants (winner count, persisted
  state) and accept either legitimate loser error code where the contract allows it.

### Logical commits and worktree verification

Each closure commit was checked out in a temporary git worktree (`/tmp/s10close/wt-cN`), built in
Release and tested with the tests that exist at that commit on the disposable local PostgreSQL.

| Commit | Scope | Worktree build | Worktree tests |
|---|---|---|---|
| `2b689f7` | slot capacity fix + PostgreSQL proof + baseline 120 | 0 warnings / 0 errors | 494/494 passed (374 non-database + 120 database) |
| `402c7ec` | technician name fix + response equality test | 0 warnings / 0 errors | 495/495 passed (375 non-database + 120 database) |
| `1968ccf` | route roles, body ids, all 14 rate-limit buckets | 0 warnings / 0 errors | 499/499 passed (379 non-database + 120 database) |
| `25a33e1` | remote migration guard + tests + AGENTS/runbook | 0 warnings / 0 errors | 521/521 passed (401 non-database + 120 database) |
| Docs commit | this handoff, README, closure progress log | (docs only) | n/a |

Note: the S10 implementation itself was already committed as one commit `f229965` before this
closure task. History rewrite is forbidden, so the ideal per-category history (migration + domain,
handlers, controllers, worker, tests, docs) was not recreated; the implementation commit contains
all those categories, and the closure commits above add the remaining fixes, guard, tests and docs.

### Authorization sweep over all 139 routes (complete route list)

Every served route is listed below with its authorization evidence. `401` means anonymous access is
refused (or the route is public by design and marked public); role/ownership tests use the named
test classes; `S10` route tests cover all 14 S10 routes (401, Staff 403, cross-role matrix, foreign
customer/provider/vendor 404, body ids, response equality, 429 per bucket).

| Route family (served count) | Routes (all listed) | 401 / public | Wrong role / ownership evidence |
|---|---|---|---|
| auth (13) | `POST /auth/register`, `/auth/login`, `/auth/google`, `/auth/verify-email`, `/auth/resend-code`, `/auth/forgot-password`, `/auth/reset-password`, `/auth/2fa/setup`, `/auth/2fa/enable`, `/auth/verify-2fa`, `/auth/recover-2fa`, `/auth/logout`; `GET /auth/me` | public auth routes; `me`/`logout`/2FA require session (`AuthorizationTests`) | `AuthorizationTests`, `AuthenticationFlowTests`, `TwoFactorEnrollmentTests`, `RecoveryCodeTests`, `SecurityPrimitiveTests` |
| account (8) | `GET/PATCH /account/profile`, `POST /account/switch-role`, `POST /account/deactivate`, `GET/POST /account/addresses`, `PATCH/DELETE /account/addresses/{id}` | session required (`AuthorizationTests`) | `AuthorizationTests` (own profile/address; foreign address 404), `RateLimitAccountTests`, `RateLimitAddressTests` |
| notifications (2) | `GET /notifications`, `PATCH /notifications/{id}/read` | session required (`AuthorizationTests`) | `AuthorizationTests` (foreign notification 404/own rows only) |
| companies public (3) | `GET /companies`, `GET /companies/{id}`, `GET /companies/{id}/products` | public by design | `CompanyMembershipTests`, `CompanyAdminTests` (only approved/visible rows) |
| files (3) | `POST /files/uploads`, `POST /files/uploads/{id}/complete`, `GET /files/{id}` | session required (`S5RouteAccessTests`/`AuthorizationTests`) | `FileAssetTests` (another user's file 404), `AuthorizationTests`; upload fails closed 503 until OD-25 |
| vendor onboarding (5) | `GET/PATCH /vendor/profile`, `POST /vendor/documents`, `POST /vendor/application`, `POST /vendor/application/reopen` | session required (`AuthorizationTests`) | `VendorOnboardingTests`, `CompanyMembershipTests` (active membership company only; role/membership 403), `AuthorizationTests` |
| admin companies (5) | `GET/POST /admin/companies`, `POST /admin/companies/{id}/approve`, `POST /admin/companies/{id}/reject`, `PATCH /admin/companies/{id}/status` | session required; admin 2FA enforced | `CompanyAdminTests` (customer 403), `AuthorizationTests`, `AuthorizationSweepTests` |
| catalog public (12) | `GET /products`, `GET /products/{id}`, `GET /products/{id}/variants`, `GET /products/{productId}/offers`, `POST /products/{productId}/stock-alerts`, `POST /products/compare`, `GET /categories`, `GET /categories/{id}/attributes`, `GET /brands`, `GET /brands/{id}/products`, `GET /search`, `POST /compatibility/check` | public by design (stock alert needs session per tests) | `CatalogBrowseTests`, `ProductDetailTests`, `CategoryBrandTests`, `SearchTests`, `CompatibilityTests`, `PublicOfferHttpTests`, `PublicRateLimitingTests`, `S5RouteAccessTests` |
| vendor catalog (14) | `GET/POST /vendor/products`, `PATCH /vendor/products/{id}`, `POST /vendor/products/import/preview`, `POST /vendor/products/import/confirm`, `POST /vendor/products/{productId}/offers`, `GET /vendor/offers`, `PATCH /vendor/offers/{offerId}`, `POST /vendor/offers/{offerId}/archive`, `GET /vendor/inventory`, `PATCH /vendor/inventory/{inventoryId}`, `PATCH /vendor/selling-status`, `POST /vendor/brand-requests`, `POST /vendor/category-requests` | session required; `S5RouteAccessTests` | `VendorProductTests`, `VendorOfferHttpSecurityTests`, `VendorInventoryHttpSecurityTests`, `VendorWriteResponseTests`, `ProductImportTests`, `BrandCategoryRequestTests`, `S5RouteAccessTests` (customer 403; foreign company rows 404; approval/paused gates) |
| admin catalog governance (9) | `GET /admin/products`, `POST /admin/products/{id}/approve`, `POST /admin/products/{id}/reject`, `GET /admin/brand-requests`, `POST /admin/brand-requests/{id}/approve`, `POST /admin/brand-requests/{id}/reject`, `GET /admin/category-requests`, `POST /admin/category-requests/{id}/approve`, `POST /admin/category-requests/{id}/reject` | session required; admin 2FA enforced | `AdminProductTests` (customer 403), `BrandCategoryRequestTests`, `AuthorizationSweepTests`, `AuthorizationTests` |
| cart (7) | `GET /cart`, `POST /cart/items`, `PATCH /cart/items/{itemId}`, `DELETE /cart/items/{itemId}`, `POST /cart/merge`, `POST /cart/apply-coupon`, `DELETE /cart/coupon` | session or guest cookie; `S6RouteAccessTests` | `CartHttpTests`, `S6RouteAccessTests`, `AuthorizationSweepTests` (foreign cart line 404, guest cart isolation), `CartRateLimitTests` |
| wishlist (3) | `GET /wishlist`, `POST /wishlist/items`, `DELETE /wishlist/items/{itemId}` | session required; `S6RouteAccessTests` | `WishlistHttpTests` (foreign row 404), `S6RouteAccessTests` |
| checkout (3) | `POST /checkout/validate`, `POST /checkout/shipping-options`, `POST /checkout/confirm` | session required; `S7RouteAccessTests` | `CheckoutHttpTests`, `S7CrossOwnerTests`, `S7RouteAccessTests`, `S7RateLimitTests` |
| orders (4) | `GET /orders`, `GET /orders/{id}`, `POST /orders/{id}/cancel`, `GET /orders/{id}/tracking` | session required; `S7RouteAccessTests` | `S7CrossOwnerTests` (another customer 404), `S7RouteAccessTests` |
| vendor orders (3) | `GET /vendor/orders`, `GET /vendor/orders/{id}`, `PATCH /vendor/orders/{id}/status` | session + company context; `S7RouteAccessTests` | `S7CrossOwnerTests` (another company 404), `S5RouteAccessTests` |
| shipping areas (1) | `GET /shipping/areas` | public by design | `CheckoutHttpTests`, `S7RouteAccessTests` |
| shipment tracking (1) | `GET /shipments/{id}/tracking` | session required | `S7CrossOwnerTests` (other customer/company 404), `AuthorizationSweepTests` |
| payments & finance (12) | `POST /payments`, `GET /payments/{id}`, `POST /payments/{id}/retry`, `POST /payments/{id}/transfer-proof`, `POST /webhooks/payments/{provider}`, `GET /orders/{id}/invoices`, `GET /vendor/settlements`, `GET /vendor/transactions`, `GET /admin/payments`, `POST /admin/payments/{id}/confirm`, `GET /admin/settlements`, `POST /admin/settlements` | session required except signed webhook; `S8RouteAccessTests` | `S8RouteAccessTests`, `S8PaymentHttpTests` (cross-owner 404, admin 403/2FA, signature/HMAC webhook), `S8RouteAccessTests` |
| quotations (17) | `GET/POST /quotations`, `GET/PATCH /quotations/{id}`, `POST /quotations/{id}/submit`, `POST /quotations/{id}/cancel`, `GET /quotations/{id}/offers`, `POST /quotations/{id}/compare`, `POST /quotations/{id}/accept-offer`, `GET /quotation-offers/{id}/pdf`, `GET /vendor/quotation-requests`, `GET /vendor/quotation-requests/{id}`, `POST /vendor/quotation-offers`, `PATCH /vendor/quotation-offers/{id}`, `GET /property-types`, `GET /room-types`, `POST /admin/quotations/{id}/assign` | session required; `S9RouteAccessTests` | `S9RouteAccessTests` (401, wrong role 403, foreign customer/vendor 404, admin 2FA), `S9QuotationFlowHttpTests` (privacy, PDF re-check), `S9RateLimitTests` |
| installations & consultations (14) | `GET/POST /installations`, `GET /installations/{id}`, `POST /installations/{id}/reschedule`, `POST /installations/{id}/confirm`, `GET/POST /consultations`, `GET /consultations/{id}`, `GET /admin/installations`, `POST /admin/installations/{id}/assign`, `GET /provider/installations`, `POST /provider/installations/{id}/start`, `POST /provider/installations/{id}/complete`, `POST /provider/installations/{id}/fail` | session required; `S10RouteAccessTests` | `S10RouteAccessTests` (401, Staff 403 on all 14, cross-role matrix, foreign customer/provider/vendor 404, admin 2FA), `S10InstallationHttpTests` & `S10ConsultationHttpTests` (ownership, body ids, validation), `S10ResponseEqualityTests`, `S10RateLimitTests` (429 on all 14 buckets), `AuthorizationSweepTests` |

Counts: 13+8+2+3+3+5+5+12+14+9+7+3+3+4+3+1+1+12+17+14 = **139**. Holes found in closure
and fixed: Staff-role 403 on all 14 routes was not covered as one matrix (new test, passes);
vendor/provider/admin cross-role behavior and body-id checks (unknown provider, foreign
signature/photo, duplicate/empty item ids) were not covered (new tests, pass); per-route 429
coverage existed for 4 representative routes only (extended to all 14 routes, pass); provider
`technicianName` was silently dropped (found by response equality, fixed); `Completed` appointments
blocked future windows (found by new DB test, fixed). Earlier review holes (recorded in the S10
handoff before closure) remain listed in §8.

### COVERAGE (mechanical)

Mechanism: the built API was started on local PostgreSQL (`Development`, local `DATABASE_URL`), its
OpenAPI document `/openapi/v1.json` gave the **real served route table** (139 method + path
operations), and a Node script parsed the 150 `| METHOD | /path |` rows from
`docs/api/endpoint-registry.md`, normalised parameters (`:id` and `{id}` → `{}`), and matched by
method and path shape.

- **Spec routes implemented = registry rows matched / 150 = 116 / 150** (77.3%).
- Registry rows not served: 34 (below). Served routes outside the registry shape: 23 (accepted
  proposals or renamed/divergent paths, listed below). **Total routes served separately = 139**
  (never used as spec coverage).
- **Spec entities**: 70 shipped tables / 74 spec entities (94.6%). Remaining slice-plan entities:
  S11 = 7, S12 = 5, S13 = 0; the 70 shipped tables include accepted proposal tables, so the
  planned remainder exceeds 74.
- Matched registry rows include all 8 S10 spec routes; S10 closure adds no new registry rows.

Registry rows not served (34), grouped by slice:

- **S11 After-sales, reviews & support (14)**: `GET /products/{id}/reviews`, `GET /companies/{id}/reviews`, `POST /returns`, `GET /returns/{id}`, `GET /warranties`, `POST /reviews`, `PATCH /reviews/{id}`, `GET /support/tickets`, `POST /support/tickets`, `GET /support/tickets/{id}`, `GET /conversations`, `POST /conversations`, `GET /conversations/{id}/messages`, `POST /conversations/{id}/messages`.
- **S12 Marketing, subscriptions & content (10)**: `GET /promotions`, `GET /subscription-plans`, `GET /vendor/promotions`, `POST /vendor/promotions`, `PATCH /vendor/promotions/{id}`, `GET /vendor/subscription`, `POST /vendor/subscription`, `GET /vendor/campaigns`, `POST /vendor/campaigns`, `PATCH /vendor/campaigns/{id}`.
- **S13 Admin oversight (8)**: `GET /admin/dashboard`, `GET /admin/users`, `PATCH /admin/users/{id}/status`, `GET /admin/orders`, `GET /admin/quotations`, `GET /admin/returns`, `GET /admin/reports`, `GET /admin/audit-logs`.
- **S5 vendor offers shape divergence (2)**: `POST /vendor/offers` (served as `POST /vendor/products/{productId}/offers`), `DELETE /vendor/offers/{id}` (served as `POST /vendor/offers/{offerId}/archive`).

Served routes outside the registry shape (23; proposed additions or accepted renames, counted
separately): `GET /admin/brand-requests`, `POST /admin/brand-requests/{id}/approve`,
`POST /admin/brand-requests/{id}/reject`, `GET /admin/category-requests`,
`POST /admin/category-requests/{id}/approve`, `POST /admin/category-requests/{id}/reject`,
`GET /admin/installations`, `POST /admin/installations/{id}/assign`,
`POST /admin/quotations/{id}/assign`, `POST /auth/2fa/setup`, `POST /auth/2fa/enable`,
`POST /auth/recover-2fa`, `POST /files/uploads`, `POST /files/uploads/{id}/complete`,
`GET /files/{id}`, `POST /admin/payments/{id}/confirm`, `GET /provider/installations`,
`POST /provider/installations/{id}/start`, `POST /provider/installations/{id}/complete`,
`POST /provider/installations/{id}/fail`, `POST /vendor/application/reopen`,
`POST /vendor/products/{productId}/offers`, `POST /vendor/offers/{offerId}/archive`.

Divergence from the pre-closure text: the previous handoff reported 118 registry matches and 21
outside-registry routes; the closure mechanical method+path comparison gives 116/150 and 23 because
`POST /vendor/offers` and `DELETE /vendor/offers/{id}` do not match the served shapes (nested
create and archive action). No route was removed or changed in closure.

### Dependency and license report (S10 additions)

`git diff cc6dbdd..f229965 -- '*.csproj' 'package.json' 'pnpm-lock.yaml'` is empty; closure commits
also change no package file. S10 added **no NuGet or npm package**. Therefore there is no new
commercial, copyleft or otherwise restricted license from S10. Existing pinned packages (unchanged
since earlier slices): MediatR 12.4.1, FluentValidation 11.11.0 (+DI), Microsoft.Extensions.*
10.0.x, Microsoft.EntityFrameworkCore(.Relational/.Design) 10.0.15, Npgsql.EntityFrameworkCore.PostgreSQL
10.0.0, DotNetEnv 3.2.0, Microsoft.OpenApi 2.13.0, Scalar.AspNetCore 2.16.7, Serilog.* 9.0.0/6.1.1,
and test packages xunit 2.9.2, FluentAssertions 6.12.2, NSubstitute 5.3.0,
Microsoft.AspNetCore.Mvc.Testing 10.0.15, Microsoft.NET.Test.Sdk 17.14.1,
GitHubActionsTestLogger 3.0.6 (all MIT/Apache-2.0/BSD-style permissive; none commercial or copyleft).
Pinned packages receive no automated security patches (launch blocker 5).

### Real-API smoke (recorded during S10 implementation; not re-run in closure)

Earlier S10 smoke on disposable PostgreSQL: 34/34 checks passed (create/assign/start/complete/
confirm/reschedule/consultation/duplicate/403/404/401/rating/log redaction). It seeded the evidence
file asset by SQL because upload is 503 (OD-25). This closure did not re-run the HTTP smoke; the
closure changes are covered by the HTTP and database suites and the soak above.

### Final gate (raw tails)

- `dotnet build SouqSmart.slnx -c Release` → `Build succeeded.` `0 Warning(s)` `0 Error(s)` (22.36 s).
- Full suite run 1 and run 2 on disposable local PostgreSQL → `Passed! - Failed: 0, Passed: 521, Skipped: 0, Total: 521` (53 s) and `Passed! - Failed: 0, Passed: 521, Skipped: 0, Total: 521` (55 s).
- `dotnet ef migrations has-pending-model-changes` → `No changes have been made to the model since the last migration.`
- `git status --short` after the docs commit → only `?? Souq-Smart-S5-Continuation-Handoff.md` (untracked, as required).

## 7. Constraints and guardrails for the next agent

- Do not touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`; never open `.env`; never contact or migrate real Supabase (owner-run only); `Souq-Smart-S5-Continuation-Handoff.md` stays untracked; no rename/push/merge/history rewrite; never claim CI passed (owner confirms GitHub Actions).
- Keep database-clock decisions, advisory/row locks, RLS in the same migration, config-driven rate limits, real-DI workers, and the evidence-before-confirmation rule (INV-62). Do not invent pricing, tax, commission or storage policy (OD-01/02/04/05/25).
- Keep the remote-apply guard: local-only design-time hosts unless `SOUQ_ALLOW_REMOTE_MIGRATE=yes` is set in that one shell; never persist `DIRECT_URL`/`DATABASE_URL`; never edit an applied migration (test project: 14 history rows, including `InstallationAndConsultation`).
- Slot capacity counts active statuses only (`Requested`, `Scheduled`, `InProgress`); terminal statuses never block a window; windows are bound to a UTC calendar date.
- Quality gate for every commit: Release build 0 warnings / 0 errors; relevant tests pass; database-test-baseline updated in the same commit only after a real PostgreSQL run; CI exact-count gate follows the baseline (currently 120).

## 8. Explicitly not done / divergences

- NOT VERIFIED: GitHub Actions (owner confirms; never claimed). Branch is local only; nothing pushed or merged. Remote test-project schema was not contacted or compared; owner verifies read-only (runbook §5/6b).
- **Test-project deviation (authorized test project, not production)**: `20261217154900_InstallationAndConsultation` was applied to the configured empty Supabase test project by a design-time command that loaded `.env` (first `dotnet ef database update` did not override `DIRECT_URL`). The project now has 14 history rows (13 rehearsal + S10). The migration is additive (4 tables, RLS, 2 sequences, 1 partial unique index) and frozen. No tests or other commands ran against that project.
- Contract divergences kept: admin consultation read uses `admin.installations.read/manage` (no admin consultation permission or admin consultation routes in the slice); vendor list is not served (vendor read is `GET /installations/:id` only); `GET /installations/:id` provider phone is revealed only after an appointment is `Scheduled` or later; explicit assign start/end must be on the same UTC date; terminal appointment statuses never count toward capacity; consultation duplicate returns `409 CONFLICT` with `detail` = existing id; `Video`/`InPerson` channels return `403 FEATURE_DISABLED`; `satisfied=false` confirmation records a failure and notifies admin (no refund/re-visit policy invented); no pricing fields; no storage (evidence file asset must already exist and be owned by the provider).
- Debt: rate limits verified locally/tests only (forwarded headers behind a proxy not verified); Supabase pre-apply checklist is operator-run; OD-01/02/04/05/25 open; no dev-only seeder exists in the repository (tests/smoke seed by SQL); no admin consultation queue; no consultant assignment route; consultation cancel has no route (contract gap); provider notifications written for assign/reschedule only; vendor notifications not written for quotations; offer PDF Arabic unsupported; pinned packages receive no security patches; production apply pending.

## 9. Next phase — first actions

Ready-to-use S11 prompt: "Start S11 (After-sales, reviews & support) on the current branch (`backend-implementation`; do not rename, push, merge or rewrite history). Do not redo S1..S10. Never touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`, never open `.env`, never contact real Supabase. Gate: read `docs/handoff/phase-6-s10-implementation.md` and confirm its checks; run the full suite on a fresh disposable PostgreSQL 16.4 (expected 521 tests, 120 database). Authority: `docs/backend/04-implementation-slices.md` §S11, its contract and domain docs. Follow the existing rules: RLS in the same migration, config-driven rate limits, real-DI workers with a controllable database clock, mandatory PostgreSQL proofs with barrier tests and a mutation proof for every protection, HTTP access tests for every route, authorization sweep extension, CI exact-count gate (baseline file exact match), documented contract divergences, no invented policy (OD-01/02/04/05/25 untouched), redacted real-API smoke, 10-section handoff + README row, stop with at most 5 blocking questions. Keep the remote-apply guard and never edit an applied migration."

## 10. Handoff acceptance checklist

- [x] Build 0 warnings / 0 errors; full suite passes twice (521 tests: 401 non-database + 120 database); no model drift; S10 changes committed on `backend-implementation`, not pushed or merged.
- [x] Mandatory proofs + mutation table (M1–M7 + G1 guard) recorded.
- [x] Soak: S10 DB loop ×100, full suite ×5 and once with `DOTNET_PROCESSOR_COUNT=1` on local PostgreSQL; no failures skipped or retried.
- [x] Real-API smoke 34/34 recorded from S10 implementation (not re-run in closure), redacted.
- [x] Review fixes after the opencode session recorded and covered by tests; closure defects (technicianName, Completed slot) fixed test-first.
- [x] Sweep table over all 139 routes (complete route list), coverage mechanically 116/150 registry rows matched, 139 served routes separately, 23 outside registry, 70/74 entities, remaining slice groups.
- [x] Dependency/license report: no packages added in S10 or closure.
- [x] Remote-apply guard implemented and proved; runbook and AGENTS record the flag, persistent-env ban and test-project 13 rehearsal + S10 migration state (14 history rows, last rehearsal `20261217125509_RevokePublicFunctionExecute`; applied migration frozen).
- [x] Launch blockers recorded in §5.
- [x] Temp files and disposable PostgreSQL stopped/deleted; S11 not started.

### Blocking questions (≤ 3; each with recommended answer)

1. **Admin consultation routes and provider consultation surface**: consultations cannot be answered or scheduled; only creation/read/expiry exist. Recommended: add an admin consultation queue with consultant assignment and a consultant complete/cancel route in S13 (or before launch if consultations are in launch scope); not blocking S11.
2. **Evidence upload (OD-25)**: provider completion needs an evidence file while `POST /files/uploads` returns 503, so installations cannot complete in production. Recommended: decide OD-25 storage and enable upload before launch; tests stay SQL-seeded until then; not blocking S11.
3. **Production apply and remote test-project verification**: production apply is pending, and the remote test project has the S10 migration applied (14 history rows). Recommended: owner runs runbook §5 (including 6b) read-only on the test project and schedules the deliberate production apply with `SOUQ_ALLOW_REMOTE_MIGRATE=yes` in one shell; not blocking S11.
