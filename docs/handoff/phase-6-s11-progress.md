# S11 progress log

Status: **HARDENED** (not complete). Branch `backend-implementation`. No push, no merge, no history rewrite. No commit yet at first write.

## Baseline (fresh disposable PostgreSQL 16.4 at 127.0.0.1:55434, database `s11baseline`)

- Before changes: 14 migrations, 71 tables (70 + history), 139 routes, build 0 warnings / 0 errors, 401 non-database + 120 database = 521 tests green, model clean, RLS on every table.
- After S11 migration: 15 migrations (last `20261219093949_AfterSalesAndSupport`), 78 tables (77 application + history), 153 routes, 77/77 tables with RLS, model clean. Build 0/0. Tests: 527/527 (401 non-database + 126 database) on local PostgreSQL. `database-test-baseline.txt` 120 → 126.
- S10 fingerprint (`docs/database/s10-fingerprint.sql`) on the local disposable database before S11 changes: **parts = 128, md5 = cb67929cecd6010e8a966de8641e3023**.

## S10 sweep notes (recorded, no behaviour changed)

Vendor-offer registry rows with a different served shape (2): `POST /vendor/offers` is served as `POST /vendor/products/{productId}/offers`; `DELETE /vendor/offers/{id}` is served as `POST /vendor/offers/{offerId}/archive`. Recommendation: document the divergence (the nested create and archive action match the accepted S5 contract); do not rename in S11.

23 served routes outside the registry shape:
- Proposed additions accepted earlier (21): 6 brand/category request decision routes, `GET /admin/installations`, `POST /admin/installations/{id}/assign`, `POST /admin/quotations/{id}/assign`, 3 2FA setup/recovery routes (`/auth/2fa/setup`, `/auth/2fa/enable`, `/auth/recover-2fa`), 3 file routes (`/files/uploads`, `/files/uploads/{id}/complete`, `/files/{id}`), `POST /admin/payments/{id}/confirm`, 4 provider installation routes, `POST /vendor/application/reopen`. Recommendation: match the registry by adding these rows to the registry (they are accepted proposals with contracts).
- Shape differences (2): nested vendor-offer create and archive action above. Recommendation: document the divergence.

## Plan (exact paths)

- MODIFY `apps/api/src/Core/SouqSmart.Domain/Enums/AfterSalesEnums.cs` (CREATE), `Entities/AfterSales.cs` (CREATE), `Localization/ErrorCodes.cs`, `Security/Permissions.cs` — S11 enums, 7 entities, error codes and permissions.
- CREATE `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Configurations/AfterSalesConfigurations.cs`, `Configuration/AfterSalesSettings.cs`, `Stores/AfterSalesStore.cs`; MODIFY `Persistence/SouqSmartDbContext.cs`, `DependencyInjection.cs`, migration `20261219093949_AfterSalesAndSupport` (generated + sequences + RLS).
- CREATE `apps/api/src/Core/SouqSmart.Application/Common/Abstractions/IAfterSalesStore.cs`, `Features/AfterSales/AfterSalesFeature.cs`, `Features/Support/SupportFeature.cs`.
- CREATE `apps/api/src/Presentation/SouqSmart.API/Controllers/AfterSalesControllers.cs`; MODIFY rate limiting, `appsettings.json`.
- MODIFY guards: `tests/.../S1/SchemaAndRoutesTests.cs`, S2/S3/S4 DB migration-count tests, `database-test-baseline.txt`.
- CREATE `tests/.../S11/Database/AfterSalesConcurrencyTests.cs`.
- CREATE `docs/database/s10-fingerprint.sql`, `docs/handoff/phase-6-s11-progress.md`, `docs/handoff/phase-6-s11-implementation.md`; MODIFY `docs/handoff/README.md`.

## What is done

- 7 tables in one migration with RLS, 2 sequences (`return_numbers`, `support_ticket_numbers`), checks, partial unique review per order item, unique message idempotency key per conversation.
- 14 routes: returns create/detail, warranties list, reviews create/edit + product/company public lists, support tickets list/create/detail, conversations list/start/messages list/send.
- Database clock for all decisions; order item row locks for return quantity; conditional return transition; review eligibility + aggregate recompute; conversation row lock + atomic unread counters; idempotency key + duplicate-message 429; internal notes staff-only; HTML tags rejected and output escaped; rate-limit buckets `SupportTicketCreate` and `MessageWrite`; config `AfterSales:*`.
- 6 PostgreSQL proof tests pass on local PG.

## Remaining (HARDENED, not complete)

- No HTTP-level S11 tests (401/403/404/role matrix/body ids/response equality/429 per route), no in-memory store for HTTP host, no sweep-table extension.
- No mutation proofs for S11 protections; no real-API smoke; no 100-run soak / 5 full runs / single-CPU run.
- No worktree build/test of the commit; branch stays unpushed.
- Return decision/inspection routes (PA-42…PA-46), support moderation (`PATCH /admin/support/tickets/:id` PA-48, `POST /admin/reviews/:id/hide` PA-50), read-receipt route (PA-49) are not implemented (not in the 14-route S11 slice section).
- Known gaps: `Conversation.AcceptMessage` customer staff-thread read counter not decremented (no read route in slice); ticket `GET` does not mark read; vendor ticket visibility is owner-only; review edit uses `CreatedAt` for the configurable window.
