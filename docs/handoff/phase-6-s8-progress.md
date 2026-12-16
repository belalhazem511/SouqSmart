# Phase 6.8 — S8 progress

Task: close S7, then S8 (payments and bank transfer proof). Branch `backend-implementation`.

## Baseline (verified this session)

- Migrations: **10** (listed in `Persistence/Migrations`, excluding the snapshot). The "9 migrations"
  text in older handoffs was wrong; fixed in `README.md` and `phase-6-s7-implementation.md`.
- Build 0 warnings / 0 errors. Full suite **408/408** (80 database). Routes 96, tables 54.
- Fresh disposable PostgreSQL 16.4 cluster on 127.0.0.1:55434: 10 migrations applied cleanly.
- `has-pending-model-changes` clean.

## PART 1 — S7 close-out

| Item | Status |
|---|---|
| Extended HTTP smoke (real API) | **DONE 2026-12-13** — real API + disposable PostgreSQL, redacted output in `phase-6-s7-hardening.md` §6. Found no product defect (one bad seeded shipment status, corrected). |
| Paused / non-approved company on vendor order routes | DONE. New guard in `UpdateVendorOrderStatusHandler` (`SELLING_PAUSED` / `COMPANY_NOT_ACTIVE`), two HTTP tests. |
| Cross-owner coverage for all 12 S7 routes | DONE for 1–12 except route 11 (public by design); shipment tracking now owner-scoped (fixed defect: any signed-in user could read any shipment). |
| Rate-limit coverage for all write routes | DONE: confirm, validate, shipping-options share `checkout`; cancel and vendor status share `order-write`. |
| Mechanical counts | DONE: 96 routes (route guard), 54 tables (schema guard), 10 migrations (folder), 408 tests / 80 database. |

S7 status is **COMPLETE** (smoke passed 2026-12-13).

## PART 2 — S8 plan (not started)

Authority: `docs/backend/04-implementation-slices.md` §S8.

Routes (11): `POST /payments`, `GET /payments/:id`, `POST /payments/:id/retry`,
`POST /payments/:id/transfer-proof`, `POST /webhooks/payments/:provider`, `GET /orders/:id/invoices`,
`GET /vendor/settlements`, `GET /vendor/transactions`, `GET /admin/payments`,
`GET /admin/settlements`, `POST /admin/settlements`.

Tables (4, one migration `FinanceAndSettlements` with RLS in the same migration):
`financial_transactions`, `settlements`, `refunds`, `invoices`.

Planned files:
- CREATE `src/Core/SouqSmart.Domain/Entities/Finance.cs` — FinancialTransaction (append-only), Settlement, Refund, Invoice, plus payment transition methods.
- CREATE `src/Core/SouqSmart.Application/Features/Finance/*.cs` — commands, queries, DTOs, validators.
- CREATE `src/Infrastructure/.../Configurations/FinanceConfigurations.cs`.
- CREATE `src/Infrastructure/.../Stores/FinanceStore.cs`.
- CREATE `src/Infrastructure/.../Persistence/Migrations/<ts>_FinanceAndSettlements.cs` (+ designer, snapshot).
- CREATE `src/Presentation/SouqSmart.API/Controllers/PaymentsController.cs`, `FinanceController.cs`.
- CREATE `tests/SouqSmart.Tests/S8/Database/*` — 20 concurrent confirmations, confirm-vs-expiry,
  confirm-vs-cancel, idempotency cleanup worker, response equality.
- MODIFY `IOrderStore`/`OrderStore` for payment status transitions and the paid/expired guard.
- MODIFY guards: routes 96 → 107, tables 54 → 58, migrations 10 → 11, database baseline.

Open provider decision (OD-03): COD and bank transfer only; card behind a disabled flag; the webhook
route is a provider-neutral verified-signature skeleton with a 60/min provider-keyed bucket and
idempotent `(provider, provider_reference)` replay. No real provider.

## Resume point

1. Run the extended S7 HTTP smoke (see `phase-6-s7-hardening.md` §9) and paste the redacted output.
2. Mark S7 COMPLETE if it passes; fix any defect with a failing test first.
3. Start S8 with the migration + domain, one commit, then handlers, controllers, proofs, docs.

## PART 1b — authorization sweep over all 96 served routes (DONE)

Method: every controller read against its handler, then one HTTP test per resource family that takes an
id, with the caller signed in but not the owner. New file: `tests/SouqSmart.Tests/Authorization/AuthorizationSweepTests.cs`
(5 tests). Result: **no new hole**; every protection the sweep required was already in the handler. The
one hole this task started from (any signed-in user could read any shipment) was fixed in `84de8e7`.

| Route family | Who may call | Ownership rule | Non-owner proof | Anonymous | Wrong role |
|---|---|---|---|---|---|
| `auth/*` (13) | public, except me/logout/2fa/recover | own session only | `AuthenticationFlowTests`, `TwoFactorEnrollmentTests` | `AuthorizationTests` | staff/role matrix |
| `account/profile`, `switch-role`, `deactivate` | any session | self | n/a (no id) | `AuthorizationTests` | `AuthorizationTests` (staff cannot switch) |
| `account/addresses*` (5) | Customer session | address belongs to the caller's profile | `AuthorizationTests.A_customer_cannot_read_another_customers_address` (PATCH 404, list empty) | `AuthorizationTests` | `AddressWrite` permission |
| `notifications`, `{id}/read` | any session | notification row belongs to caller | `AuthorizationTests.Notifications_are_scoped...` (foreign id 404) | `AuthorizationTests` | permission |
| `companies`, `{id}`, `{id}/products` | anonymous | public, approved only | `CompanyAdminTests` (in-review 404) | public by design | n/a |
| `vendor/profile`, `documents`, `application*` (5) | Vendor membership | active membership company only | `VendorOnboardingTests`, `CompanyAdminTests` | `AuthorizationTests` | S5/S6 role tests |
| `admin/companies*` (5) | Admin | global admin capability | `CompanyAdminTests` | `AuthorizationTests` | `CompanyAdminTests` 403 + sweep matrix |
| `files/uploads`, `{id}/complete`, `{id}` (3) | session | asset owner | `FileAssetTests.A_file_of_another_user_is_404` | `AuthorizationTests` | 503 until OD-25 |
| catalog public (`products*`, `categories*`, `brands*`, `search`, `compatibility`) | anonymous | public rows only | public by design | public | n/a |
| `vendor/products*`, `offers*`, `inventory*`, `selling-status` (10) | Vendor membership | rows scoped to active company; approved + unpaused to write | `VendorProductTests` (foreign PATCH 404, same body as missing), `VendorOfferHttpSecurityTests`, `VendorInventoryHttpSecurityTests` | `S5RouteAccessTests` | `S5RouteAccessTests` (customer 403) |
| `vendor/import*`, `brand-requests`, `category-requests` (4) | Vendor membership | own company rows | `ProductImportTests`, `BrandCategoryRequestTests` | S5 matrix | S5 matrix |
| `admin/products*`, `admin/brand-requests*`, `admin/category-requests*` (9) | Admin | global admin capability | `AdminProductTests`, `BrandCategoryRequestTests` | `AuthorizationTests`/S4 helpers | `AdminProductTests` 403, sweep matrix |
| `cart`, `cart/items*`, `merge`, `apply-coupon`, `coupon` (7) | session or guest token | line belongs to the caller's cart (user) or the token's cart (guest) | **new** `Another_customers_cart_line_is_not_found_for_patch_and_survives_a_delete`, **new** `A_signed_in_caller_cannot_touch_another_browsers_guest_cart` | `S6RouteAccessTests` | `S6RouteAccessTests` (staff) |
| `wishlist*` (3) | session | row owner | `WishlistHttpTests.A_foreign_wishlist_row...` | `S6RouteAccessTests` | `S6RouteAccessTests` |
| `checkout/validate`, `shipping-options`, `confirm` (3) | session | own cart, one conversion | `S7CrossOwnerTests` | `S7RouteAccessTests` | checkout permission |
| `orders`, `{id}`, `cancel`, `tracking` (4) | session (buyer) | order buyer only | `S7CrossOwnerTests.Another_customer_cannot_read_track_or_cancel_an_order` | `S7RouteAccessTests` | permission |
| `vendor/orders`, `{id}`, `{id}/status` (3) | Vendor membership | vendor order company = membership company | `S7CrossOwnerTests.Another_company_cannot_read_or_update_a_vendor_order` | `S7RouteAccessTests` | `S5RouteAccessTests` |
| `shipping/areas` | anonymous | service areas only | public by design | 200 by design | n/a |
| `shipments/{id}/tracking` | session | shipment buyer or owning company | `S7CrossOwnerTests` (other customer), **new** `Another_company_cannot_track_a_shipment_it_does_not_own` | `S7RouteAccessTests` | n/a (buyer+company) |

Body-id sweep: `offerId` (public offer), `productId`/`variantId` (public catalog), `addressId` (path),
file asset id (path). The only body-supplied id that could point at another tenant is `variantId` on
`POST /vendor/products/{productId}/offers`; **new** `A_foreign_variant_cannot_be_attached_to_an_owned_product`
proves the pair is resolved inside the company scope (404/409, never a write).

Holes found and fixed in this sweep: **0**. Holes found by the earlier work in this task: **1** (shipment
tracking, `84de8e7`). Tests now **413** (80 database).

## Commit log (S8, this branch)

| Commit | Scope | Build | Tests |
|---|---|---|---|
| `42e196f` | domain + application + infrastructure: payment state machine, ledger, settlement, invoice, HMAC verifier, migration `20261213135040_FinanceAndSettlements` (4 tables + RLS, 2 sequences) | 0/0 | database proofs 7/7 (real PG) |
| `6ba1a7c` | progress doc: first commit recorded | n/a | n/a |
| `d02d12a` | presentation: 12 finance routes, rate limits, retention worker, COD capture wiring | 0/0 | HTTP access + ownership 8/8 |
| `e644f82` | tests: 7 database proofs, S8 HTTP tests, schema guard 58 tables / 108 routes | 0/0 | full suite 428/428 (twice) |
| (this commit) | test fixtures: admin finance routes in the route filter, migration count 11, S7 provider registers the finance store | 0/0 | 428/428 twice, `has-pending-model-changes` clean |

Mutation proofs (each protection disabled, the named test FAILED, restored, suite green):

| Protection | Mutation | Failing test |
|---|---|---|
| Webhook replay guard (`Webhooks.cs`) | `if (seen is not null)` → `if (false && seen is not null)` | `A_replayed_webhook_applies_once_and_a_late_capture_is_recorded_not_applied` |
| Paid transition guard (`FinanceStore.TryMarkPaymentPaidAsync`) | status condition removed from the `UPDATE` | `Twenty_concurrent_confirmations_write_one_transition_one_ledger_row_and_one_audit` (19 winners) |

## S8 result

`phase-6-s8-implementation.md` is the handoff. Verified: build 0/0, full suite 428/428 twice on disposable PostgreSQL 16.4, `has-pending-model-changes` clean, smoke green against a real API. `git status` shows only the untracked `Souq-Smart-S5-Continuation-Handoff.md`.
