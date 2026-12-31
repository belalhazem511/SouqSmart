# Production Apply Runbook — Souq Smart Database Migrations

This runbook is for applying the EF Core migrations in this repository to the production
Supabase PostgreSQL project. It is based on a **completed rehearsal on a disposable, empty Supabase
test project on 2026-12-17** (PostgreSQL 17.12): all 13 migrations were applied, the API was
checked, and the test data was then removed (section 11). The rehearsal is finished. The test
project is not the production target and is no longer in the state it had during the rehearsal.
See the companion guide `docs/database/supabase-connection.md` for URL syntax, pooling settings and
troubleshooting.

**Test-project state (recorded 2026-12-18).** The test project has the 13 migrations from the
2026-12-17 rehearsal applied (the last one is `20261217125509_RevokePublicFunctionExecute`). In
addition, the S10 migration `20261217154900_InstallationAndConsultation` was applied to that test
project by a design-time command (a deviation recorded in `docs/handoff/phase-6-s10-implementation.md`
§6), so the test project now has 14 history rows. The test project is an authorized empty test
project, not production. **Never edit any applied migration** (including
`InstallationAndConsultation`): every later schema change is a new migration.

**Nothing in this runbook has been applied to production.** The test-project rehearsal is evidence
for the procedure, not a deployment.

## 0. Migration safety guard (added 2026-12-18)

- `dotnet ef` design-time commands and the `db:migrate*` scripts refuse a non-local database host.
  Only `127.0.0.1`, `localhost` and `::1` are local. This applies to every command that builds the
  design-time context (`database update`, `migrations list`, `migrations add`,
  `has-pending-model-changes`). Runtime `DATABASE_URL` behaviour of the API is unchanged.
- The refusal message names only the flag `SOUQ_ALLOW_REMOTE_MIGRATE`; it never prints a host, user
  or password.
- A deliberate remote apply needs the flag **in that one shell**:
  `SOUQ_ALLOW_REMOTE_MIGRATE=yes` (for example `SOUQ_ALLOW_REMOTE_MIGRATE=yes npx --yes pnpm@12.26.0 db:migrate`).
  Remove the flag (close that shell) immediately after the apply. Do not export it in a profile or
  a persistent user environment variable, and never leave `DIRECT_URL` or `DATABASE_URL` as
  persistent user environment variables. Pass them per shell or keep them in an untracked local
  `.env`.
- Before any database command, check the effective host from the process environment. Print only
  `LOCAL` or `REMOTE`; if it is `REMOTE`, stop unless the owner approved a remote apply for that
  shell.

## 1. Who runs it

- The **project owner** (or an operator the owner names in writing) runs these steps from a
  machine that can reach Supabase. An automated coding agent must not run them on production.
- The operator needs: Supabase Dashboard access (backups, PITR, API settings), the project's
  database password, and the session-pooler (or direct) URL for `DIRECT_URL`.
- Never paste connection strings, hosts, project refs or passwords into chat, tickets, logs or
  commits. Keep them in the deployment secret store or an untracked local `.env`.
- Keep `apps/api` out of frontend/package changes: this procedure touches the database and the
  API only.

## 2. Preconditions (all must be true before any change)

1. **Explicit owner approval** for this apply window. Record the date/time, the operator and the
   migration id currently in production.
2. **Target is the intended project.** Confirm the project ref in the Supabase Dashboard and the
   `DIRECT_URL`/`DATABASE_URL` values point to the same project. Do not print these values.
3. **Connections**
   - `DIRECT_URL`: session pooler (port 5432) or direct connection (port 5432). **Never** the
     transaction pooler (6543) for migrations.
   - `DATABASE_URL` (runtime): shared transaction pooler (port 6543) or session pooler (5432).
     On port 6543 or with `pgbouncer=true` the API sets `No Reset On Close=true` automatically
     (key/value strings must include it manually). See section 8.
   - TLS (`sslmode=require`) must be present. Optional `connect_timeout=10` is recommended for a
     cold or distant pooler (default is 5 s; the first cold `/api/v1/health/ready` measured 840 ms).
4. **Safety gate — know what is already there.** Run these read-only queries with `psql`
   (or the SQL editor) using the session pooler:
   ```sql
   SELECT c.relname
   FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
   WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p')
   ORDER BY c.relname;

   SELECT to_regclass('public."__EFMigrationsHistory"') AS history_table;
   ```
   - **First apply to an empty project:** expect no tables and `history_table` = null. If any table
     exists, STOP: it may be the wrong project. Report counts only.
   - **Later applies:** confirm `__EFMigrationsHistory` contains exactly the migrations already
     applied to production, in order, and nothing else. If it differs, STOP and investigate.
5. **Role and layout preconditions (from the 2026-12-17 rehearsal):**
   ```sql
   SELECT rolbypassrls, rolsuper, rolcreatedb, rolcreaterole
   FROM pg_roles WHERE rolname = current_user;
   SHOW search_path;
   SELECT has_database_privilege(current_database(), 'CREATE') AS db_create,
          has_schema_privilege('public', 'CREATE') AS public_create,
          has_schema_privilege('extensions', 'CREATE') AS extensions_create;
   ```
   Expected on Supabase: `rolbypassrls = true`, `rolsuper = false`, `search_path` =
   `"$user", public, extensions`, `extensions` schema exists, create privileges true. The API role
   must bypass RLS; otherwise every query returns zero rows.
6. **`pg_trgm` must be in `extensions` before the first migration.** A fresh hosted project does not
   have it. Run:
   ```sql
   CREATE EXTENSION IF NOT EXISTS pg_trgm WITH SCHEMA extensions;
   SELECT extversion, extnamespace::regnamespace FROM pg_extension WHERE extname = 'pg_trgm';
   ```
   Expect `1.6`, `extensions`. Without `WITH SCHEMA extensions` the extension lands in `public`
   (reproduced on PostgreSQL 16.4 with the same `search_path`). `CatalogCore` only runs
   `CREATE EXTENSION IF NOT EXISTS pg_trgm`, so it will not move a misplaced extension.
7. **Backup and point-in-time recovery (PITR) check.**
   - Open Supabase Dashboard → Database → Backups. Confirm the latest completed backup timestamp
     and record it in the change record.
   - Open Database → Backups → Point in Time Recovery (or Settings → Add-ons) and confirm PITR is
     enabled and the latest restorable time is shown. Record that time as the restore point.
   - If PITR is not enabled on the plan: take a manual backup/`pg_dump` snapshot now and record
     where it is stored and who can restore it. Do not proceed without a tested restore path.
   - For an empty first apply the risk is low; the checklist still applies because production data
     must be protected before later applies.
8. **Do not run the database test suite against the hosted project.** `PostgresFixture` creates and
   drops databases (`souqsmart_test_*`). Run tests on a disposable local PostgreSQL cluster (CI
   runs the database tests there; database-test baseline is enforced by the CI gate).
9. **Data API exposure check.** In Supabase Dashboard → Project Settings → API → Exposed schemas,
   confirm only `public` and `graphql_public` are exposed (not `extensions`). Keep the `anon` key
   public only; never use the `service_role` key in a client.

## 3. Migration rule (non-negotiable)

- **A migration is never edited once it has been applied to any database or pushed.** Fixes are
  new forward migrations (or a restore from backup if data is damaged).
- Migrations are forward-only in production. `Down` exists and is used only in an emergency
  rollback plan approved by the owner (section 6).
- Migrations run only through the repository script with `DIRECT_URL`; do not run hand-written DDL
  on production outside a reviewed migration.
- Every table-creating migration enables RLS on its tables and grants nothing to
  `anon`/`authenticated`/`PUBLIC`.

## 4. Exact commands

Run from the repository root on a clean checkout of the approved branch/commit.

```bash
# 1. Confirm the commit and that the working tree is clean
git status --short
git log -1 --oneline

# 2. Restore the pinned local .NET tools once
cd apps/api
dotnet tool restore

# 3. Check the migration list and confirm what will be applied
cd ..
npx --yes pnpm@12.26.0 db:migrate:status
#   or, when pnpm 12.26.0 is installed: pnpm db:migrate:status

# 4. Apply all pending migrations with DIRECT_URL (session pooler or direct)
npx --yes pnpm@12.26.0 db:migrate
#   or: pnpm db:migrate
```

Expected first-apply output: 14 migrations applied in order, ending with
`Applying migration '20261217154900_InstallationAndConsultation'. Done.` and exit code 0. The
script runs `dotnet ef database update --project src/Infrastructure/SouqSmart.Infrastructure
--startup-project src/Presentation/SouqSmart.API` and reads `DIRECT_URL` from the environment or
`apps/api/.env`. EF prints a harmless first `SELECT ... FROM "__EFMigrationsHistory"` error because
the table does not exist yet; it creates the table and continues. A remote host is refused unless
`SOUQ_ALLOW_REMOTE_MIGRATE=yes` is set for that one shell (section 0).

**Tests are not part of the production apply.** The full database suite is run locally/CI on a
disposable cluster before merge; see the repository quality gate.

## 5. Verification queries (run after the apply, read-only)

Use the session pooler (`DIRECT_URL`) or Supabase SQL editor. Expected results from the
2026-12-17 rehearsal are in the comments.

```sql
-- 1. Migration history
SELECT count(*) AS migrations FROM public."__EFMigrationsHistory";          -- 14
SELECT max("MigrationId") AS last_migration FROM public."__EFMigrationsHistory";
-- 20261217154900_InstallationAndConsultation

-- 2. Tables: 70 application tables + __EFMigrationsHistory = 71
SELECT count(*) AS public_tables
FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p');                     -- 71
SELECT to_regclass('public."__EFMigrationsHistory"') IS NOT NULL AS has_history;

-- 3. RLS guard: must return zero rows (the RowLevelSecurityTests query)
SELECT c.relname AS missing_rls
FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p') AND NOT c.relrowsecurity;
-- (no rows; 2026-12-18 local check: 71 of 71 with RLS on, 0 policies)

-- 4. anon/authenticated privileges: all must return zero rows
SELECT c.relname, p.priv
FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
CROSS JOIN (VALUES ('SELECT'), ('INSERT'), ('UPDATE'), ('DELETE'), ('TRUNCATE'), ('REFERENCES'), ('TRIGGER')) p(priv)
WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p')
  AND has_table_privilege('anon', c.oid, p.priv);                           -- (no rows)

SELECT c.relname, p.priv
FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
CROSS JOIN (VALUES ('SELECT'), ('INSERT'), ('UPDATE'), ('DELETE'), ('TRUNCATE'), ('REFERENCES'), ('TRIGGER')) p(priv)
WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p')
  AND has_table_privilege('authenticated', c.oid, p.priv);                  -- (no rows)

SELECT c.relname, p.priv
FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
CROSS JOIN (VALUES ('USAGE'), ('SELECT'), ('UPDATE')) p(priv)
WHERE n.nspname = 'public' AND c.relkind = 'S'
  AND (has_sequence_privilege('anon', c.oid, p.priv)
       OR has_sequence_privilege('authenticated', c.oid, p.priv));          -- (no rows)

SELECT p.proname, r.rolname AS grantee
FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace
CROSS JOIN LATERAL aclexplode(coalesce(p.proacl, acldefault('f', p.proowner))) a
LEFT JOIN pg_roles r ON r.oid = a.grantee
WHERE n.nspname = 'public' AND p.prokind = 'f' AND a.privilege_type = 'EXECUTE'
  AND (a.grantee = 0 OR r.rolname IN ('anon', 'authenticated'));            -- (no rows)

-- 5. pg_trgm and the trigram indexes: 1.6 in extensions; 3 valid GIN indexes
SELECT extversion, extnamespace::regnamespace FROM pg_extension WHERE extname = 'pg_trgm';
SELECT idx.relname, t.relname AS table_name, i.indisvalid
FROM pg_index i JOIN pg_class idx ON idx.oid = i.indexrelid
JOIN pg_class t ON t.oid = i.indrelid
JOIN pg_namespace n ON n.oid = t.relnamespace
JOIN pg_am am ON am.oid = idx.relam
WHERE n.nspname = 'public' AND am.amname = 'gin'
  AND pg_get_indexdef(i.indexrelid) ILIKE '%gin_trgm_ops%'
ORDER BY idx.relname;
-- ix_brands_search_text_trgm (brands) true
-- ix_categories_search_text_trgm (categories) true
-- ix_products_search_text_trgm (products) true

-- 6. Unique / partial unique indexes (2026-12-18 local check: 150 unique, 31 partial, 0 invalid)
SELECT idx.relname, pg_get_indexdef(i.indexrelid) AS definition
FROM pg_index i JOIN pg_class idx ON idx.oid = i.indexrelid
JOIN pg_namespace n ON n.oid = idx.relnamespace
WHERE n.nspname = 'public' AND idx.relname IN (
  'ux_quotation_offers_one_accepted', 'ux_product_variants_default',
  'ux_product_media_primary', 'ix_product_variants_barcode',
  'ux_installation_requests_open_item_set')
ORDER BY idx.relname;

-- 6b. S10 migration presence (owner runs this on the test project to confirm the deviation)
SELECT count(*) AS s10_tables
FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p')
  AND c.relname IN ('service_providers', 'installation_requests',
                    'installation_appointments', 'consultation_requests');      -- 4
SELECT count(*) AS s10_rls_on
FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p') AND c.relrowsecurity
  AND c.relname IN ('service_providers', 'installation_requests',
                    'installation_appointments', 'consultation_requests');      -- 4
SELECT count(*) AS s10_sequences
FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
WHERE n.nspname = 'public' AND c.relkind = 'S'
  AND c.relname IN ('installation_request_numbers', 'consultation_request_numbers'); -- 2
SELECT to_regclass('public.ux_installation_requests_open_item_set') IS NOT NULL AS has_partial_unique; -- true
SELECT count(*) AS invalid_indexes
FROM pg_index i JOIN pg_class idx ON idx.oid = i.indexrelid
JOIN pg_namespace n ON n.oid = idx.relnamespace
WHERE n.nspname = 'public' AND NOT i.indisvalid;                            -- 0

-- 7. Catalog SQL functions work (read-only calls)
SELECT catalog_attribute_numeric('{"power":"12.5"}'::jsonb, 'power');        -- 12.5
SELECT catalog_attribute_text('{"color":"red"}'::jsonb, 'color');          -- red
SELECT catalog_uuid_after('ffffffff-ffff-ffff-ffff-ffffffffffff',
                          '00000000-0000-0000-0000-000000000000');          -- true
SELECT catalog_category_visible('00000000-0000-0000-0000-000000000000');   -- false

-- 8. Append-only trigger exists and is enabled ('O')
SELECT t.tgname, t.tgenabled, pg_get_triggerdef(t.oid)
FROM pg_trigger t JOIN pg_class c ON c.oid = t.tgrelid
JOIN pg_namespace n ON n.oid = c.relnamespace
WHERE n.nspname = 'public' AND c.relname = 'inventory_transactions'
  AND NOT t.tgisinternal;
-- trg_inventory_transactions_append_only | O | BEFORE DELETE OR UPDATE ... FOR EACH ROW
-- On a scratch/test database, UPDATE and DELETE on inventory_transactions fail with
-- "inventory_transactions is an append-only ledger". Do not test this in production.
```

## 6. Runtime checks (after the apply, with `DATABASE_URL`)

Start the API against production with `DATABASE_URL` (transaction pooler, port 6543, or the
session pooler). Do not enable `Auth:LogVerificationCodes` in Production (startup refuses it).

```bash
curl -sS -i "${API_BASE}/api/v1/health"
# 200 {"status":"ok"}

curl -sS -i "${API_BASE}/api/v1/health/ready"
# 200 {"status":"ready","checks":{"database":"connected"}}
```

Then, without seeding production data, confirm:

- `GET /api/v1/products` and `GET /api/v1/search?q=<known term>` return 200 and expected rows.
- A real user can register, receive a verification code (real delivery adapter; the log adapter
  does not print codes in Production), verify and log in.
- One authenticated write works through the transaction pooler (the API uses
  `pg_advisory_xact_lock` inside transactions; observed in the rehearsal with add-to-cart and a
  quotation create with an `Idempotency-Key` replayed with the same id).
- Watch the API logs for 5xx errors, Npgsql `Exception while reading from stream`, or
  `/health/ready` returning 503 after ~30 s. That pattern means the transaction-pooler URL is
  missing `No Reset On Close=true` (URLs on 6543/pgbouncer=true get it automatically; add it
  manually to key/value connection strings).

**Observed in the 2026-12-17 rehearsal (test project, cleaned up afterwards):** health 200 at
6.5 s from process spawn; first
`/health/ready` 200 in 840 ms; warm p50/p95 — health 2/4 ms, ready 77/87 ms, products 612/655 ms,
search 1065/1090 ms; register 201, verification code from the development log, verify-email 200,
login 200, add-to-cart 200, quotation create 201 (transaction + advisory lock) and replay 201 with
the same id.

## 7. Data API check with the `anon` key (owner runs this)

The application tables must not be readable with the project's auto-generated Data API and the
public `anon` key. Run this yourself; never paste keys into chat or commits:

```bash
curl -sS -i "https://<PROJECT-REF>.supabase.co/rest/v1/products?select=*" \
  -H "apikey: <ANON_KEY>" \
  -H "Authorization: Bearer <ANON_KEY>"
```

Expected: an empty JSON array `[]` or a permission error (HTTP 401/403, Postgres code `42501`,
"permission denied for table products"). A 200 with application rows is a security incident:
enable/verify RLS and revoke `anon` privileges immediately. Also check that the same call for
`rpc/catalog_attribute_numeric` is refused after migration `RevokePublicFunctionExecute`.

## 8. Connection notes for the running API

- Use `DATABASE_URL` on the transaction pooler (6543) or session pooler (5432). The transaction
  pooler is the runtime path tested in the rehearsal; the session pooler is the
  simpler fallback for a long-running backend on IPv4.
- `No Reset On Close=true` is applied automatically for URLs on port 6543 or with
  `pgbouncer=true`. Npgsql otherwise sends `DISCARD ALL` when it reuses a pooled connection, and
  the transaction pooler does not run that reset as a transaction: during the rehearsal
  `/health/ready` answered 503 after ~32.8 s before this was fixed. Add `No Reset On Close=true` yourself if you
  use a key/value connection string.
- Keep `Max Auto Prepare=0` (default) and a modest `Maximum Pool Size`; do not use
  `Trust Server Certificate`.
- Keep the default 5 s connect timeout or set `connect_timeout=10` for cold/distant poolers. One
  rehearsal probe connection attempt hit the 5 s timeout once, then recovered; the measured cold
  readiness in the rehearsal was 840 ms.

## 9. Rollback plan

Decide before applying who may trigger a rollback and how long it may take.

1. **Stop traffic / stop the API** if the schema change causes errors.
2. **Preferred: forward fix.** Because an applied migration is never edited, write a new migration
   that reverses the faulty change, review it and apply it through the same procedure. This keeps
   history consistent.
3. **Immediate rollback to the previous migration (approved by the owner only):** each migration
   has a `Down`. Record the previous migration id first. For the latest migration the command is:
   ```bash
   # DIRECT_URL must be the session pooler or direct connection (never 6543)
   cd apps/api
   dotnet ef database update 20261217125509_RevokePublicFunctionExecute \
     --project src/Infrastructure/SouqSmart.Infrastructure \
     --startup-project src/Presentation/SouqSmart.API
   ```
   (Check `pnpm db:migrate:status` first. This is destructive for data written under the new
   schema: `Down` for a new table drops it.)
4. **Restore from backup / PITR.** Supabase Dashboard → Database → Backups → choose the restore
   point recorded in section 2.7. Restoring replaces the database state with the backup/PITR
   timestamp; any data written after that point is lost. Use this when a rollback would damage
   data or when a migration fails half-way. Never edit `__EFMigrationsHistory` by hand to fake a
   rollback.
5. **After a rollback or restore:** re-run the verification queries for the restored migration
   level, confirm `/api/v1/health/ready` is 200, and record what happened in the change record.
6. **If a migration fails while applying:** do not retry blindly and do not edit the database by
   hand. PostgreSQL DDL is transactional, so EF records a migration only when it succeeds. Check
   `SELECT "MigrationId" FROM public."__EFMigrationsHistory" ORDER BY 1;` and EF's error output
   (redact secrets). Reproduce on a disposable local PostgreSQL with the same layout
   (`extensions` schema, `search_path`, `pg_trgm` in `extensions`), fix with a new forward
   migration plus a test, then restore/retry through this runbook.

## 10. Record of the completed test-project rehearsal (2026-12-17)

This section is a historical record of a finished rehearsal, not the current state of the test
project. The schema, migration history, extension, RLS, privileges, trigger and the rows seeded by
migrations stayed in place. All rows created by the rehearsal were removed (section 11).

- Target: disposable empty Supabase test project, PostgreSQL 17.12, `public` empty before apply.
- Pre-apply: role `postgres` with `rolbypassrls=true`, `CREATE` on database/public/extensions,
  `search_path = "$user", public, extensions`; `pg_trgm` absent, installed as
  `CREATE EXTENSION IF NOT EXISTS pg_trgm WITH SCHEMA extensions;` (1.6 in `extensions`).
- Applied via `npx --yes pnpm@12.26.0 db:migrate` with `DIRECT_URL` (session pooler): 13 migrations
  (12 existing + new `RevokePublicFunctionExecute`), exit 0.
- Later, on 2026-12-18, the S10 migration `20261217154900_InstallationAndConsultation` was applied
  to the same test project by a design-time command that loaded `.env` (see the S10 handoff §6).
  This made 14 history rows on the test project. It did not change the 2026-12-17 rehearsal record
  above. The migration and all other applied migrations must not be edited; owner verification SQL
  is in section 5 (including 6b).
- Rehearsal checks: 67 tables (66 + history), 13 history rows, RLS on 67/67, 0 policies, no
  `anon`/`authenticated` privileges on tables/sequences/functions, 3 valid trigram indexes,
  142 unique indexes (30 partial), append-only trigger blocks UPDATE/DELETE, catalog functions
  execute, RLS guard returns no rows.
- Two defects found and fixed forward in the same session:
  1. `anon`/`authenticated` could execute all 5 `public` functions via PostgreSQL's default
     `PUBLIC` EXECUTE grant → new migration `20261217125509_RevokePublicFunctionExecute` (never
     edit `EnableRowLevelSecurity`), plus a DB test in `RowLevelSecurityTests` and migration-count
     guards updated (database tests 104 → 105).
  2. API on the transaction pooler returned `/health/ready` 503 after ~32.8 s because Npgsql's
     pooled `DISCARD ALL` reset hung on the pooler → `DatabaseConnection` sets
     `No Reset On Close=true` for port 6543 / `pgbouncer=true`, with 4 unit tests (2 failed first).
     Full suite: 456/456 (105 database) on local PostgreSQL 16.4; Release build 0 warnings /
     0 errors; `has-pending-model-changes` clean.
- Runtime (through `DATABASE_URL` transaction pooler): health 200 at spawn + 6.5 s; first
  `/health/ready` 200 in 840 ms; warm p50/p95 as in section 6; register/verify/login, add-to-cart,
  quotation create with transaction + `pg_advisory_xact_lock`, idempotent replay same id.
- Not verified: the Data API `anon` curl (owner runs it; no anon key was used or stored), backups
  and PITR (dashboard action by the owner), and GitHub Actions CI.
- Cleanup: all seeded smoke rows and runtime smoke rows were removed from the test project
  (section 11). No production project was contacted.

## 11. Cleanup procedure after a test-project rehearsal

This is the procedure used on 2026-12-17 to remove the rehearsal data from the disposable test
project. It is for a test project only. Never run it on production.

**Keep:** all application tables (70 after S10), `__EFMigrationsHistory` (14 rows after the S10
migration; 13 rows during the 2026-12-17 rehearsal), the `pg_trgm` extension in `extensions`, RLS
and privileges, the append-only trigger, and the rows inserted by migrations (`roles`: 7 rows,
`company_types`: 4 rows). Do not delete from `roles` or `company_types`.

**Remove:** rows created by the rehearsal:

- the seeded smoke rows with fixed ids: category `11111111-1111-1111-1111-111111111111`, brand
  `22222222-2222-2222-2222-222222222222`, company `33333333-3333-3333-3333-333333333333`, product
  `44444444-4444-4444-4444-444444444444`, variant `55555555-5555-5555-5555-555555555555`, offer
  `66666666-6666-6666-6666-666666666666`, inventory `77777777-7777-7777-7777-777777777777`,
  inventory transaction `88888888-8888-8888-8888-888888888888`, property type
  `99999999-9999-9999-9999-999999999999`, room type `aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa`;
- the rows created by the runtime smoke test: the registered user account and its profile, token
  and session rows, the cart and cart items, the quotation request and its child rows, and the
  idempotency keys.

Steps (session pooler or direct connection, as the table owner `postgres`):

1. Confirm the target is the test project before running any delete. Record counts, never secrets.
2. Delete the runtime smoke rows and the seeded smoke rows in child-to-parent order (row-level
   deletes of the known test ids; check foreign keys). The inventory transaction is special: the
   append-only trigger blocks `DELETE`.
3. Delete the test inventory transaction row with the trigger disabled inside the same transaction
   as the owner, then enable it again before commit:
   ```sql
   BEGIN;
   ALTER TABLE public.inventory_transactions
     DISABLE TRIGGER trg_inventory_transactions_append_only;
   DELETE FROM public.inventory_transactions
     WHERE id = '88888888-8888-8888-8888-888888888888';
   ALTER TABLE public.inventory_transactions
     ENABLE TRIGGER trg_inventory_transactions_append_only;
   COMMIT;
   ```
4. Reset the quotation number sequence, so the next quotation starts from 1 again:
   ```sql
   SELECT setval('public.quotation_numbers', 1, false);
   ```
5. Verify the cleanup (read-only):
   ```sql
   -- rows left in the affected tables: all must be 0
   SELECT 'quotations' AS check_name, count(*) FROM public.quotation_requests
   UNION ALL SELECT 'carts', count(*) FROM public.carts
   UNION ALL SELECT 'cart_items', count(*) FROM public.cart_items
   UNION ALL SELECT 'inventory_transactions', count(*) FROM public.inventory_transactions
   UNION ALL SELECT 'inventories', count(*) FROM public.inventories
   UNION ALL SELECT 'seller_offers', count(*) FROM public.seller_offers
   UNION ALL SELECT 'product_variants', count(*) FROM public.product_variants
   UNION ALL SELECT 'products', count(*) FROM public.products
   UNION ALL SELECT 'companies', count(*) FROM public.companies
   UNION ALL SELECT 'brands', count(*) FROM public.brands
   UNION ALL SELECT 'categories', count(*) FROM public.categories
   UNION ALL SELECT 'property_types', count(*) FROM public.property_types
   UNION ALL SELECT 'room_types', count(*) FROM public.room_types;

   -- append-only trigger is enabled again ('O')
   SELECT tgname, tgenabled FROM pg_trigger
   WHERE tgrelid = 'public.inventory_transactions'::regclass AND NOT tgisinternal;

   -- sequence starts again at 1
   SELECT last_value, is_called FROM public.quotation_numbers;

   -- schema and history are unchanged
   SELECT count(*) FROM public."__EFMigrationsHistory";          -- 14 (13 at the rehearsal + InstallationAndConsultation)
   SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
   WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p');       -- 71 (70 + history)
   ```
6. Re-run the RLS and privilege queries in section 5 if anything looks different. A failed cleanup
   must not leave the trigger disabled; check `tgenabled = 'O'` and re-enable it if needed.
7. If the test project is no longer needed, pause or delete it in the Supabase Dashboard. The
   rehearsal left it running with the empty schema in place.

Do not delete rows from `__EFMigrationsHistory` to reset the project. If the schema must be
removed, use `dotnet ef database update 0` with `DIRECT_URL`, then re-apply through section 4.

## 12. First-Admin bootstrap tool (run once, after the migrations)

This is the one-time operator step that creates the first Admin account. The tool is
`tools/Souq.AdminBootstrap` (not an API route, not referenced by any API project, not in publish
output or a Docker context). It creates one account through the domain code with the `Admin` role,
email marked verified (the operator controls the mailbox; recorded in the audit row), no 2FA
secret, and one audit row with actor `system:admin-bootstrap`, action `AdminBootstrapped` and the
new account id. It refuses if any account already has `Admin` or `SuperAdmin`, or if the email
already exists; it never grants Admin to an existing account and never resets a password.

**When:** after the migrations are applied and the API is deployed, before anyone tries to use an
admin route. Run it exactly once per environment. Never run it against a hosted database from an
agent or an automated script; the project owner (or an operator the owner names in writing) runs
it.

**Sequence (owner/operator, one shell):**

1. Apply the migrations through section 4 and confirm `/api/v1/health` and `/api/v1/health/ready`
   (section 6).
2. In that one shell only, set the connection variable the migrations use (`DIRECT_URL`) and
   `SOUQ_ADMIN_EMAIL` to the operator's own mailbox. Do not print these values and do not put them
   in a profile or persistent user environment.
   - **Local (`127.0.0.1`, `localhost`, `::1`):** no extra flag is needed.
   - **Remote (production):** add `SOUQ_ALLOW_REMOTE_MIGRATE=yes` to that shell. Start the tool
     from an interactive terminal; it asks for the confirmation word `REMOTE`. The flag without
     the interactive phrase is refused. A host that merely contains `localhost` elsewhere is not
     local. Refusals name only the flag and the word `REMOTE`, never a host, user or password.
3. Run the tool once: `dotnet tools/Souq.AdminBootstrap/bin/Release/net10.0/Souq.AdminBootstrap.dll`
   from the repository root. It reads the password from a hidden interactive prompt (entered
   twice). Non-interactive use may set `SOUQ_ADMIN_INITIAL_PASSWORD` only when the process is not
   attached to a terminal; the variable is cleared from memory after reading. Never pass the
   email or password as command-line arguments and never write them to a file, log, audit row,
   exception message or console output. The password follows the registration policy.
   - Exit `0`: `Admin created. Enrol 2FA through the API before using admin routes.`
   - Exit `2`: refused by a guard (an Admin already exists, the email exists, remote guard, or
     missing input); nothing was changed.
   - Exit `3`: validation error (weak password, mismatch, bad email).
   - Exit `1`: unexpected error; only the exception type is printed.
4. **Enrol 2FA immediately** through the real API: sign in, call `POST /api/v1/auth/2fa/setup`,
   store the secret in the operator's authenticator, call `POST /api/v1/auth/2fa/enable` with a
   code computed from the secret (and keep the recovery codes offline). Until enrolment finishes,
   the session is setup-only and every admin route answers its 2FA-required refusal (`403`).
   The tool never creates, prints or stores a 2FA secret.
5. Remove the flag and the variables from the shell (close the shell): remove
   `SOUQ_ALLOW_REMOTE_MIGRATE`, `SOUQ_ADMIN_EMAIL`, `SOUQ_ADMIN_INITIAL_PASSWORD`, `DIRECT_URL` and
   `DATABASE_URL` from the shell and from any shell profile. Never leave `SOUQ_ADMIN_*`,
   `SOUQ_ALLOW_REMOTE_MIGRATE` or `DIRECT_URL` set as persistent user environment variables.
6. Verify the audit row (read-only, counts/ids only, never print the email):
   ```sql
   SELECT count(*) AS bootstrap_rows
   FROM public.audit_logs
   WHERE action = 'AdminBootstrapped' AND actor_role = 'system:admin-bootstrap'; -- 1
   SELECT entity_type, action, actor_role, actor_user_id
   FROM public.audit_logs
   WHERE action = 'AdminBootstrapped';          -- UserAccount, AdminBootstrapped, system:admin-bootstrap, null
   SELECT count(*) AS admin_rows
   FROM public.user_roles ur JOIN public.roles r ON r.id = ur.role_id
   WHERE r.code IN ('Admin', 'SuperAdmin');     -- 1 (this bootstrap account)
   ```
   The `data` column records `emailVerified` and the operator-mailbox verification note, never the
   email, password or secret. The real-API smoke in `docs/handoff/admin-bootstrap-progress.md`
   shows the same sequence proven locally.

**Never:** run the tool a second time to "fix" a refusal, let an agent run it against a hosted
database, leave the flag or variables behind, or create further admins with it. Further admins
are a different feature (admin route, S13).
