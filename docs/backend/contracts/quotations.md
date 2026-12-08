# Contract — Quotations (16 routes)

Owner module: `01-domain-model-quotations.md`. Rules: INV-50…INV-55, status tables §6–§7 of `01-status-machines.md`. OD-33 is CLOSED-DEFAULT: time-boxed lifecycle, one accepted offer per request, short-lived signed PDFs, vendors see only assigned requests.

Entities: `QuotationRequest`, `QuotationRoom`, `QuotationItem`, `QuotationRecipient`, `QuotationOffer`, `QuotationOfferItem`, `PropertyType`, `RoomType`, `Company`, `FileAsset`, `Order`, `VendorOrder`, `IdempotencyRecord`, `Notification`, `AuditLog`.

**Privacy is the dominant rule here (INV-50, INV-55):** a vendor can read a request only through an assigned `QuotationRecipient`, and never sees another vendor's offer, its price or its version.

Shared DTOs:

- `QuotationSummaryDto` — `{ id, reference, status, propertyType, city, roomCount, itemCount, createdAt, expiresAt, offerCount, acceptedOfferId?, convertedOrderId? }`
- `QuotationOfferSummaryDto` — `{ id, company: CompanySummaryDto, version, status, total: MoneyDto, validUntil, submittedAt, isLatest }`
- `QuotationOfferDetailDto` — `QuotationOfferSummaryDto` + `{ items: [{ id, quotationItemId, descriptionAr, descriptionEn, brand?, unitPrice, quantity, lineTotal }], subtotal, tax?, discount?, shipping?, notesAr?, notesEn?, deliveryDays?, installationIncluded?, pdfAvailable }` — `tax` is `TBD(OD-04)`

---

#### `GET /quotations`

| Field | Value |
|---|---|
| Purpose | List own quotation requests |
| Access | `customer` / `business` |
| Request | query `status?` (repeatable), `createdFrom?`, `createdTo?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<QuotationSummaryDto>` |
| Status codes | `200`, `400`, `401` |
| Error codes | `UNAUTHORIZED`, `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset, default `-createdAt`; sort `createdAt`, `expiresAt`, `status` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `QuotationRequest`, `QuotationOffer` (count) |
| INV / RACE | INV-07 |

---

#### `POST /quotations`

| Field | Value |
|---|---|
| Purpose | Create a quotation draft |
| Access | `customer` / `business` |
| Request | `CreateQuotationRequest` — `propertyTypeId`, `address: { governorateId, cityId, line1, building?, floor?, apartment?, notes? }`, `rooms: [{ roomTypeId, nameAr?, nameEn?, items: [{ descriptionAr, descriptionEn, categoryId?, quantity, notes? }] }]`, `budgetRange?: { min, max }`, `preferredContact?: { phone?, email? }`, `expiresInDays?` (default and max are configuration, OD-33) |
| Response | `201 QuotationDetailDto` with `status: "Draft"` and `reference` |
| Status codes | `201`, `400`, `401`, `403` |
| Error codes | `VALIDATION_ERROR` (both languages per item, ≥ 1 room, ≥ 1 item per room, unknown `propertyTypeId`/`roomTypeId`), `POLICY_TBD` (guardian/business-only gating if policy requires) |
| Page / sort / filter | n/a |
| Idempotency | Not auto-keyed (a draft is harmless); a double submit from the client creates two drafts, so Phase 5 should accept an optional `Idempotency-Key` |
| Transitions | `QuotationRequest`: `— → Draft` |
| Entities touched | `QuotationRequest`, `QuotationRoom`, `QuotationItem`, `PropertyType`, `RoomType`, `Address` (snapshot), `AuditLog` |
| INV / RACE | INV-38 (address snapshot), INV-01 |

Notes: `Draft` is editable and invisible to vendors. No company is selected here — recipient assignment happens at submit or by admin (see `/submit`).

---

#### `GET /quotations/:id`

| Field | Value |
|---|---|
| Purpose | View request (customer view, with offers summary) |
| Access | `customer` / `business` (own); `vendor` **only if assigned** (see `/vendor/quotation-requests/:id`); `admin` |
| Request | path `id` |
| Response | `200 QuotationDetailDto` — summary + `{ propertyType, address (snapshot), rooms: [{ roomType, items }], offers: QuotationOfferSummaryDto[], canEdit, canSubmit, canCancel, canAccept }` |
| Status codes | `200`, `401`, `403`, `404` |
| Error codes | `NOT_FOUND` (not owned → `404`, INV-02), `FORBIDDEN` (vendor not assigned) |
| Page / sort / filter | offers inline (bounded by recipient count) |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `QuotationRequest`, `QuotationRoom`, `QuotationItem`, `QuotationOffer`, `QuotationRecipient`, `PropertyType`, `RoomType` |
| INV / RACE | **INV-50**, INV-07, INV-55 |

---

#### `PATCH /quotations/:id`

| Field | Value |
|---|---|
| Purpose | Edit an eligible draft |
| Access | `customer` / `business` (own) |
| Request | same surfaces as create, all optional; replacing `rooms` replaces the room set |
| Response | `200 QuotationDetailDto` + `ETag` |
| Status codes | `200`, `400`, `403`, `404`, `409`, `412`, `428` |
| Error codes | `VALIDATION_ERROR`, `QUOTATION_NOT_DRAFT`, `ILLEGAL_STATE_TRANSITION`, `CONCURRENCY_CONFLICT`, `PRECONDITION_REQUIRED` |
| Page / sort / filter | n/a |
| Idempotency | naturally idempotent |
| Transitions | none — only `Draft` is editable; editing after submit is `409 QUOTATION_NOT_DRAFT` |
| Entities touched | `QuotationRequest`, `QuotationRoom`, `QuotationItem` |
| INV / RACE | INV-50 (no offer can exist on a draft), INV-38 |

Notes: after `Submitted`, a customer changes nothing — a material change would invalidate every vendor's priced offer. The correct path is cancel + new request (documented in the status table: "editing after `Converted` is forbidden"). `If-Match` required because two browser tabs editing a draft is a real case.

---

#### `POST /quotations/:id/submit`

| Field | Value |
|---|---|
| Purpose | Send the request to selected eligible companies |
| Access | `customer` / `business` (own) |
| Request | `SubmitQuotationRequest` — `companyIds?: uuid[]` (omit = platform assigns eligible companies), `categoryIds?: uuid[]` (used by the assignment rule), `expiresInDays?`, `allowPartialOffers?: bool` |
| Response | `200 QuotationDetailDto` with `status: "Open"` (or `"Submitted"` when assignment is asynchronous) + `recipientCount` |
| Status codes | `200`, `400`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND` (unknown/inactive company), `QUOTATION_NOT_DRAFT`, `COMPANY_NOT_APPROVED` (a selected company is not approved), `CONFLICT` (no eligible recipient) |
| Page / sort / filter | n/a |
| Idempotency | Idempotent while `Open`/`OffersReceived` → returns current state with `200` |
| Transitions | `QuotationRequest`: `Draft → Submitted → Open`; creates `QuotationRecipient` rows (`— → Assigned`); sets `ExpiresAt` |
| Entities touched | `QuotationRequest`, `QuotationRecipient`, `Company`, `ServiceArea`, `Notification`, `AuditLog` |
| INV / RACE | **INV-50** (recipients are the only read grant), INV-51; RACE-07 (submit vs expire) |

Notes: `Submitted → Open` is performed by the assignment step; the contract allows it to complete synchronously inside this call (returning `Open`) or to be outboxed (returning `Submitted` with `recipientCount: 0` and a later notification). Both are legal; the client must treat `Submitted` as "not yet open". Selecting an explicit `companyIds` list is **advisory**: companies outside the service area or unapproved are dropped, and if none remain the request fails rather than opening to nobody. Default eligibility (service area + category + approved + active) is configuration, never a hardcoded list.

---

#### `POST /quotations/:id/cancel`

| Field | Value |
|---|---|
| Purpose | Cancel an eligible request |
| Access | `customer` / `business` (own); `admin` |
| Request | `CancelQuotationRequest` — `reason?` |
| Response | `200 QuotationDetailDto` with `status: "Cancelled"` |
| Status codes | `200`, `400`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `QUOTATION_NOT_DRAFT`? **No** — cancellable states are `Draft|Submitted|Open|OffersReceived`; converting is not cancellable → `ILLEGAL_STATE_TRANSITION` |
| Page / sort / filter | n/a |
| Idempotency | Idempotent (already `Cancelled` → `200`) |
| Transitions | `QuotationRequest`: `Draft/Submitted/Open/OffersReceived → Cancelled`; all open offers `Submitted/Viewed → Declined` (or `Withdrawn` when vendor-initiated); recipients `— → Closed` |
| Entities touched | `QuotationRequest`, `QuotationOffer`, `QuotationRecipient`, `Notification`, `AuditLog` |
| INV / RACE | INV-54 (no accept after cancel), INV-52 (an accepted offer cannot exist here) |

Notes: cancelling **expires the offers**, it does not delete them (OD-21, INV-45 logic applied to offers). A `Converted` request can never be cancelled — the order must be cancelled instead, and the request stays `Converted` (status table: "reverting a conversion when the order is cancelled is forbidden; a new request is required").

---

#### `GET /quotations/:id/offers`

| Field | Value |
|---|---|
| Purpose | List received offers (customer view) |
| Access | `customer` / `business` (own); `vendor` sees **only its own** offers here |
| Request | query `status?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<QuotationOfferDetailDto>` |
| Status codes | `200`, `400`, `403`, `404` |
| Error codes | `NOT_FOUND`, `INVALID_SORT` |
| Page / sort / filter | offset, default `total` asc; sort `total`, `validUntil`, `submittedAt` |
| Idempotency | safe GET |
| Transitions | none (reading an offer does **not** flip it to `Viewed`; that is `/compare` or the detail route — see notes) |
| Entities touched | `QuotationOffer`, `QuotationOfferItem`, `Company` |
| INV / RACE | **INV-55** — a vendor's scoped read must return only its own rows; INV-51 (`isLatest` marks version) |

Notes: deliberate decision — `GET` is side-effect-free, so it cannot perform the `Submitted → Viewed` transition. The transition is triggered by `POST /quotations/:id/compare` (an explicit customer action) or by fetching a single offer through the proposed `GET /quotation-offers/:id`. Phase 5 must not smuggle a status write into a GET.

---

#### `POST /quotations/:id/compare`

| Field | Value |
|---|---|
| Purpose | Compare received offers side by side |
| Access | `customer` / `business` (own) |
| Request | `CompareOffersRequest` — `offerIds?: uuid[]` (omit = all latest offers), `includeUnavailable?: bool` |
| Response | `200 OfferComparisonDto` — `{ offers: QuotationOfferDetailDto[], matrix: [{ quotationItemId, descriptionAr, descriptionEn, quantity, cells: [{ offerId, included, unitPrice, lineTotal, brand? }] }], cheapestOfferId?, fastestOfferId?, bestValueOfferId? }` |
| Status codes | `200`, `400`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND` (offer not on this request), `QUOTATION_EXPIRED` |
| Page / sort / filter | n/a |
| Idempotency | safe except the `Submitted → Viewed` marking, which is idempotent (`Viewed → Viewed`) |
| Transitions | `QuotationOffer`: `Submitted → Viewed` for the included offers |
| Entities touched | `QuotationOffer`, `QuotationOfferItem`, `QuotationRequest` |
| INV / RACE | INV-51 (only latest versions comparable), INV-55 |

Notes: `bestValueOfferId` is computed by a documented rule (lowest total among offers covering ≥ 90% of items) — the rule must be configuration or a documented constant, not a mystery. Comparison never exposes a vendor's identity beyond its public company profile, and it must not reveal other vendors' internal notes.

---

#### `POST /quotations/:id/accept-offer`

| Field | Value |
|---|---|
| Purpose | Accept exactly one offer and create the order |
| Access | `customer` / `business` (own) |
| Request | `AcceptOfferRequest` — `offerId`, `expectedTotal?: MoneyDto`, `shippingAddressId?` (defaults to the request address snapshot), `acceptTerms: true` |
| Response | `201 AcceptOfferResultDto` — `{ quotationRequestId, acceptedOfferId, orderId, orderNumber, status: "PendingPayment", paymentGroupId, grandTotal }` |
| Status codes | `201`, `400`, `401`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `OFFER_ALREADY_ACCEPTED` (another offer won), `OFFER_NOT_LATEST`, `OFFER_VALIDITY_ELAPSED`, `QUOTATION_EXPIRED`, `ILLEGAL_STATE_TRANSITION`, `IDEMPOTENCY_KEY_REUSED`, `IDEMPOTENCY_IN_PROGRESS`, `PRICE_CHANGED` (`expectedTotal` mismatch) |
| Page / sort / filter | n/a |
| Idempotency | **`Idempotency-Key` required**; replay returns the same `201` + order (INV-53, RACE-06) |
| Transitions | `QuotationOffer`: `Submitted/Viewed → Accepted`; other latest offers `→ Superseded`; `QuotationRequest`: `Open/OffersReceived → Converted` (`AcceptedOfferId`, `ConvertedOrderId`); `Order`: `— → PendingPayment`; `VendorOrder`: `— → PendingPayment`; reservations `— → Active` |
| Entities touched | `QuotationOffer`, `QuotationRequest`, `Order`, `VendorOrder`, `OrderItem` (snapshots from offer items), `PaymentGroup`, `InventoryReservation`, `Inventory`, `IdempotencyRecord`, `AuditLog`, `Notification` |
| INV / RACE | **INV-52** (one accepted per request), **INV-53** (one order, idempotent), INV-54; **RACE-06** (parallel accepts), RACE-01 (stock) |

Notes: this is the second order-creation path. It runs the same pricing/snapshot/reservation machinery as `POST /checkout/confirm`, with the accepted offer as the price source instead of catalog offers. Stock must still be reserved conditionally; if the vendor cannot supply, the accept fails with `OUT_OF_STOCK` and the request stays open (the offer is **not** silently accepted). Whether quotation orders require prepayment is `TBD(OD-03)`; the contract creates `PendingPayment` and returns `paymentGroupId` either way.

---

#### `GET /quotation-offers/:id/pdf`

| Field | Value |
|---|---|
| Purpose | Retrieve the offer PDF |
| Access | `customer` (own request) / `vendor` (own offer) / `admin` |
| Request | path `id` |
| Response | `200 { url, expiresAt, fileName, sizeBytes }` — a **short-lived signed URL** (≤ 5 min) |
| Status codes | `200`, `401`, `403`, `404`, `409`, `503` |
| Error codes | `NOT_FOUND`, `PDF_NOT_AVAILABLE` (not generated yet), `ILLEGAL_STATE_TRANSITION` (a `Draft` offer has no customer-facing PDF) |
| Page / sort / filter | n/a |
| Idempotency | safe; the signed URL differs per call but the document does not |
| Transitions | none |
| Entities touched | `QuotationOffer`, `FileAsset` |
| INV / RACE | **INV-55** — private documents, ownership re-checked every call |

Notes: authorization is **never** delegated to the URL. A `Draft` offer's PDF is vendor-only and must be watermarked/internal (`TBD` on wording). Generation is an outboxed job (OD-38); the route returns `409 PDF_NOT_AVAILABLE` until it exists rather than blocking the request.

---

#### `GET /vendor/quotation-requests`

| Field | Value |
|---|---|
| Purpose | List requests assigned to the caller's company |
| Access | `vendor` (`owner`, `manager`, `staff`) |
| Request | query `status?`, `categoryId?`, `cityId?`, `hasSubmittedOffer?`, `expiresBefore?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<VendorQuotationSummaryDto>` — `{ id, reference, status, propertyType, city, roomCount, itemCount, createdAt, expiresAt, myOffer?: { id, version, status, total }, canSubmitOffer }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `MEMBERSHIP_REQUIRED`, `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset, default `expiresAt` asc (most urgent first); sort `expiresAt`, `createdAt`, `status` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `QuotationRecipient`, `QuotationRequest`, `QuotationOffer`, `PropertyType` |
| INV / RACE | **INV-50** — the join starts from `QuotationRecipient` for the caller's company; a request without a recipient row is not even counted |

---

#### `GET /vendor/quotation-requests/:id`

| Field | Value |
|---|---|
| Purpose | View an assigned request (vendor view) |
| Access | `vendor` (assigned only) |
| Request | path `id` |
| Response | `200 VendorQuotationDetailDto` — `{ request, address: { city, governorate, area } (no street-level PII until accepted), rooms, items, myOffers: QuotationOfferDetailDto[], allowedActions, expiresAt }` |
| Status codes | `200`, `403`, `404` |
| Error codes | `NOT_ASSIGNED_TO_REQUEST`, `NOT_FOUND` |
| Page / sort / filter | items inline |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `QuotationRecipient`, `QuotationRequest`, `QuotationRoom`, `QuotationItem`, `QuotationOffer` |
| INV / RACE | **INV-50, INV-55**; RACE-18 (membership revoked) |

Notes — deliberate privacy decision: the vendor sees the **area**, not the full street address or phone, until its offer is accepted. Contact details are released by the order, not the request. This is stricter than the spec's silence and is flagged in the Phase 2 handoff; if the business needs full addresses at quotation time, it is a policy change (OD-04 privacy family), not a silent code change.

---

#### `POST /vendor/quotation-offers`

| Field | Value |
|---|---|
| Purpose | Submit an offer for an assigned request |
| Access | `vendor` (`owner`, `manager`) |
| Request | `CreateQuotationOfferRequest` — `quotationRequestId`, `items: [{ quotationItemId, unitPrice, quantity, brand?, descriptionAr?, descriptionEn?, notes? }]`, `discount?: MoneyDto`, `shipping?: MoneyDto`, `deliveryDays`, `installationIncluded?: bool`, `validUntil`, `notesAr?`, `notesEn?`, `submit: bool` (default `true`) |
| Response | `201 QuotationOfferDetailDto` (with `version`) |
| Status codes | `201`, `400`, `403`, `404`, `409`, `422` |
| Error codes | `VALIDATION_ERROR`, `NOT_ASSIGNED_TO_REQUEST`, `QUOTATION_EXPIRED`, `OFFER_VALIDITY_ELAPSED` (`validUntil` in the past), `ILLEGAL_STATE_TRANSITION` (request not `Open`/`OffersReceived`), `CONFLICT` (a newer version already exists — submit a higher version), `NOT_FOUND` (item not in the request) |
| Page / sort / filter | n/a |
| Idempotency | A retry with identical content while the previous version is `Draft` updates it; once `Submitted`, a new call creates **version n+1** (INV-51). Recommend `Idempotency-Key` for the submit case |
| Transitions | `QuotationOffer`: `— → Draft → Submitted`; previous version `Submitted/Viewed → Superseded`; `QuotationRecipient`: `Assigned → OfferSubmitted`; `QuotationRequest`: `Open → OffersReceived` |
| Entities touched | `QuotationOffer`, `QuotationOfferItem`, `QuotationRecipient`, `QuotationRequest`, `Notification`, `AuditLog` |
| INV / RACE | **INV-51** (versioning, only latest acceptable), INV-54; **RACE-07** (submit during expiry), RACE-06 (supersede during accept) |

Notes: totals are computed server-side from items − discount + shipping; a client-sent total is ignored. Tax is `TBD(OD-04)` — if a tax rate is configured it is added and shown as a separate field, never baked into `unitPrice`. `validUntil` must be ≤ the request's `ExpiresAt` + a documented grace, else `400 VALIDATION_ERROR`.

---

#### `PATCH /vendor/quotation-offers/:id`

| Field | Value |
|---|---|
| Purpose | Revise an eligible offer |
| Access | `vendor` (`owner`, `manager`) for its own offer |
| Request | same as create (items, discount, shipping, deliveryDays, validUntil, notes), all optional; `withdraw?: bool` (**the registry has no withdraw route**, so this is the only sanctioned way to withdraw) |
| Response | `200 QuotationOfferDetailDto` + `ETag` (new version) |
| Status codes | `200`, `400`, `403`, `404`, `409`, `412`, `428` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND` (not this company's offer), `OFFER_ALREADY_DECIDED` (`Accepted`/`Declined`/`Expired`/`Superseded`/`Withdrawn` are terminal), `QUOTATION_EXPIRED`, `CONCURRENCY_CONFLICT`, `PRECONDITION_REQUIRED` |
| Page / sort / filter | n/a |
| Idempotency | Creating a new version is not idempotent; `withdraw` is |
| Transitions | `Draft → Draft` (edit); `Submitted/Viewed → Superseded` + new version `→ Submitted` (revision); `Submitted/Viewed → Withdrawn` (via `withdraw`) |
| Entities touched | `QuotationOffer`, `QuotationOfferItem`, `QuotationRequest`, `Notification`, `AuditLog` |
| INV / RACE | **INV-51** (only latest acceptable, old version terminal), INV-54 (no edit after accept); RACE-06 |

Notes: revision **never mutates** the submitted version — it supersedes it and inserts n+1, so the customer's comparison history stays audit-correct and an accepted offer can never be rewritten (INV-54). The `withdraw` flag on `PATCH` is a compromise forced by the missing registry route; `02-proposed-additions.md` proposes `POST /vendor/quotation-offers/:id/withdraw` and Phase 5 should prefer the explicit route once approved.

---

#### `GET /property-types`

| Field | Value |
|---|---|
| Purpose | List property types (apartment, villa, office…) |
| Access | `anonymous` |
| Request | none (bounded, bilingual, admin-curated) |
| Response | `200 PropertyTypeDto[]` — `{ id, code, nameAr, nameEn, iconUrl?, sortOrder }` |
| Status codes | `200` |
| Error codes | — |
| Page / sort / filter | not paginated; sorted by `sortOrder` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `PropertyType` |
| INV / RACE | INV-08 (archived types excluded) |

---

#### `GET /room-types`

| Field | Value |
|---|---|
| Purpose | List room types (kitchen, bathroom…) |
| Access | `anonymous` |
| Request | query `propertyTypeId?` (when a type restricts rooms) |
| Response | `200 RoomTypeDto[]` — `{ id, code, nameAr, nameEn, iconUrl?, sortOrder, defaultCategories?: [{ id, nameAr, nameEn }] }` |
| Status codes | `200`, `400` |
| Error codes | `INVALID_FILTER` |
| Page / sort / filter | not paginated; sorted by `sortOrder` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `RoomType`, `PropertyType`, `Category` |
| INV / RACE | INV-08 |

Notes: both lookup routes are cached publicly (`max-age=300`) because they change rarely and are needed to render the quotation wizard on first paint.
