# S11 hardening — part 2 progress log

Status: **HARDENED** (part 2 in progress). Branch `backend-implementation`. No push, no merge, no history rewrite.
No `.env` opened. No remote database contacted. Every database command printed `LOCAL` after an effective-host check.

## Decisions closed (owner, 2026-12-19)

1. Continue hardening now; S11 stays HARDENED until every item passes; S12 does not start before that. **CLOSED**.
2. PA-48 (ticket assign/close) and PA-50 (review hide/restore) stay OUT of S11. Recorded as launch blockers and scheduled in the S13 (admin oversight) plan with the recommended defaults: audit entry with actor and reason, reversible, never a hard delete. **CLOSED**.
3. S11 migration stays local. Migration rule re-checked: `git branch -r --contains cf4cd9a` lists `origin/backend-implementation` → the S11 migration **IS on the remote branch**, so `20261219093949_AfterSalesAndSupport`, its designer and the snapshot were **not edited** in this pass. Any schema change would need a new migration. No schema change was made. **CLOSED**.
4. New OPEN decision for the owner (no behaviour change now): who decides returns — platform (current admin-only routes), vendor for its own vendor order with admin escalation, or hybrid. Options, recommended default (hybrid behind configuration) and impact are recorded in the handoff. Also recorded: while inspection acceptance answers `403 POLICY_TBD`, no return can reach its final state. **CLOSED as recorded, OPEN for the owner**.
5. Public review reads: the contract declares `GET /products/:id/reviews` and `GET /companies/:id/reviews` anonymous. The controller declared `[Authorize]` at class level and the queries lacked `IAnonymousRequest`, so both answered 401. Fixed with a test first (part A).

## Step 0 — orientation and baseline (fresh disposable PostgreSQL 16.4, 127.0.0.1:55434)

- Migrations from zero: **15** (folder count of non-designer files 15). Tables: **78** including `__EFMigrationsHistory`; **0** application tables without RLS.
- Full suite before new tests: **533/533** (401 non-database + 132 database). Build **0 warnings / 0 errors**.
- Model check needs the local `DATABASE_URL`; without a local value the design-time guard refuses (expected).
- Baseline files: `database-test-baseline.txt` 132 before part A.

## A — HTTP tests on REAL PostgreSQL for all 21 S11 routes (commit 1)

Files:
- CREATE `apps/api/tests/SouqSmart.Tests/S11/S11RealPostgresHost.cs` — WebApplicationFactory against a disposable local database created from `SOUQSMART_TEST_DATABASE`; migrations from zero; real stores, real authorization behavior, real middleware, real EF Core. Sessions are inserted directly (no in-memory port). The DbContext is pinned with `AddDbContext` in `ConfigureTestServices` because other test hosts set the process environment variable in parallel.
- CREATE `apps/api/tests/SouqSmart.Tests/S11/S11HttpTests.cs` — 8 route tests + 1 meta-test reading the real route table and failing when a served S11 route lacks a matrix entry.
- MODIFY `apps/api/src/Presentation/SouqSmart.API/Controllers/AfterSalesControllers.cs` — `[AllowAnonymous]` on the two public review lists.
- MODIFY `apps/api/src/Core/SouqSmart.Application/Features/AfterSales/AfterSalesFeature.cs` — public review queries implement `IAnonymousRequest`; return creation records the refund estimate computed from the order snapshot (`RecordEstimatedRefund`).
- MODIFY `apps/api/src/Core/SouqSmart.Domain/Entities/AfterSales.cs` — `ReturnRequest.RecordEstimatedRefund` (no schema change).
- MODIFY `apps/api/src/Presentation/SouqSmart.API/Middlewares/GlobalExceptionHandlingMiddleware.cs` — explicit status codes for the S11 business codes: `RETURN_WINDOW_CLOSED`, `RETURN_QUANTITY_EXCEEDED`, `REVIEW_NOT_ELIGIBLE`, `REVIEW_ALREADY_SUBMITTED`, `MESSAGE_TICKET_CLOSED` → 409; `RATE_LIMITED` → 429. Before this, these codes fell through to 500 `SERVER_ERROR` over HTTP.
- MODIFY `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt` — 132 → 141 (9 new real-PostgreSQL tests carry `[Trait("Category", "Database")]`).

Coverage proven by real HTTP calls: unauthenticated 401 on every authenticated S11 route; customer/staff 403 on admin return decisions; another customer 404; foreign-company vendor 404; same-company vendor 200; return lifecycle (create, quantity cap `409 RETURN_QUANTITY_EXCEEDED`, approve, illegal transitions 409, ship only from Approved, receive, inspect acceptance `403 POLICY_TBD` with status unchanged and zero Refund rows, inspect rejection, reject with reason, cancel); review eligibility (non-purchaser 404, staff 403, duplicate `409 REVIEW_ALREADY_SUBMITTED`, non-delivered `409 REVIEW_NOT_ELIGIBLE`, author-only edit 404 for others, product aggregate equals database); warranties scoped to the caller; support ticket creation/duplicate 409/ownership/staff visibility; conversations participant-only; internal notes hidden from the customer; `Idempotency-Key` replay returns 200 with the same id, different payload 409, another sender with the same key creates a separate message; text safety over HTTP (control, bidi, HTML → 400); read route clears only the caller's counter and non-participants get 404; 429 on support-ticket-create, message-write, installation-create (return and review create) and installation-write (review edit and admin decision) buckets; every write checked against the database.

Result: new tests **9/9 pass** on the local PostgreSQL; full suite **542/542**; build **0 warnings / 0 errors**.

## Not done yet

- B: authorization sweep table over all 160 routes (S11 part is in the HTTP tests; the 160-route table is pending).
- C: mutation proofs for every S11 protection.
- D: real-API smoke (separate process, redacted output).
- E: mechanical coverage from OpenAPI + registry and the 74-entity table.
- F: soak on the final code.
- Handoff/README/S12 prompt rewrites, final gate.

## Commit 1 verification

- `dotnet build -c Release`: 0 warnings / 0 errors.
- Full suite on local PostgreSQL: 542/542 (401 non-database + 141 database), twice (52 s, 49 s); single-CPU once 542/542 (3 m 8 s).
- S11 database filter loop: 10/10 runs green (`SOAK10 fail=0`), no failure logs.
- Model check with local `DATABASE_URL`: `No changes have been made to the model since the last migration.`

## B — authorization sweep over all 160 routes

NOT DONE in this pass. The 21 S11 routes are proven in detail by `S11HttpTests` (401, wrong role, foreign owner, role matrix, body ids, response equals database, 429) and listed in the meta-test matrix. The full 160-row table and non-owner tests for older routes were not produced. S11 stays HARDENED.

## C — mutation proofs (12 killed; remaining list explicit)

Each proof: copy file, apply one-line mutation with `sed`, build, run the named test (must fail), restore file, `git status` clean. Recorded results:

| # | Protection disabled | Named test | Result |
|---|---|---|---|
| M1 | Return quantity cap (`alreadyReturned + qty > item.Quantity`) | `Proof1_parallel_returns_never_exceed_the_ordered_quantity` | MUTANT_KILLED |
| M2 | Return window (`now > deliveredAt + window`) | `Return_is_refused_when_the_configured_window_has_closed` | MUTANT_KILLED |
| M3 | POLICY_TBD gate on accepting inspection | `Return_routes_enforce_roles_ownership_and_response_equals_database` | MUTANT_KILLED |
| M4 | Conditional return transition (`affected == 1` → `true`) | `Return_transition_has_one_winner_under_parallel_conditional_updates` | MUTANT_KILLED |
| M5 | Internal-note filter in message list | `Support_tickets_and_conversations_...` | MUTANT_KILLED |
| M6 | Control-character rejection | same | MUTANT_KILLED |
| M7 | Author-only review edit | `Reviews_enforce_purchase_eligibility_...` | MUTANT_KILLED |
| M8 | Product aggregate recompute after review create | same | MUTANT_KILLED |
| M9 | Read route clears caller's counter (swapped side) | `Support_tickets_and_conversations_...` | MUTANT_KILLED |
| M10 | Idempotency key scoped to sender | same | MUTANT_KILLED |
| M11 | Bidi control rejection | same | MUTANT_KILLED |
| M12 | HTML tag rejection | same | MUTANT_KILLED |

NOT mutation-proven: ship atomicity, delivered-only eligibility, review non-refunded and duplicate checks, duplicate-message window, request-hash conflict, conversation unread-counter lock, participant-only ticket/conversation access, ticket numbering parallel uniqueness, RLS guard.

## D — real-API smoke (separate process)

NOT DONE. The HTTP flows ran in-process through the real middleware and real PostgreSQL (WebApplicationFactory); a separate API process smoke with redacted output was not run.

## E — coverage measured

- From the served endpoint table (160 application routes + 2 health) and `docs/api/endpoint-registry.md` (150 rows): **121 / 150 registry rows matched**, **160 routes served** separately, 39 served routes outside the registry shape, 29 registry rows not served.
- 74 spec entities (81 map entries minus 7 proposed) mapped to tables: **69 / 74 implemented**; remaining 5 all S12: Promotion, SubscriptionPlan, CompanySubscription, AdvertisingCampaign, ContentSection. Extra tables beyond spec (8): company_memberships, file_assets, idempotency_records, inventory_reservations, stock_alerts, category_requests, product_import_jobs, two_factor_recovery_codes.

## F — soak (partial)

S11 real-PostgreSQL tests (12 DB + 8 HTTP + 1 meta) in a loop: **10 / 10 runs passed** (`SOAK10 fail=0`); full suite twice in this pass (542/542 each) and once with `DOTNET_PROCESSOR_COUNT=1` (542/542). The required 100-run loop and full-suite ×5 were NOT completed; the earlier part-1 soak (533/533 ×5, S11 DB ×100) ran on the older code and is not counted for this code.

## Status

S11 remains **HARDENED**. Missing: 160-route sweep table, remaining mutation proofs, real-API smoke, 100-run soak.
