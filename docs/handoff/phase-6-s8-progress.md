# Phase 6.8 — S8 progress

Task: close S7, then S8 (payments and bank transfer proof). Branch `backend-implementation`.

## Baseline (verified this session)

- Migrations: **10** (listed in `Persistence/Migrations`, excluding the snapshot). The "9 migrations"
  text in older handoffs was wrong; fixed in `README.md` and `phase-6-s7-implementation.md`.
- Build 0 warnings / 0 errors. Full suite **408/408** (80 database). Routes 96, tables 54.
- Fresh disposable PostgreSQL 16.4 cluster on 127.0.0.1:55434: 10 migrations applied cleanly.
- `has-pending-model-changes` clean.

## PART 1 — S7 close-out

| Item | Status |
|---|---|
| Extended HTTP smoke (real API) | **DONE 2026-12-13** — real API + disposable PostgreSQL, redacted output in `phase-6-s7-hardening.md` §6. Found no product defect (one bad seeded shipment status, corrected). |
| Paused / non-approved company on vendor order routes | DONE. New guard in `UpdateVendorOrderStatusHandler` (`SELLING_PAUSED` / `COMPANY_NOT_ACTIVE`), two HTTP tests. |
| Cross-owner coverage for all 12 S7 routes | DONE for 1–12 except route 11 (public by design); shipment tracking now owner-scoped (fixed defect: any signed-in user could read any shipment). |
| Rate-limit coverage for all write routes | DONE: confirm, validate, shipping-options share `checkout`; cancel and vendor status share `order-write`. |
| Mechanical counts | DONE: 96 routes (route guard), 54 tables (schema guard), 10 migrations (folder), 408 tests / 80 database. |

S7 status is **COMPLETE** (smoke passed 2026-12-13).

## PART 2 — S8 plan (not started)

Authority: `docs/backend/04-implementation-slices.md` §S8.

Routes (11): `POST /payments`, `GET /payments/:id`, `POST /payments/:id/retry`,
`POST /payments/:id/transfer-proof`, `POST /webhooks/payments/:provider`, `GET /orders/:id/invoices`,
`GET /vendor/settlements`, `GET /vendor/transactions`, `GET /admin/payments`,
`GET /admin/settlements`, `POST /admin/settlements`.

Tables (4, one migration `FinanceAndSettlements` with RLS in the same migration):
`financial_transactions`, `settlements`, `refunds`, `invoices`.

Planned files:
- CREATE `src/Core/SouqSmart.Domain/Entities/Finance.cs` — FinancialTransaction (append-only), Settlement, Refund, Invoice, plus payment transition methods.
- CREATE `src/Core/SouqSmart.Application/Features/Finance/*.cs` — commands, queries, DTOs, validators.
- CREATE `src/Infrastructure/.../Configurations/FinanceConfigurations.cs`.
- CREATE `src/Infrastructure/.../Stores/FinanceStore.cs`.
- CREATE `src/Infrastructure/.../Persistence/Migrations/<ts>_FinanceAndSettlements.cs` (+ designer, snapshot).
- CREATE `src/Presentation/SouqSmart.API/Controllers/PaymentsController.cs`, `FinanceController.cs`.
- CREATE `tests/SouqSmart.Tests/S8/Database/*` — 20 concurrent confirmations, confirm-vs-expiry,
  confirm-vs-cancel, idempotency cleanup worker, response equality.
- MODIFY `IOrderStore`/`OrderStore` for payment status transitions and the paid/expired guard.
- MODIFY guards: routes 96 → 107, tables 54 → 58, migrations 10 → 11, database baseline.

Open provider decision (OD-03): COD and bank transfer only; card behind a disabled flag; the webhook
route is a provider-neutral verified-signature skeleton with a 60/min provider-keyed bucket and
idempotent `(provider, provider_reference)` replay. No real provider.

## Resume point

1. Run the extended S7 HTTP smoke (see `phase-6-s7-hardening.md` §9) and paste the redacted output.
2. Mark S7 COMPLETE if it passes; fix any defect with a failing test first.
3. Start S8 with the migration + domain, one commit, then handlers, controllers, proofs, docs.
