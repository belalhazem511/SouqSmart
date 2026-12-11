# Phase 6 — S4 progress log (resume point)

Status: **COMPLETE (awaiting review)** · Date: 2026-12-10 · Branch: `backend-implemenation` · Base commit: `bdcc100` (S3 ACCEPTED)

Baseline at start: 235 tests (206 HTTP + 29 database), 48 routes, 28 tables, 4 migrations, working tree clean.
Baseline at end: **279 tests (243 HTTP/domain + 36 database), 65 routes, 34 tables, 5 migrations**, build 0/0, no model drift.

## Resume instructions

1. Read `docs/handoff/phase-6-s4-implementation.md` — it is the authority, this file is only the checkpoint log.
2. `git log --oneline -6` should show: plan `81bf81a`, domain/schema `5c9348d`, use cases `f9d9ba6`, routes `2e33254`, tests `e779578`, docs (last).
3. Quality gate (needs a disposable PostgreSQL 16.4 on 127.0.0.1:55432):
   - `dotnet build apps/api/SouqSmart.slnx -c Release`
   - `SOUQSMART_TEST_DATABASE='Host=127.0.0.1;Port=55432;Database=postgres;Username=postgres' dotnet test apps/api/SouqSmart.slnx -c Release`
   - `DIRECT_URL='postgresql://postgres@127.0.0.1:55432/postgres' dotnet ef migrations has-pending-model-changes --project src/Infrastructure/SouqSmart.Infrastructure --startup-project src/Presentation/SouqSmart.API`
4. Next slice is S5. The ready-to-use prompt is in the handoff §9.

## Commits (local only, nothing pushed)

1. `81bf81a` `docs(handoff): record the s4 change plan`
2. `5c9348d` `feat(backend): add s4 governance schema and domain`
3. `f9d9ba6` `feat(backend): add s4 vendor and admin catalog use cases`
4. `2e33254` `feat(backend): serve the seventeen s4 routes`
5. `e779578` `test(backend): cover s4 tenant scope, review, import and compatibility`
6. docs commit (traceability, migration sequence, four contracts, this log, handoff, README index)

## Progress

- [x] Step 0 orientation (baseline 235 tests, 48 routes, 28 tables, 4 migrations, clean tree).
- [x] Change plan written and committed before any S4 code.
- [x] Domain: 6 entities, 8 enums, `Product.Archive`/`ApplySharedFields`, error codes, permissions.
- [x] Persistence: 6 EF configurations, migration `CatalogGovernance` (two functional partial uniques in raw SQL), DbSets, unique-violation mapper entries.
- [x] Application: store port, snapshot/hash, support, five handler files (vendor products, import, admin review, brand/category requests, compatibility).
- [x] Infrastructure: `CatalogGovernanceStore`, `CatalogSettings`, DI registration.
- [x] Presentation: 5 controllers, 17 routes, middleware status map (`CONFLICT` → 409).
- [x] Tests: 37 HTTP/domain + 7 database, guards updated (34 tables, 65 routes, S5 later-slice guard), baseline 29 → 36.
- [x] Full suite on disposable PostgreSQL 16.4, twice: 279/279; `has-pending-model-changes` clean.
- [x] Docs + handoff written; README index appended.

## Known limits / debt

- Offers/inventory (price, stock, `offerCount`) are S5; S4 refuses those fields with `400 OFFERS_NOT_AVAILABLE`.
- `price_asc`/`price_desc` return `400 INVALID_SORT` until S5.
- Import rows arrive in the request body (OD-25: no storage provider); the preview is capped at 500 reported errors.
- Rate limits on `/search` and `/products/compare` are still missing, and the two new write routes need the public-write bucket when the limiter policy is extended.
- No reviewer filter/assignment and `slaDueAt` is always `null` (no SLA policy).
