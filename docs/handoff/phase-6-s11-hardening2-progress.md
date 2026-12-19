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
