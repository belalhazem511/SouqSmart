# Phase 6.13 — S11 After-sales, reviews & support (HARDENED, not complete)

## 1. Phase identity and status

- Phase: 6.13 — S11 After-sales, reviews & support.
- Status: **HARDENED — NOT COMPLETE**. S12 not started.
- Branch: `backend-implementation`; base HEAD `0cb1081`. S11 changes are local and committed in one commit (see progress log); not pushed, not merged, no history rewrite.

## 2. Objective and acceptance criteria

| Criterion | State |
|---|---|
| S11 slice: 7 tables, 1 migration with RLS in the same migration, 2 sequences | IMPLEMENTED, VERIFIED on local PostgreSQL (15 migrations, 78 tables, 77/77 RLS) |
| 14 slice routes served | IMPLEMENTED, VERIFIED by route guard (153 routes) |
| Return window config, delivered-item check, quantity cap under parallel returns (RACE-15/INV-60), single transition function with conditional update | IMPLEMENTED; PostgreSQL tests pass for parallel return, window, transition; mutation proof NOT RUN |
| Review verified purchase, one per order item, author edit, aggregate recompute | IMPLEMENTED; PostgreSQL test passes; edit window/path only partially tested |
| Ticket/message ownership, internal note hidden, append-only, deterministic order, Idempotency-Key, unread counters race-safe, HTML rejected, attachments owned | IMPLEMENTED; PostgreSQL tests pass for parallel unread, idempotency, duplicate 429, internal visibility; HTTP access tests NOT WRITTEN |
| Config-driven rate limits on ticket create and message post | IMPLEMENTED (`SupportTicketCreate`, `MessageWrite` buckets); HTTP 429 tests NOT WRITTEN |
| HTTP-level tests for every route (401/403/404/roles/body ids/response equality/429) | **NOT DONE** |
| Authorization sweep extension over 153 routes | **NOT DONE** (route guard updated only) |
| Mutation proof for every protection | **NOT RUN** |
| Real-API smoke | **NOT RUN** |
| Soak (100 loop, 5 full, single-CPU) | **NOT RUN** |
| Worktree build/test of the S11 commit | **NOT RUN** |
| Coverage mechanical report | PARTIAL: 130/150 registry rows expected by adding the 14 S11 rows to S10's 116; not re-measured mechanically in this pass. Served 153 separately, outside registry 23. Entities: 77 shipped tables vs 74 spec entities; remaining slice plan S12 = 5, S13 = 0 |
| Handoff and README | DONE |

## 3. Deliverables produced

- Domain: `Enums/AfterSalesEnums.cs`, `Entities/AfterSales.cs` (ReturnRequest, ReturnItem, Warranty, Review, SupportTicket, Conversation, Message), `ErrorCodes.cs` (6 S11 codes), `Permissions.cs` (11 S11 permissions; customer, staff and company-context sets updated).
- Infrastructure: `Persistence/Configurations/AfterSalesConfigurations.cs`, `Configuration/AfterSalesSettings.cs`, `Persistence/Stores/AfterSalesStore.cs`, `Persistence/Migrations/20261219093949_AfterSalesAndSupport.cs` (+ Designer, snapshot) with RLS on all 7 tables and sequences `return_numbers`, `support_ticket_numbers`; `SouqSmartDbContext.cs`; `DependencyInjection.cs`.
- Application: `Common/Abstractions/IAfterSalesStore.cs`, `Features/AfterSales/AfterSalesFeature.cs`, `Features/Support/SupportFeature.cs`.
- API: `Controllers/AfterSalesControllers.cs`; rate-limit buckets `SupportTicketCreate` and `MessageWrite`; `appsettings.json` `AfterSales` section.
- Tests: `tests/SouqSmart.Tests/S11/Database/AfterSalesConcurrencyTests.cs` (6 PostgreSQL tests); guards updated in `S1/SchemaAndRoutesTests.cs`, S2/S3/S4 migration tests, `database-test-baseline.txt` 120 → 126.
- Docs: `docs/database/s10-fingerprint.sql`, `docs/handoff/phase-6-s11-progress.md`, this file, `docs/handoff/README.md` row 6.13.

14 routes: `POST /api/v1/returns`, `GET /api/v1/returns/{id}`, `GET /api/v1/warranties`, `POST /api/v1/reviews`, `PATCH /api/v1/reviews/{id}`, `GET /api/v1/products/{productId}/reviews`, `GET /api/v1/companies/{companyId}/reviews`, `GET/POST /api/v1/support/tickets`, `GET /api/v1/support/tickets/{id}`, `GET/POST /api/v1/conversations`, `GET/POST /api/v1/conversations/{id}/messages`.

## 4. Decisions and defaults applied

- Return window `AfterSales:ReturnWindowDays` default 14 (configurable; OD-04 remains open, return `POLICY_TBD` when configured 0; exchange/repair return `POLICY_TBD`; preferred resolution other than Refund refused). Review edit window `AfterSales:ReviewEditWindowDays` default 30. Duplicate ticket window 300 s; duplicate message window 2 s.
- Return refund amount is computed server-side from line snapshot share rounded half-away-from-zero at line level; client never sends an amount (INV-61). Refund stays entity-only (no refund route in this slice).
- Slot/decision timestamps use `SELECT now()` inside the transaction. Return quantity uses `FOR UPDATE` on `order_items` in deterministic id order plus aggregate sum excluding `Cancelled`/`Rejected` requests. Return status changes use the single conditional update `TransitionReturnAsync` (WHERE status = expected).
- Reviews publish immediately (contract), one per order item via partial unique index, author-only edit inside window; product/company aggregates recomputed from published rows after the review is persisted.
- Messages: append-only; body stored as text, max 5000, tags rejected, output escaped; internal notes staff/admin only; `Idempotency-Key` returns the existing message (HTTP 200); identical body by same sender inside 2 s returns 429 `RATE_LIMITED`; conversation row is locked `FOR UPDATE` and unread counters update in the same transaction; ticket status and `LastMessageAt` update with the message.
- Conversations: shipped as 7 entities only (no participant table): `CustomerUserId`, optional `CounterpartyUserId` and `CounterpartyCompanyId`; Support threads are staff-handled, Order/Quotation/Vendor threads use the counterparty. Vendor creates `Vendor` threads only for its own order context. Support tickets are owner-visible; staff/admin see all and may post internal notes.
- Rate-limit buckets: `SupportTicketCreate` default 5/min burst 10; `MessageWrite` default 30/min burst 60.
- RLS enabled inline for all 7 S11 tables; no policies (deny-all anon/authenticated).

## 5. Open decisions and launch blockers

Open: OD-01, OD-02, OD-04 (return window/warranty/legal wording), OD-05, OD-25 storage, OD-30, OD-44.

Launch blockers carried: upload 503 (OD-25) blocks installation evidence, support attachments and documents; consultations have no admin/provider route; vendor and provider notifications for quotation, installation, return and support events; offer PDF Arabic support; pinned packages receive no security patches; rate limits verified only locally; production apply pending.

S11-specific gaps: no admin return decision/inspection routes (PA-42…PA-46), no admin ticket update (PA-48), no review hide (PA-50), no conversation read route (PA-49).

## 6. Verified repository state

Commands ran with `SOUQSMART_TEST_DATABASE="Host=127.0.0.1;Port=55434;Database=postgres;Username=postgres"` and the local check printing `LOCAL` before every database command. No `.env` opened, no remote host contacted.

- Baseline: 14 migrations, 71 tables, 139 routes, 401 + 120 = 521 tests green, build 0/0, model clean, RLS all tables.
- S10 fingerprint output on local database: **128 parts, md5 `cb67929cecd6010e8a966de8641e3023`**.
- `dotnet build SouqSmart.slnx -c Release` → Build succeeded, 0 Warning(s), 0 Error(s).
- Full suite (`dotnet test -c Release --no-build --nologo`) → `Passed! - Failed: 0, Passed: 527, Skipped: 0, Total: 527` (401 non-database + 126 database).
- S11 database tests (`--filter "FullyQualifiedName~S11.Database"`) → 6/6 pass: parallel returns cap (RACE-15), window closed, conditional transition one winner, review unique + aggregate, parallel messages unread counter, idempotency + duplicate 429 + internal visibility.
- `dotnet ef migrations has-pending-model-changes ... --configuration Release --no-build` → `No changes have been made to the model since the last migration.`
- Local schema after migration: 15 migrations, 78 tables (77 application + `__EFMigrationsHistory`), 0 tables without RLS.
- `database-test-baseline.txt`: 126 (was 120; +6 S11 database tests). `.github/workflows/api.yml` reads this file; no workflow code changed. GitHub Actions NOT run for S11.

### Not verified / not run

- HTTP tests for all 14 S11 routes; in-memory S11 store; response-equals-database tests; role matrix and body-id tests.
- Authorization sweep extension (153 routes) and updated sweep table.
- Mutation proofs for S11 protections.
- Real-API smoke on disposable PostgreSQL.
- Soak (S11 DB ×100, full suite ×5, single-CPU).
- Worktree build/test of the commit(s); push/merge; CI.
- Mechanical coverage re-run (130/150 registry rows is arithmetic from S10's 116 + 14 new S11 rows, not re-measured).

## 7. Constraints and guardrails for the next agent

- Do not touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`; never open `.env`; never contact real Supabase; `Souq-Smart-S5-Continuation-Handoff.md` stays untracked; no push/merge/history rewrite; never claim CI passed.
- Keep database-clock decisions, row locks, RLS in the same migration, config-driven rate limits, evidence-before-completion (INV-62), return cap (INV-60), review uniqueness (INV-63), internal message invisibility (INV-64), ticket/message same-transaction updates (INV-65).
- Frozen migrations include `20261219093949_AfterSalesAndSupport` once applied anywhere; do not edit after apply. Remote test project remains at 14 history rows only; nothing applied remotely in S11.

## 8. Explicitly not done / divergences

- **Slice is HARDENED, not complete**: mandatory HTTP tests, sweep, mutation proofs, smoke, soak and worktree verification were not done in this pass.
- Implemented only the 14 routes of the S11 slice section; accepted return workflow PA-42…PA-46 and support moderation PA-47…PA-50 are not served (PA-47/48/49/50 were proposals; only PA-42…46 were accepted in Phase 5 and are still missing).
- Conversation participants are columns on `conversations`, not a participant table; unread counts are role-side counters; there is no read-receipt route, so customer unread is never cleared.
- Vendor cannot read other-company tickets; tickets are owner or staff/admin only.
- Support tickets created only by non-staff callers; admin/staff get 403 on ticket creation.
- Return evidence files accepted up to 10; support/message/review attachments up to 5; upload still 503 (OD-25).
- Review aggregate update required SaveChanges before raw SQL recompute; covered by test.
- Refund remains entity-only; returns never create Refund rows.
- Docs: README update row appended; progress log contains full plan and remaining list.

## 9. Next phase — first actions (finish S11 hardening, do not start S12)

1. Add S11 in-memory store + `S11TestHost`, HTTP tests for all 14 routes (401, wrong role 403, foreign resource 404, Staff/admin, body ids, response equality) and rate-limit 429 tests; extend authorization sweep.
2. Add mutation proofs for return lock, conditional transition, review unique/eligibility, internal message filter, unread counter, idempotency key, duplicate body window; restore and re-run.
3. Run real-API smoke on a fresh disposable PostgreSQL; reproduce any defect test-first.
4. Run soak (S11 DB ×100, full suite ×5, single-CPU); build/test the commit in a temporary worktree.
5. Re-measure coverage mechanically from OpenAPI + registry; update handoff from HARDENED to COMPLETE (or keep status honest) and README row.
6. Only then start S12 with the ready prompt in S10 handoff adapted to S12 (marketing, subscriptions, content; 10 routes, 5 tables; feature flags off; no invented pricing).

## 10. Handoff acceptance checklist

- [x] Migration one-per-slice with RLS and sequences; model has no drift; applied on local disposable PostgreSQL.
- [x] Build 0 warnings / 0 errors; 527/527 tests (401 + 126) on local PostgreSQL.
- [x] Guards updated: 77 tables, 153 routes, migration count 15, baseline 126.
- [ ] HTTP tests, sweep extension, response equality, rate-limit tests.
- [ ] Mutation proofs, smoke, soak, worktree verification.
- [ ] Coverage mechanically re-run.
- [x] Progress log, fingerprint output and sweep notes recorded.
- [x] No push, no merge, no history rewrite, no `.env`, no remote contact, no CI claim.

### Blocking questions (≤ 5; recommended answers)

1. Finish S11 hardening now (HTTP tests, sweep, mutation proofs, smoke, soak) before any S12 work? Recommended: yes; keep status HARDENED until those pass.
2. Return decision/inspection routes PA-42…PA-46: include in S11 hardening or defer? Recommended: implement with S11 because returns cannot be approved or refunded without them; keeps `POST /returns` from being a dead end.
3. Conversation read/unread: add `POST /conversations/:id/read` (PA-49) and decrement counters? Recommended: yes, in S11 hardening; otherwise unread counts never clear.
4. Existing remote test project: keep S11 migration local only until hardening passes, then owner applies it deliberately with runbook? Recommended: yes; do not apply remotely from the agent.
5. Review edit policy (OD-04): keep 30-day configurable window and immediate publish? Recommended: yes, with owner review before launch; policy stays config and open.
