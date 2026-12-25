# Phase 1 — Status machines

Status: **design** · Date: 2026-12-08 · Applies to OD-26 (accepted: enums + documented transition tables)
Scope: this file defines states and legal transitions. **No code, enum or check constraint is written in Phase 1.**

## Global rules

1. A transition is executed only by a domain method on the aggregate; handlers never assign `Status`.
2. Every transition validates the current state, the actor and the guard in one transaction. An illegal transition returns `409 CONFLICT` with the current state.
3. Side effects marked *outbox* are written to the outbox in the same transaction and delivered asynchronously; they are never an inline HTTP call.
4. Actors: **Customer** (buyer), **Vendor** (company staff with membership), **Provider** (service provider), **Admin**, **Super Admin**, **System** (job/webhook/domain service).
5. Timestamps are set by the transition (`AcceptedAt`, `PaidAt`, …); they are not client inputs.
6. "Terminal" means no further transition except an explicit admin reversal where stated. Financial and order rows are never deleted.
7. The state vocabulary is a **default**; it needs business sign-off (OD-42) before the first slice that uses it. Names may change; the transition shape should not.

---

## 1. Order (`OrderStatus`)

States: `PendingPayment`, `Paid`, `Processing`, `PartiallyShipped`, `Shipped`, `Delivered`, `Completed`, `Cancelled`, `Refunded`.

| From | Event | To | Actor | Guard | Side effects |
|---|---|---|---|---|---|
| — | PlaceOrder | PendingPayment | Customer | cart valid; all items re-priced; stock reserved; coupon valid; idempotency key new | create VendorOrders + OrderItems + snapshots + PaymentGroup; reserve stock; history |
| PendingPayment | ConfirmPayment | Paid | System | verified, idempotent payment for the full total | mark payment; notify vendors; history |
| PendingPayment | Cancel | Cancelled | Customer / Admin | no captured payment | release reservations; cancel payment group; history |
| PendingPayment | Expire | Cancelled | System | payment window elapsed | release reservations; history |
| Paid | StartFulfilment | Processing | System | at least one VendorOrder Processing | history |
| Processing | PartialShip | PartiallyShipped | System | ≥ 1 VendorOrder Shipped and not all | history |
| PartiallyShipped | ShipAll | Shipped | System | every VendorOrder Shipped/Delivered | history |
| Shipped | DeliverAll | Delivered | System | every VendorOrder Delivered | history; start return window |
| Delivered | Complete | Completed | System | return window elapsed; no open ReturnRequest | history |
| Paid / Processing / PartiallyShipped / Shipped | CancelRemaining | Cancelled | Admin | every open VendorOrder cancelled; refund arranged | refund; history; audit |
| Delivered / Completed | FullyRefunded | Refunded | System | all refunds Completed and cover the captured amount | history |
| any non-terminal | ForceCancel | Cancelled | Super Admin | explicit reason; audit | refund/stock release; audit |

Notes: the parent status is **derived** from its vendor orders by a domain service and persisted for querying; direct parent-only transitions are only the customer cancel before payment, the expiry job and admin force-cancel. A completed order can still receive a warranty claim, which does not change order status.

---

## 2. VendorOrder (`VendorOrderStatus`)

States: `PendingPayment`, `Paid`, `Processing`, `PartiallyShipped`, `Shipped`, `Delivered`, `Completed`, `Cancelled`, `PartiallyRefunded`, `Refunded`.

| From | Event | To | Actor | Guard | Side effects |
|---|---|---|---|---|---|
| — | CreateFromOrder | PendingPayment | System | parent order placed | snapshot items; reserve stock |
| PendingPayment | MarkPaid | Paid | System | parent payment group Paid | notify vendor |
| Paid | Accept | Processing | Vendor | stock available | `AcceptedAt`; history |
| Paid | Reject | Cancelled | Vendor | no shipment | release stock; refund; parent recalc; history |
| Paid | CancelByAdmin | Cancelled | Admin | reason; refund arranged | release stock; refund; audit |
| Processing | ShipPartial | PartiallyShipped | Vendor | shipment created for ≥ 1 item | `ShippedAt` for those items; history |
| Processing / PartiallyShipped | ShipAll | Shipped | Vendor | every item shipped | `ShippedAt`; history |
| Shipped | Deliver | Delivered | Vendor / System | POD or carrier event | `DeliveredAt`; start warranty; history |
| Delivered | Complete | Completed | System | return window elapsed; no open return | vendor payable finalized; history |
| Cancelled / Paid / Processing | RefundFull | Refunded | System | refund Completed for remaining | ledger; history |
| PartiallyShipped / Shipped / Delivered | RefundPartial | PartiallyRefunded | System | partial refund Completed | ledger; history |
| any non-terminal | ForceCancel | Cancelled | Super Admin | reason; audit | refund/stock; audit |

Forbidden: `PendingPayment → Processing` (payment must be confirmed first); `Shipped → Cancelled` (use a return/refund); `Completed → Delivered` (no backwards states).

COD exception (S11 part 4, `aa70a61`): `PendingPayment → Processing` IS permitted when the stored payment method is `Cod` (cash is collected at delivery). Prepaid orders still require `Paid` first. The domain rule is `VendorOrder.CanTransitionTo(target, cashOnDelivery)`; the handler passes `cashOnDelivery = pending payment method is Cod`.

---

## 3. Payment (`PaymentStatus`)

States: `Pending`, `Authorized`, `Paid`, `PartiallyRefunded`, `Refunded`, `Failed`, `Cancelled`, `Expired`.

| From | Event | To | Actor | Guard | Side effects |
|---|---|---|---|---|---|
| — | Create | Pending | System | checkout or billing initiated | provider reference (if any) |
| Pending | Authorize | Authorized | Provider / System | verified provider response | — |
| Pending / Authorized | Capture | Paid | System | verified webhook; amount equals expected; event not processed before | mark group Paid; ledger; order Paid; outbox |
| Pending / Authorized | Fail | Failed | Provider / System | provider failure | group Failed; allow a new attempt |
| Pending / Authorized | Cancel | Cancelled | Customer / Admin | not captured | group Cancelled |
| Pending / Authorized | Expire | Expired | System | timeout | group Expired |
| Paid | RefundPartial | PartiallyRefunded | System | refund Completed and amount < captured | ledger |
| Paid / PartiallyRefunded | RefundFull | Refunded | System | refunds cover captured amount | ledger; order/vendor-order status recalc |
| Failed | Retry | — | Customer | new Payment row / new group | not a transition |

Forbidden: a `Paid` payment never returns to `Pending`; a duplicate webhook is a no-op (same provider reference, idempotent record); COD is `Paid` only after collection, never at shipment.

---

## 4. Refund (`RefundStatus`)

States: `Requested`, `Approved`, `Processing`, `Completed`, `Rejected`, `Failed`, `Cancelled`.

| From | Event | To | Actor | Guard | Side effects |
|---|---|---|---|---|---|
| — | Request | Requested | Customer / Admin | amount ≤ captured − already refunded; return approved when linked | — |
| Requested | Approve | Approved | Admin | policy guard (return/eligibility) | — |
| Requested | Reject | Rejected | Admin | reason | notify customer |
| Approved | Process | Processing | Admin / System | provider ready | provider call (outbox) |
| Processing | Succeed | Completed | System | verified provider callback | ledger; payment status; order status; invoice credit |
| Processing | Fail | Failed | System | provider failure | notify admin |
| Failed | Retry | Processing | Admin / System | retry allowed | new provider attempt |
| Requested / Approved | Cancel | Cancelled | Admin | not processed | — |
| Requested | Cancel | Cancelled | Customer | not yet approved | — |

Forbidden: refund > captured; two `Processing` provider attempts for the same refund without a new attempt id; completing a refund twice (unique provider reference).

---

## 5. Settlement (`SettlementStatus`)

States: `Draft`, `PendingApproval`, `Approved`, `Processing`, `Paid`, `Failed`, `Cancelled`.

| From | Event | To | Actor | Guard | Side effects |
|---|---|---|---|---|---|
| — | Generate | Draft | System | period closed; every transaction reconciled | totals computed |
| Draft | Submit | PendingApproval | Admin | no unreconciled item; period unique | — |
| PendingApproval | Approve | Approved | Super Admin | approval permission | `ApprovedBy/At` |
| PendingApproval | Reject | Draft | Super Admin | reason | notify admin |
| Approved | Process | Processing | Admin / System | bank/provider ready | payout instruction |
| Processing | ConfirmPaid | Paid | System | bank/provider confirmation; unique reference | ledger payout; notify vendor |
| Processing | Fail | Failed | System | provider failure | notify |
| Failed | Retry | Processing | Admin | retry allowed | new attempt |
| Draft / PendingApproval | Cancel | Cancelled | Super Admin | reason | — |

Forbidden: `Paid → Processing`; payout without `Approved`; two settlements for the same company/period (unique constraint).

---

## 6. QuotationRequest (`QuotationRequestStatus`)

States: `Draft`, `Submitted`, `Open`, `OffersReceived`, `Converted`, `Expired`, `Cancelled`, `Closed`.

| From | Event | To | Actor | Guard | Side effects |
|---|---|---|---|---|---|
| — | Create | Draft | Customer | — | — |
| Draft | Submit | Submitted | Customer | property/address; ≥ 1 room; ≥ 1 item per room; `ExpiresAt` set | — |
| Submitted | Open | Open | Admin / System | eligible recipients assigned | create QuotationRecipient rows; notify vendors |
| Open | FirstOffer | OffersReceived | System | first offer Submitted | — |
| OffersReceived | NewOffer | OffersReceived | System | offer Submitted | notify customer |
| Open / OffersReceived | AcceptOffer | Converted | Customer | valid, non-expired latest offer; row lock; **one accepted per request** | set `AcceptedOfferId`; create Order idempotently; set `ConvertedOrderId` |
| Open / OffersReceived | DeclineAll | Closed | Customer | — | decline offers; close |
| Submitted / Open / OffersReceived / Draft | Cancel | Cancelled | Customer / Admin | not converted | expire offers |
| Submitted / Open / OffersReceived | Expire | Expired | System | now > `ExpiresAt` | expire offers |

Forbidden: two accepted offers; converting an expired offer; editing after `Converted`; reverting a conversion when the order is cancelled (a new request is required).

---

## 7. QuotationOffer (`QuotationOfferStatus`)

States: `Draft`, `Submitted`, `Viewed`, `Accepted`, `Declined`, `Withdrawn`, `Expired`, `Superseded`.

| From | Event | To | Actor | Guard | Side effects |
|---|---|---|---|---|---|
| — | Create | Draft | Vendor | assigned recipient; request Open/OffersReceived | — |
| Draft | Submit | Submitted | Vendor | valid items; `ValidUntil` in the future; totals match | notify customer; recipient `OfferSubmitted` |
| Submitted | View | Viewed | Customer | own request | — |
| Submitted / Viewed | Accept | Accepted | Customer | latest version; request not expired; row lock | request Converted; order created; other offers `Superseded`/`Declined` |
| Submitted / Viewed | Decline | Declined | Customer | — | notify vendor |
| Submitted / Viewed | Withdraw | Withdrawn | Vendor | before customer decision | notify customer |
| Submitted / Viewed | Expire | Expired | System | now > `ValidUntil` | — |
| Submitted / Viewed | Supersede | Superseded | Vendor / System | a newer version submitted | new row; old row terminal |

Forbidden: accepting a `Superseded`, `Withdrawn`, `Expired` or non-latest offer; editing an accepted offer; accepting another vendor's offer.

---

## 8. ReturnRequest (`ReturnRequestStatus`)

States: `Requested`, `Approved`, `Rejected`, `AwaitingShipment`, `InTransit`, `Received`, `Inspecting`, `RefundPending`, `Refunded`, `Closed`, `Cancelled`.

| From | Event | To | Actor | Guard | Side effects |
|---|---|---|---|---|---|
| — | Request | Requested | Customer | delivered item; within configured window; quantity ≤ ordered − returned | evidence stored |
| Requested | Approve | Approved | Vendor / Admin | policy guard | notify customer |
| Requested | Reject | Rejected | Vendor / Admin | reason | notify |
| Approved | ArrangeShipment | AwaitingShipment | Customer / Vendor | return address available | — |
| AwaitingShipment | Ship | InTransit | Customer | tracking/proof | — |
| InTransit | Receive | Received | Vendor | — | `ReceivedAt`; inventory inspection |
| Received | Inspect | Inspecting | Vendor | — | — |
| Inspecting | ApproveRefund | RefundPending | Vendor / Admin | condition accepted | create Refund; restock via ledger |
| Inspecting | Reject | Rejected | Vendor / Admin | condition not accepted | notify |
| RefundPending | RefundCompleted | Refunded | System | Refund Completed | `ResolvedAt` |
| Refunded | Close | Closed | System | — | — |
| Requested / Approved | Cancel | Cancelled | Customer / Admin | not shipped | — |

Forbidden: returning more than purchased minus already returned; refund before inspection approval; deleting the return.

---

## 9. InstallationRequest (`InstallationRequestStatus`)

States: `Requested`, `Assigned`, `Scheduled`, `InProgress`, `Completed`, `Cancelled`, `Failed`.

| From | Event | To | Actor | Guard | Side effects |
|---|---|---|---|---|---|
| — | Request | Requested | Customer | address and contact valid | notify admin |
| Requested | Assign | Assigned | Admin / System | provider approved and covers the area | notify provider/customer |
| Assigned | Schedule | Scheduled | Provider / Admin | appointment within availability | create appointment |
| Scheduled | Start | InProgress | Provider | appointment started | — |
| InProgress | Complete | Completed | Provider | completion evidence uploaded | `CompletedAt`; notify |
| InProgress | Fail | Failed | Provider | reason; reschedule creates a new appointment | notify admin |
| Requested / Assigned / Scheduled | Cancel | Cancelled | Customer / Admin | before completion | notify |

Forbidden: completing without evidence; provider changing assignment; customer cancelling after `InProgress` (use support).

---

## 10. ConsultationRequest (`ConsultationRequestStatus`)

States: `Requested`, `Scheduled`, `Completed`, `Cancelled`, `Expired`, `NoShow`.

| From | Event | To | Actor | Guard | Side effects |
|---|---|---|---|---|---|
| — | Request | Requested | Customer | topic + description | notify admin |
| Requested | Schedule | Scheduled | Admin | consultant assigned; slot available | `ScheduledAt`; notify |
| Scheduled | Complete | Completed | Consultant / Admin | session held | `CompletedAt`; notes |
| Requested / Scheduled | Cancel | Cancelled | Customer / Admin | before start | notify |
| Requested | Expire | Expired | System | no slot within configured window | notify |
| Scheduled | NoShow | NoShow | Consultant / Admin | customer absent | notify; policy for rebooking is open |

---

## 11. Company application (`CompanyStatus`)

States: `Draft`, `PendingReview`, `ChangesRequested`, `Approved`, `Rejected`, `Suspended`, `Archived`.

| From | Event | To | Actor | Guard | Side effects |
|---|---|---|---|---|---|
| — | Create | Draft | Vendor | owner membership created | — |
| Draft | Submit | PendingReview | Vendor | required fields + documents + bilingual names | notify admin |
| PendingReview | RequestChanges | ChangesRequested | Admin | reason | notify vendor |
| ChangesRequested | Resubmit | PendingReview | Vendor | changes made | review revision |
| PendingReview | Approve | Approved | Admin | documents verified | `ApprovedAt`; `IsVerified`; badge; notify |
| PendingReview | Reject | Rejected | Admin | reason | notify |
| Rejected | Reopen | Draft | Vendor | may edit and resubmit | — |
| Approved | Suspend | Suspended | Admin / Super Admin | policy reason | pause offers; notify |
| Suspended | Reinstate | Approved | Super Admin | reason resolved | reactivate offers (manual) |
| Approved / Suspended | Archive | Archived | Super Admin | no open obligations | `ArchivedAt`; offers paused |

Forbidden: vendor approving itself; approval without documents; hard delete.

---

## 12. ProductReviewRequest (`ProductReviewRequestStatus`)

States: `Pending`, `ChangesRequested`, `Approved`, `Rejected`, `Withdrawn`.

| From | Event | To | Actor | Guard | Side effects |
|---|---|---|---|---|---|
| — | Submit | Pending | Vendor / Admin | product exists; shared fields complete | snapshot payload |
| Pending | RequestChanges | ChangesRequested | Admin | reason | notify vendor |
| ChangesRequested | Resubmit | Pending | Vendor | new revision | new revision number |
| Pending | Approve | Approved | Admin | policy + evidence | product published/updated |
| Pending | Reject | Rejected | Admin | reason | notify |
| Pending / ChangesRequested | Withdraw | Withdrawn | Vendor | — | — |

Forbidden: publishing a product without an approved request when required; approving a request whose snapshot differs from the product (hash check).

---

## 13. Brand / Category request (`BrandRequestStatus`, `CategoryRequestStatus`)

States: `Pending`, `Approved`, `Rejected`, `Withdrawn`.

| From | Event | To | Actor | Guard | Side effects |
|---|---|---|---|---|---|
| — | Submit | Pending | Vendor | name + logo (brand) / parent (category) | notify admin |
| Pending | Approve | Approved | Admin | no duplicate slug/name | create Brand/Category; set `Created*Id` |
| Pending | Reject | Rejected | Admin | reason | notify |
| Pending | Withdraw | Withdrawn | Vendor | — | — |

Forbidden: approving a duplicate; editing an approved request; deleting a rejected request.

---

## 14. SupportTicket (`SupportTicketStatus`)

States: `Open`, `InProgress`, `WaitingCustomer`, `Resolved`, `Closed`, `Reopened`.

| From | Event | To | Actor | Guard | Side effects |
|---|---|---|---|---|---|
| — | Create | Open | Customer | subject + category | notify staff |
| Open | Assign | InProgress | Admin | staff assigned | `AssignedToUserId` |
| InProgress | RequestInfo | WaitingCustomer | Admin | — | notify customer |
| WaitingCustomer | Reply | InProgress | Customer | — | notify staff |
| InProgress | Resolve | Resolved | Admin | — | notify customer |
| Resolved | Reopen | Reopened | Customer | within reopen window | notify staff |
| Reopened | Assign | InProgress | Admin | — | — |
| Resolved | AutoClose | Closed | System | close window elapsed | `ClosedAt` |
| Open / InProgress / WaitingCustomer | Close | Closed | Admin / Super Admin | reason | `ClosedAt` |

Forbidden: customer closing a ticket without resolution; deleting a ticket or message; changing `Closed → Open` (reopen only from `Resolved`).
