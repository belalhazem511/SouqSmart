# Phase 1 — Invariants and concurrency

Status: **design** · Date: 2026-12-08 · Companion to `01-status-machines.md`
Scope: business rules that must hold **regardless of concurrency**, and the races that can break them. No code is written in Phase 1; each protection below names the mechanism the slice must implement.

## 1. How to read this document

- **INV-xx** — an invariant. If it is ever false, data is corrupt and the fix is a data repair plus a bug fix.
- **RACE-xx** — a specific interleaving that can violate an invariant, with the mechanism that prevents it and the test that proves it.
- Invariants are enforced in **three layers** and all three are required:
  1. **Database** — unique/partial unique indexes, check constraints, FK, `xmin` concurrency token. This layer is authoritative: application bugs must not be able to corrupt money or stock.
  2. **Domain** — aggregate methods validate the transition table and the guard, and are the only way to change status.
  3. **Application** — authorization, ownership resolution, idempotency and input validation. This layer explains errors; it does not replace layer 1.
- Anything that cannot be enforced by a constraint (policy, eligibility windows, provider state) is enforced in the domain method **inside the same transaction** as the write, never in a separate request.

## 2. Identity, access and tenancy invariants

| ID | Invariant | Enforcement |
|---|---|---|
| INV-01 | Every entity has a non-null `Id` generated in the application (`Guid.CreateVersion7()`); no table uses a natural key as PK. | PK on every table; `ValueGeneratedNever`. |
| INV-02 | A company-owned row is reachable by a vendor only through an active `CompanyMembership` for that company. | Handler filter `CompanyId == membership.CompanyId`; cross-company id returns `404`, never `403` (no existence leak). |
| INV-03 | `CompanyId` is never taken from a request body or query for vendor routes. | Command has no `CompanyId` field; it is injected from the authenticated context. |
| INV-04 | At most one **active** `Owner` per company; at most one membership per `(company, user)`. | Partial unique indexes; domain check in invite/role-change. |
| INV-05 | An account with `Admin`/`SuperAdmin` must have `TwoFactorEnabled = true` to receive a privileged session. | Authorization policy + login handler; not a UI-only rule. |
| INV-06 | The active buyer/vendor role comes from the server-side context and is revalidated against current roles on every request. | Session/claims check per request; a client-sent role id is ignored. |
| INV-07 | A customer never reads another customer's rows; a vendor never reads another vendor's rows. | Owned query filters in every handler + integration tests per module. |
| INV-08 | Archived catalog rows are hidden from public reads but remain readable by admin and by historical orders through snapshots. | Global query filter + `IgnoreQueryFilters` on admin only; snapshot columns on order rows. |

## 3. Catalog and offer invariants

| ID | Invariant | Enforcement |
|---|---|---|
| INV-10 | A product cannot be `Published` without: at least one active variant, all required `*Ar`/`*En` fields, a category, and at least one image. | Publish method validates; DB check for non-null bilingual columns on published rows where practical. |
| INV-11 | `Sku` is unique platform-wide; `Barcode` is unique where not null. | Unique + partial unique indexes. |
| INV-12 | Exactly one default variant per product and one primary image per product (among non-archived rows). | Partial unique index `where is_default` / `where is_primary`. |
| INV-13 | A `SellerOffer` exists at most once per `(variant, company)` among non-archived offers. | Partial unique index where `archived_at is null`. |
| INV-14 | `CompareAtPrice > Price` when set; `Price > 0`; `MinOrderQuantity >= 1`; `MaxOrderQuantity >= MinOrderQuantity` when set. | Check constraints. |
| INV-15 | An offer on a `Draft` product cannot leave `Draft`; a new product or changed shared specification cannot be sold before an approved `ProductReviewRequest`. | Offer publish guard reads product status + latest approved review revision. |
| INV-16 | `Inventory.QuantityReserved <= QuantityOnHand` and both are `>= 0`; there is no stored `Available` value. | Check constraints; available is computed. |
| INV-17 | Every inventory quantity change is explained by one `InventoryTransaction` row in the same transaction, and `QuantityAfter` equals the resulting on-hand. | Domain method writes both; reconciliation query has no gaps. |
| INV-18 | A `CompatibilityRule` is `Published` only with verifier, timestamp, evidence type and reference; `Conditional` also needs both condition texts. Without verified evidence the result is `Unknown`. | Publish guard; no default to `Compatible`. |
| INV-19 | `ProductCompatibility` is written only by the projection from a published rule; customer/vendor cannot write it. | No write endpoint; domain-only writer. |

## 4. Cart and checkout invariants

| ID | Invariant | Enforcement |
|---|---|---|
| INV-20 | A cart has exactly one owner: a user id **or** a guest token hash. | XOR check constraint; unique guest token hash; partial unique active cart per user. |
| INV-21 | A guest cart never creates an order; it merges into the user cart, then checkout continues from the user cart only. | Checkout requires `UserAccountId`; merge runs before order creation. |
| INV-22 | At most one `CartItem` per `(cart, offer)`; quantity is always `> 0`. | Unique index + check. |
| INV-23 | Prices and stock on a cart are display-only; the order is priced from the offer row inside the checkout transaction. | Checkout ignores client amounts and cart snapshots. |
| INV-24 | A `CartItem` whose offer became inactive, archived, out of stock or below its minimum, blocks checkout with a per-item reason. | Revalidation step before reservation; no silent substitution. |

## 5. Order and money invariants

| ID | Invariant | Enforcement |
|---|---|---|
| INV-30 | `GrandTotal = Subtotal − DiscountTotal + TaxTotal + ShippingTotal` on every order and vendor order, and totals equal the sum of already-rounded lines. | Domain calculation + check constraints `>= 0`; a recalculation test compares stored vs derived. |
| INV-31 | Commission is deducted from `VendorPayableTotal` and never added to the customer total; `CommissionTotal <= Subtotal − DiscountTotal`. | Formula in one domain service; check constraint. |
| INV-32 | Every `OrderItem` stores immutable snapshots of product/variant names, SKU, attributes, unit price, discount, tax rate/amount, commission rate/amount and currency. No later catalog or policy change rewrites them. | Snapshot columns; no update path after placement; only `Status` changes. |
| INV-33 | An order always has at least one vendor order and every order item belongs to exactly one vendor order of the same order. | FK + domain creation in one transaction; check/verification query. |
| INV-34 | At most one `VendorOrder` per `(order, company)`. | Unique index. |
| INV-35 | Order and vendor-order numbers are unique and stable; they are never reused after cancellation. | Unique indexes; sequence allocated inside the transaction. |
| INV-36 | A parent order status is consistent with its vendor orders (no `Completed` parent with an open vendor order). | Derivation service runs in the same transaction as every vendor-order transition; reconciliation test. |
| INV-37 | Cancelled/returned/refunded items never change the snapshot amounts of the surviving items. | Item-level status only; no total rewrite of history — corrections are new refund/ledger rows. |
| INV-38 | Addresses and quotation/installation addresses on historical records are snapshots (`jsonb`); editing the source address changes nothing. | Snapshot written at placement. |

## 6. Payment, refund, settlement invariants

| ID | Invariant | Enforcement |
|---|---|---|
| INV-40 | At most one `Paid` `PaymentGroup` per order, and one `PaymentGroup` per checkout attempt. | Partial unique index `(order_id) where status = 'Paid'`. |
| INV-41 | A `Payment` reaches `Paid` only from a verified provider response or an explicit admin confirmation of a manual transfer, and its amount equals the amount due for its purpose. | Capture guard; amount comparison; manual confirmation requires `ReceivedById` + proof. |
| INV-42 | `(provider, provider_reference)` is unique; a duplicate webhook is a no-op that returns the stored result. | Unique index + `IdempotencyRecord`. |
| INV-43 | Card data is never stored, logged or echoed. | No card columns anywhere; provider reference only; audit redaction. |
| INV-44 | `sum(refunds.Completed) <= captured amount` per payment; a refund never exceeds the refundable remainder. | Domain check under a row lock on the payment; ledger reconciliation query. |
| INV-45 | `FinancialTransaction` is append-only; corrections are new signed rows, never edits or deletes. | No update/delete path; permissions; audit. |
| INV-46 | `Settlement.NetPayable = GrossSales − CommissionTotal − RefundTotal + AdjustmentTotal`, and one settlement per `(company, period)`. | Formula + unique index. |
| INV-47 | A settlement is `Paid` only after `Approved` by a Super Admin and a unique payout reference exists. | Status table + unique `payment_reference`. |
| INV-48 | An invoice is never deleted; a wrong invoice is `Void` with a reason and a new invoice is issued. | Status machine; no delete path. |

## 7. Quotation invariants

| ID | Invariant | Enforcement |
|---|---|---|
| INV-50 | A vendor can read a quotation request only if an assigned `QuotationRecipient` row exists for its company. | Authorization filter on every vendor quotation query. |
| INV-51 | Offers are versioned per `(request, company)`; only the **latest** `Submitted`/`Viewed` version is acceptable. | Unique version index; accept guard checks max version. |
| INV-52 | **Exactly one accepted offer per request.** | Partial unique index `(quotation_request_id) where status = 'Accepted'` + row lock on the request during accept. |
| INV-53 | A request converts to **at most one** order, idempotently. | Unique `ConvertedOrderId` + `IdempotencyRecord` scope `quotation.accept`. |
| INV-54 | An offer cannot be accepted after `ValidUntil` or after the request expired; editing an accepted offer is forbidden. | Accept guard + status table. |
| INV-55 | Offer PDFs are private and served by short-lived signed URL; no vendor sees another vendor's offer. | `FileAsset` visibility + scoped query. |

## 8. Services, after-sales and support invariants

| ID | Invariant | Enforcement |
|---|---|---|
| INV-60 | `sum(returned quantity) <= ordered quantity` per order item. | Domain check inside the return transaction; aggregate query + row lock on the item. |
| INV-61 | A return refund is created only after inspection approval, and its amount is computed from the order snapshot. | Status table; server-side amount; client cannot send the amount. |
| INV-62 | An installation cannot be `Completed` without completion evidence; a provider sees only its own appointments. | Completion guard; scoped queries. |
| INV-63 | A `Review` requires a delivered, non-fully-refunded order item; at most one verified review per order item. | Partial unique `(order_item_id)`; eligibility guard. |
| INV-64 | Messages are append-only; internal messages are invisible to customer and vendor. | No update/delete; `IsInternal` filter in every read. |
| INV-65 | A support ticket's `LastMessageAt` and status are updated in the same transaction as the message, and a closed ticket cannot receive a new public message without reopening. | Domain method on the conversation. |

## 9. Concurrency: races and their protections

Each race names the minimum mechanism. `xmin` is the PostgreSQL concurrency token; "conditional update" means `UPDATE … WHERE <guard>` and checking the affected row count.

### RACE-01 — Two customers buy the last unit

- **Interleaving:** both check available ≥ requested, both see 1, both insert reservations.
- **Protection:** reserve with a single conditional update on `Inventory`: `SET quantity_reserved = quantity_reserved + @qty WHERE seller_offer_id = @id AND quantity_on_hand - quantity_reserved >= @qty`; if 0 rows affected → `409 OUT_OF_STOCK`. The `InventoryReservation` row is inserted in the same transaction. Never a read-then-write.
- **Test:** parallel checkout of the last unit → exactly one success, one `409`, on-hand unchanged, reserved = 1.

### RACE-02 — Reservation expires while checkout confirms

- **Interleaving:** expiry worker releases a reservation at the same moment the order confirms it.
- **Protection:** `UPDATE inventory_reservations SET status='Confirmed' WHERE id=@id AND status='Active' AND expires_at > now()`; a release uses `WHERE status='Active'`. Both are conditional, so exactly one wins; the loser aborts the checkout with a clear reason. Expiry is idempotent and re-checked against `Confirmed` rows.
- **Test:** force expiry boundary; confirm and expire concurrently; exactly one outcome, no negative reserved.

### RACE-03 — Double checkout submit (double order)

- **Interleaving:** the client retries `POST /checkout` after a timeout; the first request actually committed.
- **Protection:** `IdempotencyRecord` unique `(scope, key_hash)` with a stored response. Second call with the same key and same request hash returns the stored `201`/order id without creating anything. Same key + different request hash → `409`.
- **Test:** same key twice → one order; different payload with the same key → `409`.

### RACE-04 — Double payment confirmation / duplicate webhook

- **Interleaving:** the provider sends the same capture event twice, or two events arrive in parallel.
- **Protection:** unique `(provider, provider_reference)` on `Payment` + `IdempotencyRecord` scope `webhook.<provider>` + status guard `Pending|Authorized → Paid`. The second attempt affects 0 rows and returns success (idempotent) without a second ledger row.
- **Test:** replay the same webhook 10× concurrently → one `Paid`, one ledger row, one order transition.

### RACE-05 — Card success arrives after the customer cancelled

- **Interleaving:** cancel marks the group `Cancelled`, then a late capture arrives.
- **Protection:** capture guard rejects `Cancelled`/`Expired` groups and records the event for manual reconciliation; the money is **not** silently applied. A reconciliation task surfaces the orphan capture; refund is a human decision.
- **Test:** cancel then capture → capture rejected, audit/reconciliation row present, no order paid.

### RACE-06 — Two vendors accept/convert the same quotation request

- **Interleaving:** two accept calls for two offers of the same request.
- **Protection:** `SELECT … FOR UPDATE` on `QuotationRequest`; the partial unique index on `(quotation_request_id) where status='Accepted'` is the backstop; conversion is idempotent through `IdempotencyRecord`. The loser gets `409` and its offer is not accepted.
- **Test:** parallel accepts of two valid offers → exactly one accepted offer and one order.

### RACE-07 — Offer submitted while the request expires

- **Interleaving:** submit passes its guard, expiry job runs before commit.
- **Protection:** submit and expire both lock the request row and re-read status inside the transaction; submit requires `Open|OffersReceived` and `now < ExpiresAt`; expiry requires the same lock. No offer becomes `Submitted` on an expired request.
- **Test:** submit at the expiry boundary under a forced lock order.

### RACE-08 — Coupon global limit exceeded

- **Interleaving:** two checkouts validate `RedeemedCount < MaxRedemptions`, both pass.
- **Protection:** conditional update `SET redeemed_count = redeemed_count + 1 WHERE id=@id AND (max_redemptions IS NULL OR redeemed_count < max_redemptions)`; 0 rows → `409 COUPON_EXHAUSTED`. Plus unique `(coupon_id, order_id)` in `CouponUsage` and a per-user count check inside the same transaction.
- **Test:** cap 1, two concurrent checkouts → one success; cap per user 1, two orders → second refused.

### RACE-09 — Price changes between cart and checkout

- **Interleaving:** the customer sees price A, the vendor changes to price B, then checkout runs.
- **Protection:** checkout re-reads offers inside the transaction and compares with the cart's `UnitPriceSnapshot`. A difference does not silently charge B: the request fails with `409 PRICE_CHANGED` and returns the new prices so the UI can reconfirm. The order snapshot stores the price actually charged.
- **Test:** change price between add-to-cart and checkout → `409` with the delta; no order created.

### RACE-10 — Offer archived while it is in a cart or being ordered

- **Interleaving:** vendor archives the offer after the customer added it.
- **Protection:** checkout revalidates `Status = Active`, product `Published`, company not suspended. Failure blocks the item with a reason; it never falls back to another seller.
- **Test:** archive before checkout → item rejected, no substitution.

### RACE-11 — Reservation made, then the offer runs out because of a manual correction

- **Interleaving:** admin lowers on-hand below reserved.
- **Protection:** the correction is rejected if it would make `quantity_reserved > quantity_on_hand`; the admin must release reservations first. Never a silent negative.
- **Test:** correction below reserved → `409`, values unchanged.

### RACE-12 — Over-refund

- **Interleaving:** two admins process two refunds for the same payment.
- **Protection:** lock the payment row (`FOR UPDATE`), compute `captured − completed−processing refunds`, validate the new amount, insert in the same transaction; the provider reference is unique; the completion callback moves `Processing → Completed` only once.
- **Test:** parallel full refunds → one completes, the other is rejected; sum never exceeds captured.

### RACE-13 — Double settlement payout

- **Interleaving:** two operators mark the same settlement paid, or the payout API retries.
- **Protection:** unique `(company, period)`; status guard `Processing → Paid`; unique `payment_reference`; provider call idempotent by settlement id.
- **Test:** double confirm → one `Paid`, one ledger `Payout` row.

### RACE-14 — Duplicate order/vendor-order number

- **Interleaving:** two checkouts allocate the same sequence value.
- **Protection:** number allocation uses a database sequence (or a locked counter row) inside the transaction plus a unique index; a collision retries the allocation, it never inserts a duplicate.
- **Test:** parallel checkout → all numbers unique and monotonic per prefix.

### RACE-15 — Return quantity exceeds the ordered quantity

- **Interleaving:** two return requests for the same item.
- **Protection:** lock the `OrderItem` row, sum existing return items, validate `new + existing <= ordered`; unique `(return_request_id, order_item_id)` does not protect across requests, so the aggregate check under lock does.
- **Test:** parallel returns → total never exceeds ordered.

### RACE-16 — Guest cart merges twice

- **Interleaving:** login fires twice or two tabs merge at once.
- **Protection:** merge is idempotent: the guest cart transitions `Active → Converted` with a conditional update; only the winner merges; merging the same offer adds quantities under the `(cart, offer)` unique index.
- **Test:** double merge → quantities added once, guest cart `Converted`.

### RACE-17 — Stock released twice

- **Interleaving:** order cancellation and reservation expiry both release.
- **Protection:** release is a conditional `Active → Released` transition; the quantity is decremented only when that update affects one row. `InventoryTransaction` records the single release.
- **Test:** cancel and expire concurrently → reserved decremented once.

### RACE-18 — Admin role change vs. an in-flight request

- **Interleaving:** a user loses a role while a request is being authorized.
- **Protection:** authorization reads the role/membership state at request start from the database (or a short-lived cache with an invalidation version); sensitive commands re-check inside the transaction. Session revocation takes effect on the next request.
- **Test:** revoke membership, then call a vendor route → `403`; in-flight transaction re-check fails and rolls back.

## 10. Test obligations per slice

Every slice that touches money, stock or authorization must ship, at minimum:

| Area | Required tests |
|---|---|
| Stock | last-unit race, expiry vs confirm, double release, manual correction below reserved |
| Money | total formula, rounding at line level, commission not in customer total, over-refund, double webhook |
| Idempotency | duplicate checkout, duplicate payment, duplicate offer accept, key reuse with a different payload |
| Authorization | cross-customer read, cross-vendor read/write, client-supplied `CompanyId` rejected, admin 2FA |
| Status | every forbidden transition returns `409` and leaves the row unchanged |
| Snapshots | catalog price/name change after placement does not alter a historical order |

## 11. Explicit non-goals

- No distributed transaction across the API and a payment provider; provider confirmation is an idempotent callback, not a two-phase commit.
- No RLS-based authorization in Phase 1 (OD-27); the API enforces ownership and the DB enforces uniqueness/checks.
- No event-sourced rebuild of orders; append-only tables are audit and ledger, not the source of truth.
