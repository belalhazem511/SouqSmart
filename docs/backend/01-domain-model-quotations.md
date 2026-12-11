# Domain model — Quotations

Spec module: Quotations · Entities: **8** · Slice: **S7 Quotations** · Owner: customer (request) + company (offer)
Cross-refs: `01-status-machines.md` (QuotationRequest, QuotationOffer), `01-invariants-and-concurrency.md` (double acceptance), `01-domain-model-orders.md`.

```mermaid
erDiagram
    CustomerProfile ||--o{ QuotationRequest : requests
    PropertyType ||--o{ QuotationRequest : property
    QuotationRequest ||--o{ QuotationRoom : has
    RoomType ||--o{ QuotationRoom : type
    QuotationRoom ||--o{ QuotationItem : contains
    QuotationRequest ||--o{ QuotationRecipient : invites
    Company ||--o{ QuotationRecipient : eligible
    QuotationRequest ||--o{ QuotationOffer : receives
    Company ||--o{ QuotationOffer : submits
    QuotationOffer ||--o{ QuotationOfferItem : contains
    QuotationRequest ||--o| Order : converts_to
```

Lifecycle rules enforced by the model:

- A request has a customer, a property, at least one room and at least one item before submission.
- A vendor sees a request only through an assigned `QuotationRecipient` row; no recipient row means no access.
- Offers are **versioned**; only the latest `Submitted`/`Viewed` version can be accepted.
- **Exactly one accepted offer per request**, enforced by a partial unique index, and one converted order per request, enforced by a unique FK.
- Offer PDFs are private `FileAsset` rows served through short-lived signed URLs.

## PropertyType (`property_types`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Slug | varchar(80) | no | UQ | — | |
| NameAr / NameEn | varchar(120) | no | — | — | |
| IsActive | boolean | no | — | `true` | |
| SortOrder | int | no | — | `0` | |

Access: public read active; Admin writes. No delete.

## RoomType (`room_types`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Slug | varchar(80) | no | UQ | — | |
| NameAr / NameEn | varchar(120) | no | — | — | |
| IsActive | boolean | no | — | `true` | |
| SortOrder | int | no | — | `0` | |

Access: public read active; Admin writes. No delete.

## QuotationRequest (`quotation_requests`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| RequestNumber | varchar(32) | no | UQ | — | e.g. `QR-2026-000045` |
| CustomerUserId | uuid | no | FK→UserAccount | — | |
| BusinessProfileId | uuid | yes | FK→BusinessProfile | null | B2B requests |
| PropertyTypeId | uuid | no | FK→PropertyType | — | |
| Governorate | varchar(100) | no | IX | — | |
| City | varchar(100) | no | — | — | |
| AddressSnapshot | jsonb | no | — | — | Full address; never mutated |
| Description | text | yes | — | null | |
| PreferredStartDate | date | yes | — | null | |
| Status | varchar(20) | no | IX | `Draft` | See status machine |
| ExpiresAt | timestamptz | no | IX | — | Set at submission |
| AcceptedOfferId | uuid | yes | UQ, FK→QuotationOffer | null | One accepted offer |
| ConvertedOrderId | uuid | yes | UQ, FK→Order | null | Idempotent conversion |
| SubmittedAt | timestamptz | yes | — | null | |
| ClosedAt | timestamptz | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(request_number)`, `(accepted_offer_id)`, `(converted_order_id)`; index `(customer_user_id, created_at desc)`, `(status, expires_at)`.

Access: customer reads/writes own until `Converted`/`Expired`/`Cancelled`; assigned vendor reads a redacted view (no other offers, no contact data beyond what Phase 2 allows); Admin reads all; Super Admin for closure. Converted requests are immutable.

## QuotationRoom (`quotation_rooms`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| QuotationRequestId | uuid | no | FK→QuotationRequest | — | |
| RoomTypeId | uuid | no | FK→RoomType | — | |
| LabelAr / LabelEn | varchar(120) | yes | — | null | Optional custom label |
| Quantity | int | no | — | `1` | ≥ 1 |
| Notes | varchar(500) | yes | — | null | |

Constraints: index `(quotation_request_id)`; check `quantity >= 1`.

Access: customer (own request), assigned vendors, Admin.

## QuotationItem (`quotation_items`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| QuotationRoomId | uuid | no | FK→QuotationRoom | — | |
| ProductVariantId | uuid | yes | FK→ProductVariant | null | Optional exact device |
| CategoryId | uuid | yes | FK→Category | null | Used when no variant chosen |
| PreferredBrandId | uuid | yes | FK→Brand | null | Soft preference |
| DescriptionAr / DescriptionEn | varchar(500) | no | — | — | What the customer needs |
| Quantity | int | no | — | `1` | ≥ 1 |
| Notes | varchar(500) | yes | — | null | |

Constraints: index `(quotation_room_id)`; check `quantity >= 1` and at least one of `product_variant_id`/`category_id` is set.

Access: same as rooms. Vendors see items required to quote, nothing more.

## QuotationRecipient (`quotation_recipients`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| QuotationRequestId | uuid | no | FK→QuotationRequest | — | |
| CompanyId | uuid | no | FK→Company | — | Eligible vendor |
| Status | varchar(20) | no | IX | `Invited` | `Invited`, `Viewed`, `Declined`, `OfferSubmitted` |
| InvitedAt | timestamptz | no | — | now | |
| RespondedAt | timestamptz | yes | — | null | |

Constraints: unique `(quotation_request_id, company_id)`; index `(company_id, status)`.

Access: customer sees the invited company list; each vendor sees only own row; Admin sees all. This table is the authorization boundary for vendor quotation access.

## QuotationOffer (`quotation_offers`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| QuotationRequestId | uuid | no | FK→QuotationRequest | — | |
| CompanyId | uuid | no | FK→Company | — | |
| RecipientId | uuid | no | FK→QuotationRecipient | — | Must match request + company |
| Version | int | no | — | `1` | Monotonic per request/company |
| Status | varchar(20) | no | IX | `Draft` | See status machine |
| Subtotal | numeric(18,2) | no | — | `0` | |
| DiscountTotal | numeric(18,2) | no | — | `0` | |
| TaxTotal | numeric(18,2) | no | — | `0` | Rate policy open (OD-04) |
| TotalAmount | numeric(18,2) | no | — | `0` | |
| Currency | char(3) | no | — | `EGP` | |
| ValidUntil | timestamptz | no | IX | — | Required at submission |
| TermsAr / TermsEn | text | yes | — | null | Private to customer + vendor |
| PdfFileId | uuid | yes | FK→FileAsset | null | Generated after submission |
| SubmittedAt | timestamptz | yes | — | null | |
| DecidedAt | timestamptz | yes | — | null | Accept/decline time |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(quotation_request_id, company_id, version)`; **partial unique** `(quotation_request_id) where status = 'Accepted'`; index `(company_id, status)`, `(quotation_request_id, status)`; check totals ≥ 0.

Access: vendor reads/writes own draft; customer reads submitted versions of own request; other vendors never see it; Admin reads for dispute handling. Accept/decline only through the domain method with a row lock on the request.

## QuotationOfferItem (`quotation_offer_items`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| QuotationOfferId | uuid | no | FK→QuotationOffer | — | |
| QuotationItemId | uuid | yes | FK→QuotationItem | null | Null if vendor proposes an alternative |
| ProductVariantId | uuid | yes | FK→ProductVariant | null | |
| DescriptionAr / DescriptionEn | varchar(500) | no | — | — | |
| Quantity | int | no | — | — | > 0 |
| UnitPrice | numeric(18,2) | no | — | — | ≥ 0 |
| LineTotal | numeric(18,2) | no | — | — | Rounded |
| WarrantyMonths | int | yes | — | null | |
| CreatedAt | timestamptz | no | — | now | |

Constraints: index `(quotation_offer_id)`; check `quantity > 0`, `unit_price >= 0`.

Access: same as the offer. Accepted offer items are immutable and are the source of the order snapshot.

## Module access matrix

| Entity | Anonymous | Customer / Business | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| QuotationRequest | — | R/W own | R assigned only | R all | R/W |
| QuotationRoom / QuotationItem | — | R/W own | R assigned | R all | R |
| QuotationRecipient | — | R own invites | R own row | R/W | R/W |
| QuotationOffer / OfferItem | — | R submitted, own request | R/W own | R all | R |
| PropertyType / RoomType | R active | R | R | R/W | R/W |

Privacy: no endpoint may list all offers for a request to a vendor; the vendor query is always scoped by `CompanyId` and `RecipientId`.
