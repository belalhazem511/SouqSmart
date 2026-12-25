# S11 hardening — part 4 progress log (persistence audit gate)

Status: **IN PROGRESS** (part 4). Branch `backend-implementation`. No push, no merge, no history rewrite.
No `.env` opened. No remote database contacted. Every database command checks the effective host and
prints only `LOCAL`/`REMOTE`.

## Decisions

1. Close the persistence audit gate BEFORE S12. S11 stays HARDENED until every item of part 4 passes. **CLOSED.**
2. Who decides returns stays **OPEN**: hybrid behind configuration is the recommended default; no
   behaviour change; money stays gated (`POLICY_TBD`, `FEATURE_DISABLED`). **OPEN.**
3. The S11 migration is FROZEN; any schema change is a NEW migration. None expected. **CLOSED.**

## Step 0 — baseline

Fresh disposable PostgreSQL 16.4 on 127.0.0.1 (trust auth, empty cluster). All 15 migrations applied
from zero. Baseline confirmed before any change: full suite 573/573, database-test baseline 160,
160 routes served, 15 migrations, 78 tables, 0 tables without RLS, build 0 warnings / 0 errors,
`has-pending-model-changes` clean.

## Commits

| Commit | Scope | Build (worktree) | Tests at that commit |
|---|---|---|---|
| `aa70a61` | C: COD `PendingPayment -> Processing` allowed for COD; COD end-to-end test | 0/0 | 3/3 COD + S7 legal/illegal transition |
| (this commit) | A.1 onboarding read-back tests + notification assertion; A.3 registry + meta-test; baseline 162 -> 172; doc | 0/0 | Onboarding 9/9, meta 1/1, Governance 5/5 |

## A. Persistence audit

### A.1 The seven route groups

`apps/api/tests/SouqSmart.Tests/S11/Database/OnboardingPersistenceTests.cs` (9 tests, real
WebApplicationFactory host, real PostgreSQL). Each test reads the state back with a fresh DbContext:

- admin company approve stores `Approved` + the owner notification; reject stores the rejection and
  never approves.
- brand request create + admin approve stores the request, the brand and the created-brand link;
  reject stores the rejection and creates no brand.
- category request create + admin approve stores the category; reject creates no category.
- import preview stores the job (`PreviewReady`); confirm stores the products once and the second
  confirm is refused without a second product.
- vendor submitForReview stores the revision and does not edit the live product fields.
- 2FA setup + enable stores secret, enabled flag and recovery codes and revokes the other sessions.

`GovernancePersistenceTests` now also asserts the `ProductRejected` notification row.
Test setup notes: the upload route answers 503 (OD-25), so the two mandatory `CompanyDocument` rows
and their `FileAsset` rows are seeded (same rows as the onboarding smoke, section B). The category
request test uses a unique Arabic name because the duplicate check is case-insensitive on nameAr too.
Three failures on the first run were test-setup defects (missing documents -> 409 DOCUMENT_REQUIRED,
duplicate Arabic name -> 409 DUPLICATE_CATEGORY, expected `Validated` where the job is `PreviewReady`);
no product defect was found in A.1.

### A.2 Mutating-route table

98 served mutating routes (POST/PUT/PATCH/DELETE) extracted mechanically from
`docs/handoff/s11-route-authorization-sweep.md` (160 routes). 32 routes have a named real-PostgreSQL
read-back test; 66 routes are in the frozen known-gap list. Full table: see
`docs/handoff/s11-persistence-audit.md` (part 4 section).

### A.3 Structural guard

`apps/api/tests/SouqSmart.Tests/S11/PersistenceReadbackRegistry.cs` maps every served mutating route
to one test name or to an empty string (known gap). `PersistenceReadbackMetaTests` reads the real
`EndpointDataSource` and fails when a served mutating route has no registry row, when a named test
does not exist or is not `[Trait("Category","Database")]`, or when the gap list moves without an edit.

Mutation proofs: M29 (COD rule reverted) -> `CodOrderTests` FAIL, restored PASS. M30 (registry row
`POST api/v1/auth/2fa/setup` removed) -> meta-test FAIL, restored PASS. See
`docs/handoff/s11-mutation-proofs.md`.

