# Phase 6.11 — S9 Quotations (closure handoff)

## 1. Phase identity and status

- Phase: 6.11 — S9 Quotations (implementation + closure).
- Status: **COMPLETE** (closure, 2026-12-17). S10 not started.
- Branch: `backend-implementation` (not renamed, not pushed, not merged).
- Commits on top of `2985a74`: `d3e658e` domain + migration, `e728f4e` handlers/controllers/accept/PDF/expiry, `608add0` PostgreSQL proofs + HTTP tests, `595034a` handoff/README/flaky privacy assertion fix, `b04341a` CI exact-count gate, `55e2110` closure: database clock + PA-22 gap + cancel audit JSON, `4b2d49e` deterministic slow-clock proof, `909d4d1` closure: offer line inherits request variant (smoke defect), final commit: closure docs.
- Next phase: S10 (Installation & consultation); see §9.

## 2. Objective and acceptance criteria

S9 implements quotations per `docs/backend/04-implementation-slices.md` §S9 (16 routes, 8 tables, one migration `Quotations`) plus accepted PA-22 (1 route, total 17) → 125 routes.

| Criterion | State |
|---|---|
| 16 slice routes + PA-22 assign, error envelope, cookie session + CSRF, admin permission | **IMPLEMENTED, VERIFIED** (route guard 125, HTTP tests, smoke) |
| 8 tables + RLS in the same migration, reference tables no seed | **IMPLEMENTED, VERIFIED** (table guard 66, migration count 12, `RowLevelSecurityTests`) |
| Offers immutable once sent; revision creates n+1; accept carries `offerVersion`; mismatch/superseded 409 | **IMPLEMENTED, VERIFIED** (DB Proof3, HTTP, smoke) |
| Accept = ONE order through shared `OrderPlacement`, stock reserved for variant lines, other offers rejected, idempotent key, all-or-nothing | **IMPLEMENTED, VERIFIED** (DB Proof1/2/5/7, smoke with reserved inventory row) |
| Expiry worker through real DI, idempotent, one bad row does not stop batch, backoff | **IMPLEMENTED, VERIFIED** (DB test with injected trigger; real-API smoke has worker disabled by env; worker path verified at DB level) |
| Expiry decisions use one consistent time source | **IMPLEMENTED, VERIFIED** (database clock `SELECT now()` inside the transaction; skew tests; mutations N1/N2) |
| Vendor privacy (404 unassigned, area only, no competitor data) | **IMPLEMENTED, VERIFIED** (HTTP flow test, DB tests, real-API smoke) |
| On-demand PDF via HMAC signed URL, no storage, not an invoice, no tax figures | **IMPLEMENTED, VERIFIED** (HTTP flow test, smoke: valid/tampered/expired/wrong owner, content checks) |
| Mandatory PostgreSQL proofs + mutation proof for every protection | **VERIFIED** (table in §6) |
| Security tests for all 17 routes + authorization sweep | **VERIFIED** (S9RouteAccessTests; sweep table in §6) |
| Real-API smoke on disposable PostgreSQL | **VERIFIED 2026-12-17** (redacted in §6) |
| Dependency license audit | **DONE** (report in §6, no change made) |
| Soak / flakiness loop | **VERIFIED** (results in §6) |
| Final quality gate | **VERIFIED** (results in §6) |

## 3. Deliverables produced

Domain/schema: `apps/api/src/Core/SouqSmart.Domain/Enums/QuotationEnums.cs`, `Entities/Quotations.cs`, `Entities/Orders.cs` (nullable catalog links), `Security/Permissions.cs`, `Localization/ErrorCodes.cs`, `ErrorMessages.cs`; `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Configurations/QuotationConfigurations.cs`, `OrdersConfigurations.cs`, `SouqSmartDbContext.cs`, `UniqueViolationMapper.cs`, `Migrations/20261216115345_Quotations.cs` (+ designer, snapshot).

Application/infrastructure/API: `Features/Orders/OrderPlacement.cs`, `Checkout.cs`; `Features/Quotations/{QuotationDtos,QuotationRequests,QuotationAssignment,QuotationOffers,QuotationAccept,QuotationPdf,QuotationExpiry}.cs`; `Common/Abstractions/{IQuotationStore,IQuotationSettings}.cs`; `Persistence/Stores/QuotationStore.cs`; `Configuration/QuotationSettings.cs`, `DependencyInjection.cs`; controllers `QuotationsController`, `VendorQuotationsController`, `AdminQuotationsController`, `QuotationOffersPdfController`, `QuotationReferenceController`; `HostedServices/QuotationExpiryService.cs`, `Extensions/Extensions.cs`, `Middlewares/GlobalExceptionHandlingMiddleware.cs`, `Security/RateLimiting/{AuthRateLimiting,PublicRateLimiting}.cs`, `appsettings.json`.

Tests/guards: `apps/api/tests/SouqSmart.Tests/S9/Database/QuotationConcurrencyTests.cs` (17 PostgreSQL tests), `S9/{InMemoryQuotationStore,S9TestHost,S9TestSupport,S9QuotationFlowHttpTests,S9RouteAccessTests,S9RateLimitTests}.cs` (6 HTTP tests), `S1/SchemaAndRoutesTests.cs`, `S5/InternalSystemRequestTests.cs`, `database-test-baseline.txt` (104), `.github/workflows/api.yml` (exact-count gate), `docs/handoff/*`.

17 routes: `GET/POST /api/v1/quotations`; `GET/PATCH /api/v1/quotations/{id}`; `POST /api/v1/quotations/{id}/{submit,cancel,compare,accept-offer}`; `GET /api/v1/quotations/{id}/offers`; `GET /api/v1/quotation-offers/{id}/pdf`; `GET /api/v1/vendor/quotation-requests`; `GET /api/v1/vendor/quotation-requests/{id}`; `POST /api/v1/vendor/quotation-offers`; `PATCH /api/v1/vendor/quotation-offers/{id}`; `GET /api/v1/property-types`; `GET /api/v1/room-types`; `POST /api/v1/admin/quotations/{id}/assign` (PA-22).

PDF library: **none** — hand-written minimal PDF 1.4 writer in `QuotationPdf.cs` (English/ASCII only, no dependency).

### Dependency license report (report only; no package changed)

Verified from the installed NuGet `.nuspec` metadata:

| Package | License | Note / recommendation |
|---|---|---|
| MediatR 12.4.1 | Apache-2.0 | v13+ moved to a commercial licence — pin at 12.x; do not upgrade without owner approval |
| AutoMapper | not referenced | not present in the solution |
| FluentAssertions 6.12.2 | Apache-2.0 | v8+ is commercial — pin at 6.x; do not upgrade without approval |
| FluentValidation 11.11.0 | Apache-2.0 | fine |
| Npgsql.EntityFrameworkCore.PostgreSQL 10.0.0 | PostgreSQL licence | fine |
| Microsoft.* (EF Core, ASP.NET, OpenApi, Test.Sdk, Mvc.Testing) | MIT | fine |
| Serilog.AspNetCore 9.0.0 (+ sinks/enrichers 3.x/6.x) | Apache-2.0 | fine |
| DotNetEnv 3.2.0 | MIT (LICENSE file) | fine |
| Scalar.AspNetCore 2.16.7 | MIT | fine |
| xunit 2.9.2 | Apache-2.0 | fine |
| NSubstitute 5.3.0 | BSD-3-Clause | fine |
| GitHubActionsTestLogger 3.0.6 | MIT | fine |

No commercial or copyleft dependency was added in S9.

## 4. Decisions and defaults applied

- PA-22 **CLOSED**: `POST /api/v1/admin/quotations/{id}/assign`, permission `admin.quotations.manage`; admin without 2FA cannot get a privileged session (login gives a setup-only session); assignment writes `QuotationAssigned` audit with actor/time; duplicate assignment answers 200 with the same detail and one recipient row; refused for Converted/Cancelled/Expired (409) and when past `ExpiresAt` by database time (409 `QUOTATION_EXPIRED`).
- **PA-23** (offer detail read that marks `Submitted → Viewed`): OPEN. Options: (A) add `GET /quotation-offers/:id` that marks viewed; (B) keep it open and let `POST /quotations/:id/compare` mark viewed. **Recommended default: B** — compare already marks viewed idempotently; no unapproved route. Impact: a customer reading a single offer without compare stays `Submitted` until compare; no state change blocks acceptance.
- **PA-24** (explicit withdraw route): OPEN. Options: (A) add `POST /vendor/quotation-offers/:id/withdraw`; (B) keep the contract-sanctioned `PATCH { withdraw: true }`. **Recommended default: B** — the flag is idempotent and tested. Impact: vendors use PATCH; no unapproved route.
- **Clock**: "expired" is decided by the database clock (`SELECT now()` in the same transaction, `IQuotationStore.GetTransactionNowAsync`) for accept, expiry worker and admin assignment. Application clock is used only for non-decision timestamps (creation windows, PDF token TTL, audit writes in other flows). Tests: slow-clock accept refused, fast-clock sweep does not expire; mutations N1/N2 detected.
- **Variant inheritance**: an offer line that omits `productVariantId` inherits the variant of the request item it prices; accepting such a line reserves that stock. Explicit variant on the line still validated.
- **Cancel audit**: `data` is serialized JSON (`{ "reason": ... }`); a raw string broke the `jsonb` column in PostgreSQL (found by DB test; fixed).
- Money: numeric(18,2), EGP, line rounding AwayFromZero; no tax or commission rate invented (OD-01/02 open; offer tax zero). Payments COD/BankTransfer only; accept creates `PendingPayment` order + payment group (no payment row). Storage closed (OD-25): nothing stored. Offer versions immutable once sent; accept carries `offerVersion`. Rate-limit buckets from config (`quotation-create`, `quotation-offer-write`, `quotation-accept`, `quotation-pdf`). Reference tables only, no seed in migration. RLS on all 8 new tables in the same migration.

## 5. Open decisions that gate the next phase

- OD-01 commission rate, OD-02 tax rate, OD-04 invoice content/tax presentation, OD-25 storage — all still OPEN; S10 must not invent rates or store files. PA-23/PA-24 stay open as above. No decision blocks starting S10.

## 6. Verified repository state

Environment: disposable PostgreSQL 16.4 at `127.0.0.1:55438` (data `C:/Users/ehaby/AppData/Local/Temp/s9c-pg-data`), database `postgres` for tests, `s9smoke` for the real-API smoke. No `.env` opened (TestHost sets env vars itself; the API process was started with explicit env vars). No real Supabase contact.

Commands and raw results (`apps/api`):

- `dotnet build SouqSmart.slnx -c Release` → `0 Warning(s)`, `0 Error(s)`, `Build succeeded.`
- `SOUQSMART_TEST_DATABASE='Host=127.0.0.1;Port=55438;Database=postgres;Username=postgres' dotnet test SouqSmart.slnx -c Release --no-build` (full suite, includes 104 database tests):
  - run 1: `Passed! - Failed: 0, Passed: 451, Skipped: 0, Total: 451`
  - run 2: `Passed! - Failed: 0, Passed: 451, Skipped: 0, Total: 451`
  - five consecutive runs (runs 1-4 default, run 5 with `DOTNET_PROCESSOR_COUNT=1`):
  - run 1 (processor_count=default) exit=0 Passed!  - Failed:     0, Passed:   451, Skipped:     0, Total:   451, Duration: 36 s - SouqSmart.Tests.dll (net10.0)
  - run 2 (processor_count=default) exit=0 Passed!  - Failed:     0, Passed:   451, Skipped:     0, Total:   451, Duration: 41 s - SouqSmart.Tests.dll (net10.0)
  - run 3 (processor_count=default) exit=0 Passed!  - Failed:     0, Passed:   451, Skipped:     0, Total:   451, Duration: 36 s - SouqSmart.Tests.dll (net10.0)
  - run 4 (processor_count=default) exit=0 Passed!  - Failed:     0, Passed:   451, Skipped:     0, Total:   451, Duration: 38 s - SouqSmart.Tests.dll (net10.0)
  - run 5 (processor_count=1) exit=0 Passed!  - Failed:     0, Passed:   451, Skipped:     0, Total:   451, Duration: 2 m 19 s - SouqSmart.Tests.dll (net10.0)
- `dotnet ef migrations has-pending-model-changes --project src/Infrastructure/SouqSmart.Infrastructure --startup-project src/Infrastructure/SouqSmart.Infrastructure` → `No changes have been made to the model since the last migration.`
- Migrations folder: 12 migrations (13 `.cs` incl. `SouqSmartDbContextModelSnapshot.cs`). Route guard 125, table guard 66. Git: clean except untracked `Souq-Smart-S5-Continuation-Handoff.md`.
- Soak: S9 concurrency + expiry tests (`FullyQualifiedName~SouqSmart.Tests.S9.Database`, 17 tests) run in a loop of 105 iterations on disposable PostgreSQL, per-run TRX in temp, output captured: 105 of 105 iterations passed (17/17 S9 database tests each, 0 failed runs); per-run TRX and PostgreSQL log captured in temp; no test changes were needed during the soak. Five consecutive full-suite runs:
- S9 focused: `Passed! - Failed: 0, Passed: 23, Skipped: 0, Total: 23` (17 database + 6 HTTP).
- CI exact-count gate values (`.github/workflows/api.yml` + `tests/SouqSmart.Tests/database-test-baseline.txt`): baseline **104**; `total == 104`, `executed == 104`, `failed == 0`, `database-classes == total`. GitHub Actions was NOT run and is not claimed.

### Mutation proofs (protection disabled → named test FAILED → restored → passes)

| # | Protection | Exact way disabled | Failing test |
|---|---|---|---|
| M1 | Idempotent accept replay returns stored result | replay return replaced with a fixed wrong body (`OrderId = Guid.Empty`, note `mutated-replay`) | `Proof1_twenty_concurrent_accepts_with_one_key_make_one_order_and_replay_it` |
| M2 | One accepted offer per request (database backstop) | `ux_quotation_offers_one_accepted` made non-unique in the migration/test DB | `Proof2_the_partial_unique_index_is_the_final_guard_for_one_accepted_offer` |
| M3 | Stale offer version refused | `offer.Version != request.OfferVersion` check removed in `AcceptOfferHandler` | `Proof3_a_stale_version_is_refused_and_the_accepted_latest_version_is_the_snapshot` |
| M4 | Accept vs expiry (state machine + lock) | expiry condition removed from accept / clamped row status | `Proof4_accept_versus_expiry_has_one_winner_and_the_state_machine_holds` (now covered by the clock proofs: app-clock mutation below) |
| M5 | All-or-nothing rollback on stock failure | transaction commit made immediate in `QuotationStore.BeginAsync` | `Proof5_accept_when_stock_fails_creates_nothing_leaks_no_reservation_and_leaves_the_request_open` |
| M6a | Revision supersede condition | status predicate removed from `TrySupersedeForRevisionAsync` | `Proof6_the_supersede_condition_has_exactly_one_winner_without_the_request_lock` |
| M6b | Duplicate vendor assignment | `ux_quotation_recipients_request_company` removed | `Proof6_duplicate_vendor_assignment_is_unique_per_request_and_company` |
| M7 | Deadlock-free reservation order | `OrderBy StockOfferId` removed from `OrderPlacement.ReserveAsync` | `Proof7_two_accepts_with_opposite_item_order_never_deadlock` |
| N1 | Accept uses database clock | `var now = await store.GetTransactionNowAsync(...)` → `DateTimeOffset.UtcNow.AddMonths(-1)` in `QuotationAccept.cs` | `Proof4_a_slow_application_clock_cannot_accept_a_request_that_is_expired_by_database_time` FAILED → restored PASS |
| N2 | Expiry worker uses database clock | all `await store.GetTransactionNowAsync(...)` → `DateTimeOffset.UtcNow.AddDays(30)` in `QuotationExpiry.cs` | `Proof4_a_fast_application_clock_cannot_expire_a_request_or_offer_that_is_still_valid_by_database_time` FAILED → restored PASS |
| N3 | PA-22 refuses expired request | `if (now >= row.ExpiresAt) throw QuotationExpired` removed in `QuotationAssignment.cs` | `Proof_e_admin_assignment_is_idempotent_records_the_actor_and_refuses_closed_expired_and_accepted_requests` FAILED → restored PASS |
| N4 | No repricing from catalog at accept | variant line `item.UnitPrice` → `catalog.ActiveOffer.Price` in `QuotationAccept.cs` | `Proof_a_the_order_keeps_the_accepted_quoted_prices_when_catalog_and_offer_rows_change_later` FAILED → restored PASS |
| N5 | Offer line variant inheritance | pre-fix code (line kept `input.ProductVariantId` without fallback); new test written first | `Proof_an_offer_line_without_a_variant_inherits_the_request_item_variant_and_reserves_stock` FAILED before fix → PASS after |
| N6 | Cancel audit data JSON | pre-fix code wrote raw reason string into jsonb; new test written first | `Proof_e_...` FAILED (22P02 invalid json) before fix → PASS after |

Earlier M1–M7 were proven in the implementation session (see `phase-6-s9-progress.md`); N1–N4 were re-run in the closure session with a temporary Node script outside the repo, every file restored, restore build exit 0, tests green. N5/N6 are natural pre-fix failures of tests written first.

### Real-API smoke (disposable PostgreSQL, API on 127.0.0.1:4019, DB `s9smoke`, scripted with Node fetch; redacted)

Seeding: reference data + approved companies + product/variant/offer/inventory + admin role/2FA/session by SQL; accounts registered and email-verified through the API (dev code delivery log, operator opt-in). Output (all checks passed):

```
health 200
registered: customer, other customer, vendor A, vendor B, admin (verify-email sessions)
seeded admin session is accepted · vendor A/B switch to vendor mode
seeded: admin (role+2FA+session), approved companies A/B, product/variant/offer/inventory (catalog price 25, stock 5)
create quotation 201 Draft · submit to A · admin assigns B → Open, recipientCount 2
vendor A offer 201 (120) · vendor B offer 201 (100), ETag
vendor A view: no B offer id, no B price, no B name, no street/email/phone; list totalCount 1
vendor B revise v1 → v2 (90) 200, new offer id
customer compare 200 (2 offers)
accept stale version 1 → 409 OFFER_NOT_LATEST
accept version 2 → 201 PendingPayment grandTotal 90
SQL: 1 order · grand_total 90.00 · order_items unit_price 90.00 (quoted, not catalog 25)
offer statuses: Superseded:1, Superseded:1, Accepted:2 (vendor A's offer rejected) · request Converted
stock reserved: inventory_reservations row quantity 1 for the variant line
replay same Idempotency-Key → 201 identical body, still 1 order
second accept other key → 409
PDF link 200 · signed URL 200 application/pdf %PDF-1.4 "NOT A TAX INVOICE" "Total: 90.00 EGP"
PDF has no other vendor, contact details, commission or VAT figures
tampered token 401 · other customer link 404 · other vendor link 404 · expired token 401
other customer GET quotation 404 · other customer GET offers 404
vendor on another customer's row 404 · customer on vendor route 403
create bucket (burst 2, 1/min): 1 create 201 then 429 with Retry-After
API log: no street address, no PDF token, no PDF content
SMOKE PASS
```

Divergences/notes: losing offers are `Superseded` (the state machine's "rejected" status); the expiry worker was disabled for the smoke (it is proven at PostgreSQL level with the real DI worker); admin 2FA was a seeded Admin session with 2FA enabled fields; the dev-only verification-code log prints the email + code when `Auth:LogVerificationCodes=true` (never in Production, enforced at startup).

### Soak and flakiness

105 of 105 iterations passed (17/17 S9 database tests each, 0 failed runs); per-run TRX and PostgreSQL log captured in temp; no test changes were needed during the soak. Five consecutive full-suite runs:
  - run 1 (processor_count=default) exit=0 Passed!  - Failed:     0, Passed:   451, Skipped:     0, Total:   451, Duration: 36 s - SouqSmart.Tests.dll (net10.0)
  - run 2 (processor_count=default) exit=0 Passed!  - Failed:     0, Passed:   451, Skipped:     0, Total:   451, Duration: 41 s - SouqSmart.Tests.dll (net10.0)
  - run 3 (processor_count=default) exit=0 Passed!  - Failed:     0, Passed:   451, Skipped:     0, Total:   451, Duration: 36 s - SouqSmart.Tests.dll (net10.0)
  - run 4 (processor_count=default) exit=0 Passed!  - Failed:     0, Passed:   451, Skipped:     0, Total:   451, Duration: 38 s - SouqSmart.Tests.dll (net10.0)
  - run 5 (processor_count=1) exit=0 Passed!  - Failed:     0, Passed:   451, Skipped:     0, Total:   451, Duration: 2 m 19 s - SouqSmart.Tests.dll (net10.0)

No sleeps in tests; races use `Barrier`; assertions are invariants (one order, one accepted offer, never both accept and expiry).

### Authorization sweep over all 125 routes

Composition: 96 pre-S8 served routes = sweep table in `docs/handoff/phase-6-s8-progress.md` Part 1b (no holes; file `tests/SouqSmart.Tests/Authorization/AuthorizationSweepTests.cs`); 12 S8 routes = `S8RouteAccessTests`; 17 S9 routes = `S9RouteAccessTests` (15 protected routes × 401, wrong role 403 matrix, foreign customer 404, unassigned vendor 404, cross-vendor 404, scoped vendor offers JSON, admin no-2FA 403 / with 2FA 200, rate-limit buckets 429) plus `S9QuotationFlowHttpTests` privacy and `S9RateLimitTests`.

| Route group (served count) | Sweep evidence |
|---|---|
| auth (13), account (8), notifications (2), files (3) | S1/S2 suites + S8 sweep table rows (`AuthorizationTests`, `TwoFactorEnrollmentTests`, `RecoveryCodeTests`, `AccountTestSupport` cases) |
| companies (3), admin/companies (5), vendor/profile (2), vendor/documents (1), vendor/application (2) | S2 suites + S8 sweep table |
| products (6), categories (2), brands (2), search (1), compatibility (1) | S3 suites (anonymous/role checks in catalog tests) + S8 sweep table |
| vendor/products (6), vendor/offers (3), vendor/inventory (2), vendor/selling-status (1), vendor/brand-requests (1), vendor/category-requests (1), admin/products (3), admin/brand-requests (3), admin/category-requests (3) | S4/S5 suites (`AdminProductTests`, `VendorWriteResponseTests`, `BrandCategoryRequestTests`) + S8 sweep table |
| cart (7), wishlist (3) | S6 suites + `AuthorizationSweepTests` (foreign cart line 404, guest cart 404) |
| checkout (3), orders (5), vendor/orders (3), shipping (1), shipments (1) | S7 suites + `AuthorizationSweepTests` (foreign shipment, cross-owner) + S9 sweep |
| payments (4), webhooks (1), vendor/settlements (1), vendor/transactions (1), admin/payments (2), admin/settlements (2) | S8 `S8RouteAccessTests` + S8 handoff §6 |
| quotations (9), quotation-offers (1), vendor/quotation-requests (2), vendor/quotation-offers (2), property-types (1), room-types (1), admin/quotations (1) = 17 | `S9RouteAccessTests` matrix, `S9QuotationFlowHttpTests` (privacy, PDF re-check), `S9RateLimitTests` |

Counts: 96 + 12 + 17 = 125. Holes found and fixed: (1) `CreateQuotationOfferHandler` validated the body before the permission check (customer got 400 instead of 403) — permission check moved first; (2) test assumption that vendor→customer routes is 403 was wrong (`VendorPermissions` includes customer permissions; routes are scoped to the caller's own rows: 200 own list, 404 on another customer's row); (3) PA-22 assignment did not refuse a request past `ExpiresAt` whose status was still Open — fixed with database time and a test; (4) cancel with a reason wrote invalid JSON into `audit_logs.data` (jsonb) — fixed with serialized JSON.

### COVERAGE

- **Routes**: 125 served routes of the 150-row endpoint registry (`docs/api/endpoint-registry.md`, 150 rows counted mechanically) = **83%**. The served route table is the 125-entry `ExpectedRoutes` guard in `SchemaAndRoutesTests`.
- Matching against the registry: 110 of 150 registry rows match a served route by method and path shape; 40 registry rows are not served; 15 served routes are accepted proposals/renamed routes outside the registry shape (e.g. `auth/2fa/setup`, `auth/recover-2fa`, `quotation-offers/{id}/pdf`, `admin/quotations/{id}/assign`, `cart/coupon`). Proposed additions accepted so far: PA-03, PA-15…PA-20, PA-22, PA-25…PA-29, PA-36…PA-41, PA-55…PA-57 (per slice plan line 441).
- Not served (40 registry rows) grouped by the real slice names:
  - **S10 Installation & consultation (8)**: `GET/POST /installations`, `GET /installations/{id}`, `POST /installations/{id}/reschedule`, `POST /installations/{id}/confirm`, `GET/POST /consultations`, `GET /consultations/{id}`.
  - **S11 After-sales, reviews & support (14)**: `GET /products/{id}/reviews`, `GET /companies/{id}/reviews`, `POST /returns`, `GET /returns/{id}`, `GET /warranties`, `POST /reviews`, `PATCH /reviews/{id}`, `GET/POST /support/tickets`, `GET /support/tickets/{id}`, `GET/POST /conversations`, `GET/POST /conversations/{id}/messages`.
  - **S12 Marketing, subscriptions & content (10)**: `GET /promotions`, `GET /subscription-plans`, `GET/POST /vendor/promotions`, `PATCH /vendor/promotions/{id}`, `GET/POST /vendor/subscription`, `GET/POST /vendor/campaigns`, `PATCH /vendor/campaigns/{id}`.
  - **S13 Admin oversight (8)**: `GET /admin/dashboard`, `GET /admin/users`, `PATCH /admin/users/{id}/status`, `GET /admin/orders`, `GET /admin/quotations`, `GET /admin/returns`, `GET /admin/reports`, `GET /admin/audit-logs`.
- **Entities**: 66 tables shipped of the 74 spec entities = **89%**. Slice plan lists S10 = 4 entities (`ServiceProvider`, `InstallationRequest`, `InstallationAppointment`, `ConsultationRequest`), S11 = 7 (`ReturnRequest`, `ReturnItem`, `Warranty`, `Review`, `SupportTicket`, `Conversation`, `Message`), S12 = 5, S13 = 0; the planned remainder exceeds 74 because the 66 shipped tables include accepted proposal tables (for example `property_types`, `room_types`). Proposed additions for next slices: PA-30…PA-35 (S10, blocking), PA-42…PA-50 (S11).

## 7. Constraints and guardrails for the next agent

- Do not touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`; never open `.env`; never contact or migrate real Supabase; `Souq-Smart-S5-Continuation-Handoff.md` stays untracked; no rename/push/merge/history rewrite; never claim CI passed (owner confirms GitHub Actions).
- Keep the shared `OrderPlacement` path for any order conversion; keep database-clock expiry decisions; keep RLS in the same migration; no invented tax/commission/storage policy; no commercial/copyleft dependency; PDF stays hand-written and never an invoice.
- Quality gate for every commit: Release build 0 warnings / 0 errors; relevant tests pass; database-test-baseline updated in the same commit only after a real PostgreSQL run; CI exact-count gate follows the baseline.

## 8. Explicitly not done / divergences

- NOT VERIFIED: GitHub Actions (owner confirms; never claimed). Nothing applied to Supabase.
- Contract divergences kept: required `offerVersion` on accept; optional `productVariantId` (now inherited when omitted) and `warrantyMonths` on offer lines; no `brand` column (matrix cell null); vendor list filter `cityId`; extra response fields (`recipientCount`, `description`, `preferredStartDate`, `budgetRange`, `preferredContact`); `MoneyInput` must be EGP; `validUntil` future and ≤ request expiry + 7-day grace; create offer updates Draft or creates n+1 and returns ETag; `PATCH { withdraw: true }` wins and is idempotent; stale `If-Match` → 409 `CONCURRENCY_CONFLICT`; unassigned vendor → 404; draft PDF → 409 `ILLEGAL_STATE_TRANSITION`; missing PDF secret → 503 `STORAGE_NOT_CONFIGURED`; best-value coverage ≥ 90%; submit opens synchronously; no vendor notifications written; reference-data DTO shapes; submit on Converted request answers 409 `QUOTATION_EXPIRED` (state machine blocks reopening; code is the existing request-terminal code).
- Debt: rate limits verified locally/tests/smoke only; Supabase pre-apply checklist (RLS bypass role, `search_path`, backup, rollback) is operator-run; OD-25 storage closed; no payment provider; OD-01/02/04 open; refunds entity-only; settlements Draft; `shipments.status` lacks a check constraint; PA-23/PA-24 open; no dev-only seeder exists in the repository (smoke seeded by SQL; closure item (d) verified absent); `brand` not stored; vendor notifications not written; PDF English/ASCII only.
- S7/S8 closure items: (a) extended HTTP smoke recorded in both handoffs; (b) sweep table recorded (96 routes in S8 progress Part 1b; 12 S8 routes in `S8RouteAccessTests`; S9 adds 17 above); (c) S8 mutation proofs recorded (2 protections); (d) dev seeder review: no seeder exists — verified absent, nothing to review.

## 9. Next phase — first actions

Ready-to-use S10 prompt: "Start S10 (Installation & consultation) on the current branch (`backend-implementation`; do not rename, push, merge or rewrite history). Do not redo S1..S9. Never touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`, never open `.env`, never contact real Supabase. Gate: read `docs/handoff/phase-6-s9-implementation.md` and confirm its checks; run the full suite on a fresh disposable PostgreSQL 16.4 (expected 451 tests, 104 database). Authority: `docs/backend/04-implementation-slices.md` §S10 (8 routes in the slice plan plus accepted PA-30…PA-35 admin/provider queue, 4 entities: ServiceProvider, InstallationRequest, InstallationAppointment, ConsultationRequest, one migration `InstallationAndConsultation`), its contract and domain docs. Follow the existing rules: RLS in the same migration, config-driven rate limits, real-DI workers with a controllable database clock (use `SELECT now()` in the transaction for expiry/decision time), mandatory PostgreSQL proofs with barrier tests and a mutation proof for every protection, HTTP access tests for every route, authorization sweep extension, CI exact-count gate (baseline file exact match), documented contract divergences, no invented policy (OD-01/02/04/25 untouched), redacted real-API smoke, 10-section handoff + README row, stop with at most 5 blocking questions."

## 10. Handoff acceptance checklist

- [x] Build 0 warnings / 0 errors; full suite 451/451 twice; 104 database tests; no model drift; git clean except untracked handoff copy.
- [x] Mandatory proofs + mutation table (M1–M7, N1–N4 re-run; N5/N6 pre-fix failures) recorded.
- [x] Real-API smoke on disposable PostgreSQL, redacted, with one defect found and fixed first by a failing test.
- [x] Specific risk checks (a)–(f) answered with tests or code evidence.
- [x] Soak loop + five consecutive full-suite runs recorded.
- [x] PDF library/license, dependency license report, sweep table (125 routes), CI exact-count values, PA-23/PA-24 restated, COVERAGE against endpoint registry and route guard.
- [x] Progress log updated after every commit; S8/S7 closure items checked.
- [x] S9 set to COMPLETE; S10 not started.

### Blocking questions (≤ 5; each with recommended answer)

1. **Smoke DB seeding**: the repository has no dev-only seeder; the S9 smoke seeded reference data, approved companies, catalog rows and the admin session with SQL outside the repo. Recommended: accept SQL seeding for smoke; add a dev-only seeder project later only if the owner wants a repeatable script (it must refuse non-local databases and stay out of publish output).
2. **PA-23 / PA-24**: keep both deferred as recommended (compare marks viewed; `PATCH { withdraw: true }` is the withdraw)? Recommended: keep deferred; no S10 dependency.
3. **Rate-limit values**: keep the current config defaults (create 10/min burst 20, offer-write 30/min burst 60, accept 10/min burst 20, pdf 60/min burst 120) until real traffic data exists? Recommended: keep; they are config-driven and verified by 429 tests.
4. **Vendor notifications**: no `Notification` rows are written for quotation events yet. Recommended: add with the notification subscriber slice; not blocking S10.
5. **License pins**: keep MediatR 12.x and FluentAssertions 6.x pinned (both permissive at these versions, newer majors commercial)? Recommended: pin; revisit only with owner approval.
