# Backend implementation, slices S1 to S11 (draft pull request)

This branch (`backend-implementation`) carries the backend of SouqSmart slice by slice, on the
modular monolith in `apps/api`. Front-end apps are not part of this branch's changes.

Please open this as a **draft** pull request into `main` and review it slice by slice. Do not
squash-merge: the commit history is part of the evidence (each fix names the defect it closes).

## What the branch contains

| Slice | Scope | Commit range (inclusive) |
|---|---|---|
| S1 | Gateway, identity, accounts, sessions, 2FA, rate limits | `49dbdc9..fdd4a14` |
| S2 | Companies, membership, vendor onboarding | `f317e03..ee1827a` |
| S3 | Catalog core and public browse | `bdcc100..81bf81a` |
| S4 | Catalog governance (vendor/admin review, import) | `5c9348d..5286ce3` |
| S5 | Offers, inventory, reservations | `d07440f..88a33e3` |
| S6 | Cart, guest merge, wishlist, coupons | `4b7b2f2..2c2b955` |
| S7 | Orders, checkout, idempotency | `34f0374..979a049` |
| S8 | Payments, ledger, settlements, invoices, webhooks | `42e196f..2985a74` |
| S9 | Quotations, offers, accept, PDF, expiry | `d3e658e..cc6dbdd` |
| S10 | Installations and consultations | `f229965..0cb1081` |
| S11 | After-sales, reviews, support, and the hardening parts 1–6 | `cf4cd9a..24c85ef` |
| Bootstrap | First-Admin operator tool (no route, no migration) | `1098f81..c4fc180` (code/tests; docs in `admin-bootstrap-progress.md`) |

Final state: 160 routes, 78 tables, 15 migrations (31 files in `Persistence/Migrations` = 15 pairs
plus the model snapshot), RLS on every table.

## How to review it slice by slice

1. `docs/handoff/README.md` (rows 6.1 to 6.18) is the index: one row per phase and slice, with the
   progress file and the handoff file for each.
2. For each slice, read `docs/handoff/phase-6-sN-implementation.md` (objective, decisions,
   verification, divergences), then the matching `phase-6-sN-progress.md`, then the commit range
   above (`git log --oneline <first>..<last>`).
3. Cross-cutting evidence:
   - `docs/handoff/s11-mutation-proofs.md` — 44 protections disabled on purpose, each with the
     named test that failed and the restore that made it pass (M1–M49).
   - `docs/handoff/s11-route-authorization-sweep.md` — 160 routes swept for authorization.
   - `docs/handoff/s11-persistence-audit.md` — the read-back audit; 37 mutating routes still have
     no real-PostgreSQL read-back test (pre-launch gate, below).
   - `docs/handoff/s11-real-api-smoke.md` — the real-API onboarding smoke.
   - `docs/handoff/phase-6-s11-hardening6-progress.md` — the part 6 time-boundary and atomicity
     audit, the defects it found and the final soak.
   - `docs/handoff/admin-bootstrap-progress.md` — the first-Admin bootstrap tool: design, code/tests,
     mutation proofs M50–M55, the real-API smoke and the S12/S13 prompts.

## Test and soak evidence (commit hashes)

| Evidence | Commit | Result |
|---|---|---|
| Full suite, `Category=Database` = `database-test-baseline.txt` | `f36ad66` (part 5 final) | 617/617, database 201/201; soak 100/100 database runs, full suite 5/5, single-CPU 1/1; final gate twice |
| Boundary and TOTP atomicity loop, 14 tests per run | `fef4cfb` | 100/100 runs green |
| Time-boundary audit and TOTP atomicity fixes | `00ef159`, `8c8af13`, `fef4cfb` | Mutation proofs M40–M46 killed |
| 2FA challenge atomicity + exact window boundaries | `e0326b0`, `24c85ef` | Mutation proofs M47–M49 killed; full suite 639/639; database 220/220 |
| Final soak and final gate on the final code | `24c85ef` | 100/100 `db` runs, 5/5 full-suite runs, 1/1 single-CPU run, 100/100 boundary runs (18 tests each); gate twice: build 0 warnings / 0 errors, full suite 639/639, database 220/220 (= `database-test-baseline.txt`), `has-pending-model-changes` clean |

Every database test runs on a disposable local PostgreSQL 16.4, created and dropped per test host.
The tests use the real `WebApplicationFactory` host, the real handlers, the real middleware and the
real EF Core stores; nothing is replaced by an in-memory stub.

## Launch blockers (open by design)

- Upload answers 503 (OD-25): evidence attachments, documents and product media are blocked.
- No payment provider (OD-03): only COD and bank transfer; card and wallet are refused.
- Notifications are a log adapter only; nothing is delivered.
- Review moderation and ticket assignment are missing (S13).
- Return decisions are pending the owner; refunds are gated.
- Consultations have no admin or provider routes (S13).
- Offer PDF Arabic is not supported.
- Pinned packages receive no security patches.
- Rate limits are verified only locally (single process; forwarded headers behind a proxy are not
  verified).
- First Admin bootstrap: **tool built, not yet run against production** (`tools/Souq.AdminBootstrap`; operator sequence in `docs/database/production-apply-runbook.md` section 12).
- 37 persistence read-back gaps remain (pre-launch gate).
- Production migration apply is pending.
- The return window and warranty rules may be affected by consumer-protection law; the owner
  should consult a lawyer.

## Pre-launch gates

1. Close the 37 persistence read-back gaps (`s11-persistence-audit.md`).
2. Run and verify CI on the branch (the exact-count database gate and the inventory test).
3. Apply migrations to production with the documented guard and run the production runbook.
4. Reach the owner decisions that gate money and content: OD-01, OD-02, OD-03, OD-25, and who
   decides returns.
5. Run the first-Admin bootstrap tool on the target environment.

## Scope and honesty notes

- Nothing in this branch was applied to any hosted database. All database work used a disposable
  local PostgreSQL only; no connection string, host, project reference or password is in this
  branch or this description.
- CI results are the owner's to confirm on GitHub Actions. This description claims no CI run.
- The branch is not squashed: fixes that name a defect (for example the TOTP replay fixes and the
  challenge-consume fixes) are separate commits so a reviewer can see the failing evidence first.
