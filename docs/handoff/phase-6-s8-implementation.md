# Phase 6 — S8 Implementation Handoff (payments, bank transfer, finance)

**Status:** COMPLETE. Implemented, tested on disposable PostgreSQL 16.4 (twice), smoked against a real
API process, and committed on `backend-implementation` in `42e196f`, `d02d12a`, `e644f82`, `824443f`.

---

## 1. What S8 delivers

The platform can now take money and account for it:

- a customer opens a payment for an order (COD or bank transfer), retries it, or submits a transfer proof
  (reference, date, declared amount, bank name, optional stored file);
- an admin confirms a manual transfer, and the confirmation is the single path that captures money;
- a provider callback (anonymous, HMAC-signed, provider-neutral) captures, fails or refunds a payment;
- COD is captured when the last parcel is delivered, in the vendor transition's own transaction;
- every capture writes one ledger entry, one audit record and one Sale invoice;
- vendors read their own settlements and ledger; admins read every payment and settlement and create
  settlement drafts;
- a retention worker deletes idempotency records older than 24h.

Totals after S8: **108 routes**, **58 tables**, **11 migrations**, **428 tests (87 database)**.

Money rule: `numeric(18,2)`, EGP only, amount must equal the order total snapshot. No commission, fee or
rate was invented — OD-01/02/03/04 stay open.

## 2. Files (all exact paths)

Domain

- `apps/api/src/Core/SouqSmart.Domain/Enums/FinanceEnums.cs` — RefundStatus, SettlementStatus,
  InvoiceStatus, FinancialTransactionType.
- `apps/api/src/Core/SouqSmart.Domain/Entities/Finance.cs` — FinancialTransaction (append-only),
  Settlement (formula, one period per company), Refund (cap), Invoice (number, Void).
- `apps/api/src/Core/SouqSmart.Domain/Entities/Payments.cs` — Payment/PaymentGroup state machines,
  transfer proof fields, provider binding, refunded total.
- `apps/api/src/Core/SouqSmart.Domain/Localization/{ErrorCodes,ErrorMessages}.cs` — the six S8 codes in
  en/ar.
- `apps/api/src/Core/SouqSmart.Domain/Security/Permissions.cs` — PaymentRead/Write, VendorFinanceRead,
  AdminFinanceRead/Write.

Application

- `Common/Abstractions/IFinanceStore.cs` — the port (payments, groups, ledger, invoices, settlements,
  refunds, idempotency, numbering, transactions).
- `Features/Finance/Payments.cs` — initiate, get, retry, transfer proof, `PaymentKeys` idempotency helper.
- `Features/Finance/PaymentCapture.cs` — the single capture path.
- `Features/Finance/Webhooks.cs` — `PaymentWebhookCommand`, HMAC verification, replay guard, capture.
- `Features/Finance/FinanceQueries.cs` — admin transfer confirmation, invoices, vendor settlements and
  ledger, admin payments/settlements, settlement draft.
- `Features/Finance/IdempotencyMaintenance.cs` — batched 24h purge (`IAnonymousRequest`, worker only).
- `Features/Orders/VendorOrders.cs` — COD capture at the last delivery, same transaction.

Infrastructure

- `Persistence/Configurations/FinanceConfigurations.cs`, `PaymentsConfigurations.cs` — money precision,
  `ux_payment_groups_one_paid`, `ux_payments_provider_reference`, `ux_payments_provider_event`,
  `ck_payments_amount`, proof columns.
- `Persistence/Migrations/20261213135040_FinanceAndSettlements.cs` (+ Designer, snapshot) — 4 tables,
  2 sequences, RLS on all four, all in one migration.
- `Persistence/Stores/FinanceStore.cs` — conditional `UPDATE`s, advisory lock, ledger guards, sequences.
- `Security/HmacPaymentWebhookVerifier.cs` — HMAC-SHA256 over `timestamp.body`, constant-time compare,
  tolerance, provider allow-list from configuration only.
- `DependencyInjection.cs`, `Persistence/SouqSmartDbContext.cs`.

Presentation

- `Controllers/PaymentsController.cs` (4), `WebhooksController.cs` (1), `FinanceController.cs` (6:
  vendor settlements/transactions + admin payments/confirm/settlements list/create),
  `Controllers/OrdersController.cs` (`GET /orders/{id}/invoices`).
- `Security/RateLimiting/{AuthRateLimiting,PublicRateLimiting}.cs` — `payment-write`, `webhook`
  (provider-keyed).
- `HostedServices/IdempotencyCleanupService.cs`, `Extensions/Extensions.cs`, `appsettings.json`,
  `Middlewares/GlobalExceptionHandlingMiddleware.cs` (401 for the webhook code).

Tests

- `S8/Database/FinanceConcurrencyTests.cs` — 7 proofs on real PostgreSQL.
- `S8/S8RouteAccessTests.cs`, `S8/S8PaymentHttpTests.cs`, `S8/S8TestHost.cs`,
  `S8/InMemoryFinanceStore.cs`.
- `S1/SchemaAndRoutesTests.cs` — 58 tables, 108 routes.

## 3. Route coverage (12 new)

| Method | Route | Who | Rule |
|---|---|---|---|
| POST | `/api/v1/payments` | Customer (`payment.write`) | own order; `Idempotency-Key` required; amount = order snapshot; one open row per method |
| GET | `/api/v1/payments/{id}` | Customer / owning vendor / admin | owner 200; vendor sees amount+status, `method` null; everyone else 404 |
| POST | `/api/v1/payments/{id}/retry` | Customer | own payment, retry when failed |
| POST | `/api/v1/payments/{id}/transfer-proof` | Customer | own payment, `202`, reference-only when no storage (OD-25) |
| POST | `/api/v1/webhooks/payments/{provider}` | anonymous | signature is the identity; bad signature/stale/unknown provider → same 401; replay → 200 |
| GET | `/api/v1/orders/{id}/invoices` | Customer | own order only, others 404 |
| GET | `/api/v1/vendor/settlements` | Vendor (`vendor.finance.read`) | active company only |
| GET | `/api/v1/vendor/transactions` | Vendor | active company only |
| GET | `/api/v1/admin/payments` | Admin (`admin.finance.read`) | global |
| POST | `/api/v1/admin/payments/{id}/confirm` | Admin (`admin.finance.write`) | the only transfer capture path |
| GET | `/api/v1/admin/settlements` | Admin | global, filters |
| POST | `/api/v1/admin/settlements` | Admin (`admin.finance.write`) | draft; one period per company (`SETTLEMENT_PERIOD_EXISTS`) |

## 4. Schema

Tables: `financial_transactions` (append-only ledger), `settlements`, `refunds`, `invoices`.
Sequences: `invoice_numbers`, `settlement_numbers`. All four tables enable RLS (deny-all policies absent)
in the same migration. `payments` gained `transfer_reference`, `transfer_date`,
`transfer_declared_amount`, `sender_bank_name`, `transfer_submitted_at`, `received_by_id`,
`provider_event_id`, plus three unique indexes and one check constraint.

## 5. Verified checks (run in this phase)

```
dotnet build apps/api/src/Presentation/SouqSmart.API -c Release  → 0 Warning(s), 0 Error(s)
dotnet build apps/api/tests/SouqSmart.Tests -c Release           → 0 Warning(s), 0 Error(s)
dotnet test (full) on disposable PostgreSQL 16.4                 → Passed! 428/428, run twice
dotnet test --filter FinanceConcurrencyTests                     → Passed! 7/7
dotnet test --filter S8PaymentHttpTests|S8RouteAccessTests       → Passed! 8/8
dotnet ef migrations has-pending-model-changes                   → No changes … since the last migration.
```

Mutation proofs (protection disabled → named test FAILED → restored → suite green):

| Protection | Mutation | Failing test |
|---|---|---|
| Webhook replay guard | `if (seen is not null)` → `if (false && …)` | `A_replayed_webhook_applies_once_and_a_late_capture_is_recorded_not_applied` |
| Paid transition guard | `UPDATE payments SET status='Paid'` without the status predicate | `Twenty_concurrent_confirmations_write_one_transition_one_ledger_row_and_one_audit` (19 winners) |

## 6. HTTP smoke (real API + disposable PostgreSQL, scripted with curl; redacted)

```
health 200
register 201 · verify 200 (session set by verify) · profile 200 · two customers, CSRF 32 chars
anonymous POST /payments 401 · GET /payments/{id} 401
address 201 · cart add 200 · checkout confirm 200 (COD, grandTotal 25.00)
POST /payments Card → 409 PAYMENT_METHOD_UNAVAILABLE
POST /payments BankTransfer → 201 · same key replay → 201, byte-identical body
transfer proof → 202 Pending · owner GET 200 Pending
other customer GET 404 · other customer invoices 404 · owner invoices 200
webhook tampered signature 401 WEBHOOK_SIGNATURE_INVALID
webhook unknown provider 401 WEBHOOK_SIGNATURE_INVALID
webhook stale timestamp 401 WEBHOOK_SIGNATURE_INVALID
signed payment.captured 200 {"received":true} · same event replay 200 (no second ledger row)
owner GET after capture 200 Paid, paidAt set · order invoices 200 INV-2026-1
initiate on paid order 409 ORDER_ALREADY_PAID
customer POST /admin/payments/{id}/confirm 403
payment-write bucket: 40 × 404 (foreign order) then 5 × 429 RATE_LIMITED
SQL: ledger 1 · invoices 1 · idempotency 1 · audit 1 · payments 2 (checkout COD row + transfer row)
```

Divergences seen, all expected:

1. `verify-email` already starts the session; a following `login` answers 403 for that reason, so the
   smoke used the verify session.
2. A payment group legitimately holds two rows when the buyer switches from the checkout method to a
   transfer; the uniqueness rule is one *paid* row, not one row.
3. `login` was not used; admin confirmation and COD-at-delivery were not smoked over HTTP (no admin 2FA
   and no vendor password in the smoke seed). Both are proven in the PostgreSQL tests.

## 7. Constraints and guardrails for the next agent

- Do not touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`.
- No provider was selected (OD-03). `Payments:Webhook:Secret` is empty in appsettings and the endpoint
  fails closed; never commit a real secret, and no provider name may appear in a response.
- Do not add commission/fee/rate logic before OD-01/02 are answered.
- Storage stays `503 STORAGE_NOT_CONFIGURED`; a transfer proof is reference-only.
- Every payment write needs an idempotency key; the capture path must stay single (`PaymentCapture`).
- Keep RLS on any new table in the same migration.
- Do not seed or change production data; commit in small slices and update
  `docs/handoff/phase-6-s8-progress.md` after each.

## 8. Explicitly not done

- Refunds: entity + cap rule only; no refund route, no refund workflow.
- Invoice content/PDF: the row exists (one per capture); `PDF_NOT_AVAILABLE` is defined but no endpoint
  serves a document (OD-04).
- Settlement approval and payout: settlements stay `Draft`; the approve/payout routes were not in the
  12-route list.
- No payment provider adapter, no card/wallet support (409 by design).
- No admin UI, no reconciliation report beyond the ledger and admin lists.
- CI was not run; checks above are local.

## 9. Next phase — first actions

1. Answer the blocking questions in §10; record the decisions in `docs/`.
2. Add the refund route and the settlement approve/payout routes once approved (new migration only if a
   table changes).
3. Wire a provider through `IPaymentWebhookVerifier` + an adapter under
   `Infrastructure/<Name>.Infrastructure/<Provider>/`, and set `Payments:Webhook:*` from the secret store.
4. Invoice document generation + `GET /orders/{id}/invoices/{invoiceId}/pdf` (OD-04), reusing the storage
   decision when OD-25 closes.
5. S9 hardening candidate carried from S7: `shipments.status` has no check constraint.

## 10. Handoff acceptance checklist

- [x] 12 routes served, each permission-gated and rate-limited, verified by `S8RouteAccessTests`.
- [x] 4 tables + 2 sequences in one migration with RLS, applied to a fresh disposable database.
- [x] Idempotency on every payment write, proven with 20 concurrent confirmations and 20 initiations.
- [x] Webhook replay/tampered/stale/missing signature handled without revealing the failing check.
- [x] Paid order never expired; expired order cannot be paid (database proof).
- [x] Retention job: double run and interrupted run proven through the real DI with a controllable clock.
- [x] Build 0/0, full suite 428/428 twice, no model drift, no secret or provider name in output.
- [x] `git status` clean except the pre-existing untracked handoff copy.
