# Domain model — Shipping

Spec module: Shipping · Entities: **2** · Slice: **S8 Fulfilment & services** · Owner: platform + company
Cross-refs: `01-domain-model-orders.md` (`VendorOrder`), `01-status-machines.md` (not a separate machine; shipment statuses are listed with Order delivery).

```mermaid
erDiagram
    VendorOrder ||--o{ Shipment : shipped_by
    Company ||--o{ Shipment : fulfils
    Shipment ||--o{ Shipment : reships
    ShippingRate }o--|| Address : priced_for
```

## Shipment (`shipments`)

One or more per vendor order (partial shipping allowed). The order/vendor-order status rolls up from its shipments.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| ShipmentNumber | varchar(32) | no | UQ | — | |
| VendorOrderId | uuid | no | FK→VendorOrder | — | |
| CompanyId | uuid | no | FK→Company | — | Fulfilling company (vendor or platform) |
| Carrier | varchar(100) | no | — | — | Free text/code until a partner is chosen (OD-05) |
| TrackingNumber | varchar(120) | yes | UQ | null | Partial unique |
| Status | varchar(20) | no | IX | `Pending` | `Pending`, `LabelCreated`, `PickedUp`, `InTransit`, `OutForDelivery`, `Delivered`, `Failed`, `Returned`, `Cancelled` |
| ShippingAddressSnapshot | jsonb | no | — | — | Immutable copy from the order |
| ShippedAt | timestamptz | yes | — | null | |
| DeliveredAt | timestamptz | yes | — | null | |
| EstimatedDeliveryAt | timestamptz | yes | — | null | |
| ProofOfDeliveryFileId | uuid | yes | FK→FileAsset | null | Private |
| FailureReason | varchar(500) | yes | — | null | |
| ReshippedFromId | uuid | yes | FK→Shipment | null | Self-reference for a replacement |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(shipment_number)`; partial unique `(tracking_number)` where not null; index `(vendor_order_id)`, `(company_id, status)`, `(status, estimated_delivery_at)`.

Access: customer reads own order shipments; vendor reads/writes own; Admin reads all and may correct; Super Admin for forced cancellation. Proof-of-delivery is served by a signed URL, never a public path.

## ShippingRate (`shipping_rates`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Governorate | varchar(100) | no | IX | — | |
| City | varchar(100) | no | — | `''` | Empty = whole governorate |
| Method | varchar(20) | no | IX | `Standard` | `Standard`, `Express`, `SameDay` |
| BaseFee | numeric(18,2) | no | — | `0` | |
| PerKgFee | numeric(18,2) | no | — | `0` | |
| FreeAbove | numeric(18,2) | yes | — | null | Order subtotal threshold |
| MinDays | smallint | no | — | `1` | |
| MaxDays | smallint | no | — | `3` | |
| IsActive | boolean | no | IX | `true` | |
| EffectiveFrom | timestamptz | no | — | now | |
| EffectiveTo | timestamptz | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no | — | — | |

Constraints: unique `(governorate, city, method, effective_from)`; index `(governorate, city, is_active)`; check `min_days <= max_days`, fees ≥ 0.

Access: public read of active rates (checkout estimate); Admin writes; vendor read-only unless the platform lets vendors override shipping (policy open, OD-05). No soft delete; rates expire.

## Module access matrix

| Entity | Anonymous | Customer | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| Shipment | — | R own | R/W own | R/W | R/W |
| ShippingRate | R active | R | R | R/W | R/W |

Policy note: actual carriers, coverage and responsibility are open (OD-05); the model supports platform, vendor or third-party fulfilment through `FulfillmentType` and `Carrier` without committing to a provider.
