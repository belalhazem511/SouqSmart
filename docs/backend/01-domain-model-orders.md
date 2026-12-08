# Domain model — Orders

Spec module: Orders · Entities: **4** · Slice: **S6 Orders, payments & finance** · Owner: customer (parent) + company (vendor sub-order)
Cross-refs: `01-status-machines.md` (Order, VendorOrder), `01-domain-model-finance.md`, `01-invariants-and-concurrency.md`, `01-domain-model-shipping.md`.

```mermaid
erDiagram
    CustomerProfile ||--o{ Order : places
    Order ||--o{ VendorOrder : splits_into
    Company ||--o{ VendorOrder : fulfils
    VendorOrder ||--o{ OrderItem : contains
    SellerOffer ||--o{ OrderItem : sourced_from
    ProductVariant ||--o{ OrderItem : variant_snapshot
    Order ||--o{ OrderStatusHistory : history
    Order ||--o{ PaymentGroup : paid_by
    VendorOrder ||--o{ Shipment : fulfils
```

Money rule: `GrandTotal = Subtotal − DiscountTotal + TaxTotal + ShippingTotal` per vendor order and across the parent. Commission is **deducted from the vendor payable**, never added to the customer total. Every rate/amount is snapshotted; later product, tax or commission changes never rewrite history.

## Order (`orders`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| OrderNumber | varchar(32) | no | UQ | — | Human-readable, e.g. `SS-2026-000123` |
| CustomerUserId | uuid | no | FK→UserAccount | — | |
| CustomerProfileId | uuid | no | FK→CustomerProfile | — | |
| Status | varchar(30) | no | IX | `PendingPayment` | Aggregate status; see status machine |
| Currency | char(3) | no | — | `EGP` | |
| Subtotal | numeric(18,2) | no | — | `0` | Sum of rounded lines |
| DiscountTotal | numeric(18,2) | no | — | `0` | ≥ 0 |
| TaxTotal | numeric(18,2) | no | — | `0` | Snapshot of configured tax |
| ShippingTotal | numeric(18,2) | no | — | `0` | |
| GrandTotal | numeric(18,2) | no | — | `0` | Formula above |
| CouponId | uuid | yes | FK→Coupon | null | Snapshot of code in `CouponCodeSnapshot` |
| CouponCodeSnapshot | varchar(40) | yes | — | null | Survives coupon deletion/archival |
| ShippingAddressSnapshot | jsonb | no | — | — | Full immutable address |
| BillingAddressSnapshot | jsonb | yes | — | null | |
| CustomerNote | varchar(1000) | yes | — | null | |
| PlacedAt | timestamptz | no | IX | now | |
| CancelledAt | timestamptz | yes | — | null | |
| CompletedAt | timestamptz | yes | — | null | |
| IdempotencyRecordId | uuid | yes | FK→IdempotencyRecord | null | Checkout key |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(order_number)`; index `(customer_user_id, placed_at desc)`, `(status)`, `(placed_at desc)`; checks all totals ≥ 0.

Access: customer reads own; vendor reads orders containing a vendor order of their company (filtered projection, no other vendors); Admin reads all; Super Admin for destructive/financial operations.

## VendorOrder (`vendor_orders`)

Per-vendor fulfilment unit. Created in the same transaction as the parent order and its items.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| OrderId | uuid | no | FK→Order | — | |
| CompanyId | uuid | no | FK→Company | — | |
| VendorOrderNumber | varchar(40) | no | UQ | — | e.g. `SS-2026-000123-V01` |
| Status | varchar(30) | no | IX | `PendingPayment` | See status machine |
| Currency | char(3) | no | — | `EGP` | |
| Subtotal | numeric(18,2) | no | — | `0` | |
| DiscountTotal | numeric(18,2) | no | — | `0` | |
| TaxTotal | numeric(18,2) | no | — | `0` | |
| ShippingTotal | numeric(18,2) | no | — | `0` | |
| CommissionTotal | numeric(18,2) | no | — | `0` | Snapshot sum of item commission |
| VendorPayableTotal | numeric(18,2) | no | — | `0` | `Subtotal − Discount − Commission` |
| GrandTotal | numeric(18,2) | no | — | `0` | Customer-facing total for this vendor |
| FulfillmentType | varchar(20) | no | — | `Vendor` | `Vendor`, `Platform` |
| PlacedAt | timestamptz | no | — | now | |
| AcceptedAt | timestamptz | yes | — | null | |
| ShippedAt | timestamptz | yes | — | null | |
| DeliveredAt | timestamptz | yes | — | null | |
| CompletedAt | timestamptz | yes | — | null | |
| CancelledAt | timestamptz | yes | — | null | |
| CancellationReason | varchar(500) | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(order_id, company_id)` (one vendor order per company per order) and `(vendor_order_number)`; index `(company_id, placed_at desc)`, `(status)`; checks totals ≥ 0 and `commission_total <= subtotal − discount_total`.

Access: vendor reads/writes own status transitions only; customer reads own through the parent; Admin reads all; Super Admin for force-cancel/refund approval.

## OrderItem (`order_items`)

Immutable snapshot + fulfilment state. This is the single most important historical record.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| OrderId | uuid | no | FK→Order | — | Denormalised for queries |
| VendorOrderId | uuid | no | FK→VendorOrder | — | |
| SellerOfferId | uuid | no | FK→SellerOffer | — | Reference only; not used for pricing after placement |
| ProductId | uuid | no | FK→Product | — | |
| ProductVariantId | uuid | no | FK→ProductVariant | — | |
| ProductNameAr | varchar(200) | no | — | — | **Snapshot** |
| ProductNameEn | varchar(200) | no | — | — | **Snapshot** |
| VariantNameAr | varchar(200) | no | — | — | **Snapshot** |
| VariantNameEn | varchar(200) | no | — | — | **Snapshot** |
| Sku | varchar(64) | no | — | — | **Snapshot** |
| AttributesSnapshot | jsonb | no | — | `{}` | **Snapshot** of variant attributes |
| UnitPrice | numeric(18,2) | no | — | — | **Snapshot** |
| Quantity | int | no | — | — | > 0 |
| DiscountAmount | numeric(18,2) | no | — | `0` | Rounded line discount |
| TaxRate | numeric(5,2) | yes | — | null | Null while tax policy is open |
| TaxAmount | numeric(18,2) | no | — | `0` | Rounded snapshot |
| CommissionRate | numeric(5,2) | yes | — | null | Null while commission policy is open |
| CommissionAmount | numeric(18,2) | no | — | `0` | Rounded snapshot |
| LineTotal | numeric(18,2) | no | — | — | `UnitPrice*Qty − Discount + Tax` |
| Currency | char(3) | no | — | `EGP` | |
| Status | varchar(20) | no | IX | `Ordered` | `Ordered`, `Cancelled`, `Returned`, `Refunded` |
| CreatedAt | timestamptz | no | — | now | |

Constraints: index `(vendor_order_id)`, `(order_id)`, `(product_variant_id)`; checks `quantity > 0`, `unit_price >= 0`, `line_total >= 0`, `commission_amount <= line_total`.

Access: customer reads own; vendor reads own vendor-order items; Admin reads all; no update of snapshot fields after placement. Cancellation/return changes `Status` only through the domain method.

## OrderStatusHistory (`order_status_history`)

Append-only audit of state changes; written in the same transaction as the transition.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| OrderId | uuid | yes | FK→Order | null | XOR with VendorOrderId |
| VendorOrderId | uuid | yes | FK→VendorOrder | null | |
| FromStatus | varchar(30) | no | — | — | |
| ToStatus | varchar(30) | no | — | — | |
| ActorUserId | uuid | yes | FK→UserAccount | null | Null for system |
| Reason | varchar(500) | yes | — | null | |
| CreatedAt | timestamptz | no | IX | now | |

Constraints: check exactly one parent; index `(order_id, created_at)`, `(vendor_order_id, created_at)`.

Access: customer reads own; vendor reads own; Admin reads all; insert-only through domain transitions.

## Module access matrix

| Entity | Anonymous | Customer / Business | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| Order | — | R own | R own (parent projection) | R all | R/W |
| VendorOrder | — | R own | R/W own status | R all | R/W |
| OrderItem | — | R own | R own | R all | R |
| OrderStatusHistory | — | R own | R own | R all | R |

No customer or vendor may delete an order, vendor order or order item. Cancellation and returns are state transitions with history.
