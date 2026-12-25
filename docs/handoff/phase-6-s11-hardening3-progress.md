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

Worktree verification of `2c95408`: build 0 warnings / 0 errors; full suite **560/560** in the temporary worktree; worktree removed.

## 4 — Remaining mutation proofs (M14–M25; all 25 in one table)

Single table of ALL S11 mutation proofs: `docs/handoff/s11-mutation-proofs.md` — 25 rows (M1–M12 from part 2, M13 from part 3 Step 1, M14–M25 from this step), one row per protection with the exact way it was disabled, the named test and the result. **25 KILLED, 0 survived.**

Missing tests added first (3 new real-PostgreSQL tests in `S11/Database/AfterSalesConcurrencyTests.cs`):
- `Review_is_refused_for_a_fully_returned_item` — the only delivered unit is in a return; a review answers `REVIEW_NOT_ELIGIBLE` and no row is written (the non-refunded / fully-returned check had no test).
- `Ship_return_is_atomic_when_the_second_move_fails` — a `DispatchProxy` over `IAfterSalesStore` throws on the `AwaitingShipment → InTransit` move; the handler's transaction must roll back so the row stays `Approved` and no `ReturnShipped` audit row exists (ship atomicity had no test).
- `Parallel_ticket_creation_assigns_unique_sequential_numbers` — 8 parallel ticket creations with distinct subjects all succeed with 8 distinct ticket numbers (ticket numbering under parallel creation had no test).

New proofs (each: exact string replaced in the source, build 0/0, named test FAILS, file restored from memory, clean rebuild 0/0):

| # | Protection disabled | Named test (FAILED) |
|---|---|---|
| M14 | ship atomicity: early `CommitAsync` after `BeginTransactionAsync` in `ShipReturnHandler` | `Ship_return_is_atomic_when_the_second_move_fails` (row left `AwaitingShipment`) |
| M15 | delivered-only return eligibility (`if (false && order.Status is not ...)`) | `Return_routes_enforce_roles_ownership_and_response_equals_database` |
| M16 | review duplicate per order item pre-check (`if (false && FindReviewByOrderItemAsync ...)`) | `Reviews_enforce_purchase_eligibility_uniqueness_author_only_and_aggregates` |
| M17 | review non-refunded / fully-returned check (`if (false && (returned >= item.Quantity ...))`) | `Review_is_refused_for_a_fully_returned_item` |
| M18 | review verified-purchaser check (`if (order is null)` only) | `Reviews_enforce_purchase_eligibility_uniqueness_author_only_and_aggregates` (foreign customer got 201) |
| M19 | duplicate-message 2 s window (`if (false && settings.DuplicateMessageWindowSeconds >= 0 ...)`) | `Message_idempotency_key_returns_the_same_message_and_internal_notes_stay_hidden` |
| M20 | request-hash conflict (`if (false && !string.Equals(existing.RequestHash, requestHash ...))`) | `Idempotency_key_is_scoped_to_sender_and_covers_body_and_internal_flag` |
| M21 | conversation unread-counter row lock (`LockConversationAsync` → `FindConversationAsync` in `SendMessageHandler`) | `Parallel_messages_keep_the_unread_counter_consistent` |
| M22 | participant-only conversation access (`CanAccessAsync`: `c.CustomerUserId != Guid.Empty`) | `Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters` |
| M23 | participant-only ticket access (`GetTicketHandler`: `ticket.CustomerUserId == Guid.Empty`) | same |
| M24 | ticket numbering sequence (`NextSequenceAsync("support_ticket_numbers")` → `7L`) | `Parallel_ticket_creation_assigns_unique_sequential_numbers` |
| M25 | RLS guard (`UncoveredTables` blind to `rls_guard_probe`) | `The_guard_reports_a_table_that_has_no_row_level_security` |

Files:
- MODIFY `apps/api/tests/SouqSmart.Tests/S11/Database/AfterSalesConcurrencyTests.cs` — 3 new database tests + `FailingTransitionProxy`.
- MODIFY `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt` — 147 → **150** (3 new database-trait tests).
- CREATE `docs/handoff/s11-mutation-proofs.md` — the single 25-row table.

Result: build 0/0; full suite **563/563** (413 non-database incl. 4 meta + 150 database); new tests 3/3; no production file changed; no schema change.

## 5 — Real-API smoke and the persistence defect it found

Smoke: a separate API process (Release, Development) on a disposable local PostgreSQL 16.4, all 15
migrations, host checked and printed `LOCAL`. The driver is a Node script with one cookie jar per
actor; the output is redacted (check names only). Result: **`SMOKE OK: 42 checks passed`** — see
`docs/handoff/s11-real-api-smoke.md` for the verbatim log, the BankTransfer path (COD cannot leave
`PendingPayment` without a delivery) and the list of what the smoke did NOT verify.

Defect found: admin approval marked the product review Approved but the product stayed Draft in
PostgreSQL, because `FindProductRowAsync` returned an `AsNoTracking` row that the handler mutates.
Failing test first (`S4/Database/ProductApprovalPersistenceTests`), then the fix (row loaded tracked,
comment says why), then the test passes. The persistence audit (`docs/handoff/s11-persistence-audit.md`)
found the same defect on the vendor product edit path (`FindVendorProductAsync`): a vendor edit was in
the response only. Fixed, failing test first, proof M28. Commit `9af5e67`; baseline 151 → 156;
worktree build 0 warnings / 0 errors and **569/569** tests. M27 (restore `AsNoTracking` on the
product row) and M28 (same on the vendor row) both KILLED.

The smoke's page-2 failure was a wrong expectation in the smoke, not a product defect: the second
review is the newest, so page 1 holds it and page 2 the first review. The live API returned the right
rows. Commit `ae02e21` adds `CursorPaginationTests` (4 real-PostgreSQL tests: identical timestamps,
keys one microsecond apart, page sizes 1/2/3, three or more pages, a row inserted between pages, a
hidden row in the middle, catalog products sharing one `PublishedAt`, one shared pager that fails on
a repeat). M26 broke the review id tie-break: 3 of 4 tests failed. Baseline 156 → 160; worktree build
0/0 and **573/573** tests.

## 6 — Soak on the final code

S11 database tests (39) in a loop of **100 runs: 100/100 green**, per-run logs, failure capture armed,
no sleep added. Full suite 5 times: runs 1-3 green (573/573), run 4 failed 6 S1 in-memory tests because
the machine was suspended for 53 minutes inside `Exceeding_the_limit_returns_429…` (53 m 38 s in one
test): the sliding rate-limit window and the short-lived codes had expired, so the tests saw 401 instead
of 429/200. Environment pause, not a product failure: the next run with `DOTNET_PROCESSOR_COUNT=1` was
green 573/573, and after the restart a fresh cluster was built from zero and the final gate passed
twice (573/573, 1 m 10 s and 2 m 42 s). Build 0 warnings / 0 errors; model clean; 15 migrations, 78
tables, 0 without RLS. No test was skipped, deleted or retried.
