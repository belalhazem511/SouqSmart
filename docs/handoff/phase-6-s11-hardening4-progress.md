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


## D. Soak run 4 and wall-clock dependence

Evidence for run 4: **cannot be shown**. The trx file and the per-run logs of part 3 were deleted in the
part 3 cleanup; no copy exists in the repository. The only record is the part 3 progress log
(`phase-6-s11-hardening3-progress.md` lines 144-147): the failing test name was
`Exceeding_the_limit_returns_429_with_the_envelope_and_retry_after` (53 m 38 s in one test), 6 S1
in-memory tests failed and the next run was green. The six names and messages cannot be displayed.

Every real wall-clock dependency found:

| Where | Dependency | Change |
|---|---|---|
| `SessionAuthenticationHandler` | `DateTimeOffset.UtcNow` for session activity | **Defect fixed**: injects `IClock` (production `SystemClock`, tests `TestClock`). Failing test first: `AuthenticationFlowTests.Session_expiry_follows_the_injected_clock_not_the_wall_clock` returned 200 after the clock moved 31 days; now 401. |
| Auth and public token buckets (`AuthRateLimiting.Bucket`) | 1 minute replenishment on the real clock | `BucketLimits.ReplenishmentSeconds` (default 60, production unchanged). Every test host that lowers a bucket sets `ReplenishmentSeconds = 86400`, so a paused runner cannot refill a tight bucket. Guard test `RateLimitAccountTests.A_paused_runner_cannot_refill_a_bucket_inside_a_test`. |
| `TestClock` (S1/S2 hosts), `IClock` users: verification codes, recovery codes, 2FA challenges, tokens | already `IClock`, only advances when a test asks | none |
| `AuthCookies` cookie `Expires` (30 days) | `DateTimeOffset.UtcNow` | cookie attribute only; the server decides from the session row and `IClock`; no test depends on it |
| `FileAssets` upload complete timestamp, `Orders` factory default `CreatedAt`, `UpdateProfile` birth-date rule | `DateTimeOffset.UtcNow` | not used by a window assertion in any test |
| Hosted services `Task.Delay` loops (expiry workers, idempotency cleanup) | real timer | tests drive the worker methods directly with a fixed clock; no test waits on the loop |
| S10 HTTP tests `DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2/3))` | window date 2-3 days ahead | a pause cannot cross a 2-day margin; left as is |
| `S1` primitive tests | `DateTimeOffset.UtcNow` as a value passed in | deterministic (no clock read inside the code under test) |

No retry, skip or longer sleep was added. Tests: S1 + all RateLimit filters 120/120 green.

## C. Cash on delivery

Commit `aa70a61`. `VendorOrder.CanTransitionTo(target, cashOnDelivery = false)` permits
`PendingPayment -> Processing` only when the stored payment method is COD. Before the fix the vendor
could not start fulfilment while the payment was pending, so a COD order was impossible.
`CodOrderTests`: checkout to Processing, Shipped, Delivered captures once (payment Paid, one Sale
ledger row, one invoice, stock 4 -> 0, parent Delivered, return opened); cancel before shipping
restores stock once and never captures. Status machine reference: `docs/backend/01-status-machines.md`
line 60 plus the new documented exception row.
