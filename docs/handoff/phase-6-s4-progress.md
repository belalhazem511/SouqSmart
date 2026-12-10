# Phase 6 — S4 progress log (resume point)

Status: **IN PROGRESS** · Date: 2026-12-10 · Branch: `backend-implemenation` · Base commit: `bdcc100` (S3 ACCEPTED)

Baseline at start: 235 tests (206 HTTP + 29 database), 48 routes, 28 tables, 4 migrations, working tree clean.

## Change plan (written before any S4 file was touched)

Task: implement S4 (catalog governance, review, requests, import, compatibility) only.
Feature / owner: Catalog + Approvals + Compatibility + Import (backend).
Requirement / acceptance criteria: `docs/backend/04-implementation-slices.md` §S4 and the user instruction block of 2026-12-10.

### Scope decisions (see the handoff for the full rationale)

1. **17 routes** = the 11 S4 routes in the roadmap + PA-15…PA-20 (accepted in Phase 5). PA-14 and PA-54 stay deferred. New total: 48 + 17 = **65**.
2. **6 tables** in one migration `CatalogGovernance`. New total: 28 + 6 = **34**.
3. `SellerOffer`/`Inventory` are S5 tables, so S4 cannot store price or stock. `POST /vendor/products` accepts the contract's price/quantity fields but **rejects them with `400 VALIDATION_ERROR`** instead of dropping them; the catalog price fields stay `null`/`0`.
4. `price_asc`/`price_desc` now return **`400 INVALID_SORT`** instead of silently using the id order (carry-over from S3). S5 re-enables them.
5. **Import content**: no storage provider exists (OD-25), so preview cannot read a file. The request carries the rows (`rows: ImportRow[]`) plus `fileAssetId` (ownership checked); the row cap comes from configuration (`Catalog:Import:MaxRows`, default 500) and larger input is `413`. The validator is the one that will run over parsed file rows when OD-25 closes. Documented divergence.
6. **Review**: a new product stays `Draft`; `submitForReview` creates a `Pending` revision. A shared-field edit of a `Published` product stores the proposal in the revision and leaves the live row untouched until approval. Approval re-hashes the product's shared fields against `snapshot_hash` and fails `409` when they differ.
7. **Ownership** for S4 vendor routes = `Product.SubmittedByCompanyId == activeCompanyId` (S5 widens “own” to variants/offers). Brand/category requests and import jobs are scoped by their own company column. Any other company's row is `404`.
8. **Permissions** (new, closed catalogue): `vendor.catalog.read`, `vendor.catalog.write` (company context only), `admin.products.review`, `admin.catalog.manage`. Staff gets none of them (A-9: Staff never inherits admin capability), a documented divergence from “staff read” on `GET /admin/products`.
9. **Compatibility**: no admin rule-write route exists in this slice, so `POST /compatibility/check` reads published rules and returns `Unknown` when none. INV-18/INV-19 are proven by domain methods plus database tests (publish guard, projection), not by a route.
10. `Product.Archive(now)` and `Product.ApplySharedFields(...)` are added to the domain (status-machine guard), with tests; no route archives a product in S4.

### Files

Domain — CREATE `Domain/Enums/GovernanceEnums.cs` (`ProductReviewRequestStatus`, `BrandRequestStatus`, `CategoryRequestStatus`, `ImportJobStatus`, `CompatibilityResult`, `CompatibilityEvidenceType`, `CompatibilityRuleStatus`, `ImportRowErrorCode`); CREATE `Domain/Entities/{ProductReviewRequest,BrandRequest,CategoryRequest,ProductImportJob,CompatibilityRule,ProductCompatibility}.cs`; MODIFY `Domain/Entities/Product.cs` (`Archive`, `ApplySharedFields`, `SharedFieldHash`); MODIFY `Domain/Localization/{ErrorCodes,ErrorMessages}.cs`; MODIFY `Domain/Security/Permissions.cs`.

Application — CREATE `Common/Abstractions/ICatalogGovernanceStore.cs`; CREATE `Features/Catalog/Governance/{ProductReviewSnapshot,ProductGovernanceDtos,VendorProducts,VendorProductWrites,ProductImport,AdminProducts,BrandCategoryRequests,CompatibilityCheck}.cs`; MODIFY `Features/Catalog/CatalogFiltering.cs` (price sorts rejected until S5).

Infrastructure — CREATE `Persistence/Configurations/GovernanceConfigurations.cs`; CREATE `Persistence/Stores/CatalogGovernanceStore.cs`; MODIFY `Persistence/SouqSmartDbContext.cs`; MODIFY `Persistence/UniqueViolationMapper.cs`; MODIFY `DependencyInjection.cs`; CREATE `Persistence/Migrations/<ts>_CatalogGovernance.cs` (+ designer, snapshot) — generated, reviewed, **not applied to any real database**.

Presentation — CREATE `Controllers/{VendorProducts,VendorRequests,AdminProducts,AdminCatalogRequests,Compatibility}Controller.cs`; MODIFY `Controllers/ProductsController.cs` (nothing) — no S3 route changes.

Tests — CREATE `S4/{S4TestHost,S4TestSupport,VendorProductTests,VendorProductWriteTests,ProductImportTests,AdminProductTests,BrandCategoryRequestTests,CompatibilityTests,Database/GovernanceConstraintTests}.cs`; MODIFY `S1/SchemaAndRoutesTests.cs` (34 tables, 65 routes, later-slice guard → S5 prefixes); MODIFY `tests/SouqSmart.Tests/database-test-baseline.txt`.

Docs — MODIFY `docs/backend/{02-traceability.md,04-implementation-slices.md,04-migration-sequence.md}`, `docs/backend/contracts/{vendor-catalog,companies,catalog,admin}.md`; MODIFY `docs/handoff/README.md`; CREATE `docs/handoff/phase-6-s4-implementation.md`.

### Existing code to reuse

`ICallerContextAccessor` + `RequireActiveCompanyId` (INV-03), `IRequirePermission`/`IAnonymousRequest`, `ICompanyStore` (company state, notifications, audit), `IFileAssetStore.FindOwnedAsync`, `CatalogCategories`/`CatalogMapping`/`SearchText`/`VariantAttributes`, `GlobalExceptionHandlingMiddleware` status map, `UniqueViolationMapper`, `Company.Membership` writers, `AuditLog.Record`, `Notification.Create`.

### Dependencies / API / DB / security impact

- New tables and indexes only; no change to S1–S3 tables. New check constraints: review revision unique `(product_id, revision)`, request/company indexes, import counts `>= 0`, compatibility self-pair check and unique `(source,target,effective_from)`, projection unique `(product_id, compatible_with_product_id)`, publish-evidence check on `compatibility_rules`.
- New route block `/vendor/...`, `/admin/products`, `/admin/brand-requests`, `/admin/category-requests`, `/compatibility/check`. CSRF middleware already guards cookie-carrying writes.
- Prices remain unset; no commission or tax constant is introduced.

### Verification

`dotnet build -c Release` (0/0), full suite on disposable PostgreSQL 16.4 twice, database suite with `SOUQSMART_TEST_DATABASE`, `dotnet ef migrations has-pending-model-changes`, route/table guard tests, cross-tenant tests for every vendor route, migration applied only to the disposable database.

### Out of scope

Offers, inventory, reservations (S5); admin compatibility CRUD; PA-14/PA-54; bulk edit; AI content; frontend.

## Commits (planned)

1. plan + domain + EF config + migration + price-sort fix.
2. store port + handlers.
3. controllers + routes.
4. tests + guards + baseline.
5. docs + handoff.

## Progress

- [x] Step 0 orientation (baseline 235 tests, 48 routes, 28 tables, 4 migrations, clean tree).
- [x] Change plan written.
