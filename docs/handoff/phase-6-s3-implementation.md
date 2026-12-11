# Phase 6 — S3 Catalog core & public browse

**1. Phase identity and status**

Status: **COMPLETE** · Date: 2026-12-10 · Branch: `backend-implemenation` · Base commit: `ee1827a24f56c21ee431b6121a11cbcbabdcaf7f` · Commit: the S3 commit on top of `ee1827a` · Next phase: S4 (not started, blocked until approval)

## 1. Objective and scope

Implement **S3 only** per `docs/backend/04-implementation-slices.md` §S3: the public catalog becomes browsable (products, variants, categories, attributes, brands, search, comparison). 8 tables, one migration `CatalogCore`, 10 routes (38 → 48). No offer, price, stock or review data exists yet (S5/S11).

## 2. Change plan (written before any file was touched)

| Action | Path | Responsibility |
|---|---|---|
| CREATE | `Domain/Enums/CatalogEnums.cs` | `ProductStatus`, `ProductVariantStatus`, `BrandStatus`, `ProductMediaType`, `AttributeDataType` |
| CREATE | `Domain/Catalog/VariantAttributes.cs` | canonical `jsonb` shape `{code: string}` per `02-catalog-filtering.md` §4 |
| CREATE | `Domain/Catalog/SearchText.cs` | Arabic/English normalization for search (OD-28) |
| CREATE | `Domain/Entities/{Brand,Category,Product,ProductVariant,ProductMedia,Attribute,CategoryAttribute,AttributeValue}.cs` | the 8 S3 entities |
| MODIFY | `Domain/Localization/{ErrorCodes,ErrorMessages}.cs` | `INVALID_CURSOR` (ar + en) |
| CREATE | `Application/Common/Abstractions/ICatalogStore.cs` | persistence port, filter/cursor/row records |
| CREATE | `Application/Common/Models/CursorPage.cs` | cursor page envelope |
| CREATE | `Application/Features/Catalog/{CatalogDtos,CatalogFiltering,CatalogMapping,CatalogCategories,CatalogProducts,ProductQueries,CategoryQueries,BrandQueries,SearchQueries}.cs` | the 10 use cases |
| CREATE | `Infrastructure/Persistence/Configurations/CatalogConfigurations.cs` | EF mapping, snake_case, indexes, checks, FKs |
| CREATE | `Infrastructure/Persistence/CatalogFunctions.cs` | the four SQL functions as `DbFunction` stubs |
| CREATE | `Infrastructure/Persistence/Stores/CatalogStore.cs` | EF port implementation |
| MODIFY | `Infrastructure/Persistence/SouqSmartDbContext.cs` | 8 `DbSet`s + four `DbFunction` registrations |
| MODIFY | `Infrastructure/DependencyInjection.cs` | `ICatalogStore` registration |
| MODIFY | `Infrastructure/Persistence/UniqueViolationMapper.cs` | 11 new index → error code entries |
| MODIFY | `Presentation/SouqSmart.API/Middlewares/GlobalExceptionHandlingMiddleware.cs` | `INVALID_CURSOR` → `400` |
| CREATE | `Infrastructure/Persistence/Migrations/20261210120806_CatalogCore.cs` (+ designer, snapshot) | **the only S3 migration** |
| CREATE | `Presentation/SouqSmart.API/Controllers/{Products,Categories,Brands,Search}Controller.cs`, `Controllers/TrackedQuery.cs` | HTTP surface + the raw `attr.*` query dictionary |
| MODIFY | `Presentation/SouqSmart.API/Controllers/CompaniesController.cs` | `GET /companies/{id}/products` |
| CREATE | `tests/SouqSmart.Tests/S3/{S3TestHost,CatalogBrowseTests,ProductDetailTests,CategoryBrandTests,SearchTests}.cs` | HTTP behaviour |
| CREATE | `tests/SouqSmart.Tests/S3/Database/CatalogConstraintTests.cs` | PostgreSQL-only constraints, functions, real store translation |
| MODIFY | `tests/SouqSmart.Tests/S1/SchemaAndRoutesTests.cs` | 28 tables, 48 routes, later-slice guard moves to S4/S5 prefixes |
| MODIFY | `tests/SouqSmart.Tests/S2/Database/CompanyConstraintTests.cs`, `tests/SouqSmart.Tests/S2/S2TestHost.cs` | migration-count assertion 3 → 4; host no longer `sealed` so S3 can extend it |
| MODIFY | `tests/SouqSmart.Tests/database-test-baseline.txt` | 22 → 29 (S3 adds 7) |
| MODIFY | `docs/backend/{02-traceability.md,04-implementation-slices.md,04-migration-sequence.md}`, `docs/backend/contracts/catalog.md`, `docs/handoff/README.md` | status, traceability, contract notes |

**Out of scope:** offers/prices/stock (S5), reviews (S11), vendor submission, admin product routes, review/import (S4), compatibility check, facets (the contracted `GET /products` response `CursorPage<ProductCardDto>` has no facets field), per-route rate limits (documented divergence).

## 3. Deliverables produced

Domain and application

- `Domain/Entities/{Product,ProductVariant,ProductMedia,Brand,Category,Attribute,AttributeValue,CategoryAttribute}.cs` — the 8 tables as entities. `Product.Publish` encodes INV-10/OD-17 (`PublicationBlockers`); `Category.MaximumDepth = 4`; `Category.Deactivate` and `Brand.Archive` support INV-08/OD-21 in tests.
- `Domain/Catalog/VariantAttributes.cs` — canonical `jsonb` text: keys sorted, values always strings (OD-44, filtering contract §4).
- `Domain/Catalog/SearchText.cs` — OD-28 normalization (Arabic alef/hamza/taa-marbuta/alef-maksura, diacritics, tatweel; Latin diacritics; whitespace), `MinimumQueryLength = 2`.
- `Application/Common/Abstractions/ICatalogStore.cs` — read port plus `CatalogQuery`, `AttributePredicate`, `CatalogCursorPosition`, `CatalogProductRow`, `BrandListFilter`, `AttributeLink`.
- `Application/Features/Catalog/CatalogFiltering.cs` — sort names, `attr.<code>` parsing (`eq`, `neq`, `in`, `gte`, `lte`, `gt`, `lt`, `true`, `false`), 8-filter cap, `INVALID_FILTER`/`INVALID_SORT` rules, filter hash, base64url cursor (JSON `{v,s,k,id,h}`), `MatchesVariant` (one variant must satisfy all predicates).
- `Application/Features/Catalog/CatalogProducts.cs` — the one shared runner behind `/products`, `/brands/:id/products`, `/companies/:id/products` and `/search`.
- `Application/Features/Catalog/CatalogCategories.cs` — IVN-08 visibility (node + every ancestor) and the bounded tree builder.
- `Application/Features/Catalog/CatalogMapping.cs` — the single row→DTO projection; `Currency = "EGP"` (OD-08); cursor sort keys.
- `ProductQueries.cs`, `CategoryQueries.cs`, `BrandQueries.cs`, `SearchQueries.cs` — the 10 use cases (all `IAnonymousRequest`).

Infrastructure

- `Persistence/Configurations/CatalogConfigurations.cs` — 8 mappings: snake_case, `jsonb` attributes, partial uniques `ux_product_variants_default` and `ux_product_media_primary`, partial unique barcode, GIN `jsonb_path_ops` on `product_variants.attributes`, `gin_trgm_ops` on the three `search_text` columns, check `ck_products_published_complete`.
- `Persistence/Stores/CatalogStore.cs` — EF port. Visibility (`Published()`), text/brand/company/category filters, attribute filters, keyset paging, hydration.
- `Persistence/Migrations/20261210120806_CatalogCore.cs` — the 8 tables, all indexes, and hand-added SQL: `CREATE EXTENSION IF NOT EXISTS pg_trgm`, `catalog_attribute_numeric`, `catalog_attribute_text`, `catalog_uuid_after`, `catalog_category_visible` (created after `categories`).

Presentation — 10 routes (48 with S1/S2), all anonymous

| Route | Handler |
|---|---|
| `GET /api/v1/products` | `ListProductsQuery` → `CursorPage<ProductCardDto>` |
| `GET /api/v1/products/{id}` | `GetProductQuery` → `ProductDetailDto` (id or slug) |
| `GET /api/v1/products/{id}/variants` | `ListProductVariantsQuery` → `VariantDto[]` |
| `POST /api/v1/products/compare` | `CompareProductsQuery` (2–4 ids) → `CompareResultDto` |
| `GET /api/v1/categories` | `ListCategoriesQuery` (depth 1–4, counts) → `CategoryTreeDto[]` |
| `GET /api/v1/categories/{id}/attributes` | `GetCategoryAttributesQuery` → `CategoryAttributeDto[]` |
| `GET /api/v1/brands` | `ListBrandsQuery` → `PaginatedResponse<BrandDto>` |
| `GET /api/v1/brands/{id}/products` | `ListBrandProductsQuery` → `CursorPage<ProductCardDto>` |
| `GET /api/v1/search` | `SearchQuery` → `SearchResultDto` |
| `GET /api/v1/companies/{id}/products` | `ListCompanyProductsQuery` → `CursorPage<ProductCardDto>` |

## 4. Decisions and defaults applied

| # | Decision | Final? |
|---|---|---|
| 1 | Attribute filters are `EXISTS` over **one** active variant satisfying **all** predicates (contract §3). The EF store combines the predicate lambdas into one lambda (`Combine`/`ParameterBinder`), selects matching product ids, then filters products by `Contains`. Chaining one `EXISTS` per predicate was rejected: two variants would satisfy two filters. | Yes |
| 2 | Attribute filtering metadata follows the domain model: `Attribute.IsFilterable`, `IsRequired`, new `IsVariantAxis`; `CategoryAttribute.IsRequired` overrides `Attribute.IsRequired`. No per-category `isFilterable` column exists in the approved schema. | Yes |
| 3 | `eq`/`neq`/boolean use `EF.Functions.JsonContains` (the ADR-12 GIN index); `in` uses `catalog_attribute_text(...) IN (...)`, ranges use `catalog_attribute_numeric(...)`. | Yes |
| 4 | Category visibility is one SQL function, `catalog_category_visible(uuid)` (recursive over `parent_id`, STABLE), so list, detail and counts share INV-08 exactly. | Yes |
| 5 | The keyset tiebreak uses `catalog_uuid_after(uuid, uuid)`; .NET's `Guid` ordering is not PostgreSQL's `uuid` ordering, so the comparison is delegated to SQL. | Yes |
| 6 | Cursor = base64url JSON `{v,s,k,id,h}`. A different sort, a different filter hash, or garbage is `400 INVALID_CURSOR`. `newest`/`relevance` use a round-trip timestamp key (milliseconds would skip rows that share a second). | Yes |
| 7 | Sorts: `newest`/`relevance` → `published_at` desc, id desc; `rating` → `rating_average`, `rating_count` desc, id desc; `name` → `name_en`, id; `price_asc`/`price_desc` → id order until S5 (documented). | Until S5 |
| 8 | No offer exists before S5: `priceFrom`/`priceTo` null, `inStock` false, `sellerCount` 0, `variants[].availableQuantity` 0, and `inStock=true` honestly returns an empty list. | Until S5 |
| 9 | `MediaDto.url`, `BrandDto.logoUrl`, `CategoryTreeDto.iconUrl` stay `null` while no storage provider exists (ADR-12/OD-25). | Until OD-25 closes |
| 10 | `attribute.group` is always `null`: the approved schema has no group column. | Yes |
| 11 | An unknown/unpublished product, brand, company or hidden category is `404`; an unknown `categoryId` on a list route is an empty page. | Yes |
| 12 | `GET /companies/:id/products` reuses S2's `ICompanyStore.FindPublicAsync` (approved only) and filters `Product.SubmittedByCompanyId`. | Yes |
| 13 | `POST /products/compare` stays anonymous. The CSRF middleware only guards requests that carry a session cookie, so an anonymous POST passes and a cookie-carrying client must send the header (S1 rule unchanged). | Yes |

**Divergences from the spec text (documented, not silent):** no facets (the contracted response has no facets field); no per-route rate limit for `/search` and `/compare` (the global IP limiter applies); `INVALID_FILTER` cannot name the offending code because `AppException` carries no detail slot.

## 5. Open decisions that gate the next phase

- **OD-25 / ADR-12** — no storage provider. Media URLs, brand logos and category icons stay `null`; S4's media routes will need this closed.
- **S5** — `priceFrom`/`priceTo`/`inStock`/`sellerCount`/`availableQuantity` and the price sorts are placeholders until `SellerOffer`/`Inventory` exist.

## 6. Verified repository state

- Branch `backend-implemenation`, base `ee1827a`; this slice is committed locally on top of `ee1827a` (one commit, see `git log`). Not pushed, not merged.
- `dotnet build SouqSmart.slnx -c Release` → **0 warnings, 0 errors**.
- `SOUQSMART_TEST_DATABASE=… dotnet test SouqSmart.slnx -c Release` → **235 passed, 0 failed, 0 skipped** (206 HTTP + 29 database), run twice. Database slice alone: **29 passed** (`test-results/database.trx`).
- `dotnet ef migrations has-pending-model-changes` → **"No changes have been made to the model since the last migration."**
- Migration `20261210120806_CatalogCore` applied to a disposable PostgreSQL **16.4** on `127.0.0.1:55432` by the test fixture; 28 tables, 4 migrations applied.
- No CI (GitHub Actions) run exists for this commit; the workflow and the baseline gate were verified locally only.
- `apps/api/.env` was not opened, printed, copied or modified.

## 7. Constraints and guardrails for the next agent

- S3 is closed. Do not change these contracts without a recorded decision: the `CursorPage` envelope, the cursor format, the sort names, `attr.<code>` syntax, the one-variant rule, and the `catalog_*` SQL functions.
- One migration per slice. S4 owns `CatalogGovernance`; do not edit `CatalogCore`.
- Every new catalog read must go through `ICatalogStore` and `CatalogProductSearch.RunAsync` so the four list routes cannot drift.
- Database tests need `SOUQSMART_TEST_DATABASE`; the CI gate reads `tests/SouqSmart.Tests/database-test-baseline.txt` (now 29). A slice that adds or removes a database test updates that number in the same commit, after the suite has run.
- Warnings are errors (`Directory.Build.props`).

## 8. Explicitly not done

- S4 (vendor submission, product/brand/category review, publish route, import, compatibility) — not started.
- Any frontend change.
- Facets, per-route rate limits for search/compare, `GET /products/:id/offers`, reviews, stock alerts.
- A product `Archive` domain method (S4 will need it); archiving is exercised through `Brand.Archive` and `Category.Deactivate` only.
- No push, merge or deploy.

## 9. Next phase — first actions

1. Read `docs/backend/04-implementation-slices.md` §S4 and `docs/handoff/phase-6-s3-implementation.md` (this file).
2. Add `CatalogGovernance` in one migration: `product_review_requests`, `brand_requests`, `category_requests`, `product_import_jobs`, `compatibility_rules`, `product_compatibilities`.
3. Reuse `Product.Publish` (INV-10) for the publish route; wire `Product.Archive` there; keep the S3 reads unchanged.
4. Add the vendor/admin product routes; extend `S1/SchemaAndRoutesTests` (48 → 65 routes, 28 → 34 tables) and move the later-slice guard to S5 prefixes.

## 10. Handoff acceptance checklist

- [x] Scope implemented, S4 not started.
- [x] One migration (`CatalogCore`), 8 tables, applied on a disposable PostgreSQL 16.4.
- [x] 10 routes served anonymously; 48 total.
- [x] Filters, sorts and cursor paging covered by tests, including the one-variant rule and DB translation.
- [x] Build clean, 235/235 tests, database suite 29/29, no pending model changes.
- [x] Docs, traceability and handoff index updated.
- [x] No push, no merge, no `.env` access.
