# Domain model — Proposed additions (NOT in the spec)

Status: **proposed** · Six entities were accepted on 2026-12-08 under OD-19 (`CompanyMembership`) and OD-29 (`FileAsset`, `IdempotencyRecord`, `StockAlert`, `CategoryRequest`, `ProductImportJob`). `InventoryReservation` is raised as **OD-43 and is pending confirmation**. These 7 entities are **not** among the 74 spec entities; they are required to implement rules the spec states or to avoid data loss. They must stay visibly separated from spec entities in code, docs and reviews.

| Entity | Slice | Why the spec needs it | Open decision |
|---|---|---|---|
| CompanyMembership | S2 | "One vendor account per company" needs multiple staff and an owner | OD-19 (closed) |
| FileAsset | S1 | Document/media/proof/evidence routes have no file metadata entity | OD-29 (closed) |
| InventoryReservation | S4 | Stock reservation at checkout cannot be modelled by `Inventory` alone | OD-43 (new) |
| IdempotencyRecord | S6 | Checkout, payment, webhook and offer acceptance must be idempotent | OD-29 (closed) |
| StockAlert | S4 | `POST /products/:id/stock-alerts` has no supporting entity | OD-29 (closed) |
| CategoryRequest | S3 | `POST /vendor/category-requests` has no supporting entity | OD-29 (closed) |
| ProductImportJob | S3 | Import preview/confirm routes need job state and row errors | OD-29 (closed) |

```mermaid
erDiagram
    Company ||--o{ CompanyMembership : has
    UserAccount ||--o{ CompanyMembership : joins
    FileAsset ||--o{ CompanyDocument : backs
    FileAsset ||--o{ ProductMedia : backs
    SellerOffer ||--o{ InventoryReservation : reserves
    Inventory ||--o{ InventoryReservation : reserved_from
    SellerOffer ||--o{ StockAlert : watched
    Company ||--o{ CategoryRequest : requests
    Company ||--o{ ProductImportJob : imports
```

## CompanyMembership (`company_memberships`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| CompanyId | uuid | no | FK→Company | — | |
| UserAccountId | uuid | no | FK→UserAccount | — | |
| Role | varchar(20) | no | IX | `Staff` | `Owner`, `Manager`, `Staff` |
| Status | varchar(20) | no | IX | `Invited` | `Invited`, `Active`, `Suspended`, `Removed` |
| InvitedBy | uuid | yes | FK→UserAccount | null | |
| InvitedAt | timestamptz | yes | — | null | |
| JoinedAt | timestamptz | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(company_id, user_account_id)`; index `(user_account_id, status)`; at most one `Owner` per company (partial unique where role = 'Owner' and status = 'Active', enforced in handler + index). Access: vendor staff read own company members; Owner/Manager invite; Admin reads all; membership is the **only** source of `CompanyId` for vendor authorization.

## FileAsset (`file_assets`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| OwnerUserId | uuid | yes | FK→UserAccount | null | |
| OwnerCompanyId | uuid | yes | FK→Company | null | |
| Purpose | varchar(40) | no | IX | — | `ProductMedia`, `CompanyDocument`, `Avatar`, `TransferProof`, `ReturnEvidence`, `InstallationEvidence`, `QuotationPdf`, `InvoicePdf`, `BrandLogo`, `MessageAttachment`, `ImportFile` |
| StorageProvider | varchar(30) | no | — | — | `SupabaseStorage`, `S3`, `AzureBlob`, `Local` (dev only) |
| StorageKey | varchar(500) | no | UQ | — | Provider object key; never a public URL |
| OriginalFileName | varchar(300) | no | — | — | Sanitized |
| MimeType | varchar(150) | no | — | — | Allowlist per purpose |
| SizeBytes | bigint | no | — | — | Max size per purpose |
| ChecksumSha256 | char(64) | yes | — | null | Integrity/duplicate check |
| Visibility | varchar(20) | no | IX | `Private` | `Private`, `Public` (product media only) |
| Status | varchar(20) | no | IX | `Pending` | `Pending`, `Uploaded`, `Quarantined`, `Deleted` |
| UploadedAt | timestamptz | yes | — | null | |
| ArchivedAt | timestamptz | yes | — | null | |
| CreatedAt | timestamptz | no | — | now | |

Constraints: unique `(storage_key)`; index `(owner_user_id)`, `(owner_company_id)`, `(purpose, status)`; check `visibility = 'Public'` only for `ProductMedia`/`BrandLogo` etc. in handler; check `size_bytes > 0`.

Access: uploader reads own; owner company reads company docs; Admin reads all; public only for `Public` visibility. **No binary in the database**; signed URLs are short-lived and purpose-scoped. No secrets in file names or keys.

## InventoryReservation (`inventory_reservations`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| InventoryId | uuid | no | FK→Inventory | — | |
| SellerOfferId | uuid | no | FK→SellerOffer | — | Denormalised |
| CartId | uuid | yes | FK→Cart | null | Pre-checkout hold |
| OrderId | uuid | yes | FK→Order | null | Checkout hold |
| Quantity | int | no | — | — | > 0 |
| Status | varchar(20) | no | IX | `Active` | `Active`, `Confirmed`, `Released`, `Expired` |
| ExpiresAt | timestamptz | no | IX | now + 15 min | Configurable |
| IdempotencyKey | varchar(100) | yes | UQ | null | Prevents duplicate holds |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: index `(inventory_id, status, expires_at)`, `(expires_at, status)`, `(order_id)`; check `quantity > 0`; partial unique `(idempotency_key)` where not null.

Access: created/released only by checkout/order domain operations; customer reads own reservation outcome; Admin reads for support. Expiry is processed by the background worker; release is idempotent.

## IdempotencyRecord (`idempotency_records`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Scope | varchar(64) | no | — | — | `checkout.confirm`, `payment.confirm`, `webhook.<provider>`, `quotation.accept` |
| KeyHash | varchar(128) | no | — | — | Hash of the client `Idempotency-Key` |
| RequestHash | varchar(128) | no | — | — | Hash of the canonical request |
| Status | varchar(20) | no | IX | `InProgress` | `InProgress`, `Completed`, `Failed` |
| ResponseStatusCode | int | yes | — | null | |
| ResponseBody | jsonb | yes | — | null | Stored response |
| ResourceType | varchar(80) | yes | — | null | |
| ResourceId | uuid | yes | — | null | |
| CreatedAt | timestamptz | no | — | now | |
| ExpiresAt | timestamptz | no | IX | now + 24 h | |

Constraints: unique `(scope, key_hash)`; index `(expires_at)`; a replay with the same key and a different request hash is a `409`.

Access: internal only; no customer/vendor read endpoint. Rows expire; cleanup is a background job.

## StockAlert (`stock_alerts`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| SellerOfferId | uuid | no | FK→SellerOffer | — | |
| UserAccountId | uuid | yes | FK→UserAccount | null | XOR with Email |
| Email | varchar(320) | yes | — | null | Guest alert |
| Status | varchar(20) | no | IX | `Active` | `Active`, `Notified`, `Cancelled` |
| CreatedAt | timestamptz | no | — | now | |
| NotifiedAt | timestamptz | yes | — | null | |

Constraints: check exactly one contact; partial unique `(seller_offer_id, user_account_id)` where user id not null; partial unique `(seller_offer_id, email)` where email not null; index `(seller_offer_id, status)`.

Access: customer creates/cancels own; guest by email + token; Admin reads counts; notified by the outbox worker when stock becomes available.

## CategoryRequest (`category_requests`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| RequestedByCompanyId | uuid | no | FK→Company | — | |
| ParentCategoryId | uuid | yes | FK→Category | null | |
| NameAr / NameEn | varchar(150) | no | — | — | |
| DescriptionAr / DescriptionEn | text | yes | — | null | |
| Status | varchar(20) | no | IX | `Pending` | `Pending`, `Approved`, `Rejected`, `Withdrawn` |
| ReviewedBy | uuid | yes | FK→UserAccount | null | |
| ReviewedAt | timestamptz | yes | — | null | |
| Reason | varchar(500) | yes | — | null | |
| CreatedCategoryId | uuid | yes | UQ, FK→Category | null | Set on approval |
| CreatedAt / UpdatedAt | timestamptz | no | — | — | |

Access: vendor creates/reads own; Admin reviews; approval creates a `Category`; no public access.

## ProductImportJob (`product_import_jobs`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| CompanyId | uuid | no | FK→Company | — | |
| UploadedByUserId | uuid | no | FK→UserAccount | — | |
| FileAssetId | uuid | no | FK→FileAsset | — | CSV/XLSX |
| Status | varchar(20) | no | IX | `Uploaded` | `Uploaded`, `Validated`, `PreviewReady`, `Confirmed`, `Failed`, `Expired` |
| TotalRows | int | no | — | `0` | |
| ValidRows | int | no | — | `0` | |
| ErrorRows | int | no | — | `0` | |
| ValidationSummary | jsonb | no | — | `{}` | Row → error list; capped size |
| ConfirmedAt | timestamptz | yes | — | null | |
| ExpiresAt | timestamptz | no | IX | now + 24 h | Preview lifetime |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: index `(company_id, status)`; check counts ≥ 0; `confirmed` only after `PreviewReady`.

Access: vendor staff create/read own; Admin reads for support; import creates offers/inventory through the normal domain operations, never raw inserts.

## Module access matrix

| Entity | Anonymous | Customer | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| CompanyMembership | — | — | R own company; Owner/Manager W | R | R/W |
| FileAsset | — | R own uploads | R/W own | R/W | R/W |
| InventoryReservation | — | R own outcome | R own | R | R |
| IdempotencyRecord | — | — | — | — | — |
| StockAlert | — | R/W own | R offers | R | R |
| CategoryRequest | — | — | R/W own | R/W decide | R/W |
| ProductImportJob | — | — | R/W own | R | R/W |
