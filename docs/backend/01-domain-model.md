# Phase 1 — Domain model overview

Status: **DONE (documents only)** · Date: 2026-12-08 · Branch: `backend-implemenation`
Scope: design only. This phase writes **no** entities, `DbSet<>`, EF configuration, migration, controller or handler. Plan mode remains active until the user says "start Phase 5".

## Change plan (exact paths)

| Action | Path | Responsibility |
|---|---|---|
| CREATE | `docs/backend/01-domain-model.md` | Conventions, contexts, entity→slice map, overview ERD |
| CREATE | `docs/backend/01-domain-model-authentication.md` | 5 entities |
| CREATE | `docs/backend/01-domain-model-customers.md` | 3 entities |
| CREATE | `docs/backend/01-domain-model-companies.md` | 5 entities |
| CREATE | `docs/backend/01-domain-model-catalog.md` | 5 entities |
| CREATE | `docs/backend/01-domain-model-specifications.md` | 3 entities |
| CREATE | `docs/backend/01-domain-model-compatibility.md` | 2 entities |
| CREATE | `docs/backend/01-domain-model-sales.md` | 3 entities |
| CREATE | `docs/backend/01-domain-model-shopping.md` | 3 entities |
| CREATE | `docs/backend/01-domain-model-orders.md` | 4 entities |
| CREATE | `docs/backend/01-domain-model-quotations.md` | 8 entities |
| CREATE | `docs/backend/01-domain-model-finance.md` | 7 entities |
| CREATE | `docs/backend/01-domain-model-shipping.md` | 2 entities |
| CREATE | `docs/backend/01-domain-model-installation.md` | 3 entities |
| CREATE | `docs/backend/01-domain-model-consultation.md` | 1 entity |
| CREATE | `docs/backend/01-domain-model-marketing.md` | 4 entities |
| CREATE | `docs/backend/01-domain-model-subscriptions.md` | 2 entities |
| CREATE | `docs/backend/01-domain-model-after-sales.md` | 3 entities |
| CREATE | `docs/backend/01-domain-model-support.md` | 4 entities |
| CREATE | `docs/backend/01-domain-model-management.md` | 4 entities |
| CREATE | `docs/backend/01-domain-model-approvals.md` | 3 entities |
| CREATE | `docs/backend/01-domain-model-proposed-additions.md` | 7 proposed entities, marked not in spec |
| CREATE | `docs/backend/01-status-machines.md` | Transition tables for 14 aggregates |
| CREATE | `docs/backend/01-invariants-and-concurrency.md` | Invariants and race-condition protections |
| MODIFY | `docs/backend/open-decisions.md` | Close OD-15…OD-19, OD-21, OD-26, OD-29, OD-31; add new items |
| MODIFY | `docs/handoff/README.md` | Append the Phase 1 row |
| CREATE | `docs/handoff/phase-1-domain-model.md` | 10-section handoff |

`docs/backend/00-discovery.md` is **not** modified: Phase 1 re-verified its route-group counts (14/13/11/11/10/15/16/10/21/10/19 = 150) and found no error.

## 1. Authority and repository fit

| Source | Rule applied |
|---|---|
| `docs/api/Souq_Smart_Entities_and_API_Endpoints.docx` | 74 entities, 150 routes, 13 admin groups; relationships, approval and isolation rules |
| `AGENTS.md` | Domain has no external dependencies; Application owns CQRS/MediatR/DTOs; Infrastructure owns EF Core/Npgsql; one migration per vertical slice |
| Existing code | `SouqSmart.Domain` currently contains only `Exceptions/` and `Localization/`; no business entity exists |
| Existing folders | EF configs go to `Persistence/Configurations/`; migrations to `Persistence/Write/Migrations/`; feature handlers to `Application/Features/<Feature>/` |

The model below is a **design**, not code. Names are C# class names with the future table name in parentheses.

## 2. Conventions

### 2.1 Identity

- Every entity has `Id : Guid`, primary key, **generated in the application** with `Guid.CreateVersion7()` (time-ordered, index-friendly).
- IDs are opaque in URLs. No natural keys are exposed; `Sku`, `Email`, `OrderNumber` etc. are attributes with their own unique constraints, never database keys.
- FK type is always `Guid`; no composite keys except pure join tables if Phase 5 chooses them.

### 2.2 Common columns

| Column | Type | Rule |
|---|---|---|
| `Id` | `uuid` | PK, Guid v7 |
| `CreatedAt` | `timestamptz` | UTC, set by the application at insert |
| `CreatedBy` | `uuid?` | FK → `UserAccount.Id`; null for system/seed |
| `UpdatedAt` | `timestamptz?` | UTC, set on every update |
| `UpdatedBy` | `uuid?` | FK → `UserAccount.Id` |
| `RowVersion` | `xmin` | PostgreSQL system column mapped as the concurrency token; no duplicate `rowversion` column |
| `ArchivedAt` | `timestamptz?` | Archival marker; only on entities that allow archival |

Append-only entities (`AuditLog`, `FinancialTransaction`, `InventoryTransaction`, `OrderStatusHistory`, `CouponUsage`, `Message`) have no `UpdatedAt`/`UpdatedBy` and are never updated or deleted.

### 2.3 Money

- Stored as `numeric(18,2)`, mapped to `decimal` with `HasPrecision(18, 2)`.
- Currency is stored beside every amount as `varchar(3)`, default `EGP` (ISO 4217). Even in an EGP-only launch, the column exists so a later market does not require a destructive migration.
- A `Money` value object (`Amount`, `Currency`) is used in domain methods; EF maps it as two columns (`…Amount`, `…Currency`) through an owned type.
- Rounding: **half away from zero at line level** (`MidpointRounding.AwayFromZero`). Totals are the sum of already-rounded lines; a total is never re-rounded from raw unit math.
- Discounts, tax and commission are **snapshotted** per `OrderItem` as `Rate` + `Amount`, even while the policy is open (OD-02, OD-04). Snapshot fields stay `NULL` until a rate is configured; no default rate is invented.
- Tax is a configurable rate; the platform does not hardcode a percentage.

### 2.4 Bilingual content

- Paired columns: `NameAr` / `NameEn`, `DescriptionAr` / `DescriptionEn`, `TitleAr` / `TitleEn`, `BodyAr` / `BodyEn`.
- A `LocalizedText` value object (`Ar`, `En`) groups the pair in domain code; EF maps two columns.
- Both languages are **required before publication** (product, category, brand, content, plan, promotion, offer terms). Draft rows may have one language missing.
- Arabic text is stored as-is (UTF-8); a normalized shadow column is a Phase 3 search decision (OD-28), not a Phase 1 column.
- User names, addresses and free-text notes are not translated; they are stored in the language the user typed.

### 2.5 Enums and status

- Enums are persisted as `varchar(40)` through an explicit string conversion (readable in SQL, stable under reordering).
- Every status transition is performed by a domain method that validates the transition table in `01-status-machines.md`; no handler assigns `Status` directly.
- `Order` and `VendorOrder` also write `OrderStatusHistory` rows in the same transaction.

### 2.6 Ownership and tenancy

Three ownership shapes, expressed by nullable FK columns and enforced in Application handlers:

| Owner | Discriminator | Examples |
|---|---|---|
| Platform | no owner FK | Category, Brand, SystemSetting, CommissionRule (global scope) |
| Customer | `CustomerUserId` / `CustomerProfileId` | Cart, Order, QuotationRequest, ReturnRequest, Review |
| Company (vendor) | `CompanyId` | SellerOffer, Inventory, CompanyDocument, Payout, Settlement |

Rules:

- A company-owned row is **always** resolved from the authenticated user's `CompanyMembership`; `CompanyId` is never accepted from the request body or query for vendor routes.
- Platform staff (`Admin`) read vendor data through explicit admin routes; `Super Admin` additionally manages staff, roles and destructive operations.
- A vendor may act as a business buyer under the same identity; the active role is part of the server-side session/authorization context (transport decided in Phase 3, OD-41).

### 2.7 Archival, no destructive delete

- Catalog, content, companies, plans and promotions use `ArchivedAt` plus a terminal `Archived` status.
- Orders, vendor orders, order items, payments, refunds, settlements, invoices, financial transactions, audit logs and status histories are **never deleted**.
- Global query filters hide archived catalog rows by default; admin routes opt in with `IgnoreQueryFilters`.
- Archiving a company pauses its offers but does not cancel or delete historical orders.

### 2.8 Concurrency

- PostgreSQL `xmin` is the optimistic concurrency token on mutable rows.
- Stock is protected by `InventoryReservation` rows plus a conditional update on `Inventory.QuantityReserved`; oversell is prevented in the database, not only in application code.
- Critical commands are idempotent through `IdempotencyRecord` (checkout, payment confirmation, webhook processing, quotation offer acceptance).
- Details and race-condition tests: `01-invariants-and-concurrency.md`.

### 2.9 Audit

- `AuditLog` is append-only and written for authentication events, role changes, company/product approvals, price/commission changes, payment/refund/settlement actions, status transitions and admin bulk operations.
- Business tables keep `CreatedBy`/`UpdatedBy`; `AuditLog` stores `Before`/`After` JSON for sensitive changes, a correlation id and a hashed IP (never a raw IP).

### 2.10 Files

- Binary content is **not** stored in the database. `FileAsset` holds provider, storage key, mime type, size, checksum, owner and purpose.
- Documents (company documents, transfer proofs, return/installation evidence, PDFs) are private and served through short-lived signed URLs.
- Product media may be public through a CDN; the metadata row remains authoritative.

### 2.11 Naming

- C#: PascalCase classes and properties; enums singular (`OrderStatus`).
- PostgreSQL: `snake_case` plural tables (`order_items`), `snake_case` columns, `ix_`/`uq_`/`fk_`/`ck_` constraint prefixes.
- Each entity gets one `IEntityTypeConfiguration<T>` in `Persistence/Configurations/`; naming and precision are configured explicitly, not by a third-party convention package.

### 2.12 What is deliberately absent

- No soft-delete `IsDeleted` flag.
- No generic `Status` string shared across aggregates; each aggregate has its own enum.
- No polymorphic FK columns; where an entity can point at several parents (e.g. `PaymentGroup`), nullable FKs plus a check constraint are used.
- No event sourcing; the append-only tables are audit/ledger, not the source of truth.

## 3. Feature modules, bounded contexts and future slices

### 3.1 Bounded contexts

The 20 spec modules are grouped into six contexts. A context owns its tables; another context may read them only through an exported application service or a documented read model, never by writing them directly (AGENTS.md §3).

| Context | Modules | Rules |
|---|---|---|
| Identity & Access | Authentication, Customers, Management (audit/notifications/settings) | Owns accounts, roles, sessions, profiles, addresses. Every other context depends on it; it depends on none. |
| Vendor & Catalog | Companies, Catalog, Specifications, Compatibility, Approvals (company/product/brand) | Owns company identity, product shared data and publication. A company may sell only through Commerce offers. |
| Commerce | Sales, Shopping, Orders, Finance, Marketing (promotions/coupons), Shipping | Owns offers, stock, carts, orders, payments, refunds, settlements. It reads catalog snapshots, never the live product for pricing after placement. |
| Quotations | Quotations | Owns requests, recipients, offers and conversion. Converts to Commerce through one documented service call. |
| Fulfilment & Services | Shipping (execution), Installation, Consultation | Owns shipments, providers, appointments. Reads orders; writes only its own state. |
| Growth & Support | Subscriptions, Marketing (campaigns), Management (content), After-sales, Support, Approvals (post-approval) | Owns plans, campaigns, CMS, returns/warranty, tickets, reviews. Refunds are requested from Finance, never written directly. |

Cross-context invariants: catalog data is snapshotted at order placement; stock is owned by Commerce and changed only through inventory operations; a company is resolved from membership in Identity & Access; no context deletes another context's rows.

### 3.2 Delivery slices

The 20 spec modules stay the documentation and namespace boundary. Delivery slices are **provisional**; Phase 4 fixes their order and exact migration granularity. One migration per slice (or per feature inside a slice); **never** a single InitialCreate for all entities.

| Slice | Name | Main modules |
|---|---|---|
| S1 | Identity & platform | Authentication, Customers, Management (settings/audit/notifications), Files |
| S2 | Companies & vendor onboarding | Companies, Approvals (company) |
| S3 | Catalog & publication | Catalog, Specifications, Compatibility, Approvals (product/brand/category), import |
| S4 | Vendor offers & inventory | Sales, commission rules, stock alerts |
| S5 | Cart & wishlist | Shopping |
| S6 | Orders, payments & finance | Orders, Finance, Marketing (coupons), idempotency |
| S7 | Quotations | Quotations |
| S8 | Fulfilment & services | Shipping, Installation, Consultation |
| S9 | After-sales & support | After-sales, Support |
| S10 | Growth, content & subscriptions | Marketing (campaigns), Subscriptions, Management (content) |

## 4. Entity → future slice map

81 entities = 74 spec entities + 7 proposed additions (marked †, see `01-domain-model-proposed-additions.md`). Six additions were accepted under OD-19/OD-29; `InventoryReservation` is raised as OD-43 and is **pending confirmation** before the S4 migration. The slice is the **first** migration that creates the table; later slices may add columns or indexes.

| Slice | Module | Entities |
|---|---|---|
| S1 | Authentication | UserAccount, Role, UserRole, Session, VerificationToken |
| S1 | Customers | CustomerProfile, BusinessProfile, Address |
| S1 | Management | AuditLog, SystemSetting, Notification |
| S1 | Proposed | FileAsset † |
| S2 | Companies | Company, CompanyType, CompanyDocument, CompanyBadge, ServiceArea |
| S2 | Approvals | CompanyReview (code name `CompanyApprovalReview`) |
| S2 | Proposed | CompanyMembership † |
| S3 | Catalog | Product, ProductVariant, Brand, Category, ProductMedia |
| S3 | Specifications | Attribute, CategoryAttribute, AttributeValue |
| S3 | Compatibility | CompatibilityRule, ProductCompatibility |
| S3 | Approvals | ProductReviewRequest, BrandRequest |
| S3 | Proposed | CategoryRequest †, ProductImportJob † |
| S4 | Sales | SellerOffer, Inventory, InventoryTransaction |
| S4 | Finance | CommissionRule |
| S4 | Proposed | InventoryReservation †, StockAlert † |
| S5 | Shopping | Cart, CartItem, WishlistItem |
| S6 | Orders | Order, VendorOrder, OrderItem, OrderStatusHistory |
| S6 | Finance | Payment, PaymentGroup, FinancialTransaction, Settlement, Refund, Invoice |
| S6 | Marketing | Promotion, Coupon, CouponUsage |
| S6 | Proposed | IdempotencyRecord † |
| S7 | Quotations | QuotationRequest, PropertyType, RoomType, QuotationRoom, QuotationItem, QuotationRecipient, QuotationOffer, QuotationOfferItem |
| S8 | Shipping | Shipment, ShippingRate |
| S8 | Installation | ServiceProvider, InstallationRequest, InstallationAppointment |
| S8 | Consultation | ConsultationRequest |
| S9 | After-sales | ReturnRequest, ReturnItem, Warranty |
| S9 | Support | Review, SupportTicket, Conversation, Message |
| S10 | Subscriptions | SubscriptionPlan, CompanySubscription |
| S10 | Marketing | AdvertisingCampaign |
| S10 | Management | ContentSection |

Totals: S1 = 12, S2 = 7, S3 = 14, S4 = 6, S5 = 3, S6 = 14, S7 = 8, S8 = 6, S9 = 7, S10 = 4 → **81**.

## 5. Overview ERD

High-level aggregates only; per-module ERDs are in the module files.

```mermaid
erDiagram
    UserAccount ||--o{ Session : owns
    UserAccount ||--o{ UserRole : has
    Role ||--o{ UserRole : grants
    UserAccount ||--o| CustomerProfile : has
    CustomerProfile ||--o| BusinessProfile : may_have
    UserAccount ||--o{ Address : owns
    Company ||--o{ CompanyMembership : has
    UserAccount ||--o{ CompanyMembership : joins
    CompanyType ||--o{ Company : classifies
    Company ||--o{ SellerOffer : sells
    Product ||--o{ ProductVariant : has
    Category ||--o{ Product : groups
    Brand ||--o{ Product : brands
    ProductVariant ||--o{ SellerOffer : offered_as
    SellerOffer ||--|| Inventory : stocks
    CustomerProfile ||--o{ Order : places
    Order ||--o{ VendorOrder : splits_into
    Company ||--o{ VendorOrder : fulfils
    VendorOrder ||--o{ OrderItem : contains
    SellerOffer ||--o{ OrderItem : sourced_from
    Order ||--o{ PaymentGroup : paid_by
    PaymentGroup ||--o{ Payment : contains
    VendorOrder ||--o{ Shipment : ships
    CustomerProfile ||--o{ QuotationRequest : requests
    QuotationRequest ||--o{ QuotationOffer : receives
    Company ||--o{ QuotationOffer : submits
    QuotationOffer ||--o{ QuotationOfferItem : contains
    QuotationRequest ||--o| Order : converts_to
    Order ||--o{ ReturnRequest : after_sales
    OrderItem ||--o{ Review : reviewed_by
    UserAccount ||--o{ SupportTicket : opens
    SupportTicket ||--o{ Conversation : has
    Conversation ||--o{ Message : contains
    Company ||--o{ Settlement : receives
    Payment ||--o{ Refund : refunded_by
    FileAsset ||--o{ ProductMedia : backs
    Product ||--o{ CompatibilityRule : source
```

## 6. Spec challenges (explicit)

| # | Spec issue | Risk | Recommended fix (applied in these docs) |
|---|---|---|---|
| D-1 | `CompanyReview` collides with customer `Review` | Confusing code and API | Keep the spec term in prose; code class `CompanyApprovalReview`, table `company_approval_reviews` |
| D-2 | `ProductReviewRequest` collides with `Review` | Wrong entity referenced in handlers | Keep class name but never call it a "review" in routes; route `/vendor/products/{id}/submission` |
| D-3 | `ServiceArea` ambiguous (shipping vs installation) | Wrong coverage checks | Add `ServiceKind` (`Shipping`, `Installation`, `Both`) |
| D-4 | `VerificationToken` purpose unspecified | Token type confusion | Add `Purpose` enum, one table |
| D-5 | `PaymentGroup` undefined | Payment model cannot be implemented | Define it as the checkout payment attempt that groups one or more `Payment` rows (splits, COD + card) |
| D-6 | `CompanyBadge` undefined | Badge abuse | Add `BadgeType`, issue/expiry and issuer |
| D-7 | No variant-attribute model | Variants cannot be filtered | Store `Attributes jsonb` on `ProductVariant`; normalise in Phase 5 only if filter performance requires it (OD-44) |
| D-8 | No stock reservation row | Oversell under concurrency | Add `InventoryReservation` (OD-43) |
| D-9 | No generic file metadata | Documents/proofs cannot be stored safely | Add `FileAsset` (OD-29) |
| D-10 | No membership table | "One vendor account per company" cannot represent multiple staff | Add `CompanyMembership` (OD-19) |
| D-11 | Offer versioning/privacy unstated | Stale or leaked offers | Add `Version`, `ValidUntil`, filtered unique accepted offer, private PDF |
| D-12 | No idempotency storage | Duplicate orders/payments | Add `IdempotencyRecord` (OD-29) |
| D-13 | Snapshots absent | Historical orders change when products/prices change | Snapshot columns on `OrderItem`, address and terms snapshots |
| D-14 | `Order` parent status undefined | Inconsistent UI/state | Persist the aggregate status, derive it from vendor orders where possible |
| D-15 | Bilingual fields absent | Cannot publish AR/EN | Paired columns; both required before publish |
| D-16 | `AuditLog` has no writer | Compliance gap | Append-only table + explicit audit calls in Application handlers |
| D-17 | 13 admin groups with "propose CRUD" | Destructive operations by accident | Phase 2 operation matrix; archive instead of delete |
| D-18 | Invoice/warranty read-only routes | No lifecycle | `Invoice.PdfFileId`, `Warranty` status + Phase 2 claim routes |
| D-19 | `Conversation`/`Message` no moderation | Abuse/leak | `IsInternal` flag; admin read policy |
| D-20 | Guest cart identity undefined | Cart cannot be owned | `Cart.GuestTokenHash` + `ExpiresAt`; merge on login |

## 7. Module documents

| Module | File | Entities |
|---|---|---:|
| Authentication | [`01-domain-model-authentication.md`](01-domain-model-authentication.md) | 5 |
| Customers | [`01-domain-model-customers.md`](01-domain-model-customers.md) | 3 |
| Companies | [`01-domain-model-companies.md`](01-domain-model-companies.md) | 5 |
| Catalog | [`01-domain-model-catalog.md`](01-domain-model-catalog.md) | 5 |
| Specifications | [`01-domain-model-specifications.md`](01-domain-model-specifications.md) | 3 |
| Compatibility | [`01-domain-model-compatibility.md`](01-domain-model-compatibility.md) | 2 |
| Sales | [`01-domain-model-sales.md`](01-domain-model-sales.md) | 3 |
| Shopping | [`01-domain-model-shopping.md`](01-domain-model-shopping.md) | 3 |
| Orders | [`01-domain-model-orders.md`](01-domain-model-orders.md) | 4 |
| Quotations | [`01-domain-model-quotations.md`](01-domain-model-quotations.md) | 8 |
| Finance | [`01-domain-model-finance.md`](01-domain-model-finance.md) | 7 |
| Shipping | [`01-domain-model-shipping.md`](01-domain-model-shipping.md) | 2 |
| Installation | [`01-domain-model-installation.md`](01-domain-model-installation.md) | 3 |
| Consultation | [`01-domain-model-consultation.md`](01-domain-model-consultation.md) | 1 |
| Marketing | [`01-domain-model-marketing.md`](01-domain-model-marketing.md) | 4 |
| Subscriptions | [`01-domain-model-subscriptions.md`](01-domain-model-subscriptions.md) | 2 |
| After-sales | [`01-domain-model-after-sales.md`](01-domain-model-after-sales.md) | 3 |
| Support | [`01-domain-model-support.md`](01-domain-model-support.md) | 4 |
| Management | [`01-domain-model-management.md`](01-domain-model-management.md) | 4 |
| Approvals | [`01-domain-model-approvals.md`](01-domain-model-approvals.md) | 3 |
| Proposed additions | [`01-domain-model-proposed-additions.md`](01-domain-model-proposed-additions.md) | 7 |
| Status machines | [`01-status-machines.md`](01-status-machines.md) | 14 aggregates |
| Invariants & concurrency | [`01-invariants-and-concurrency.md`](01-invariants-and-concurrency.md) | — |

## 8. What Phase 1 does not do

- No C# type, enum, value object, `DbSet<>`, EF configuration or migration.
- No `InitialCreate`; migrations are per vertical slice from Phase 5 onward.
- No API route, DTO, controller or handler.
- No database change, seed or applied migration.
- No commercial or legal policy decided; OD-01…OD-06 stay open.
