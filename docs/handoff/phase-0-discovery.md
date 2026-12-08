# Phase 0 handoff — Discovery

## 1. Phase identity and status

| Field | Value |
|---|---|
| Phase | 0 — Discovery and gap analysis |
| Status | **COMPLETE** (documents only) |
| Date | 2026-12-08 |
| Branch | `backend-implemenation` |
| Base | `refactor/dotnet-backend` @ `b0b92cf` |
| Commit made in this phase | None |
| Next phase | Phase 1 — Domain model and persistence |

## 2. Objective and acceptance criteria

Produce a complete, verified picture of the specification versus the current repository **before** any implementation, and capture every undecided business/technical question with options and a recommended default.

Acceptance criteria — all met:

- Spec read in full and all headline counts independently verified.
- Repository structure, dependencies, tests, database state and CI audited.
- Spec-vs-repo conflicts and inconsistencies listed with a resolution rule.
- Gaps in entities, routes, workflows, authorization and data modelling identified.
- Risk register produced.
- Open decisions register with options, recommended default, impact and gate.
- No application code, migration, route, commit or database change.

## 3. Deliverables produced (exact paths)

| Action | Path | Contents |
|---|---|---|
| CREATE | `docs/backend/00-discovery.md` | Sources, verified spec inventory, repo inventory, coverage matrix, gap analysis, conflicts, risk register, conclusion |
| CREATE | `docs/backend/open-decisions.md` | OD-01…OD-40 with options, recommended default, impact, gate; decision log; D-01…D-11 cross-reference |
| CREATE | `docs/handoff/phase-0-discovery.md` | This handoff |
| CREATE | `docs/handoff/README.md` | Handoff index and the fixed 10-section format |

Nothing else was created or modified.

## 4. Decisions and defaults applied

No decision has been formally closed. The following recommended defaults are proposed and are **not yet applied to code** (there is no code to apply them to):

| ID | Topic | Recommended default |
|---|---|---|
| OD-15 | Entity IDs | `Guid` v7, opaque in URLs |
| OD-16 | Money | `numeric(18,2)` EGP, `decimal`, line-level rounding half-away-from-zero, currency code stored |
| OD-17 | Bilingual content | Paired `*Ar`/`*En` columns behind a value object; both required before publish |
| OD-18 | Auth | ASP.NET Core Identity + server-side `Session`, httpOnly cookie, TOTP admin 2FA, Google login |
| OD-19 | Company membership | `CompanyMembership` table; company resolved from membership, never from client input |
| OD-21 | Archival | Status + `ArchivedAt`; no delete on orders/payments/invoices |
| OD-26 | Status machines | Enums + documented transition tables in Phase 1 |
| OD-29 | Missing entities/routes | Add `StockAlert`, `CategoryRequest`, `ProductImportJob`, `IdempotencyRecord`, `FileAsset` + workflow routes |
| OD-31 | Snapshots | Human-readable order numbers + price/commission/tax/product snapshots on `OrderItem` |

The user has approved starting the phases; the defaults above still need an explicit "accepted" or an override before the Phase 1 migration is generated.

## 5. Open decisions that gate the next phase

Blocking Phase 1 (schema-shaping): **OD-15, OD-16, OD-17, OD-18, OD-19, OD-26, OD-29, OD-31**.
Blocking Phase 2 (contract): **OD-09…OD-14, OD-20, OD-32, OD-33**.
Blocking Phase 3 (platform): **OD-23…OD-25, OD-27, OD-28, OD-34…OD-40**.
Commercial and legal policy (**OD-01…OD-06**) must stay configurable or feature-gated; they never block the schema but they block launch of the affected workflow.

Full detail: `docs/backend/open-decisions.md`.

## 6. Verified repository state

| Item | Verified value |
|---|---|
| Branch / HEAD | `backend-implemenation` / `b0b92cf` |
| Working tree | clean before and after this phase |
| Base branch | `refactor/dotnet-backend` at the same commit |
| Solution | `apps/api/SouqSmart.slnx`, 5 projects |
| Target framework | `net10.0` (`Directory.Build.props`), SDK pin `10.0.112` |
| Build | `dotnet build apps/api/SouqSmart.slnx -c Release` → **succeeded, 0 warnings, 0 errors** |
| Tests | `dotnet test … -c Release --no-build` → **63 passed, 0 failed, 0 skipped** |
| DbSets | 0 |
| EF configurations | 0 (folder holds only `.gitkeep`) |
| Migrations | 0 (folder holds only `.gitkeep`) |
| Controllers | 0 |
| Business features | 0 |
| Database | Supabase reachable; **no application tables**, `__EFMigrationsHistory` absent, `db:migrate:status` = "No migrations were found" |
| Health | `/api/v1/health` 200; `/api/v1/health/ready` 200 with `database: connected` |
| Spec counts | 20 modules, **74** entities, **150** routes, **13** admin groups, 57 reference views — all reconciled |
| Port / docs | 4000, Scalar at `/api/docs`, OpenAPI at `/openapi/v1.json` |

## 7. Constraints and guardrails for the next agent

- Read `AGENTS.md` first; the exact-path change plan is mandatory before touching any tracked file.
- Never modify `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`.
- Never open, print, copy or commit `apps/api/.env`. No real project ref, host, password or connection string in any doc, log or commit. Redact as `<redacted>`.
- Repo wins on stack (ASP.NET Core 10, EF Core 10 + Npgsql, MediatR/CQRS, `/api/v1`, port 4000); the spec wins on business rules.
- Ignore the spec's NestJS/Prisma baseline; do not reintroduce those tools.
- Do not invent business policy. Subscription pricing, commissions, tax, returns, privacy/guardian consent and payment agreements stay configuration/strategy/feature-gated until approved.
- No push, merge, force-push or commit rewriting unless the user asks. One focused branch: `backend-implemenation`.
- No new migration is applied to Supabase without explicit approval; Phase 0 made no DB contact beyond the read-only checks already recorded.
- Quality gate on every commit: `dotnet build apps/api/SouqSmart.slnx -c Release` at 0 warnings/0 errors and `dotnet test` green.
- Preserve the existing error envelope, lowercase routes, health checks and 63 tests.
- Plan mode is over; the create/update scope for a phase is limited to the files declared in that phase's change plan.

## 8. Explicitly not done

- No domain entities, enums or value objects.
- No `DbSet<>`, EF configuration or migration.
- No controller, route, DTO or request handler.
- No authentication, authorization, CORS or middleware change.
- No database schema change, no data seed, no migration applied.
- No commit, push or pull request.
- No frontend or `packages/*` change.
- No decision formally closed (register remains open).

## 9. Next phase — first actions

Phase 1 (domain model and persistence) should start with a new change plan that:

1. Confirms or overrides the eight blocking defaults (OD-15…OD-19, OD-26, OD-29, OD-31).
2. Declares the exact file layout for the 74 spec entities plus the 5 proposed entities under `apps/api/src/Core/SouqSmart.Domain/` (feature-first folders), the enums, and the value objects (`Money`, `LocalizedText`).
3. Declares the exact EF configuration files under `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Configurations/` and the `DbSet<>` additions to `SouqSmartDbContext`.
4. Documents every status machine as a transition table before writing the enums.
5. Generates `InitialCreate` under `Persistence/Write/Migrations/` and reviews the SQL **without applying it** to Supabase unless the user approves.
6. Runs the quality gate and produces `docs/handoff/phase-1-domain-model.md`, appended to `docs/handoff/README.md`.

Phase 1 must not add controllers, routes or business handlers.

## 10. Handoff acceptance checklist

- [x] Spec fully read and counts verified (20 / 74 / 150 / 13).
- [x] Repository audited at `b0b92cf`; no assumptions about non-existent code.
- [x] Conflict resolution rule stated (repo wins on stack).
- [x] Gaps, risks and open decisions documented with IDs.
- [x] Handoff is self-contained: an agent with no prior context can continue.
- [x] No source, schema, database, secret or frontend change.
- [x] Build 0 warnings / 0 errors; 63/63 tests green.
- [x] Working tree clean; branch `backend-implemenation` at `b0b92cf`.
