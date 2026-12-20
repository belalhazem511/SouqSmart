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

## 2 — Error-code mapping meta-test (commit `fc7f615`)

Failing test first: `ErrorCodeStatusMappingTests` (4 tests) failed with 10 unmapped catalog codes in the middleware map and the CONCURRENCY_CONFLICT mismatch.

Files:
- CREATE `apps/api/tests/SouqSmart.Tests/ErrorCodeStatusMappingTests.cs` — reflects every constant in `ErrorCodes` (91 codes), reads the middleware `StatusByCode` map and asserts: every code has an explicit status; every code the contract states a status for has that exact status; only `SERVER_ERROR` maps to 500; the map carries no code outside the catalog; typed exception codes resolve through the explicit map.
- MODIFY `apps/api/src/Presentation/SouqSmart.API/Middlewares/GlobalExceptionHandlingMiddleware.cs` — added 10 explicit mappings and corrected 1.

Codes added (10):
- Generic (7): `BAD_REQUEST` 400, `UNAUTHORIZED` 401, `FORBIDDEN` 403, `NOT_FOUND` 404, `CONFLICT` 409, `ROUTE_NOT_FOUND` 404, `SERVER_ERROR` 500.
- Others (3): `CSRF_FAILED` 403 (acceptance matrix ADR-04; `CsrfMiddleware` writes 403 directly), `NOTIFICATION_NOT_OWNED` 404 (contract: non-owner read is 404), `WEBHOOK_EVENT_UNKNOWN` 200 (contract: logged, still 200). Also `WEBHOOK_REPLAY` 200 (catalog code unused in contracts; duplicate webhook is acknowledged with 200).
- Corrected (1): `CONCURRENCY_CONFLICT` 409 → **412** (contract §5.2 and §8: If-Match mismatch is 412). No test asserted 409 for this code; full suite green after the change.

Result: meta-test 4/4; full suite **551/551** (401 non-database + 146 database + 4 meta); baseline stays 146 (no new database-trait test). No schema change.

## 3 — Authorization sweep over all 160 routes

Route source: the host route table (`EndpointDataSource`) dumped to a temporary TSV (160 method+route rows, deleted before finish). Every route was matched to the handler's role gate and ownership check, and to the tests that prove 401 / wrong-role 403 / foreign-id 404.

Table: `docs/handoff/s11-route-authorization-sweep.md` — 160 rows, one per served route, with a legend that maps every shorthand to one exact test. A generator checks the table against the TSV: a missing or extra route fails; result 160 in, 160 out (deleted before finish; the table is the artifact).

Holes found: **9 test gaps, 0 implementation defects.** Every ownership and role check the sweep looked for was already enforced in the handler or controller; four groups had no proof:

1. 16 S4 routes (vendor products, product import, vendor brand/category requests, admin products, admin brand/category request queues) had no anonymous 401 test — `AuthorizationSweepGapTests.Every_S4_route_refuses_an_anonymous_caller`.
2. `DELETE /api/v1/account/addresses/{id}` had no foreign-id test (PATCH had one) — `Another_user_cannot_delete_an_address_they_do_not_own` proves 404 and that the row survives.
3. `PATCH /api/v1/notifications/{id}/read` only used a random id — `Another_users_real_notification_cannot_be_marked_read` proves 404 on a real foreign row, `IsRead` stays false, and the owner gets 200.
4. `POST /api/v1/files/uploads/{id}/complete` — `Another_user_cannot_complete_someone_elses_upload` proves 404 for a foreign asset and 200 for the owner.
5. `GET` and `POST /api/v1/admin/companies` wrong role (customer) — `Admin_company_routes_refuse_a_customer` (the POST uses a valid body so the refusal is the permission check, not 400 validation).
6. `POST /api/v1/admin/settlements` wrong role — `Creating_a_settlement_is_an_admin_capability`.
7. `POST /api/v1/payments/{id}/retry` and `/transfer-proof` non-owner — `Another_customer_cannot_retry_or_submit_a_transfer_proof_for_someone_elses_payment` proves 404 `NOT_FOUND` for both on another customer's real payment, and the owner's proof still reaches 202.
8. `POST /api/v1/conversations` with another customer's real orderId — `S11HttpTests.Starting_an_order_conversation_with_another_customers_order_is_404` (also: a company outside the order is 404, and no conversation row is created).

One wrong expectation during the sweep, not a defect: `POST /api/v1/vendor/products/{productId}/offers` is not ownership-scoped because `Product` is a shared catalog row (INV-13: any approved company may offer on an existing published product). The test `Creating_an_offer_needs_an_approved_seller_and_a_published_product_not_product_ownership` now records the real rule (another company's offer is 201, the owner's is 201, a customer is refused).

None of the 8 tests needed a handler change (they passed against the existing code once written; the offer test failed only on the wrong expectation).

Files:
- CREATE `apps/api/tests/SouqSmart.Tests/Authorization/AuthorizationSweepGapTests.cs` — 8 tests (non-database, no trait).
- MODIFY `apps/api/tests/SouqSmart.Tests/S11/S11HttpTests.cs` — 1 new database test.
- MODIFY `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt` — 146 → **147** (one new database-trait test in `S11HttpTests`; the 8 gap tests are in-memory and do not count).
- CREATE `docs/handoff/s11-route-authorization-sweep.md` — the 160-row table.

Result: build 0/0; full suite **560/560** (413 non-database incl. 4 meta + 147 database); gap tests 8/8; no implementation file changed; no schema change.
