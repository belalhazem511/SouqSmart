# Phase 6.13 — S11 After-sales, reviews & support (HARDENED — hardening partly done)

## 1. Phase identity and status

- Phase: 6.13 — S11 After-sales, reviews & support.
- Status: **HARDENED — NOT COMPLETE**. S12 not started.
- Branch: `backend-implementation`; base `0cb1081`; S11 commits local only: `cf4cd9a` (slice, HARDENED), `af5d023` (fingerprint fix), `ac9912e` (hardening part 1). Not pushed, not merged, no history rewrite.
- Next phase: finish S11 hardening; see §9.

## 2. Objective and acceptance criteria

| Criterion | State |
|---|---|
| One migration with RLS on all 7 tables, 2 sequences | DONE, verified on local PostgreSQL 16.4 (15 migrations, 78 tables, 77/77 application tables with RLS) |
| 14 slice routes + PA-42…PA-46 + read route | DONE: 21 S11 routes (160 total) served; route guard 160 |
| Return window config, delivered-item check, quantity cap (RACE-15/INV-60), single conditional transition | DONE; PostgreSQL proofs pass (parallel return, window, transition) |
| Return decision/inspection workflow (approve, reject, receive, inspect, cancel, ship), DB clock, audit, money gated | DONE; PostgreSQL proofs pass; accepting inspection → `403 POLICY_TBD`, no Refund row; Refund stays entity-only |
| Review eligibility, one per order item, author edit, aggregate recompute | DONE; PostgreSQL proof passes; HTTP tests missing |
| Message idempotency scoped to (conversation, sender) with body+internal hash | DONE; 20-concurrent and cross-sender proofs pass |
| Text safety (characters not bytes, control/bidi rejected, joiners kept, HTML rejected/escaped) | DONE; PostgreSQL proof passes |
| Read route (`POST /conversations/{id}/read`), race-safe, caller counter only | DONE; PostgreSQL proof passes |
| Rate-limit 429 buckets | IMPLEMENTED; HTTP 429 tests NOT RUN |
| HTTP-level tests on real PostgreSQL for every S11 route + meta-test | **NOT DONE** |
| Authorization sweep over all 160 routes | **NOT DONE** |
| Mutation proofs for every protection | **NOT DONE** |
| Real-API smoke | **NOT DONE** |
| Soak (S11 DB ×100, full ×5, single-CPU) | **STARTED, result in progress log** |
| Worktree build/test of commits | DONE for `cf4cd9a` (527), `af5d023` (527), `ac9912e` (533), all 0 warnings / 0 errors |
| Coverage mechanically measured | **NOT DONE** (last measured S10: 116/150 registry rows, 70/74 entities; S11 arithmetic only) |
| Launch blockers recorded | DONE (§5) |

## 3. Deliverables produced

Existing slice files from `cf4cd9a`, plus parts 1/2:
- `docs/database/s10-fingerprint.sql` (collate "C" + per-row query), `docs/database/s11-fingerprint.sql`.
- `docs/handoff/phase-6-s11-hardening-progress.md`.
- Domain `Entities/AfterSales.cs`: `Message.NormalizeBody`, `Message.ComputeRequestHash`, `Message.RequestHash`, `Conversation.MarkRead`.
- Domain `Security/Permissions.cs`: `AdminReturnsManage`.
- Application `Features/AfterSales/AfterSalesFeature.cs`: approve, reject, receive, inspect, cancel, ship handlers; `Features/Support/SupportFeature.cs`: scoped idempotency + hash, mark-read handler.
- API `Controllers/AfterSalesControllers.cs`: 7 new routes.
- Store port/store/mapping/migration/designer/snapshot: scoped key index `ux_messages_sender_client_key`, `request_hash` column.
- Tests `S11/Database/AfterSalesConcurrencyTests.cs`: 12 proofs; guards `S1/SchemaAndRoutesTests.cs` 160 routes; `database-test-baseline.txt` 126 → 132.
- Handoff `docs/handoff/phase-6-s11-implementation.md`, README row 6.13, progress log.

21 S11 routes (160 total): 14 slice routes + `POST /returns/{id}/cancel`, `POST /returns/{id}/ship`, `POST /admin/returns/{id}/approve|reject|receive|inspect`, `POST /conversations/{id}/read`.

## 4. Decisions and defaults applied (owner decisions CLOSED)

1. Hardening is done now; S11 stays HARDENED until all items pass; S12 does not start first. **CLOSED**.
2. PA-42…PA-46 included; money movement gated (`403 POLICY_TBD` while OD-01/02/03/05 are open); no Refund row from return transitions; refund can never exceed captured amount. **CLOSED**.
3. Read route added: `POST /conversations/{id}/read`, row-locked, clears only caller's own counter. **CLOSED**.
4. Remote project untouched; migration kept local; owner applies later with runbook guard flag. **CLOSED**.
5. Review policy: immediate publish, configurable 30-day edit window (`AfterSales:ReviewEditWindowDays`); OD-04 open before launch; moderation is a launch blocker and PA-47…PA-50 not implemented. **CLOSED**.
- Migration rule: `git branch -r --contains cf4cd9a` is empty → migration NOT on remote; `20261219093949_AfterSalesAndSupport` edited in a new commit (with designer/snapshot) instead of adding another.
- Approved review moderation options (not implemented): (a) admin hide/restore with reason + audit, aggregates exclude hidden; (b) pre-moderation queue; (c) vendor dispute workflow. Recommended default: (a) — smallest, matches "hide, never delete" and keeps published reviews immediate.
- Ticket moderation options (not implemented): staff queue via existing `GET /support/tickets` (staff/admin already see all), plus admin assign/close with audit/reason. Recommended default: add assign and close with audit when PA-47/PA-48 are accepted.
- Return window default 14 days, review edit 30 days, duplicate ticket 300 s, duplicate message 2 s — all config (`AfterSales:*`), never hardcoded.
- Message key: scoped to `(conversation_id, sender_user_id, client_key)`; hash = SHA-256 of body + internal flag; same key with different payload → `409 CONFLICT`.
- Text: up to 5000 Unicode code points; control chars rejected except newline/CR/tab; U+202A..U+202E and U+2066..U+2069 rejected; U+200C/U+200D allowed; `<`+`>` rejected, output HTML-escaped.

## 5. Open decisions and launch blockers

Open: OD-01, OD-02, OD-04, OD-05, OD-25, OD-30, OD-44.

Launch blockers recorded: upload 503 (OD-25) blocks return evidence, support attachments and documents; review moderation missing (PA-50 hide/restore); return refunds gated (inspection acceptance returns `403 POLICY_TBD`); consultations have no admin/provider routes (S13); vendor, provider and support notifications incomplete; offer PDF has no Arabic; pinned packages receive no security patches; rate limits verified only locally (forwarded headers behind a proxy are not validated); production apply pending (owner applies S11 migration later with `SOUQ_ALLOW_REMOTE_MIGRATE=yes` in one shell); return window and warranty rules may be affected by consumer-protection law (owner should consult a lawyer).

## 6. Verified repository state

All database commands printed `LOCAL` after an effective-host check. No `.env` opened. No remote database contacted.

- Fresh disposable PostgreSQL 16.4 at 127.0.0.1:55434 (`s11h`): migrations applied from zero, folder count 15, 78 tables including history, 77 application tables with RLS.
- Baseline before changes: **527/527 (401 non-db + 126 db)**, build 0/0, model clean.
- After hardening part 1 (`ac9912e`): build **0 warnings / 0 errors**; full suite **533/533 (401 non-db + 132 db)**; S11 database filter **12/12**; `has-pending-model-changes` clean.
- Worktree builds/tests (temporary worktrees, then removed): `cf4cd9a` 0/0 + 527/527; `af5d023` 0/0 + 527/527; `ac9912e` 0/0 + 533/533.
- Fingerprints on local database: S10 **128 parts, md5 `cb67929cecd6010e8a966de8641e3023`** (unchanged); S11 after schema change **188 parts, md5 `a52c13016cd873d6ba3470e8cb2e3bb7`** (before schema change 187 parts `c208ccadb391bdb86abd503241fe9776`). Both files include a per-row query ordered by `collate "C"` for diffing.
- `database-test-baseline.txt`: 126 → 132; `.github/workflows/api.yml` unchanged (reads the file; exact match still applies). GitHub Actions **not** run for S11.
- Soak passed: S11 database tests ×100 (100/100), full suite ×5 (533/533 each), single-CPU once (533/533), `SOAK DONE fail=0`, no failure logs, no sleeps.
- Final gate: `dotnet build -c Release` 0 warnings / 0 errors; full suite twice 533/533; model clean.

### NOT verified / not run

- HTTP-level tests against real PostgreSQL for all 21 S11 routes (401, 403, 404, roles, body ids, response-equals-database, 429) and the meta-test.
- Authorization sweep over 160 routes.
- Mutation proofs for S11 protections.
- Real-API smoke.
- Mechanical coverage re-run (registry rows/entities).
- GitHub Actions.

## 7. Constraints and guardrails for the next agent

- Do not touch `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`; never open `.env`; never contact real Supabase; `Souq-Smart-S5-Continuation-Handoff.md` stays untracked; no push/merge/history rewrite; never claim CI passed.
- Disposable local PostgreSQL only, host checked inside every database command (`LOCAL`/`REMOTE`); remote apply only by the owner with `SOUQ_ALLOW_REMOTE_MIGRATE=yes`.
- Keep database-clock decisions, row locks, RLS in the same migration, config-driven rate limits and windows, INV-60/61/63/64/65, RACE-15.
- Migration is local only; before any remote apply run `docs/database/s11-fingerprint.sql` in the Supabase SQL Editor and compare 188 parts / `a52c13016cd873d6ba3470e8cb2e3bb7` (the owner does this; the agent never connects).
- Money movement stays gated until OD-01/02/03/05 close; never create a Refund row from a return transition; never hard-delete a review or message.

## 8. Explicitly not done / divergences

- **Status remains HARDENED**: HTTP tests, sweep, mutation proofs, smoke, coverage measurement and CI are not done.
- PA-47…PA-50 not implemented (owner decision 5 and accepted scope); PA-49's read route was accepted separately by owner decision 3.
- Return routes are `/admin/returns/...` admin-only for approve/reject/receive/inspect; vendor read of `GET /returns/{id}` uses company membership; no vendor decision route exists in the accepted contract.
- Conversation participants remain columns on `conversations`; no participant table.
- Tickets are owner or staff/admin visible; staff/admin cannot create tickets (403); vendor other-company tickets are 404.
- Refund remains entity-only; return refund amount is computed from the order snapshot (INV-61) but no Refund row or payment movement occurs.
- Review aggregate update recomputes from Published rows; hidden status exists in the schema but no moderation route changes it.
- Message `Idempotency-Key` replay returns 200 with the existing message; same key + different payload returns 409 CONFLICT.
- Support ticket GET does not mutate read state; only the read route clears a counter.
- Upload remains 503 (OD-25); tests seed file rows directly.

## 9. Next phase — first actions (finish S11 hardening; do not start S12)

1. Add HTTP tests against real local PostgreSQL for all 21 S11 routes and the meta-test that fails when a served S11 route lacks coverage; include 401/403/404, Staff/admin, body ids, response-equality, 429 per bucket.
2. Extend the authorization sweep table over all 160 routes; failing test first for any hole.
3. Run mutation proofs for every S11 protection (disable → named test fails → restore → passes) and record the table.
4. Run the real-API smoke script on a fresh disposable database (redacted output); fix any defect test-first.
5. Re-run mechanical coverage from OpenAPI + `docs/api/endpoint-registry.md` and the 74-entity mapping; produce the per-entity table.
6. Complete the soak results, update guards/baseline/CI gate if counts change, set S11 to COMPLETE only when every item is proven, then update README row and this handoff.

## 10. Handoff acceptance checklist

- [x] Owner decisions 1–5 recorded as CLOSED.
- [x] Migration rule checked; migration edited in place only because not on remote; model clean; RLS kept.
- [x] Fingerprint fix (collate "C") and S11 fingerprint with per-row query; local results recorded.
- [x] PA-42…PA-46 routes implemented via single conditional transition, DB clock, audit, permissions, money gated.
- [x] Read route added, row-locked, caller-only counter cleared.
- [x] Message key scoped to (conversation, sender) + payload hash; text safety rules and proofs added.
- [x] Small commits made; each commit built and tested in a temporary worktree.
- [~] Soak started; result recorded in progress log.
- [ ] HTTP tests + meta-test, sweep extension, mutation proofs, real-API smoke, mechanical coverage.
- [ ] CI not claimed; owner applies remote migration later.
- [x] No `.env`, no remote contact, no push/merge/history rewrite, no changes outside allowed paths.

### Blocking questions (≤ 3; recommended answers)

1. Next hardening pass may take many hours (HTTP tests on real PostgreSQL, sweep over 160 routes, mutation proofs, smoke, 100-run soak). Continue with that in the next session before S12? Recommended: yes; S11 stays HARDENED until those pass.
2. Ticket moderation PA-47/PA-48 and review hide PA-50: keep out of S11 and treat as launch blockers, or accept PA-48/PA-50 with audit + reason? Recommended: keep out of S11; record as launch blockers with the recommended defaults in §4.
3. Remote S11 migration: keep local until hardening is COMPLETE, then owner applies deliberately with runbook and fingerprint check? Recommended: yes.
