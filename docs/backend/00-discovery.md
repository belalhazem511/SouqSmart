# Phase 0 — Discovery and gap analysis

Status: **DONE** · Date: 2026-12-08 · Branch: `backend-implemenation` (HEAD `b0b92cf`, cut from `refactor/dotnet-backend`)
Scope of this phase: documents only. No application code, migrations, endpoints or commits.

## Change plan (files created by this phase)

| Action | Exact path | Responsibility |
|---|---|---|
| CREATE | `docs/backend/00-discovery.md` | This spec-vs-repo audit, gap analysis and risk register |
| CREATE | `docs/backend/open-decisions.md` | Consolidated decision register with options, recommendation and impact |
| CREATE | `docs/handoff/phase-0-discovery.md` | Self-contained handoff for the next AI session |
| CREATE | `docs/handoff/README.md` | Handoff index (one line per phase) |

No other file is touched. `apps/api/.env` is not read. No commit is created.

---

## 1. Sources read

| Source | Path | What was taken from it |
|---|---|---|
| Business/API spec v0.1 (docx, 45,526 bytes) | `docs/api/Souq_Smart_Entities_and_API_Endpoints.docx` | 20 modules, 74 entities, 150 routes, 13 admin groups, relationship rules, API rules, open decisions |
| Endpoint registry (Markdown mirror) | `docs/api/endpoint-registry.md` | Machine-checked route list (150 rows) |
| Entity registry | `docs/database/entity-registry.md` | Machine-checked entity list (74 names) |
| Business baseline | `docs/requirements/business-baseline.md` | BR-01…BR-16 defaults and confirmed choices |
| Decision register | `docs/requirements/open-decisions.md` | D-01…D-11 |
| Delivery roadmap | `docs/requirements/implementation-roadmap.md` | Stage 0–10 sequence |
| Sitemap | `docs/requirements/sitemap.md` | 57 reference views (40 customer / 9 admin / 8 company) |
| Migration plan | `docs/architecture/phase-04-dotnet-backend-plan.md` | Stack decisions, package pins, exclusions |
| Repo rules | `AGENTS.md` | Placement, change-plan, invariants |
| Code | `apps/api/**` | Actual structure, packages, conventions, test setup |
| README | `README.md` | Current toolchain and DB instructions |

The spec was fully extracted with a docx→text pass; the `docs/specs/` path named in the brief does not exist, the real file is `docs/api/…`. The Desktop copy is byte-identical (45,526 bytes).

---

## 2. Spec inventory (verified)

### 2.1 Counts reconcile exactly

| Claim | Verified count | Method |
|---|---:|---|
| Modules | 20 | entity table rows |
| Candidate entities | **74** | comma-split of the 20 entity rows |
| Explicit routes | **150** | table rows matching `\| GET/POST/PATCH/DELETE \|` |
| Administrative resource groups | **13** | `/admin/*` group table (7 rows × 2 columns) |
| Reference views | 57 | `docs/requirements/sitemap.md` |

Route count by registry group:

| Group | Routes |
|---|---:|
| Authentication & accounts | 14 |
| Catalog & products | 13 |
| Companies | 11 |
| Vendor products & inventory | 11 |
| Cart & checkout | 10 |
| Orders & payments | 15 |
| Quotations | 16 |
| Shipping, installation & consultation | 10 |
| Customer services | 21 |
| Marketing & subscriptions | 10 |
| Admin operations | 19 |
| **Total** | **150** |

### 2.2 Modules and entities

| Module | Entities | Count |
|---|---|---:|
| Authentication | UserAccount, Role, UserRole, Session, VerificationToken | 5 |
| Customers | CustomerProfile, BusinessProfile, Address | 3 |
| Companies | Company, CompanyType, CompanyDocument, CompanyBadge, ServiceArea | 5 |
| Catalog | Product, ProductVariant, Brand, Category, ProductMedia | 5 |
| Specifications | Attribute, CategoryAttribute, AttributeValue | 3 |
| Compatibility | CompatibilityRule, ProductCompatibility | 2 |
| Sales | SellerOffer, Inventory, InventoryTransaction | 3 |
| Shopping | Cart, CartItem, WishlistItem | 3 |
| Orders | Order, VendorOrder, OrderItem, OrderStatusHistory | 4 |
| Quotations | QuotationRequest, PropertyType, RoomType, QuotationRoom, QuotationItem, QuotationRecipient, QuotationOffer, QuotationOfferItem | 8 |
| Finance | Payment, PaymentGroup, CommissionRule, FinancialTransaction, Settlement, Refund, Invoice | 7 |
| Shipping | Shipment, ShippingRate | 2 |
| Installation | ServiceProvider, InstallationRequest, InstallationAppointment | 3 |
| Consultation | ConsultationRequest | 1 |
| Marketing | Promotion, Coupon, CouponUsage, AdvertisingCampaign | 4 |
| Subscriptions | SubscriptionPlan, CompanySubscription | 2 |
| After-sales | ReturnRequest, ReturnItem, Warranty | 3 |
| Support | Review, SupportTicket, Conversation, Message | 4 |
| Management | Notification, ContentSection, SystemSetting, AuditLog | 4 |
| Approvals | CompanyReview, ProductReviewRequest, BrandRequest | 3 |
| **Total** | | **74** |

### 2.3 Administrative resource groups (13)

`/admin/categories`, `/admin/attributes`, `/admin/brands`, `/admin/commission-rules`, `/admin/compatibility-rules`, `/admin/shipping-rates`, `/admin/service-providers`, `/admin/promotions`, `/admin/subscription-plans`, `/admin/campaigns`, `/admin/content`, `/admin/settings`, `/admin/staff`.

The spec says only that these "propose CRUD endpoints"; **no method, path suffix, payload, permission or destructive-operation rule is defined**. They are not counted in the 150.

### 2.4 Rules the spec states

- Product → ProductVariant → SellerOffer → Inventory; shared product data separate from seller price/stock.
- Order → VendorOrder → OrderItem with price, commission and product snapshots; per-vendor fulfillment.
- QuotationRequest → QuotationRoom → QuotationItem; QuotationRecipient = eligible vendors; QuotationOffer → QuotationOfferItem; one accepted offer converts to one order.
- New products and shared product changes require review; approved vendors publish offers on existing products directly.
- Compatibility returns Compatible / Conditional / Incompatible / Unknown from documented evidence.
- Vendors see only their own offers, stock, orders, financial records and assigned requests.
- A verified vendor may switch to business-buyer mode under the same identity.
- Deactivation and archival never destroy order or financial history.
- Controllers do HTTP/validation only; services own business logic; roles/ownership enforced in the API; admin 2FA; secure sessions; verified webhooks; idempotent checkout/payment/offer acceptance; validate stock/price/coupon/compatibility at checkout; pagination; consistent validation errors; OpenAPI.

---

## 3. Repository inventory (verified at `b0b92cf`)

### 3.1 Solution

```
apps/api/
  SouqSmart.slnx
  Directory.Build.props        net10.0, nullable, implicit usings, TreatWarningsAsErrors=false
  global.json                  10.0.112, rollForward latestMajor
  Dockerfile / .dockerignore / .env.example
  .config/dotnet-tools.json    dotnet-ef 10.0.15
  src/Core/SouqSmart.Domain
  src/Core/SouqSmart.Application
  src/Infrastructure/SouqSmart.Infrastructure
  src/Presentation/SouqSmart.API
  tests/SouqSmart.Tests
```

Packages actually referenced:

| Project | Packages |
|---|---|
| Domain | MediatR 12.4.1 |
| Application | MediatR 12.4.1, FluentValidation 11.11.0 (+ DI), Logging.Abstractions 10.0.15 |
| Infrastructure | EF Core 10.0.15, EF Design 10.0.15, Npgsql.EntityFrameworkCore.PostgreSQL 10.0.0, DotNetEnv 3.2.0, Configuration 10.0.0 |
| API | EF Design 10.0.15, AspNetCore.OpenApi 10.0.15, Microsoft.OpenApi 2.13.0, Scalar.AspNetCore 2.16.7, Serilog (AspNetCore/Sinks/Enrichers/Compact) |
| Tests | xunit 2.9.2, Microsoft.NET.Test.Sdk 17.14.1, Mvc.Testing 10.0.15, FluentAssertions 6.12.2, NSubstitute 5.3.0, GitHubActionsTestLogger 3.0.6 |

No auth, storage, email, PDF, payment, background-job, caching, rate-limiting, OpenTelemetry or test-container package is referenced.

### 3.2 Existing code (28 `.cs` files, no business features)

| Area | Files | What exists |
|---|---|---|
| Domain | `Exceptions/AppException.cs` + 5 subclasses; `Localization/ErrorCodes.cs` (8 codes); `Localization/ErrorMessages.cs` (en/ar) | Error hierarchy, status mapping inputs, localized error strings |
| Application | `DependencyInjection.cs`, `Common/Behaviors/{Logging,Validation}Behavior.cs`, `Common/Models/{ErrorResponse,ValidationErrorResponse,PaginatedResponse}.cs` | MediatR + FluentValidation pipeline, response envelopes, offset pagination shape |
| Infrastructure | `DependencyInjection.cs`, `Configuration/DotEnvFile.cs`, `Persistence/{DatabaseConnection,SouqSmartDbContext,SouqSmartDbContextFactory}.cs` | Npgsql registration, `.env` loading, tolerant Supabase URL parser, design-time factory |
| API | `Program.cs`, `Extensions/Extensions.cs`, `HealthChecks/{DatabaseHealthCheck,HealthResponseWriter}.cs`, `Middlewares/{GlobalExceptionHandling,RequestLogging,RouteNotFoundHandler}.cs`, `Routing/LowercaseRouteConvention.cs`, `Logging/LoggingExtensions.cs` | Composition root, health endpoints, global error envelope, correlation-id request logging, lowercase routes |
| Tests | `DatabaseConnectionTests.cs`, `DotEnvFileTests.cs`, `GlobalExceptionHandlingMiddlewareTests.cs`, `HealthEndpointsTests.cs`, `GlobalUsings.cs` | 63 passing tests |

### 3.3 Database state

- `SouqSmartDbContext` declares **no `DbSet<>`**; `OnModelCreating` only calls `ApplyConfigurationsFromAssembly`.
- `Persistence/Configurations/` contains only `.gitkeep`; **0** `IEntityTypeConfiguration<>` classes.
- `Persistence/Write/Migrations/` contains only `.gitkeep`; **0** migrations.
- The live Supabase database has **no application tables** (`__EFMigrationsHistory` does not exist; `db:migrate:status` reports "No migrations were found").
- Connection verified: `db:migrate:status` executed a query in 108 ms; readiness returned `{"status":"ready","checks":{"database":"connected"}}` in 2.49 s.
- `DatabaseHealthCheck` only calls `Database.CanConnectAsync()` — green readiness does **not** imply schema exists.

### 3.4 CI and scripts

- `.github/workflows/api.yml`: restore, tool restore, build Release, test with `DATABASE_URL=postgresql://test:test@127.0.0.1:19999/test`. No database service, no migration check.
- Root `package.json`: `dev:api` = `dotnet run …`; `db:migrate*` = `cd apps/api && dotnet ef …`.
- Swagger/Scalar UI at `/api/docs`, OpenAPI JSON at `/openapi/v1.json`, port `4000`, base `/api/v1`.
- `MapControllers()` is called but **no controller exists**; `MapFallback` returns the JSON 404 envelope.

### 3.5 Conventions already in place

- MediatR handlers/validators by assembly scan; FluentValidation auto-registration; two pipeline behaviors.
- Global `ErrorResponse`/`ValidationErrorResponse` with `statusCode`, `code`, `errorMessage`, `errors[]`; Arabic/English via `Accept-Language` or `x-locale`.
- Lowercase route convention; JSON enums as strings.
- Feature folders mandated by `AGENTS.md`: `apps/api/src/Core/SouqSmart.Application/Features/<Feature>/`, controllers at `apps/api/src/Presentation/SouqSmart.API/Controllers/`, EF config at `Persistence/Configurations/`, migrations at `Persistence/Write/Migrations/`.

---

## 4. Coverage matrix — spec vs repo

| Spec area | Entities | Routes (spec) | Implemented entities | Implemented routes | Notes |
|---|---:|---:|---:|---:|---|
| Authentication & accounts | 5 | 14 | 0 | 0 | No auth stack at all |
| Customers / addresses | 3 | 4 | 0 | 0 | Profile routes counted above |
| Companies / vendor onboarding | 5 | 11 | 0 | 0 | No documents, approval or status route |
| Catalog / products | 5 | 13 | 0 | 0 | No media upload route |
| Specifications | 3 | 2 | 0 | 0 | Read-only attribute route only |
| Compatibility | 2 | 1 | 0 | 0 | Evidence model undefined |
| Sales (offers/inventory) | 3 | 11 | 0 | 0 | No reservation/concurrency design |
| Shopping (cart/wishlist) | 3 | 10 | 0 | 0 | Guest-cart mechanism undefined |
| Orders / payments | 4 | 15 | 0 | 0 | No status machine, no idempotency |
| Quotations | 8 | 16 | 0 | 0 | No lifecycle/expiry/withdrawal |
| Finance | 7 | 4 | 0 | 0 | No refund route; ledger undefined |
| Shipping | 2 | 2 | 0 | 0 | Tracking only; no shipment management |
| Installation | 3 | 7 | 0 | 0 | No provider/admin side |
| Consultation | 1 | 3 | 0 | 0 | No lifecycle or payment |
| Marketing | 4 | 8 | 0 | 0 | Coupon admin undefined |
| Subscriptions | 2 | 4 | 0 | 0 | Pricing/activation undecided |
| After-sales | 3 | 5 | 0 | 0 | No refund/warranty claim |
| Support | 4 | 7 | 0 | 0 | No moderation or vendor reply |
| Management | 4 | 3 | 0 | 0 | No public content route |
| Approvals | 3 | 5 | 0 | 0 | No review queues |
| **Total** | **74** | **150** | **0** | **0** | |

Repository coverage is **0 %** for entities and routes. The existing 63 tests cover infrastructure and middleware only.

---

## 5. Gap analysis

### 5.1 Routes with no supporting entity

| Route | Missing concept | Recommendation |
|---|---|---|
| `POST /products/:id/stock-alerts` | No `StockAlert` entity among the 74 | Add `StockAlert` (user/variant/contact, state, notified-at) |
| `POST /vendor/category-requests` | Only `BrandRequest` exists; no `CategoryRequest` | Add `CategoryRequest` or generalise to `CatalogChangeRequest` |
| `POST /vendor/products/import/preview`, `/confirm` | No import job/row entity | Add `ProductImportJob` + row errors (or stateless with short-lived storage) |
| `POST /checkout/confirm`, `/payments`, `/webhooks/payments/:provider`, `/quotations/:id/accept-offer` | Idempotency required by the spec, no entity | Add `IdempotencyRecord` (key, scope, request hash, status, response, expiry) |
| `POST /vendor/documents`, `/payments/:id/transfer-proof`, `POST /returns` (evidence) | Only `ProductMedia` exists; no generic file metadata | Add `FileAsset` + owner/type/purpose, or per-feature document tables |
| `GET /admin/reports`, `GET /admin/dashboard`, `GET /search` | Computed/derived — acceptable without an entity | Document as read models, not gaps |

### 5.2 Entities with no dedicated route (grouped)

| Group | Entities | Where they would surface |
|---|---|---|
| Admin-resource only | Attribute, CategoryAttribute, AttributeValue, CompatibilityRule, CommissionRule, ShippingRate, ServiceProvider, ContentSection, SystemSetting, Role, UserRole | The 13 admin groups, which are not enumerated |
| Nested/implied only | QuotationRoom, QuotationItem, QuotationRecipient, QuotationOfferItem, ReturnItem, ProductCompatibility, ProductMedia, InventoryTransaction, OrderStatusHistory, VerificationToken, Session, PaymentGroup | Created/read through a parent; no direct route needed, but rules must be defined |
| No route at all | **Refund**, **CompanyBadge**, **CompanyDocument review**, **BrandRequest admin review**, **ProductReviewRequest vendor status/revision** | Explicit gaps — see 5.3 |
| Read-only only | Invoice (GET list, no download), Warranty (GET only, no claim), Settlement (list/create only), AdvertisingCampaign (no admin view), ConsultationRequest (no lifecycle) | Need workflow routes |

### 5.3 Missing workflow routes

Acknowledged by the spec itself:

| Missing workflow | Needed routes (candidate) |
|---|---|
| Vendor application status/revision | `GET /vendor/application`, `GET /vendor/application/history` |
| Admin review of company profile changes | `GET /admin/companies/:id/documents`, `POST /admin/companies/:id/documents/:docId/approve\|reject` |
| Admin review of brand/category requests | `GET /admin/brand-requests`, `POST /admin/brand-requests/:id/approve\|reject`, same for category requests |
| Shipment management | `POST /vendor/shipments`, `PATCH /vendor/shipments/:id`, `POST /admin/shipments`, `POST /shipments/:id/proof-of-delivery` |
| Installation management (provider/admin) | `GET /provider/installations`, `POST /provider/installations/:id/accept`, `PATCH /provider/installations/:id/status`, `POST /admin/installations/:id/assign` |
| Refund processing | `POST /admin/orders/:id/refunds`, `GET /admin/refunds`, `POST /admin/refunds/:id/approve\|reject` |
| Support moderation | `GET /admin/support/tickets`, `PATCH /admin/support/tickets/:id`, `DELETE /admin/reviews/:id` or hide, vendor review reply |

Derived gaps not named in the spec but required by its rules or by the frontends:

| Area | Missing routes |
|---|---|
| Auth/session | `POST /auth/refresh` (or session renewal), `GET/DELETE /auth/sessions`, `POST /auth/change-password`, `POST /auth/2fa/setup`, `POST /auth/2fa/enable`, `POST /auth/2fa/disable` |
| Account | `POST /account/reactivate`, email/phone verification change flow, business-verification submission |
| Orders | invoice **download** (PDF), order-item level return link, vendor-order shipment link |
| Reviews | vendor reply, moderation, review eligibility check |
| Files | upload endpoint or signed-upload contract for media/documents/proofs/evidence |
| Notifications | `PATCH /notifications/read-all`, preferences |
| Quotations | offer withdrawal (vendor), customer decline, expiry handling |
| Admin | payment detail/verify transfer proof, settlement detail/approve, user detail/roles, staff management, Super Admin actions, quotation detail |

**All of the above are proposals for Phase 2, not approved scope.** They are tracked in `open-decisions.md` (OD-29).

### 5.4 Admin resource groups

Each of the 13 groups needs an operation matrix (list/detail/create/update/archive, permissions, uniqueness, audit) before any route is designed. The spec forbids blanket destructive CRUD.

### 5.5 Authorization and ownership gaps

| # | Ambiguity | Why it matters |
|---|---|---|
| A-01 | Which of the 150 routes are public? (catalog, companies, brands, content, plans, promotions read) | Anonymous access and rate limiting |
| A-02 | Vendor isolation rule per route: company id is never a client input, or always validated? | Cross-tenant leakage |
| A-03 | Company membership: "one vendor account per company" — can several people log in for one company? | Ownership model and invites |
| A-04 | Buyer/seller role switch: token claim vs ActiveRole header; default role | Authorization correctness |
| A-05 | Admin vs Super Admin capability split ("Super Admin controls staff", financial permission) | Privilege escalation |
| A-06 | Is 2FA mandatory only for admins, or optional for vendors/customers? | Auth flow |
| A-07 | Guest cart identity and merge semantics | Cart ownership |
| A-08 | "Verified review" eligibility (delivered item? refunded items?) | Review abuse |
| A-09 | `GET /quotation-offers/:id/pdf` audience and link expiry | Private offer leakage |
| A-10 | Invoice/PDF download authorization | Financial data leakage |
| A-11 | Business-buyer mode: is it a role, a profile, or both? | Identity model |
| A-12 | Ownership checks for admin routes that read vendor financial data | Audit and least privilege |

The repo currently has **no authentication middleware, no policies and no CORS policy**, so every route is anonymous until this is designed (Phase 3).

### 5.6 Data-modelling gaps

| Area | Gap | Phase-1 direction (recommended, not final) |
|---|---|---|
| Money | No precision, currency or rounding rule | `numeric(18,2)` EGP, `decimal`, round at line level half-away-from-zero, store currency code; document in Phase 1 |
| Bilingual | No decision for AR/EN content | Paired `*Ar`/`*En` columns behind a small value object; both required before publication |
| Status machines | None defined (order, vendor order, payment, quotation, offer, return, installation, company application, product review, subscription) | Enumerate states + allowed transitions in Phase 1 |
| Snapshots | Not defined (product name/variant/attributes, unit price, commission, tax, discount, totals) | Explicit snapshot columns/tables on order/vendor-order/order-item/offer |
| Soft delete / archival | Only prose ("deactivation and archival never destroy history") | `ArchivedAt`/status on catalog; no delete on financial/order rows; explicit query filters |
| Audit | `AuditLog` exists conceptually; no fields or write path | `CreatedAt/By`, `UpdatedAt/By`, `rowversion`, append-only audit for sensitive actions |
| Concurrency | No row versions, no stock-reservation design | `xmin`/rowversion; reservation table with 15-minute default expiry |
| Idempotency | Required but no mechanism | `Idempotency-Key` header + record table |
| Files | No storage model | `FileAsset` + signed upload/download |
| Search | Arabic full-text support is not native in PostgreSQL | Decide FTS config vs `pg_trgm` vs external (OD-28) |
| RLS | Supabase RLS would be bypassed by the direct `postgres` connection | App-layer authz + optional RLS hardening (OD-27) |
| Pagination | `PaginatedResponse` is offset-based; search may need cursor | Decide per collection type (OD-20) |

### 5.7 Cross-cutting gaps

Auth/session/2FA/Google, CORS (three separate frontends), email/SMS, file storage, PDF (offer/invoice), payments + webhooks, background jobs/outbox, caching, rate limiting, request-size limits, security headers, secrets management, structured audit, OpenAPI annotations/examples, API versioning policy, integration tests against PostgreSQL, and migration/deploy automation.

---

## 6. Spec vs repo conflicts

| # | Spec says | Repo says | Resolution |
|---|---|---|---|
| C-01 | NestJS + Prisma + Next.js baseline | ASP.NET Core 10 + EF Core 10 + Npgsql, MediatR/FluentValidation | **Repo wins** (task brief; confirmed by `AGENTS.md`) |
| C-02 | "74 candidate entities / 150 routes / 13 admin groups" | Verified identical | No conflict |
| C-03 | Spec is "not an implemented API, final ERD, schema or OpenAPI contract" | Repo has no entities, routes or migrations | Consistent: both are pre-implementation |
| C-04 | Fields, keys, cardinalities, payloads and status codes "remain to be specified" | No design docs exist yet | Phase 1/2 must specify them |
| C-05 | 57 reference views | 150 routes + 13 admin groups | Routes exceed views; mapping required in Phase 2 (not 1:1) |
| C-06 | "Vendors access only their own … assigned requests" | No auth exists | Phase 3 must enforce centrally |

No contradictory **business** rules were found between spec and repo; the repo has no business rules yet.

### 6.1 Ambiguous or colliding names

- **`CompanyReview`** (Approvals) vs **`Review`** (Support) and `GET /companies/:id/reviews` — approval decision vs customer rating. Rename one in Phase 1 (e.g. `CompanyApprovalReview`).
- **`ProductReviewRequest`** (approval queue) vs **`Review`** (rating) — same risk.
- **`ServiceArea`** (Companies) vs `ShippingRate`/`/shipping/areas` — is it installation coverage, shipping coverage, or both?
- **Vendor account vs company vs business profile** — three concepts, overlapping ownership.
- **`VerificationToken`** — used for email verification *and* password reset? One table with purpose, or two?
- **`PaymentGroup`** — collection grouping is mentioned once, with no route or rule.
- **`CompanyBadge`** — verification badge vs marketing badge; no route.

---

## 7. Risk register

| # | Risk | Impact | Likelihood | Mitigation | Phase |
|---|---|---|---|---|---|
| R-01 | Scope: 150 routes, 74 entities, 13 admin groups, 57 views with no dates or budget | High | High | Vertical slices, gate by feature flags, no big-bang schema | 4 |
| R-02 | Spec is a registry, not a contract (no fields/DTOs/status codes/permissions) | High | Certain | Phases 1–2 produce them before code | 1–2 |
| R-03 | Money/tax/commission/refunds undecided | High | High | Fixed-precision model + config/strategy; gate commercial features | 1/3 |
| R-04 | Payment providers and Egypt-specific flows undecided | High | High | Provider abstraction + sandbox adapter; no invented policy | 3–4 |
| R-05 | Cross-tenant leakage (vendor/company scoping) | Critical | Medium | Central ownership policies + isolation tests on every vendor route | 3+ |
| R-06 | Arabic search quality (no native AR stemmer) | Medium | High | Decide FTS strategy early; evaluate `pg_trgm`/simple config | 3–4 |
| R-07 | Supabase pooler limits (6543, no prepared statements, connection cap) | Medium | Medium | Modest pool size, no session features at runtime, `DIRECT_URL` for migrations | 3 |
| R-08 | No RLS; direct `postgres` role bypasses it | High | Medium | App-layer authz + optional per-request role/RLS hardening | 3 |
| R-09 | Idempotency gaps (checkout/payment/webhook/accept-offer) | High | High | Idempotency record + unique constraints + tests | 3–4 |
| R-10 | Stock oversell under concurrency | High | Medium | Reservation + rowversion + transactional decrement | 4 |
| R-11 | Order/return/refund state machine ambiguity | High | High | Phase 1 transition tables reviewed before code | 1 |
| R-12 | Compatibility evidence model undefined (firmware constraints) | Medium | High | Evidence fields + Unknown default; gate claims | 1/4 |
| R-13 | Admin groups unbounded CRUD | Medium | High | Explicit operation matrix per group | 2 |
| R-14 | No DB-backed tests; CI uses an unreachable fake URL | Medium | Certain | Add Testcontainers/Postgres service for integration tests | 3–4 |
| R-15 | Frontends depend on `/api/v1`; contract drift | High | Medium | OpenAPI-first, typed `packages/types` kept in sync (no changes now) | 2+ |
| R-16 | Bilingual content and error localization consistency | Medium | Medium | Paired columns + AR/EN validation rules | 1 |
| R-17 | Deactivation/archival accidentally destroys history | Critical | Low | Status-only, no cascade deletes, audit | 1 |
| R-18 | 2FA/session security for admins | High | Medium | TOTP + short-lived sessions + re-auth for sensitive ops | 3 |

---

## 8. Open decisions

Consolidated in `docs/backend/open-decisions.md`: OD-01…OD-40, each with options, a recommended default, impact and gate. The spec's own D-01…D-11 are folded in and cross-referenced.

---

## 9. Phase 0 conclusion

- The spec is internally consistent (20/74/150/13) and fully captured.
- The repository is a **clean scaffold**: build/test green, real Supabase connectivity proven, but **0 entities, 0 controllers, 0 features, 0 migrations**.
- The next phase (domain model) can start without code, but six decisions materially change the schema and should be answered or explicitly defaulted first: IDs, money precision, bilingual modelling, auth/session scheme, company membership, and the proposed route/entity additions (OD-15…OD-19, OD-29).
- Nothing in this phase changes runtime behaviour; the quality gate remains `dotnet build` 0 warnings / 0 errors and 63/63 tests.
