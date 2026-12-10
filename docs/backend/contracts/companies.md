# Contract — Companies & vendor profile (11 routes)

**Implementation status: shipped in S2** (2026-12-08, migration `CompaniesAndMembership`, see `docs/handoff/phase-6-s2-implementation.md`). Divergences are listed under [Implemented notes](#implemented-notes-s2).

**S4 note (2026-12-10).** `POST /vendor/brand-requests` and `POST /vendor/category-requests` are live and idempotent per open request: a repeat of the same name in the same company (and, for a category, the same parent) returns `200` with the existing pending request instead of `201`. A name that already exists as a brand/category is `409 DUPLICATE_BRAND`/`DUPLICATE_CATEGORY`; a category deeper than four levels is `400`. The request carries an optional `note` (and `iconFileAssetId` for a category). The deciding routes are PA-15…PA-20, documented in `admin.md`.

Owner modules: `01-domain-model-companies.md`, `01-domain-model-approvals.md`, `01-domain-model-proposed-additions.md` (`CompanyMembership`, `FileAsset`, `CategoryRequest`).

Entities: `Company`, `CompanyType`, `CompanyDocument`, `CompanyBadge`, `ServiceArea`, `CompanyMembership`, `CompanyApprovalReview`, `BrandRequest`, `CategoryRequest`, `Brand`, `Category`, `FileAsset`, `Review`, `Product`, `SellerOffer`.

Two halves: **public reads** (`/companies/*`, anonymous) and **own-profile operations** (`/vendor/*`, company context resolved from membership — INV-02, INV-03).

Shared DTOs:

- `CompanySummaryDto` — `{ id, slug, nameAr, nameEn, logoUrl?, companyType: { id, nameAr, nameEn }, badges: string[], rating: { average, count }, isVerified, serviceAreas?: string[] }`
- `CompanyDetailDto` — `CompanySummaryDto` + `{ descriptionAr, descriptionEn, status, approvedAt?, address: AddressDto, contact: { phone, email, website? }, workingHours?, productCount, shipsNationwide }`
- `DocumentDto` — `{ id, type, fileName, fileAssetId, status: "Pending"\|"Verified"\|"Rejected", rejectionReason?, uploadedAt, expiresAt? }`
- `ApplicationStatusDto` — `{ companyId, status, submittedAt?, reviewedAt?, reviewerNoteAr?, reviewerNoteEn?, requiredDocuments: string[], missingFields: string[], nextAction }`

---

#### `GET /companies`

| Field | Value |
|---|---|
| Purpose | List public companies (vendors/service providers) |
| Access | `anonymous` |
| Request | query `q?`, `companyTypeId?`, `cityId?` / `serviceAreaId?`, `badge?` (repeatable), `verifiedOnly?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<CompanySummaryDto>` |
| Status codes | `200`, `400` |
| Error codes | `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset, default `rating_desc`; sort `rating`, `name`, `newest`, `productCount` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Company`, `CompanyType`, `CompanyBadge`, `ServiceArea`, `Review` (aggregate) |
| INV / RACE | INV-08 semantics applied to companies: only `Approved` companies are public; `Suspended`/`Archived` return `404` |

Notes: public payload must not expose `taxId`, `commercialRegister`, bank details, document status or internal reviewer notes — that whole surface is vendor/admin only.

---

#### `GET /companies/:id`

| Field | Value |
|---|---|
| Purpose | Company profile |
| Access | `anonymous` |
| Request | path `id` (uuid or slug) |
| Response | `200 CompanyDetailDto` |
| Status codes | `200`, `404` |
| Error codes | `NOT_FOUND` |
| Page / sort / filter | n/a |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Company`, `CompanyType`, `CompanyBadge`, `ServiceArea`, `Review`, `Product` (count) |
| INV / RACE | only `Approved`; a `Suspended` company profile is `404` publicly while its historical orders stay readable to their owners (INV-02) |

---

#### `GET /companies/:id/products`

| Field | Value |
|---|---|
| Purpose | Company catalog |
| Access | `anonymous` |
| Request | same filter/sort/cursor surface as `GET /brands/:id/products`, plus `categoryId?` |
| Response | `200 CursorPage<ProductCardDto>` |
| Status codes | `200`, `400`, `404` |
| Error codes | `NOT_FOUND`, `INVALID_FILTER`, `INVALID_SORT`, `INVALID_CURSOR` |
| Page / sort / filter | cursor, `limit` ≤ 48; sort `newest`, `price_asc`, `price_desc`, `rating` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Product`, `SellerOffer`, `Inventory`, `Company` |
| INV / RACE | **INV-13** (one active offer per variant+company), INV-08, RACE-10 |

Notes: products are filtered to those where **this company** has an active `SellerOffer` — not all products mentioning the company. Price shown is this company's offer price, not the platform minimum.

---

#### `GET /companies/:id/reviews`

| Field | Value |
|---|---|
| Purpose | Company reviews (service/fulfilment quality) |
| Access | `anonymous` |
| Request | query `rating?`, `sort`, `cursor`, `limit` |
| Response | `200 CursorPage<CompanyReviewDto>` — `{ id, rating, body?, authorDisplayName, orderRef?, createdAt, vendorReply? }` + `summary` |
| Status codes | `200`, `400`, `404` |
| Error codes | `NOT_FOUND`, `INVALID_SORT`, `INVALID_CURSOR` |
| Page / sort / filter | cursor, sort `newest` (default), `rating_desc`, `rating_asc` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Review` (company dimension), `Company` |
| INV / RACE | INV-63 family; **no unverified reviews** exist, so public average is trustworthy |

Notes: distinct from product reviews — the same delivered order can produce one product review and one company review. `orderRef` is a masked reference, never the full order id of another customer.

---

#### `GET /vendor/profile`

| Field | Value |
|---|---|
| Purpose | Own company profile (full, including application state) |
| Access | `vendor` (`vendor.owner`/`vendor.manager`/`vendor.staff`) |
| Request | none |
| Response | `200 VendorCompanyDto` — `CompanyDetailDto` + `{ status, application: ApplicationStatusDto, documents: DocumentDto[], members: MemberDto[], sellingPaused: bool, subscription?: TBD(FEATURE-GATED, OD-01) }` |
| Status codes | `200`, `401`, `403`, `404` |
| Error codes | `UNAUTHORIZED`, `MEMBERSHIP_REQUIRED`, `NOT_FOUND` |
| Page / sort / filter | n/a |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Company`, `CompanyDocument`, `CompanyApprovalReview`, `CompanyMembership`, `CompanyBadge`, `ServiceArea` |
| INV / RACE | **INV-02, INV-03** — company from membership; RACE-18 (revoked membership → `403`) |

Notes: readable in every status including `Draft`, `Rejected`, `Suspended` — the vendor must be able to see why. This is the only place the vendor sees reviewer notes.

---

#### `PATCH /vendor/profile`

| Field | Value |
|---|---|
| Purpose | Update own company profile |
| Access | `vendor` (`owner`, `manager`) |
| Request | `UpdateVendorProfileRequest` — `nameAr?`, `nameEn?`, `descriptionAr?`, `descriptionEn?`, `logoFileAssetId?`, `coverFileAssetId?`, `phone?`, `email?`, `website?`, `address?`, `workingHours?`, `serviceAreaIds?`, `companyTypeId?` |
| Response | `200 VendorCompanyDto` + `ETag` |
| Status codes | `200`, `400`, `403`, `409`, `412`, `428` |
| Error codes | `VALIDATION_ERROR`, `COMPANY_NOT_ACTIVE` (suspended/archived), `CONCURRENCY_CONFLICT`, `PRECONDITION_REQUIRED`, `ILLEGAL_STATE_TRANSITION` (a field locked while `PendingReview`) |
| Page / sort / filter | n/a |
| Idempotency | naturally idempotent |
| Transitions | `Draft`/`ChangesRequested` → stays (edit); **`PendingReview` → `Draft`**? No — see notes. Any name/description change while `Approved` creates a `CompanyApprovalReview` revision request, company stays `Approved` |
| Entities touched | `Company`, `ServiceArea` (link), `FileAsset` (link), `AuditLog` |
| INV / RACE | INV-02, INV-03, INV-04 (owner-only fields), RACE-18 |

Notes and the deliberate rule: while `PendingReview` the profile is **locked** except for documents (`409 ILLEGAL_STATE_TRANSITION`) so a reviewer never approves a moving target. A change to legal identity fields (`nameAr/En`, `taxId`, `commercialRegister`) after approval requires re-review and is documented in `02-proposed-additions.md`; updating it here only stages the change and returns `status: "Approved"` with `pendingReviewChange: true`. Company type, tax id and register number are **not** patchable here — they need re-verification; the route accepts them only in `Draft`/`ChangesRequested`.

---

#### `POST /vendor/documents`

| Field | Value |
|---|---|
| Purpose | Submit required company documents |
| Access | `vendor` (`owner`, `manager`) |
| Request | `SubmitDocumentRequest` — `type: "CommercialRegister"\|"TaxCard"\|"NationalId"\|"VendorAgreement"\|"Other"`, `fileAssetId`, `expiresAt?` |
| Response | `201 DocumentDto` |
| Status codes | `201`, `400`, `403`, `409`, `413`, `415` |
| Error codes | `VALIDATION_ERROR`, `COMPANY_NOT_ACTIVE`, `DOCUMENT_REQUIRED` (unsupported type for the company type), `PAYLOAD_TOO_LARGE`, `UNSUPPORTED_MEDIA_TYPE` |
| Page / sort / filter | n/a |
| Idempotency | unique `(companyId, type, fileAssetId)`; a re-upload of the same file returns the existing row |
| Transitions | `CompanyDocument`: `— → Pending`; if the company was `Rejected`/`ChangesRequested`, an upload does **not** resubmit the application (that is `POST /vendor/application`) |
| Entities touched | `CompanyDocument`, `FileAsset`, `AuditLog` |
| INV / RACE | INV-02; documents are never public (OD-25) |

Notes: the `fileAssetId` must belong to the caller's company and purpose `CompanyDocument`, otherwise `400 VALIDATION_ERROR` — this stops a vendor attaching another vendor's file. Replacing a `Verified` document sets the new one to `Pending` and keeps the old row (history is never deleted, OD-21).

---

#### `POST /vendor/application`

| Field | Value |
|---|---|
| Purpose | Submit or resubmit the company application |
| Access | `vendor` (`owner` only) |
| Request | `SubmitApplicationRequest` — `confirmAccuracy: true`, `acceptedAgreementVersion` (**TBD(OD-04)** — the agreement text is legal policy; the field is required only once an approved version exists) |
| Response | `200 ApplicationStatusDto` |
| Status codes | `200`, `400`, `403`, `409` |
| Error codes | `VALIDATION_ERROR`, `DOCUMENT_REQUIRED`, `APPLICATION_ALREADY_SUBMITTED`, `ILLEGAL_STATE_TRANSITION`, `POLICY_TBD` (agreement not approved) |
| Page / sort / filter | n/a |
| Idempotency | Idempotent while `PendingReview` → returns current status with `200`; **not** a new submission |
| Transitions | `Company`: `Draft → PendingReview`; `ChangesRequested → PendingReview`; `Rejected → Draft → PendingReview` (**via reopen**, two steps, see notes); creates `CompanyApprovalReview` revision |
| Entities touched | `Company`, `CompanyApprovalReview`, `CompanyDocument`, `AuditLog`, `Notification` |
| INV / RACE | INV-02, INV-04; approval itself is `/admin/companies/:id/approve` (see `contracts/admin.md`) |

Notes: `Rejected → PendingReview` is **not** a legal transition in `01-status-machines.md` §11 — a rejected applicant must first `Reopen` to `Draft`. Since the registry has no reopen route (flagged in `02-proposed-additions.md`), v1 semantics: this call performs `Rejected → Draft → PendingReview` as one audited operation with a new revision, and the status machine document must be amended (recorded in the Phase 2 handoff). `Draft` with missing documents → `409 DOCUMENT_REQUIRED` listing exactly the missing types in `missingFields`.

---

#### `POST /vendor/brand-requests`

| Field | Value |
|---|---|
| Purpose | Request a brand that does not exist |
| Access | `vendor` |
| Request | `CreateBrandRequest` — `nameAr`, `nameEn`, `logoFileAssetId?`, `website?`, `note?` |
| Response | `201 BrandRequestDto` — `{ id, nameAr, nameEn, status: "Pending", createdAt }` |
| Status codes | `201`, `400`, `403`, `409` |
| Error codes | `VALIDATION_ERROR` (both languages required), `DUPLICATE_BRAND` (an existing brand matches the normalized name — return the existing `brandId` in `detail`), `COMPANY_NOT_ACTIVE` |
| Page / sort / filter | n/a |
| Idempotency | Unique `(companyId, normalized(nameEn))` among `Pending`; a repeat returns the existing request with `200` |
| Transitions | `BrandRequest`: `— → Pending` |
| Entities touched | `BrandRequest`, `Brand` (duplicate check), `FileAsset`, `AuditLog` |
| INV / RACE | INV-01; approval creates the `Brand` (`contracts/admin.md`) |

---

#### `POST /vendor/category-requests`

| Field | Value |
|---|---|
| Purpose | Request a new category |
| Access | `vendor` |
| Request | `CreateCategoryRequest` — `nameAr`, `nameEn`, `parentCategoryId?`, `iconFileAssetId?`, `note?` |
| Response | `201 CategoryRequestDto` — `{ id, nameAr, nameEn, parentCategoryId?, status: "Pending", createdAt }` |
| Status codes | `201`, `400`, `403`, `409` |
| Error codes | `VALIDATION_ERROR`, `DUPLICATE_CATEGORY` (same normalized name under the same parent; returns the existing `categoryId`), `COMPANY_NOT_ACTIVE`, `NOT_FOUND` (parent) |
| Page / sort / filter | n/a |
| Idempotency | Unique `(companyId, parentId, normalized(nameEn))` among `Pending`; repeat → existing row, `200` |
| Transitions | `CategoryRequest`: `— → Pending` |
| Entities touched | `CategoryRequest`, `Category`, `FileAsset`, `AuditLog` |
| INV / RACE | INV-01 |

Notes: `CategoryRequest` is an OD-29 addition; the spec's registry had the route but no entity. Depth is bounded (max 4) — a deeper request returns `400 VALIDATION_ERROR`.

---

#### `PATCH /vendor/selling-status`

| Field | Value |
|---|---|
| Purpose | Pause or resume sales |
| Access | `vendor` (`owner`, `manager`) |
| Request | `SetSellingStatusRequest` — `paused: bool`, `reason?` (required when `paused = true`), `resumeAt?` |
| Response | `200 { sellingPaused, pausedAt?, reason?, affectedOffers }` + `ETag` |
| Status codes | `200`, `400`, `403`, `409`, `412`, `428` |
| Error codes | `VALIDATION_ERROR`, `COMPANY_NOT_ACTIVE` (must be `Approved` to sell), `CONCURRENCY_CONFLICT`, `PRECONDITION_REQUIRED` |
| Page / sort / filter | n/a |
| Idempotency | Idempotent (setting the current value → `200`, no state change) |
| Transitions | `Company`: `Approved → Approved` with `SellingPaused = true` (an attribute, **not** the `CompanyStatus`; the status machine is not violated); pausing an approved company does not suspend it |
| Entities touched | `Company`, `SellerOffer` (offers hidden from sale, not archived), `InventoryReservation` (existing holds honoured), `AuditLog` |
| INV / RACE | INV-02, INV-03; a paused company's items in a cart must be rejected at checkout with `CART_ITEM_UNAVAILABLE` (RACE-10) |

Notes: explicit design decision — pause is a **selling flag**, not a status transition, because a vendor-initiated pause must be reversible without admin involvement while admin `Suspend` is a policy action. Existing customer orders continue to fulfilment; only new sales stop. `affectedOffers` is a count, not a list (the offers are visible via `GET /vendor/offers`).

---

## Implemented notes (S2)

Shipped 2026-12-08 in slice S2. The 11 routes exist exactly as specified above; these are the
points where the implementation is narrower than the contract text, and why.

| Point | Implementation | Why |
|---|---|---|
| `CompanyDetailDto.address` | three names — `{ governorate, city, district }` | S1's `Address` entity is a **user** address; a company address is stored on `companies` as three area names until the address book gains company rows (S5). There is no `AddressDto` reuse because the shapes are not the same. |
| `productCount` | always `0` | `Product`/`SellerOffer` arrive in S3/S5; a computed count would be a lie today. |
| `getById` | accepts a company **id or slug** | The route is `GET /companies/:id`; a slug is accepted because public links use it. A non-approved company answers `404` with the same body as a missing one. |
| `GET /companies` filters | `companyTypeId`, `governorate`, `q`, page/sort only | The remaining documented filters depend on S5 selling data. |
| `PATCH /vendor/profile` on a suspended company | `403 COMPANY_NOT_ACTIVE` | Reading stays `200` so the vendor can see the status and the reason. |
| `POST /vendor/documents` with a file that is not a company document of the caller's company | `400 VALIDATION_ERROR` | A foreign file must not confirm that the file exists elsewhere (INV-02). |
| `POST /vendor/application` on a `Rejected` company | `409 ILLEGAL_STATE_TRANSITION` | A-1/PA-03: `POST /vendor/application/reopen` performs `Rejected → Draft`, then submit. The state machine answers before the document set. |
| `GET /companies/:id/products` | not part of S2 | It belongs to S3 (the catalog owns products). |
