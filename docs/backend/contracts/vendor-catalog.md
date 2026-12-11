# Contract — Vendor products, offers & inventory (11 routes)

**S4 implementation note (2026-12-10).** Five of these routes are live (`GET/POST /vendor/products`, `PATCH /vendor/products/:id`, `import/preview`, `import/confirm`); offers and inventory are S5. Divergences: (1) price, compare-at price, min-order quantity and initial quantity in a create/update body answer `400 OFFERS_NOT_AVAILABLE` instead of writing an offer — there is no `SellerOffer` row to write; (2) `POST /vendor/products/import/preview` carries the parsed rows (`rows[]`) plus a `fileAssetId` the caller must own, because no storage provider exists (OD-25); the per-row limits come from `Catalog:Import:MaxRows` (default 500, larger input `413`) and the preview is capped at 500 reported errors with `truncated: true`; (3) `import/confirm` answers `202` with `{ jobId, status, appliedRows, failedRows }` and is idempotent per job; (4) `offerCount` is always `0` until S5.

Owner modules: `01-domain-model-catalog.md`, `01-domain-model-sales.md`, `01-domain-model-approvals.md`, `01-domain-model-proposed-additions.md` (`ProductImportJob`, `InventoryReservation`).

Entities: `Product`, `ProductVariant`, `SellerOffer`, `Inventory`, `InventoryTransaction`, `InventoryReservation`, `ProductReviewRequest`, `ProductImportJob`, `Brand`, `Category`, `Attribute`, `AttributeValue`, `ProductMedia`, `FileAsset`, `Company`.

**Every route here resolves the company from the caller's `CompanyMembership`** (INV-02, INV-03): no route accepts `companyId`. Cross-company access returns `404`, never `403` (no existence leak).

Shared DTOs:

- `VendorProductDto` — `{ id, slug?, status, reviewStatus, nameAr, nameEn, brand, category, variantCount, offerCount, primaryImage, updatedAt, publishedAt?, rejectionReason?, hasPendingReview }`
- `VendorOfferDto` — `{ id, productId, variantId, sku, status: "Active"\|"Inactive"\|"Archived", price: MoneyDto, compareAtPrice?: MoneyDto, minOrderQuantity, maxOrderQuantity?, availableQuantity, reservedQuantity, lowStockThreshold?, updatedAt }`
- `InventoryRowDto` — `{ id, variantId, sku, offerId, quantityOnHand, quantityReserved, available, lowStockThreshold?, updatedAt, version }`

---

#### `GET /vendor/products`

| Field | Value |
|---|---|
| Purpose | List own catalog submissions |
| Access | `vendor` (`owner`, `manager`, `staff`) |
| Request | query `status?`, `reviewStatus?`, `categoryId?`, `brandId?`, `q?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<VendorProductDto>` |
| Status codes | `200`, `400`, `401`, `403` |
| Error codes | `UNAUTHORIZED`, `MEMBERSHIP_REQUIRED`, `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset, default `-updatedAt`; sort `updatedAt`, `createdAt`, `name`, `status` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Product`, `ProductVariant`, `SellerOffer`, `ProductReviewRequest`, `Brand`, `Category` |
| INV / RACE | INV-02, INV-07 |

Notes: this lists **products**, which are shared platform entities; the vendor sees only those it has contributed to or has an offer on. "Own" therefore means "products where this company has a variant/offer or a pending review request", not ownership of the `Product` row.

---

#### `POST /vendor/products`

| Field | Value |
|---|---|
| Purpose | Submit a new product |
| Access | `vendor` (`owner`, `manager`) |
| Request | `CreateVendorProductRequest` — `nameAr`, `nameEn`, `descriptionAr`, `descriptionEn`, `brandId`, `categoryId`, `attributes: [{ attributeId, valueId? , valueText? }]`, `variants: [{ sku, barcode?, attributes: { code: valueCode }, isDefault, price: MoneyDto, compareAtPrice?, minOrderQuantity, maxOrderQuantity?, initialQuantity? }]`, `media: [{ fileAssetId, altAr, altEn, isPrimary }]`, `submitForReview: bool` |
| Response | `201 VendorProductDto` + `Location`; `reviewStatus: "Pending"` when `submitForReview` is true |
| Status codes | `201`, `400`, `403`, `409`, `413` |
| Error codes | `VALIDATION_ERROR` (bilingual missing, unknown attribute, no variant, no image), `SKU_ALREADY_EXISTS`, `BARCODE_ALREADY_EXISTS`, `DUPLICATE_BRAND`/`NOT_FOUND` (brand), `COMPANY_NOT_ACTIVE`, `SELLING_PAUSED`, `PAYLOAD_TOO_LARGE` |
| Page / sort / filter | n/a |
| Idempotency | Not keyed in the registry; the `sku` unique constraint is the effective guard (a repeat fails `409 SKU_ALREADY_EXISTS`). Recommended: accept `Idempotency-Key` optionally (global §7) |
| Transitions | `Product`: `— → Draft`; with `submitForReview`: `ProductReviewRequest` `— → Pending`; `SellerOffer` `— → Inactive` (not publishable until approved, **INV-15**) |
| Entities touched | `Product`, `ProductVariant`, `ProductMedia`, `SellerOffer` (draft), `Inventory` (initial row, optional), `InventoryTransaction` (`InitialStock`), `ProductReviewRequest`, `Attribute`, `AttributeValue`, `FileAsset`, `AuditLog` |
| INV / RACE | **INV-10, INV-11, INV-12, INV-15**; RACE-01 (initial stock still must not go negative) |

Notes: a vendor cannot publish directly. `submitForReview: false` leaves a `Draft` only the vendor and admin can see. An **existing approved product** may be offered directly without review (business rule §5 of AGENTS.md) — that path is `POST /vendor/offers`, not this route. `initialQuantity` writes an `Inventory` row plus an `InitialStock` transaction in the same transaction (INV-17).

---

#### `PATCH /vendor/products/:id`

| Field | Value |
|---|---|
| Purpose | Submit product changes |
| Access | `vendor` (`owner`, `manager`) |
| Request | `UpdateVendorProductRequest` — same fields as create, all optional, plus `submitForReview?: bool` |
| Response | `200 VendorProductDto` + `ETag` |
| Status codes | `200`, `400`, `403`, `404`, `409`, `412`, `428` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND` (not this company's product), `REVIEW_REQUIRED` (shared specification media change on a published product), `CONCURRENCY_CONFLICT`, `PRECONDITION_REQUIRED`, `ILLEGAL_STATE_TRANSITION` |
| Page / sort / filter | n/a |
| Idempotency | naturally idempotent |
| Transitions | vendor-editable fields (own offer price, own media) apply immediately; **shared fields** (name, description, brand, category, shared attributes, shared media) create a `ProductReviewRequest` revision and, if the product is `Published`, the product stays published with the old values until approval |
| Entities touched | `Product`, `ProductVariant`, `ProductMedia`, `ProductReviewRequest`, `AuditLog` |
| INV / RACE | **INV-15** (no publish of a new product / changed shared spec without approval), INV-32 (historical order snapshots unaffected), RACE-10 |

Notes: the split between "own" and "shared" fields is the core of the shared-catalog model and must be one server-side field classification, not a handler-by-handler decision. Attempting to change a shared field on a `Published` product without `submitForReview: true` returns `409 REVIEW_REQUIRED`. A `Pending` review cannot be edited in place — the vendor must `withdraw` it (proposed route) or wait.

---

#### `POST /vendor/products/import/preview`

| Field | Value |
|---|---|
| Purpose | Validate and preview a bulk import |
| Access | `vendor` (`owner`, `manager`) |
| Request | `PreviewImportRequest` — `format: "Csv"\|"Xlsx"`, `fileAssetId`, `mapping?: { [sourceColumn]: targetField }`, `dryRun: true` |
| Response | `201 ImportPreviewDto` — `{ jobId, status: "Validated"\|"Invalid", totalRows, validRows, invalidRows, errors: [{ row, column, code, messageAr, messageEn }], sample: ImportRowPreview[] }` |
| Status codes | `201`, `400`, `403`, `413`, `415`, `422` |
| Error codes | `VALIDATION_ERROR`, `IMPORT_VALIDATION_FAILED` (unparseable file), `PAYLOAD_TOO_LARGE` (row/size cap), `UNSUPPORTED_MEDIA_TYPE`, `COMPANY_NOT_ACTIVE` |
| Page / sort / filter | n/a (errors are capped at 500 with `truncated: true`) |
| Idempotency | A preview is side-effect-free except the job row; re-previewing the same `fileAssetId` reuses the stored job (`200`) |
| Transitions | `ProductImportJob`: `— → Validated` or `— → Invalid` |
| Entities touched | `ProductImportJob`, `FileAsset`, `Attribute`, `Brand`, `Category`, `ProductVariant` (conflict check only) |
| INV / RACE | INV-11 (SKU uniqueness checked here and re-checked at confirm), INV-15 |

Notes: the preview **never** writes products. Row limits (`maxRows`, `maxBytes`) are configuration. `mapping` is echoed back in the job so confirm can reuse it. This is where OD-44 matters: variant attributes arrive as `code: valueCode` pairs and must validate against `CategoryAttribute`.

---

#### `POST /vendor/products/import/confirm`

| Field | Value |
|---|---|
| Purpose | Confirm an import (apply the validated job) |
| Access | `vendor` (`owner`, `manager`) |
| Request | `ConfirmImportRequest` — `jobId`, `submitForReview?: bool` (default `true`) |
| Response | `202 Accepted` — `{ jobId, status: "Processing" }`; poll `GET /vendor/products/import/{jobId}` (proposed route) |
| Status codes | `202`, `400`, `403`, `404`, `409`, `412` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `IMPORT_VALIDATION_FAILED` (job not in `Validated`), `CONFLICT` (job already confirmed), `CONCURRENCY_CONFLICT` |
| Page / sort / filter | n/a |
| Idempotency | **Required by design**: a second confirm of the same `jobId` returns the same `202` and does not re-import (`ProductImportJob` `Validated → Processing` conditional update) |
| Transitions | `ProductImportJob`: `Validated → Processing → Completed`/`Failed`; created products `— → Draft` with `ProductReviewRequest` `— → Pending` |
| Entities touched | `ProductImportJob`, `Product`, `ProductVariant`, `SellerOffer` (draft), `Inventory`, `ProductReviewRequest`, `AuditLog`, `Notification` |
| INV / RACE | INV-11 (SKU collisions at apply time → row-level failure, other rows commit), INV-15, INV-17 |

Notes: batch semantics are **per-row**: a row failing at apply time is reported and skipped; the job finishes `Completed` with `failedRows > 0` rather than rolling back the whole import. That choice is deliberate (a 900-row import must not be all-or-nothing) and must be documented in the job's `errors[]`.

---

#### `GET /vendor/offers`

| Field | Value |
|---|---|
| Purpose | List own offers |
| Access | `vendor` (`owner`, `manager`, `staff`) |
| Request | query `status?` (`Active`/`Inactive`/`Archived`; default excludes `Archived`), `productId?`, `variantId?`, `lowStockOnly?`, `q?` (sku/name), `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<VendorOfferDto>` |
| Status codes | `200`, `400`, `403` |
| Error codes | `MEMBERSHIP_REQUIRED`, `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset, default `-updatedAt`; sort `updatedAt`, `price`, `available`, `sku` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `SellerOffer`, `Inventory`, `ProductVariant`, `Product` |
| INV / RACE | INV-02, INV-07, INV-13 |

---

#### `POST /vendor/offers`

| Field | Value |
|---|---|
| Purpose | Create a seller offer |
| Access | `vendor` (`owner`, `manager`) |
| Request | `CreateOfferRequest` — `productId`, `variantId`, `price: MoneyDto`, `compareAtPrice?: MoneyDto`, `minOrderQuantity`, `maxOrderQuantity?`, `initialQuantity?`, `lowStockThreshold?`, `deliveryEstimateDays?: { min, max }`, `publish: bool` |
| Response | `201 VendorOfferDto` + `Location` |
| Status codes | `201`, `400`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR` (`compareAtPrice <= price`, `minOrderQuantity < 1`, wrong currency), `NOT_FOUND` (product/variant), `PRODUCT_NOT_PUBLISHED` (cannot offer on a non-published product), `REVIEW_REQUIRED` (new product not yet approved), `CONFLICT` (offer already exists for variant+company), `COMPANY_NOT_ACTIVE`, `SELLING_PAUSED` |
| Page / sort / filter | n/a |
| Idempotency | Unique `(variantId, companyId)` among non-archived (INV-13) — a retry returns `409 CONFLICT` with the existing `offerId` in `detail` |
| Transitions | `SellerOffer`: `— → Active` (when `publish`) or `— → Inactive`; `Inventory` created with `InitialStock` transaction |
| Entities touched | `SellerOffer`, `Inventory`, `InventoryTransaction`, `ProductVariant`, `AuditLog` |
| INV / RACE | **INV-13, INV-14, INV-15, INV-16, INV-17**; RACE-01/RACE-11 (stock can never go negative) |

Notes: this is the direct-publish path for **approved existing products** (AGENTS.md §5). Offering on a `Draft` product is impossible regardless of approval state. `initialQuantity` is optional; without it the offer is `Active` with zero stock, which is legal and surfaces as "out of stock".

---

#### `PATCH /vendor/offers/:id`

| Field | Value |
|---|---|
| Purpose | Update own offer (price, limits, availability) |
| Access | `vendor` (`owner`, `manager`) |
| Request | `UpdateOfferRequest` — any of `price`, `compareAtPrice`, `minOrderQuantity`, `maxOrderQuantity`, `status: "Active"\|"Inactive"`, `lowStockThreshold`, `deliveryEstimateDays` |
| Response | `200 VendorOfferDto` + `ETag` |
| Status codes | `200`, `400`, `403`, `404`, `409`, `412`, `428` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `CONFLICT` (archived offer is immutable — `ILLEGAL_STATE_TRANSITION` for status changes), `CONCURRENCY_CONFLICT`, `PRECONDITION_REQUIRED`, `SELLING_PAUSED` |
| Page / sort / filter | n/a |
| Idempotency | naturally idempotent |
| Transitions | `SellerOffer`: `Active ↔ Inactive` only; archived is terminal. A price change does not touch existing carts, which fail at checkout with `409 PRICE_CHANGED` (RACE-09) |
| Entities touched | `SellerOffer`, `AuditLog` |
| INV / RACE | INV-14, INV-02; **RACE-09** (cart price drift), RACE-10 (offer deactivated mid-checkout) |

Notes: `If-Match` required (global §8) because a price change races with checkout and cart display. Quantity is **not** updatable here — stock changes go through `/vendor/inventory/:id` so every change has an `InventoryTransaction` (INV-17). Attempting `quantityOnHand` here returns `400 VALIDATION_ERROR`.

---

#### `DELETE /vendor/offers/:id`

| Field | Value |
|---|---|
| Purpose | Archive own offer |
| Access | `vendor` (`owner`, `manager`) |
| Request | `ArchiveOfferRequest` — `reason?` |
| Response | `204 No Content` |
| Status codes | `204`, `403`, `404`, `409`, `412`, `428` |
| Error codes | `NOT_FOUND`, `CONFLICT` (already archived → `204` idempotently; open reservations → `409` with `detail = "ACTIVE_RESERVATIONS"`), `CONCURRENCY_CONFLICT`, `PRECONDITION_REQUIRED` |
| Page / sort / filter | n/a |
| Idempotency | Idempotent — archiving an archived offer is `204` |
| Transitions | `SellerOffer`: `Active`/`Inactive → Archived` (`ArchivedAt` set); the row is **never deleted** (OD-21) |
| Entities touched | `SellerOffer`, `InventoryReservation` (released if the caller forces), `AuditLog` |
| INV / RACE | **INV-21/OD-21** (no delete), INV-13 (archiving frees the variant+company slot for a new offer), RACE-10 |

Notes: `DELETE` is the registry's verb but the effect is archival — the contract states this explicitly so no client assumes the row disappears (order history references it forever). Archive with active reservations: default is to **refuse** (`409`) and let the vendor wait ≤ 15 min for expiry, or retry with `?force=true` (owner only), which releases Active reservations and records it.

---

#### `GET /vendor/inventory`

| Field | Value |
|---|---|
| Purpose | View own stock |
| Access | `vendor` (`owner`, `manager`, `staff`) |
| Request | query `productId?`, `variantId?`, `lowStockOnly?`, `outOfStockOnly?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<InventoryRowDto>` |
| Status codes | `200`, `400`, `403` |
| Error codes | `MEMBERSHIP_REQUIRED`, `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset, default `sku`; sort `sku`, `available`, `updatedAt` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Inventory`, `SellerOffer`, `ProductVariant`, `InventoryReservation` (active count) |
| INV / RACE | INV-02, INV-16 (`available` computed, never stored), INV-17 |

Notes: `available = quantityOnHand − quantityReserved` is computed in the query, never returned from a column. `version` powers `If-Match` on the next route.

---

#### `PATCH /vendor/inventory/:id`

| Field | Value |
|---|---|
| Purpose | Update own stock |
| Access | `vendor` (`owner`, `manager`) |
| Request | `UpdateInventoryRequest` — one of `setQuantity` (absolute, requires `reason`) or `adjustBy` (delta, requires `reason`), optional `lowStockThreshold`; `reason: "Received"\|"Correction"\|"Damaged"\|"Return"\|"Other"` + `note?` |
| Response | `200 InventoryRowDto` + `ETag`; `detail` carries the created `InventoryTransaction` id |
| Status codes | `200`, `400`, `403`, `404`, `409`, `412`, `428` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `STOCK_CORRECTION_BELOW_RESERVED` (would make `reserved > onHand`), `CONCURRENCY_CONFLICT`, `PRECONDITION_REQUIRED`, `SELLING_PAUSED` |
| Page / sort / filter | n/a |
| Idempotency | Not auto-keyed; `adjustBy` is **not** idempotent by design — a retry would double the delta, so the route accepts `Idempotency-Key` and Phase 5 should require it for `adjustBy` |
| Transitions | none on status; writes `Inventory.QuantityOnHand` and exactly one `InventoryTransaction` in the same transaction |
| Entities touched | `Inventory`, `InventoryTransaction`, `InventoryReservation` (read), `AuditLog`, `StockAlert` (trigger on `0 → >0`) |
| INV / RACE | **INV-16, INV-17, INV-11/RACE-11** — a correction below reserved is refused, never silently negative; RACE-01 must still hold under concurrent correction |

Notes: `setQuantity` is the dangerous form: it is allowed but always conditional on `newOnHand >= quantityReserved` (RACE-11) and always requires `reason`. There is **no** route to edit `quantityReserved` directly — reservations are only created by checkout and released by expiry/cancel/confirm (OD-43). Every change writes the row and the ledger together; a mismatch between them is a data defect, not an expected state.
