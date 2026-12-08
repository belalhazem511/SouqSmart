# Phase 5 — Progress log

Status: **COMPLETE for S1** · Started 2026-12-08 · Branch `backend-implemenation` · Base `9f3830b`

This log records each milestone in order. It is updated as work lands; the final state is
summarised in `phase-5-s1-implementation.md`.

| # | Milestone | State | Evidence |
|---|---|---|---|
| 1 | Repository audit against Phase 4 | done | HEAD `9f3830b`, clean tree, no `04-*` file missing, no code beyond the shell |
| 2 | A-1…A-9 decisions recorded | done | `05-decision-resolution.md` §1–§2, `01-amendments.md` AM-01…AM-03 |
| 3 | PA-55…PA-57 accepted as baseline routes | done | `contracts/files.md`, `02-traceability.md` |
| 4 | Eight blocking proposal groups decided | done | `05-decision-resolution.md` §4 — 8 × ACCEPT, 33 routes, 29 deferrals |
| 5 | Phase 4 documents updated to the new counts (183) | done | `04-implementation-slices.md`, `04-dependency-graph.md`, `04-delivery-plan.md`, `04-acceptance-matrix.md` |
| 6 | S1 domain: 12 entities, enums, permission catalogue | done | `Domain/Entities/*`, `Domain/Security/*` |
| 7 | S1 application: 19 use cases, ports, authorization behavior | done | `Application/Features/*`, `Application/Common/*` |
| 8 | S1 infrastructure: 12 configurations, stores, security services | done | `Infrastructure/Persistence/*`, `Infrastructure/Security/*` |
| 9 | Migration `InitialIdentityAndPlatform` | done | 12 tables, 9 unique indexes, 4 partial indexes, 2 checks, 7 role rows |
| 10 | S1 API: 20 routes, session handler, CSRF, CORS, denial envelope | done | `API/Controllers/*`, `API/Security/*` |
| 11 | G-01, G-05, G-10 closed | done | fallback envelope test, `TreatWarningsAsErrors=true`, `UniqueViolationMapper` |
| 12 | S1 tests | done | 52 new tests; whole suite 115/115 |
| 13 | Build and test gate | done | 0 warnings, 0 errors; 115 passed |
| 14 | Migration consistency | done | `has-pending-model-changes` → none; `migrations script` → 12 `CREATE TABLE` |
| 15 | Handoff and commit | done | this file, `phase-5-s1-implementation.md`, commit `49dbdc9` |
| 16 | Phase 5.1: portable PostgreSQL 16.4 in `%TEMP%`, migration applied to an empty database | done | 12 tables, 9 unique indexes, 4 partial indexes, 2 checks, 7 roles, second run clean |
| 17 | Phase 5.1: 12 database integration tests | done | 12/12 pass against the disposable database |
| 18 | Phase 5.1: 2FA bootstrap and replay fixes, timing fix | done | 2 routes added, one column, setup-only session |
| 19 | Phase 5.1: critical defect — authorization behavior was never registered | **fixed** | registered before validation; setup session now gets `403` |
| 20 | Phase 5.1: full gate and commit | done | 133/133 tests, 0 warnings; `docs/handoff/phase-5-readiness.md` |
| 21 | Phase 5.2: rate limiting on every credential route | done | two token buckets (address + account), `429 RATE_LIMITED` + `Retry-After`, 10 tests |
| 22 | Phase 5.2: 2FA recovery codes | done | 10 single-use hashed codes, `POST /auth/recover-2fa`, second S1 migration, 9 tests |
| 23 | Phase 5.2: Admin bootstrap procedure and CI PostgreSQL service | done | `docs/operations/admin-bootstrap.md`; `postgres:17-alpine` service + mandatory database step |
| 24 | Phase 5.2: full gate and commit | done | 154/154 tests (15 with PostgreSQL), 0 warnings; `docs/handoff/phase-5-s1-final-hardening.md` |

## Blockers met during the phase

| Blocker | Handling |
|---|---|
| No PostgreSQL instance and no Docker on the machine | No Testcontainers package is installed, so the DB-level acceptance rows (B-8) cannot run. Verified the schema with the design-time model, the generated SQL and `has-pending-model-changes` instead. Reported, not hidden. |
| MSB3277 (EF Core Relational 10.0.0 vs 10.0.15) appeared once warnings were errors | Pinned `Microsoft.EntityFrameworkCore.Relational` 10.0.15 in Infrastructure. No new package, no upgrade. |
| 2FA enrolment has no route (PA-08 deferred) | Login refuses a privileged account without a secret (`403`), which is the safe direction. Documented as the one authentication gap. |
