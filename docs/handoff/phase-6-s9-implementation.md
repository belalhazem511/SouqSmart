# Phase 6.11 — S9 Quotations (implementation handoff)

Date: 2026-12-16. Branch: `backend-implementation`. Commits: `d3e658e` (domain + migration), `e728f4e` (handlers, controllers, accept, PDF, expiry, shared order placement), `608add0` (PostgreSQL proofs + HTTP tests + caps), final docs commit (this file, CI exact-count gate, progress log).

## 1. What S9 delivers

A customer creates a quotation request (draft, editable with `If-Match`), submits it to assigned companies (or lets eligibility pick them), and assigned vendors send versioned private offers. The customer compares offers (explicit action marks `Submitted → Viewed`), accepts exactly one offer with the version it saw, and the accept converts the request into ONE `PendingPayment` order through the SAME shared order-placement code that S7 checkout uses (one transaction: accept, order + snapshots from quoted prices, stock reservation where lines carry a variant, other offers superseded, idempotency record). Offer PDFs are generated on demand and streamed through an HMAC-signed short-lived token (nothing stored, not an invoice, no tax figures). Expiry of offers and requests runs in a hosted worker through the real DI graph with a controllable clock, idempotently, one bad row does not stop the batch, with exponential backoff and log throttling. PA-22 is implemented (`POST /api/v1/admin/quotations/{id}/assign`, permission `admin.quotations.manage`).

## 2. Files (all exact paths)

Domain / migration (commit 1):
- `apps/api/src/Core/SouqSmart.Domain/Enums/QuotationEnums.cs` (CREATE)
- `apps/api/src/Core/SouqSmart.Domain/Entities/Quotations.cs` (CREATE: 8 entities)
- `apps/api/src/Core/SouqSmart.Domain/Entities/Orders.cs`, `Dtos/OrderDtos.cs`, `Activities/OrdersHandlers.cs` (MODIFY: nullable catalog links on order items)
- `apps/api/src/Core/SouqSmart.Domain/Security/Permissions.cs`, `Localization/ErrorCodes.cs`, `Localization/ErrorMessages.cs` (MODIFY)
- `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Configurations/QuotationConfigurations.cs` (CREATE), `OrdersConfigurations.cs` (MODIFY)
- `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/SouqSmartDbContext.cs`, `UniqueViolationMapper.cs` (MODIFY)
- `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Migrations/20261216115345_Quotations.cs` + `.Designer.cs` + snapshot (CREATE/MODIFY)

Application / infrastructure / API (commit 2):
- `apps/api/src/Core/SouqSmart.Application/Common/Abstractions/IQuotationStore.cs`, `IQuotationSettings.cs` (CREATE)
- `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Stores/QuotationStore.cs` (CREATE)
- `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Configuration/QuotationSettings.cs` (CREATE), `DependencyInjection.cs` (MODIFY)
- `apps/api/src/Core/SouqSmart.Application/Features/Orders/OrderPlacement.cs` (CREATE: shared `ReserveAsync` + `BuildAndSaveAsync`), `Checkout.cs` (MODIFY to use it; S7 behaviour preserved)
- `apps/api/src/Core/SouqSmart.Application/Features/Quotations/QuotationDtos.cs`, `QuotationRequests.cs`, `QuotationAssignment.cs`, `QuotationOffers.cs`, `QuotationAccept.cs`, `QuotationPdf.cs`, `QuotationExpiry.cs` (CREATE)
- `apps/api/src/Presentation/SouqSmart.API/Controllers/QuotationsController.cs`, `VendorQuotationsController.cs`, `AdminQuotationsController.cs`, `QuotationOffersPdfController.cs`, `QuotationReferenceController.cs` (CREATE)
- `apps/api/src/Presentation/SouqSmart.API/HostedServices/QuotationExpiryService.cs` (CREATE), `Extensions/Extensions.cs`, `Middlewares/GlobalExceptionHandlingMiddleware.cs`, `Security/RateLimiting/AuthRateLimiting.cs`, `Security/RateLimiting/PublicRateLimiting.cs`, `appsettings.json` (MODIFY)

Tests / guards / CI (commits 3–5):
- `apps/api/tests/SouqSmart.Tests/S1/SchemaAndRoutesTests.cs` (MODIFY: 66 tables already; 125 routes, later-slice guard now S10 prefixes)
- `apps/api/tests/SouqSmart.Tests/S5/InternalSystemRequestTests.cs` (MODIFY: 6 internal requests incl. `ExpireQuotationsCommand`)
- `apps/api/tests/SouqSmart.Tests/S9/Database/QuotationConcurrencyTests.cs` (CREATE: 13 PostgreSQL tests)
- `apps/api/tests/SouqSmart.Tests/S9/InMemoryQuotationStore.cs`, `S9TestHost.cs`, `S9TestSupport.cs`, `S9QuotationFlowHttpTests.cs`, `S9RouteAccessTests.cs`, `S9RateLimitTests.cs` (CREATE: 6 HTTP tests)
- `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt` (MODIFY: 87 → 100)
- `.github/workflows/api.yml` (MODIFY: database count gate `-ge` → `-eq` for total, executed and database-class count)
- `docs/handoff/phase-6-s9-progress.md`, `docs/handoff/phase-6-s9-implementation.md`, `docs/handoff/README.md` (CREATE/MODIFY)

## 3. Route coverage (17 new: 16 from the slice + PA-22)

| Method | Route | Notes |
|---|---|---|
| GET | `/api/v1/quotations` | own list, offset paging, sort `createdAt|expiresAt|status`, status filter |
| POST | `/api/v1/quotations` | draft; optional `Idempotency-Key`; bucket `quotation-create` |
| GET | `/api/v1/quotations/{id}` | customer/admin; returns `ETag` |
| PATCH | `/api/v1/quotations/{id}` | `If-Match` required (428 / 412→409 `CONCURRENCY_CONFLICT`) |
| POST | `/api/v1/quotations/{id}/submit` | Draft → Submitted → Open; creates recipients; idempotent while Open/OffersReceived |
| POST | `/api/v1/quotations/{id}/cancel` | declines open offers; idempotent; admin allowed |
| GET | `/api/v1/quotations/{id}/offers` | customer/admin all sent versions; assigned vendor only own rows |
| POST | `/api/v1/quotations/{id}/compare` | marks included `Submitted` offers `Viewed`; matrix + cheapest/fastest/bestValue |
| POST | `/api/v1/quotations/{id}/accept-offer` | `Idempotency-Key` required; carries `offerVersion`; 201 / replay 201 / 409; bucket `quotation-accept` |
| GET | `/api/v1/quotation-offers/{id}/pdf` | session → signed link; `?token=` → PDF stream; bucket `quotation-pdf` |
| GET | `/api/v1/vendor/quotation-requests` | assigned-only join, default sort `expiresAt` asc |
| GET | `/api/v1/vendor/quotation-requests/{id}` | area only (no street/contact); own offers only |
| POST | `/api/v1/vendor/quotation-offers` | draft → submitted, n+1 when latest is sent; bucket `quotation-offer-write`; returns `ETag` |
| PATCH | `/api/v1/vendor/quotation-offers/{id}` | `If-Match`; draft edit/submit, revision (new version), `withdraw: true` (idempotent) |
| GET | `/api/v1/property-types` | anonymous, `Cache-Control: public, max-age=300` |
| GET | `/api/v1/room-types` | anonymous, optional `propertyTypeId` (`INVALID_FILTER` for unknown) |
| POST | `/api/v1/admin/quotations/{id}/assign` | PA-22; `admin.quotations.manage`; Submitted → Open, adds recipients to Open |

## 4. Schema

Migration `20261216115345_Quotations` (12 migrations total): 8 tables `property_types`, `room_types`, `quotation_requests`, `quotation_rooms`, `quotation_items`, `quotation_recipients`, `quotation_offers`, `quotation_offer_items` — all with RLS enabled in the same migration, sequence `quotation_numbers`, unique indexes `ux_quotation_requests_number`, `ux_quotation_requests_accepted_offer` (partial), `ux_quotation_requests_converted_order` (partial), `ux_quotation_recipients_request_company`, `ux_quotation_offers_request_company_version`, and the final guard `ux_quotation_offers_one_accepted` on `quotation_offers(quotation_request_id) WHERE status = 'Accepted'`. `order_items.seller_offer_id/product_id/product_variant_id` became nullable and `order_items` gained `seller_offer_id` reference for quotation service lines (see `OrdersConfigurations.cs` / migration). Totals: **125 routes, 66 tables, 12 migrations, 447 tests (100 database)**.

## 5. Verified checks (commands and results)

Disposable PostgreSQL 16.4 at `127.0.0.1:55437`, `SOUQSMART_TEST_DATABASE='Host=127.0.0.1;Port=55437;Database=postgres;Username=postgres'`. No real Supabase connection. No `.env` file opened.

- `dotnet build SouqSmart.slnx -c Release` → Build succeeded, 0 warnings, 0 errors.
- Full suite twice (with database): 447/447 passed both runs (run 1 and run 2 records in progress log).
- Database tests: 100/100 (87 previous + 13 `S9.Database.QuotationConcurrencyTests`).
- `dotnet ef migrations has-pending-model-changes` → no changes.
- S7 regression: `CheckoutConcurrencyTests` 15/15 after the shared `OrderPlacement` extraction (`ReserveAsync` before the coupon/expected-total checks, `after-reserve` fault hook at the same stage as S7).
- Guards: `SchemaAndRoutesTests` 6/6 (125 routes), `InternalSystemRequestTests` + routes 8/8.
- HTTP S9 tests: 6/6 (full flow with privacy, PDF valid/tampered/expired/wrong owner, replay, second accept 409, withdraw, cancel, PA-22, public reference data, 15-route 401 matrix, 403/404 matrix, scoped vendor offers, admin 2FA, four 429 buckets).

### Mutation proofs (temporary code/migration edit → named test → restored)

| # | Protection disabled | Named test | Result with mutation | Restored |
|---|---|---|---|---|
| M1 | Idempotent accept replay returns a fixed wrong body | `Proof1_twenty_concurrent_accepts_with_one_key_make_one_order_and_replay_it` | FAILED (OrderId set had a second id) | PASS |
| M2 | `ux_quotation_offers_one_accepted` index removed from migration (non-unique index) | `Proof2_the_partial_unique_index_is_the_final_guard_for_one_accepted_offer` | FAILED | PASS |
| M3 | `offer.Version != request.OfferVersion` check removed in accept | `Proof3_a_stale_version_is_refused_and_the_accepted_latest_version_is_the_snapshot` | FAILED | PASS |
| M4 | Request expiry (time/status) check removed in accept | `Proof4_accept_versus_expiry_has_one_winner_and_the_state_machine_holds` | FAILED | PASS |
| M5 | `BeginTransactionAsync` commits immediately (no rollback on failure) | `Proof5_accept_when_stock_fails_creates_nothing_leaks_no_reservation_and_leaves_the_request_open` | FAILED | PASS |
| M6a | Status condition removed from `TrySupersedeForRevisionAsync` | `Proof6_the_supersede_condition_has_exactly_one_winner_without_the_request_lock` | FAILED | PASS |
| M6b | `ux_quotation_recipients_request_company` unique index removed | `Proof6_duplicate_vendor_assignment_is_unique_per_request_and_company` | FAILED | PASS |
| M7 | Reservation ordering (`OrderBy StockOfferId`) removed from `OrderPlacement.ReserveAsync` | `Proof7_two_accepts_with_opposite_item_order_never_deadlock` | FAILED (deadlock) | PASS |

After restore: build 0/0 and all 13 database proofs passed again.

## 6. Constraints and guardrails kept

No change outside `apps/api`, its tests, `.github/workflows/api.yml` and `docs/handoff`; no `.env` opened; no Supabase contact; untracked `Souq-Smart-S5-Continuation-Handoff.md` left untracked. S7 behaviour preserved by the same shared placement service and order of operations. Request lock (`SELECT *, xmin … FOR UPDATE`, fixed to include `xmin` for the rowversion column), conditional updates, unique indexes. Error envelope, lowercase routes, cookie session + CSRF, admin permission. No new NuGet dependency (PDF writer is hand-written minimal PDF 1.4, ASCII/English only).

## 7. PO coverage summary / authorization sweep

`S9RouteAccessTests` is the S9 sweep table: all 17 routes × unauthenticated (401), wrong role (403 for customer→vendor and admin; vendor→admin 403), another customer (404), unassigned vendor (404), cross-vendor (404), vendor scoped offer list (JSON privacy: no competitor id/name/price), admin without 2FA (403) and with 2FA (200). Holes found and fixed: (1) `CreateQuotationOfferHandler` validated the body before the permission check, so a customer got 400 instead of 403 — permission check moved first; (2) test assumption that vendor→customer routes is 403 was wrong: `VendorPermissions` includes customer permissions, so the routes are scoped to the caller's own rows (test asserts 200 own list + 404 on another customer's request). The older `AuthorizationSweepTests` class was not itself extended; the S9 table lives in `S9RouteAccessTests` for all 17 new routes.

## 8. Divergences from the contract / not done

- Contract extensions implemented (also in `phase-6-s9-progress.md`): required `offerVersion` on accept; optional `productVariantId` on request items and offer lines (variant lines reserve real stock, others are service lines); `warrantyMonths` on offer items; `brand` on offer lines is NOT stored (matrix cell `brand` is null); vendor list filter is `cityId` as a string (contract says query `cityId`); response includes `recipientCount`, `description`, `preferredStartDate`, `budgetRange`, `preferredContact`; `MoneyInput { amount, currency }` must be EGP; `validUntil` must be future (`OFFER_VALIDITY_ELAPSED`) and ≤ request `ExpiresAt` + 7-day grace; create offer updates an existing `Draft` or creates n+1 (contract text) and returns `ETag`; `PATCH` with `withdraw: true` wins over content fields and is idempotent when already `Withdrawn`; `GET`/`PATCH` draft return `ETag W/"<xmin>"`; stale `If-Match` gives `CONCURRENCY_CONFLICT` mapped 409 platform-wide (contract lists 412); unassigned vendor on all vendor routes answers 404 `NOT_FOUND`; offer PDF for a `Draft` is 409 `ILLEGAL_STATE_TRANSITION`; missing `Quotations:Pdf:Secret` is 503 `STORAGE_NOT_CONFIGURED`; best-value constant is ≥ 90% item coverage; `POST /quotations/{id}/submit` opens synchronously (returns `Open`); vendor notifications are not written (no notification subscriber in this slice); `properties/room-types` return `code = slug`, `iconUrl = null`, `defaultCategories = []`.
- **NOT VERIFIED**: the scripted real-API + disposable-PostgreSQL HTTP smoke run required by the prompt was NOT executed (the HTTP flow was verified only through the in-test host with in-memory ports, and concurrency/expiry/stock through real PostgreSQL handler-level tests). GitHub Actions was NOT run and is never claimed. The S8 handoff dead-row refresh was not done. PA-23 (offer detail read that sets `Viewed`) and PA-24 (explicit withdraw route) remain OPEN — recommended defaults: keep both deferred; compare marks `Viewed`, `PATCH { withdraw: true }` is the sanctioned withdraw.
- Dependency license audit (report only, no changes): MediatR 12.4.1 (Apache-2.0; v13+ is commercial — do not upgrade without approval), FluentAssertions 6.12.2 (Apache-2.0; v8+ is commercial — pin, do not upgrade), AutoMapper is not present. Other direct packages are permissive: Microsoft.* / ASP.NET / EF Core (MIT), Npgsql.EntityFrameworkCore.PostgreSQL 10.0.0 (PostgreSQL licence), DotNetEnv 3.2.0 (MIT), FluentValidation 11.11.0 (Apache-2.0), Serilog.* (Apache-2.0/MIT), Scalar.AspNetCore 2.16.7 (MIT), xunit 2.9.2 (Apache-2.0), NSubstitute 5.3.0 (BSD), GitHubActionsTestLogger (MIT). No commercial or copyleft dependency added.

## 9. COVERAGE, debt and S10

- Routes: 125 of 150 (83%) served after S9 (17 new: 16 slice + PA-22). Remaining 25 belong to S10 Installation & consultation (14: PA-30…PA-35) and S11 After-sales, reviews & support. Entities: 66 of 74 (89%); the 8 missing belong to S10/S11. Checked against slice document counts (150 routes / 74 entities); `docs/api/endpoint-registry.md` was not re-audited in this session.
- Debt: rate limits verified only locally and in tests; Supabase pre-apply checklist (RLS bypass role, `search_path`, backup, rollback); OD-25 storage still closed (PDF on demand only, nothing stored); no payment provider; commission (OD-01) and tax (OD-02) undecided (snapshot columns exist, zero rates, never invented); invoice content undecided; refunds entity-only; settlements stay Draft; `shipments.status` has no check constraint; license findings above; smoke run not executed; vendor notifications not written; `brand` not stored on offer lines.
- Ready-to-use prompt for S10: "Start S10 (Installation & consultation) on the current branch (`backend-implementation`; do not rename, push, merge or rewrite history). Do not redo S1..S9. Never touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`, never open `.env`, never contact real Supabase. Gate: read the S9 handoff (`docs/handoff/phase-6-s9-implementation.md`) and confirm its checks; run the full suite on a fresh disposable PostgreSQL 16.4. Authority: `docs/backend/04-implementation-slices.md` §S10 (14 routes incl. PA-30…PA-35, 4 tables, one migration `InstallationAndConsultation`), its contract and domain docs. Follow the same rules: RLS in the same migration, config-driven rate limits, real-DI expiry/timeout workers with controllable clock, mandatory PostgreSQL proofs with barrier tests and a mutation proof for every protection, HTTP access tests for every route, authorization sweep extension, CI exact-count gate (baseline file exact match), documented contract divergences, no invented policy (OD-01/02 tax/commission undecided, OD-25 storage closed), redacted smoke run, 10-section handoff + README row, stop with at most 5 blocking questions."

## 10. Blocking questions (≤ 5, grouped, each with a recommended answer)

1. **Smoke run**: should the real-API + PostgreSQL smoke be executed before S10 starts? Recommended: yes, in a follow-up session using the existing smoke script pattern; until then it stays NOT VERIFIED.
2. **PA-23 / PA-24**: keep both deferred as recommended (compare marks `Viewed`, `PATCH { withdraw: true }`)? Recommended: keep deferred; the slice does not depend on them.
3. **Rate of vendor notifications**: write `Notification` rows for invites/offers/accept now or later? Recommended: later, with the notification subscriber; no notification content is defined in the slice.
4. **Offer-line `brand`**: add a `brand` column on `quotation_offer_items` in a later migration (contract DTO lists `brand?`) or keep null? Recommended: add a small follow-up migration in S10 if the contract registry still lists `brand`.
5. **Supabase pre-apply checklist**: confirm the pre-apply checklist (RLS bypass role, backup, rollback) is executed by the operator before the next deployment; the agent must not touch real Supabase. Recommended: operator-run, tracked as release debt.
