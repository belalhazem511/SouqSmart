# Domain model — Finance

Spec module: Finance · Entities: **7** · Slice: **S6 Orders, payments & finance** (CommissionRule: S4) · Owner: platform + company
Cross-refs: `01-status-machines.md` (Payment, Refund, Settlement), `01-invariants-and-concurrency.md`, `open-decisions.md` (OD-02/OD-03/OD-04 open).

> Policy status: commission rates, tax rates, payment providers, settlement schedules and refund rules are **not decided**. The model stores configurable rules and immutable snapshots; it never hardcodes a rate or a provider.

```mermaid
erDiagram
    Order ||--o{ PaymentGroup : payment_attempt
    PaymentGroup ||--o{ Payment : contains
    Payment ||--o{ Refund : refunds
    Order ||--o{ Refund : refunded
    VendorOrder ||--o{ FinancialTransaction : ledger
    Company ||--o{ Settlement : receives
    Settlement ||--o{ FinancialTransaction : settles
    CommissionRule ||--o{ OrderItem : snapshotted_as
    Order ||--o{ Invoice : invoices
    Company ||--o{ Invoice : issues
```

## PaymentGroup (`payment_groups`)

The checkout payment attempt. One order may have several groups after retries; only one can reach `Paid`.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| GroupNumber | varchar(32) | no | UQ | — | |
| OrderId | uuid | yes | FK→Order | null | Required when `Purpose = Order` |
| Purpose | varchar(20) | no | — | `Order` | `Order`, `Subscription`, `Other` |
| Status | varchar(20) | no | IX | `Pending` | `Pending`, `Processing`, `Paid`, `Failed`, `Cancelled`, `Expired` |
| Provider | varchar(40) | yes | — | null | Provider code; no assumptions on capabilities |
| TotalAmount | numeric(18,2) | no | — | `0` | |
| Currency | char(3) | no | — | `EGP` | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(group_number)`; partial unique `(order_id) where status = 'Paid'` (one paid attempt per order); index `(order_id, status)`; check `purpose <> 'Order' or order_id is not null`.

Access: customer reads own; vendor never reads another vendor's payments; Admin reads all; Super Admin for financial operations. Webhooks write via the verified provider handler only.

## Payment (`payments`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| PaymentGroupId | uuid | no | FK→PaymentGroup | — | |
| Method | varchar(20) | no | IX | — | `Card`, `Wallet`, `BankTransfer`, `Cod` |
| Provider | varchar(40) | yes | — | null | Null for manual COD/transfer |
| ProviderReference | varchar(120) | yes | UQ | null | Provider transaction id; partial unique |
| Status | varchar(20) | no | IX | `Pending` | See status machine |
| Amount | numeric(18,2) | no | — | — | > 0 |
| Currency | char(3) | no | — | `EGP` | |
| PaidAt | timestamptz | yes | — | null | |
| FailedReason | varchar(500) | yes | — | null | |
| ReceivedById | uuid | yes | FK→UserAccount | null | Admin who confirmed a transfer |
| ProofFileId | uuid | yes | FK→FileAsset | null | Bank-transfer proof |
| IdempotencyRecordId | uuid | yes | FK→IdempotencyRecord | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(provider, provider_reference)` where reference not null; index `(payment_group_id, status)`, `(status, created_at)`; check `amount > 0`.

Access: customer reads own (no provider secrets); vendor reads own settlement-related rows through the finance projection; Admin reads all and confirms manual transfers; Super Admin approves high-risk actions. Card data is **never** stored.

## CommissionRule (`commission_rules`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Scope | varchar(20) | no | IX | `Global` | `Global`, `Category`, `Company`, `Product` |
| CategoryId | uuid | yes | FK→Category | null | Required for `Category` |
| CompanyId | uuid | yes | FK→Company | null | Required for `Company` |
| ProductId | uuid | yes | FK→Product | null | Required for `Product` |
| RatePercent | numeric(5,2) | no | — | — | 0–100; policy value |
| FixedFee | numeric(18,2) | no | — | `0` | |
| EffectiveFrom | timestamptz | no | IX | — | |
| EffectiveTo | timestamptz | yes | — | null | |
| Priority | int | no | — | `0` | Higher wins on overlap |
| IsActive | boolean | no | IX | `true` | |
| CreatedBy | uuid | yes | FK→UserAccount | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: check exactly one target matches `scope`; index `(scope, is_active, effective_from)`, `(category_id)`, `(company_id)`, `(product_id)`; check `rate_percent between 0 and 100`.

Access: Admin/Super Admin write; vendor reads applicable rules (read-only); customer never. Resolution precedence is Global → Category → Product → Company, then priority, then latest `EffectiveFrom`; the resolved rate is snapshotted on `OrderItem`.

## FinancialTransaction (`financial_transactions`)

Append-only ledger. No update, no delete, no negative-amount hiding — signs are explicit.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Type | varchar(20) | no | IX | — | `Sale`, `Commission`, `Refund`, `Payout`, `Adjustment`, `Fee` |
| OrderId | uuid | yes | FK→Order | null | |
| VendorOrderId | uuid | yes | FK→VendorOrder | null | |
| PaymentId | uuid | yes | FK→Payment | null | |
| RefundId | uuid | yes | FK→Refund | null | |
| SettlementId | uuid | yes | FK→Settlement | null | |
| Amount | numeric(18,2) | no | — | — | Signed |
| Currency | char(3) | no | — | `EGP` | |
| Description | varchar(500) | yes | — | null | |
| CreatedAt | timestamptz | no | IX | now | |

Constraints: at least one reference set; index `(vendor_order_id, created_at)`, `(settlement_id)`, `(type, created_at)`.

Access: vendor reads own; Admin reads all; Super Admin for reconciliation. Written only by domain operations (payment capture, refund completion, settlement).

## Settlement (`settlements`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| SettlementNumber | varchar(32) | no | UQ | — | |
| CompanyId | uuid | no | FK→Company | — | |
| PeriodStart | date | no | — | — | |
| PeriodEnd | date | no | — | — | |
| GrossSales | numeric(18,2) | no | — | `0` | |
| CommissionTotal | numeric(18,2) | no | — | `0` | |
| RefundTotal | numeric(18,2) | no | — | `0` | |
| AdjustmentTotal | numeric(18,2) | no | — | `0` | Signed |
| NetPayable | numeric(18,2) | no | — | `0` | `Gross − Commission − Refund + Adjustment` |
| Currency | char(3) | no | — | `EGP` | |
| Status | varchar(20) | no | IX | `Draft` | See status machine |
| ApprovedBy | uuid | yes | FK→UserAccount | null | |
| ApprovedAt | timestamptz | yes | — | null | |
| PaidAt | timestamptz | yes | — | null | |
| PaymentReference | varchar(120) | yes | UQ | null | Bank/provider reference |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(settlement_number)` and `(payment_reference)` where not null; unique `(company_id, period_start, period_end)` (one settlement per period); index `(company_id, status)`; check period order and non-negative commission/refund.

Access: vendor reads own; Admin creates/drafts; **Super Admin approves** and marks paid; customer never.

## Refund (`refunds`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| RefundNumber | varchar(32) | no | UQ | — | |
| PaymentId | uuid | no | FK→Payment | — | Captured payment |
| OrderId | uuid | no | FK→Order | — | |
| VendorOrderId | uuid | yes | FK→VendorOrder | null | Null for order-level refund |
| ReturnRequestId | uuid | yes | FK→ReturnRequest | null | Set when after-sales drives it |
| Amount | numeric(18,2) | no | — | — | > 0, ≤ refundable |
| Currency | char(3) | no | — | `EGP` | |
| Reason | varchar(500) | no | — | — | |
| Status | varchar(20) | no | IX | `Requested` | See status machine |
| RequestedBy | uuid | yes | FK→UserAccount | null | |
| ProcessedBy | uuid | yes | FK→UserAccount | null | |
| ProcessedAt | timestamptz | yes | — | null | |
| ProviderReference | varchar(120) | yes | UQ | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(refund_number)`; index `(payment_id)`, `(order_id)`, `(status)`; partial unique `(provider_reference)` where not null.

Access: customer requests and reads own; vendor reads own vendor-order refunds; Admin approves/processes; Super Admin for manual overrides. Refund amount is validated against captured minus already-refunded.

## Invoice (`invoices`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| InvoiceNumber | varchar(32) | no | UQ | — | |
| Type | varchar(20) | no | IX | `Sale` | `Sale`, `Commission`, `Refund`, `Subscription` |
| OrderId | uuid | yes | FK→Order | null | |
| VendorOrderId | uuid | yes | FK→VendorOrder | null | |
| CompanyId | uuid | yes | FK→Company | null | Issuer for vendor/commission invoices |
| IssuedToUserId | uuid | yes | FK→UserAccount | null | |
| Subtotal | numeric(18,2) | no | — | `0` | |
| TaxTotal | numeric(18,2) | no | — | `0` | Tax policy open |
| Total | numeric(18,2) | no | — | `0` | |
| Currency | char(3) | no | — | `EGP` | |
| PdfFileId | uuid | yes | FK→FileAsset | null | Generated document |
| Status | varchar(20) | no | IX | `Draft` | `Draft`, `Issued`, `Void` |
| IssuedAt | timestamptz | yes | — | null | |
| VoidReason | varchar(300) | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(invoice_number)`; index `(order_id)`, `(company_id, type, issued_at)`; check at least one addressee.

Access: customer reads own sale invoice; vendor reads own sale/commission statements; Admin reads all; Super Admin voids. PDFs are private signed URLs.

## Module access matrix

| Entity | Anonymous | Customer | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| PaymentGroup / Payment | — | R own | R own projection | R all, W manual confirm | R/W |
| CommissionRule | — | — | R applicable | R/W | R/W |
| FinancialTransaction | — | R own order | R own | R all | R |
| Settlement | — | — | R own | R/W draft | R/W approve/pay |
| Refund | — | R/W request own | R own vendor order | R/W process | R/W override |
| Invoice | — | R own | R own | R all | R/W void |

Financial invariant: no row in `payments`, `refunds`, `settlements`, `invoices` or `financial_transactions` is ever deleted; corrections are new signed rows.
