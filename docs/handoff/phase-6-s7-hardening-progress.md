# Phase 6 — S7 HARDENING progress

Task: S7 hardening on branch `backend-implementation`. Do not start S8. Do not redo S1..S6.

Baseline confirmed on 2026-12-12 before code changes: build 0 warnings / 0 errors, 363 tests (65 database), 96 routes, 54 tables, 9 migrations, has-pending-model-changes clean.

## Plan (exact paths)

CREATE docs/handoff/phase-6-s7-hardening-progress.md — this file.
MODIFY apps/api/src/Core/SouqSmart.Application/Features/Orders/Shipping.cs — mark GetShippingAreasQuery as IAnonymousRequest.
MODIFY apps/api/src/Core/SouqSmart.Application/Features/Orders/VendorOrders.cs — validate transitions and recompute parent status.
MODIFY apps/api/src/Core/SouqSmart.Domain/Entities/Orders.cs — add Order.DeriveStatusFromVendorOrders.
MODIFY apps/api/src/Core/SouqSmart.Application/Features/Orders/OrdersHandlers.cs — cancel and expiry use derivation + vendor status update; release stock exactly once.
MODIFY apps/api/src/Core/SouqSmart.Application/Features/Orders/Checkout.cs — wrap confirm in one transaction; test seam for fault injection.
MODIFY apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Entities/InventoryTransaction.cs? — make quantity_released nullable (migration).
CREATE migration OrdersAndFulfilmentQuantityReleasedNullable if needed.
TESTS: S7 hardening database + HTTP tests.
UPDATE docs/handoff/phase-6-s7-implementation.md status.
UPDATE docs/handoff/README.md row.
CREATE docs/handoff/phase-6-s7-hardening.md.
Verification: build 0/0; full suite twice; pending clean; git status clean except untracked handoff.
EOF