# Phase 6.11 closure — S9 acceptance progress

Task: close S9 to COMPLETE. Branch `backend-implementation` (no rename, no push, no merge, no history
rewrite). Never touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`; never open
`.env`; never contact real Supabase; `Souq-Smart-S5-Continuation-Handoff.md` stays untracked.
Do not claim CI passed.

## Step 0 — orientation and baseline (DONE)

- Fresh disposable PostgreSQL 16.4 on `127.0.0.1:55438` (data dir
  `C:/Users/ehaby/AppData/Local/Temp/s9c-pg-data`, binaries
  `C:/Users/ehaby/AppData/Local/Temp/s5smoke/pgsql/bin`).
- `dotnet build SouqSmart.slnx -c Release`: 0 warnings, 0 errors.
- Full suite with `SOUQSMART_TEST_DATABASE='Host=127.0.0.1;Port=55438;Database=postgres;Username=postgres'`:
  **447/447 passed**.
- Migrations in the folder: **12** (13 `.cs` files incl. `SouqSmartDbContextModelSnapshot.cs`).
- Route/table guards pass (125 routes, 66 tables). `has-pending-model-changes`: clean.
- Handoff/README/progress log read. Baseline matches the S9 handoff: 447 tests, 125 routes, 66
  tables, 12 migrations.

## Step 1 — closure items from earlier slices

| Item | Recorded in S7/S8 handoffs? | Status |
|---|---|---|
| (a) Extended HTTP smoke | S7 hardening §8 and S8 §6 both record a scripted real-API smoke | recorded |
| (b) Authorization sweep table over all routes | `phase-6-s8-progress.md` Part 1b (96 routes) + `AuthorizationSweepTests.cs` | recorded for 96; S9 adds 17 → sweep table extended in the closure handoff |
| (c) Mutation proofs for every S8 protection | S8 §5 table lists both S8 protections with the mutation and the failing test | recorded |
| (d) Dev-only seeder review | No dev seeder exists in the repository (no `*Seed*` file outside `RolesSeed.cs`; no seeder project; no `Seed` call in `Program.cs`) | verified absent; smoke seeds by SQL; nothing to review |

## Step 2 — real-API smoke (PENDING)

## Step 3 — risk checks (PENDING)

- (a) price integrity after accept — test to add.
- (b) expiry clock — accept and worker read `TimeProvider` (application clock) inside a transaction
  that locks the row. Hole: two API instances with skewed clocks can disagree. Will add failing tests
  first (skewed slow clock cannot accept an expired-by-database request; skewed fast clock cannot
  expire a still-valid request) and move the decision to database time (`SELECT now()` in the same
  transaction).
- (c) vendor privacy at JSON level — existing flow test asserts; extend for contact fields.
- (d) PDF content/ownership/logs — extend assertions; check logs in smoke.
- (e) PA-22 admin assignment — hole found: assignment does not refuse a request past `ExpiresAt`
  whose status is still Open. Failing test first, then fix. Audit row and duplicate assignment test.
- (f) accept authorization / accepted quotation not editable — extend flow test.

## Step 4 — soak and flakiness (PENDING)

## Step 5 — handoff (PENDING)

## Commit log

| Commit | Scope | Build | Tests |
|---|---|---|---|
| (baseline) `b04341a` | S9 implementation committed | 0/0 | 447/447 |
| Closure 1 | DB clock for accept/expiry/assignment (`GetTransactionNowAsync` = PostgreSQL `now()` inside the transaction), PA-22 refuses expired request, cancel audit data as JSON (was failing on jsonb in PostgreSQL), new DB tests (slow-clock accept, fast-clock expiry, price integrity after accept, PA-22 idempotent/audit/expired), HTTP tests (accepted request edit/submit/cancel 409, PDF content, contact privacy, PA-22 expired + duplicate + audit), baseline 100 → 103 | 0/0 | 450/450 (103 database) |
| Closure 2 | make Proof4 slow-clock test deterministic (sequential accept then sweep), mutation proofs N1–N4 all detected and restored | 0/0 | S9 database 16/16 |
| Closure 3 | real-API smoke found a defect: an offer line without `productVariantId` did not inherit the request item's variant (service line, no stock reserved). Failing DB test first, then `QuotationOfferRules.CreateItemsAsync` inherits the variant; baseline 103 → 104. Real-API smoke then passed (all checks green, see handoff §smoke). | 0/0 | S9 23/23 (17 database), smoke PASS |
