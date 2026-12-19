# Phase 6.13 — S11 After-sales, reviews & support (HARDENED — hardening part 2 done, items remain)

## 1. Phase identity and status

- Phase: 6.13 — S11 After-sales, reviews & support.
- Status: **HARDENED — NOT COMPLETE**. S12 not started.
- Branch: `backend-implementation`; base `0cb1081`; S11 commits: `cf4cd9a` (slice), `af5d023` (fingerprint), `ac9912e` (hardening part 1), `5529167` (docs part 1, pushed with `cf4cd9a`), `fa6e1d8` (hardening part 2: real-PostgreSQL HTTP tests, public review reads, S11 status mapping, refund estimate), plus this docs commit. No push in this pass, no merge, no history rewrite.
- Next phase: finish the remaining S11 hardening items (§8/§9); S12 only after S11 is COMPLETE.

## 2. Objective and acceptance criteria

| Criterion | State |
|---|---|
| One migration with RLS on all 7 tables, 2 sequences | DONE (15 migrations, 78 tables, 77/77 application tables with RLS) |
| 21 S11 routes (160 total) | DONE; route guard 160 |
| Return window, quantity cap (RACE-15/INV-60), single conditional transition | DONE; PostgreSQL proofs + HTTP tests pass |
| Return workflow PA-42…PA-46, DB clock, audit, money gated | DONE; acceptance → `403 POLICY_TBD`, no Refund row; return creation records the snapshot refund estimate |
| Review eligibility, one per order item, author edit, aggregate recompute | DONE; PostgreSQL + HTTP proofs pass |
| Message idempotency scoped to (conversation, sender) with body+internal hash | DONE; proofs + HTTP tests pass |
| Text safety (characters, control/bidi, joiners, HTML) | DONE; DB + HTTP tests pass |
| Read route, caller-only counter | DONE; DB + HTTP tests pass |
| Public review lists anonymous per contract | FIXED (`[AllowAnonymous]` + `IAnonymousRequest`), HTTP test proves 200 without a session |
| S11 error codes HTTP status | FIXED: S11 business codes mapped (409/429) instead of 500 `SERVER_ERROR` |
| HTTP-level tests on REAL PostgreSQL for all 21 routes + meta-test | **DONE** (`fa6e1d8`): 8 route tests + 1 meta-test, real WebApplicationFactory, real stores, no in-memory replacement |
| Authorization sweep table over all 160 routes | **NOT DONE** — S11 part proven by HTTP tests; the 160-row table and non-owner tests for every older route were not produced in this pass |
| Mutation proofs for ALL S11 protections | **PARTIAL** — 12 killed (§6), remaining protections NOT mutation-proven |
| Real-API smoke (separate process, redacted) | **NOT DONE** |
| Soak on final code | **PARTIAL** — S11 real-PostgreSQL tests ×10/10 green, full suite ×5 required → 2/2 green in this pass, single-CPU once green; 100-run S11 loop NOT done |
| Mechanical coverage | **MEASURED**: 121 / 150 registry rows matched; 160 routes served; 39 served routes outside registry; 29 registry rows not served; spec entities **69 / 74** (§6) |
| Launch blockers recorded | DONE (§5) |
| Worktree build of every code commit | `fa6e1d8` verified in a temporary worktree; earlier commits verified in part 1 |

## 3. Deliverables produced

- `apps/api/tests/SouqSmart.Tests/S11/S11RealPostgresHost.cs` — WebApplicationFactory against a disposable local PostgreSQL database created from `SOUQSMART_TEST_DATABASE` (host must be 127.0.0.1/localhost/::1, prints `LOCAL`); migrations from zero; real stores, authorization behavior, middleware and EF Core. Sessions are inserted directly; the DbContext is pinned via `AddDbContext` in `ConfigureTestServices` because other test hosts set the process environment variable in parallel.
- `apps/api/tests/SouqSmart.Tests/S11/S11HttpTests.cs` — 8 route tests + 1 route-coverage meta-test (`[Trait("Category","Database")]`). The meta-test reads the served route table and fails when a served S11 route lacks a matrix entry or an applicable column.
- `apps/api/src/Presentation/SouqSmart.API/Controllers/AfterSalesControllers.cs` — `[AllowAnonymous]` on `GET /products/{productId}/reviews` and `GET /companies/{companyId}/reviews`.
- `apps/api/src/Core/SouqSmart.Application/Features/AfterSales/AfterSalesFeature.cs` — public review queries implement `IAnonymousRequest`; return creation computes the snapshot refund total and calls `RecordEstimatedRefund`.
- `apps/api/src/Core/SouqSmart.Domain/Entities/AfterSales.cs` — `ReturnRequest.RecordEstimatedRefund` (no schema change).
- `apps/api/src/Presentation/SouqSmart.API/Middlewares/GlobalExceptionHandlingMiddleware.cs` — `RETURN_WINDOW_CLOSED`, `RETURN_QUANTITY_EXCEEDED`, `REVIEW_NOT_ELIGIBLE`, `REVIEW_ALREADY_SUBMITTED`, `MESSAGE_TICKET_CLOSED` → 409; `RATE_LIMITED` → 429.
- `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt` — 132 → **141** (S11 HTTP real-PostgreSQL tests 9).
- `docs/handoff/phase-6-s11-hardening2-progress.md` — this pass log.
- Earlier: migration `20261219093949_AfterSalesAndSupport` (untouched in this pass; it is on the remote branch), fingerprint SQL, 12 S11 database proofs.

## 4. Decisions and defaults applied

Owner decisions 1–5 from part 1 stay **CLOSED** (hardening now, S11 HARDENED until all pass; PA-42…PA-46 included with money gated and no Refund row; read route; remote untouched; review policy immediate publish + configurable edit window, OD-04 open).

Part 2 decisions **CLOSED**:
1. Continue hardening now; S12 waits. **CLOSED**.
2. PA-48 (ticket assign/close) and PA-50 (review hide/restore) stay OUT of S11; launch blockers; scheduled in S13 (admin oversight) with audit entry with actor and reason, reversible, never hard delete. **CLOSED**.
3. Migration rule: `git branch -r --contains cf4cd9a` lists `origin/backend-implementation` → the S11 migration **IS on the remote branch**. In this pass the migration, designer and snapshot were not edited; no schema change was made. Any future schema change needs a new migration. **CLOSED**.
4. NEW OPEN decision for the owner — **who decides returns** (no behaviour change now):
   - Options: (a) platform only (current admin-only `/admin/returns/...` routes); (b) vendor decides for its own vendor order, with admin escalation; (c) hybrid behind configuration.
   - Recommended default: **(c) hybrid behind configuration** — vendor decision route for the owning company's vendor order, admin escalation and override; every decision audited with actor and reason; money movement stays gated.
   - Impact: (a) needs no route change but slows vendors; (b) requires a vendor return decision route, company-membership ownership checks and escalation; (c) is the largest change (configuration flag, both paths, tests).
   - Also recorded: while inspection acceptance answers `403 POLICY_TBD`, **no return can reach its final state** (RefundPending/Refunded/Closed).
5. Public review reads anonymous per contract. **CLOSED** (fixed test-first).

Other defaults unchanged: return window 14 days, review edit 30 days, duplicate ticket 300 s, duplicate message 2 s (all `AfterSales:*` config); message key scoped to `(conversation_id, sender_user_id, client_key)` with SHA-256 body+internal hash; text 5000 code points, control/bidi rejected, joiners kept, HTML rejected/escaped.

## 5. Open decisions and launch blockers

Open: OD-01, OD-02, OD-03, OD-05, OD-04, OD-25, OD-30, OD-44, and the new return-decider decision above.

Launch blockers: upload 503 (OD-25) blocks return evidence and support attachments; review moderation (PA-50) and ticket assignment/close (PA-48) missing — scheduled S13; return decisions pending the owner and refund gated (inspection acceptance `403 POLICY_TBD`, so no return reaches its final state); consultations without admin/provider routes (S13); vendor, provider and support notifications incomplete; offer PDF has no Arabic; pinned packages receive no security patches; rate limits verified only locally (forwarded headers behind a proxy not validated); production apply pending (owner applies the S11 migration later with `SOUQ_ALLOW_REMOTE_MIGRATE=yes` in one shell and the fingerprint check); return window and warranty rules may be affected by consumer-protection law (owner should consult a lawyer).

## 6. Verified repository state

All database commands printed `LOCAL` after an effective-host check. No `.env` opened. No remote database contacted.

- Fresh disposable PostgreSQL 16.4 at 127.0.0.1:55434: migrations from zero **15**, tables **78** (77 application), **0** application tables without RLS.
- Build: **0 warnings / 0 errors**. Model: `No changes have been made to the model since the last migration.`
- Full suite on local PostgreSQL: **542/542** (401 non-database + 141 database) — two final runs green (52 s, 49 s); one single-CPU run green (542/542, 3 m 8 s).
- S11 real-PostgreSQL tests: **21** total (12 DB proofs + 8 HTTP route tests + 1 meta-test), green; S11 database-filter loop **10/10 runs green** (`SOAK10 fail=0`, failure logs captured per run, no failure).
- Coverage measured from the served endpoint table and `docs/api/endpoint-registry.md`: **121 / 150 registry rows matched**, **160 routes served** (separate), 39 served routes outside the registry shape, 29 registry rows not served (S12 = 10 marketing/subscriptions, S13 = 8 admin oversight, 2 vendor-offer shape, 1 public site-map/profile set — see `/tmp` analysis in log; the exact remaining list is produced per slice).
- Spec entities mapped to tables (74 spec entities = 81 map entries minus 7 proposed): **69 / 74 implemented**. Remaining 5, all S12: `Promotion`, `SubscriptionPlan`, `CompanySubscription`, `AdvertisingCampaign`, `ContentSection`. Extra tables beyond spec (8): `company_memberships`, `file_assets`, `idempotency_records`, `inventory_reservations`, `stock_alerts`, `category_requests`, `product_import_jobs`, `two_factor_recovery_codes`.
- Mutation proofs (each: disable protection → named test fails → restore → passes; recorded in `phase-6-s11-hardening2-progress.md`): **12 killed** — M1 quantity cap (row lock + aggregate), M2 return window, M3 POLICY_TBD gate, M4 conditional return transition, M5 internal-note visibility, M6 control characters, M7 author-only review edit, M8 review aggregate recompute, M9 read route caller-only reset, M10 idempotency sender scope, M11 bidi controls, M12 HTML tags. **NOT mutation-proven**: ship atomicity, delivered-only eligibility, review non-refunded/duplicate, duplicate-message window, request-hash conflict, conversation unread-counter lock, participant-only ticket/conversation access, ticket numbering parallel uniqueness, RLS guard.
- Transactional/soak note: S11 loop was 10 runs, not 100.

### NOT verified / not run

- Authorization sweep table over all 160 routes (only S11 is covered in detail now).
- Remaining mutation proofs listed above.
- Real-API smoke in a separate process.
- 100-run soak loop and full-suite ×5 (2 full runs done in this pass).
- GitHub Actions (not run, not claimed).

## 7. Constraints and guardrails for the next agent

- Do not touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`; never open `.env`; never contact a remote database; `Souq-Smart-S5-Continuation-Handoff.md` stays untracked; no push without the owner asking; no merge, no history rewrite; never claim CI passed.
- Disposable local PostgreSQL only; check the effective host inside every database command and print only `LOCAL`/`REMOTE`; pass the local connection string explicitly. `S11RealPostgresHost` refuses any non-local host and replaces the DbContext explicitly because other test hosts set `DATABASE_URL` in parallel.
- The S11 migration is on the remote branch: do not edit it; add a new migration for any schema change.
- Keep database-clock decisions, row locks, RLS, config-driven windows and rate limits, INV-60/61/63/64/65, RACE-15. Money stays gated; never create a Refund row from a return transition; never hard-delete a review or message.
- New S11 business codes must be added to `GlobalExceptionHandlingMiddleware.StatusByCode`; otherwise they surface as 500.

## 8. Explicitly not done / divergences

- **Status remains HARDENED**: full 160-route sweep, remaining mutation proofs, real-API smoke and the 100-run soak are not done.
- Return decisions are admin-only (`/admin/returns/...`); vendor read only. The return-decider question is OPEN (see §4.4).
- Inspection acceptance stays `403 POLICY_TBD`; no return reaches its final state while refunds are gated.
- PA-47…PA-50 not implemented; PA-49 read route was accepted separately. PA-48/PA-50 scheduled S13.
- `GET /products/:id/reviews` and `GET /companies/:id/reviews` now work anonymously but return `PaginatedResponse` (offset `totalCount`) while the contract describes cursor pages plus a `summary` block — response-shape divergence, not changed in this pass.
- Refund stays entity-only; return refund amount is the snapshot estimate, never a payment movement.
- Review aggregate recomputes from Published rows; hidden status unused.
- Message replay returns 200 with the stored message; same key + different payload → 409 CONFLICT.
- Support ticket GET does not mutate read state.
- Upload remains 503 (OD-25).
- Coverage count differs from the S10 handoff (116/150 and 70/74): S11 adds 5 registry-matched rows (121) and the entity mapping was re-measured from the actual table list (69/74, remaining 5 in S12).

## 9. Next phase — first actions (finish S11 hardening; do not start S12)

1. Produce the 160-route authorization sweep table (route, who may call, ownership rule, proof of 401/wrong-role/non-owner) and add missing non-owner tests (failing first).
2. Add the remaining mutation proofs listed in §6.
3. Run the real-API smoke in a separate process on a fresh disposable database (redacted output): delivered order, return create/approve/ship/receive/inspect `403 POLICY_TBD`, quantity cap, review by purchaser and 404 for non-purchaser, aggregate, ticket + conversation, staff reply + internal note hidden, unread counters + read route, idempotency replay, 429 on ticket creation.
4. Run the 100-run S11 loop with captured failure output; full suite ×5 and single-CPU once on the final code.
5. Fix the two response-shape divergences only if the owner accepts the contract change (review lists, return decider).
6. Update handoff/README, set COMPLETE only when every item is proven, otherwise keep HARDENED with the exact list.

### Ready-to-use S12 prompt (only after S11 is COMPLETE)

```text
Implement S12 (Marketing, subscriptions & content) on branch `backend-implementation`.
Do NOT merge, push, or rewrite history. Branch from the S11 COMPLETE commit.
Never touch apps/storefront, apps/admin, apps/company, packages/*. Never open or print any .env or any
host/connection string. Use only a disposable local PostgreSQL 16.4: check the effective host inside
every database command and print only LOCAL or REMOTE; stop on REMOTE.
Baseline: 160 routes, 15 migrations, 78 tables (77 application + history), 77/77 RLS, 542 tests
(401 non-database + 141 database), build 0 warnings / 0 errors, model clean.
Remaining spec entities for S12 (5): Promotion, SubscriptionPlan, CompanySubscription,
AdvertisingCampaign, ContentSection. Registry rows not served: 10 marketing/subscription routes plus
S13 admin oversight (8) and vendor-offer shape divergence (2).
S11 remains HARDENED unless its handoff says COMPLETE; check docs/handoff/README.md first.
Do not edit the S11 migration (it is on the remote branch); add a new migration with RLS on every table.
Pricing, commissions and subscription plans need owner approval (open decisions) — gate money movement.
```

## 10. Handoff acceptance checklist

- [x] Decisions 1–5 closed; part 2 decisions closed; new return-decider OPEN recorded with options/recommended default/impact.
- [x] Migration rule re-checked: on remote → migration untouched, no schema change.
- [x] HTTP tests on real PostgreSQL for all 21 S11 routes + meta-test (`fa6e1d8`).
- [x] Public review reads fixed test-first; S11 error status mapping fixed; refund estimate recorded.
- [x] 12 mutation proofs recorded; remaining list explicit.
- [x] Coverage measured: 121/150 registry rows, 160 served, 69/74 entities with remaining list.
- [x] Baseline 132 → 141; workflow unchanged (reads the file; exact match still applies); CI not claimed.
- [x] Build 0/0, full suite 542/542 twice, single-CPU once, model clean, S11 DB loop 10/10.
- [~] 160-route sweep table, remaining mutation proofs, real-API smoke, 100-run soak NOT done → S11 stays HARDENED.
- [x] No `.env`, no remote contact, no push in this pass, no changes outside allowed paths, worktrees removed.

### Blocking questions (≤ 3; recommended answers)

1. Run the remaining hardening pass now (160-route sweep, remaining mutation proofs, real-API smoke, 100-run soak) before S12? Recommended: yes.
2. For the NEW open decision: who decides returns? Recommended: hybrid behind configuration (vendor decides its own vendor order, admin escalation), money still gated.
3. Public review lists return offset `PaginatedResponse` instead of the contract's cursor page + `summary`: accept the current shape and record a contract amendment, or fix to cursor? Recommended: record the amendment now (no behaviour change) and fix with S12/S13 review work.
