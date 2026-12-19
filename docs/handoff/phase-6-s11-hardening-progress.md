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
| 1 | see below | fingerprint SQL + this progress log | pending |
