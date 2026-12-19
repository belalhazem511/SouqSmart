# S11 hardening progress log

Status: **HARDENED** (hardening in progress). Branch `backend-implementation`. No push, no merge, no history rewrite.
No `.env` opened. No remote database contacted. All database commands printed `LOCAL` before running.

## Decisions closed (from the owner, 2026-12-19)

1. Finish hardening now; S11 stays HARDENED until every item passes; S12 does not start before that. **CLOSED**.
2. Return workflow routes PA-42…PA-46: INCLUDE decision and inspection steps (approve, reject, mark received, inspect, plus customer ship and cancel from the accepted set). Money movement stays gated: any route or transition that moves money answers 403 FEATURE_DISABLED or POLICY_TBD while OD-01/02/03/05 are open. A Refund row is never created by a return transition; a refund can never exceed the captured amount. **CLOSED**.
3. Conversation read route PA-49: ADD `POST /conversations/{id}/read`, race-safe, clears only the caller's own unread counter. **CLOSED**.
4. Remote project: do NOT apply or contact it from the agent. Keep the S11 migration local; the owner applies it later with the runbook guard flag. **CLOSED**.
5. Review policy: keep immediate publish and a configurable 30-day edit window (configuration, never hardcoded); policy stays open (OD-04) before launch. Review moderation is a launch blocker; PA-47…PA-50 are not accepted: record options and a recommended default, do not implement them. **CLOSED**.

## Step 0 — orientation and baseline (fresh disposable PostgreSQL 16.4 at 127.0.0.1:55434, database `s11h`, cluster temp `/tmp/s11h`)

- Migrations applied from zero: 15 (folder count 15). Tables: 78 including `__EFMigrationsHistory` (77 application). RLS off only on `__EFMigrationsHistory`; 77/77 application tables have RLS.
- Tests before changes: 527/527 passed (401 non-database + 126 database).
- Build: 0 warnings / 0 errors. `has-pending-model-changes`: no changes.
- Migration rule: `git branch -r --contains cf4cd9a` printed nothing → the S11 migration is NOT on the remote. Case: NOT on the remote, so `20261219093949_AfterSalesAndSupport`, its designer and the model snapshot may be modified in new commits (consistently), no history rewrite.
- PA-42…PA-46 (accepted, Phase 5): approve return; reject return with reason; inspect/approve inspection (`Received → Inspecting → RefundPending`, INV-61); customer cancel before shipment; customer record return shipment.
- PA-47…PA-50 (not accepted): staff ticket queue; admin ticket assign/reprioritise/resolve/close; `POST /conversations/:id/read` (owner decision 3 accepts this one route only); admin hide abusive review.

## Step 1 — fingerprint fix (commit 1)

- `docs/database/s10-fingerprint.sql` rewritten to order with `collate "C"`, plus a second read-only query that returns parts one per row ordered by `collate "C"`.
- `docs/database/s11-fingerprint.sql` created for `return_requests`, `return_items`, `warranties`, `reviews`, `support_tickets`, `conversations`, `messages`, same two queries.
- Local run before any schema change: S10 **128 parts, md5 `cb67929cecd6010e8a966de8641e3023`** (same as before); S11 **187 parts, md5 `c208ccadb391bdb86abd503241fe9776`**. Per-row files are 128 and 187 lines.

## Commit log

| # | Commit | Content | Worktree build |
|---|---|---|---|
| 1 | `af5d023` | fingerprint SQL + this progress log | pending |
| 2 | see git log | PA-42…PA-46 routes (approve/reject/receive/inspect/cancel/ship), read route, message key scope+hash, text safety, migration/index update, 6 new DB proofs, guards 160 routes, baseline 126→132 | pending |

## Step 2/3 — code changes (commit 2)

- Routes added (153 → 160): `POST /returns/{id}/cancel`, `POST /returns/{id}/ship` (customer, own), `POST /admin/returns/{id}/approve|reject|receive|inspect` (admin `admin.returns.manage`), `POST /conversations/{id}/read`.
- Return transitions use `TransitionReturnAsync` (single conditional update), DB clock, audit with actor and time. Ship does Approved→AwaitingShipment→InTransit in one transaction. Inspect accepting the condition answers `403 POLICY_TBD` (refund creation gated, INV-61; no Refund row); rejecting starts inspection then rejects. Money movement gated by OD-01/02/03/05.
- PA-47/48/50 not implemented: recorded options and recommended default in handoff (admin hide/restore with reason+audit; ticket assign/close with audit) — launch blocker.
- Message `Idempotency-Key` scoped to `(conversation_id, sender_user_id, client_key)`; new `request_hash` (SHA-256 of body + internal flag); same key + different payload → 409 CONFLICT; staff internal note + customer same key never collide or leak.
- Text safety: 5000 Unicode code points (not bytes; Arabic safe), reject control chars except `\n`/`\r`/`\t`, reject U+202A..U+202E and U+2066..U+2069, keep U+200C/U+200D, reject `<`+`>`, output HTML-escaped.
- Migration edited in place (case NOT on remote): `20261219093949_AfterSalesAndSupport` + designer + snapshot add `request_hash` and rename index to `ux_messages_sender_client_key`; local DB dropped and re-migrated; model clean.
- Read route locks the conversation row (`FOR UPDATE`) and clears only the caller's own counter.
- Tests: 12 S11 PostgreSQL proofs pass (6 original + 6 new); full suite **533/533 (401 + 132)**; build 0/0.
- NOT done yet: HTTP-level real-PostgreSQL tests and meta-test, sweep extension, mutation proofs, real-API smoke, soak, worktree verification of commit 1/2, mechanical coverage; owner questions recorded in handoff.
