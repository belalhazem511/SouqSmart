# Phase 2 progress — API contract

Living resume file. **Read this first if Phase 2 was interrupted.** Update it after every module.

Date: 2026-12-08 · Branch: `backend-implemenation` · Phase 2 = documentation only.

## Resume point

The first Phase 2 session ended at the end of Phase 1 with **no Phase 2 file written**: `docs/backend/contracts/` was empty, no `02-*.md` existed, and HEAD was the Phase 1 commit `09672cf docs(backend): add phase 1 domain model`. The audit below was therefore "everything MISSING", and the second session wrote the whole phase. Nothing from Phase 1 was redone.

## Audit table (initial state, before this session's work)

| Module (registry group) | Routes expected | Documented at start | Status at start |
|---|---|---|---|
| Authentication & accounts | 14 | 0 | MISSING |
| Catalog & products | 13 | 0 | MISSING |
| Companies | 11 | 0 | MISSING |
| Vendor products & inventory | 11 | 0 | MISSING |
| Cart & checkout | 10 | 0 | MISSING |
| Orders & payments | 15 | 0 | MISSING |
| Quotations | 16 | 0 | MISSING |
| Shipping, installation & consultation | 10 | 0 | MISSING |
| Customer services | 21 | 0 | MISSING |
| Marketing & subscriptions | 10 | 0 | MISSING |
| Admin operations | 19 | 0 | MISSING |
| **Total** | **150** | **0** | — |

Route-group totals reconcile with `00-discovery.md` (14/13/11/11/10/15/16/10/21/10/19 = 150).

## Completion state — ALL COMPLETE

| Module file | Routes | Status |
|---|---|---|
| `02-api-contract.md` (global conventions) | — | COMPLETE |
| `contracts/authentication.md` | 14 | COMPLETE |
| `contracts/catalog.md` | 13 | COMPLETE |
| `contracts/companies.md` | 11 | COMPLETE |
| `contracts/vendor-catalog.md` | 11 | COMPLETE |
| `contracts/cart-checkout.md` | 10 | COMPLETE |
| `contracts/orders-payments.md` | 15 | COMPLETE |
| `contracts/quotations.md` | 16 | COMPLETE |
| `contracts/fulfilment.md` | 10 | COMPLETE |
| `contracts/customer-services.md` | 21 | COMPLETE |
| `contracts/marketing.md` | 10 | COMPLETE |
| `contracts/admin.md` | 19 | COMPLETE |
| `02-admin-operation-matrix.md` | — | COMPLETE |
| `02-proposed-additions.md` (62 routes) | — | COMPLETE |
| `02-catalog-filtering.md` | — | COMPLETE |
| `02-traceability.md` | — | COMPLETE |

## Verified coverage (mechanical, not by eye)

```
total=150 missing=0
headers documented=150      # each route appears exactly once as a `#### \`METHOD /path\`` block
proposed routes=62
```

Script: extracts every `| METHOD | /path |` row from `docs/api/endpoint-registry.md`, then requires one exact backticked header per route in `docs/backend/contracts/`.

## Decisions taken in this phase

Recorded in `docs/backend/open-decisions.md` decision log (do not duplicate reasoning here):

- OD-09…OD-14, OD-20, OD-32, OD-33 — **CLOSED-DEFAULT**, recommended default applied.
- OD-42 — **CLOSED**: state names in `01-status-machines.md` are the working vocabulary.
- OD-43 — **CLOSED**: `InventoryReservation` approved; entity total is 81.
- `CompanyReview` is coded `CompanyApprovalReview` (table `company_approval_reviews`).
- Slice order S1…S10 is provisional; Phase 4 fixes it.
- Auth documented transport-neutral (OD-41 open for Phase 3).
- OD-44 (jsonb variant attributes) stays **open**; `02-catalog-filtering.md` §7 records the indexing implication.

## Documented deviations from Phase 1 (deliberate, each recorded with a reason)

1. `POST /vendor/application` performs `Rejected → Draft → PendingReview` as one audited operation. Reason: §11 requires `Reopen`, and the registry has no reopen route. Proposed fix: PA-03 `POST /vendor/application/reopen`. **Phase 1 §11 should be read with this amendment.**
2. `POST /vendor/offers/:id/status`-adjacent: vendor selling pause is a **flag** (`SellingPaused`), not a `CompanyStatus` transition. Reason: a vendor-initiated pause must be reversible without admin action while `Suspend` is a policy action.
3. `InstallationAppointment` needs `Requested`, `Scheduled`, `InProgress`, `Completed`, `Failed`, `Cancelled`, `Rescheduled`. Phase 1 §9 gives the request states only; the appointment enum is an extension, not a contradiction.
4. `GET /quotations/:id/offers` does **not** set `Submitted → Viewed`. Reason: a `GET` must not mutate. The transition moves to `POST /quotations/:id/compare` and to proposed `GET /quotation-offers/:id`.
5. Vendors see only the **area** (city/governorate) of a quotation address until their offer is accepted. Stricter than the spec's silence; a privacy decision, flagged in the handoff.

## Next action for a resuming session

Phase 2 is done. Read `docs/handoff/phase-2-api-contract.md`. Do not start Phase 3 until the user says "start Phase 3".
