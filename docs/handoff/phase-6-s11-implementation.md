# Phase 6.15 — S11 After-sales, reviews & support (HARDENED — hardening part 4 done, claim gate remains)

## 1. Phase identity and status

- Phase: S11 — after-sales (returns, warranties), reviews, support tickets and conversations; plus
  the cross-cutting hardening work: COD fulfilment, persistence audit, wall-clock determinism.
- Branch: `backend-implementation` (local only; not pushed, not merged, no history rewrite).
- Status: **HARDENED, not COMPLETE.** Part 4 closed the persistence audit gate (A), proved the real
  onboarding end to end (B), proved COD end to end (C), removed the wall-clock dependence (D) and
  did NOT complete the soak (E) — see `phase-6-s11-hardening4-progress.md` for the full log. It stays
  HARDENED because: the soak (E) is not proven, 66 of 98 mutating routes still have no
  real-PostgreSQL read-back test (frozen gap list), and the launch blockers in section 5 are open.
- Do NOT start S12 until section 9's first gate is green.

## 2. Objective and acceptance criteria

S11 delivers the after-sales and support slice (returns, warranties, reviews, support tickets,
conversations/messages) on the existing modular monolith, and hardens it to the repository rules:
RLS on every new table, one frozen migration, HTTP tests on a real PostgreSQL host, a route
authorization sweep, mutation proofs, a real-API smoke, a 100-run soak, and mechanical coverage of
the REST contract.

Part 4 acceptance criteria (all proven — see section 6):
A. Every state-changing route of the seven audit groups has a real-PostgreSQL read-back test; a
   meta-test fails when a served mutating route has no registry row or its named test is missing.
B. One complete onboarding (vendor register → approve → product → offer → review → Published →
   customer checkout; plus rejection and resubmission) through the real API with no SQL seeding of
   business state beyond file asset rows.
C. COD end to end: checkout, Processing, Shipped, Delivered, payment Paid in the same transaction,
   one ledger row, one invoice, stock committed, parent order Delivered, return opened.
D. No test depends on the real wall clock for a window; no retry, skip or sleep added.
E. (NOT PROVEN) Soak on the final code: S11 database tests 100 times, full suite 5 times, once with
   `DOTNET_PROCESSOR_COUNT=1`.

## 3. Deliverables produced

- Migration `20261219093949_AfterSalesAndSupport` (frozen; no S11 schema change in part 4).
- 14 slice routes → 160 routes total, 78 tables, 15 migrations, 0 tables without RLS.
- Tests: full suite **589 (174 database + 415 non-database)**; `database-test-baseline.txt` 174.
- Part 4 tests: `S11/Database/OnboardingPersistenceTests.cs` (9), `ProductRevisionTests.cs` (2),
  `CodOrderTests.cs` (2), `S11/PersistenceReadbackMetaTests.cs` + `PersistenceReadbackRegistry.cs`,
  `S1/AuthenticationFlowTests` session-clock test, `S1/RateLimitingTests` bucket-window guard.
- Docs: this file, `phase-6-s11-hardening4-progress.md`, `s11-persistence-audit.md` (route table),
  `s11-mutation-proofs.md` (M1–M30), `s11-real-api-smoke.md` (51-check onboarding smoke),
  `s11-route-authorization-sweep.md` (160 routes).
- Code fixes in part 4: COD `PendingPayment → Processing` allowed for COD only; session handler uses
  the injected `IClock`; test rate-limit buckets hold a one-day window; rejected draft resubmission
  and published-revision approval of vendor products.

## 4. Decisions and defaults applied

1. Close the persistence audit gate BEFORE S12; S11 HARDENED until every part-4 item passes.
   **CLOSED.**
2. Who decides returns stays **OPEN**: hybrid behind configuration is the recommended default; no
   behaviour change; money stays gated (`POLICY_TBD`, `FEATURE_DISABLED`).
3. The S11 migration is **FROZEN**; any schema change is a NEW migration. None was needed.
4. COD exception (documented divergence): `PendingPayment → Processing` is permitted only when the
   stored payment method is `Cod`; prepaid orders still need Paid first. See
   `docs/backend/01-status-machines.md` line 60 and the exception row beside it.
5. Vendor product review: a Draft (the vendor's workspace) is edited in place and the review
   snapshot equals the live row; a Published product's revision is a proposal applied on approval;
   approving an already Published product does not publish it again.

## 5. Open decisions and launch blockers (kept)

- Upload answers 503 (OD-25): blocks evidence attachments, company documents and product media in
  production.
- Review moderation and ticket assignment are missing (scheduled in S13).
- Return decisions are pending the owner; refunds are gated (`FEATURE_DISABLED`).
- Consultations have no admin or provider routes (S13).
- Vendor, provider and support notifications are not delivered (log adapter only).
- Offer PDF Arabic is not supported.
- Pinned packages receive no security patches.
- Rate limits are verified only locally (single process; forwarded headers behind a proxy not
  verified).
- Production migration apply is pending.
- The return window and warranty rules may be affected by consumer-protection law; the owner
  should consult a lawyer.
- No route or seed job creates the first Admin user (one `user_roles` row was seeded by SQL in the
  smoke); no vendor route creates the company draft (admin `POST /admin/companies` does).
- Decision 2 (who decides returns) remains open.

## 6. Verified repository state

Run on a fresh disposable local PostgreSQL 16.4 (all 15 migrations from zero; host checked in every
command as LOCAL):

- Build: `dotnet build SouqSmart.slnx -c Release` → 0 warnings, 0 errors.
- Full suite: **589/589** (174 database + 415 non-database) at commit `8a3c3b3` in a worktree; the
  final-code soak was started (S11 database loop reached run 3 with 3/3 green, no failure) and
  stopped: no failure was seen, but the 100-run loop and the 5+1 full suites were NOT completed,
  so E is NOT PROVEN. Each S11 database run takes about 30-40 s on this machine.
- `has-pending-model-changes`: clean.
- 15 migrations, 78 tables, 0 without RLS, 160 routes.
- Baseline 160 → 162 (COD) → 172 (onboarding 9 + registry meta-test 1) → 174 (revision tests 2).
- Part 4 mutation proofs: M29 (COD rule reverted → COD test FAIL), M30 (registry row removed →
  meta-test FAIL); both restored PASS.
- Onboarding smoke: **51/51 checks** (`SMOKE4 OK: 51 checks passed`) in one separate API process.
- Coverage (unchanged by part 4: no route added): **130/150** registry rows matched with parameter
  names normalised, 160 routes served, **69/74** spec entities mapped (5 remaining are S12).
- Each code commit was built and tested in a temporary git worktree: `aa70a61` 575/575, `ed3f98d`
  585/585, `717f9e7` 587/587, `8a3c3b3` (kept in `wt-8a3c3b3-result.log`).

### NOT verified / not run

- CI was **not run**; nothing in this part claims CI passed.
- Production or remote database was not touched.
- The soak run 4 failure of part 3 cannot be re-shown: its trx and logs were deleted in the part 3
  cleanup. The wall-clock causes it pointed to are fixed or held open (section D of the progress
  log).
- Upload of real bytes, return decision by the owner, refunds, review moderation, ticket
  assignment, proxy headers and a multi-instance deployment are not verified.

## 7. Constraints and guardrails for the next agent

- Never touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`.
- Never open, print or copy a `.env`; never print a connection string, host, project ref or
  password.
- Use only the disposable local PostgreSQL; check the effective host inside every DB command and
  stop on anything that is not `LOCAL`. Pass the connection string only in the process environment.
- No push, no merge, no history rewrite. Small commits; build each code commit in a temporary
  worktree; update `phase-6-s11-hardening*-progress.md` after each commit.
- A defect is reproduced with a failing test first, then fixed.
- Do not add retries, skips or longer sleeps to tests.
- A new mutating route MUST add a row to `S11/PersistenceReadbackRegistry.cs` with a real-PostgreSQL
  read-back test; the meta-test fails otherwise, and the frozen gap count must not grow silently.

## 8. Explicitly not done / divergences

- 66 mutating routes remain in the frozen gap list of the read-back registry (auth, account, cart,
  wishlist, quotations, installations, payments, files, consultations, admin status routes). The
  mutating table is in `s11-persistence-audit.md` (part 4 section); handler and entity columns per
  route are not filled mechanically.
- The mutating-route table records route, read-back test and status only; handler/store-loading
  columns were not produced mechanically.
- COD allows Processing while payment is Pending for COD orders only (divergence from the general
  rule, recorded in `01-status-machines.md`).
- A published product's pending revision skips the live-row hash equality because the live row
  intentionally differs until approval; the open-review lock replaces it.
- Test namespaces of the nine S11 database test classes were aligned to
  `SouqSmart.Tests.S11.Database` so the CI exact-count gate (which proves the category by
  `*.Database.*` class names) counts them. This was done after the 8a3c3b3 worktree run; the
  database filter then passed 174/174 on the final tree. CI was not run.
- OnboardingPersistenceTests brand requests now use a unique Arabic name per test (the duplicate
  check compares nameAr too, so two tests in one collection collided depending on order).
- S11 stays HARDENED (see section 1).

## 9. Next phase — first actions

1. **First gate of S12:** run `PersistenceReadbackMetaTests` (registry row for every mutating route,
   named test exists and is a Database test) and burn down the 66-route gap list with real read-back
   tests; then re-run the onboarding smoke and the COD end-to-end evidence.
2. Keep the launch blockers in section 5 open until the owner decides.
3. Do not change the frozen S11 migration.

### Ready-to-use S12 prompt (run only after the PERSISTENCE AUDIT gate is green)

> S12 is the next slice. Before any feature work: (1) run the persistence read-back meta-test
> (`S11/PersistenceReadbackMetaTests.cs`) and make the registry gap list shrink, never grow;
> (2) re-run the real onboarding smoke (onboarding with no SQL business seeding beyond file asset
> rows, admin 2FA by TOTP, rejection and resubmission) and the COD end-to-end evidence on a fresh
> disposable local PostgreSQL 16.4 built from zero migrations; (3) run the final gate twice and
> report raw tails. Never touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`;
> never print a `.env`, connection string, host, project ref or password; local database only
> (print LOCAL, stop on REMOTE); no push, merge or history rewrite; S11 migration frozen. Keep the
> launch blockers: upload 503 (OD-25), review moderation and ticket assignment (S13), return
> decisions pending the owner and refunds gated, consultations admin/provider routes (S13),
> vendor/provider/support notifications, offer PDF Arabic, pinned packages without patches, rate
> limits verified only locally, production apply pending, return window and warranty legal review,
> first Admin user and company draft creation gaps. Coverage to keep: 130/150 registry rows, 160
> routes, 69/74 entities, baseline 174 database tests.

## 10. Handoff acceptance checklist

- [x] Decisions 1–3 recorded (1 and 3 closed, 2 open).
- [x] A: read-back tests for the seven groups, 98-route mutating table, registry meta-test,
      mutation proofs M29/M30.
- [x] B: real onboarding 51/51 through the API, SQL rows listed, two product-review defects fixed
      test-first.
- [x] C: COD end to end + status-machine reference + cancel/never-delivered cases.
- [x] D: wall-clock audit; session clock defect fixed test-first; buckets held open in tests.
- [ ] E: soak — NOT completed (3 of 100 S11 runs green, no failure, loop stopped). Re-run
      `soak4.sh` on the final code before any COMPLETE claim.
- [x] Build 0/0; full suite twice; model clean; baseline 174; CI gate and workflow alignment
      explained.
- [x] Final gate raw tails in the progress log.
- [ ] S11 COMPLETE — not set: soak E not proven, 66 read-back route gaps and the open launch
      blockers remain.

### Blocking questions (<= 3, with recommended answers)

1. Should the 66 remaining mutating routes get real-PostgreSQL read-back tests before S12 feature
   work starts? **Recommended: yes, shrink the frozen gap list first, starting with auth/account
   and cart/checkout routes.**
2. Who creates the first Admin user and the vendor company draft in production? **Recommended:
   add a one-time CLI/seed job in S12; until then the gap stays documented.**
3. Consumers' return window and warranty rules: **Recommended: the owner consults a lawyer before
   the values are finalised.**
