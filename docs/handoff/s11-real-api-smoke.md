# S11 — real-API smoke against a disposable local PostgreSQL

Status: **PASSED — 42 checks, `SMOKE OK: 42 checks passed`.**
Redacted: the script printed only check names. No token, cookie, password, connection string, host,
project ref or `.env` value appears in this file or in the run output.

## How it ran

- One separate API process (Release build, `ASPNETCORE_ENVIRONMENT=Development`) on a disposable
  local PostgreSQL 16.4 with all 15 migrations (effective host checked with the environment, printed
  `LOCAL`, never `REMOTE`). A unique database was used for the run and dropped at the end.
- The driver is a small Node script that uses a cookie jar per actor. Four real users register,
  verify (log codes enabled for the run) and sign in. The admin has a setup-only session until the
  2FA flow is complete. Every request goes through the real middleware: cookies, CSRF, rate limits.
- Payments use **BankTransfer**, because the real API has no way for a vendor to mark a COD order
  paid before delivery (COD is captured at delivery). BankTransfer: checkout confirm → `POST
  /api/v1/payments` (201) → `POST /payments/{id}/transfer-proof` (202) → admin `POST
  /api/v1/admin/payments/{id}/confirm` (200, Paid) → vendor Processing / Shipped / Delivered.
  **Divergence recorded, not fixed (out of S11 scope):** a COD order cannot leave `PendingPayment`
  without a delivery, and a delivery needs a paid vendor order.

## Checks (the log, verbatim)

```
STEP 0 API process is ready on the local disposable database
  ok  customer: registered, verified and signed in (cookies set)
  ok  stranger: registered, verified and signed in (cookies set)
  ok  admin: registered, verified and signed in (cookies set)
  ok  vendor: registered, verified and signed in (cookies set)
  ok  admin without 2FA gets a setup-only session with no permissions
  ok  setup session revoked after enrolment
  ok  admin login answers a 2FA challenge
  ok  admin session carries the Admin role
  ok  vendor company approved and vendor role active
  ok  category exists after admin approval
  ok  admin approval publishes the product (got Published)
  ok  product creation made a Draft offer with its opening stock
  ok  vendor offer is Active at 25
  ok  payment is Paid after admin confirmation
  ok  order placed and delivered by the vendor (order SS-2026-8)
  ok  payment is Paid after admin confirmation
  ok  order placed and delivered by the vendor (order SS-2026-9)
STEP 5 after-sales: returns
  ok  return starts Requested
  ok  quantity cap code is RETURN_QUANTITY_EXCEEDED
  ok  inspect accepted answers 403 POLICY_TBD
  ok  gated inspect wrote nothing (status Received, refund null)
  ok  no Refund row exists after the gated inspect
STEP 6 reviews and the anonymous review list
  ok  duplicate review code is REVIEW_ALREADY_SUBMITTED
  ok  non-purchaser gets NOT_FOUND
  ok  anonymous page 1 returns one row and a cursor
  ok  summary count 2 and average 4
  ok  summary rating distribution matches the rows
  ok  cursor page 2 returns the remaining row and no next cursor
  ok  newest first: page 1 is the later review, page 2 the earlier one, no duplicate
  ok  rating_desc cursor pages the reviews once each
  ok  tampered cursor code is INVALID_CURSOR
  ok  product rating aggregate updated to 4.0 over 2 reviews
STEP 7 support: ticket, conversation, internal note, unread counters, idempotency
  ok  ticket created with a TKT reference
  ok  replayed key returns the same message id
  ok  key reuse with a different body is CONFLICT
  ok  internal note is hidden from the customer
  ok  staff sees the internal note
  ok  customer unread counter rose after the staff reply
  ok  staff unread counter rose after the customer message
  ok  customer unread counter cleared through the read route
  ok  customer read cleared only the customer counter
STEP 8 real 429 on ticket creation
  ok  ticket creation answered 429 RATE_LIMITED on attempt 10
SMOKE OK: 42 checks passed
```

## Defects the smoke found

1. **Admin approval marked the review Approved but the product stayed Draft in PostgreSQL** — the
   store returned an untracked row. Fixed; failing test first; proof M27. See
   `s11-persistence-audit.md`. The persistence audit then found the same defect on the vendor
   product edit path (fixed, proof M28).
2. **Smoke page-2 expectation was wrong**, not a product defect: the smoke expected the first review
   on page 1, but the second review is the newest. The live API returned the correct older review on
   page 2. The cursor contract is still proven directly by `CursorPaginationTests` (4 real-PostgreSQL
   tests, identical and microsecond-close keys, insertion between pages, hidden row, M26).

## Not verified by this smoke

- Upload of real bytes (object storage answers 503 in this environment, OD-25): product media and
  evidence attachments were not exercised end to end.
- Return decision by the owner (gated `POLICY_TBD`) and every refund path (gated `FEATURE_DISABLED`).
- Review moderation and ticket assignment (scheduled in S13).
- Rate limits only on one deployment shape (single process, no proxy); forwarded headers and a
  multi-instance deployment are NOT verified.
