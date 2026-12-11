# Domain model — Catalog

Spec module: Catalog · Entities: **5** · Slice: **S3 Catalog & publication** · Owner: platform (shared) + submitting company
Cross-refs: `01-domain-model-specifications.md`, `01-domain-model-sales.md`, `01-domain-model-approvals.md`, `01-invariants-and-concurrency.md`.

```mermaid
erDiagram
    Category ||--o{ Category : parent_of
    Category ||--o{ Product : groups
    Brand ||--o{ Product : brands
    Product ||--o{ ProductVariant : has
    Product ||--o{ ProductMedia : shows
    ProductVariant ||--o{ SellerOffer : offered_as
    Company ||--o{ Product : submits
```

## Product (`products`)

Shared catalogue record. Only platform staff may edit shared fields after publication; vendors submit new products and offers on existing products.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Slug | varchar(200) | no | UQ | — | Lowercase, immutable after publication |
| NameAr / NameEn | varchar(200) | no | — | — | Both required to publish |
| ShortDescriptionAr / ShortDescriptionEn | varchar(500) | yes | — | null | Both required to publish |
| DescriptionAr / DescriptionEn | text | yes | — | null | Rich text; both required to publish |
| BrandId | uuid | yes | FK→Brand | null | Nullable for unbranded |
| CategoryId | uuid | no | FK→Category | — | Leaf category preferred; enforced in Phase 2 |
| Status | varchar(20) | no | IX | `Draft` | `Draft`, `PendingReview`, `Published`, `Rejected`, `Archived` |
| SubmittedByCompanyId | uuid | yes | FK→Company | null | Null for platform-created |
| ApprovedBy | uuid | yes | FK→UserAccount | null | |
| ApprovedAt | timestamptz | yes | — | null | |
| RejectionReason | varchar(500) | yes | — | null | |
| PublishedAt | timestamptz | yes | — | null | |
| IsFeatured | boolean | no | IX | `false` | Admin curation only |
| RatingAverage | numeric(3,2) | no | — | `0.00` | From published reviews |
| RatingCount | int | no | — | `0` | |
| ArchivedAt | timestamptz | yes | — | null | No delete |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(slug)`; index `(category_id)`, `(brand_id)`, `(status)`, `(is_featured)`; check published rows have all four bilingual fields non-null (enforced in handler + later check constraint).

Access: anonymous/public reads `Published` non-archived; vendor reads all published and own submissions; writes only own `Draft`/`Rejected` submissions; Admin approves/rejects/edits shared data; Super Admin archives.

## ProductVariant (`product_variants`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| ProductId | uuid | no | FK→Product | — | |
| Sku | varchar(64) | no | UQ | — | Platform-wide unique |
| NameAr / NameEn | varchar(200) | no | — | — | e.g. "White / 2 m" |
| Barcode | varchar(64) | yes | UQ | null | Partial unique |
| Attributes | jsonb | no | — | `{}` | Documented shape `{attributeCode: valueCode}`; see OD-44 |
| WeightGrams | int | yes | — | null | |
| LengthMm / WidthMm / HeightMm | int | yes | — | null | |
| IsDefault | boolean | no | — | `false` | One default per product |
| Status | varchar(20) | no | IX | `Active` | `Active`, `Discontinued`, `Archived` |
| ArchivedAt | timestamptz | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(sku)` and `(barcode)`; partial unique default variant per product; index `(product_id, status)`; GIN index on `attributes` (Phase 5 decision).

Access: public read of active variants of published products; vendor read all, write only for own draft submissions; Admin writes shared variants.

## Brand (`brands`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Slug | varchar(160) | no | UQ | — | |
| NameAr / NameEn | varchar(150) | no | — | — | |
| DescriptionAr / DescriptionEn | text | yes | — | null | |
| LogoFileId | uuid | yes | FK→FileAsset | null | |
| IsVerified | boolean | no | IX | `false` | Verified brand mark |
| Status | varchar(20) | no | IX | `Active` | `Active`, `Archived` |
| ArchivedAt | timestamptz | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Access: public read of active brands; Admin writes; vendor brand requests go through `BrandRequest` (Approvals).

## Category (`categories`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| ParentId | uuid | yes | FK→Category | null | Self-reference; max depth enforced in Phase 2 |
| Slug | varchar(160) | no | UQ | — | |
| NameAr / NameEn | varchar(150) | no | — | — | |
| DescriptionAr / DescriptionEn | text | yes | — | null | |
| IconFileId | uuid | yes | FK→FileAsset | null | |
| SortOrder | int | no | — | `0` | |
| IsActive | boolean | no | IX | `true` | |
| ArchivedAt | timestamptz | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(slug)`; index `(parent_id, sort_order)`; no cycles (checked in handler).

Access: public read of active categories; Admin writes; vendor `CategoryRequest` for new categories.

## ProductMedia (`product_media`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| ProductId | uuid | no | FK→Product | — | |
| FileAssetId | uuid | no | FK→FileAsset | — | |
| MediaType | varchar(20) | no | — | `Image` | `Image`, `Video`, `Document`, `Manual` |
| SortOrder | int | no | — | `0` | |
| AltAr / AltEn | varchar(300) | yes | — | null | Accessibility |
| IsPrimary | boolean | no | — | `false` | One primary image per product |
| ArchivedAt | timestamptz | yes | — | null | |
| CreatedAt | timestamptz | no | — | — | |

Constraints: partial unique primary image per product; index `(product_id, sort_order)`.

Access: public read of public media; vendor writes own draft submission media; Admin writes shared media; file binaries live in object storage behind `FileAsset`.

## Module access matrix

| Entity | Anonymous | Customer | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| Product | R published | R published | R published + own submissions; W own draft | R all, W shared/approve | R/W, archive |
| ProductVariant | R active | R active | R all, W own draft | R/W | R/W |
| Brand | R active | R active | R | R/W | R/W |
| Category | R active | R active | R | R/W | R/W |
| ProductMedia | R public | R public | W own draft | R/W | R/W |

Publication rule: a product cannot move to `Published` without at least one active variant, all bilingual fields, a category and at least one image. Shared-field edits after publication go through `ProductReviewRequest`, never a direct save.
