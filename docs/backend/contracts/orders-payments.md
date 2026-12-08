# Contract — Orders & payments (15 routes)

Owner modules: `01-domain-model-orders.md`, `01-domain-model-finance.md`, `01-domain-model-shipping.md`, `01-domain-model-sales.md`.

Entities: `Order`, `VendorOrder`, `OrderItem`, `OrderStatusHistory`, `PaymentGroup`, `Payment`, `Refund`, `Invoice`, `FinancialTransaction`, `Settlement`, `Shipment`, `CommissionRule`, `InventoryReservation`, `Inventory`, `Coupon`, `IdempotencyRecord`, `FileAsset`, `AuditLog`.

Money and state rules: INV-30…INV-48, status tables §1–§5 of `01-status-machines.md`. **Nothing here is ever deleted** (OD-21).

Shared DTOs:

- `OrderSummaryDto` — `{ id, orderNumber, status, placedAt, itemCount, grandTotal: MoneyDto, vendorCount, paymentStatus, canCancel, hasOpenReturn }`
- `OrderDetailDto` — `OrderSummaryDto` + `{ items: OrderItemDto[], vendorOrders: VendorOrderSummaryDto[], totals: OrderTotalsDto, shippingAddress: AddressSnapshotDto, billingAddress?, payment: PaymentSummaryDto, invoices: InvoiceRefDto[], timeline: StatusEventDto[], notes? }`
- `OrderItemDto` — `{ id, vendorOrderId, productId, variantId, productNameAr, productNameEn, variantNameAr, variantNameEn, sku, attributes: { code, valueAr, valueEn }[], unitPrice, quantity, discount, tax, lineTotal, commissionRate?, status, imageUrl?, canReview, canReturn }` — all names/prices are **snapshots** (INV-32)
- `OrderTotalsDto` — `{ subtotal, discountTotal, taxTotal, shippingTotal, grandTotal, currency, taxBreakdown?: TBD(OD-04) }`
- `VendorOrderSummaryDto` — `{ id, vendorOrderNumber, companyId, companyNameAr, companyNameEn, status, subtotal, commissionTotal?, vendorPayableTotal?, shippedAt?, deliveredAt? }`
- `PaymentSummaryDto` — `{ paymentGroupId, status, method, amount: MoneyDto, paidAt?, providerReference?, instructions? }`

---

#### `GET /orders`

| Field | Value |
|---|---|
| Purpose | List own purchases |
| Access | `customer` / `business` |
| Request | query `status?` (repeatable), `createdFrom?`, `createdTo?`, `q?` (order number), `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<OrderSummaryDto>` |
| Status codes | `200`, `400`, `401` |
| Error codes | `UNAUTHORIZED`, `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset, default `-placedAt`; sort `placedAt`, `grandTotal`, `status` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Order`, `VendorOrder` (count), `OrderItem` (count), `PaymentGroup` |
| INV / RACE | **INV-07** (own orders only), INV-08 (archived catalog still readable via snapshots) |

---

#### `GET /orders/:id`

| Field | Value |
|---|---|
| Purpose | Order details |
| Access | `customer` / `business` (own); `admin` (any, audited) |
| Request | path `id` (uuid or `orderNumber`) |
| Response | `200 OrderDetailDto` |
| Status codes | `200`, `401`, `404` |
| Error codes | `UNAUTHORIZED`, `NOT_FOUND` (not owned → `404`, INV-02) |
| Page / sort / filter | items inline (an order has few lines); `timeline` is bounded to the last 50 events |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Order`, `VendorOrder`, `OrderItem`, `OrderStatusHistory`, `PaymentGroup`, `Payment`, `Invoice`, `Shipment` (summary) |
| INV / RACE | INV-07, INV-32, INV-38 |

---

#### `GET /orders/:id/tracking`

| Field | Value |
|---|---|
| Purpose | Track the order and its vendor sub-orders |
| Access | `customer` / `business` (own); `admin`; `vendor` for its own vendor order |
| Request | path `id`; query `includeEvents?` (default `true`) |
| Response | `200 OrderTrackingDto` — `{ orderId, orderStatus, shipments: [{ shipmentId, vendorOrderId, companyNameAr, companyNameEn, carrier?, trackingNumber?, status, estimatedDelivery?, events: [{ at, code, descriptionAr, descriptionEn }], proofOfDeliveryUrl? }], vendorOrders: VendorOrderSummaryDto[], lastUpdatedAt }` |
| Status codes | `200`, `401`, `404` |
| Error codes | `NOT_FOUND` |
| Page / sort / filter | events per shipment capped at 100, newest first |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Shipment`, `VendorOrder`, `Order` |
| INV / RACE | INV-07, INV-02 (a vendor sees only its own shipment) |

Notes: shipment aggregation across carriers and proof-of-delivery files are **OD-35** (Phase 3). In v1 a shipment with no carrier has `status` from the vendor order and empty `events` — never invented tracking steps. `proofOfDeliveryUrl` is a short-lived signed URL, and its presence is `TBD(OD-05)` until fulfilment responsibility is agreed.

---

#### `POST /orders/:id/cancel`

| Field | Value |
|---|---|
| Purpose | Request an eligible cancellation |
| Access | `customer` / `business` (own) |
| Request | `CancelOrderRequest` — `reason` (enum: `ChangedMind`, `WrongItem`, `Duplicate`, `PaymentIssue`, `Other`), `note?`, `scope?: { vendorOrderIds?: uuid[], items?: [{ orderItemId, quantity }] }` (omit = whole order) |
| Response | `200 OrderDetailDto` (own) + `{ refund?: RefundSummaryDto }` when money was captured |
| Status codes | `200`, `400`, `401`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `CANCEL_NOT_ALLOWED` (state forbids; `detail` names the blocking vendor order), `ILLEGAL_STATE_TRANSITION`, `ORDER_ALREADY_PAID` (needs a return/refund path instead), `REFUND_EXCEEDS_CAPTURED` |
| Page / sort / filter | n/a |
| Idempotency | Not auto-keyed; a repeat after `Cancelled` returns `409 CANCEL_NOT_ALLOWED` with the current state (deliberate — a client must not silently think it cancelled twice) |
| Transitions | `Order`: `PendingPayment → Cancelled` (customer, no capture); `VendorOrder`: `PendingPayment`/`Paid` (pre-accept) `→ Cancelled`; **parent recalculation runs in the same transaction**; `InventoryReservation[]`: `Active/Confirmed → Released`; `PaymentGroup`: `Pending/Authorized → Cancelled` |
| Entities touched | `Order`, `VendorOrder`, `OrderStatusHistory`, `InventoryReservation`, `Inventory`, `InventoryTransaction`, `PaymentGroup`, `Payment` (cancel), `Refund` (when captured), `AuditLog`, `Notification` |
| INV / RACE | **INV-36** (parent derivation), INV-45; **RACE-05** (late capture after cancel), **RACE-17** (double stock release) |

Notes: after `Paid` a customer cannot cancel from this route — `CANCEL_NOT_ALLOWED` with `detail = "USE_RETURN_OR_REFUND"`, because money movement needs an approved refund (OD-34). Admin/force cancellation is `/admin/*` (proposed) and the Super Admin `ForceCancel` transition. Release is conditional `Active → Released` so expiry cannot double-release (RACE-17).

---

#### `GET /orders/:id/invoices`

| Field | Value |
|---|---|
| Purpose | Retrieve invoices for the order |
| Access | `customer` / `business` (own); `admin` |
| Request | path `id`; query `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<InvoiceDto>` — `{ id, invoiceNumber, issuedAt, status: "Issued"\|"Void", total: MoneyDto, taxTotal: MoneyDto, pdf: { url, expiresAt } \| null, voidReason? }` |
| Status codes | `200`, `401`, `404` |
| Error codes | `NOT_FOUND`, `PDF_NOT_AVAILABLE` (invoice exists, PDF not generated yet) |
| Page / sort / filter | offset, default `-issuedAt` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Invoice`, `Order`, `FileAsset` |
| INV / RACE | **INV-48** — invoices are never deleted; a wrong one is `Void` + a new one |

Notes: invoice **content** (tax numbers, legal wording, e-invoicing format) is `TBD(OD-04)` and must not be invented. The route and the `status` field exist now; the PDF generator is Phase 3. `pdf.url` is a signed URL (≤ 5 min) and ownership is re-checked on every call.

---

#### `GET /vendor/orders`

| Field | Value |
|---|---|
| Purpose | List own sales orders (vendor sub-orders) |
| Access | `vendor` (`owner`, `manager`, `staff`) |
| Request | query `status?` (repeatable), `createdFrom?`, `createdTo?`, `q?` (vendor order number), `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<VendorOrderListDto>` — `{ id, vendorOrderNumber, orderId, orderNumber, status, placedAt, itemCount, subtotal, commissionTotal?, vendorPayableTotal?, customerCity, needsAction }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `MEMBERSHIP_REQUIRED`, `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset, default `-placedAt`; sort `placedAt`, `status`, `subtotal` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `VendorOrder`, `Order`, `OrderItem`, `Address` (city only) |
| INV / RACE | **INV-02, INV-07** — scoped to the caller's company; another company's vendor order id returns `404` |

Notes: `needsAction` is a computed hint (`Paid` awaiting accept, `Processing` with unshipped items) so the vendor dashboard needs no client-side inference. Customer PII in this list is restricted to city — full address only in the detail route.

---

#### `GET /vendor/orders/:id`

| Field | Value |
|---|---|
| Purpose | View own vendor order |
| Access | `vendor` (`owner`, `manager`, `staff`) |
| Request | path `id` |
| Response | `200 VendorOrderDetailDto` — `{ vendorOrder, items: OrderItemDto[], customer: { displayName, phone, shippingAddress }, shipments: ShipmentDto[], totals: { subtotal, commissionTotal?, vendorPayableTotal?, currency }, allowedTransitions: string[], history: StatusEventDto[] }` |
| Status codes | `200`, `403`, `404` |
| Error codes | `NOT_FOUND`, `MEMBERSHIP_REQUIRED` |
| Page / sort / filter | items inline; history last 50 |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `VendorOrder`, `OrderItem`, `Order`, `Address`, `Shipment`, `OrderStatusHistory` |
| INV / RACE | INV-02, INV-07, INV-32 |

Notes: `allowedTransitions` is derived from the status table and the caller's role — it is a convenience projection, and the server re-validates on write. Commission is shown as an amount, never as a rate the vendor could recompute differently: the rate is snapshotted per item (`TBD(OD-02)` for who sets it).

---

#### `PATCH /vendor/orders/:id/status`

| Field | Value |
|---|---|
| Purpose | Advance the fulfilment state |
| Access | `vendor` (`owner`, `manager`) for most transitions; `staff` read-only |
| Request | `UpdateVendorOrderStatusRequest` — `action: "Accept"\|"Reject"\|"ShipPartial"\|"ShipAll"\|"Deliver"`, `reason?` (required for `Reject`), `shipment?: { carrier, trackingNumber?, items: [{ orderItemId, quantity }] }`, `proofOfDeliveryFileAssetId?` (for `Deliver` when carrier events are absent) |
| Response | `200 VendorOrderDetailDto` + `ETag` |
| Status codes | `200`, `400`, `403`, `404`, `409`, `412`, `428` |
| Error codes | `VALIDATION_ERROR`, `ILLEGAL_STATE_TRANSITION`, `CONCURRENCY_CONFLICT`, `PRECONDITION_REQUIRED`, `IDEMPOTENCY_IN_PROGRESS` |
| Page / sort / filter | n/a |
| Idempotency | `Idempotency-Key` **required when `action` creates a shipment** (`ShipPartial`/`ShipAll`); other actions are naturally guarded by the state check |
| Transitions | `VendorOrder`: `Paid → Processing` (Accept), `Paid → Cancelled` (Reject), `Processing → PartiallyShipped` (ShipPartial), `Processing/PartiallyShipped → Shipped` (ShipAll), `Shipped → Delivered` (Deliver). **Parent `Order` is re-derived in the same transaction** |
| Entities touched | `VendorOrder`, `Order`, `OrderItem` (per-item shipped qty), `Shipment`, `ShipmentEvent`, `OrderStatusHistory`, `InventoryReservation` (`Confirmed`), `Inventory`, `InventoryTransaction`, `Refund`/`PaymentGroup` (on Reject), `AuditLog`, `Notification` |
| INV / RACE | **INV-36**, INV-33/INV-34, INV-45; RACE-17 (release on Reject only once), RACE-18 (role revoked mid-flight) |

Notes: this one route carries four transitions by design (the registry has a single status endpoint); it is a **command dispatcher**, not a free-form status write — the body never accepts a target status. `Reject` releases reservations and triggers a refund arrangement, so it is audited and notifies the customer. Delivering without carrier evidence requires `proofOfDeliveryFileAssetId`; without either → `400 VALIDATION_ERROR`.

---

#### `POST /payments`

| Field | Value |
|---|---|
| Purpose | Initiate (or retry into a new attempt) a payment |
| Access | `customer` / `business` (own order) |
| Request | `InitiatePaymentRequest` — `orderId`, `paymentGroupId?` (omit = current group), `method: "Card"\|"Wallet"\|"BankTransfer"\|"Cod"`, `returnUrl?` (provider redirect, allow-listed origin only) |
| Response | `201 PaymentAttemptDto` — `{ paymentId, paymentGroupId, status: "Pending", method, amount: MoneyDto, redirectUrl?, clientSecretRef? /* provider-agnostic handle */, expiresAt, instructions? }` |
| Status codes | `201`, `400`, `401`, `403`, `404`, `409`, `429` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `ORDER_ALREADY_PAID`, `PAYMENT_AMOUNT_MISMATCH`, `PAYMENT_METHOD_UNAVAILABLE`, `ILLEGAL_STATE_TRANSITION`, `RATE_LIMITED` |
| Page / sort / filter | n/a |
| Idempotency | **`Idempotency-Key` required** — a duplicate must not create a second charge attempt (RACE-03/04 family) |
| Transitions | `PaymentGroup`: `— → Pending` (or reuse); `Payment`: `— → Pending`; `Order`: stays `PendingPayment` |
| Entities touched | `PaymentGroup`, `Payment`, `Order`, `IdempotencyRecord`, `AuditLog` |
| INV / RACE | INV-40, INV-41, INV-43 (**no card data**); RACE-04 (no double capture) |

Notes: the API never accepts card numbers, CVV or expiry (INV-43) — the provider's hosted field/redirect handles them; this route returns an opaque handle only. `amount` equals the amount due; a client-sent amount is ignored and a mismatch in `expectedAmount` (if sent) is `409 PAYMENT_AMOUNT_MISMATCH`. Provider choice and collection model are **TBD(OD-03)**; `PAYMENT_METHOD_UNAVAILABLE` is the correct answer for a method without an approved provider.

---

#### `GET /payments/:id`

| Field | Value |
|---|---|
| Purpose | Payment status |
| Access | `customer` / `business` (own); `admin`; `vendor` (own order's payment status, **amount only**, no method details) |
| Request | path `id` |
| Response | `200 PaymentDto` — `{ id, paymentGroupId, orderId, status, method, amount: MoneyDto, createdAt, paidAt?, failureReason?, providerReference?, refundedTotal, refundableRemaining }` |
| Status codes | `200`, `401`, `404` |
| Error codes | `NOT_FOUND` |
| Page / sort / filter | n/a |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Payment`, `PaymentGroup`, `Order`, `Refund` (totals) |
| INV / RACE | INV-07, INV-43; **`no-store`** caching |

---

#### `POST /payments/:id/retry`

| Field | Value |
|---|---|
| Purpose | Retry an eligible failed payment |
| Access | `customer` / `business` (own) |
| Request | `RetryPaymentRequest` — `method?` (defaults to the failed attempt's method) |
| Response | `201 PaymentAttemptDto` (**a new `Payment` row**; the failed one is immutable history) |
| Status codes | `201`, `400`, `401`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `ILLEGAL_STATE_TRANSITION` (only `Failed`/`Expired` are retryable), `ORDER_ALREADY_PAID`, `PAYMENT_METHOD_UNAVAILABLE`, `IDEMPOTENCY_IN_PROGRESS` |
| Page / sort / filter | n/a |
| Idempotency | **`Idempotency-Key` required**; replay returns the same new attempt |
| Transitions | `Payment`: `Failed → (no transition)` — the retry creates a new `Payment`; `PaymentGroup` may return to `Pending` |
| Entities touched | `Payment`, `PaymentGroup`, `Order`, `IdempotencyRecord` |
| INV / RACE | INV-41 (never retry a captured payment), INV-40; RACE-04 |

---

#### `POST /payments/:id/transfer-proof`

| Field | Value |
|---|---|
| Purpose | Submit bank-transfer proof for manual confirmation |
| Access | `customer` / `business` (own) |
| Request | `SubmitTransferProofRequest` — `fileAssetId`, `transferReference`, `transferDate`, `declaredAmount: MoneyDto`, `senderBankName?` |
| Response | `202 Accepted` — `{ paymentId, status: "Pending", reviewEtaHours?: TBD(OD-03), proof: DocumentRefDto }` |
| Status codes | `202`, `400`, `401`, `403`, `404`, `409`, `413`, `415` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `PAYMENT_AMOUNT_MISMATCH` (declared ≠ due), `ILLEGAL_STATE_TRANSITION` (only a `Pending` bank-transfer payment), `PAYLOAD_TOO_LARGE`, `UNSUPPORTED_MEDIA_TYPE` |
| Page / sort / filter | n/a |
| Idempotency | **`Idempotency-Key` required**; a second proof for the same payment supersedes the pending one (both rows retained) |
| Transitions | none — the payment stays `Pending`; an **admin** confirmation is what makes it `Paid` (there is no auto-capture from a proof) |
| Entities touched | `Payment`, `FileAsset`, `AuditLog`, `Notification` |
| INV / RACE | **INV-41** (a manual transfer becomes `Paid` only via explicit confirmation with `ReceivedById` + proof), INV-43 |

Notes: `declaredAmount` is what the customer claims; the **server** compares the amount due and rejects an unequal one. Reconciliation of the actual bank credit is a settlement concern (`/admin/settlements`) and is `TBD(OD-03)`.

---

#### `POST /webhooks/payments/:provider`

| Field | Value |
|---|---|
| Purpose | Receive a verified provider event |
| Access | `anonymous` + provider signature (**never** a user identity) |
| Request | raw body + provider signature header (provider-specific name); no JSON DTO is the contract — the **verified event** is mapped server-side to `eventId`, `type`, `paymentReference`, `amount`, `currency`, `status` |
| Response | `200 { "received": true }` (also for a duplicate); `401` on a bad signature |
| Status codes | `200`, `400`, `401`, `413` |
| Error codes | `WEBHOOK_SIGNATURE_INVALID`, `WEBHOOK_EVENT_UNKNOWN` (logged, still `200`), `PAYLOAD_TOO_LARGE`, `BAD_REQUEST` |
| Page / sort / filter | n/a |
| Idempotency | By `(provider, providerReference)` unique + `IdempotencyRecord` scope `webhook.<provider>`; duplicate ⇒ `200`, no second ledger row (RACE-04) |
| Transitions | `Payment`: `Pending/Authorized → Paid` (Capture), `→ Failed` (Fail), `Paid → PartiallyRefunded/Refunded` (Refund events); and the resulting `PaymentGroup`, `Order`/`VendorOrder` derivation |
| Entities touched | `Payment`, `PaymentGroup`, `Refund`, `FinancialTransaction`, `Order`, `VendorOrder`, `OrderStatusHistory`, `IdempotencyRecord`, `Invoice`, `Notification`, `AuditLog` |
| INV / RACE | **INV-41, INV-42, INV-45**; **RACE-04** (duplicate webhook), **RACE-05** (late capture after cancel → recorded for reconciliation, not applied) |

Notes: signature verification happens **before** JSON parsing (global §12). Unknown event types return `200` (a `4xx` makes providers retry forever). A capture for a `Cancelled`/`Expired` group is stored for reconciliation and **not** applied; the refund is a human decision. Nothing about provider names, secrets or endpoints appears here — the `:provider` segment is matched against configuration, and an unknown provider is `404` without echoing the value.

---

#### `GET /vendor/settlements`

| Field | Value |
|---|---|
| Purpose | View own settlements |
| Access | `vendor` (`owner`, `manager`) |
| Request | query `status?`, `periodFrom?`, `periodTo?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<SettlementDto>` — `{ id, period: { from, to }, status, grossSales, commissionTotal, refundTotal, adjustmentTotal, netPayable, currency, approvedAt?, paidAt?, paymentReference? }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `MEMBERSHIP_REQUIRED`, `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset, default `-period.to`; sort `period`, `netPayable`, `status` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Settlement`, `FinancialTransaction`, `Company` |
| INV / RACE | **INV-46** (`NetPayable` formula), INV-02; schedule/commission source is **TBD(OD-02)** |

Notes: settlement **generation** is a system job, not a vendor route. `commissionTotal` is shown but its rate source and precedence are `TBD(OD-02)`; the contract exposes the amount, not the rule. A vendor never sees another company's settlement (INV-07).

---

#### `GET /vendor/transactions`

| Field | Value |
|---|---|
| Purpose | View own financial transactions (ledger) |
| Access | `vendor` (`owner`, `manager`) |
| Request | query `type?` (`Sale`, `Commission`, `Refund`, `Payout`, `Adjustment`), `periodFrom?`, `periodTo?`, `orderId?`, `settlementId?`, `sort`, `pageIndex`, `pageSize`, `cursor?` |
| Response | `200 PaginatedResponse<FinancialTransactionDto>` — `{ id, occurredAt, type, amount (signed), currency, sign: "Credit"\|"Debit", reference: { orderId?, vendorOrderId?, settlementId?, refundId? }, descriptionAr?, descriptionEn?, runningBalance? }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `MEMBERSHIP_REQUIRED`, `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset for period-scoped queries, cursor for long histories; default `-occurredAt` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `FinancialTransaction`, `Settlement`, `Refund`, `VendorOrder` |
| INV / RACE | **INV-45** (append-only, never edited), INV-07 |

Notes: amounts are signed and direction is explicit (`sign`), so a client never infers credit/debit from a type string. `runningBalance` is computed for the requested window and is `null` when filters make it meaningless (e.g. filtering by `orderId`) — returning a wrong balance is worse than returning none.

---

## Order status derivation (deliverable rule)

**Rule:** the parent `Order.Status` is a **projection** of its `VendorOrder` rows, computed by one domain service and persisted on the parent **inside the same database transaction** as the vendor-order change that triggered it. No route ever sets a parent status directly except the three documented parent-only transitions (customer cancel before payment, payment-window expiry, Super Admin force-cancel).

Derivation table (first matching rule wins; "all" means all non-cancelled vendor orders):

| Condition on vendor orders | Parent `Order.Status` |
|---|---|
| all `Cancelled` (or every item refunded) | `Cancelled` (or `Refunded` if captured money was fully refunded) |
| any `PendingPayment` and payment not captured | `PendingPayment` |
| all paid-or-later, none `Processing`/shipped | `Paid` |
| any `Processing`, none shipped | `Processing` |
| ≥ 1 `Shipped`/`Delivered`, not all shipped | `PartiallyShipped` |
| all `Shipped`/`Delivered`, none delivered | `Shipped` |
| all `Delivered` | `Delivered` |
| all `Completed` (or return windows elapsed) | `Completed` |
| refunds complete and cover captured amount | `Refunded` |

Invariant: **INV-36** — a parent can never be `Completed`/`Delivered` while a vendor order is open, and a recalculation test compares stored vs derived for every order. A mismatch is a data defect and must be repaired, not patched in a read handler.

Routes that trigger a derivation (all of them, exhaustively):

| Route | Trigger |
|---|---|
| `POST /checkout/confirm` | creates parent + vendor orders |
| `POST /orders/:id/cancel` | vendor order cancel + release |
| `PATCH /vendor/orders/:id/status` | Accept / Reject / ShipPartial / ShipAll / Deliver |
| `POST /webhooks/payments/:provider` | capture moves vendor orders `PendingPayment → Paid`; refund events move `→ PartiallyRefunded/Refunded` |
| `POST /payments/:id/retry` | indirectly, via a later capture webhook — not directly |
| `POST /admin/returns/:id/approve-refund` *(proposed)* | refund completion → `PartiallyRefunded`/`Refunded` |
| `POST /admin/orders/:id/force-cancel` *(proposed)* | Super Admin force-cancel |
| System jobs: payment-window expiry, return-window completion | `PendingPayment → Cancelled`, `Delivered → Completed` |

No other route may change an order status. A handler that edits `Order.Status` outside this table is a defect by definition.
