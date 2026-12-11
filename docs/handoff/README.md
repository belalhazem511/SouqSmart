# Phase handoff index

Read this file **first** at the start of every phase, then open the newest handoff (bottom of the table). Each handoff is self-contained: an agent with no prior conversation must be able to continue from it alone.

## Index

| Phase | Handoff | Status | Date | Summary |
|---|---|---|---|---|
| 0 | [`phase-0-discovery.md`](phase-0-discovery.md) | COMPLETE | 2026-12-08 | Spec vs repo audit; 20 modules / 74 entities / 150 routes / 13 admin groups verified; 0 entities / 0 controllers / 0 migrations; OD-01…OD-40 register; risk register |
| 1 | [`phase-1-domain-model.md`](phase-1-domain-model.md) | COMPLETE | 2026-12-08 | Domain model for 74 spec + 7 proposed entities across 21 module docs; 14 status machines; invariants and 18 race protections; 81-entity→slice map; no code |
| 2 | [`phase-2-api-contract.md`](phase-2-api-contract.md) | COMPLETE | 2026-12-08 | Global API conventions; 150 spec routes documented exactly once across 11 module contracts; 13-group admin matrix; 62 proposed additions; filtering contract; route↔entity traceability (212 routes, 81 entities); 11 decision closures; no code |
| 3 | [`phase-3-architecture.md`](phase-3-architecture.md) | COMPLETE | 2026-12-08 | Layering, CQRS and transaction rules; OD-41 resolved (cookie session); reservation-expiry sweep; all 18 races specified; authorization model; integration reliability; OpenAPI 3.1 strategy; 14 ADRs; 13 ODs closed; 4 Phase-1 amendments recorded; no code |
| 4 | [`phase-4-implementation-plan.md`](phase-4-implementation-plan.md) | COMPLETE | 2026-12-08 | 13 slices replacing provisional S1…S10 (81 entities, 150 routes, 12 migrations); dependency DAG with reasons; migration sequence and rollback posture; 6 delivery waves, 13 feature flags, 12 risks; per-slice acceptance matrix; no code |
| 5 | [`phase-5-s1-implementation.md`](phase-5-s1-implementation.md) | COMPLETE | 2026-12-08 | A-1…A-9 decided (A-7 reservation lifecycle AM-01, A-9 Staff role AM-03); PA-55…PA-57 and 8 proposal groups accepted; **S1 implemented**: 12 tables, 1 migration, 22 routes, cookie sessions, CSRF, Staff permissions |
| 5.1 | [`phase-5-readiness.md`](phase-5-readiness.md) | COMPLETE | 2026-12-08 | Real PostgreSQL 16.4 verification (12 tables, indexes, checks, seed, idempotent re-run); 12 database integration tests; 2FA enrolment + replay fix; timing fix; **critical fix: authorization behavior was not registered**; 133/133 tests; 185 official routes |
| 5.2 | [`phase-5-s1-final-hardening.md`](phase-5-s1-final-hardening.md) | COMPLETE | 2026-12-08 | Rate limiting (token buckets, `429` + `Retry-After`); 2FA recovery codes (hashed, single use, new route, second S1 migration); Admin bootstrap runbook; CI PostgreSQL service with a mandatory database step; 154/154 tests; 186 official routes |
| 6 | [`phase-6-s2-implementation.md`](phase-6-s2-implementation.md) | COMPLETE | 2026-12-08 | **S2 implemented**: 7 company tables + `sessions.active_company_id` (migration `CompaniesAndMembership`), A-6 company context re-validated per request, 15 routes (38 total), vendor/admin/public/file surfaces; 202/202 tests (22 database), migration verified on disposable PostgreSQL 16.4, no model drift; CI configured but not run, storage fails closed (OD-25) |
| 6.1 | [`phase-6-s2-readiness-audit.md`](phase-6-s2-readiness-audit.md) | AUDIT COMPLETE | 2026-12-09 | S2 pre-S3 audit on `f317e03`: OD-25 architecture closed and vendor = deployment configuration (no superseding ADR); ADR-12 status table; CI gate now takes the expected database-test count from `database-test-baseline.txt` (22), fails on skipped/deleted/failed database tests and on an unreachable PostgreSQL; 22/22 database tests re-run on disposable PostgreSQL 16.4; S3 not started |
| 6.2 | [`phase-6-s3-implementation.md`](phase-6-s3-implementation.md) | COMPLETE | 2026-12-10 | **S3 implemented**: 8 catalog tables (migration `CatalogCore` with `pg_trgm` and four SQL functions), 10 public routes (48 total), attribute filters that match one variant (ADR-12 containment + numeric SQL function), cursor paging; 235/235 tests (29 database) on disposable PostgreSQL 16.4, no model drift; CI configured but not run |
| 6.3 | [`phase-6-s4-implementation.md`](phase-6-s4-implementation.md) | COMPLETE | 2026-12-10 | **S4 implemented**: 6 governance tables (migration `CatalogGovernance`), 17 routes (65 total), review with snapshot-hash approval, idempotent import confirm, brand/category request queues (PA-15…PA-20), compatibility `Unknown` default; 279/279 tests (36 database) on disposable PostgreSQL 16.4, no model drift; offer fields refused with `400 OFFERS_NOT_AVAILABLE` until S5; CI configured but not run |
| 6.4 | [`phase-6-s5-implementation.md`](phase-6-s5-implementation.md) | COMPLETE | 2026-12-11 | **S5 implemented across sessions**: Part A (RLS migration + guard, Supabase extension check on 16.4, rate limits with 429) and Part B (6 tables in one migration with RLS and the append-only ledger trigger, atomic stock store, 9 routes → 74 total / 40 tables / 7 migrations, catalogue price wiring, real offer writes on `POST`/`PATCH /vendor/products`). Two smoke-run defects fixed and covered (stale inventory response; expiry worker without a caller), verification-code logging refused in Production, access and response-equality tests added; 337/337 tests (58 database) twice on a fresh 16.4 cluster, extended smoke run green, no model drift. Debt: SQL seeding until OD-25, CI not run, nothing applied to Supabase, S6 not started |
| 6.5 | [`phase-6-s6-implementation.md`](phase-6-s6-implementation.md) | COMPLETE | 2026-12-11 | **S6 implemented** per the slice document: 5 tables in one migration with RLS (`CartWishlistAndCoupons`), 10 routes (`/cart` 7, `/wishlist` 3) → 84 total / 45 tables / 8 migrations, guest cart keyed by an httpOnly token hash, merge-once (RACE-16 proven with 20 parallel merges), one coupon per cart, owner-scoped wishlist, `cart-write` and `coupon-apply` buckets; 360/360 tests (65 database) twice on a fresh 16.4 cluster, smoke run green, no model drift. Checkout, orders, coupon redemption caps and order numbers are S7 and verified absent. Debt: coupon rule columns and the missing `coupon_usages.order_id` FK, wishlist `productCard`, SQL seeding, CI not run, nothing applied to Supabase |
New entries are appended at the **bottom**, never reordered or deleted.

## Required format (10 fixed sections)

1. **Phase identity and status** — phase number, name, status, date, branch, base commit, commits made, next phase.
2. **Objective and acceptance criteria** — what the phase had to achieve and whether each criterion is met.
3. **Deliverables produced** — exact repository-relative paths and what each contains.
4. **Decisions and defaults applied** — decision IDs, the chosen/defaulted answer, and whether it is final.
5. **Open decisions that gate the next phase** — decision IDs only, grouped by the phase they block.
6. **Verified repository state** — branch, HEAD, clean/dirty, build result, test counts, migrations, controllers, database state. Only what was actually run.
7. **Constraints and guardrails for the next agent** — secrets, protected paths, stack rules, quality gate, commit policy.
8. **Explicitly not done** — what the phase deliberately left out, to prevent false assumptions.
9. **Next phase — first actions** — ordered, concrete, file-level starting point.
10. **Handoff acceptance checklist** — ticked boxes proving the handoff is complete.

## Rules

- Never claim a check passed unless it was run in that phase; record the command and the result.
- Never write real credentials, project refs, hosts, passwords or connection strings. Use `<redacted>`.
- Keep the newest handoff at the bottom of the index; the "latest" is always the last row.
- If a phase is abandoned, add a row with status `ABANDONED` and a link to the reason — do not delete history.
