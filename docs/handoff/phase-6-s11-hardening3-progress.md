# S11 hardening — part 3 progress log

Status: **IN PROGRESS** (part 3). Branch `backend-implementation`. No push, no merge, no history rewrite.
No `.env` opened. No remote database contacted. Every database command prints only `LOCAL`/`REMOTE` after an effective-host check.

## Decisions (owner, 2026-12-20)

1. Finish the remaining hardening now. S11 stays HARDENED until every item passes. S12 does not start before that. **CLOSED**.
2. Who decides returns (platform, vendor, or hybrid) stays **OPEN** for the owner: options, recommended default (hybrid behind configuration), impact. No behaviour change now; money stays gated (`POLICY_TBD`, `FEATURE_DISABLED`). **OPEN**.
3. Public review lists: fix them to the CONTRACT (cursor pagination plus `summary`). Do NOT record a contract amendment for the offset shape. **CLOSED**.
4. The S11 migration is frozen (on the remote branch). Any schema change is a NEW migration. None expected; stop if one becomes necessary. **CLOSED**.

## Step 0 — orientation and baseline

- Fresh disposable PostgreSQL 16.4 at 127.0.0.1:55434 (effective host checked, printed `LOCAL`).
- Migration rule re-checked: `git branch -r --contains cf4cd9a` → `origin/backend-implementation` → the S11 migration is on the remote branch → the migration, designer and snapshot are **not edited**; no schema change.
- Baseline: build 0 warnings / 0 errors; full suite **542/542** (401 non-database + 141 database); 160 routes; 15 migrations; 78 tables including history; 0 application tables without RLS; model clean.

## 1 — Review lists to the contract (commit `f28815e`)

Files:
- MODIFY `apps/api/src/Core/SouqSmart.Application/Common/Abstractions/IAfterSalesStore.cs` — `ReviewCursorPosition`, `ReviewRatingSummary`; cursor list methods replace the offset review lists; `GetReviewSummaryAsync`, `FindRefundAsync`, `ListOrderNumbersByItemAsync`.
- MODIFY `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Stores/AfterSalesStore.cs` — Published-only keyset pagination (`(PublishedAt, Id)` for newest, `(Rating, PublishedAt, Id)` for rating sorts), limit+1 has-more, summary grouped by rating, order numbers for item ids, refund lookup.
- MODIFY `apps/api/src/Core/SouqSmart.Application/Features/AfterSales/AfterSalesFeature.cs` — public list DTOs per contract (`PublicReviewDto` with author/vendorReply, `CompanyReviewDto` with masked `orderRef`), `ReviewSummaryDto`, `ReviewCursorPage<T>`, opaque base64url JSON cursor bound to route target + filters + sort, handlers; return DTOs expose the snapshot only as `estimatedRefundAmount`; `refund` is present only when a real `Refund` row is linked.
- MODIFY `apps/api/src/Presentation/SouqSmart.API/Controllers/AfterSalesControllers.cs` — query params `rating`, `sort`, `cursor`, `limit` (+ `withMedia` for product) on the two anonymous public lists.
- MODIFY `apps/api/src/Core/SouqSmart.Domain/Entities/AfterSales.cs` — comment: the estimate is not approved, not refundable, moves no money (no schema change).
- CREATE `apps/api/tests/SouqSmart.Tests/S11/S11ReviewListTests.cs` — 5 real-PostgreSQL HTTP tests: product list cursor + summary equals DB recomputation, hidden/deleted rows excluded, response equals database, rating filter and sorts, withMedia; company list cursor + summary + masked orderRef; cursor never duplicates or skips when a new review arrives between pages; invalid/tampered/cross-target/wrong-sort cursor `400 INVALID_CURSOR`, bad sort `400 INVALID_SORT`, bad rating `400 INVALID_FILTER`, bad limit `400 VALIDATION_ERROR`, unknown target `404`; refund estimate snapshot test.
- MODIFY `apps/api/tests/SouqSmart.Tests/S11/S11HttpTests.cs` — public list assertion uses `summary.count`.
- MODIFY `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt` — 141 → 146 (5 new database tests).

Result: build 0/0; full suite **547/547** (401 non-database + 146 database); S11 filter 26/26.

Mutation proof M13: drop `r.Status == ReviewStatus.Published &&` from the product Published query in `AfterSalesStore.cs` (sed one line) → `Product_review_list_is_cursor_paged_with_summary_recomputed_from_published_rows` FAILS (hidden review at the head) → restored, git clean. KILLED.

Divergence recorded: contract product sort `helpful` answers `400 INVALID_SORT` because the frozen `Review` table has no helpful counter. Summary always describes all Published rows of the target (independent of the `rating`/`withMedia` page filter).
