# Phase 4 handoff — Implementation slicing and delivery planning

## 1. Phase identity and status

| Field | Value |
|---|---|
| Phase | 4 — Implementation slicing and delivery planning (planning only) |
| Status | **COMPLETE** — pending user acceptance |
| Date | 2026-12-08 |
| Branch | `backend-implemenation` (unchanged; not renamed, not pushed) |
| Base | Phase 3 commit `813c4e6 docs(backend): add phase 3 architecture` |
| Commit made in this phase | `docs(backend): add phase 4 implementation plan` (docs only, local) |
| Next phase | Phase 5 — slice implementation (only after the user says "start phase 5") |
| Sessions | Completed in one session. Repository re-verified at the start: HEAD `813c4e6`, clean tree, no `04-*` file present. |

## 2. Objective and acceptance criteria

Turn 81 entities and 150 routes into an ordered, dependency-safe set of vertical slices with migration sequencing, delivery waves, feature flags, decision gates and a test matrix for each slice.

Acceptance criteria — all met:

- [x] Definitive slice list **replacing** the provisional `S1…S10`, with the numbering reconciliation for the Phase 1 and Phase 3 labels.
- [x] Per slice: goal, owning modules, entities created, exact routes delivered, the single migration, INV/RACE to prove, exit criteria, non-goals.
- [x] Totals reconcile exactly: 13 slices, **81** entities, **150** routes, **12** migrations, 0 accepted proposals.
- [x] Dependency graph as a Mermaid DAG plus a table naming the column/invariant behind every edge; critical path and parallel windows.
- [x] Migration sequence with contents, ordering traps, rollback posture per migration, and how the empty baseline becomes migration 1.
- [x] Delivery plan with waves, parallelisation, frontend lead time, feature flags, policy gates and a 12-item risk register.
- [x] Acceptance matrix: baseline tests for every slice plus per-slice RACE / AUTHZ / MONEY / CONTRACT tests, all traceable to Phase 1 ids and Phase 3 sections.
- [x] A-6, A-7, A-8, A-9 carried into the slices that own them; A-1…A-5 carried as open acceptance items.
- [x] No Phase 3 decision re-ordered; no ADR contradicted.
- [x] No code, entity, EF configuration, migration, package or pipeline change.
- [x] Build 0 warnings / 0 errors; 63/63 tests green; `git status` shows only planned docs.

## 3. Deliverables produced (exact paths)

| Action | Path | Contents |
|---|---|---|
| CREATE | `docs/backend/04-implementation-slices.md` | Rules that produce the order; canonical numbering table (supersedes two earlier schemes); 13 slices with goal / modules / entities / routes / migration / INV+RACE / exit criteria / non-goals; summary table with reconciled totals; the blocking-proposal list |
| CREATE | `docs/backend/04-dependency-graph.md` | Mermaid DAG; every edge with its concrete reason; the seven forced couplings; parallel windows; contract-module → slice coverage with a 150-route sum check; what would change the graph |
| CREATE | `docs/backend/04-migration-sequence.md` | Verified starting point; 8 rules; 12 migrations with tables and the constraints each must create; 8 non-obvious ordering traps; rollback posture per migration; the empty-baseline procedure; per-slice verification checklist |
| CREATE | `docs/backend/04-delivery-plan.md` | 6 delivery waves; serial vs parallel work; frontend lead time; 13 feature flags with defaults and closing decisions; policy gates that block a slice; 12 quality gates; 12-risk register; rollout posture |
| CREATE | `docs/backend/04-acceptance-matrix.md` | 9 baseline tests per slice; per-slice RACE/AUTHZ/MONEY/CONTRACT rows; 6 cross-slice CI suites; definition of "slice complete" and "wave complete" |
| MODIFY | `docs/handoff/README.md` | Phase 4 index row appended |
| CREATE | `docs/handoff/phase-4-implementation-plan.md` | This handoff |

## 4. Decisions and defaults applied

These are **planning** decisions. None changes a Phase 3 ADR or a Phase 2 route.

| # | Decision | Reason |
|---|---|---|
| P-01 | **13 slices** (S1…S13), not the provisional 10 | the provisional S6 bundled 14 entities, checkout, payments, coupons and fulfilment; it could not ship as one migration with one acceptance gate |
| P-02 | **A route belongs to the slice that owns its primary data**, not its URL prefix | `GET /admin/returns` (S13) and `GET /companies/:id/products` (S3) would otherwise force early tables |
| P-03 | Public catalog (S3) is **parallelisable with S2** | `Product` has no `CompanyId`; only `SellerOffer` links them |
| P-04 | `Coupon`/`CouponUsage` moved from marketing (S12) to **S6** | `POST /cart/apply-coupon` reads them; RACE-08 redemption runs in S7 |
| P-05 | `PaymentGroup`/`Payment` are created in **S7** (checkout), money movement in S8 | checkout must return `paymentGroupId`; `Refund` needs `Payment` |
| P-06 | `Shipment`/`ShippingRate` are in **S7**, not a later fulfilment slice | `ShipPartial`/`ShipAll` and `/shipping/areas` are checkout/vendor-order behaviour |
| P-07 | **A-6** (`Session.ActiveCompanyId`) moves to **S2**, not S1 | the FK target `Company` is created by S2; the ordering rule wins over the original slice hint |
| P-08 | `POST /account/switch-role` ships in S1 with **customer mode only** and gains vendor mode in S2 | keeps S1 self-contained without a phantom company context |
| P-09 | **S13 produces no migration** | it is a read-only projection over W1–W4 tables; the one allowed exception to "one migration per slice" |
| P-10 | **0 proposals accepted**; 8 PA families flagged as *blocking* for a complete workflow | acceptance is the user's decision; the plan marks the dead end instead of hiding it |

## 5. Open decisions that gate the next phase

**Blocking Phase 5 (S1 cannot ship without):**
- **A-9** — add the `Staff` role row and the permission catalogue (else `GET /auth/me` cannot return `permissions`).
- **PA-55…PA-57 (file upload routes)** — else every `fileAssetId` field is unfillable and S2 documents block.
- **G-05** — `TreatWarningsAsErrors=true` (a one-line build-property change needing approval).
- **G-01/G-10** — fallback-404 envelope alignment and unique-violation → `409` mapping (ADR-14, ADR-10).

**Blocking a specific later slice:** **A-7** (stock decrement timing) before S7; **A-8** (partial expiry index) inside S5; **PA-22** before S9; **PA-30…PA-35** before S10; **PA-36…PA-41** and **PA-42…PA-46** before S8/S11 are complete; **PA-03** before S2 is complete.

**Still open, not owned by Phase 4:** OD-01…OD-08 (commercial/legal policy and launch scope), OD-22 (audit retention), OD-30, OD-44. Every affected field stays `TBD` / gated.

**Unconfirmed from Phase 2:** A-1…A-5 (application reopen, selling-pause flag, appointment states, no side-effecting GET, quotation address privacy).

## 6. Verified repository state

| Item | Verified value |
|---|---|
| Branch / HEAD at start | `backend-implemenation` / `813c4e6` |
| Working tree before writing | clean |
| Files created / modified | 5 new planning docs + 2 handoff files created; `handoff/README.md` modified |
| Totals check | 13 slices · 81 entities · 150 routes · 12 migrations |
| Phase 1–3 documents | **unchanged** (`git diff` on `docs/backend/01-*`, `02-*`, `contracts/`, `architecture/` is empty) |
| Code / packages / migrations | **none added**; still 0 entities, 0 controllers, 0 migrations |
| Build | `dotnet build apps/api/SouqSmart.slnx -c Release` → **0 warnings, 0 errors** |
| Tests | `dotnet test apps/api/SouqSmart.slnx -c Release --no-build` → **63 passed** |
| Database | untouched; no connection attempted |
| Secrets | `apps/api/.env` never opened; no host, ref, credential or URL in any new file |
| Restricted paths | `apps/storefront`, `apps/admin`, `apps/company`, `packages/*` — untouched |

## 7. Constraints and guardrails for the next agent

- Phase 5 starts **only** on the user's explicit "start phase 5". It is the first phase that writes code.
- Read `AGENTS.md`, this handoff, `04-implementation-slices.md` for the slice, and the Phase 3 architecture document for the area.
- **One slice at a time.** Do not start slice N+1 before slice N meets its acceptance matrix.
- The slice's migration is its own; never add a table from a later slice "to save a migration".
- Do not edit Phase 1–4 decisions to make implementation easier. Record a new amendment/ADR instead.
- Never modify `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`.
- Never open, print, copy or commit `apps/api/.env`; redact hosts/refs/passwords as `<redacted>`.
- No migration against the hosted database without explicit approval; no push, merge, force-push or history rewrite; do not rename the branch.
- Policy stays `TBD`: `TBD(OD-0x)` and feature flags are the correct answers.

## 8. Explicitly not done

- No C#, DTO, controller, handler, validator, entity, EF configuration, `DbSet<>` or migration.
- No package installed; no CI job; no OpenAPI artifact generated.
- No database change, seed or connection.
- No slice implemented; no proposal accepted.
- No Phase 3 decision re-opened; no Phase 1/2 document edited.
- No closure of OD-01…OD-08, OD-22, OD-30, OD-44.
- No calendar schedule, team size or budget estimate.

## 9. Next phase — first actions

Phase 5 is **slice implementation**, beginning with **S1**. Recommended first actions:

1. Confirm the four Phase-5 blockers in §5 (A-9, PA-55…PA-57, G-05, G-01/G-10).
2. Implement S1 only: 12 entities + configurations, one migration `InitialIdentityAndPlatform`, the auth/account/notification routes (20), the authorization pipeline (ADR-04/09), the UoW + transaction/idempotency behaviors (ADR-03/11), and S1's acceptance-matrix tests.
3. Before touching code, produce the change plan in the `AGENTS.md` template with exact paths.

Ready-to-use prompt for the next agent:

```text
Start Phase 5 of the Souq Smart backend: implement slice S1 (Identity & platform foundation) only.

Read first, in this order:
1. AGENTS.md (the exact-path change plan is mandatory before any tracked file changes)
2. docs/handoff/README.md and docs/handoff/phase-4-implementation-plan.md
3. docs/backend/04-implementation-slices.md §S1, docs/backend/04-acceptance-matrix.md §S1
4. docs/backend/04-migration-sequence.md (migration 1) and §7 verification checklist
5. docs/backend/architecture/03-architecture-decisions.md (ADR-01, ADR-02, ADR-03, ADR-04, ADR-09, ADR-11, ADR-14)
6. docs/backend/architecture/03-authorization-architecture.md and 03-authentication-architecture.md
7. docs/backend/01-domain-model-authentication.md, 01-domain-model-customers.md, 01-domain-model-management.md,
   docs/backend/contracts/authentication.md, docs/backend/contracts/customer-services.md (addresses, notifications)

Scope: S1 only — 12 entities, 20 routes, one migration, no later slice's table.
Must close first: A-9 (Staff role + permission catalogue), PA-55…PA-57 (file upload routes) or an explicit
user decision that documents/media cannot be exercised yet, G-05 (TreatWarningsAsErrors), G-01/G-10
(fallback 404 envelope, unique-violation to 409).

Rules:
- One migration named InitialIdentityAndPlatform in Persistence/Write/Migrations; no table outside S1.
- Authorization: deny-by-default requirements, resource handlers returning 404 for non-owned rows, CSRF
  double-submit plus Origin check, server-side session with 30 s revocation cache.
- No provider integration, no email delivery beyond the outbox + a no-op adapter.
- All S1 acceptance-matrix rows pass, including the anonymous route matrix and the authz/isolation tests.
- Do not touch apps/storefront, apps/admin, apps/company, packages/*. Never open apps/api/.env.
- No migration against the hosted database without approval. No push, merge or history rewrite.

Quality gate before the commit:
- dotnet build apps/api/SouqSmart.slnx -c Release -> 0 warnings, 0 errors (warnings as errors ON for touched projects)
- dotnet test apps/api/SouqSmart.slnx -c Release --no-build -> the 63 baseline tests plus the new S1 tests pass
- git status shows only the files in the approved change plan

Finish with docs/handoff/phase-5-s1-identity.md in the fixed 10-section format, append it to
docs/handoff/README.md, commit as feat(api): implement slice s1 identity and platform, then stop and wait
for "start s2".
```

## 10. Handoff acceptance checklist

- [x] Definitive slice list replaces the provisional map; numbering reconciliation included.
- [x] Every slice has entities, routes, one migration, INV/RACE, exit criteria and non-goals.
- [x] Totals reconcile: 81 entities, 150 routes, 12 migrations, 13 slices.
- [x] Dependency graph with reasons per edge, critical path and parallel windows.
- [x] Migration sequence with ordering traps and rollback posture; empty-baseline procedure.
- [x] Delivery plan with waves, flags, policy gates and risk register.
- [x] Acceptance matrix traceable to Phase 1 ids and Phase 3 sections.
- [x] A-6…A-9 carried to their slices; A-1…A-5 kept as open items.
- [x] No Phase 3 decision changed; no Phase 1/2 document edited.
- [x] Build 0/0 and 63/63 tests verified; only planned docs changed.
- [x] README updated; Phase 5 prompt included.
