# Phase 3 — Transactions and concurrency architecture

Status: **decision** (ADR-10, ADR-11) · Date: 2026-12-08 · Owner: platform · Slices: **S1…S10** (each slice adds its own protections)

Inputs: `01-invariants-and-concurrency.md` (INV-01…INV-65, RACE-01…RACE-18), `01-status-machines.md`, `02-api-contract.md` §7–§8, `contracts/*.md`, `open-decisions.md` OD-23, OD-24.

**Nothing here is implemented.** No transaction behavior, no idempotency store, no lock helper exists yet.

---

## 1. Principles

1. **The database is the arbiter.** Every guarantee that matters (stock, money, uniqueness) is enforced by a constraint or a conditional statement, not by application logic that "should" be single-threaded. The API will run as more than one process eventually; code that assumes one is a bug from day one.
2. **One command = one transaction.** A command either fully applies or does not apply. A handler that writes twice with a `SaveChanges` in the middle is a defect.
3. **Read-committed by default, targeted locking where required.** Blanket `Serializable` is rejected (ADR-10): it turns every overlap into a serialization failure that the client must retry, giving a mobile checkout `40001` instead of a precise `409 OUT_OF_STOCK`.
4. **Optimistic for human edits, conditional updates for counters.** A profile edit races with another tab (ETag). A stock counter races with the world (conditional `UPDATE`). They are different problems and get different tools.
5. **Every conflict has a documented code.** `409` for business refusal, `412` for a stale client copy, never `500` for an expected race.
6. **Validate in three layers** (Phase 1 §1): database constraint, aggregate guard, application check. The database one is the only one that must be infallible.

---

## 2. Unit of Work and transaction boundaries

| Concern | Decision |
|---|---|
| Abstraction | `IUnitOfWork` in Application; EF implementation in Infrastructure (ADR-03) |
| Scope | one instance per HTTP request (scoped), shared by the command handler and its repositories |
| Begin | `TransactionBehavior` begins **before** the handler runs, only for commands |
| Commit | once, after the handler returns successfully, **after** outbox and domain-event handlers have run |
| Rollback | on any exception; the middleware then maps it to the envelope |
| Nested begin | throws (fail loud) rather than silently joining — a handler that tries to own a transaction is a design error |
| Queries | no transaction; `AsNoTracking()` projection. A report that needs a consistent multi-statement read uses a repeatable-read snapshot **locally**, not globally |
| External calls | never inside the transaction. Payment initiation happens before, confirmation arrives by webhook after |
| Outbox | written in the same transaction as the aggregate change, always |

Order inside a command, precisely: authorization → validation → idempotency reservation → `BEGIN` → load aggregate → domain method → persist aggregates → domain-event handlers → outbox rows → `SaveChanges` → `COMMIT` → return. If `COMMIT` fails, the idempotency record is discarded too (it lives in the same transaction), so a retry re-executes rather than replaying a phantom success.

---

## 3. Isolation levels — what is actually needed

| Operation | Isolation | Why it is enough |
|---|---|---|
| Ordinary read (list/detail) | Read Committed | single statement is atomic; no multi-statement invariant |
| Checkout, reservation, coupon redemption | Read Committed + conditional `UPDATE` | the guard is in the `WHERE`, so a concurrent writer causes 0 rows instead of a wrong decision; no phantom-read problem because nothing depends on a re-read |
| Quotation accept | Read Committed + `SELECT … FOR UPDATE` on the request | two accepts must serialise; a row lock is precise and cheap (one row) |
| Refund amount validation | Read Committed + `FOR UPDATE` on the payment | the refundable remainder must be computed under the lock |
| Return quantity validation | Read Committed + `FOR UPDATE` on the order item | sum-of-returns must be read under the lock |
| Settlement generation | Read Committed + unique `(company, period)` | the uniqueness constraint is the real guard; a duplicate generation loses |
| Admin report / dashboard | Repeatable Read **per request** (read-only) | several aggregates must be mutually consistent for one snapshot; no writes, so no serialization failures |
| Money ledger append | Read Committed | append-only; correctness comes from the balance checks, not the isolation level |

What is **not** needed and is rejected: global `Serializable` (retry storms, poor error semantics, up to 3× abort rate under contention for no gain here), `SELECT FOR UPDATE` on every read (lock convoy), table-level locks, and application mutexes (`SemaphoreSlim` protects one process and gives false confidence).

---

## 4. Optimistic concurrency

- **Token:** PostgreSQL `xmin` exposed as a shadow property; EF Core maps it as the concurrency token on every entity that has an `ETag` in the contract. No extra column, no drift, maintained by the engine.
- **Transport:** `ETag: "<xmin>"` on single-resource `GET` and on create/update responses; `If-Match` required on money- and stock-affecting mutations (`428` if missing, `412` if stale — Phase 2 §8).
- **Failure:** EF throws `DbUpdateConcurrencyException`; the UoW converts it to `409 CONCURRENCY_CONFLICT`? **No** — it converts to `CONCURRENCY_CONFLICT` with HTTP `412`, because the caller's copy was stale (Phase 2 §8 distinction).
- **Never** use `xmin` as the only protection for a counter (stock, coupon usage). A version check on a counter just moves the race one step later.

---

## 5. Idempotency (`IdempotencyRecord`)

| Element | Decision |
|---|---|
| Storage | `IdempotencyRecord` (Phase 1 addition, OD-29): scope, key hash, request hash, status, stored response body + status code, `CreatedAt`, `ExpiresAt` |
| Key | `Idempotency-Key` header, client-generated UUID; **required** on the Phase 2 list (checkout, payments, retry, transfer-proof, accept-offer, settlement create) |
| Scope | `(route template, authenticated principal)` — two users may use the same key without collision |
| Uniqueness | unique `(scope, key_hash)`; the insert is the lock — a concurrent duplicate hits the unique constraint and is handled as "in progress" |
| Lifecycle | `InProgress` → `Completed` (stored response) or `Failed` (no stored response for a `5xx`); `4xx` validation failures are **not** stored so the client may fix and retry with the same key |
| Hash mismatch | same key + different body → `409 IDEMPOTENCY_KEY_REUSED` |
| Concurrent duplicate | `409 IDEMPOTENCY_IN_PROGRESS` while the original is `InProgress` |
| Retention | 24 h (checkout/payment), 7 days (webhook), then purged by the cleanup job |
| Replay | returns the stored status code and body with `Idempotent-Replay: true` |
| Webhooks | **not** keyed by header; idempotency comes from unique `(provider, provider_reference)` + the stored webhook record (INV-42, RACE-04) |

Interaction with transactions: the `InProgress` marker is committed **before** the handler's transaction so a concurrent duplicate can see it. This is the one place where two transactions are deliberate: (1) claim the key, (2) do the work, (3) store the result. If the worker dies between (1) and (3), the record stays `InProgress` and expires; the contract then says a retry re-executes after the retention window — acceptable because the operations involved are also protected by their own business constraints (unique order number, unique payment reference).

---

## 6. Every race, with its protection and failure behaviour

Format per race: triggering operation · concurrent scenario · guarantee · protection · failure · mechanism.

### RACE-01 — Two customers buy the last unit

- **Trigger:** `POST /checkout/confirm` (reserve step).
- **Concurrent:** both check `on_hand − reserved ≥ qty` and both see enough.
- **Guarantee:** reserved never exceeds on-hand (INV-16); at most one order is created for the last unit.
- **Protection:** single conditional `UPDATE inventories SET quantity_reserved = quantity_reserved + @qty WHERE seller_offer_id=@id AND quantity_on_hand - quantity_reserved >= @qty`. Never read-then-write.
- **Failure:** 0 rows → `409 OUT_OF_STOCK` for that item; entire checkout transaction rolls back; nothing is created.
- **Mechanism:** conditional update + `CHECK (quantity_reserved <= quantity_on_hand)`.

### RACE-02 — Reservation expires while checkout/payment confirms

- **Trigger:** reservation sweeper vs payment capture.
- **Concurrent:** both attempt to move an `Active` reservation.
- **Guarantee:** exactly one terminal outcome per reservation; no stock restored for a paid order.
- **Protection:** both sides are conditional on `status='Active'` (and payment additionally on `expires_at > now()`).
- **Failure:** the payment side loses → reconciliation marker `reservation_expired_at_payment`, no fulfilable order, human refund/restock (`03-inventory-reservation-expiry.md` §7.2).
- **Mechanism:** conditional update, one transaction per batch.

### RACE-03 — Double checkout submit

- **Trigger:** client retry after a timeout.
- **Concurrent:** the first request actually committed.
- **Guarantee:** one order per idempotency key (INV-53 for quotations).
- **Protection:** unique `(scope, key_hash)` claim before the work; stored response replay.
- **Failure:** replay `201` with the original order, or `409 IDEMPOTENCY_IN_PROGRESS` if still running, or `409 IDEMPOTENCY_KEY_REUSED` on a different body.
- **Mechanism:** unique index + stored response.

### RACE-04 — Duplicate payment webhook

- **Trigger:** provider retry or parallel delivery of the same event.
- **Concurrent:** two handlers process the same capture.
- **Guarantee:** one `Paid` payment, one ledger row, one order transition (INV-42).
- **Protection:** unique `(provider, provider_reference)` on `Payment`; capture guard `Pending|Authorized → Paid`; webhook record unique per event id.
- **Failure:** second attempt affects 0 rows and returns `200` (idempotent success) with no side effect.
- **Mechanism:** unique constraint + status guard.

### RACE-05 — Capture arrives after the customer cancelled

- **Trigger:** cancel then a late provider capture.
- **Concurrent:** cancel commits, capture arrives.
- **Guarantee:** money is never silently applied to a cancelled group.
- **Protection:** capture guard rejects `Cancelled`/`Expired`; the event is recorded for reconciliation.
- **Failure:** capture rejected; refund is an operator decision; audit row written.
- **Mechanism:** status guard + reconciliation record.

### RACE-06 — Two accepts for one quotation request

- **Trigger:** `POST /quotations/:id/accept-offer` twice (two offers, or a double click).
- **Concurrent:** two handlers accept different offers.
- **Guarantee:** exactly one accepted offer per request (INV-52); at most one order (INV-53).
- **Protection:** `SELECT … FOR UPDATE` on the `QuotationRequest` row, then re-read status; partial unique index `(quotation_request_id) WHERE status='Accepted'` as backstop; idempotency key for the conversion.
- **Failure:** the loser gets `409 OFFER_ALREADY_ACCEPTED`; its offer is not accepted; no order.
- **Mechanism:** row lock + partial unique index + idempotency record.

### RACE-07 — Offer submitted while the request expires

- **Trigger:** `POST /vendor/quotation-offers` at the expiry boundary vs the expiry job.
- **Concurrent:** both take the same decision on `ExpiresAt`.
- **Guarantee:** no offer becomes `Submitted` on an expired request.
- **Protection:** submit locks the request row and re-reads `Status` + `ExpiresAt` **inside** the transaction; the expiry job takes the same lock.
- **Failure:** submit loses → `409 QUOTATION_EXPIRED`; expiry wins → offers are `Expired`.
- **Mechanism:** row lock on the request + `now()` from the database.

### RACE-08 — Coupon global or per-user limit exceeded

- **Trigger:** two checkouts redeem the last coupon use.
- **Concurrent:** both read `redeemed_count < max_redemptions`.
- **Guarantee:** the cap is never exceeded, and a per-user cap holds across orders (OD-32).
- **Protection:** conditional `UPDATE coupons SET redeemed_count = redeemed_count + 1 WHERE id=@id AND (max_redemptions IS NULL OR redeemed_count < max_redemptions)`; unique `(coupon_id, order_id)` in `CouponUsage`; per-user count checked under the same transaction.
- **Failure:** 0 rows → `409 COUPON_EXHAUSTED`; the order is not created with the discount.
- **Mechanism:** conditional update + unique constraints.

### RACE-09 — Price changes between cart and checkout

- **Trigger:** vendor `PATCH /vendor/offers/:id` while a cart is being confirmed.
- **Concurrent:** checkout re-prices from the offer row.
- **Guarantee:** the customer is never charged a price they did not see (INV-23).
- **Protection:** re-read offers inside the transaction, compare to the cart snapshot and to `expectedGrandTotal`.
- **Failure:** `409 PRICE_CHANGED` with the delta; no order created; the UI must reconfirm.
- **Mechanism:** read inside the transaction + explicit comparison (no lock needed; the newer price simply wins the comparison).

### RACE-10 — Offer archived while it is in a cart

- **Trigger:** vendor archives the offer mid-checkout.
- **Concurrent:** checkout validates `Status = Active`.
- **Guarantee:** no substitution, no silent fallback to another seller (INV-24).
- **Protection:** revalidation of offer status, product published, company active, inside the transaction.
- **Failure:** item rejected with `CART_ITEM_UNAVAILABLE` and a per-item reason.
- **Mechanism:** in-transaction revalidation; archiving with active reservations refuses (`409`) unless forced.

### RACE-11 — Manual stock correction below reserved

- **Trigger:** `PATCH /vendor/inventory/:id` `setQuantity`.
- **Concurrent:** active reservations exist.
- **Guarantee:** `reserved ≤ on_hand` always (INV-16).
- **Protection:** `UPDATE … WHERE @newOnHand >= quantity_reserved`; 0 rows → refuse.
- **Failure:** `409 STOCK_CORRECTION_BELOW_RESERVED`; values unchanged.
- **Mechanism:** conditional update + `CHECK`.

### RACE-12 — Over-refund

- **Trigger:** two admins refund the same payment.
- **Concurrent:** both compute the refundable remainder.
- **Guarantee:** `sum(completed + processing refunds) ≤ captured` (INV-44).
- **Protection:** `SELECT … FOR UPDATE` on the `Payment` row, compute remainder under the lock, insert the refund in the same transaction; unique provider reference on completion.
- **Failure:** the second request is rejected `409 REFUND_EXCEEDS_CAPTURED`.
- **Mechanism:** row lock + ledger sum under lock.

### RACE-13 — Double settlement payout

- **Trigger:** two operators confirm the same settlement, or the payout retries.
- **Concurrent:** both move `Processing → Paid`.
- **Guarantee:** one payout row, one unique reference (INV-47).
- **Protection:** unique `(company, period)`; status guard `Processing → Paid`; unique `payment_reference`; provider idempotency keyed by settlement id.
- **Failure:** 0 rows → `409` (current state in `detail`); no second ledger entry.
- **Mechanism:** unique constraints + status guard.

### RACE-14 — Duplicate order / vendor-order number

- **Trigger:** two checkouts allocate the same sequence value.
- **Concurrent:** both insert.
- **Guarantee:** numbers unique and monotonic per prefix (INV-35).
- **Protection:** database sequence (or locked counter row) inside the transaction + unique index; a collision retries allocation once.
- **Failure:** retry succeeds; a persistent collision is a `500` and an alert (it means the sequence is broken).
- **Mechanism:** sequence + unique index.

### RACE-15 — Return quantity exceeds ordered

- **Trigger:** two return requests for the same item.
- **Concurrent:** both sum existing returns.
- **Guarantee:** `sum(returned) ≤ ordered` (INV-60).
- **Protection:** `FOR UPDATE` on the `OrderItem`, sum existing `ReturnItem` rows under the lock, then insert.
- **Failure:** `409 RETURN_QUANTITY_EXCEEDED`; nothing inserted.
- **Mechanism:** row lock + aggregate sum under lock (the `(return_request_id, order_item_id)` unique index does **not** protect across requests — this is why the lock is required).

### RACE-16 — Guest cart merged twice

- **Trigger:** double login / two tabs merging.
- **Concurrent:** both merge the same guest cart.
- **Guarantee:** quantities added once.
- **Protection:** conditional `UPDATE carts SET status='Converted' WHERE id=@guest AND status='Active'`; only the winner merges; `(cart, offer)` unique index merges lines.
- **Failure:** the loser returns the already-merged user cart with `200`.
- **Mechanism:** conditional update + unique index.

### RACE-17 — Stock released twice (cancel + expiry)

- **Trigger:** `POST /orders/:id/cancel` or vendor `Reject` racing the sweeper.
- **Concurrent:** both release the same reservation.
- **Guarantee:** `quantity_reserved` decremented exactly once.
- **Protection:** the same claim statement (`Active → Released` / `Active → Expired`); the decrement runs only for rows the claim returned.
- **Failure:** the loser sees 0 rows and continues; no error to the user (the intent is already satisfied).
- **Mechanism:** conditional update + `CHECK (quantity_reserved >= 0)`.

### RACE-18 — Role change vs in-flight request

- **Trigger:** `PATCH /admin/users/:id/status`, membership removal, suspension.
- **Concurrent:** a vendor request is executing.
- **Guarantee:** a revoked role cannot complete a write (INV-06).
- **Protection:** authorization resolves at request start from the database (≤30 s cache); **sensitive commands re-check the membership inside the transaction**.
- **Failure:** next request → `403`; an in-flight transaction fails its re-check and rolls back.
- **Mechanism:** re-read inside the transaction + cache eviction on change.

---

## 7. Area notes

### 7.1 Stock

All quantity changes go through one domain service that writes `Inventory` + `InventoryTransaction` together (INV-17). There is no update path that changes a quantity without a ledger row, and no API field for `quantity_reserved`. `available` is always computed, never stored.

### 7.2 Coupons

Redemption is consumed **at order placement**, not at cart time (Phase 2 contract). Cart validation is advisory; the authoritative check is RACE-08's conditional update. Stacking is off by default (OD-32); if enabled later, the cap check becomes per-coupon-set, still conditional.

### 7.3 Payments and webhooks

One `Paid` `PaymentGroup` per order (INV-40). Webhooks are idempotent by provider reference. Amount mismatch is never auto-applied (`PAYMENT_AMOUNT_MISMATCH`). A capture for a terminal group goes to reconciliation, never to the ledger. The provider call is outside any transaction; the ledger write is inside one.

### 7.4 Quotation acceptance

The only place a row lock is used for a *business decision* (RACE-06), because two accepts are both plausible user actions and a `409` after the fact is worse than a short lock. The partial unique index is the guarantee; the lock is the polite refusal.

### 7.5 Order status derivation

The parent `Order.Status` is derived from its `VendorOrder` rows by one domain service, persisted in the **same transaction** as the triggering vendor-order change (INV-36). No route writes a parent status directly except the three documented parent-only transitions. The derivation reads vendor orders **inside** the transaction it is part of, so it cannot read a stale set.

### 7.6 Refunds

Amount computed server-side from snapshots (INV-61); never from the request body. Locked on the payment (RACE-12). Completion is idempotent by provider reference. A refund never edits the order's historical amounts — it appends ledger rows (INV-37, INV-45).

### 7.7 Settlements

Generation reads reconciled ledger rows; uniqueness per `(company, period)` prevents duplicates (INV-46). Approval requires `superadmin`; payout requires a unique reference. A settlement is never edited after `Approved` — a correction is a new adjustment row.

### 7.8 Inventory adjustments (admin/vendor corrections)

`setQuantity` and `adjustBy` both write a ledger row with a reason. `setQuantity` is guarded by RACE-11. `adjustBy` is **not idempotent** by nature, so the route accepts an `Idempotency-Key` and Phase 5 should require it (Phase 2 contract already flags this).

---

## 8. Failure behaviour summary

| Situation | HTTP | Code |
|---|---|---|
| Stale `If-Match` | `412` | `CONCURRENCY_CONFLICT` |
| Missing `If-Match` where required | `428` | `PRECONDITION_REQUIRED` |
| Illegal state transition | `409` | `ILLEGAL_STATE_TRANSITION` (current state in `detail`) |
| Stock gone | `409` | `OUT_OF_STOCK` |
| Price moved | `409` | `PRICE_CHANGED` |
| Coupon cap | `409` | `COUPON_EXHAUSTED` |
| Duplicate idempotent request | replayed `2xx` | — |
| Same key, different body | `409` | `IDEMPOTENCY_KEY_REUSED` |
| In-flight duplicate | `409` | `IDEMPOTENCY_IN_PROGRESS` |
| Unique constraint hit | `409` | the documented code for that constraint (never `500`) — G-10 |
| Serialization/deadlock (PostgreSQL `40001`/`40P01`) | retried once, then `503` | `CONFLICT`-family; must be rare and logged |

---

## 9. Test obligations (per slice, from Phase 1 §10)

| Area | Required tests |
|---|---|
| Stock | last-unit race (RACE-01), expiry vs confirm (RACE-02), double release (RACE-17), correction below reserved (RACE-11) |
| Money | totals formula (INV-30), commission not in customer total (INV-31), rounding, over-refund (RACE-12), duplicate webhook (RACE-04) |
| Idempotency | duplicate checkout, duplicate payment, duplicate accept, key reuse with a different body |
| Authorization | cross-customer read, cross-vendor read/write, client-supplied company rejected, admin 2FA |
| Status | every forbidden transition returns `409` and leaves the row unchanged |
| Snapshots | catalog change after placement does not alter a historical order |
| Concurrency infra | one test per conditional-update pattern that asserts 0 rows on the losing path (not just "no exception") |

These require **Testcontainers PostgreSQL** (OD-40 / ADR-12), because they depend on real row locking, real `CHECK` constraints and real `xmin`. An in-memory provider cannot test any of them.

---

## 10. Non-goals

- No `Serializable` isolation, no distributed transaction, no saga orchestrator.
- No optimistic-locking retry loop on the server (the client re-reads and re-submits; the `412` is the contract).
- No in-process lock as a correctness mechanism.
- No custom sequence table if a PostgreSQL sequence suffices.
