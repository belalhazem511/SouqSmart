# Domain model — After-sales

Spec module: After-sales · Entities: **3** · Slice: **S9 After-sales & support** · Owner: customer + company
Cross-refs: `01-status-machines.md` (ReturnRequest), `01-domain-model-finance.md` (Refund), `01-domain-model-orders.md`, `open-decisions.md` (OD-04/OD-34).

> Policy status: return window, warranty length, who pays return shipping and consumer rights are **undecided** (OD-04). The model does not hardcode a window duration; the clock/guards are configuration.

```mermaid
erDiagram
    Order ||--o{ ReturnRequest : returned
    VendorOrder ||--o{ ReturnRequest : vendor_part
    CustomerProfile ||--o{ ReturnRequest : requests
    ReturnRequest ||--o{ ReturnItem : contains
    OrderItem ||--o{ ReturnItem : returned_item
    OrderItem ||--o{ Warranty : covered_by
    Company ||--o{ Warranty : provides
    ReturnRequest ||--o| Refund : refunds
```

## ReturnRequest (`return_requests`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| ReturnNumber | varchar(32) | no | UQ | — | |
| OrderId | uuid | no | FK→Order | — | |
| VendorOrderId | uuid | yes | FK→VendorOrder | null | |
| CustomerUserId | uuid | no | FK→UserAccount | — | |
| Status | varchar(20) | no | IX | `Requested` | See status machine |
| Reason | varchar(30) | no | IX | — | `Damaged`, `WrongItem`, `NotAsDescribed`, `ChangedMind`, `Faulty`, `Other` |
| Description | varchar(1000) | yes | — | null | |
| EvidenceFileIds | jsonb | no | — | `[]` | Array of `FileAsset` ids; validated in handler |
| RequestedAt | timestamptz | no | IX | now | |
| ApprovedAt | timestamptz | yes | — | null | |
| ReceivedAt | timestamptz | yes | — | null | |
| ResolvedAt | timestamptz | yes | — | null | |
| RefundId | uuid | yes | FK→Refund | null | Set when refund completes |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(return_number)`; index `(order_id)`, `(customer_user_id, created_at desc)`, `(status)`.

Access: customer reads/creates own; vendor reads/decides own vendor-order returns; Admin reads all and can override; Super Admin for policy exceptions. Return eligibility (window, item state) is validated in the handler and configured, not hardcoded.

## ReturnItem (`return_items`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| ReturnRequestId | uuid | no | FK→ReturnRequest | — | |
| OrderItemId | uuid | no | FK→OrderItem | — | |
| Quantity | int | no | — | — | ≤ ordered − already returned |
| Reason | varchar(500) | yes | — | null | Item-specific note |
| Condition | varchar(20) | no | — | `Unopened` | `Unopened`, `Opened`, `Damaged`, `Faulty` |
| RefundAmount | numeric(18,2) | no | — | `0` | Rounded share of the line |
| CreatedAt | timestamptz | no | — | now | |

Constraints: unique `(return_request_id, order_item_id)`; check `quantity > 0`, `refund_amount >= 0`.

Access: same as the return request; amounts are computed by the server from the order snapshot.

## Warranty (`warranties`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| OrderItemId | uuid | no | FK→OrderItem | — | |
| CompanyId | uuid | no | FK→Company | — | Provider of the warranty |
| StartDate | date | no | — | — | Usually delivery date |
| EndDate | date | no | IX | — | Duration configured per offer/terms; not hardcoded |
| TermsAr / TermsEn | text | yes | — | null | |
| Status | varchar(20) | no | IX | `Active` | `Active`, `Claimed`, `Expired`, `Void` |
| ClaimedAt | timestamptz | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(order_item_id, company_id)`; index `(company_id, status, end_date)`; check `end_date >= start_date`.

Access: customer reads own; vendor reads/updates own; Admin reads all. Warranty **claims** are a Phase 2 route gap; the status fields exist so no schema rewrite is needed.

## Module access matrix

| Entity | Anonymous | Customer | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| ReturnRequest | — | R/W own | R/W own vendor orders | R/W | R/W |
| ReturnItem | — | R own | R own | R all | R |
| Warranty | — | R own | R/W own | R/W | R/W |

Non-destructive rule: a return never deletes an order item or a payment; it adds records and state changes.
