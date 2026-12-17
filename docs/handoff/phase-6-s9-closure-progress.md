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

## Step 2 — real-API smoke (DONE 2026-12-17)

- Real API on `127.0.0.1:4019` against database `s9smoke` on the disposable PostgreSQL 16.4
  (12 migrations applied with `dotnet ef database update`), env vars explicit (no `.env`).
- Seeding: SQL for reference data, approved companies A/B, product/variant/offer/inventory,
  admin role + 2FA fields + server-side Admin session; accounts registered and verified through
  the API (development verification-code logging enabled by operator env only).
- Defect found by the smoke: an offer line without `productVariantId` did NOT inherit the request
  item's variant, so accept created a service line and reserved no stock. Failing DB test written
  first (`Proof_an_offer_line_without_a_variant_inherits_the_request_item_variant_and_reserves_stock`),
  fixed in `QuotationOfferRules.CreateItemsAsync`, rerun: smoke PASS. Baseline 103 → 104.
- Smoke checks that passed: create/submit/admin assign (PA-22) → offers A 120 / B 100 → vendor A
  privacy (no B id/price/name, no street/email/phone) → B revises v2 (90) → compare → stale v1 409
  `OFFER_NOT_LATEST` → accept v2 201 PendingPayment 90 → SQL: 1 order, unit price 90 (not catalog
  25), A offer `Superseded`, request `Converted`, reservation qty 1 → replay identical 201 → second
  accept 409 → PDF valid (NOT A TAX INVOICE, Total 90.00 EGP, no other vendor/contact/commission/VAT),
  tampered 401, expired 401, other customer/vendor link 404 → other customer 404s, customer on
  vendor route 403 → real 429 with Retry-After → API log has no street, token or PDF content.
- Server stopped, `s9smoke` database dropped, smoke temp files deleted.

## Step 3 — risk checks (DONE)

- a) Price integrity: `Proof_a_the_order_keeps_the_accepted_quoted_prices_when_catalog_and_offer_rows_change_later`
  (catalog price and offer rows changed after accept; order snapshot stays 90.00); mutation N4 detected.
  No repricing at accept.
- b) Expiry clock: accept, expiry worker and admin assignment decide with the database clock
  (`SELECT now()` through `IQuotationStore.GetTransactionNowAsync` inside the transaction). Tests:
  slow application clock cannot accept an expired-by-database request; fast application clock
  cannot expire a still-valid request/offer; mutations N1/N2 detected.
- c) Vendor privacy at JSON level: HTTP flow test and real-API smoke (no competitor offer id,
  price, count or name; no street/customer contact/preferred contact/phone).
- d) PDF: HTTP test and smoke assert text (NOT A TAX INVOICE, quoted total, no other vendor, no
  contact data, no commission, no VAT figures); ownership/assignment re-checked on every token
  request (other customer/vendor 404); API log checked in smoke (no street, token, PDF content).
- e) PA-22: permission + admin 2FA (setup-only session refused; seeded 2FA admin allowed); audit
  `QuotationAssigned` with actor and time; duplicate assignment answers 200 with the same detail and
  one recipient row; Converted/Cancelled/Expired and past-`ExpiresAt` requests refused 409.
- f) Accept authorization: only the owner accepts (vendor/other customer 404); accepted request
  PATCH 409 `QUOTATION_NOT_DRAFT`, submit 409, cancel 409.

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

## Step 4 — soak and flakiness (DONE)

- S9 database tests (17) in a loop of 105 iterations on disposable PostgreSQL: 105/105 runs passed,
  0 failures; per-run TRX and PostgreSQL log in temp; no test skipped/retried/wrapped; barriers, no sleeps.
- Full suite 5 times in a row: 451/451 each; run 5 with `DOTNET_PROCESSOR_COUNT=1`: 451/451 (2 m 19 s).

## Step 5 — handoff (DONE)

- `docs/handoff/phase-6-s9-implementation.md` rewritten in the 10-section format with: PDF library
  (none, hand-written PDF 1.4), dependency license report (nuspec-verified; MediatR 12.4.1 and
  FluentAssertions 6.12.2 Apache-2.0 pinned, AutoMapper absent, rest MIT/Apache/BSD/PostgreSQL),
  sweep table over all 125 routes, full mutation table (M1–M7 + N1–N4 + pre-fix N5/N6), CI
  exact-count values (baseline 104), PA-23/PA-24 restated with options/default/impact, COVERAGE
  (125/150 routes, 66/74 entities, remaining 40 registry rows grouped S10 8 / S11 14 / S12 10 /
  S13 8), verified state, NOT verified, divergences, S10 prompt, ≤5 blocking questions.
- README row 6.11 updated to COMPLETE (2026-12-17) with closure results.

## Commit log

| Commit | Scope | Build | Tests |
|---|---|---|---|
| (baseline) `b04341a` | S9 implementation committed | 0/0 | 447/447 |
| Closure 1 | DB clock for accept/expiry/assignment (`GetTransactionNowAsync` = PostgreSQL `now()` inside the transaction), PA-22 refuses expired request, cancel audit data as JSON (was failing on jsonb in PostgreSQL), new DB tests (slow-clock accept, fast-clock expiry, price integrity after accept, PA-22 idempotent/audit/expired), HTTP tests (accepted request edit/submit/cancel 409, PDF content, contact privacy, PA-22 expired + duplicate + audit), baseline 100 → 103 | 0/0 | 450/450 (103 database) |
| Closure 2 | make Proof4 slow-clock test deterministic (sequential accept then sweep), mutation proofs N1–N4 all detected and restored | 0/0 | S9 database 16/16 |
| Closure 3 | real-API smoke found a defect: an offer line without `productVariantId` did not inherit the request item's variant (service line, no stock reserved). Failing DB test first, then `QuotationOfferRules.CreateItemsAsync` inherits the variant; baseline 103 → 104. Real-API smoke then passed (all checks green, see handoff §smoke). | 0/0 | S9 23/23 (17 database), smoke PASS |

| Closure 4 | docs: closure handoff (10 sections), README 6.11 update, progress log | 0/0 | 451/451 five runs; soak 105/105 |
