# Phase 6.9 — S9 Quotations progress

Task: implement S9 (Quotations) on branch `backend-implementation`. No rename, no push, no merge, no
history rewrite. Never touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`; never open
or print a `.env` file; never contact Supabase. `Souq-Smart-S5-Continuation-Handoff.md` stays untracked.

## Step 0 — orientation and gate (DONE)

- Read: AGENTS.md rules, `docs/handoff/README.md`, S8 handoff, S7 hardening handoff, CI first-run
  handoff, `docs/backend/04-implementation-slices.md` §S9 (authority: 16 routes, 8 tables, one
  migration `Quotations`), `contracts/quotations.md`, `01-domain-model-quotations.md`,
  `01-status-machines.md` §6–§7, `01-invariants-and-concurrency.md` (INV-50…INV-55, RACE-06/07),
  `architecture/03-transactions-and-concurrency.md`, `open-decisions.md`, acceptance matrix.
- Gate: S7 handoff (`phase-6-s7-hardening.md`) = COMPLETE with extended HTTP smoke + 11 mutation
  proofs; S8 handoff (`phase-6-s8-implementation.md`) = COMPLETE with HTTP smoke + mutation table for
  both S8 protections; the authorization sweep over all 96 routes is recorded in
  `phase-6-s8-progress.md` Part 1b and lives in `Authorization/AuthorizationSweepTests.cs`.
  **Gate passed.**
- Baseline on this session, fresh disposable PostgreSQL 16.4 on `127.0.0.1:55437` (data dir
  `C:/Users/ehaby/AppData/Local/Temp/s9pg-data`):
  - `dotnet build SouqSmart.slnx -c Release`: 0 warnings, 0 errors.
  - Full suite with `SOUQSMART_TEST_DATABASE`: **Passed! 428/428**, 0 failed (32 s).
  - Migrations in the folder: **11** (23 `.cs` files = 11 migration + designer pairs + snapshot).
  - Tables **58**, routes **108**, database-test baseline **87**.
  - Checked against `phase-6-s8-implementation.md`; no drift.

## Decisions (recorded)

| ID | Decision | State |
|---|---|---|
| PA-22 | Admin assigns vendors to a quotation to open it: `POST /api/v1/admin/quotations/{id}/assign`, permission `admin.quotations.manage` (Admin/SuperAdmin only, 2FA enforced by the existing policy) | **CLOSED — accepted** |
| PA-23 | `GET /quotation-offers/:id` (read one offer and mark `Submitted → Viewed`). Options: (A) add the route now; (B) keep it open and let `POST /quotations/:id/compare` perform the idempotent `Submitted → Viewed` transition (A-4 already accepted). **Recommended default: B** — compare already covers the customer's viewing and `GET` stays side-effect-free | **OPEN — implemented as B: no route, compare marks Viewed** |
| PA-24 | `POST /vendor/quotation-offers/:id/withdraw` explicit route. Options: (A) add the route now; (B) keep it open and support `withdraw: true` on `PATCH /vendor/quotation-offers/:id` as the contract allows. **Recommended default: B** — the contract already sanctions the flag and no unapproved route is added | **OPEN — implemented as B: `PATCH ... { withdraw: true }`** |
| Money | numeric(18,2), EGP, line rounding AwayFromZero; no commission/tax rate invented (OD-01/02 open); offer `TaxTotal = 0` | CLOSED |
| Payments | COD / BankTransfer only; accept creates `PendingPayment` order + `PaymentGroup` (no `Payment` row, no method chosen); payment is `POST /payments` | CLOSED |
| Storage/PDF | Nothing stored (OD-25 stays closed). PDF generated on demand (hand-written minimal PDF, no dependency), served by a short-lived HMAC-signed token (secret from `Quotations:Pdf:Secret`; constant-time compare), ownership/assignment re-checked on every request; never an invoice (no tax figures) | CLOSED |
| Versions | Sent offer versions immutable; a revision inserts version n+1 and supersedes the old row. `PATCH` requires `If-Match` (ETag `"v{version}"`); missing → 428, stale → 412. Accept carries `offerVersion` (the version the customer saw): mismatch/superseded → 409 `OFFER_NOT_LATEST` | CLOSED |
| Conversion | Accept = ONE transaction: accept, order, snapshots from quoted prices, stock reservation, other offers superseded, idempotency record. Uses the shared `OrderPlacement` extracted from Checkout (S7 behaviour unchanged) | CLOSED |
| Privacy | Vendor sees assigned requests only; area (governorate, city) only, never street/phone/email before acceptance; vendor never sees another vendor's offers/prices/counts/versions | CLOSED |
| Expiry | Requests: `Submitted/Open/OffersReceived → Expired` past `ExpiresAt`; offers: `Submitted/Viewed → Expired` past `ValidUntil`. Worker through real DI with controllable clock; one transaction per row, one bad row does not stop the batch, idempotent, crash-safe, log backoff | CLOSED |
| Reference data | `property_types` / `room_types` are tables only; no seed in the migration; tests/SQL seed rows; no invented values | CLOSED |
| RLS | All 8 new tables enable RLS in the same migration (`quotation_requests` also altered for the circular FK in the same migration) | CLOSED |
| Rate limits | `quotation-create`, `quotation-offer-write`, `quotation-accept`, `quotation-pdf` from `RateLimits:*` configuration | CLOSED |

### PA-23 and PA-24 (for the owner)

- **PA-23 — `GET /quotation-offers/:id`.** Today `Submitted → Viewed` happens only through
  `POST /quotations/:id/compare` (idempotent; A-4). Option A adds a route so the customer's single
  offer read marks it viewed. Option B (recommended) adds no route; compare is the explicit read
  that marks viewed and `GET` never mutates.
- **PA-24 — `POST /vendor/quotation-offers/:id/withdraw`.** Withdraw is currently a `withdraw: true`
  flag on `PATCH /vendor/quotation-offers/:id` (contract-sanctioned). Option A adds the explicit
  route; Option B (recommended) keeps the flag and adds no unapproved route.

## Contract extensions (recorded, to go in the implementation handoff)

1. `AcceptOfferRequest` gains a required `offerVersion` (the version the customer saw). Without it an
   accept cannot prove which prices the customer saw; a mismatch answers 409 `OFFER_NOT_LATEST`.
2. `CreateQuotationOfferRequest` / `PATCH` may carry `productVariantId` per item (optional). When
   omitted the item inherits the quotation item's variant; when neither has a variant the line is a
   description-only service line (no stock reservation).
3. Offers store the contract fields `shipping_total`, `delivery_days`, `installation_included`
   (`notesAr/notesEn` map to the domain `TermsAr/TermsEn`). Requests store the optional contract
   fields `budget_min`, `budget_max`, `preferred_contact_phone`, `preferred_contact_email`
   (customer-only; never returned to a vendor).
4. `order_items.seller_offer_id`, `product_id`, `product_variant_id` become nullable so a
   description-only quotation line can be part of the order snapshot without inventing a catalog
   row. S7 behaviour is unchanged (checkout always supplies all three).
5. Draft offers have no PDF (`409 ILLEGAL_STATE_TRANSITION`); no watermarked internal draft PDF
   until the wording is approved (`TBD`).
6. PDF is a small hand-written PDF document (no third-party library, no license question), English
   text only; Arabic shaping is not implemented (no font embedding). Never an invoice, no tax rows.
7. `GET /quotation-offers/:id/pdf` returns `{ url, expiresAt, fileName, sizeBytes }` for a session
   caller; the same route with `?token=...` streams `application/pdf` (the signed short-lived URL,
   ≤ 300 s, HMAC-SHA256 over the offer id + expiry, constant-time compare, ownership/assignment
   re-checked on each request). Keeps the 16-route surface.
8. Unassigned vendor on a vendor quotation route answers `404 NOT_FOUND` (INV-50 / INV-07), not
   `403 NOT_ASSIGNED_TO_REQUEST`.
9. `GET /property-types` / `GET /room-types` return `code = slug`, `iconUrl = null`,
   `defaultCategories = []` (no room-type→category default table in the domain model).
10. Recipient rows have no `Closed` state in the domain model (only Invited, Viewed, Declined,
    OfferSubmitted), so cancel/accept do not transition recipients to a non-existent state.

## Targets (mechanical)

- Routes: 108 → **125** (16 S9 + PA-22).
- Tables: 58 → **66** (8 new: `property_types`, `room_types`, `quotation_requests`,
  `quotation_rooms`, `quotation_items`, `quotation_recipients`, `quotation_offers`,
  `quotation_offer_items`).
- Migrations: 11 → **12** (`Quotations`, one migration, with RLS and the sequence
  `quotation_numbers`).
- Database tests: 87 → TBD (updated in `database-test-baseline.txt` in the same commit as the
  tests).

## Exact-path plan

### Commit 1 — domain, persistence, migration, schema guard
- CREATE `apps/api/src/Core/SouqSmart.Domain/Enums/QuotationEnums.cs`
- CREATE `apps/api/src/Core/SouqSmart.Domain/Entities/Quotations.cs`
- MODIFY `apps/api/src/Core/SouqSmart.Domain/Entities/Orders.cs` (nullable order-item catalog links)
- MODIFY `apps/api/src/Core/SouqSmart.Domain/Localization/ErrorCodes.cs` and `ErrorMessages.cs`
- MODIFY `apps/api/src/Core/SouqSmart.Domain/Security/Permissions.cs`
- CREATE `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Configurations/QuotationConfigurations.cs`
- MODIFY `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Configurations/OrdersConfigurations.cs`
- MODIFY `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/SouqSmartDbContext.cs`
- MODIFY `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/UniqueViolationMapper.cs`
- CREATE `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Migrations/<ts>_Quotations.cs` (+ `.Designer.cs`, MODIFY snapshot)
- MODIFY `apps/api/tests/SouqSmart.Tests/S1/SchemaAndRoutesTests.cs` (tables 66)

### Commit 2 — shared order placement + quotation store + requests, assignment, offers
- CREATE `apps/api/src/Core/SouqSmart.Application/Common/Abstractions/IQuotationStore.cs`
- CREATE `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Stores/QuotationStore.cs`
- MODIFY `apps/api/src/Infrastructure/SouqSmart.Infrastructure/DependencyInjection.cs`
- CREATE `apps/api/src/Core/SouqSmart.Application/Features/Orders/OrderPlacement.cs` and MODIFY `Checkout.cs` to use it
- CREATE `apps/api/src/Core/SouqSmart.Application/Features/Quotations/QuotationDtos.cs`
- CREATE `apps/api/src/Core/SouqSmart.Application/Features/Quotations/QuotationRequests.cs`
- CREATE `apps/api/src/Core/SouqSmart.Application/Features/Quotations/QuotationAssignment.cs`
- CREATE `apps/api/src/Core/SouqSmart.Application/Features/Quotations/QuotationOffers.cs`
- CREATE `apps/api/src/Presentation/SouqSmart.API/Controllers/{QuotationsController,VendorQuotationsController,QuotationOffersController,AdminQuotationsController}.cs`
- MODIFY `apps/api/src/Presentation/SouqSmart.API/Security/RateLimiting/{AuthRateLimiting,PublicRateLimiting}.cs` + `appsettings.json`
- MODIFY tests/guards (`S1/SchemaAndRoutesTests.cs`, new S9 tests + in-memory store)

### Commit 3 — accept + order conversion + PDF + expiry worker
- CREATE `apps/api/src/Core/SouqSmart.Application/Features/Quotations/QuotationAccept.cs`
- CREATE `apps/api/src/Core/SouqSmart.Application/Features/Quotations/QuotationPdf.cs`
- CREATE `apps/api/src/Core/SouqSmart.Application/Features/Quotations/QuotationExpiry.cs`
- CREATE `apps/api/src/Presentation/SouqSmart.API/HostedServices/QuotationExpiryService.cs`
- MODIFY `apps/api/src/Presentation/SouqSmart.API/Extensions/Extensions.cs` (worker registration) + `appsettings.json`
- MODIFY controller/route surfaces

### Commit 4 — mandatory PostgreSQL proofs + mutation table
- CREATE `apps/api/tests/SouqSmart.Tests/S9/Database/QuotationConcurrencyTests.cs`
- MODIFY `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt`

### Commit 5 — HTTP access, privacy, rate limit, PDF, expiry and response-equality tests + sweep
- CREATE `apps/api/tests/SouqSmart.Tests/S9/*`
- MODIFY `apps/api/tests/SouqSmart.Tests/Authorization/AuthorizationSweepTests.cs`

### Commit 6 — smoke run, handoff docs, refresh of S8 handoff (dead `Detach` row), README row 6.11

## Commit log

| Commit | Scope | Build | Tests |
|---|---|---|---|
| Commit 1 (this one) | domain: enums, 8 entities, permissions, error codes/messages; persisted: 8 configurations, migration `20261216115345_Quotations` (8 tables, RLS, sequence `quotation_numbers`, nullable `order_items` catalog links), unique-violation map, DbContext; guards: tables 66, 3 migration-count tests 12 | 0/0 | 428/428 with disposable PostgreSQL 16.4; `has-pending-model-changes` clean |

## Resume point

Commit 2: shared `OrderPlacement` extraction + `IQuotationStore`/`QuotationStore` + request/assignment/offer handlers and controllers + rate-limit buckets (routes 108 → 125 when the accept/PDF/expiry commit lands too).

## Update after Commit 2

Actual files in Commit 2 (combined the planned commits 2 and 3 surfaces because the handlers, controllers, accept, PDF and expiry are one compiling unit):
- `OrderPlacement` split into `ReserveAsync` (holds first, in `StockOfferId` order) and `BuildAndSaveAsync` (order/vendor orders/items/group/history/coupon/confirm/save). `Checkout` calls `ReserveAsync` then its fault hook `after-reserve` then coupon/expected-total then `BuildAndSaveAsync` — this preserves the S7 failure-ordering tests exactly (verified: `CheckoutConcurrencyTests` 15/15, full suite 427/428 before the S5 guard update, then 8/8 for the guards).
- Handlers: `QuotationRequests.cs` (create/list/get/patch/submit/cancel + public property/room types), `QuotationAssignment.cs` (PA-22 admin assign), `QuotationOffers.cs` (vendor list/get/create/patch: draft edit, submit, revision = new version after conditional supersede, `withdraw: true`; customer offers list with vendor scope; compare with `Submitted → Viewed` marking and documented best-value rule ≥ 90% coverage), `QuotationAccept.cs` (accept command), `QuotationPdf.cs` (HMAC token `base64url(payload).base64url(sig)`, fixed-time compare, owner/recipient re-check per request, hand-written minimal PDF 1.4 writer, English only, not an invoice, no tax figures), `QuotationExpiry.cs` + `HostedServices/QuotationExpiryService.cs` (real DI, batch, per-row try/catch, exponential backoff, log on first and every 10th failure).
- Controllers: `QuotationsController`, `VendorQuotationsController` (`api/v1/vendor/quotation-requests*`, `api/v1/vendor/quotation-offers*`), `AdminQuotationsController` (PA-22 `POST api/v1/admin/quotations/{id}/assign`), `QuotationOffersPdfController` (single `GET api/v1/quotation-offers/{id}/pdf`: session → link, `?token=` → stream; no `[Authorize]` so the token mode works, handler checks caller), `QuotationReferenceController` (`GET api/v1/property-types`, `GET api/v1/room-types`, anonymous, `Cache-Control: public, max-age=300`).
- Store: added `ReplaceOfferItemsAsync`, `DeclineOpenOffersAsync`, `ExpireOpenOffersForRequestAsync`; `SaveChangesAsync` maps `DbUpdateConcurrencyException` → `CONCURRENCY_CONFLICT` (xmin row versions on `quotation_requests.version` and `quotation_offers.version_token`).
- Guards updated: `SchemaAndRoutesTests` 125 routes (17 new entries, prefixes added) and later-slice guard now blocks S10 prefixes (`installations`, `consultations`, vendor variants) instead of `quotations`; `S5/InternalSystemRequestTests` count 5 → 6 adding `ExpireQuotationsCommand` and renamed to `Only_the_expiry_sweeps_and_stock_commands_are_internal_requests`.
- New rate-limit buckets (config `RateLimits:QuotationCreate|QuotationOfferWrite|QuotationAccept|QuotationPdf`, policies `quotation-create|quotation-offer-write|quotation-accept|quotation-pdf`): create → create; vendor offer POST/PATCH → offer-write; accept → accept; PDF → pdf; other quotation routes → `AuthenticatedWrite`.
- Contract extensions in code (to record in final handoff): `CreateQuotationRequest.description`, `preferredStartDate`; per-item `productVariantId`; offer item `productVariantId`, `warrantyMonths` (no `brand` column — matrix cell `brand` is null); vendor list filter is `cityId` (string); `QuotationDetailDto.recipientCount`, `description`, `preferredStartDate`, `budgetRange`, `preferredContact`; `VendorQuotationDetailDto.request` is the summary plus `myOffers`, `allowedActions`; offer `validUntil` must be ≤ request `ExpiresAt` + 7-day documented grace; `Amount`/currency wire `MoneyInput` must be EGP; `PATCH /vendor/quotation-offers/{id}` with `withdraw: true` wins over content fields and is idempotent when already `Withdrawn`; `POST /vendor/quotation-offers` updates the existing draft while the latest version is `Draft` and creates version n+1 otherwise (contract text followed).
- Not yet done: S9 test files (in-memory store + HTTP + database proofs + mutation table), authorization sweep extension, CI exact-count gate update, `database-test-baseline.txt` update, license audit, smoke run, handoff docs, S8 handoff dead row fix, README row 6.11.
- Verification at Commit 2: `dotnet build -c Release` 0 warnings / 0 errors; full suite 427/428 with only the S5 guard failing, fixed and focused re-run 8/8 (`InternalSystemRequestTests` + `SchemaAndRoutesTests`); `CheckoutConcurrencyTests` 15/15 with disposable PostgreSQL.

Resume point: Commit 4 work — `S9/Database/QuotationConcurrencyTests.cs` mandatory proofs 1–7 + mutation proof table, then HTTP/security tests (Commit 5), then smoke + docs + final gate (Commit 6). No blocking questions yet.
