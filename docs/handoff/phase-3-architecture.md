# Phase 3 handoff — Architecture & cross-cutting concerns

## 1. Phase identity and status

| Field | Value |
|---|---|
| Phase | 3 — Architecture and cross-cutting concerns (documentation and decisions only) |
| Status | **COMPLETE** — pending user acceptance |
| Date | 2026-12-08 |
| Branch | `backend-implemenation` (unchanged; not renamed, not pushed) |
| Base | Phase 2 commit `13043bf docs(backend): add phase 2 api contract` |
| Commit made in this phase | `docs(backend): add phase 3 architecture` (docs only, local) |
| Next phase | Phase 4 — implementation slicing and delivery planning (only after the user says "start Phase 4") |
| Sessions | Completed in one session. The repository was re-verified at the start: HEAD `13043bf`, clean tree, no Phase 3 file present. |

## 2. Objective and acceptance criteria

Turn the Phase 1 domain model and the Phase 2 API contract into an implementable technical architecture: layer and dependency rules, CQRS shape, transaction and concurrency strategy, authentication and authorization, reservation expiry, integration reliability, and OpenAPI strategy — **without writing code**.

Acceptance criteria — all met:

- [x] Architecture overview with four Mermaid diagrams (high level, dependency direction, command/query flow, request lifecycle) and an explicit existing-vs-proposed marker on every claim.
- [x] Authentication transport resolved through a documented ADR after a real comparison of cookie sessions vs JWT (two storage variants), with a weighted decision matrix, a recommendation and explicit re-open triggers.
- [x] Reservation expiration designed end to end, incl. double release, release of paid stock, checkout/payment/order races, concurrency, retry, recovery, observability; four scheduling approaches compared; no package installed.
- [x] Transactions and concurrency: UoW, boundaries, isolation, optimistic and pessimistic locking, idempotency, and all **18** `RACE-xx` with trigger / concurrent scenario / guarantee / protection / failure / mechanism. No blanket `Serializable`.
- [x] Authorization: RBAC + resource-based + ownership + company context, a module decision matrix, policy organisation and tests, admin/staff audit.
- [x] Integrations: payment, shipping, email/SMS, storage, PDF, AI (explicitly out of scope), webhooks, retries, timeouts, circuit breakers, outbox/inbox, dead letters, logging/tracing, with sync vs async distinguished.
- [x] OpenAPI 3.1 strategy incl. source of truth, security, errors, pagination, AR/EN, versioning, generated clients, CI gates, docs exposure, and how the 150 spec + 62 proposed routes are represented.
- [x] 14 ADRs in the required format, each mapped to an `OD-xx`, none reusing an ID.
- [x] 13 open decisions closed in the register with dates; remaining decisions listed as open.
- [x] Every `INV-xx`/`RACE-xx` referenced by the architecture exists in Phase 1 (mechanically checked: 0 dangling references).
- [x] Phase 2 contracts and Phase 1 domain docs unchanged (`git diff` on those paths is empty).
- [x] No C#, DTO, controller, entity, EF configuration, migration, package, pipeline or database change.
- [x] Build 0 warnings / 0 errors; 63/63 tests green; `git status` shows only planned docs.

## 3. Deliverables produced (exact paths)

| Action | Path | Contents |
|---|---|---|
| CREATE | `docs/backend/architecture/03-architecture-overview.md` | Layer responsibilities, project boundaries, dependency rules, bounded contexts (4 contexts over 20 modules), CQRS, behavior order, command/query/lifecycle diagrams, repository/UoW, domain vs integration events, transaction boundaries, cross-module communication, external boundaries, error propagation, validation strategy, 11 architectural gaps (G-01…G-11) |
| CREATE | `docs/backend/architecture/03-authentication-architecture.md` | Cross-origin vs cross-site analysis, Option A (cookie session) vs B1/B2 (JWT variants), weighted decision matrix, **ADR-04 decision**, non-negotiable conditions, re-open triggers, session mechanics, 2FA flow, revocation/caching, reset/verification, roles→capabilities, company-context chain |
| CREATE | `docs/backend/architecture/03-inventory-reservation-expiry.md` | Lifecycle (4 states), creation statement, expiry mechanism, four scheduling options compared, batch/claim SQL, why double release is impossible, idempotency/retry/recovery, RACE-02/05/17 and checkout-order races, observability metrics and alerts, sibling jobs |
| CREATE | `docs/backend/architecture/03-transactions-and-concurrency.md` | Principles, UoW boundaries, isolation-level table, optimistic `xmin`, three justified `FOR UPDATE` locks, idempotency lifecycle, **all 18 races** with six fields each, area notes (stock, coupons, payments, quotation, order derivation, refunds, settlements, inventory), failure→status-code table, test obligations |
| CREATE | `docs/backend/architecture/03-authorization-architecture.md` | AuthN vs authZ, three authorization layers, `staff` gap and recommendation, company-context flow, 25-row resource decision matrix, policy folder organisation, admin/staff audit rules, 8 isolation tests, 4 gaps |
| CREATE | `docs/backend/architecture/03-integrations-and-reliability.md` | Port-to-provider table with "not selected" states, sync/async dividing line, outbox/inbox mechanics, provider call discipline (timeout/retry/idempotency key/breaker), webhook contract, files/PDF, background infrastructure, rate limiting, logging/tracing, failure-mode table |
| CREATE | `docs/backend/architecture/03-openapi-strategy.md` | Existing generator facts, 3.1 target, three-artifact source-of-truth model, "implemented routes only" rule, schema conventions, error schemas, security schemes, pagination/filter/localization documentation, versioning/deprecation, generated clients, docs exposure, four CI gates, 150+62 representation |
| CREATE | `docs/backend/architecture/03-architecture-decisions.md` | ADR index + ADR-01…ADR-14, each with context, decision, alternatives, consequences, security, performance and implementation implications |
| MODIFY | `docs/backend/open-decisions.md` | Current-state paragraph updated; gates for OD-23…OD-40 and OD-41 set to CLOSED; **13 decision-log rows appended** |
| CREATE | `docs/handoff/phase-3-progress.md` | Audit, per-document completion, closures, amendments A-6…A-9, next task |
| MODIFY | `docs/handoff/README.md` | Phase 3 index row appended |
| CREATE | `docs/handoff/phase-3-architecture.md` | This handoff |

## 4. Decisions and defaults applied

| OD | Answer | ADR | Final? |
|---|---|---|---|
| **OD-41** | httpOnly `__Host-` cookie + server-side `Session` (opaque secret, hashed), `SameSite=Lax`, exact-origin CORS with credentials, CSRF double-submit **+** `Origin` check. JWT B2 and `localStorage` B1 rejected | ADR-04 | **CLOSED** |
| OD-23 | TTL reservation; database-claim sweep; Read Committed + conditional updates; three targeted row locks | ADR-05, ADR-10 | **CLOSED** |
| OD-24 | `Idempotency-Key` + `IdempotencyRecord` (scope, hash, stored response, 24 h/7 d) | ADR-11 | **CLOSED** |
| OD-25 | Private object storage behind `IFileStorage`, `FileAsset`, signed URLs ≤5 min, scan state; vendor = deployment config | ADR-12 | **CLOSED** |
| OD-27 | App-layer authorization authoritative; restricted runtime role before production; RLS re-evaluated as defence-in-depth | ADR-09 | **CLOSED** |
| OD-28 | `pg_trgm` + normalized columns; external engine only on measured need | ADR-12 | **CLOSED** |
| OD-34 | Returns/refunds workflow architecture; **window/coverage/legal wording remain TBD(OD-04)** | ADR-10 | **CLOSED (architecture)** |
| OD-35 | `Shipment` aggregate + events + POD; no carrier selected | — | **CLOSED** |
| OD-36 | Assignment → appointment → completion-with-evidence | — | **CLOSED** |
| OD-37 | In-app + email adapter via outbox; SMS behind a flag | ADR-07 | **CLOSED** |
| OD-38 | In-process hosted workers + transactional outbox + idempotent consumers; no Quartz/Hangfire/broker | ADR-06, ADR-07 | **CLOSED** |
| OD-39 | CORS allow-list + built-in rate limiter with Phase 2 §9 limits | ADR-13 | **CLOSED** |
| OD-40 | Testcontainers PostgreSQL + contract tests from OpenAPI + keep 63 unit tests | — | **CLOSED** |

Other architecture decisions recorded as ADRs without closing an OD: ADR-01 (layering), ADR-02 (CQRS/behavior order), ADR-03 (UoW/one transaction per command), ADR-08 (OpenAPI strategy; confirms OD-14), ADR-14 (single error envelope).

### Amendments that later phases must apply (from `phase-3-progress.md` §5)

| Ref | Amendment | Owner |
|---|---|---|
| A-6 | Add `Session.ActiveCompanyId` (nullable FK→`Company`) — the company context has nowhere durable to live today, while Phase 2 requires it to be server-side state | S1 |
| A-7 | Phase 1 §3 decrements stock "on confirm"; this design keeps `QuantityOnHand` until fulfilment and releases only `QuantityReserved` at expiry/cancel. Confirm or revert | S4 |
| A-8 | Reservation sweep needs a **partial** index `(expires_at) WHERE status='Active'` | S4 |
| A-9 | Contract's `staff` actor has no `Role` row; add a `Staff` role row (recommended) rather than a boolean | S1 |
| A-1…A-5 | The five Phase 2 amendments (application reopen, selling-pause flag, appointment states, no side-effecting GET, quotation address privacy) are **still unconfirmed by the user** | user + Phase 4 |

**No Phase 1 document was edited in this phase**; the amendments are recorded, not applied, so the domain model stays exactly as reviewed.

## 5. Open decisions that gate the next phase

**Not blocking Phase 4 (slicing is documentation/planning):** OD-01…OD-08 (commercial/legal policy, launch sequencing), OD-22 (audit retention/redaction), OD-30 (compatibility model), OD-44 (jsonb variant attributes — Phase 5 catalog slice).

**Gating Phase 5 slices, not Phase 4:** A-6/A-9 (S1), A-7/A-8 (S4), OD-44 (catalog), OD-01…OD-06 for every feature-gated route (subscriptions, campaigns, tax, commission, returns window, consultation pricing).

Phase 4 must therefore plan **sequencing and dependencies**, and must not close these.

## 6. Verified repository state

| Item | Verified value |
|---|---|
| Branch / HEAD at start | `backend-implemenation` / `13043bf` (confirmed present) |
| Files created / modified | 8 architecture docs + 2 handoff files created; `open-decisions.md` and `handoff/README.md` modified |
| Phase 2 contracts | **unchanged** (`git diff` on `docs/backend/contracts/`, `02-*.md` is empty) |
| Phase 1 domain docs | **unchanged** (same check) |
| INV/RACE reference audit | 58 referenced ids, all defined in `01-invariants-and-concurrency.md`, **0 dangling** |
| Code / packages / migrations | **none added**; still 0 entities, 0 controllers, 0 migrations |
| Build | `dotnet build apps/api/SouqSmart.slnx -c Release` → **0 warnings, 0 errors** |
| Tests | `dotnet test apps/api/SouqSmart.slnx -c Release --no-build` → **63 passed, 0 failed** |
| Database | untouched; no connection attempted |
| Secrets | `apps/api/.env` never opened, printed or copied; no host, ref, credential or URL in any new file |
| Restricted paths | `apps/storefront`, `apps/admin`, `apps/company`, `packages/*` — untouched |

## 7. Constraints and guardrails for the next agent

- Plan mode stays active for Phase 4 (planning only). Start Phase 5 **only** when the user says so.
- Read `AGENTS.md`, this handoff, `03-architecture-decisions.md`, then the specific architecture document for the area you touch.
- The architecture is the constraint: do not introduce a broker, an identity server, Quartz/Hangfire, `ProblemDetails`, `Serializable` isolation or a wildcard CORS policy without a new ADR.
- Do not edit Phase 1 or Phase 2 documents to make an implementation easier; if a model change is truly required, record it as an amendment and get it accepted.
- Never modify `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`.
- Never open, print, copy or commit `apps/api/.env`; redact hosts/refs/passwords as `<redacted>`.
- No migration against the hosted database without approval; no push, merge, force-push or history rewrite; do not rename the branch.
- TBD policy stays TBD: `TBD(OD-0x)` and `FEATURE_DISABLED` are correct answers until the decision closes.

## 8. Explicitly not done

- No C#, DTO, validator, handler, controller, middleware, policy, entity, configuration, `DbSet<>` or migration.
- No package installed (no Quartz, Hangfire, Redis, Polly, OpenTelemetry, `Microsoft.Extensions.Http.Resilience`, test framework for containers).
- No CI job, no OpenAPI artifact generated, no generated client.
- No database change, seed or connection.
- No provider selected (payment, email, SMS, shipping, storage vendor).
- No frontend or `packages/*` change.
- No closure of OD-01…OD-08, OD-22, OD-30, OD-44.
- No Phase 1 amendment applied (A-6…A-9 recorded only).
- No implementation slicing (that is Phase 4) and no feature work (Phase 5).

## 9. Next phase — first actions

Phase 4 is **implementation slicing and delivery planning**: turn 81 entities and 212 routes into an ordered set of vertical slices with dependencies, exit criteria, migration ordering and a realistic delivery sequence. It produces a plan, not code.

Ready-to-use prompt for the next agent:

```text
Start Phase 4 of the Souq Smart backend: implementation slicing and delivery planning (planning documents only; no code).

Read first, in this order:
1. AGENTS.md
2. docs/handoff/README.md and docs/handoff/phase-3-architecture.md
3. docs/backend/architecture/03-architecture-decisions.md (all 14 ADRs)
4. docs/backend/architecture/03-architecture-overview.md (gaps G-01…G-11)
5. docs/backend/02-traceability.md (routes ↔ entities) and docs/backend/02-proposed-additions.md
6. docs/backend/01-domain-model.md (81-entity → provisional slice map S1…S10)
7. docs/backend/open-decisions.md (what remains open and what it gates)

Deliver, under docs/backend/:
1. 04-implementation-slices.md — the definitive slice list replacing the provisional S1…S10 from Phase 1. For each slice: goal, owning modules, entities created, routes delivered (from the 150, plus any accepted PA-xx), migrations produced (one per slice, never an InitialCreate), invariants and RACE ids that must be proven in that slice, exit criteria, and explicit non-goals.
2. 04-dependency-graph.md — why the order is what it is: what blocks what, with a Mermaid DAG. Include the cross-slice couplings the architecture forces (S1 identity before every authorized route; S4 checkout before S5 payments; S4 reservations before the expiry job; S2 companies before vendor catalog).
3. 04-migration-sequence.md — the migration plan: one migration per slice, what each contains, ordering constraints, rollback posture per migration, how the empty baseline (0 entities) becomes the first real migration, and the rule that no slice depends on a later slice's schema.
4. 04-delivery-plan.md — sequencing with dependencies, parallelisable work (frontend vs backend, independent modules), feature flags needed for gated areas (subscriptions, campaigns, SMS, multi-currency), TBD policy items that must close before a slice can ship, and a risk register with mitigations.
5. 04-acceptance-matrix.md — for each slice, the tests that must exist before it is "done": the RACE-xx tests from 01-invariants-and-concurrency.md §10, the authorization tests from 03-authorization-architecture.md §8, the contract tests from 03-openapi-strategy.md §12, and the money-invariant tests.
Then docs/handoff/phase-4-implementation-plan.md in the fixed 10-section format and a row in docs/handoff/README.md.

Rules:
- Planning only: no C#, controller, entity, EF configuration, migration, package or pipeline change.
- Do not re-order Phase 3 decisions; if a slice needs a different architecture, record it as an ADR amendment, do not silently change it.
- Carry the Phase 3 amendments A-6 (Session.ActiveCompanyId), A-7 (stock decrement timing), A-8 (partial expiry index) and A-9 (Staff role) into the slice that owns them as explicit tasks.
- Carry the five unconfirmed Phase 2 amendments (A-1…A-5) as open acceptance items.
- No business policy invented; OD-01…OD-08 stay TBD and feature-gated.
- No push, merge, history rewrite or database change. Never open apps/api/.env.

Quality gate before the single commit:
- dotnet build apps/api/SouqSmart.slnx -c Release -> 0 warnings, 0 errors
- dotnet test apps/api/SouqSmart.slnx -c Release --no-build -> 63 passed
- git status shows only the planned docs

Commit as docs(backend): add phase 4 implementation plan, then stop and wait for "start Phase 5".
```

## 10. Handoff acceptance checklist

- [x] Architecture overview with 4 Mermaid diagrams and existing/proposed markers.
- [x] Authentication decision resolved (OD-41) with a real comparison, matrix, conditions and re-open triggers.
- [x] Reservation expiry handles RACE-01/02/11/17 and the paid-stock case, with metrics, alerts and recovery.
- [x] All 18 races specify trigger, concurrent scenario, guarantee, protection, failure and mechanism.
- [x] Authorization model covers roles, ownership, company context, admin/staff, isolation tests.
- [x] Integration reliability covers sync/async split, outbox/inbox, webhook dedupe, dead letters, timeouts, breakers, logging.
- [x] OpenAPI 3.1 strategy covers source of truth, CI gates, security, errors, clients exposure, and 150+62 representation.
- [x] 14 ADRs consistent with each other and with the contracts; each names alternatives and consequences.
- [x] 13 ODs closed with dates; remaining ODs listed and unpushed.
- [x] INVs/RACEs all exist; 0 dangling references.
- [x] Phase 1 and Phase 2 documents unchanged; contracts intact.
- [x] Build 0/0, 63/63 tests, git status clean of unplanned changes (see §6).
- [x] `docs/handoff/README.md` updated; progress file retained; Phase 4 prompt included.
