# Phase 6 — S4 implementation handoff (catalog governance)

## 1. Phase identity and status

- **Phase:** 6 (S4 of 13 slices) — catalog governance: product review, brand/category requests, import, compatibility.
- **Status:** IMPLEMENTED, locally verified. Awaiting the owner's review before S5.
- **Date:** 2026-12-10.
- **Branch:** `backend-implemenation`. **Base commit:** `bdcc100` (S3, accepted).
- **Commits made (local only, nothing pushed):**
  1. `5c9348d` — `feat(backend): add s4 governance schema and domain`
  2. `f9d9ba6` — `feat(backend): add s4 vendor and admin catalog use cases`
  3. `2e33254` — `feat(backend): serve the seventeen s4 routes`
  4. `e779578` — `test(backend): cover s4 tenant scope, review, import and compatibility`
  5. the docs commit that carries this file and the progress log.
- **Next phase:** S5 — offers, inventory, reservations.

## 2. Objective and acceptance criteria

| Criterion | Met? | Evidence |
|---|---|---|
| 17 routes of S4 (11 from `04-implementation-slices.md` §S4 + PA-15…PA-20) | Yes | route guard test expects exactly 65 routes; 17 new raw route patterns |
| 6 tables in **one** migration named `CatalogGovernance` | Yes | `20261210123451_CatalogGovernance` + designer + snapshot |
| Migration not applied to the real Supabase database | Yes | only the disposable local PostgreSQL 16.4 received it |
| Company scope from `CompanyMembership` only | Yes | every vendor handler calls `GovernanceSupport.RequireCompanyAsync` with `caller.RequireActiveCompanyId()`; no route or body accepts a company id |
| Cross-tenant row is `404` with a missing-row body | Yes | `VendorProductTests.Patch_another_companys_product_is_404_with_the_same_body_as_a_missing_row`, `ProductImportTests.A_job_or_file_of_another_company_is_not_reachable` |
| Non-vendor / unauthenticated / non-approved rejection | Yes | `401` anonymous, `403` customer context, `403 COMPANY_NOT_ACTIVE` for a company that is not approved |
| Review path for new and shared changes, and reject-with-reason | Yes | `AdminProductTests` (approve, drift `409`, reject + notification, closed reason set) |
| Import limits, no partial silent failure, idempotent confirm | Yes | `ProductImportTests` (cap `413`, invalid row `422` + zero writes, double confirm applies once) |
| Money rules untouched (numeric(18,2), EGP, no commission/tax) | Yes | S4 stores no price at all; offer fields answer `400 OFFERS_NOT_AVAILABLE` |
| Regression guards updated deliberately | Yes | `S1/SchemaAndRoutesTests` (34 tables, 65 routes, later-slice guard moved to S5 prefixes); `database-test-baseline.txt` 29 → 36; S2/S3 migration-count assertions 4 → 5 |
| `Product.Archive` carry-over | Yes | domain method + `ArchivedAt` + guard tests (no route archives a product in S4) |
| `price_asc` / `price_desc` must not silently return id order | Yes | removed from `CatalogFiltering.Sorts` → `400 INVALID_SORT` |

## 3. Deliverables produced

Domain — `Domain/Enums/GovernanceEnums.cs` (8 enums); `Domain/Entities/{ProductReviewRequest,BrandRequest,CategoryRequest,ProductImportJob,CompatibilityRule,ProductCompatibility}.cs`; `Product.cs` gained `Archive` and `ApplySharedFields`; `ErrorCodes`/`ErrorMessages` gained `CONFLICT` mapping (present, now mapped), `REVIEW_REQUIRED`, `SKU_ALREADY_EXISTS`, `BARCODE_ALREADY_EXISTS`, `DUPLICATE_BRAND`, `DUPLICATE_CATEGORY`, `IMPORT_VALIDATION_FAILED`, `OFFERS_NOT_AVAILABLE`; `Permissions` gained `vendor.catalog.read`, `vendor.catalog.write` (company context only), `admin.products.review`, `admin.catalog.manage`.

Application — `Common/Abstractions/ICatalogGovernanceStore.cs` (port + filters + `GovernedProductRow` + `ICatalogSettings`); `Features/Catalog/Governance/{ProductReviewSnapshot,GovernanceDtos,GovernanceSupport,VendorProducts,ProductImport,AdminProducts,BrandCategoryRequests,CompatibilityCheck}.cs`; `Features/Catalog/CatalogFiltering.cs` price sorts removed.

Infrastructure — `Persistence/Configurations/GovernanceConfigurations.cs` (6 mappings); `Persistence/Migrations/20261210123451_CatalogGovernance.cs` (+ designer, snapshot) with two hand-added functional partial uniques; `Persistence/Stores/CatalogGovernanceStore.cs`; `Configuration/CatalogSettings.cs` (`Catalog:Import:MaxRows` 500, `Catalog:Import:PreviewLifetimeHours` 24); `DependencyInjection.cs` registrations.

Presentation — `Controllers/{VendorProducts,VendorRequests,AdminProducts,AdminCatalogRequests,Compatibility}Controller.cs`; `GlobalExceptionHandlingMiddleware` status map (all S4 codes, `CONFLICT` → 409).

Tests — `S4/{S4TestHost,S4TestSupport,VendorProductTests,AdminProductTests,ProductImportTests,BrandCategoryRequestTests,CompatibilityTests,GovernanceDomainTests}.cs`, `S4/Database/GovernanceConstraintTests.cs`; modified `S1/SchemaAndRoutesTests.cs`, `S2/Database/CompanyConstraintTests.cs`, `S3/Database/CatalogConstraintTests.cs`, `S3/S3TestHost.cs` (unsealed so S4 can extend it), `database-test-baseline.txt`.

Docs — `backend/{02-traceability,04-migration-sequence}.md`, `backend/contracts/{vendor-catalog,admin,catalog,companies}.md` (implementation-status notes), this handoff, `phase-6-s4-progress.md`.

## 4. Decisions and defaults applied

- **17 routes, 65 total** (11 + PA-15…PA-20, per Phase 5). PA-14 and PA-54 stay deferred.
- **6 tables, 34 total.** One migration `CatalogGovernance`.
- **No offer storage in S4.** `SellerOffer`/`Inventory` are S5. A create/update body that carries price, compare-at price, min-order quantity or initial quantity answers `400 OFFERS_NOT_AVAILABLE`. Catalog `priceFrom`/`offerCount`/`inStock` stay `null`/`0`/`false`.
- **Review model:** a new product stays `Draft`; `submitForReview` opens a `Pending` revision and does not publish. A shared-field edit of a `Published` product stores the proposal only; a published edit without `submitForReview` is `409 REVIEW_REQUIRED`; a second proposal while one is pending is `409 CONFLICT`. Approval (`POST /admin/products/:id/approve`) requires `reviewRequestId`, re-hashes the live shared fields against `snapshot_hash`, and answers `409 CONFLICT` when they differ.
- **Reject** requires a closed `reasonCode` (`IncompleteContent`, `WrongCategory`, `Prohibited`, `Misleading`, `Duplicate`, `PricingPolicy`, `Other`) and both languages; it stores JSON, notifies the company owner and leaves a live published product untouched.
- **Import:** no storage provider (OD-25) means the rows travel in the preview request with an owned `fileAssetId`. Row cap from configuration (`413` above it), per-row errors capped at 500 with `truncated: true`, confirm `202` and idempotent per job, per-row failure counted instead of a silent partial success.
- **Brand/category requests** are idempotent per open request (`200` + same row instead of a second `201`), duplicate names are `409`, a category parent chain longer than 4 levels is `400`.
- **Compatibility** reads published rules only; no published rule → `200 Unknown`; `Conditional` needs both condition texts (domain + DB check); no route writes a rule or the projection (INV-19).
- Affected decision IDs: A-9 (Staff gets no catalog-admin permission), OD-25 (no storage → rows in the body), OD-29 (import jobs), OD-44 (attribute canonical text), OD-06 (unknown compatibility). Nothing depending on OD-01…OD-06 money/commission rules was implemented.

## 5. Open decisions that gate the next phase

- **S5:** OD-01/OD-02 (commission and tax model), OD-08 re-check (EGP assumed), A-8 reservation expiry (accepted), OD-25 (storage) still open — S5 does not need it.
- **Before any public deployment:** rate limits on `/search` and `/products/compare` are still missing (debt, see §8); `POST /compatibility/check` and `POST /vendor/products/import/preview` also need the public-write limit (30/min) when the limiter policy is extended.

## 6. Verified repository state

Commands actually run, in this order, on 2026-12-10:

- `dotnet build apps/api/SouqSmart.slnx -c Release` → **0 warnings, 0 errors**, Build succeeded (run after each implementation commit).
- `dotnet test … --filter "Category!=Database"` → **243 passed, 0 failed** (S1+S2+S3+S4 http/domain).
- `SOUQSMART_TEST_DATABASE='Host=127.0.0.1;Port=55432;Database=postgres;Username=postgres' dotnet test … --filter "Category=Database"` → **36 passed, 0 failed**.
- `SOUQSMART_TEST_DATABASE=… dotnet test SouqSmart.slnx -c Release` (full suite) → **279 passed, 0 failed** (run twice: 243 http/domain + 36 database, same result both times).
- `DIRECT_URL='postgresql://postgres@127.0.0.1:55432/postgres' dotnet ef migrations has-pending-model-changes --project src/Infrastructure/SouqSmart.Infrastructure --startup-project src/Presentation/SouqSmart.API` → *"No changes have been made to the model since the last migration."*
- Disposable PostgreSQL 16.4 (`%TEMP%/s4pgsql`, port 55432) applied the full chain from zero: 5 migrations, 34 tables. It was **not** applied to any Supabase database and no Supabase host was contacted.
- Totals: **65 routes**, **34 tables**, **5 migrations**, **279 tests** (243 http/domain + 36 database).
- CI was **not** run (no CI execution exists for these commits); the workflow file was not changed.

## 7. Constraints and guardrails for the next agent

- Never touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`. Never open, print or copy `apps/api/.env`. No real credentials, refs, hosts or URLs.
- Never apply a migration to the real Supabase database without the owner's explicit approval; generate, review, test on a disposable PostgreSQL.
- Keep the error envelope, lowercase routes, health checks, cookie session + CSRF, and the tenant rule (company from `CompanyMembership`, foreign row → `404`).
- Quality gate before every commit: `dotnet build … -c Release` (0/0), the full suite on a disposable PostgreSQL, `has-pending-model-changes` clean.
- One migration per slice; update `database-test-baseline.txt` in the same commit as new database tests.
- Commit local only; no push, merge or history rewrite. Ask before anything destructive.

## 8. Explicitly not done

- No offers, inventory, inventory transactions, reservations (S5); S4 cannot store price or stock by design.
- `price_asc`/`price_desc` are rejected with `400 INVALID_SORT` until S5 — deliberately not implemented.
- No admin compatibility-rule CRUD route (none exists in the plan); INV-18/INV-19 are proven by domain methods and DB checks, not by a write route.
- No route archives a product; `Product.Archive` exists for S5+.
- No withdrawal of a review by the vendor, no reviewer assignment/SLA (`slaDueAt` always `null`), no bulk edit, no storage-backed file parsing (OD-25), no AI content checks.
- **Debt (must be scheduled before any public deployment):** rate limits on `/search` and `/products/compare` (and on the two new anonymous/vendor write routes) are still missing; import parsing from a real file waits on OD-25; the admin product list has no reviewer filter.

## 9. Next phase — first actions

1. Read `docs/handoff/phase-6-s4-progress.md`, this file, `04-implementation-slices.md` §S5, `contracts/vendor-catalog.md` (offers/inventory), `01-domain-model-sales.md` §offers/inventory, `01-invariants-and-concurrency.md` (INV-20…INV-30 + RACE-01/RACE-02), `docs/backend/05-decision-resolution.md` A-8.
2. Confirm the new baseline: 279 tests, 65 routes, 34 tables, 5 migrations, clean tree on `backend-implemenation`.
3. Write the S5 change plan (exact paths) to `docs/handoff/phase-6-s5-progress.md` before touching code.

### Ready-to-use S5 prompt

```
S4 (catalog governance) is reviewed and ACCEPTED. Continue with S5 (offers, inventory,
reservations), following docs/backend/04-implementation-slices.md. Do not redo S1..S4.

Step 0: read AGENTS.md, docs/handoff/README.md, docs/handoff/phase-6-s4-implementation.md,
docs/backend/04-roadmap.md + 04-implementation-slices.md §S5, 01-domain-model-sales.md
(offers/inventory/reservations), 01-status-machines.md §offers/inventory,
01-invariants-and-concurrency.md (INV-20..INV-30, RACE-01/RACE-02), contracts/vendor-catalog.md,
docs/backend/05-decision-resolution.md (A-8), then run the quality gate to confirm
279 tests / 65 routes / 34 tables / 5 migrations.

Step 1: write docs/handoff/phase-6-s5-progress.md with the exact-path plan, then implement.

Carry-overs S5 must close:
- price_asc/price_desc were removed in S4 (400 INVALID_SORT). Re-enable them here, once
  SellerOffer exists, with a real price order and a stable tie-break.
- Catalog priceFrom/priceTo/offerCount/inStock/availableQuantity are null/0/false today.
  Wire them to SellerOffer/Inventory exactly as contracts/catalog.md and vendor-catalog.md say.
- POST/PATCH /vendor/products currently answer 400 OFFERS_NOT_AVAILABLE for price/quantity.
  Replace that with the real offer + initial inventory write inside one transaction.

Mandatory tests: every vendor offers/inventory route cross-tenant 404; stock never negative
(concurrent decrements); row version / optimistic concurrency; idempotency where the contract
requires it; immutable InventoryTransaction ledger; a paused company cannot publish offers;
each protection proven by a test that fails without it.

Hard rules unchanged: never touch apps/storefront, apps/admin, apps/company, packages/*;
never open apps/api/.env; no real credentials/hosts; never apply a migration to the real
Supabase database (generate, review, test on disposable PostgreSQL 16.4, stop);
several local commits, each building 0 warnings/0 errors; full suite twice;
has-pending-model-changes clean; git status clean; update database-test-baseline.txt;
write docs/handoff/phase-6-s5-implementation.md (10 sections), append it to README,
paste it in the reply; stop after S5 and ask at most 5 grouped blocking questions.
```

## 10. Handoff acceptance checklist

- [x] 10 fixed sections present, in order.
- [x] Every claim in §2 and §6 comes from a command run in this phase; CI explicitly not claimed.
- [x] Exact paths for every created/modified file.
- [x] Divergences stated (offer fields refused, import rows in the body, `INVALID_SORT`, Staff permissions, `offerCount = 0`).
- [x] Known limits and debt list (rate limits, OD-25 parsing, reviewer filter).
- [x] Index row appended to `docs/handoff/README.md`.
- [x] Next-phase prompt ready to paste.
- [x] No secrets, hosts or credentials in this file.
