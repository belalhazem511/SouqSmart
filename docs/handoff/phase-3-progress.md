# Phase 3 progress — Architecture & cross-cutting concerns

Living resume file. **Read this first if Phase 3 is interrupted.** Update after every completed document.

Date: 2026-12-08 · Branch: `backend-implemenation` · Documentation/architecture only.

## 1. Initial repository audit (verified before writing)

| Item | Verified value |
|---|---|
| Branch | `backend-implemenation` |
| HEAD at start | `13043bf docs(backend): add phase 2 api contract` (confirmed via `git cat-file -t`) |
| Working tree | clean |
| Phase 2 state | COMPLETE: 150/150 routes documented exactly once, 62 proposals, 81 entities traced |
| `docs/backend/architecture/` | absent at start — created by this phase |
| Solution | `apps/api/SouqSmart.slnx`; `Core/SouqSmart.Domain`, `Core/SouqSmart.Application`, `Infrastructure/SouqSmart.Infrastructure`, `Presentation/SouqSmart.API`, `tests/SouqSmart.Tests` |
| TFM / SDK | `net10.0` / `10.0.112`; `TreatWarningsAsErrors=false` |
| Host | `Program.cs`: `DotEnvFile.LoadIfPresent()` → Serilog → `PORT` (default 4000) → `UseUrls(http://0.0.0.0:{port})` |
| Pipeline | `RequestLoggingMiddleware` → `GlobalExceptionHandlingMiddleware` → `MapOpenApi("/openapi/{documentName}.json")` → Scalar `/api/docs` → health → `MapControllers()` → fallback 404 |
| CQRS | MediatR 12.4.1 + `LoggingBehavior` + `ValidationBehavior` only |
| Persistence | EF Core 10.0.15 + Npgsql 10.0.0; empty `OnModelCreating`; **0 entities / 0 DbSet / 0 migrations** |
| Auth | **none** (no `AddAuthentication`, no `AddAuthorization`) |
| Jobs | **none** (no `IHostedService`) |
| Versioning | no package; `/api/v1` hardcoded in controller templates |
| Tests | 63 xunit (NSubstitute, FluentAssertions, `WebApplicationFactory`) |

Gaps discovered (G-01…G-16, detailed in the documents): fallback-404 envelope mismatch, no auth pipeline, no UoW/transaction behavior, no outbox/worker, `TreatWarningsAsErrors=false`, public Scalar UI, no CORS, no rate limiting, no dependency-direction test, no unique-violation mapping, no versioning guard, no `Session.ActiveCompanyId`, no `staff` role row, no permission catalogue, no endpoint metadata for OpenAPI/anon tests, admin-read audit cost.

## 2. Completion state

| Document | ADRs | Status |
|---|---|---|
| `03-architecture-overview.md` | ADR-01, ADR-02, ADR-03 | **COMPLETE** |
| `03-authentication-architecture.md` | ADR-04 (OD-41) | **COMPLETE** |
| `03-inventory-reservation-expiry.md` | ADR-05, ADR-06 | **COMPLETE** |
| `03-transactions-and-concurrency.md` | ADR-10, ADR-11 | **COMPLETE** |
| `03-authorization-architecture.md` | ADR-09 | **COMPLETE** |
| `03-integrations-and-reliability.md` | ADR-07, ADR-12, ADR-13 | **COMPLETE** |
| `03-openapi-strategy.md` | ADR-08 | **COMPLETE** |
| `03-architecture-decisions.md` | ADR-01…ADR-14 index + 14 records | **COMPLETE** |

## 3. Decisions closed in this phase

Recorded in `docs/backend/open-decisions.md` (13 log rows appended, gates updated):

OD-23, OD-24, OD-25, OD-27, OD-28, OD-34 (architecture only), OD-35, OD-36, OD-37, OD-38, OD-39, OD-40, **OD-41**.

| Decision | Answer |
|---|---|
| OD-41 | httpOnly `__Host-` cookie + server-side `Session`; CSRF double-submit + Origin; JWT variants rejected (ADR-04) |
| OD-23 | TTL reservation + database-claim sweep + Read Committed + conditional updates (ADR-05, ADR-10) |
| OD-24 | `Idempotency-Key` + `IdempotencyRecord` (ADR-11) |
| OD-38 | In-process hosted workers + transactional outbox (ADR-06, ADR-07) |
| OD-25/OD-28 | Private object storage via `FileAsset` + signed URLs; `pg_trgm` search (ADR-12) |
| OD-39 | CORS allow-list + built-in rate limiter (ADR-13) |

## 4. Decisions still open after this phase

- **OD-01…OD-08** — commercial/legal policy and launch sequencing. Every affected contract field stays `TBD`/feature-gated.
- **OD-22** — audit retention and redaction (the audit *model* is set; retention is not).
- **OD-30** — compatibility result model detail beyond the 4-state enum.
- **OD-44** — jsonb variant attributes; Phase 5 catalog slice. `02-catalog-filtering.md` §7 records the trigger for normalising.

## 5. Problems discovered / amendments required by later phases

| Ref | Problem | Required action | Owner |
|---|---|---|---|
| A-6 | `Session` (Phase 1) has `ActiveRole` but **no `ActiveCompanyId`**, while Phase 2 requires the selected company to be server-side state | Add nullable `ActiveCompanyId uuid FK→Company` to `Session` and to `01-domain-model-authentication.md` | S1 (Phase 5) |
| A-7 | Phase 1 §3 says stock decrements "on confirm"; this design keeps `QuantityOnHand` until fulfilment and releases only `QuantityReserved` at expiry/cancel | Confirm A-7 in `01-status-machines.md` §3 or revert the design | S4 (Phase 5) |
| A-8 | The reservation sweep needs a **partial** index `(expires_at) WHERE status='Active'` | Verify/add in the S4 migration | S4 |
| A-9 | Contract has no `Staff` role; Phase 1 catalogue has no `Staff` row | Add a `Staff` row to `Role` (recommended) in S1 | S1 |
| A-1…A-5 | The five Phase 2 amendments (application reopen, selling pause flag, appointment states, no side-effecting GET, quotation address privacy) remain **unconfirmed by the user** | Keep as documented; do not implement against them silently | user + Phase 4 |

## 6. Last verified checkpoint

Documents written, decisions recorded, **no code touched**. Verification (build/test/git status) is run immediately before the Phase 3 commit and recorded in `phase-3-architecture.md` §6.

## 7. Next task

Phase 3 is complete. Next: user says `start Phase 4` (implementation slicing and delivery planning). Do **not** start Phase 4 or Phase 5 automatically.
