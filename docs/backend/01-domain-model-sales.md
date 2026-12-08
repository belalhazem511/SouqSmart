# Domain model — Sales

Spec module: Sales · Entities: **3** · Slice: **S4 Vendor offers & inventory** · Owner: company
Cross-refs: `01-domain-model-catalog.md`, `01-domain-model-proposed-additions.md` (`InventoryReservation`, `StockAlert`), `01-invariants-and-concurrency.md`, `01-domain-model-finance.md` (`CommissionRule`).

```mermaid
erDiagram
    ProductVariant ||--o{ SellerOffer : offered_as
    Company ||--o{ SellerOffer : sells
    SellerOffer ||--|| Inventory : stocked_by
    Inventory ||--o{ InventoryTransaction : ledger
    Inventory ||--o{ InventoryReservation : reserves
    SellerOffer ||--o{ StockAlert : watched
    CommissionRule ||--o{ SellerOffer : applies
```

## SellerOffer (`seller_offers`)

The unit of sale: a company's price and terms for an existing variant. Product shared data stays on `Product`/`ProductVariant`.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| ProductVariantId | uuid | no | FK→ProductVariant | — | |
| CompanyId | uuid | no | FK→Company | — | Resolved from membership |
| Price | numeric(18,2) | no | — | — | > 0 |
| Currency | char(3) | no | — | `EGP` | |
| CompareAtPrice | numeric(18,2) | yes | — | null | Display only; must be > Price when set |
| CommissionRuleId | uuid | yes | FK→CommissionRule | null | Null = resolve by precedence at sale time |
| Status | varchar(20) | no | IX | `Draft` | `Draft`, `PendingReview`, `Active`, `Paused`, `Rejected`, `Archived` |
| MinOrderQuantity | int | no | — | `1` | ≥ 1 |
| MaxOrderQuantity | int | yes | — | null | Null = no cap; ≥ min |
| LeadTimeDays | int | no | — | `0` | |
| WarrantyMonths | int | yes | — | null | Null = no vendor warranty |
| ApprovedBy | uuid | yes | FK→UserAccount | null | |
| ApprovedAt | timestamptz | yes | — | null | |
| RejectionReason | varchar(500) | yes | — | null | |
| ArchivedAt | timestamptz | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: partial unique `(product_variant_id, company_id)` where `archived_at is null`; index `(company_id, status)`, `(product_variant_id, status)`, `(status, price)`; checks `price > 0`, `min_order_quantity >= 1`, `compare_at_price is null or compare_at_price > price`.

Approval rule: an approved company may publish an offer on an **existing published** product directly; a new product or shared-spec change requires `ProductReviewRequest` first. Offers on a `Draft` product stay `Draft`.

Access: public reads `Active` offers of published products; vendor reads all own offers and writes own (except commission fields); Admin approves new vendor offers when the product is new and can pause any offer; Super Admin archives.

## Inventory (`inventories`)

One row per offer; quantity correctness is enforced transactionally (see invariants).

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| SellerOfferId | uuid | no | UQ, FK→SellerOffer | — | One inventory per offer |
| QuantityOnHand | int | no | — | `0` | ≥ 0 |
| QuantityReserved | int | no | — | `0` | ≥ 0 and ≤ OnHand |
| LowStockThreshold | int | no | — | `0` | Alert threshold |
| LastCountedAt | timestamptz | yes | — | null | Physical count |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |
| RowVersion | xmin | — | — | — | Optimistic concurrency |

Constraints: unique `(seller_offer_id)`; check `quantity_on_hand >= 0`, `quantity_reserved >= 0`, `quantity_reserved <= quantity_on_hand`. **No `Available` column** — available = `on_hand - reserved`, computed.

Access: vendor reads/writes own quantities via adjustment commands (not raw CRUD); Admin reads and may correct with audit; public never reads exact stock, only an availability flag.

## InventoryTransaction (`inventory_transactions`)

Append-only ledger; never updated or deleted. Required to explain every quantity change.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| InventoryId | uuid | no | FK→Inventory | — | |
| SellerOfferId | uuid | no | FK→SellerOffer | — | Denormalised for querying |
| Type | varchar(20) | no | IX | — | `StockIn`, `Reservation`, `Release`, `Sale`, `Adjustment`, `Return`, `Correction` |
| QuantityDelta | int | no | — | — | Signed |
| QuantityAfter | int | no | — | — | On-hand after the operation |
| ReferenceType | varchar(40) | yes | — | null | `Order`, `VendorOrder`, `ReturnRequest`, `Manual` |
| ReferenceId | uuid | yes | — | null | No FK (generic reference) |
| Reason | varchar(500) | yes | — | null | Required for manual adjustments |
| ActorUserId | uuid | yes | FK→UserAccount | null | Null for system |
| CreatedAt | timestamptz | no | — | now | |

Constraints: index `(inventory_id, created_at)`, `(seller_offer_id, created_at)`, `(reference_type, reference_id)`.

Access: vendor reads own ledger; Admin reads all; no write endpoint — rows are written only by domain operations.

## Module access matrix

| Entity | Anonymous | Customer | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| SellerOffer | R active | R active | R own, W own | R all, W approve/pause | R/W, archive |
| Inventory | R availability only | R availability | R/W own via commands | R/W correction | R/W |
| InventoryTransaction | — | — | R own | R all | R all |

Price/stock isolation: every vendor handler filters by `CompanyId` from membership; a request containing another company's offer id returns 404, not 403 (no existence leak).
