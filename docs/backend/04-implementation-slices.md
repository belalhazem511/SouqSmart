# Phase 4 — Implementation slices

Status: **plan** · Date: 2026-12-08 · Replaces the provisional `S1…S10` map in `01-domain-model.md` §3.2 and §4.

Inputs: `01-domain-model.md` (81 entities), `02-traceability.md` (150 routes), `02-proposed-additions.md` (62 proposals), the 14 ADRs in `03-architecture-decisions.md`, `open-decisions.md`.

**Planning only.** No code, entity, EF configuration, migration, package or pipeline change is produced by this phase.

---

## 1. Rules that produce the order

1. **A slice ships a whole vertical use case**, not a layer. Entities, configurations, handlers, routes, validators and tests for one slice land together.
2. **One migration per slice** (exception: a read-only slice produces none). Never a single `InitialCreate` for all 81 entities.
3. **No slice reads a table a later slice creates.** If a route needs a table, the table is in this slice or an earlier one.
4. **Routes ship with the slice that owns their primary data**, regardless of URL prefix. `GET /companies/:id/products` is a catalog route (S3) even though its path says companies; `GET /admin/returns` is an oversight route (S13).
5. **A slice is not "done" until its migrations apply to an empty database in order, its tests pass, and its routes appear in the OpenAPI document** (Phase 3 ADR-08 coverage rule).
6. **Policy stays `TBD`.** A slice that needs an unapproved commercial or legal value ships `TBD(OD-0x)` fields and a feature flag, never a guessed number.

**Route ownership vs. path prefix** is the single most important consequence: a slice owns a route only when every table the route touches already exists.

---

## 2. Canonical numbering (and the two superseded schemes)

| Canonical | Name | Supersedes Phase 1 provisional | Supersedes Phase 3 informal label |
|---|---|---|---|
| S1 | Identity & platform foundation | S1 (same) | "S1 Identity & platform" |
| S2 | Companies & vendor onboarding | S2 (same) | "S2 companies before vendor catalog" |
| S3 | Catalog core & public browse | part of S3 | "S3 Vendor catalog" |
| S4 | Catalog governance, review & import | rest of S3 | — |
| S5 | Offers, inventory & reservations | S4 + CommissionRule from S4 | — |
| S6 | Cart, wishlist & coupons | S5 + Coupon/CouponUsage from Phase 1 S6 | — |
| S7 | Checkout, orders & fulfilment | S6 (orders only) + Shipment/ShippingRate from S8 | "S4 Cart, checkout & orders" |
| S8 | Payments, finance & settlements | rest of S6 finance | "S5 Payments & finance" |
| S9 | Quotations | S7 | "S6 Quotations" |
| S10 | Installation & consultation | part of S8 | — |
| S11 | After-sales, reviews & support | S9 | "S9 After-sales" |
| S12 | Marketing, subscriptions & content | S10 | — |
| S13 | Admin oversight & reporting | none (new) | — |

Phase 3 documents used slice labels as hints ("Slice: S4 Cart, checkout & orders"). Those labels are **superseded** by this table; no Phase 3 decision changes, only the numbering.

**Totals:** 13 slices · 81 entities · 150 routes · 12 migrations · 0 accepted proposals.

---

## S1 — Identity & platform foundation

**Goal.** A user can register, verify, log in (with admin 2FA), hold a session, edit a profile, manage addresses and read notifications. Files can be uploaded and referenced. Every later slice needs this slice's authorization context.

**Owning modules.** Authentication, Customers, Management (audit/settings/notifications), Files.

**Entities created (12).** `UserAccount`, `Role`, `UserRole`, `Session`, `VerificationToken`, `CustomerProfile`, `BusinessProfile`, `Address`, `AuditLog`, `SystemSetting`, `Notification`, `FileAsset`.

**Routes (20).**

| Group | Routes |
|---|---|
| Auth (14) | `POST /auth/register`, `/auth/login`, `/auth/google`, `/auth/verify-email`, `/auth/resend-code`, `/auth/forgot-password`, `/auth/reset-password`, `/auth/verify-2fa`, `/auth/logout`, `GET /auth/me`, `GET /account/profile`, `PATCH /account/profile`, `POST /account/switch-role`, `POST /account/deactivate` |
| Addresses (4) | `GET /account/addresses`, `POST /account/addresses`, `PATCH /account/addresses/:id`, `DELETE /account/addresses/:id` |
| Notifications (2) | `GET /notifications`, `PATCH /notifications/:id/read` |

**Migration.** `InitialIdentityAndPlatform` (12 tables).

**Amendment tasks carried in.**
- **A-9** add a `Staff` role row (data) and the permission catalogue (`GET /auth/me` must return `permissions`).
- **A-6 is *not* here** — `Session.ActiveCompanyId` needs `Company`, which arrives in S2. `POST /account/switch-role` ships in S1 with **customer mode only** and gains vendor mode in S2. This is a deliberate scope cut, not an oversight.

**INV / RACE to prove.** INV-05 (2FA gates a privileged session), INV-06 (server-side role, revalidated), INV-07 (own rows only), RACE-18 (revoked role fails the next request).

**Exit criteria.**
- A new user registers → verifies → logs in → reads `/auth/me`; an `admin` without 2FA gets a challenge, not a session.
- Password reset revokes every session; suspension revokes every session.
- CSRF: an unsafe request without a valid token **and** an allowed `Origin` is rejected `403`.
- The endpoint matrix test proves every non-public route returns `401` for anonymous.
- `SecurityStamp`-style revocation cache is proven to be ≤30 s and instant on the acting instance.

**Non-goals.** No company, no vendor mode, no catalog, no email provider (outbox + a no-op adapter; delivery is S12/later per OD-37), no SMS.

**Proposals that would join this slice if accepted.** PA-06…PA-11 (session list/revoke, 2FA setup, email change), PA-55…PA-57 (file upload/complete/read — **blocking**: every `fileAssetId` field has no way to be filled without them), PA-62 (`read-all` notifications).

---

## S2 — Companies & vendor onboarding

**Status: implemented** (2026-12-08, migration `CompaniesAndMembership`, handoff `docs/handoff/phase-6-s2-implementation.md`). 15 routes = 11 in the table below + PA-03 + PA-55…PA-57; 7 tables + 1 column.

**Goal.** A vendor applies, uploads documents, is reviewed, and becomes an approved company whose members can act in vendor mode.

**Owning modules.** Companies, Approvals (company), CompanyMembership.

**Entities created (7).** `Company`, `CompanyType`, `CompanyDocument`, `CompanyBadge`, `ServiceArea`, `CompanyApprovalReview`, `CompanyMembership`. **Plus a column:** `Session.ActiveCompanyId` (A-6).

**Routes (11).**

| Group | Routes |
|---|---|
| Public companies (2) | `GET /companies`, `GET /companies/:id` |
| Vendor profile (4) | `GET /vendor/profile`, `PATCH /vendor/profile`, `POST /vendor/documents`, `POST /vendor/application` |
| Admin review (5) | `GET /admin/companies`, `POST /admin/companies`, `POST /admin/companies/:id/approve`, `POST /admin/companies/:id/reject`, `PATCH /admin/companies/:id/status` |

**Migration.** `CompaniesAndMembership` (7 tables + `sessions.active_company_id`). A column added to an earlier table is allowed here **because it has a foreign key to a table this migration creates** — the ordering rule is about dependency, not about never touching old tables.

**Amendment tasks carried in.** **A-6** (`ActiveCompanyId` + validation against an active membership), vendor mode in `POST /account/switch-role`, and PA-03 (`/vendor/application/reopen`) as a **blocking** gap if the two-step `Rejected → Draft → PendingReview` is not accepted.

**INV / RACE to prove.** INV-02 (cross-company row → `404`), INV-03 (`CompanyId` never from the request), INV-04 (one active owner; one membership per user+company), INV-05, RACE-18.

**Exit criteria.**
- Draft → submit → review → approve/reject works with documents enforced (`DOCUMENT_REQUIRED`).
- `PATCH /vendor/profile` is locked while `PendingReview`.
- A member of company A cannot read or write B (`404`, identical body).
- Suspension hides public offers and blocks vendor writes (`403 COMPANY_NOT_ACTIVE`), while own historical orders remain readable (proven in S7 with real orders).

**Non-goals.** No offers, no products, no brand/category requests (S4 — they need `Brand`/`Category`), no selling-status (S5 — it touches offers).

**Proposals if accepted.** PA-03 (reopen), PA-12 (request changes), PA-13 (company documents review), PA-21 (members).

---

## S3 — Catalog core & public browse

**Status: implemented 2026-12-10** — one migration `CatalogCore`, 10 routes, 235 tests (29 database). Proof: `docs/handoff/phase-6-s3-implementation.md`.

**Goal.** The public catalog exists and is browsable: products, variants, categories, attributes, brands, search and comparison. No selling yet.

**Owning modules.** Catalog, Specifications.

**Entities created (8).** `Product`, `ProductVariant`, `ProductMedia`, `Brand`, `Category`, `Attribute`, `CategoryAttribute`, `AttributeValue`.

**Routes (10).** `GET /products`, `GET /products/:id`, `GET /products/:id/variants`, `GET /categories`, `GET /categories/:id/attributes`, `GET /brands`, `GET /brands/:id/products`, `GET /search`, `POST /products/compare`, `GET /companies/:id/products`.

**Migration.** `CatalogCore` (8 tables). Includes the `jsonb` `attributes` column, the `pg_trgm` indexes (ADR-12) and the partial uniques for default variant and primary image.

**Depends on.** S2 only for `GET /companies/:id/products` (an approved company must exist). Everything else depends on S1 (auth for admin-only reads) and nothing else.

**INV / RACE to prove.** INV-08 (archived hidden publicly), INV-10 (publish preconditions — enforced from S4 where publish exists), INV-11 (`sku`/`barcode` unique), INV-12 (one default variant, one primary image).

**Exit criteria.**
- Filters, sort and cursor pagination work against the Phase 2 filtering contract (`02-catalog-filtering.md`), including one `attr.<code>` filter and one facet.
- `GET /companies/:id/products` returns only this company's *published* products (no offers yet: `priceFrom` is `null` until S5).
- Arabic and English are both required before publish is *possible* (validation exists, publish route arrives in S4).

**Non-goals.** No offers, no prices, no stock, no reviews (S11), no vendor submissions (S4), no `GET /products/:id/offers` (S5).

**Why S3 is parallelisable with S2.** `Product` has no `CompanyId`; the shared catalog is platform-owned. Only `SellerOffer` (S5) links product to company. A second team can build S3 while S2 is in review.

---

## S4 — Catalog governance, review & import

**Goal.** Vendors submit products, admins review shared changes, brand/category requests are decided, compatibility is published with evidence, and imports work.

**Owning modules.** Approvals (product/brand/category), Catalog (vendor submission), Compatibility, Import.

**Entities created (6).** `ProductReviewRequest`, `BrandRequest`, `CategoryRequest`, `ProductImportJob`, `CompatibilityRule`, `ProductCompatibility`.

**Routes (11).** `GET /vendor/products`, `POST /vendor/products`, `PATCH /vendor/products/:id`, `POST /vendor/products/import/preview`, `POST /vendor/products/import/confirm`, `GET /admin/products`, `POST /admin/products/:id/approve`, `POST /admin/products/:id/reject`, `POST /vendor/brand-requests`, `POST /vendor/category-requests`, `POST /compatibility/check`.

**Migration.** `CatalogGovernance` (6 tables).

**INV / RACE to prove.** INV-10 (publish requires variant + both languages + category + image), INV-15 (no publish of a new product or changed shared spec without approval), INV-18 (compatibility needs verified evidence; default `Unknown`), INV-19 (`ProductCompatibility` is projection-only).

**Exit criteria.**
- A vendor creates a product; it stays `Draft` until an approved review revision exists; `submitForReview: false` never publishes.
- Approval fails (`409`) if the product changed after the review snapshot (hash check).
- Rejecting a revision of a live product keeps the live values.
- `POST /compatibility/check` returns `Unknown` for a missing rule and `Conditional` only with both condition texts.
- Import preview is side-effect free; confirm is idempotent per job.

**Non-goals.** No offer/price (S5), no admin bulk edit, no AI-assisted content.

**Proposals if accepted.** PA-14 (review queue), PA-15…PA-20 (brand/category decisions — **blocking**: requests can be created but never decided), PA-54 (import job status).

---

## S5 — Offers, inventory & reservations

**Goal.** A vendor can sell: create offers, manage stock, and the platform can hold stock for a checkout. Commission rules are readable.

**Owning modules.** Sales, Finance (commission rule read), Stock.

**Entities created (6).** `SellerOffer`, `Inventory`, `InventoryTransaction`, `InventoryReservation`, `StockAlert`, `CommissionRule`.

**Routes (9).** `GET /vendor/offers`, `POST /vendor/offers`, `PATCH /vendor/offers/:id`, `DELETE /vendor/offers/:id`, `GET /vendor/inventory`, `PATCH /vendor/inventory/:id`, `GET /products/:id/offers`, `POST /products/:id/stock-alerts`, `PATCH /vendor/selling-status`.

**Migration.** `OffersInventoryAndReservations` (6 tables + the **partial index** `(expires_at) WHERE status='Active'` — **amendment A-8**).

**Amendment tasks carried in.** **A-8** (expiry index). The reservation expiry **job** is not built here — it is built in S7 when checkout creates reservations; the table and index are ready.

**INV / RACE to prove.** INV-13 (one active offer per variant+company), INV-14 (price/quantity bounds), INV-16 (`reserved ≤ on_hand`, available computed), INV-17 (every quantity change has one ledger row), RACE-10 (archived offer in a cart — proven in S6/S7), RACE-11 (correction below reserved refused).

**Exit criteria.**
- Creating a second active offer for the same variant+company fails with `409` (or returns the existing id).
- `PATCH /vendor/inventory/:id` writes exactly one `InventoryTransaction`; `setQuantity` below reserved is refused.
- No API field changes `quantity_reserved`.
- `DELETE /vendor/offers/:id` archives, never deletes, and refuses with active reservations.
- Selling pause hides offers without changing `CompanyStatus`.

**Non-goals.** No checkout (S7), no expiry worker (S7), no coupon (S6), no commission *editing* UI (admin group, not a 150 route).

**Proposals if accepted.** PA-51…PA-53 (stock-alert list/cancel/vendor signal — otherwise alerts are write-only).

---

## S6 — Cart, wishlist & coupons

**Goal.** A buyer assembles a cart (guest or user), merges after login, applies one coupon, and keeps a wishlist.

**Owning modules.** Shopping, Marketing (coupon definition and usage tracking only).

**Entities created (5).** `Cart`, `CartItem`, `WishlistItem`, `Coupon`, `CouponUsage`.

**Routes (10).** `GET /cart`, `POST /cart/items`, `PATCH /cart/items/:id`, `DELETE /cart/items/:id`, `POST /cart/merge`, `POST /cart/apply-coupon`, `DELETE /cart/coupon`, `GET /wishlist`, `POST /wishlist/items`, `DELETE /wishlist/items/:id`.

**Migration.** `CartWishlistAndCoupons` (5 tables).

**Why coupons here, not S12.** `POST /cart/apply-coupon` needs the `Coupon` table, and the authoritative redemption check (RACE-08) runs in S7 checkout. Definition lives with its first reader.

**INV / RACE to prove.** INV-20 (one owner: user XOR guest token), INV-21 (guest cart never becomes an order), INV-22 (one line per offer, quantity > 0), INV-23 (cart prices display-only), INV-24 (unavailable items block with a reason), RACE-16 (double merge).

**Exit criteria.**
- Guest cart → login merge adds quantities once; double merge is a no-op.
- An archived offer in the cart shows a warning, not a silent removal.
- Applying a second coupon is refused (`COUPON_NOT_STACKABLE`); removing is idempotent.
- No stock is reserved by any cart route.

**Non-goals.** No checkout, no order, no reservation, no coupon *creation* route (admin group; vendor promotions are S12).

---

## S7 — Checkout, orders & fulfilment

**Goal.** A cart becomes a paid-able order with reserved stock and split vendor sub-orders; vendors fulfil; customers track and cancel before payment; the reservation expiry job runs.

**Owning modules.** Orders, Shopping (checkout), Finance (`PaymentGroup`, `Payment` rows only), Shipping, Marketing (coupon redemption).

**Entities created (9).** `Order`, `VendorOrder`, `OrderItem`, `OrderStatusHistory`, `PaymentGroup`, `Payment`, `IdempotencyRecord`, `Shipment`, `ShippingRate`.

**Routes (12).** `POST /checkout/validate`, `POST /checkout/shipping-options`, `POST /checkout/confirm`, `GET /orders`, `GET /orders/:id`, `GET /orders/:id/tracking`, `POST /orders/:id/cancel`, `GET /vendor/orders`, `GET /vendor/orders/:id`, `PATCH /vendor/orders/:id/status`, `GET /shipping/areas`, `GET /shipments/:id/tracking`.

**Migration.** `OrdersAndFulfilment` (9 tables + the order-number sequence).

**Amendment tasks carried in.** **A-7** must be confirmed before this migration: Phase 1 §3 decrements `QuantityOnHand` on confirm; the architecture releases only `QuantityReserved` and deducts on-hand at fulfilment. One of the two must be chosen and the Phase 1 document updated — this is the only amendment that changes observable stock behaviour.

**Builds.** `IdempotencyBehavior` + `IdempotencyRecord` (ADR-11), the `TransactionBehavior`/UoW (ADR-03), order-status derivation (INV-36), the **reservation expiry job** (ADR-05) and the **payment-window expiry job**.

**INV / RACE to prove.** INV-30…INV-38 (totals, snapshots, one vendor order per company, derivation, numbers), INV-40 (one group per checkout), RACE-01 (last unit), RACE-02 (expiry vs confirm), RACE-03 (double submit), RACE-08 (coupon cap), RACE-09 (price change), RACE-10 (offer archived), RACE-14 (unique numbers), RACE-17 (double release).

**Exit criteria.**
- Last-unit race: two concurrent confirms → one `201`, one `409 OUT_OF_STOCK`, on-hand unchanged, reserved = 1.
- Double submit with the same key → one order, replayed `201`; different body → `409 IDEMPOTENCY_KEY_REUSED`.
- Expiry sweep releases exactly once, and a cancel racing it does not double-release.
- Parent `Order.Status` always equals the derived value (reconciliation test over generated data).
- Snapshots survive a later catalog price change.
- `POST /orders/:id/cancel` after payment returns `CANCEL_NOT_ALLOWED` (refund path arrives in S8).

**Non-goals.** No capture, no webhook, no refund, no invoice (S8); no installation (S10); no returns (S11).

**Why `PaymentGroup`/`Payment` live here.** Checkout must return `paymentGroupId` and instructions (Phase 2 contract), so the rows must exist. S8 adds the *capture and money movement* on top of them.

**Proposals if accepted.** PA-25…PA-29 (shipment list/create/update/events/POD — **blocking**: `ShipPartial`/`ShipAll` currently have no shipment write route), PA-58 (force-cancel).

---

## S8 — Payments, finance & settlements

**Goal.** Money actually moves and is recorded: capture by verified webhook, transfer proof, refunds, invoices, the vendor ledger and settlements.

**Owning modules.** Finance, Payments webhook.

**Entities created (4).** `FinancialTransaction`, `Settlement`, `Refund`, `Invoice`.

**Routes (11).** `POST /payments`, `GET /payments/:id`, `POST /payments/:id/retry`, `POST /payments/:id/transfer-proof`, `POST /webhooks/payments/:provider`, `GET /orders/:id/invoices`, `GET /vendor/settlements`, `GET /vendor/transactions`, `GET /admin/payments`, `GET /admin/settlements`, `POST /admin/settlements`.

**Migration.** `FinanceAndSettlements` (4 tables).

**INV / RACE to prove.** INV-40…INV-48 (one paid group, verified capture with amount check, unique provider reference, no card data, refund cap, append-only ledger, settlement formula, approval before paid, invoice never deleted), RACE-04 (duplicate webhook), RACE-05 (late capture after cancel), RACE-12 (over-refund), RACE-13 (double payout).

**Exit criteria.**
- The same webhook replayed 10× concurrently → one `Paid`, one ledger row, one order transition.
- A capture for an expired reservation follows the reconciliation path, not a silent refund.
- Refund sum can never exceed captured (parallel refunds).
- `Settlement.NetPayable` matches the formula and `(company, period)` is unique.
- No card field exists anywhere in the API or the schema.

**Non-goals.** No provider selected (COD/bank transfer work with configuration; card needs OD-03); no auto-payout; no tax computation (configurable rate, `TBD(OD-04)`).

**Proposals if accepted.** PA-36…PA-41 (refund queue/creation/approve/process, customer refund view, **transfer confirmation** — blocking), PA-59…PA-61 (settlement submit/approve/confirm-paid).

---

## S9 — Quotations

**Goal.** A customer requests a quotation; assigned vendors submit versioned private offers; the customer compares and accepts exactly one, which converts to an order idempotently.

**Owning modules.** Quotations.

**Entities created (8).** `QuotationRequest`, `PropertyType`, `RoomType`, `QuotationRoom`, `QuotationItem`, `QuotationRecipient`, `QuotationOffer`, `QuotationOfferItem`.

**Routes (16).** All of the quotations group: `GET /quotations`, `POST /quotations`, `GET /quotations/:id`, `PATCH /quotations/:id`, `POST /quotations/:id/submit`, `POST /quotations/:id/cancel`, `GET /quotations/:id/offers`, `POST /quotations/:id/compare`, `POST /quotations/:id/accept-offer`, `GET /quotation-offers/:id/pdf`, `GET /vendor/quotation-requests`, `GET /vendor/quotation-requests/:id`, `POST /vendor/quotation-offers`, `PATCH /vendor/quotation-offers/:id`, `GET /property-types`, `GET /room-types`.

**Migration.** `Quotations` (8 tables + the partial unique index for the accepted offer).

**Depends on.** S7 (accept-offer creates an order and reserves stock), S8 for the payment instructions the created order returns.

**INV / RACE to prove.** INV-50 (assigned-only vendor read), INV-51 (versioning, only latest acceptable), INV-52 (exactly one accepted offer), INV-53 (one conversion), INV-54 (no accept after expiry), INV-55 (private PDFs), RACE-06 (parallel accepts), RACE-07 (submit vs expire).

**Exit criteria.**
- Two accepts in parallel → one `201` order, one `409 OFFER_ALREADY_ACCEPTED`.
- A vendor cannot see another vendor's offer, price or version.
- Accepting an expired or superseded offer fails with the specific code.
- The PDF route returns a short-lived signed URL and re-checks ownership.
- Conversion is idempotent by key.

**Non-goals.** No auction mode, no vendor-to-vendor comparison, no automatic award.

**Proposals if accepted.** PA-22 (admin assignment — **blocking**: `Submitted → Open` has no route), PA-23 (offer detail read that sets `Viewed`), PA-24 (explicit withdraw).

---

## S10 — Installation & consultation

**Goal.** A customer books installation for delivered items and requests a consultation; a provider is assigned and completes with evidence.

**Owning modules.** Installation, Consultation.

**Entities created (4).** `ServiceProvider`, `InstallationRequest`, `InstallationAppointment`, `ConsultationRequest`.

**Routes (8).** `GET /installations`, `POST /installations`, `GET /installations/:id`, `POST /installations/:id/reschedule`, `POST /installations/:id/confirm`, `GET /consultations`, `POST /consultations`, `GET /consultations/:id`.

**Migration.** `InstallationAndConsultation` (4 tables).

**INV / RACE to prove.** INV-62 (no completion without evidence; provider sees only own assignments), INV-38 (address snapshot).

**Exit criteria.**
- Installation requires delivered items and a covered area (`AREA_NOT_COVERED`).
- Rescheduling creates a new appointment row; the old one is `Rescheduled`.
- Customer confirmation cannot complete an installation without provider evidence (`409`).

**Non-goals.** No paid installation (OD-05), no consultation pricing (OD-01), no provider mobile app.

**Proposals if accepted.** PA-30…PA-35 (admin queue/assign, provider list/start/complete/fail — **blocking**: without them `Requested → Assigned` and provider completion are unreachable).

---

## S11 — After-sales, reviews & support

**Goal.** Returns with inspection-gated refunds, warranties (read), verified reviews, support tickets and conversations.

**Owning modules.** After-sales, Support.

**Entities created (7).** `ReturnRequest`, `ReturnItem`, `Warranty`, `Review`, `SupportTicket`, `Conversation`, `Message`.

**Routes (14).** `POST /returns`, `GET /returns/:id`, `GET /warranties`, `POST /reviews`, `PATCH /reviews/:id`, `GET /support/tickets`, `POST /support/tickets`, `GET /support/tickets/:id`, `GET /conversations`, `POST /conversations`, `GET /conversations/:id/messages`, `POST /conversations/:id/messages`, `GET /products/:id/reviews`, `GET /companies/:id/reviews`.

**Migration.** `AfterSalesAndSupport` (7 tables).

**INV / RACE to prove.** INV-60 (return quantity cap), INV-61 (refund only after inspection), INV-63 (verified review, one per order item), INV-64 (append-only messages, internal invisible), INV-65 (ticket status updated with the message), RACE-15 (parallel returns).

**Exit criteria.**
- Parallel returns never exceed the ordered quantity.
- A refund cannot be created without inspection approval.
- A review requires a delivered, non-fully-refunded item; a second review is `409`.
- An internal staff message is invisible to customer and vendor.

**Non-goals.** No warranty claim workflow (not in the spec), no review moderation beyond a hide action, no returns refund routes (they are S8 proposals PA-42…PA-46 and are **blocking** for a complete loop).

**Proposals if accepted.** PA-42…PA-46 (return decisions and shipping — blocking), PA-47…PA-50 (staff queue, ticket actions, read receipts, review hide).

---

## S12 — Marketing, subscriptions & content

**Goal.** Promotions, plans, subscriptions, campaigns and CMS content — mostly feature-gated until policy closes.

**Owning modules.** Marketing (promotions/campaigns), Subscriptions, Management (content).

**Entities created (5).** `Promotion`, `AdvertisingCampaign`, `SubscriptionPlan`, `CompanySubscription`, `ContentSection`.

**Routes (10).** `GET /promotions`, `GET /subscription-plans`, `GET /vendor/promotions`, `POST /vendor/promotions`, `PATCH /vendor/promotions/:id`, `GET /vendor/subscription`, `POST /vendor/subscription`, `GET /vendor/campaigns`, `POST /vendor/campaigns`, `PATCH /vendor/campaigns/:id`.

**Migration.** `MarketingSubscriptionsAndContent` (5 tables).

**Feature flags required (all off at launch).** `subscriptions.enabled` (OD-01), `campaigns.enabled` (OD-02/OD-03), `promotions.paid_placements`.

**Exit criteria.**
- Every gated route returns `403 FEATURE_DISABLED` when its flag is off and never invents a price (`403 POLICY_TBD`).
- A vendor promotion is `Draft`/`PendingApproval`, never auto-active for a curated placement.
- Ending a promotion does not change any placed order's snapshots.

**Non-goals.** No billing engine, no ad analytics, no CMS page builder, no SMS.

**Proposals if accepted.** None new; the vendor campaign and promotion routes already exist in the 150.

---

## S13 — Admin oversight & reporting

**Goal.** The admin console can see the platform: dashboard, users, orders, quotations, returns, reports, audit history. Read-only (plus account status), because every mutation already lives in its owning slice.

**Owning modules.** none new — pure projections over existing tables.

**Entities created (0).** **No migration** (the one slice that produces none).

**Routes (8).** `GET /admin/dashboard`, `GET /admin/users`, `PATCH /admin/users/:id/status`, `GET /admin/orders`, `GET /admin/quotations`, `GET /admin/returns`, `GET /admin/reports`, `GET /admin/audit-logs`.

**INV / RACE to prove.** INV-05 (role changes need superadmin + 2FA), INV-07 does not apply (cross-tenant by design) but every read is audited; RACE-18 (a suspended user's next request fails).

**Exit criteria.**
- Dashboard queue counts equal the `totalCount` of the corresponding list route under the same filters (a reconciliation test).
- Reports reconcile with settlement formulas (INV-46) or the route is not shipped.
- Every admin read writes one audit row per request (batched, not per row).
- `staff` sees masked email, no phone, no documents.

**Non-goals.** No new mutation, no data export job (proposal), no BI tool.

**Proposals if accepted.** None required.

---

## 3. Slice summary

| Slice | Entities | Routes | Migration | Ships when |
|---|---:|---:|---|---|
| S1 Identity & platform | 13 | 23 | `InitialIdentityAndPlatform` + `TwoFactorRecoveryCodes` | first |
| S2 Companies & onboarding | 7 (+1 column) | 15 | `CompaniesAndMembership` — **applied** | after S1 — **done** |
| S3 Catalog core | 8 | 10 | `CatalogCore` | after S1; parallel with S2 |
| S4 Catalog governance | 6 | 17 | `CatalogGovernance` | after S2+S3 |
| S5 Offers & inventory | 6 | 9 | `OffersInventoryAndReservations` | after S3+S4 (+S2 for selling) |
| S6 Cart, wishlist & coupons | 5 | 10 | `CartWishlistAndCoupons` | after S5 |
| S7 Checkout, orders & fulfilment | 9 | 17 | `OrdersAndFulfilment` | after S6 |
| S8 Payments & finance | 4 | 17 | `FinanceAndSettlements` | after S7 |
| S9 Quotations | 8 | 17 | `Quotations` | after S8 |
| S10 Installation & consultation | 4 | 14 | `InstallationAndConsultation` | after S7 (+S9 independent) |
| S11 After-sales & support | 7 | 19 | `AfterSalesAndSupport` | after S8 |
| S12 Marketing & subscriptions | 5 | 10 | `MarketingSubscriptionsAndContent` | after S7 |
| S13 Admin oversight | 0 | 8 | **none** | after S11 |
| **Total** | **82** | **186** | **13** | |

Route counts include the **33 accepted former proposals** (Phase 5, `05-decision-resolution.md` §6): PA-03 (S2) + PA-55…PA-57 (S2), PA-15…PA-20 (S4), PA-25…PA-29 (S7), PA-36…PA-41 (S8), PA-22 (S9), PA-30…PA-35 (S10), PA-42…PA-46 (S11). No entity, migration or ordering changes: every accepted route reads or writes tables its slice already creates. The baseline total stays 150; **183** was the count after Phase 5.

**Phase 5.1:** S1 also ships `POST /auth/2fa/setup` and `POST /auth/2fa/enable` (PA-08/PA-09 minimum). The existing `user_accounts` gained one column in the same migration.

**Phase 5.2:** S1 adds `POST /auth/recover-2fa` and the `two_factor_recovery_codes` table, so S1 has **23** routes, 13 tables and **two** migrations; the official total is **186** and the plan total is 13 migrations and 82 entities. The second S1 migration is a pure append: the first one was already applied to the verification databases and is not rewritten.

Route totals: 20+11+10+11+9+10+12+11+16+8+14+10+8 = **150**. Entity totals: 12+7+8+6+6+5+9+4+8+4+7+5+0 = **81**.

## 4. Accepted proposals: zero

No `PA-xx` route is accepted yet. Eight of them are **blocking** for a complete workflow in the slice marked above: PA-03 (S2), PA-15…PA-20 (S4), PA-25…PA-29 (S7), PA-36…PA-41 (S8), PA-22 (S9), PA-30…PA-35 (S10), PA-42…PA-46 (S11), PA-55…PA-57 (S1). Each remains a proposal until the user accepts it in `02-proposed-additions.md`; the plan marks the dependency so the decision is not forgotten.

## 5. What this phase does not decide

- Which slice ships to production first beyond the dependency order (that is delivery planning, `04-delivery-plan.md`).
- Any commercial or legal policy (OD-01…OD-08 stay `TBD`).
- The exact test list per slice (that is `04-acceptance-matrix.md`).
- Whether the two blocking PA families are accepted (user decision).
