# Phase 3 — InventoryReservation expiration architecture

Status: **decision** (ADR-05, ADR-06) · Date: 2026-12-08 · Owner: commerce · Slice: **S4 Cart, checkout & orders**

Inputs: `01-domain-model-sales.md` (`Inventory`, `InventoryTransaction`, `InventoryReservation` — OD-43 CLOSED), `01-domain-model-orders.md`, `01-status-machines.md` §1–§3, `01-invariants-and-concurrency.md` (INV-16, INV-17, INV-30…INV-36, RACE-01, RACE-02, RACE-11, RACE-17), `contracts/cart-checkout.md`, `contracts/orders-payments.md`, `open-decisions.md` OD-23, OD-38, OD-43.

**Nothing here is implemented.** No package is installed; no worker exists.

---

## 1. Why this needs a design document at all

A reservation is the only place in the system where **stock is held by someone who has not paid**, with a deadline. Three failure modes are expensive and all three are concurrency bugs, not logic bugs:

1. **Double release** — stock is counted back twice, so the platform sells inventory it does not have (oversell).
2. **Release of paid stock** — a payment confirms while the expiry job is running; stock returns to the pool while the customer's money is taken.
3. **Leak** — a reservation is never released, so stock silently disappears from sale forever.

The model already gives the tools: `InventoryReservation` with a status and an expiry (OD-43), `Inventory.QuantityOnHand` / `QuantityReserved` with `CHECK (reserved <= on_hand)` (INV-16), and an `InventoryTransaction` row per quantity change (INV-17). This document fixes **who flips the status, in which transaction, and what happens when two things flip it at once**.

---

## 2. Lifecycle (exactly four states that matter operationally)

```
             checkout confirm                    payment captured
   (none) ──────────────────► Active ───────────────────────────► Confirmed
                                │  │
             expiry job         │  │  cancel / vendor reject
             (TTL elapsed)      │  └───────────────────────────► Released
                                ▼
                             Expired            (terminal)
```

| State | Meaning | Effect on `Inventory.QuantityReserved` |
|---|---|---|
| `Active` | hold placed, awaiting payment, `ExpiresAt` in the future | **+qty** (done at creation) |
| `Confirmed` | payment captured, the hold becomes a sale | unchanged (the hold turns into a permanent deduction when the order ships/completes — the decrement happens on **delivery/fulfilment**, not on confirm) |
| `Expired` | TTL elapsed without payment | **−qty** once |
| `Released` | cancelled before payment, or cancelled by vendor reject/force-cancel | **−qty** once |

`Confirmed`, `Expired` and `Released` are **terminal**. Nothing ever moves out of them. This is the single most important structural rule: every stock restoration is a transition **into** a terminal state, guarded by `WHERE status = 'Active'`.

**[Design note — where the on-hand decrement happens]** Phase 1's status machine decrements "on confirm". This design keeps `QuantityOnHand` unchanged at confirm and deducts at fulfilment completion, because a paid order can still be cancelled/refunded before shipping; deducting early would require adding stock back on a path that is not a reservation release. Both behaviours are defensible; the chosen one keeps **every** quantity change on exactly one ledger entry, and is recorded as amendment **A-7** in the handoff for Phase 1 to confirm. Either way, `QuantityReserved` is released exactly once, which is what the races below protect.

---

## 3. Creation (the write that everything else protects)

Creation happens only inside `POST /checkout/confirm` (and `POST /quotations/:id/accept-offer`), in the **same transaction** as order creation.

Per line, one conditional statement (never read-then-write):

```
UPDATE inventories
   SET quantity_reserved = quantity_reserved + @qty
 WHERE seller_offer_id = @offerId
   AND quantity_on_hand - quantity_reserved >= @qty
```

- 0 rows affected → `409 OUT_OF_STOCK` for that item; the whole checkout transaction rolls back (no partial order).
- Success → insert `InventoryReservation { status = 'Active', expiresAt = now() + TTL, orderId, orderItemId, quantity }` and an `InventoryTransaction` (`Reserve`).
- `TTL` is configuration (default **15 minutes**, matching OD-23), read once per request; it is **also** written onto the reservation, so a later config change never retroactively expires existing holds.

`expiresAt` is computed **in the database** (`now()`), not in the application, so all workers and all API instances share one clock (PostgreSQL). This removes the clock-skew class of bugs entirely and is why the polling query can safely compare `expires_at <= now()`.

---

## 4. Expiration mechanism

### 4.1 Options compared

| Option | How it works | Fit for this repository |
|---|---|---|
| **A. In-process `BackgroundService` polling the database** | a hosted service runs a loop, claims due rows with `FOR UPDATE SKIP LOCKED`, releases them | **Recommended.** No new package, no new infrastructure, works with the existing single API process, and the transaction/claim pattern gives exactly-once effects |
| **B. Quartz.NET** | scheduler with persistent job store, cron triggers, clustering | Rejected for now: adds a package, a store, clustering concerns, and its value (cron calendars, misfire policies) is not needed for one 30-second loop |
| **C. Hangfire** | background job server with its own tables and dashboard | Rejected: a second job schema and a dashboard to secure, for one recurring task. Also encourages ad-hoc fire-and-forget jobs, which conflicts with the outbox discipline |
| **D. Database-only scheduling** (`pg_cron`, or triggers) | the database schedules the work itself | Rejected: PL/pgSQL business logic bypasses the domain layer, hides behaviour from tests, and the hosted database's extension availability is not guaranteed |
| **E. Per-reservation timers** (`Task.Delay` per reservation) | one timer per hold | Rejected: unbounded timers, lost on restart, no recovery, no batching |

### 4.2 Scheduling strategy

- **Polling, not scheduling.** A loop every **30 s** (configuration `RESERVATION_SWEEP_INTERVAL_SECONDS`), with ±10% jitter so multiple instances do not synchronise.
- Why polling beats "schedule a task at `expiresAt`": a timer scheduled in memory dies with the process, and a persisted timer table is a queue that needs the same claim semantics anyway. Polling a `WHERE expires_at <= now()` index is a bounded, index-only scan of a tiny set and is trivially crash-safe.
- Required index (Phase 1 already specifies `(expires_at)` on the reservation table; confirm it is a **partial** index `WHERE status = 'Active'` — that is the amendment A-8 to verify in the S4 migration, because the sweep must never scan terminal rows).

### 4.3 Batch processing

| Parameter | Value | Rationale |
|---|---|---|
| Batch size | 200 reservations per iteration | keeps a transaction short (tens of milliseconds), bounds lock hold time |
| Loop | repeat batches until 0 rows claimed **or** 10 batches done per tick | drains a backlog without holding the tick forever |
| Per-row work | one status update + one inventory decrement + one ledger row | constant per reservation |
| Ordering | `ORDER BY expires_at` inside the claim | oldest first, so lag is bounded fairly |

---

## 5. The transaction that makes double release impossible

One batch, one transaction, one claim statement:

```sql
-- 1) CLAIM: exactly one worker wins each row
UPDATE inventory_reservations
   SET status = 'Expired', expired_at = now()
 WHERE id IN (
     SELECT id FROM inventory_reservations
      WHERE status = 'Active' AND expires_at <= now()
      ORDER BY expires_at
      FOR UPDATE SKIP LOCKED
      LIMIT 200)
   AND status = 'Active'
RETURNING id, seller_offer_id, quantity, order_id;
```

Then, in the **same** transaction, for every returned row:

```sql
-- 2) RESTORE: guarded, cannot go negative, cannot double-apply
UPDATE inventories
   SET quantity_reserved = quantity_reserved - :qty
 WHERE seller_offer_id = :offerId
   AND quantity_reserved >= :qty;

-- 3) LEDGER: one row per release (INV-17)
INSERT INTO inventory_transactions (..., type = 'ReservationExpired', quantity_delta = -:qty, reference_reservation_id = :id);
```

Why this is safe, stated as properties:

1. **Exactly one winner per row.** The `UPDATE … WHERE status = 'Active'` is the arbiter. Two workers, or a worker and a cancel, both run it; PostgreSQL serialises them on the row and the second one matches 0 rows. No application-level lock, no `SELECT` then `UPDATE`.
2. **No double restoration.** The decrement only runs for ids the claim returned, and a row can only be returned once ever (its status left `Active`).
3. **Whole batch is atomic.** If the decrement or the ledger insert fails, the transaction rolls back — including the claim — so the rows are still `Active` and still expired, and the next tick retries them. There is no "status moved but stock not restored" state.
4. **`CHECK (quantity_reserved >= 0)` is the last line of defence.** Even a bug that tried to release twice would fail the constraint and roll back, rather than corrupt stock.
5. **`SKIP LOCKED` is what makes concurrent workers correct**, not a performance nicety: a second instance picks *other* rows instead of blocking behind the first.

**Distributed locking: not needed.** `SKIP LOCKED` + the status guard already give per-row mutual exclusion. A global advisory lock (`pg_try_advisory_lock`) would serialise all workers into one and buy nothing; if a deployment ever needs "only one sweeper", that is an operational flag, not a correctness mechanism. Explicitly rejected: Redis/etcd locks (new infrastructure), and "leader election" (no cluster today).

---

## 6. Idempotency and retry

| Concern | Behaviour |
|---|---|
| Worker crash mid-batch | transaction rolls back → rows remain `Active`/expired → next tick re-claims. Safe because nothing outside the transaction happened |
| Duplicate worker tick (two instances, same instant) | one wins each row via the claim; the other gets 0 rows for those ids |
| Transient DB error | the tick logs, backs off exponentially (30 s → 60 s → 120 s, cap 5 min), and continues. No partial state exists |
| Poison row (e.g. a constraint violation caused by data drift) | the batch fails and retries; after 5 consecutive failures the sweeper logs `Error` with the reservation ids and emits an alert metric. There is **no** dead-letter table for reservations — inventing one would add a state the domain does not have; the correct response is an operator fixing the data drift, and the row remains `Active` until then |
| Job runs twice for one reservation | impossible by the claim; if it somehow occurred, `CHECK` + `WHERE status='Active'` prevent the second effect |
| Manual release while the job runs | same claim statement; one wins, the other is a no-op |

The sweeper never calls an external service, so there is no "released in the database but not in the world" failure mode.

---

## 7. The races this design must survive

Every race is cited from Phase 1 so the tests are traceable.

### 7.1 RACE-02 — expiry vs payment confirmation

The dangerous interleaving: the sweeper claims `Active → Expired` at the same moment the payment webhook tries `Active → Confirmed`.

| Step | Payment handler | Sweeper |
|---|---|---|
| claim | `UPDATE … SET status='Confirmed' WHERE id=@id AND status='Active' AND expires_at > now()` | `UPDATE … SET status='Expired' WHERE status='Active' AND expires_at <= now()` |
| outcome | one of them affects 1 row; the other 0 | the loser aborts with a defined result |

Guarantee: the payment path's `AND expires_at > now()` makes a *late* confirmation lose deterministically — the sweep legitimately owns the row once the deadline passed. The payment handler then follows §7.2.

### 7.2 Payment captured after the reservation expired — the expensive case

This can happen: providers auto-capture after redirect, or a bank transfer is confirmed minutes later.

**Never silently refund, and never mark the order paid-and-fulfillable.** The handler:

1. Payment transitions to `Paid` (the money *is* captured; the model must reflect reality — INV-41).
2. Reservation confirmation fails (0 rows) → write a `Reconciliation` marker: `PaymentGroup` flagged `needs_review`, an `AuditLog` row, and an alert metric `reservation_expired_at_payment`.
3. The order **does not** become fulfillable: it holds a "paid, unstocked" state for an operator, who either restocks (vendor has inventory) or force-cancels with a refund (both routes already exist: vendor inventory update; admin force-cancel via PA-58 / Super Admin `ForceCancel`).
4. No automatic second charge, no automatic refund — the refund is a human decision, consistent with RACE-05.

Mitigation that keeps this rare: at checkout, `PaymentGroup.ExpiresAt` equals the earliest reservation expiry, and the payment window the customer sees is that window. The remaining window is the provider's own latency, which is why the reconciliation path must exist.

### 7.3 RACE-01 — two customers, one unit

Handled at **creation**, not expiry: the conditional increment in §3. The sweeper cannot cause an oversell because it only ever *adds* free stock back; it can never take stock.

### 7.4 RACE-11 — admin correction below the reserved amount

`PATCH /vendor/inventory/:id` with `setQuantity` must refuse `newOnHand < quantity_reserved` (`409 STOCK_CORRECTION_BELOW_RESERVED`). The sweeper and this route share the same row; both are guarded updates, so the correction either sees the released value or is rejected — never a negative.

### 7.5 RACE-17 — cancellation and expiry both releasing

`POST /orders/:id/cancel` and vendor `Reject` must release with the **same** claim shape (`Active → Released`), never a read-then-write, and must write one `InventoryTransaction` only for the rows they won. If the sweeper won, the cancel path sees 0 rows for that reservation and continues (the stock is already back).

### 7.6 Checkout / order-creation races

| Race | Protection | Where |
|---|---|---|
| RACE-03 double checkout submit | `Idempotency-Key` + `IdempotencyRecord`; a replay returns the stored `201` | `03-transactions-and-concurrency.md` §5 |
| RACE-14 duplicate order numbers | sequence/counter allocated inside the transaction + unique index | idem §4 |
| Reservation expiry during checkout (not payment) | checkout confirm reads reservations it just created in the same transaction; there is no window in which the sweeper can see them (they are uncommitted) | by construction |

---

## 8. Observability

| Signal | Type | Why |
|---|---|---|
| `reservations_active` | gauge | total held stock; a growing plateau means checkout is failing or the sweeper is stopped |
| `reservations_expired_total` | counter | normal churn baseline |
| `reservations_released_total` / `_confirmed_total` | counter | release/confirm ratio |
| `reservation_sweep_lag_seconds` | gauge (`now() - min(expires_at)` of due rows) | **the** health signal: >120 s means the sweeper is not keeping up |
| `reservation_sweep_batch_duration_ms` | histogram | p99 per batch; >500 ms means batches are too large |
| `reservation_claim_mismatch_total` | counter | claim returned an id the decrement did not match → data drift, page someone |
| `reservation_expired_at_payment_total` | counter | the §7.2 case; any non-zero value is a business event, not just a metric |
| `inventory_negative_attempt_total` | counter | a `CHECK` violation was hit; should be 0 forever |

Alerts (thresholds are starting points, configuration in Phase 5): sweep lag > 2 min for 5 min; any `claim_mismatch`; any `negative_attempt`; `expired_at_payment` > 0 in an hour; sweeper heartbeat missing for 3 intervals.

Logs: one structured line per batch (`claimed`, `released`, `durationMs`, `correlationId`), and one `Warning` per reservation that fails twice. Serilog compact JSON is already configured, so these are fields, not strings.

Health: the readiness endpoint currently checks the database only. **Proposed** (not implemented): a `reservation_sweeper` liveness check tagged `ready` that fails if the last successful tick is older than 3 intervals — this is how a stopped sweeper is caught without a dashboard.

---

## 9. What the worker is allowed to touch

- **Only** `InventoryReservation`, `Inventory`, `InventoryTransaction`, and the `AuditLog`/metrics for those.
- It never changes `Order.Status` — a reservation expiry does not by itself cancel an order (the order is `PendingPayment` and its own expiry transition, §1 of the status machines, is a separate job with the same shape).
- It never calls a payment provider, never sends email directly (it enqueues an outbox message if a notification is wanted).
- It never deletes a reservation.

---

## 10. Related jobs on the same infrastructure

The same hosted-service pattern (ADR-06) hosts, each with its own interval and its own claim query:

| Job | Candidate query guard | Notes |
|---|---|---|
| Reservation sweeper | `Active AND expires_at <= now()` | this document |
| Payment-window expiry | `PaymentGroup.Pending AND expires_at <= now()` → group `Expired`, order `Cancelled` per §1 | must release reservations through the same claim |
| Outbox dispatcher | `OutboxMessage.ProcessedAt IS NULL AND AvailableAt <= now() ORDER BY created_at FOR UPDATE SKIP LOCKED` | `03-integrations-and-reliability.md` |
| Session/idempotency cleanup | `expires_at < now() - retention` | deletes only expired rows of those two tables (both are non-financial) |
| Return-window completion | `Delivered AND delivered_at < now() - window` → `Completed` | window is `TBD(OD-04)`; the job is **feature-gated off** until a window is configured |

One loop per job, all sharing a `BackgroundService` base with: interval, jitter, bounded batch, exponential backoff on error, structured logging, and a heartbeat timestamp. That base is the deliverable of ADR-06 in Phase 5 — one class, not a framework.

---

## 11. Explicit non-goals

- No Quartz/Hangfire/Redis/broker.
- No per-second scheduling; 30 s granularity is finer than any business need (a 15-minute hold does not care about 30 s).
- No distributed lock, no leader election.
- No reservation extension route (a customer cannot prolong a hold; they re-run checkout, which creates a fresh hold if stock remains).
- No partial release of a reservation (a hold is all-or-nothing per order item).
