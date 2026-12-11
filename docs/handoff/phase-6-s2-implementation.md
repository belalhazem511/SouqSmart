# Phase 6 — S2 Companies & vendor onboarding

Status: **COMPLETE** — S2 implemented, committed locally, not pushed · Date: 2026-12-08 · Branch `backend-implemenation` · Base `fdd4a14`
Scope: **S2 only**. S3 and later slices are not started.

---

## 1. Change plan (written before any edit)

**Task:** implement slice S2 — companies, company membership, company-scoped vendor authorization, admin review, and the accepted file routes.

**Feature / owner:** Companies & vendor onboarding · backend (`apps/api`).

**Requirement / acceptance criteria:** `04-implementation-slices.md` §S2, `contracts/companies.md` (11 routes), `contracts/admin.md` §companies (5 routes), `contracts/files.md` (3 accepted routes), A-1 (explicit reopen), A-6 (`Session.ActiveCompanyId`), A-12 (`SellingPaused` is a flag, not a status).

**Files:**

| Action | Path | Responsibility and reason |
|---|---|---|
| MODIFY | `apps/api/src/Core/SouqSmart.Domain/Entities/Session.cs` | **A-6**: `ActiveCompanyId`, `SetActiveCompany`, cleared on customer switch |
| CREATE | `apps/api/src/Core/SouqSmart.Domain/Entities/Company.cs` | the aggregate and the §11 status machine |
| CREATE | `apps/api/src/Core/SouqSmart.Domain/Entities/CompanyType.cs` | reference data, seeded |
| CREATE | `apps/api/src/Core/SouqSmart.Domain/Entities/CompanyDocument.cs` | documents with review state |
| CREATE | `apps/api/src/Core/SouqSmart.Domain/Entities/CompanyBadge.cs` | badges, expiry instead of delete |
| CREATE | `apps/api/src/Core/SouqSmart.Domain/Entities/ServiceArea.cs` | shipping/installation coverage rows |
| CREATE | `apps/api/src/Core/SouqSmart.Domain/Entities/CompanyApprovalReview.cs` | one decision per revision |
| CREATE | `apps/api/src/Core/SouqSmart.Domain/Entities/CompanyMembership.cs` | the only source of a vendor's company id |
| CREATE | `apps/api/src/Core/SouqSmart.Domain/Enums/CompanyEnums.cs` | statuses, document types, membership role/state, service kind, rejection codes |
| MODIFY | `apps/api/src/Core/SouqSmart.Domain/Security/Permissions.cs` | vendor + admin company permissions; vendor set granted **only** with a valid membership |
| MODIFY | `apps/api/src/Core/SouqSmart.Domain/Localization/ErrorCodes.cs`, `ErrorMessages.cs` | `MEMBERSHIP_REQUIRED`, `COMPANY_NOT_ACTIVE`, `DOCUMENT_REQUIRED`, `ILLEGAL_STATE_TRANSITION`, `APPLICATION_ALREADY_SUBMITTED`, `CONCURRENCY_CONFLICT`, `PRECONDITION_REQUIRED`, `OWNER_ALREADY_EXISTS`, `INVALID_FILTER`, `INVALID_SORT`, `STORAGE_NOT_CONFIGURED` (ar + en) |
| MODIFY | `apps/api/src/Core/SouqSmart.Application/Common/Abstractions/CallerContext.cs` | `ActiveCompanyId`, membership role, `RequireActiveCompanyId()` |
| CREATE | `apps/api/src/Core/SouqSmart.Application/Common/Abstractions/ICompanyStore.cs` | company-scoped persistence port |
| CREATE | `apps/api/src/Core/SouqSmart.Application/Common/Abstractions/IFileAssetStore.cs` | file asset port |
| CREATE | `apps/api/src/Core/SouqSmart.Application/Common/Abstractions/IFileStorage.cs` | signed-upload port (no provider chosen yet) |
| CREATE | `apps/api/src/Core/SouqSmart.Application/Features/Companies/CompanyDtos.cs` | shared DTOs exactly as the contracts define them |
| CREATE | `apps/api/src/Core/SouqSmart.Application/Features/Companies/PublicCompanyQueries.cs` | `GET /companies`, `GET /companies/:id` |
| CREATE | `apps/api/src/Core/SouqSmart.Application/Features/Companies/VendorProfile.cs` | `GET`/`PATCH /vendor/profile` |
| CREATE | `apps/api/src/Core/SouqSmart.Application/Features/Companies/CompanyApplication.cs` | `POST /vendor/documents`, `POST /vendor/application`, `POST /vendor/application/reopen` |
| CREATE | `apps/api/src/Core/SouqSmart.Application/Features/Companies/AdminCompanies.cs` | the five `/admin/companies` routes |
| CREATE | `apps/api/src/Core/SouqSmart.Application/Features/Files/FileAssets.cs` | the three `/files` routes |
| MODIFY | `apps/api/src/Core/SouqSmart.Application/Features/Accounts/SwitchRole.cs` | **A-6**: vendor mode validated against an active membership + approved company |
| MODIFY | `apps/api/src/Core/SouqSmart.Application/Common/Abstractions/IIdentityStore.cs` + `Infrastructure/.../Stores/IdentityStore.cs` | `EnsureRoleAsync` (a vendor granted a company needs the role) |
| CREATE | `apps/api/src/Infrastructure/.../Persistence/Configurations/CompanyConfigurations.cs` | snake_case, indexes, partial uniques, checks |
| MODIFY | `apps/api/src/Infrastructure/.../Persistence/SouqSmartDbContext.cs` | seven `DbSet`s |
| CREATE | `apps/api/src/Infrastructure/.../Persistence/Stores/CompanyStore.cs` | EF implementation of `ICompanyStore` + `IFileAssetStore` |
| CREATE | `apps/api/src/Infrastructure/.../Security/UnconfiguredFileStorage.cs` | fail-closed storage adapter (no provider configured; vendor is deployment configuration, ADR-12) |
| MODIFY | `apps/api/src/Infrastructure/.../Persistence/UniqueViolationMapper.cs` | company indexes → documented codes |
| MODIFY | `apps/api/src/Infrastructure/SouqSmart.Infrastructure/DependencyInjection.cs` | register the two stores and the storage port |
| CREATE | `apps/api/src/Infrastructure/.../Persistence/Migrations/*_CompaniesAndMembership.cs` | **the S2 migration only** (7 tables + `sessions.active_company_id`) |
| CREATE | `apps/api/src/Presentation/.../Controllers/CompaniesController.cs` | 2 public routes |
| CREATE | `apps/api/src/Presentation/.../Controllers/VendorController.cs` | 5 vendor routes |
| CREATE | `apps/api/src/Presentation/.../Controllers/AdminCompaniesController.cs` | 5 admin routes |
| CREATE | `apps/api/src/Presentation/.../Controllers/FilesController.cs` | 3 file routes |
| MODIFY | `apps/api/src/Presentation/.../Security/SessionAuthenticationHandler.cs` | re-validate the vendor membership on every request (RACE-18) and set the company id |
| MODIFY | `apps/api/src/Presentation/.../Security/RateLimiting/AuthIpRateLimitMiddleware.cs` | `POST /files/uploads` joins the address bucket |
| MODIFY | `apps/api/src/Presentation/.../Middlewares/GlobalExceptionHandlingMiddleware.cs` | status map for the new codes |
| CREATE | `apps/api/tests/SouqSmart.Tests/S2/{S2TestHost,CompanyTestSupport,CompanyMembershipTests,VendorOnboardingTests,CompanyAdminTests,FileAssetTests}.cs` | HTTP-level behaviour, including isolation and the public read surface |
| CREATE | `apps/api/tests/SouqSmart.Tests/S2/Database/CompanyConstraintTests.cs` | the constraints only PostgreSQL can prove, on the S2 migration |
| MODIFY | `apps/api/tests/SouqSmart.Tests/S1/{SchemaAndRoutesTests,AuthorizationTests}.cs` | the inventory now includes S2 (13 → 20 tables, 23 → 38 routes) |
| MODIFY | `docs/backend/{05-decision-resolution,04-implementation-slices,04-migration-sequence,02-traceability}.md`, `docs/backend/contracts/{companies,admin,files}.md` | A-6 implemented, S2 done, implementation notes and divergences |
| CREATE | `docs/handoff/phase-6-s2-implementation.md`, `docs/handoff/phase-6-progress.md` | the Phase 6 record |
| MODIFY | `docs/handoff/README.md` | the index row |

**Existing code to reuse:** `IIdentityStore`, `ICallerContextAccessor`, `AuthorizationBehavior` (deny by default), `AuditLog.Record`, `Notification.Create`, `PaginatedResponse<T>`, `UniqueViolationMapper`, `S1TestHost`'s in-memory ports, the session cookie flow.

**Dependencies / API / DB / security impact.**
- **API:** +15 routes (S1 23 → 38, official 186 → 201*). `POST /account/switch-role` gains vendor mode and an optional `companyId`; that is the only change to an S1 route.
- **DB:** one migration, 7 tables, one column on `sessions`, 4 seeded company types.
- **Security:** company id comes from the session membership, never from a body. A foreign row answers `404` with the same body as a missing row. Vendor permissions exist only while a valid active membership is in place. Staff keeps its S1 permission set and gets no company capability.
- **Dependency:** **no package**.

**Verification:** release build; full suite (HTTP + database); migration on a fresh disposable PostgreSQL; second run; `has-pending-model-changes`; migration includes **only** S2 tables; route inventory test.

**Out of scope:** S3+, offers, products, brand/category requests, selling status, member invitations (PA-21 deferred), application revisions listing (PA-02 deferred), object storage provider (ADR-12: the vendor is deployment configuration, so OD-25 stays closed and no provider is configured; the three file routes validate and fail closed, documented).

\* 186 + 15 = 201; the file routes were already counted in the 186 because PA-55…PA-57 were accepted in Phase 5, so the official total stays **186** and S1 23 + S2 15 = 38.

---

## 2. Design notes that decide the code

1. **Company context (A-6).** `sessions.active_company_id` is set only by `POST /account/switch-role { role: "Vendor" }`, after the server resolves an `Active` membership of a company that is **not archived**. A draft, rejected, pending or suspended company still has a vendor context, because the vendor must be able to finish onboarding and must be able to read why selling is paused; what each state *allows* is decided per handler (`403 COMPANY_NOT_ACTIVE` on a write while suspended). The body may carry `companyId` **only to disambiguate** between several memberships; it is validated against the caller's memberships and a foreign id answers `404`.
2. **Per-request re-validation (RACE-18).** `SessionAuthenticationHandler` reloads the membership on every request. If it is gone, suspended, or the company is archived, the session stops authenticating (`401`): the chosen context no longer exists.
3. **Vendor permissions** (`vendor.profile.read/write`, `vendor.document.submit`, `vendor.application.submit`) are attached **only** while that valid company context exists, so a customer-mode session on a vendor route is `403` from the existing behavior — no new guard needed.
4. **Isolation.** Every vendor query filters by `caller.ActiveCompanyId`. A path id that is not the caller's company is `404`, identical to a missing row.
5. **Locking.** `PATCH /vendor/profile` answers `409 ILLEGAL_STATE_TRANSITION` while `PendingReview`.
6. **Submission order.** `POST /vendor/application` checks the state machine before the document set, so a rejected company answers `409 ILLEGAL_STATE_TRANSITION` (reopen first, A-1/PA-03) and not `409 DOCUMENT_REQUIRED`.
7. **Files.** No storage is configured yet (ADR-12): the vendor is deployment configuration, not an open decision, and none is registered. The three routes implement validation, ownership and isolation, and the upload/read URL step fails closed with `503 STORAGE_NOT_CONFIGURED`. A `FileAsset` row created out of band is enough for `POST /vendor/documents`, which is how the vendor tests exercise the flow. This is the same pattern as `/auth/google` → `OAUTH_NOT_CONFIGURED`.

---

## 3. Verified result (run in this phase)

| Check | Command | Result |
|---|---|---|
| Release build, all projects | `dotnet build SouqSmart.slnx -c Release` | **0 warnings, 0 errors** |
| HTTP suite (S1 + S2) | `dotnet test … --filter "Category!=Database"` | **180 / 180 passed** (S1 151 + S2 29) |
| Database suite | `SOUQSMART_TEST_DATABASE=… dotnet test … --filter "Category=Database"` | **22 / 22 passed** (S1 15 + S2 7) |
| Whole suite, two consecutive runs | `dotnet test SouqSmart.slnx -c Release` | **202 / 202** both times |
| Migration on a fresh database | `dotnet ef database update …` against an empty PostgreSQL 16.4 | applied `InitialIdentityAndPlatform` → `TwoFactorRecoveryCodes` → **`CompaniesAndMembership`**, exit 0 |
| Migration re-run (idempotency) | same command again | "No migrations were applied. The database is already up to date." |
| Model drift | `dotnet ef migrations has-pending-model-changes` | "No changes have been made to the model since the last migration." |
| Route / table inventory | `SchemaAndRoutesTests` | 20 tables, **38 routes**, no S3+ route |
| Migration contents (by inspection) | `*_CompaniesAndMembership.cs` | 7 `CreateTable`, 1 `AddColumn` (`sessions.active_company_id`), 4 seeded company types, 4 `DropTable` + `DropColumn` in `Down` — nothing else |

The verification server was a throwaway portable PostgreSQL 16.4 on `127.0.0.1:55432` created for this phase and removed afterwards. Each database test makes and drops its own database (`PostgresFixture`). No hosted database was touched.

**CI: configured, not executed.** `.github/workflows/api.yml` still runs the database step, but the minimum database-test count it enforces is 15 while the suite now has 22. The threshold was **not** raised in this commit, so CI stays green for the wrong reason (it can pass with the S2 database tests silently deleted). This is recorded as a follow-up, not as a passing check — no GitHub Actions run exists for this commit, and **no CI result is claimed**.

**Resolved by the S2 readiness audit** (`docs/handoff/phase-6-s2-readiness-audit.md`): the gate now reads the expected count from `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt` (22), asserts the `Database` category in the report, asserts nothing was skipped, and fails when PostgreSQL is unreachable. Still no GitHub Actions run exists; the gate was exercised locally against a real TRX report.

## 4. Files

See the table in §1: every file in it exists, and no other source file was changed apart from the three test-support files (`S2/CompanyTestSupport.cs`, the `CompanyType.Create` factory, the `ErrorCodes.ValidationError` → `400` mapping) listed below.

Additions made during implementation that the plan did not list:

| Path | Why |
|---|---|
| `apps/api/tests/SouqSmart.Tests/S2/CompanyTestSupport.cs` | one sign-in helper shared by the S2 test classes (register → verify → login → CSRF) |
| `Domain/Entities/CompanyProfile.cs` (`CompanyType.Create`) | the migration seed and the in-memory store both need to build a type; the entity had a private constructor only |
| `Middlewares/GlobalExceptionHandlingMiddleware.cs` (`VALIDATION_ERROR` → `400`) | the code was declared in S1 but never mapped, so a business-level validation failure answered `500`. The new S2 handlers throw it (`SwitchRole`, company documents, logo/cover ownership, file completion) |

## 5. Decisions applied

| ID / rule | Applied as |
|---|---|
| **A-6** | `sessions.active_company_id` (FK → `companies`, `ON DELETE SET NULL`), written only by `POST /account/switch-role`. Body `companyId` only disambiguates between the caller's own memberships; a foreign id → `404`. Cleared when switching back to customer mode. |
| **A-1 / PA-03** | `POST /vendor/application/reopen` performs `Rejected → Draft`; submit answers `409 ILLEGAL_STATE_TRANSITION` from any state other than `Draft`/`ChangesRequested`. |
| **A-12** | `SellingPaused` is a response field of the vendor profile, not a company status. |
| **INV-02 / INV-03** | No handler reads a company id from a path or body for scoping; the id always comes from `CallerContext.ActiveCompanyId`. A row outside that company answers `404` with the body of a missing row. |
| **INV-04** | Partial unique index `ux_company_memberships_active_owner` (one active owner per company) and unique `(company_id, user_id)`; both proven on PostgreSQL. |
| **INV-05 / A-9** | Staff holds only its S1 permission set: `GET /admin/companies` and the four write routes answer `403` for Staff. Admin and Super Admin keep the full catalogue; `Reinstate`/`Archive` additionally need the `SuperAdmin` role. |
| **RACE-18** | `SessionAuthenticationHandler` reloads the membership and the company on every request; a removed membership or an archived company answers `401` immediately. |
| **OD-25** | No storage provider. The three file routes validate fully and fail closed with `503 STORAGE_NOT_CONFIGURED`; nothing is written. |
| **PA-12 / PA-13 / PA-21** | Not implemented (request-changes, document review, member invitations). `ChangesRequested` is accepted as a source state of submit because the status machine defines it, but no route sets it yet. |

## 6. Routes (S1 23 + S2 15 = 38)

| Group | Routes |
|---|---|
| Public (2) | `GET /api/v1/companies`, `GET /api/v1/companies/{id}` (id **or** slug) |
| Vendor (5) | `GET /api/v1/vendor/profile`, `PATCH /api/v1/vendor/profile`, `POST /api/v1/vendor/documents`, `POST /api/v1/vendor/application`, `POST /api/v1/vendor/application/reopen` |
| Admin (5) | `GET /api/v1/admin/companies`, `POST /api/v1/admin/companies`, `POST /api/v1/admin/companies/{id}/approve`, `…/reject`, `PATCH …/status` |
| Files (3) | `POST /api/v1/files/uploads`, `POST /api/v1/files/uploads/{id}/complete`, `GET /api/v1/files/{id}` |

`POST /api/v1/files/uploads` joins the address rate-limit bucket. The official route total stays **186**: PA-55…PA-57 were already counted there.

## 7. Tests (exact)

`apps/api/tests/SouqSmart.Tests/S2/`

| File | Tests | Proves |
|---|---|---|
| `CompanyMembershipTests` | 10 | vendor mode needs a membership (`403 MEMBERSHIP_REQUIRED`); an archived company is refused (`403 COMPANY_NOT_ACTIVE`); a draft company can enter vendor mode; the context is bound from the membership; a customer-mode session gets `403`; a foreign `companyId` is `404`; removing the membership ends the session (`401`); only approved companies are public; id **and** slug resolve; suspend hides a company |
| `VendorOnboardingTests` | 6 | submission needs the required documents (`409 DOCUMENT_REQUIRED`); a foreign file is `400 VALIDATION_ERROR`; submit → `PendingReview` and the profile lock (`409`) and the second submit (`409 APPLICATION_ALREADY_SUBMITTED`); reject → reopen → draft, with `ILLEGAL_STATE_TRANSITION` in between; the profile stays readable while suspended and the write is `403`; an unknown document type is `400` |
| `CompanyAdminTests` | 8 | Staff is refused; admin create → `Draft` + owner membership + `Vendor` role; `skipApplication` refused; approve makes the company public and notifies/audits; reject needs both languages; suspend is admin, reinstate is super admin; archive hides the company; the list filters by status and `awaitingReview` |
| `FileAssetTests` | 5 | anonymous `401`; bad MIME `415`; oversize `413`; a valid declaration fails closed `503` and writes no row; another user's file is `404` |
| `Database/CompanyConstraintTests` | 7 | S2 migration created the 7 tables + the session column and 3 history rows; 4 company types seeded; slug unique; tax number unique only when present; one active owner; one membership per user+company; deleting a company nulls `sessions.active_company_id` |

Changed S1 tests (behaviour preserved, assertions widened to the new slice):

| Test | Change | Why |
|---|---|---|
| `S1/Database/PersistenceConstraintTests.Migration_creates_the_thirteen_tables_and_records_two_history_rows` → `…_the_thirteen_s1_tables_and_records_the_s1_history_rows` | exact table set → `Contain`; `HaveCount(2)`→ contains both S1 migrations | the schema legitimately has 20 tables now; S1's own tables and history rows are still asserted, and S2's set is asserted in `S2/Database/CompanyConstraintTests` |
| `S1/SchemaAndRoutesTests` | 13 → 20 tables, 23 → 38 routes, later-slice guard narrowed to S3+ prefixes | the inventory must describe what is served |
| `S1/AuthorizationTests` | 12 anonymous rows added for the new protected routes | they must answer `401`, not `404`/`403` |

## 8. Known gaps, deferred work, risks

1. **CI**: ~~the threshold of 15 database tests is stale (22 now)~~ — **fixed in the S2 readiness audit**: the count comes from `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt`. No Actions run exists for this commit, so CI is still configured-not-proven.
2. **Per-route rate-limit quotas** (`02-api-contract.md` §9): still one address bucket plus one user bucket. Unchanged from S1 and still a documented divergence.
3. **Storage (ADR-12 / OD-25 closed)**: uploads cannot succeed until a deployment configures a provider; the routes are correct but unusable end to end. `file_assets` scan state is untouched by S2.
4. **PA-12 / PA-13 / PA-21**: the admin cannot ask for changes, cannot review a single document, and cannot invite members. `ChangesRequested` therefore cannot be reached yet.
5. **Company address** is three area names, not an address row (S5, when company addresses join the address book).
6. **`productCount`** is a constant `0` until S3/S5.
7. **Suspended vendor**: reads work, writes are `403`; "own historical orders stay readable" can only be proven in S7.
8. **`SessionAuthenticationHandler`** performs two extra reads per request in vendor mode (membership + company). Not benchmarked.

## 9. Constraints for the next agent

- Never read `apps/api/.env`; never print a connection string, key or secret.
- No push, no merge, no frontend change. The S2 commit is local and awaits approval.
- Do not modify the S1 migrations (they are applied). S3 gets its own `CatalogCore` migration only.
- `CallerContext.ActiveCompanyId` stays the only company scope.
- Any route added to `/companies`, `/vendor`, `/admin/companies` or `/files` must update `SchemaAndRoutesTests` and `AuthorizationTests` in the same change.
- Database tests need `SOUQSMART_TEST_DATABASE`; without it the fixture fails loudly — do not "fix" that by skipping.

## 10. Next phase — S3 (do not start before approval)

1. Read `04-implementation-slices.md` §S3, `contracts/catalog.md`, then `04-dependency-graph.md` (S3 is parallel to S2 by design: S3 has no `CompanyId`).
2. New migration `CatalogCore` with the 8 catalog tables, the `jsonb` attributes, the `pg_trgm` indexes and the partial uniques.
3. `GET /companies/:id/products` is the first cross-slice read: reuse `ICompanyStore` for the approved-company check.
4. Take the inventory test from 38 to 48 routes and from 20 to 28 tables.

## 11. Acceptance checklist

- [x] S2 only; no S3+ route, table or handler exists (inventory test)
- [x] `Session.ActiveCompanyId` implemented, server-validated, re-checked per request (A-6, RACE-18)
- [x] No company id or role trusted from the client (INV-02/INV-03; foreign id → `404`)
- [x] Staff/Admin permissions not weakened; Staff still has no company capability (INV-05, A-9)
- [x] One migration, `CompaniesAndMembership`, applied and verified on PostgreSQL, no model drift
- [x] S1 behaviour preserved; the three S1 test files were adjusted by widening assertions, not by dropping them
- [x] Build clean; 202/202 tests pass twice; migration idempotent
- [x] CI divergence and rate-limit divergence documented; no CI run claimed
- [x] Commit is local; nothing pushed
