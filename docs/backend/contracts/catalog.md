# Contract — Catalog & products (13 routes)

Owner modules: `01-domain-model-catalog.md`, `01-domain-model-specifications.md`, `01-domain-model-compatibility.md`, `01-domain-model-sales.md`, `01-domain-model-support.md` (`Review`), `01-domain-model-proposed-additions.md` (`StockAlert`).

Entities: `Product`, `ProductVariant`, `Brand`, `Category`, `ProductMedia`, `Attribute`, `CategoryAttribute`, `AttributeValue`, `SellerOffer`, `Inventory`, `CompatibilityRule`, `ProductCompatibility`, `Review`, `Company`, `StockAlert`.

All read routes in this module are public unless stated. Filtering follows `02-catalog-filtering.md`; pagination for `GET /products`, `GET /search`, `GET /products/:id/reviews` is **cursor**, everything else offset (OD-20).

**S3 implementation note (2026-12-10).** The ten public reads of S3 are live: `GET /products`, `/products/:id`, `/products/:id/variants`, `/categories`, `/categories/:id/attributes`, `/brands`, `/brands/:id/products`, `/search`, `POST /products/compare` and `GET /companies/:id/products`. **S5 wiring (2026-12-10).** `priceFrom`/`priceTo`, `sellerCount`, `inStock` and `variants[].availableQuantity` now come from active offers of approved, unpaused companies (non-archived offers, active variants). `price_asc`/`price_desc` are enabled: they sort on the cheapest eligible offer, then on the product id, and a product with no offer sorts last. A product with no eligible offer still returns `priceFrom: null` and `inStock: false`. `MediaDto.url`, `BrandDto.logoUrl` and `CategoryTreeDto.iconUrl` stay `null` while no storage provider is configured (ADR-12/OD-25). `attribute.group` is always `null` (no column in the approved schema). Facets are not returned: the `GET /products` response is `CursorPage<ProductCardDto>`, which has no facets field.

**S4 implementation note (2026-12-10).** `POST /compatibility/check` is live and reads published `compatibility_rules` only: a pair without a published rule in its effective window returns `200 { result: "Unknown", conditions: [], evidence: null }`; `Conditional` carries both condition texts; a product against itself is `400`, an unknown or unpublished product is `404`. No route writes a rule or the `product_compatibility` projection in this slice (INV-19).

Shared DTOs:

- `ProductCardDto` — `{ id, slug, nameAr, nameEn, brand: { id, nameAr, nameEn }, category: { id, nameAr, nameEn, slug }, primaryImage: MediaDto?, priceFrom: MoneyDto, priceTo: MoneyDto?, currency, inStock: bool, rating: { average, count }, badges: string[], sellerCount }`
- `MoneyDto` — `{ amount, currency }` (decimal(18,2), §11 of the global contract)
- `MediaDto` — `{ id, url, altAr, altEn, isPrimary, sortOrder, width, height }` (`url` is a signed, short-lived read URL)
- `OfferSummaryDto` — `{ id, company: CompanySummaryDto, price: MoneyDto, compareAtPrice?: MoneyDto, minOrderQuantity, maxOrderQuantity?, availableQuantity, isDefaultSeller: bool, deliveryEstimateDays?: { min, max }, rating }`
- `ReviewDto` — `{ id, rating, title?, body?, author: { displayName, verifiedPurchase: true }, createdAt, vendorReply?: { body, createdAt } }`

---

#### `GET /products`

| Field | Value |
|---|---|
| Purpose | Browse and filter the catalog |
| Access | `anonymous`; `customer` adds nothing to the payload (no per-user personalisation in v1) |
| Request | query: `q?` (≤120), `categoryId?` (includes descendants), `brandId?` (repeatable), `companyId?`, `minPrice?`, `maxPrice?`, `inStock?`, `rating?`, `attr.<code>=<value>` (repeatable, OD-44 — see filtering contract), `sort`, `cursor`, `limit` |
| Response | `200 CursorPage<ProductCardDto>` |
| Status codes | `200`, `400`, `429` |
| Error codes | `VALIDATION_ERROR`, `INVALID_FILTER`, `INVALID_SORT`, `INVALID_CURSOR`, `RATE_LIMITED` |
| Page / sort / filter | cursor, `limit` ≤ 48 default 24; sort `relevance` (default when `q`), `newest`, `price_asc`, `price_desc`, `rating`, `relevance` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Product`, `ProductVariant`, `SellerOffer`, `Inventory`, `Brand`, `Category`, `ProductMedia`, `Review` (aggregate rating, read) |
| INV / RACE | **INV-08, INV-10** — only `Published`, non-archived products with ≥1 active offer; `Product.Compatibility` untouched |

Notes: `priceFrom/priceTo` is computed from active offers (`SellerOffer.Price`), never cached in a column. A product with no active offer is listed with `inStock=false` and is deprioritised, not hidden — hiding it breaks shared-URL navigation.

---

#### `GET /products/:id`

| Field | Value |
|---|---|
| Purpose | Product details |
| Access | `anonymous` |
| Request | path `id` (uuid or slug — both accepted, opaque) |
| Response | `200 ProductDetailDto` — `ProductCardDto` + `descriptionAr/En`, `attributes: [{ attributeId, code, nameAr, nameEn, group?, values: [{ valueId, code, valueAr, valueEn }] }]`, `variants: VariantDto[]`, `defaultOffer?: OfferSummaryDto`, `media: MediaDto[]`, `specifications`, `warrantySummary?: string` (**TBD(OD-04)**), `reviewSummary` |
| Status codes | `200`, `404` |
| Error codes | `NOT_FOUND` |
| Page / sort / filter | n/a (variants inline ≤ 100; use `/variants` beyond that) |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Product`, `ProductVariant`, `ProductMedia`, `SellerOffer`, `Inventory`, `Category`, `Brand`, `Attribute`, `CategoryAttribute`, `AttributeValue`, `Review` |
| INV / RACE | INV-08, INV-10, INV-12 (one default variant, one primary image) |

Notes: a `Draft`/`Rejected`/archived product is `404` for everyone except admin (INV-08). The **default seller** is resolved by the documented rule (highest-rated eligible, available; tie-break: lowest price, then earliest `ApprovedAt`), and is returned as `defaultOffer`; the rule lives in one domain service.

---

#### `GET /products/:id/variants`

| Field | Value |
|---|---|
| Purpose | Product variants |
| Access | `anonymous` |
| Request | query `inStock?`, `attributeValueIds?` (repeatable) |
| Response | `200 VariantDto[]` — `{ id, sku, barcode?, nameAr, nameEn, attributes: [{ code, valueCode, valueAr, valueEn }], priceFrom?: MoneyDto, availableQuantity, isDefault, media: MediaDto[] }` |
| Status codes | `200`, `400`, `404` |
| Error codes | `NOT_FOUND`, `INVALID_FILTER` |
| Page / sort / filter | offset, `pageSize` ≤ 100 (a product with more than 100 variants is a modelling smell — flagged in the domain doc) |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `ProductVariant`, `SellerOffer`, `Inventory`, `ProductMedia` |
| INV / RACE | INV-11, INV-12, INV-16 (available is computed) |

Notes: `attributes` is the OD-44 jsonb projection — **the contract exposes a stable array shape regardless of storage**; `code`/`valueCode` are the filter keys.

---

#### `GET /products/:id/offers`

| Field | Value |
|---|---|
| Purpose | Seller offers for the product (buy-box style list) |
| Access | `anonymous` |
| Request | query `inStock?`, `companyId?`, `cityId?` (service area), `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<OfferSummaryDto & { shipping?: ShippingEstimateDto }>` |
| Status codes | `200`, `400`, `404` |
| Error codes | `NOT_FOUND`, `INVALID_SORT`, `INVALID_FILTER` |
| Page / sort / filter | offset, default `price_asc`; sort `price_asc`, `price_desc`, `rating`, `newest` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `SellerOffer`, `Company`, `Inventory`, `ServiceArea`, `ShippingRate` (estimate only) |
| INV / RACE | INV-13, INV-16, INV-24; archived/suspended-company offers excluded (INV-08, RACE-10) |

Notes: at most **one** active offer per `(variant, company)` (INV-13), so the list is per company, not per variant. A suspended company's offers are excluded with no placeholder row.

---

#### `GET /products/:id/reviews`

| Field | Value |
|---|---|
| Purpose | Product reviews |
| Access | `anonymous` |
| Request | query `rating?`, `sort`, `cursor`, `limit`, `withMedia?` |
| Response | `200 CursorPage<ReviewDto>` + `summary: { average, count, distribution: { 1..5 } }` |
| Status codes | `200`, `400`, `404` |
| Error codes | `NOT_FOUND`, `INVALID_SORT`, `INVALID_CURSOR` |
| Page / sort / filter | cursor, sort `newest` (default), `rating_desc`, `rating_asc`, `helpful` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Review`, `OrderItem` (verified-purchase flag only), `Company` (reply) |
| INV / RACE | INV-63 — only verified reviews exist, so no moderation queue leaks here |

---

#### `POST /products/:id/stock-alerts`

| Field | Value |
|---|---|
| Purpose | Request an availability notification |
| Access | `customer` (or `anonymous` with a verified email — **not supported in v1**: requires identity so consent is provable, `401`) |
| Request | `CreateStockAlertRequest` — `variantId?` (`null` = any variant), `notifyEmail?` (defaults to account email) |
| Response | `201 StockAlertDto` — `{ id, productId, variantId?, status: "Active", createdAt }` |
| Status codes | `201`, `400`, `401`, `404`, `409`, `429` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND` (product/variant), `CONFLICT` (already active for this product/variant), `RATE_LIMITED` |
| Page / sort / filter | n/a |
| Idempotency | Unique `(userId, productId, variantId)` among `Active` rows — a repeat returns the existing alert with `200` |
| Transitions | `StockAlert`: `— → Active` |
| Entities touched | `StockAlert`, `Inventory` (read, to decide "already available") |
| INV / RACE | INV-16; consent/retention for the email channel is **TBD(OD-04)** |

Notes: if the item is already in stock the route returns `409 CONFLICT` with `detail = "IN_STOCK"` rather than creating a useless alert. `StockAlert` is an OD-29 addition — see `02-proposed-additions.md` for the list/delete routes the frontend also needs.

---

#### `GET /categories`

| Field | Value |
|---|---|
| Purpose | Category hierarchy |
| Access | `anonymous` |
| Request | query `parentId?` (omit = roots), `depth?` (1–4, default 1), `includeCounts?` |
| Response | `200 CategoryTreeDto[]` — `{ id, slug, nameAr, nameEn, parentId?, iconUrl?, productCount, children: [] }` |
| Status codes | `200`, `400` |
| Error codes | `VALIDATION_ERROR` |
| Page / sort / filter | not paginated by design (a category tree is bounded); `depth` is the limiter |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Category`, `Product` (counts) |
| INV / RACE | INV-08 (archived categories excluded) |

---

#### `GET /categories/:id/attributes`

| Field | Value |
|---|---|
| Purpose | Attributes usable in a category (for filters and product forms) |
| Access | `anonymous` |
| Request | path `id`; query `includeValues?` (default `true`), `group?` |
| Response | `200 CategoryAttributeDto[]` — `{ attributeId, code, nameAr, nameEn, dataType: "Text"\|"Number"\|"Enum"\|"Boolean", unit?, isFilterable, isRequired, isVariantAxis, group?, values?: [{ id, code, valueAr, valueEn }] }` |
| Status codes | `200`, `404` |
| Error codes | `NOT_FOUND` |
| Page / sort / filter | not paginated (bounded per category) |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Category`, `CategoryAttribute`, `Attribute`, `AttributeValue` |
| INV / RACE | — |

Notes: `isFilterable` is exactly what `02-catalog-filtering.md` allows in `attr.<code>`. This route is the contract's source of truth for facets; the filtering doc must not list a filterable code that this route does not return.

---

#### `GET /brands`

| Field | Value |
|---|---|
| Purpose | List brands |
| Access | `anonymous` |
| Request | query `q?`, `letter?` (A–Z / Arabic initial), `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<BrandDto>` — `{ id, slug, nameAr, nameEn, logoUrl?, productCount, isVerified }` |
| Status codes | `200`, `400` |
| Error codes | `INVALID_SORT`, `INVALID_FILTER` |
| Page / sort / filter | offset default 50; sort `name` (default, locale-aware), `productCount`, `newest` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Brand`, `Product` |
| INV / RACE | INV-08 |

---

#### `GET /brands/:id/products`

| Field | Value |
|---|---|
| Purpose | Brand catalog |
| Access | `anonymous` |
| Request | same filter/sort/cursor surface as `GET /products` minus `brandId` |
| Response | `200 CursorPage<ProductCardDto>` |
| Status codes | `200`, `400`, `404` |
| Error codes | `NOT_FOUND`, `INVALID_FILTER`, `INVALID_SORT`, `INVALID_CURSOR` |
| Page / sort / filter | cursor, `limit` ≤ 48 |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Product`, `Brand`, `SellerOffer`, `Inventory` |
| INV / RACE | INV-08, INV-10 |

Notes: kept as a distinct route for SEO-friendly URLs; it must produce **identical** result sets to `GET /products?brandId=:id`. Phase 5 implements both through one query object — a divergence is a bug.

---

#### `GET /search`

| Field | Value |
|---|---|
| Purpose | Search catalog (products, brands, categories) |
| Access | `anonymous` |
| Request | query `q` (required, 1–120), `type?: "product"\|"brand"\|"category"\|"all"` (default `all`), `categoryId?`, `minPrice?`, `maxPrice?`, `inStock?`, `attr.<code>`, `sort`, `cursor`, `limit` |
| Response | `200 SearchResultDto` — `{ products: CursorPage<ProductCardDto>, brands?: BrandDto[], categories?: CategoryTreeDto[], suggestions: string[], totalApprox }` |
| Status codes | `200`, `400`, `429` |
| Error codes | `VALIDATION_ERROR`, `INVALID_FILTER`, `INVALID_CURSOR`, `RATE_LIMITED` |
| Page / sort / filter | cursor per section; sort `relevance` only when `type=product`; `relevance` also accepts `newest`, `price_asc`, `price_desc` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Product`, `ProductVariant`, `Brand`, `Category`, `AttributeValue`, `SellerOffer` |
| INV / RACE | INV-08, INV-10 |

Notes: `totalApprox` is explicitly approximate (trigram/FTS estimate) and must not be used as a pagination total. Arabic normalization (alef/hamza/taa-marbuta, diacritics, tatweel) is **OD-28**, Phase 3 — the contract only fixes that `q` is normalized server-side and that both languages match. `q` shorter than 2 characters after normalization → `400 VALIDATION_ERROR`.

---

#### `POST /products/compare`

| Field | Value |
|---|---|
| Purpose | Compare specifications of 2–4 products |
| Access | `anonymous` |
| Request | `CompareProductsRequest` — `productIds: uuid[]` (2–4, distinct) |
| Response | `200 CompareResultDto` — `{ products: ProductCardDto[], attributes: [{ code, nameAr, nameEn, unit?, values: [{ productId, valueAr?, valueEn?, valueCode? }], allEqual: bool }], differentiators: string[] }` |
| Status codes | `200`, `400`, `404`, `429` |
| Error codes | `VALIDATION_ERROR` (count), `NOT_FOUND` (any id unknown/not published), `RATE_LIMITED` |
| Page / sort / filter | n/a |
| Idempotency | safe (POST for body size, not mutation) |
| Transitions | none |
| Entities touched | `Product`, `ProductVariant`, `Attribute`, `CategoryAttribute`, `AttributeValue`, `ProductMedia` |
| INV / RACE | INV-08 |

Notes: `POST` is used because 4 UUIDs + attribute selection does not fit a clean query string; it is **read-only** and must be rate-limited as a public read. Attribute rows are unioned by `code`; a product lacking an attribute yields `null`, never `"N/A"`.

---

#### `POST /compatibility/check`

| Field | Value |
|---|---|
| Purpose | Check documented compatibility between two products |
| Access | `anonymous` |
| Request | `CompatibilityCheckRequest` — `sourceProductId`, `targetProductId`, `sourceVariantId?`, `targetVariantId?`, `context?: { firmwareVersion?, installationType? }` |
| Response | `200 CompatibilityResultDto` — `{ result: "Compatible"\|"Conditional"\|"Incompatible"\|"Unknown", conditions?: { ar, en }[], evidence: { type, reference?, verifiedAt, verifiedBy }?, ruleId? }` |
| Status codes | `200`, `400`, `404`, `429` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `RATE_LIMITED` |
| Page / sort / filter | n/a |
| Idempotency | safe (deterministic for the same input) |
| Transitions | none |
| Entities touched | `CompatibilityRule`, `ProductCompatibility`, `Product` |
| INV / RACE | **INV-18, INV-19** — no evidence ⇒ `Unknown`; `ProductCompatibility` is read-only |

Notes: the default answer is `Unknown`, never `Compatible` (OD-06/OD-30). `Conditional` always carries both condition languages. Response must include `evidence.verifiedAt` so the UI can date the claim. This is the one route where a wrong default is a liability, so a missing rule returns `200 Unknown` rather than `404`.
