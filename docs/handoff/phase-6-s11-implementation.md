# Phase 6.18 — S11 After-sales, reviews & support (hardening part 6 — time-boundary and atomicity audit)

## 1. Phase identity and status

- Phase: S11 — after-sales (returns, warranties), reviews, support tickets and conversations, plus
  the cross-cutting hardening: persistence read-back audit, real-PostgreSQL HTTP tests, mutation
  proofs, soak and coverage.
- Branch: `backend-implementation` (local; `origin/backend-implementation` is at `76f2e6f`; the
  part 6 commits are NOT pushed, not merged, no history rewrite; the owner pushes and opens the
  draft pull request).
- Base of part 6: `3eb7478` (part 5 end). Final code of part 6: **`24c85ef`** (full hash
  `24c85efd8ea354aece10f00fd4adce9cd24f48ff`). Part 6 commits: `00ef159` (TOTP replay guard as ONE
  conditional UPDATE, M40–M42), `8c8af13` (time-boundary audit tests and fixes, M43–M45), `fef4cfb`
  (failed-attempt counter never overwrites a consumed token, M46), `e0326b0` (2FA challenge
  consume as ONE conditional UPDATE + exact window boundaries, M47/M48), `24c85ef` (a valid-code
  replay is not a failed attempt, M49), then docs commits `a15f45f`, `cc5aae8`, `3697ece` and the
  final docs commit that carries this file. Full log: `phase-6-s11-hardening6-progress.md`.
- Status: **S11 COMPLETE (owner decision 4) for the final code `24c85ef`.** Steps 1–4 of part 6
  are green on that commit: the skipped Step 1 checks were run, the full re-soak ran on the final
  code (100/100 `db` runs, 5/5 full-suite runs, 1/1 single-CPU run, 100/100 boundary runs), and the
  final gate ran twice (build 0 warnings / 0 errors; full suite 639/639; `Category=Database`
  220/220 = `database-test-baseline.txt`; `has-pending-model-changes` clean). Five defects were
  found and fixed test-first in part 6. The 37 non-money read-back gaps are unchanged and stay the
  **pre-launch gate "persistence audit PART 6"**; they do not block S12 (owner decision 2).
- Next phase: S12 (the first-Admin bootstrap tool is built separately; see `docs/handoff/admin-bootstrap-progress.md` and section 9).

## 2. Objective and acceptance criteria

S11 delivers the after-sales and support slice on the modular monolith and hardens it to the
repository rules: RLS on every new table, one frozen migration, HTTP tests on a real PostgreSQL
host, a route authorization sweep, mutation proofs for every protection, a real-API smoke, a
100-run soak, and mechanical coverage of the REST contract.

Part 5 acceptance criteria (owner decisions of the part 5 prompt):

- **A** — the gap baseline is truly frozen (`PersistenceReadbackFrozenGaps.cs`, one exact key set,
  `Maximum` that never grows) with a mutation proof. **PROVEN** (part 5 session 1, `f820593`, M31).
- **B** — close the read-back gaps in the order (a) auth/account, (b) money, (c) rest.
  - (a) auth + account, 16 routes: **PROVEN** (`bbb7063`, `21751ab`, M34/M35).
  - (b) money, 13 routes: **PROVEN** (`acdd1ab`, 11 new tests, defect + M36, M37, M38).
  - (c) rest, 37 routes: **MOVED** by owner decision 2 to the pre-launch gate "persistence audit
    PART 6". They stay in the frozen baseline (50 -> 37 after (a)+(b)); every later slice closes
    the routes in the area it touches.
- **C** — CI gate robust by `Category=Database` trait without namespace names. **PROVEN**
  (`f820593`: exact equality of total/executed/failed against `database-test-baseline.txt` +
  `DatabaseTestInventoryTests`, M32). CI was NOT run; the owner checks GitHub Actions.
- **D** — COD failure paths. **PROVEN** (`f820593`: 2 COD tests, `Enum.TryParse` defect fixed
  test-first, M33).
- **E** — soak on the final code: S11 database tests x100 with per-run progress, full suite x5,
  full suite once with `DOTNET_PROCESSOR_COUNT=1`, then the final gate twice. **PROVEN** on
  `f36ad66` (100/100, 5/5, 1/1; gate 617/617 and 201/201 twice). The first attempt on `acdd1ab`
  failed at run 32 and found the TOTP replay defect fixed in `f36ad66`.

## 3. Deliverables produced

- Migration `20261219093949_AfterSalesAndSupport` (frozen; no schema change in parts 4–6, no new
  migration).
- 160 routes, 78 tables, 15 migrations (31 files in `Persistence/Migrations` = 15 pairs +
  snapshot), 0 tables without RLS.
- Tests on the final code `24c85ef`: full suite **639 (220 database + 419 non-database)**;
  `database-test-baseline.txt` **220**.
- Part 6 code and tests: atomic single-use consume (`TryConsumeVerificationTokenAsync`,
  `TryConsumeTwoFactorStepAsync`, `RegisterFailedTokenAttemptAsync`) in
  `IIdentityStore`/`IdentityStore`; handlers `VerifyTwoFactor.cs`, `RecoverTwoFactor.cs`,
  `VerifyEmail.cs`, `ResetPassword.cs`, `TwoFactorEnrollment.cs`; `CompanyStore` badge visibility on
  the injected clock; new test files `S11/Database/TwoFactorAtomicityTests.cs` (8),
  `S11/Database/TimeBoundaryAuditTests.cs` (10), `S11/WebhookToleranceBoundaryTests.cs` (3),
  `S11/Database/WindowBoundaryTests.cs` (1).
- Soak tool `tools/soak/soak-s11.sh` with phases `db`, `full`, `single`, `boundary`.
- Read-back registry and guards:
  - `apps/api/tests/SouqSmart.Tests/S11/PersistenceReadbackRegistry.cs` — 98 served mutating
    routes; 61 covered, 37 gaps.
  - `apps/api/tests/SouqSmart.Tests/S11/PersistenceReadbackFrozenGaps.cs` — 37 exact keys,
    `Maximum = 37`.
  - `apps/api/tests/SouqSmart.Tests/S11/PersistenceReadbackMetaTests.cs` — guards (a)–(e).
  - `apps/api/tests/SouqSmart.Tests/S11/DatabaseTestInventoryTests.cs` — trait count equals the
    baseline file.
- Part 5 read-back tests (real PostgreSQL, real `WebApplicationFactory` host, fresh `DbContext`):
  - `S11/Database/AccountPersistenceTests.cs` (4 tests, 6 routes)
  - `S11/Database/AuthPersistenceTests.cs` (10 tests, 10 routes)
  - `S11/Database/MoneyPersistenceTests.cs` (11 tests, 13 routes)
  - `S11/Database/CodOrderTests.cs` (4 tests, COD + vendor-order failure paths)
- Fixed code: `Features/Orders/VendorOrders.cs` (`Enum.TryParse` + numeric-string rejection for
  the vendor order status), `Features/Finance/Payments.cs` (retry method validation and
  `Enum.TryParse`, numeric-string rejection), `Common/Abstractions/ITotpService.cs` +
  `Infrastructure/Security/TotpService.cs` (`TryVerify` reports the matched step) and
  `Features/Authentication/VerifyTwoFactor.cs` + `TwoFactorEnrollment.cs` (consume the matched
  step, not the clock step).
- Soak: `tools/soak/soak-s11.sh` (phases `db`, `full`, `single`; host check LOCAL/stop on
  REMOTE; per-run progress line appended after every run; trx + log per run; stops on failure
  without retry; resumes at the next run number).
- Docs: this file, `phase-6-s11-hardening5-progress.md` (full part 5 log), `s11-persistence-audit.md`
  (98-row table, PART 6 pre-launch gate), `s11-mutation-proofs.md` (M1–M39),
  `s11-route-authorization-sweep.md` (160 routes), `s11-real-api-smoke.md` (51-check onboarding
  smoke from part 4), `README.md` row 6.17.

## 4. Decisions and defaults applied

1. Soak BEFORE S12, on the final code, repeat the final gate before any COMPLETE claim. **CLOSED.**
2. *(replaces "close all 66 before S12")* The 13 money routes get read-back tests NOW; the 37
   non-money gaps do NOT block S12, stay in the frozen baseline (may only shrink) and become the
   pre-launch gate "persistence audit PART 6"; every later slice closes the routes in its area.
   **CLOSED.**
3. *(replaces "close all 66 before S12")* S11 is COMPLETE when A, C, D, E and the 13 money routes
   are proven; the 37 are a pre-launch blocker, not a reason to keep HARDENED. **CLOSED.**
4. First-Admin bootstrap tool: own small task right after S11 / FIRST task of the S12 prompt (see
   section 9): one-time CLI or dev tool, not referenced by the API project, excluded from publish
   output, refuses a non-local database unless `SOUQ_ALLOW_REMOTE_MIGRATE=yes` is set in that
   shell, email and initial password from the process environment or a hidden prompt (never
   command-line arguments, never logged or written to a file), idempotent, audit entry, creates the
   Admin role account and forces 2FA enrolment before any admin permission works. **CLOSED.**
5. Who decides returns stays **OPEN** (hybrid behind configuration recommended; no behaviour change;
   money stays gated `POLICY_TBD` / `FEATURE_DISABLED`). The S11 migration is **FROZEN** (new
   migration only). **OPEN / CLOSED.**
6. Gap rule: to cover a route, point the registry row at its test AND delete the key from
   `PersistenceReadbackFrozenGaps.cs` in the same commit; the meta-test fails otherwise.
7. Negative rule: an error status may be one of several legitimate codes (for example 400 or 409 on
   a loser) unless the contract names exactly one; no retries, skips or longer sleeps in tests.

## 5. Open decisions and launch blockers (to keep in S12)

- Upload answers 503 (OD-25): blocks evidence attachments, documents and product media.
- No payment provider (OD-03): only COD and bank transfer exist; card/wallet refused.
- Notifications are a log adapter only; nothing is delivered.
- Review moderation and ticket assignment are missing (S13).
- Return decisions are pending the owner; refunds are gated.
- Consultations have no admin or provider routes (S13).
- Offer PDF Arabic is not supported.
- Pinned packages receive no security patches.
- Rate limits are verified only locally (single process; forwarded headers behind a proxy not
  verified).
- First Admin bootstrap: **tool built, not yet run against production** (`tools/Souq.AdminBootstrap`; operator sequence in `docs/database/production-apply-runbook.md` section 12 and `docs/handoff/admin-bootstrap-progress.md`).
- 37 persistence read-back gaps = pre-launch gate "persistence audit PART 6" (listed in
  `s11-persistence-audit.md`).
- Production migration apply is pending (`SOUQ_ALLOW_REMOTE_MIGRATE=yes` guard in place).
- The return window and warranty rules may be affected by consumer-protection law; the owner
  should consult a lawyer.
- Open owner decisions kept: OD-01, OD-02, OD-03 (S12 feature flags), OD-25 (storage), who decides
  returns.

## 6. Verified repository state

### Part 6 final verified state (final code `24c85ef`, full hash `24c85efd8ea354aece10f00fd4adce9cd24f48ff`)

Run on the disposable local PostgreSQL 16.4 only (host checked LOCAL in every DB command). Full
log: `phase-6-s11-hardening6-progress.md`. Commands actually run on `24c85ef` (HEAD was `3697ece`,
docs only; `git diff 24c85ef..HEAD` touches docs only):

- `dotnet build SouqSmart.slnx -c Release --nologo` from `apps/api` → **0 warnings, 0 errors**
  (both passes).
- `dotnet test tests/SouqSmart.Tests -c Release --no-build --nologo` → **639/639** (twice per
  pass).
- `dotnet test tests/SouqSmart.Tests -c Release --no-build --nologo --filter "Category=Database"`
  → **220/220** = `database-test-baseline.txt` (220) (both passes).
- `dotnet ef migrations has-pending-model-changes --project src/Infrastructure/SouqSmart.Infrastructure
  --startup-project src/Presentation/SouqSmart.API` with local `DIRECT_URL` → *"No changes have
  been made to the model since the last migration."* (both passes).
- Step 4 soak on `24c85ef`: `db` **100/100** runs (99 tests each), `full` **5/5** runs (639 each),
  `single` **1/1** run (`DOTNET_PROCESSOR_COUNT=1`, 639), `boundary` **100/100** runs (18 tests
  each). No retry, no skip.
- Mutation proofs M1–M49, **44 KILLED**, 0 survived (`s11-mutation-proofs.md`).
- `git status`: clean except the untracked `Souq-Smart-S5-Continuation-Handoff.md`.
- Not pushed, not merged. CI not run (the owner checks GitHub Actions).

### Part 5 verified state (on `f36ad66`, kept for reference)

Run on the disposable local PostgreSQL 16.4 only (host checked LOCAL in every DB command; a fresh
database is created and dropped per real-PostgreSQL test host). Commands actually run:

- `dotnet build SouqSmart.slnx -c Release` → **0 warnings, 0 errors**.
- Full suite `dotnet test tests/SouqSmart.Tests -c Release --no-build` → **617/617** (201 database
  + 416 non-database) on `f36ad66` and in a temporary worktree at `f36ad66` (build 0/0, full
  suite). Earlier in part 5: 616/616 on `acdd1ab`.
- `--filter "Category=Database"` → **201/201** (equals `database-test-baseline.txt`).
- Part 5 mutation proofs M31–M39 KILLED (see `s11-mutation-proofs.md`). Soak run 32 found a real
  TOTP replay defect (clock step vs matched code step) — fixed test-first in `f36ad66`, M39.
- Coverage re-measured mechanically on the final code from `/openapi/v1.json` of the built API
  started on a disposable local database and `docs/api/endpoint-registry.md`: **130/150** registry
  rows matched (parameters normalised `:id`, `{id}`, `{id:guid}` → `{}`; `/api/v1` prefix
  stripped), **160** routes served, **30** served routes outside the registry shape (proposed
  additions and accepted renames), **20** registry rows not served (2 S5 vendor-offer shape
  divergence, 10 S12, 8 S13). **Spec entities 69/74** and **15 migrations / 78 tables** unchanged
  from part 4 (`git diff 3a1c0d5..acdd1ab` touches no file under `Domain/Entities` or
  `Persistence/Migrations`).
- Soak on `f36ad66` with `tools/soak/soak-s11.sh` (one progress line per run, no retry, no
  skip): **phase `db` 100/100 runs** (`exit=0 total=80 passed=80 failed=0` each, 12:11Z-13:36Z),
  **phase `full` 5/5 runs** (617/617 each), **phase `single` 1/1 run** with
  `DOTNET_PROCESSOR_COUNT=1` (617/617). Recorded run by run in
  `phase-6-s11-hardening5-progress.md` (section E).
- Final gate, twice, after the soak: build 0 warnings / 0 errors; full suite **617/617** and
  `Category=Database` **201/201** both times.
- `has-pending-model-changes`: clean in parts 4–5 (no entity or migration change in part 5).

### NOT verified / not run

- CI was **not run**; nothing claims CI passed. The GitHub Actions workflow keeps the
  `Category=Database` exact-count gate and the inventory test covers it locally.
- Production or any remote database was not touched.
- Upload of real bytes (503), payments through a real provider, notification delivery, review
  moderation, ticket assignment, return decision by the owner, refunds, a multi-instance
  deployment and proxy forwarded headers are not verified.
- The 37 remaining read-back routes have no real-PostgreSQL read-back test yet (PART 6).
- The first-Admin tool has **not been run against production**; it was verified locally only (real-API smoke in `docs/handoff/admin-bootstrap-progress.md`).

## 7. Constraints and guardrails for the next agent

- Never touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`.
- Never open, print or copy a `.env`; never print a connection string, host, project ref or
  password. Pass the local connection string only in the process environment.
- Use only the disposable local PostgreSQL; check the effective host inside every DB command and
  print only LOCAL / REMOTE; stop on REMOTE.
- No push, no merge, no history rewrite unless the owner asks. Small logical commits; build each
  code commit in a temporary git worktree (0 warnings / 0 errors and the tests at that commit);
  update `phase-6-s11-hardening5-progress.md` after each commit.
- A defect is reproduced with a failing test first, then fixed, then a mutation proof is added.
- No retries, skips or longer sleeps in tests; assert invariants, not which of several legitimate
  error codes a loser gets.
- Every new mutating route MUST add a row to `S11/PersistenceReadbackRegistry.cs` with a
  real-PostgreSQL read-back test in the same commit; the meta-test fails otherwise and the frozen
  gap count never grows. Any slice that touches an area with a PART 6 gap closes that gap.
- The S11 migration is FROZEN; any schema change is a NEW migration with RLS in the same migration.

## 8. Explicitly not done / divergences

- 37 mutating routes remain in the frozen gap baseline: the pre-launch gate "persistence audit
  PART 6". Exact list in `s11-persistence-audit.md` and `PersistenceReadbackFrozenGaps.cs`
  (wishlist 2, vendor profile/application/documents/offers/products 9, vendor inventory/quotation
  offers 3, quotations 6, installations 7, admin companies/quotations 3, consultations 1, files 2,
  catalog convenience 4).
- S5 vendor offers shape divergence from the registry: `POST /vendor/offers` is served as
  `POST /vendor/products/{productId}/offers` and `DELETE /vendor/offers/{id}` as
  `POST /vendor/offers/{offerId}/archive` (counted as 2 unmatched registry rows).
- S12 (10 routes) and S13 (8 routes) registry rows are not served yet by design.
- COD allows `PendingPayment -> Processing` while payment is Pending for COD orders only (recorded
  divergence in `docs/backend/01-status-machines.md`).
- `VendorOrderStatus` has no delivery-failed or refused state; a failed delivery cannot be
  expressed through the API (recorded gap, asserted by the COD test).
- The mutating-route table records route, read-back test and status only; handler and entity
  columns per route are not produced mechanically.
- Successful part 5 tests assert the stored rows, the idempotency records and the ledger, but do
  not verify PDF generation (no invoice PDF in S8) or real provider behaviour.
- `tools/soak/soak-s11.sh` lives in the repository as tooling; it is not part of the build or
  publish output.

## 9. Next phase — first actions (S12)

**Update (2026-12-31):** the first-Admin bootstrap tool (item 1) is built and proven locally in
its own task; see `docs/handoff/admin-bootstrap-progress.md`. Use the **second S12 prompt** and the
**S13 prompt** in that file (the first task of the original prompt below is already done).

1. **FIRST task (owner decision 4): first-Admin bootstrap tool** — its own small commit before any
   S12 feature: one-time CLI or dev tool in a separate project/folder, NOT referenced by the API
   project and excluded from publish output; refuses a non-local database unless
   `SOUQ_ALLOW_REMOTE_MIGRATE=yes` is set in that shell; takes email and initial password from the
   process environment or a hidden prompt (never command-line arguments, never logged or written
   to a file); idempotent; writes an audit entry; creates the account with the Admin role and
   forces 2FA enrolment before any admin permission works. Prove it with tests on local PostgreSQL
   (refusal of remote host, idempotent second run, weak password refused, 2FA enforced) and a
   mutation proof for the remote-host guard.
2. **S12 feature slice** per `docs/backend/04-implementation-slices.md` section S12: 5 entities
   (`Promotion`, `AdvertisingCampaign`, `SubscriptionPlan`, `CompanySubscription`,
   `ContentSection`), 10 routes (`GET /promotions`, `GET /subscription-plans`,
   `GET /vendor/promotions`, `POST /vendor/promotions`, `PATCH /vendor/promotions/:id`,
   `GET /vendor/subscription`, `POST /vendor/subscription`, `GET /vendor/campaigns`,
   `POST /vendor/campaigns`, `PATCH /vendor/campaigns/:id`), one migration
   `MarketingSubscriptionsAndContent` with RLS in the same migration. Every feature is OFF at
   launch: each gated route answers `403 FEATURE_DISABLED` when its flag
   (`subscriptions.enabled` OD-01, `campaigns.enabled` OD-02/OD-03, `promotions.paid_placements`)
   is off, and `403 POLICY_TBD` where the policy is not decided; never invent a price or a rate.
3. Carry the standards used so far: database-clock decisions (no real wall clock for a window);
   single-use secrets and expiry guards consumed by ONE conditional UPDATE in the database
   (never read-then-write), proven with 20 parallel HTTP calls and a start gate; time-boundary
   tests at expiry -1 tick, exact and +1 tick (see
   `docs/handoff/phase-6-s11-hardening6-progress.md` step 3); HTTP tests on real PostgreSQL for
   every route; a read-back test for every mutating route
   registered in `PersistenceReadbackRegistry.cs` BEFORE the route ships (and close the PART 6
   gaps in the S12 area touched by the slice, moving the 37-key frozen baseline down, never up);
   authorization sweep over all routes; mutation proofs for every protection; real-API smoke;
   soak on the final commit; mechanical coverage re-measure from `/openapi/v1.json` and
   `docs/api/endpoint-registry.md`.
4. Keep the launch blockers of section 5 open; record new decisions; update
   `phase-6-s11-hardening5-progress.md` (or the new S12 progress file) after every commit.
5. Do not change the frozen S11 migration; do not claim CI passed.

### Ready-to-use S12 prompt

> Continue the SouqSmart backend on branch `backend-implementation`. Do NOT touch
> `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`. Never open, print or copy a
> `.env`; never print a connection string, host, project ref or password. Use only the disposable
> local PostgreSQL: in every DB command check the effective host from the process environment and
> print only LOCAL or REMOTE, and stop on REMOTE; pass the connection string only in the process
> environment. No push, no merge, no history rewrite. Never claim CI passed. Small commits; build
> every code commit in a temporary worktree (0 warnings / 0 errors + tests); update the progress
> handoff after every commit; stop at a commit boundary if the usage limit is close.
>
> **FIRST task (its own small commit), the first-Admin bootstrap tool:** a one-time CLI or dev
> tool, not referenced by the API project and excluded from publish output; refuses a non-local
> database unless `SOUQ_ALLOW_REMOTE_MIGRATE=yes` is set in that shell; email and initial password
> come from the process environment or a hidden prompt (never command-line arguments, never
> logged or written to a file); idempotent; writes an audit entry; creates the account with the
> Admin role and forces 2FA enrolment before any admin permission works. Tests on local
> PostgreSQL for each rule (remote refused, idempotent rerun, weak password refused, 2FA enforced)
> plus a mutation proof for the remote-host guard. Record the result and remove the gap from the
> launch blockers.
>
> **Then S12 per `docs/backend/04-implementation-slices.md` section S12:** 5 entities
> (`Promotion`, `AdvertisingCampaign`, `SubscriptionPlan`, `CompanySubscription`,
> `ContentSection`), 10 routes (`GET /promotions`, `GET /subscription-plans`,
> `GET /vendor/promotions`, `POST /vendor/promotions`, `PATCH /vendor/promotions/:id`,
> `GET /vendor/subscription`, `POST /vendor/subscription`, `GET /vendor/campaigns`,
> `POST /vendor/campaigns`, `PATCH /vendor/campaigns/:id`), ONE migration
> `MarketingSubscriptionsAndContent` with RLS on every new table in the same migration. Every
> feature is OFF at launch: each gated route answers `403 FEATURE_DISABLED` when its flag
> (`subscriptions.enabled` OD-01, `campaigns.enabled` OD-02/OD-03, `promotions.paid_placements`)
> is off and `403 POLICY_TBD` where the policy is undecided; never invent a price or a rate. A
> vendor promotion is `Draft`/`PendingApproval`, never auto-active; ending a promotion changes no
> placed order snapshot.
>
> **Standards you must carry:** database-clock decisions (no real wall clock for a window);
> single-use secrets and expiry guards consumed by ONE conditional UPDATE in the database (never
> read-then-write), proven with 20 parallel HTTP calls and a start gate; time-boundary tests at
> expiry -1 tick, exact and +1 tick; HTTP tests on the real-PostgreSQL `WebApplicationFactory` host for every route; a read-back
> test for every mutating route registered in `S11/PersistenceReadbackRegistry.cs` BEFORE the
> route ships (the meta-test fails on a missing row/test, and the frozen gap baseline may only
> shrink — close the PART 6 gaps in the area this slice touches); a 160+ route authorization
> sweep; mutation proofs for every protection (reintroduce the defect, show the named test FAIL,
> restore, show PASS); a real-API smoke in a separate process; soak on the final commit (S11 +
> S12 database tests x100 with per-run progress, full suite x5, once with
> `DOTNET_PROCESSOR_COUNT=1`); mechanical coverage re-measure from `/openapi/v1.json` and
> `docs/api/endpoint-registry.md`; baseline and CI exact-count gate updated deliberately and
> explained. Read first: `docs/handoff/README.md`, `docs/handoff/phase-6-s11-implementation.md`,
> `docs/handoff/phase-6-s11-hardening5-progress.md`, `docs/handoff/s11-persistence-audit.md`,
> `docs/backend/04-implementation-slices.md` (S12).
>
> **Launch blockers to keep:** upload 503 (OD-25) blocks evidence, documents and attachments; no
> payment provider; notifications are a log adapter only (nothing is delivered); review
> moderation and ticket assignment missing (S13); return decisions pending the owner and refunds
> gated; consultations without admin or provider routes (S13); offer PDF Arabic unsupported;
> pinned packages receive no security patches; rate limits verified only locally (forwarded
> headers behind a proxy not verified); 37 persistence read-back gaps (pre-launch gate
> "persistence audit PART 6"); production apply pending; return window and warranty rules may be
> affected by consumer-protection law (the owner should consult a lawyer). The S11 migration is
> FROZEN (new migration only).

## 10. Handoff acceptance checklist

- [x] Owner decisions 1–5 recorded (2 and 3 replaced; 5 open/closes as stated).
- [x] A: frozen gap baseline with `Maximum`, meta-test guards (a)–(e), mutation proof M31.
- [x] C: CI gate by trait, exact equality with `database-test-baseline.txt`, inventory test, M32.
- [x] D: COD failure paths, `Enum.TryParse` fix, M33.
- [x] B(a): 16 auth/account routes closed (`AccountPersistenceTests`, `AuthPersistenceTests`), M34/M35.
- [x] B(b): 13 money routes closed (`MoneyPersistenceTests` 11 tests), retry method defect fixed
      test-first, M36/M37/M38.
- [x] Registry 98 rows: 61 covered, 37 gaps; frozen baseline 66 -> 60 -> 50 -> 37; baseline
      174 -> 176 -> 180 -> 189 -> 200.
- [x] Coverage re-measured mechanically: 130/150 registry rows, 160 routes served, 69/74 entities.
- [x] E: soak (100 S11 database runs, full suite x5, single-CPU once) and final gate twice — all
      green on `f36ad66`; see the E section of `phase-6-s11-hardening5-progress.md` and section 6.
- [x] 10-section handoff rewritten; README row 6.17 added; audit doc lists the 37 PART 6 gaps.
- [x] S12 prompt written with the first-Admin bootstrap as the first task.
- [x] S11 COMPLETE — owner decision 3 is met (A, C, D, E and the 13 money routes proven; 37
      non-money gaps are the pre-launch gate "persistence audit PART 6").
- [x] Part 6 (owner decision 4): S11 COMPLETE for the final code `24c85ef` — Step 1 skipped checks
      run, Step 2/3 defects fixed test-first with M40–M49, Step 4 soak on `24c85ef` (db 100/100,
      full 5/5, single 1/1, boundary 100/100), final gate twice (build 0/0, 639/639, 220/220,
      model clean), README row 6.18 COMPLETE, PR body in
      `docs/handoff/pr-body-backend-implementation.md`.

### Blocking questions (<= 3, with recommended answers applied if the owner does not reply)

1. Who decides returns (open decision 5): **Recommended: keep the hybrid-behind-configuration
   default; no behaviour change until the owner names the decider; money stays gated.**
2. When do the 37 PART 6 read-back gaps close: **Recommended: as a pre-launch gate, closing the
   routes of every area a later slice touches and the full list before launch; they do not block
   S12.**
3. First-Admin tool form: **Recommended: a separate one-time CLI project excluded from publish,
   run manually by the owner against the local database, with the remote-host guard above.**
