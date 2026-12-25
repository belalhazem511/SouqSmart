# Phase 6.15 — S11 After-sales, reviews & support (HARDENED — hardening part 3 done, PERSISTENCE AUDIT gate remains)

## 1. Phase identity and status

- Phase: 6.15 — S11 After-sales, reviews & support, hardening part 3.
- Status: **HARDENED — NOT COMPLETE**. S12 not started.
- Branch: `backend-implementation` (not renamed). No push, no merge, no history rewrite in this pass.
- S11 commits: `cf4cd9a` (slice), `af5d023` (fingerprint), `ac9912e` (hardening part 1), `5529167`
  (docs part 1), `fa6e1d8` (hardening part 2), `62d0780` (docs part 2), `f28815e` (review lists to the
  contract), `fc7f615` (error-code map), `2c95408` (160-route authorization sweep), `8ff4228`
  (mutation proofs M14–M25), `9af5e67` (tracked write rows + persistence tests), `ae02e21` (cursor
  audit tests), plus the docs commit of this pass.
- Next phase: close the PERSISTENCE AUDIT gate in §8, then S12.

## 2. Objective and acceptance criteria

| Criterion | State |
|---|---|
| One migration with RLS on all 7 tables, 2 sequences | DONE: 15 migrations, 78 tables, 0 without RLS |
| 21 S11 routes (160 total served) | DONE; 160 operations in `/openapi/v1.json` |
| Return window, quantity cap (RACE-15/INV-60), single conditional transition | DONE; PostgreSQL + HTTP proofs |
| Return workflow PA-42…PA-46, DB clock, audit, money gated | DONE; acceptance → `403 POLICY_TBD`, no Refund row |
| Review eligibility, one per order item, author edit, aggregate | DONE; PostgreSQL + HTTP proofs |
| Public review lists to the contract (cursor + `summary`, no amendment) | **DONE** (`f28815e`): opaque cursor bound to target/filters/sort, summary over all Published rows, default 20, max 100 |
| Error-code → status map for every catalog code | **DONE** (`fc7f615`): 4-test meta-test, 10 codes added, `CONCURRENCY_CONFLICT` 409 → 412 |
| Authorization sweep table over all 160 routes | **DONE** (`2c95408`): `s11-route-authorization-sweep.md`, 9 proof gaps closed, 0 handler defects |
| Mutation proofs for every S11 protection | **DONE**: 28 proofs (M1–M28), all KILLED, `s11-mutation-proofs.md` |
| Persistence audit: every untracked write row | **PARTLY DONE**: 2 defects found and fixed with real-PostgreSQL tests; 7 route groups remain (gate, §8) |
| Cursor audit: colliding and microsecond-close keys | **DONE** (`ae02e21`): 4 real-PostgreSQL tests, M26 |
| Real-API smoke, separate process, redacted | **DONE**: `SMOKE OK: 42 checks passed` |
| Soak on the final code | **DONE**: S11 database tests 100/100 runs green; full suite 5 runs (3 green, 1 hit an OS pause, see §6) + single-CPU green + two final runs green |
| Mechanical coverage re-measured | DONE: **130 / 150** registry rows, 160 served, 30 outside the registry, 69/74 entities (§6) |
| Worktree build of every code commit | DONE: `9af5e67` 0/0 + 569/569; `ae02e21` 0/0 + 573/573 |

## 3. Deliverables produced

- `apps/api/src/Infrastructure/.../Stores/CatalogGovernanceStore.cs` — `FindProductRowAsync` and
  `FindVendorProductAsync` load the row tracked (both comments say why: the handlers mutate it and
  rely on `SaveChangesAsync`).
- `apps/api/src/Infrastructure/.../Stores/AfterSalesStore.cs` — no change in this pass; the cursor
  logic was fixed in `f28815e` and is now proven under identical and microsecond-close keys.
- `apps/api/tests/SouqSmart.Tests/S4/Database/ProductApprovalPersistenceTests.cs` — the defect found by
  the smoke, reproduced first (failing) and green after the fix.
- `apps/api/tests/SouqSmart.Tests/S11/Database/GovernancePersistenceTests.cs` — 5 real-PostgreSQL HTTP
  tests: approval persists the publication; reject leaves the product unchanged; a 409 drift writes
  nothing; a foreign review id writes nothing; a vendor draft edit persists.
- `apps/api/tests/SouqSmart.Tests/S11/Database/CursorPaginationTests.cs` — 4 real-PostgreSQL HTTP tests
  over one shared pager (identical timestamps, 1 µs apart, page sizes 1/2/3, insertion between pages,
  hidden row in the middle, catalog products sharing one `PublishedAt`).
- `apps/api/tests/SouqSmart.Tests/S11/S11ReviewListTests.cs`, `S11HttpTests.cs`,
  `Authorization/AuthorizationSweepGapTests.cs`, `S11/Database/AfterSalesConcurrencyTests.cs`,
  `ErrorCodeStatusMappingTests.cs` — from the earlier part-3 commits.
- `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt` — 141 → 147 → 150 → **160**.
- `docs/handoff/s11-route-authorization-sweep.md` — 160 rows (route, caller, ownership rule, proofs).
- `docs/handoff/s11-mutation-proofs.md` — one table, 28 proofs, all KILLED, with the exact disable step.
- `docs/handoff/s11-persistence-audit.md` — the two defects, the negative cases, the 52-method scan and
  the remaining PERSISTENCE AUDIT route list.
- `docs/handoff/s11-real-api-smoke.md` — redacted smoke log (42 checks), the BankTransfer path, the COD
  gap and the not-verified list.
- `docs/handoff/phase-6-s11-hardening3-progress.md` — the part-3 log, step by step.

## 4. Decisions and defaults applied

1. Finish the remaining hardening now; S11 stays HARDENED until every gate passes. **CLOSED.**
2. **Who decides returns stays OPEN** for the owner. Options: platform only (today), vendor for its own
   vendor order with admin escalation, or hybrid behind configuration. **Recommended default: hybrid
   behind configuration**, every decision audited, money still gated. No behaviour change now.
3. Public review lists follow the CONTRACT (cursor plus `summary`); no amendment recorded. **CLOSED.**
4. The S11 migration is FROZEN (it is on the remote branch). Any schema change needs a NEW migration.
   None was needed in this pass; none was made. **CLOSED.**
5. `POST /vendor/products/{productId}/offers` is **not** ownership-scoped: `Product` is a shared catalog
   row (INV-13), so any approved company may offer on a published product. Recorded in the sweep table.
6. Contract sort `helpful` for product reviews answers `400 INVALID_SORT`: the frozen `Review` table has
   no helpful counter. Recorded divergence.
7. A COD order cannot leave `PendingPayment` before delivery, so the smoke pays with BankTransfer. The
   COD pre-delivery gap is recorded as a divergence, not fixed (out of S11 scope).

## 5. Open decisions and launch blockers

Open for the owner: return decider (§4.2), OD-01, OD-02, OD-03, OD-04, OD-05, OD-25, OD-30, OD-44.

Launch blockers to keep: upload 503 (OD-25) blocks return evidence and support attachments; review
moderation and ticket assignment/close are missing (scheduled in S13); return decisions are pending the
owner and money stays gated (`POLICY_TBD`, `FEATURE_DISABLED`) so no return reaches its final state;
consultations have no admin or provider routes (S13); vendor, provider and support notifications are
incomplete; the offer PDF has no Arabic; pinned packages receive no security patches; rate limits were
verified only locally (forwarded headers behind a proxy are not validated); production apply is pending
(owner applies the S11 migration with the fingerprint check); return window and warranty rules may be
affected by consumer-protection law (the owner should consult a lawyer).

## 6. Verified repository state

All database commands printed `LOCAL` after an effective-host check. No `.env` was opened. No remote
database was contacted. No GitHub Actions run is claimed.

- Disposable local PostgreSQL 16.4: 15 migrations from zero, 78 tables, **0** without row level security.
- Build: **0 warnings / 0 errors**. Model: `No changes have been made to the model since the last migration.`
- Full suite on the disposable local PostgreSQL: **573/573** (413 non-database incl. 4 meta-tests +
  160 database tests). Verified in two temporary worktrees, one per code commit: `9af5e67` 569/569,
  `ae02e21` 573/573, each build 0/0.
- S11 database tests: **39** in the S11 namespace (`S11HttpTests`, `S11ReviewListTests`,
  `AfterSalesConcurrencyTests`, `GovernancePersistenceTests`, `CursorPaginationTests`), 39/39 green.
- Soak on the final code: S11 database tests (`FullyQualifiedName~SouqSmart.Tests.S11&Category=Database`, 39 tests) in a loop of **100 runs: 100/100 green**, per-run logs, failure capture armed. Full suite **5 times**: runs 1, 2, 3 green (**573/573**, 57 s, 54 s, 53 s); run 4 **failed 6 tests** — `Exceeding_the_limit_returns_429…` took **53 m 38 s** inside the process (the machine was suspended mid-test), so the sliding rate-limit window and the short-lived codes had expired and the S1 in-memory tests saw 401 instead of 429/200. This is an environment pause, not a product failure: the same code passed 100/100 S11 loops and every other run. The run right after it (single CPU, `DOTNET_PROCESSOR_COUNT=1`) was green **573/573**. After a restart the disposable cluster was rebuilt from zero (`initdb`, local only, host printed `LOCAL`) and the final gate passed twice: **573/573** (1 m 10 s and 2 m 42 s). No test was skipped, deleted or retried; no sleep was added.
- Mutation proofs: **28 killed, 0 survived** (`s11-mutation-proofs.md`), M26–M28 added in this pass.
- Coverage, measured mechanically from `/openapi/v1.json` (a Release API process on the disposable
  local database) against `docs/api/endpoint-registry.md`, parameters normalised to `{x}` and compared
  by method + path shape: **150 registry rows, 130 matched, 20 not served, 30 served operations outside
  the registry shape, 160 served operations in total**. The earlier 121/150 measurement compared
  parameter names exactly; the reproducible comparison (method + normalised path) gives 130. Spec
  entities mapped one by one: **69 / 74**; the remaining 5 are S12 (`Promotion`, `SubscriptionPlan`,
  `CompanySubscription`, `AdvertisingCampaign`, `ContentSection`). The table list did not change in this
  pass.
- `database-test-baseline.txt` **160**; the CI exact-count gate reads the file and is unchanged; CI was
  not run for this pass.
- `git status` clean except the untracked `Souq-Smart-S5-Continuation-Handoff.md`.

### NOT verified / not run

- The 7 PERSISTENCE AUDIT route groups in §8 have no real-PostgreSQL "response equals the stored row" test.
- Upload of real bytes (OD-25): media and evidence attachments were not exercised end to end.
- Money movement (gated) and the return decision itself: not testable while `POLICY_TBD`/`FEATURE_DISABLED`.
- GitHub Actions, a proxy deployment, multi-instance rate limits and the production database apply.

## 7. Constraints and guardrails for the next agent

- Do not touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`; never open a `.env`; never
  contact a remote database; keep `Souq-Smart-S5-Continuation-Handoff.md` untracked; no push, merge or
  history rewrite without the owner.
- Disposable local PostgreSQL only; check the effective host inside every database command and print
  only `LOCAL`/`REMOTE`; pass the local connection string explicitly in the process environment.
- The S11 migration is on the remote branch: do not edit it or the snapshot; a schema change needs a new
  migration with RLS on every table.
- Keep the database-clock decisions, row locks, RLS, config-driven windows, INV-60/61/63/64/65 and
  RACE-15. Money stays gated. Never create a `Refund` row from a return transition. Never hard-delete a
  review or a message.
- A store method that a handler mutates must return a **tracked** row; conditional-SQL paths (order
  cancel, stock) intentionally read untracked and must keep doing so. New S11 business codes must be in
  `GlobalExceptionHandlingMiddleware.StatusByCode`.

## 8. Explicitly not done / divergences

- **Status is HARDENED.** The remaining gate is the PERSISTENCE AUDIT list below; everything else in
  part 3 passed.
- PERSISTENCE AUDIT (first gate for S12, from `s11-persistence-audit.md`): real-PostgreSQL tests for
  `POST /admin/companies/{id}/approve|reject`; `POST /admin/brand-requests/{id}/approve|reject`;
  `POST /admin/category-requests/{id}/approve|reject`; `POST /vendor/products/import/preview` and
  `/import/{jobId}/confirm`; `POST /vendor/brand-requests` and `/vendor/category-requests`;
  `PATCH /vendor/products/{id}` with `submitForReview=true`; S1 admin 2FA setup/enable/challenge state;
  the notification row written by a product reject.
- COD has no pre-delivery "mark paid" path; the smoke used BankTransfer.
- Review moderation (hide/restore) and ticket assignment/close are S13.
- `helpful` sort is `400 INVALID_SORT` (no column).
- Return decisions are admin-only; the decider question is open.

## 9. Next phase — first actions

1. Add a real-PostgreSQL response-equals-row test for every PERSISTENCE AUDIT route in §8, failing first
   where a defect appears, and fix the store to return a tracked row on any write path.
2. Re-run the S4/S2 admin suites against that host (the in-memory host is what hid the two defects).
3. Only then start S12.

### Ready-to-use S12 prompt (run only after the PERSISTENCE AUDIT gate is green)

```text
Implement S12 (marketing, subscriptions and content) on branch `backend-implementation`.
Do NOT merge, push, or rewrite history. Branch from the S11 commit that closes the persistence gate.
Never touch apps/storefront, apps/admin, apps/company, packages/*. Never open or print any .env or any
host/connection string/password. Use only a disposable local PostgreSQL 16.4: check the effective host
inside every database command and print only LOCAL or REMOTE; stop on REMOTE. Pass the local connection
string explicitly in the process environment.

FIRST GATE (before any S12 code): close the S11 PERSISTENCE AUDIT in
docs/handoff/s11-persistence-audit.md — for each listed route add a real-PostgreSQL test (real
WebApplicationFactory, fresh DbContext read-back, not in-memory) proving the state change is stored, and
that a reject/cancel/failed approval leaves every row unchanged. Fix any store that returns an
untracked row to a handler that mutates it (failing test first). S11 stays HARDENED until this is green.

Baseline when the gate is green: 160 routes served, 15 migrations, 78 tables (0 without RLS), 573 tests
(413 non-database + 160 database), build 0 warnings / 0 errors, model clean, 28 mutation proofs.
Remaining spec entities for S12 (5): Promotion, SubscriptionPlan, CompanySubscription,
AdvertisingCampaign, ContentSection. Registry rows not served (20): 10 marketing/subscription routes plus
S13 admin oversight (8) and 2 vendor-offer shape differences.
Do not edit the S11 migration (it is on the remote branch); add a new migration with RLS on every table.
Pricing, commissions and subscription plans need owner approval; keep money movement gated.
```

## 10. Handoff acceptance checklist

- [x] Decisions 1–4 closed; the return decider OPEN with options and a recommended default.
- [x] Migration rule re-checked: frozen, no schema change, no migration edit.
- [x] Review lists to the contract; no amendment recorded.
- [x] Error-code meta-test; 10 codes added; `CONCURRENCY_CONFLICT` corrected to 412.
- [x] 160-route authorization sweep table with 9 proof gaps closed and 0 handler defects.
- [x] 28 mutation proofs, all KILLED, in one table.
- [x] Real-API smoke 42/42 in a separate process; the two defects it found fixed test-first.
- [x] Persistence audit: 2 defects fixed, 5 real-PostgreSQL tests, M27/M28; remaining routes listed.
- [x] Cursor audit: 4 real-PostgreSQL tests, M26; the smoke expectation corrected.
- [x] Coverage re-measured: 130/150 registry rows, 160 served, 69/74 entities.
- [x] Baseline 160; CI exact-count gate unchanged and not claimed as run.
- [x] Build 0/0, model clean, `git status` clean except the untracked S5 handoff; worktrees removed.
- [x] Soak: S11 database loop 100/100, full suite 5 runs (run 4 explained as an OS pause, not a defect), single-CPU green, final gate 573/573 twice.

### Blocking questions (≤ 3, with recommended answers)

1. Close the PERSISTENCE AUDIT gate before S12? **Recommended: yes** — the two defects it found were
   live in PostgreSQL, and the S2/S4 in-memory tests cannot catch them.
2. Who decides returns? **Recommended: hybrid behind configuration** (vendor decides its own vendor
   order, admin escalation), money still gated.
3. Confirm that S11 stays HARDENED (not COMPLETE) until §8's gate is green. **Recommended: yes.**
