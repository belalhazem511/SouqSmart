# Supabase Connection — API Guide

The API uses **ASP.NET Core 10 + EF Core 10 + Npgsql** against **PostgreSQL**. Supabase is the
hosted PostgreSQL provider; nothing in the data access stack is Supabase-specific. This document
covers how `apps/api` turns `DATABASE_URL` and `DIRECT_URL` into an Npgsql connection string, which
Supabase endpoint to use, how to prepare a hosted project, and how to troubleshoot it.

**Test-project rehearsal completed on 2026-12-17.** On a disposable hosted Supabase test project
(PostgreSQL 17.12, empty `public` schema), all 13 migrations were applied from zero and the API was
run through the transaction pooler. The test data was then removed, leaving the schema and
migration history in place. The sections below record what that rehearsal showed; they are not a
description of the current state of any hosted project. A fresh database test suite was **not** run
on the hosted project, because that suite creates databases. The cleanup steps are in
`docs/database/production-apply-runbook.md`, section 11.

## Endpoints

Take the exact host, port and username from **Supabase Dashboard → Connect**. The pooler host
cannot be composed from the region name, and direct connections use a different username.

| Mode | URL shape | IP version | Use for |
|---|---|---|---|
| Direct | `postgresql://postgres:[YOUR-PASSWORD]@db.<project-ref>.supabase.co:5432/postgres` | IPv6 (IPv4 only with the paid add-on) | Long-running backend when IPv6 works; migrations |
| Shared session pooler | `postgresql://postgres.<project-ref>:[YOUR-PASSWORD]@<pooler-host>:5432/postgres` | IPv4 | **Default** for the API and for `dotnet ef` migrations |
| Shared transaction pooler | `postgresql://postgres.<project-ref>:[YOUR-PASSWORD]@<pooler-host>:6543/postgres` | IPv4 | Serverless/short-lived connections; never migrations |

The direct endpoint is IPv6-only on the free plan, which is why the session pooler is the default
recommendation: it works from IPv4-only networks, supports prepared statements, and keeps session
state.

### Which variable goes where

| Variable | Used by | Endpoint |
|---|---|---|
| `DATABASE_URL` | The running API (`SouqSmartDbContext`) | Transaction pooler (6543) or session pooler (5432) |
| `DIRECT_URL` | `dotnet ef` design-time factory only | Session pooler (5432) or direct connection |

`DIRECT_URL` is optional. When it is absent, `dotnet ef` falls back to `DATABASE_URL` and prints a
warning if that URL uses port 6543 or `pgbouncer=true`, because migrations rely on advisory locks
and session state that the transaction pooler does not preserve.

Both variables live in `apps/api/.env` (git-ignored). Local development:

```dotenv
DATABASE_URL=postgresql://postgres.<project-ref>:[YOUR-PASSWORD]@<pooler-host>:6543/postgres?sslmode=require
DIRECT_URL=postgresql://postgres.<project-ref>:[YOUR-PASSWORD]@<pooler-host>:5432/postgres?sslmode=require
```

Real environment variables always win over `.env` values (the loader never clobbers them), so
deployments should inject `DATABASE_URL` directly and omit the file.

## Migrations flow

> **Before the first apply to a hosted database:** read *Row Level Security*, *Extensions schema
> and search_path*, and the *Pre-apply checklist* below. The order there is mandatory. The full
> operator procedure is `docs/database/production-apply-runbook.md`.

```bash
cd apps/api
dotnet tool restore
```

From the repository root:

```bash
pnpm db:migrate        # dotnet ef database update, uses DIRECT_URL
pnpm db:migrate:add <Name>
pnpm db:migrate:status
```

If `pnpm` is not installed, use the pinned package-manager version through npx:

```bash
npx --yes pnpm@12.26.0 db:migrate
```

The scripts run `dotnet ef` from `apps/api` so the local tool manifest (`.config/dotnet-tools.json`)
is found. The design-time factory loads `apps/api/.env` itself, so no shell export is needed.

There are **13 migrations** (latest `20261217125509_RevokePublicFunctionExecute`). During the
2026-12-17 rehearsal, all 13 were applied from zero on the hosted PostgreSQL 17.12 test project with
`npx --yes pnpm@12.26.0 db:migrate` using `DIRECT_URL` (session pooler), exit 0.

## SSL

- Supabase expects TLS. Use `sslmode=require`.
- With no `sslmode` in the URL, hosts ending in `.supabase.com` or `.supabase.co` default to
  `SSL Mode=Require`; any explicit value always wins.
- `require` encrypts but does not verify the certificate (the same trade-off Supabase documents for
  `sslmode=require`). To verify, download the project's root certificate and use a key/value string
  with `SSL Mode=VerifyFull;Root Certificate=<path>`.
- Do not add `Trust Server Certificate`: in Npgsql 10 that parameter is obsolete and does nothing.

## Supported URL syntax

| Rule | Detail |
|---|---|
| Schemes | `postgres://` and `postgresql://` |
| Credentials delimiter | the **last** `@`; a literal `@`, `:`, `/`, `#`, `?` in the password is tolerated |
| Query delimiter | the last `?`, but only when the text after it contains `=`; otherwise the `?` is part of the database name |
| Percent escapes | decoded exactly once; `100%sure` stays `100%sure`, `%40` becomes `@` |
| `sslmode` | `disable`, `allow`, `prefer`, `require`, `verify-ca`, `verify-full` (case and hyphen/underscore insensitive) |
| `connect_timeout` | seconds, raises the default connect timeout |
| Unknown parameters | ignored (`pgbouncer=true` is a Prisma hint with no meaning for Npgsql, but it marks the URL as transaction-pooled) |
| Key/value strings | returned unchanged; no URL rules apply |

Percent-encode passwords where possible; the literal-character support above is best-effort. A
password containing `&`, `#`, `?` or a space should always be encoded; `@`, `:` and `/` are handled
by the parser but encoding them is still recommended.

## Timeouts and pooling

- Default connect `Timeout` is **5 seconds**, so `/api/v1/health/ready` fails quickly when the
  database is unreachable. Raise it per URL with `connect_timeout=<seconds>`; a cold pooler or a
  distant region may need 10–15. **Measured in the 2026-12-17 rehearsal:** the first `/api/v1/health/ready` after
  API start answered 200 in **840 ms** through the transaction pooler (well inside 5 s), and one
  probe connection attempt hit the 5 s connect timeout once before the next attempt succeeded.
  The measurement does not require raising the timeout; for production, `connect_timeout=10` is a
  reasonable safety margin for a cold or distant pooler.
- Keep the application-side `Maximum Pool Size` modest (a handful of connections) when using the
  shared poolers; Supabase limits how many clients each pooler accepts.
- Leave `Max Auto Prepare` at Npgsql's default `0`. The shared transaction pooler does not support
  prepared statements, and Npgsql does not pipeline by default either.
- **Transaction pooler requires `No Reset On Close=true`.** Npgsql resets a reused pooled connection
  with `DISCARD ALL`; the shared transaction pooler does not execute that reset as a transaction, so
  the first statement on a reused connection waits and times out. Observed in the 2026-12-17 rehearsal: with the
  Npgsql default, `/api/v1/health/ready` answered 503 after ~32.8 s, and a direct Npgsql probe
  failed 2 of 3 queries plus the transaction with `NpgsqlException: Exception while reading from
  stream`. With the reset disabled, 10 of 10 probe queries and a transaction with
  `pg_advisory_xact_lock` succeeded, and the API run passed. `DatabaseConnection` therefore sets
  `No Reset On Close=true` automatically when the URL uses port 6543 or carries `pgbouncer=true`.
  This is safe for this API because it keeps no session state on a connection: no `SET`, no
  temporary tables, and its advisory locks are transaction-scoped (`pg_advisory_xact_lock`).
  Session-pooler and direct URLs keep the normal reset. **Key/value connection strings are returned
  unchanged:** for a key/value string on the transaction pooler, add `No Reset On Close=true`
  yourself.
- Do not use a transaction-pooled URL for migrations. Use `DIRECT_URL` on the session pooler or the
  direct endpoint.

Warm latencies measured through the transaction pooler during the 2026-12-17 rehearsal from the test
machine (20 requests each): `/api/v1/health` p50 2 ms / p95 4 ms; `/api/v1/health/ready` p50 77 ms / p95 87 ms;
`GET /api/v1/products` p50 612 ms / p95 655 ms; `GET /api/v1/search?q=light` p50 1065 ms /
p95 1090 ms. The database work itself is tens of milliseconds; the larger figures are network
round trips to the hosted region.

## Row Level Security

**Every table in `public` has row level security enabled and no policies** (migration
`EnableRowLevelSecurity`, 2026-12-10, plus the RLS statements in every later migration). Supabase
exposes that schema through the Data API (PostgREST), so without RLS anyone holding the public
`anon` key could read or write the table directly and bypass every check this API performs. With
RLS on and no policy, `anon` and `authenticated` see nothing and write nothing.

Migration `EnableRowLevelSecurity` revokes privileges on the schema's tables, sequences and
functions from `anon` and `authenticated` when those roles exist (guarded, so a plain PostgreSQL
applies it too).

**Finding (2026-12-17): revoking from `anon` and `authenticated` is not enough for functions.**
PostgreSQL grants `EXECUTE` on every new function to `PUBLIC` by default, so after the first 12
migrations `anon` and `authenticated` could still execute all 5 functions in `public` (the 4
catalog functions and the append-only trigger function) through PostgREST RPC. Migration
`RevokePublicFunctionExecute` (2026-12-17) revokes `EXECUTE` from `PUBLIC`, `anon` and
`authenticated` on all functions in `public`, and records the rule in the default privileges for
future functions. After it, `has_function_privilege` for `anon` and `authenticated` is false for
every public function and no `PUBLIC` grant remains; the rehearsal query returned
`(none)` for tables, sequences and functions. Extension functions that live in the `extensions`
schema (for example `pg_trgm` functions) keep PostgreSQL's default `PUBLIC` grant; that schema is
not part of the Data API's exposed schemas (`public`, `graphql_public`) — confirm in the dashboard
that `extensions` is not exposed.

The API connects with a role that **bypasses** RLS: the table owner bypasses it by default, and on
Supabase the `postgres` role does. That is what makes the API the only way in — and it is a
pre-condition, not an assumption: verify it before applying (see the checklist below). If the API
role ever stops bypassing RLS, every query returns zero rows.

`RowLevelSecurityTests` fails when any table in `public` has `relrowsecurity = false` or when any
public function is executable by `PUBLIC`, `anon` or `authenticated`, so a new slice cannot forget
the rule.

**Convention for every new migration:** the migration that creates a table also enables RLS on it
(`ALTER TABLE … ENABLE ROW LEVEL SECURITY`) and grants nothing to `anon`/`authenticated`/`PUBLIC`.

## Extensions schema and search_path

The catalog depends on `pg_trgm` (trigram indexes, fuzzy search). On Supabase extensions usually
live in a schema named `extensions`, not in `public`, so `gin_trgm_ops` and the SQL functions
resolve only when that schema is on the role's `search_path`.

Verified on 2026-12-10 against a local PostgreSQL 16.4 laid out like Supabase: `pg_trgm` installed
into `extensions`, role `search_path = "$user", public, extensions`. All migrations applied from
zero and the database suite passed. The control run with `search_path = public` fails with
`operator class "gin_trgm_ops" does not exist`.

**Finding (2026-12-17): a fresh hosted Supabase project does not have `pg_trgm` installed.**
Inspection of the empty test project during the rehearsal showed `pg_trgm` available (default version 1.6,
`trusted = true`) and **absent** from `pg_extension`. The role's `search_path` was
`"$user", public, extensions`, the schema `extensions` existed, and the role was `postgres`
(`rolbypassrls = true`, `rolsuper = false`, `CREATE` on the database, `public` and `extensions`).
Because schema `"$user"` does not exist, `CREATE EXTENSION pg_trgm` without a schema target installs
into `public` — reproduced on local PostgreSQL 16.4 with the same search_path
(`extnamespace = public`). `CatalogCore` uses `CREATE EXTENSION IF NOT EXISTS pg_trgm`, so it does
**not** move or correct an absent extension.

**Therefore `pg_trgm` must be installed in `extensions` before the first migration:**

```sql
CREATE EXTENSION IF NOT EXISTS pg_trgm WITH SCHEMA extensions;
```

Rehearsal result: `pg_trgm 1.6 in schema extensions`, then all 13 migrations
applied and the three trigram GIN indexes (`ix_products_search_text_trgm`,
`ix_brands_search_text_trgm`, `ix_categories_search_text_trgm`) are valid. Reproduced locally:
with `WITH SCHEMA extensions` the extension lands in `extensions`.

## Pre-apply checklist (from the 2026-12-17 hosted test-project rehearsal)

Never run these steps without the owner's explicit approval. Run them on an empty project (or one
you have proved is the intended target); the complete operator procedure with rollback is
`docs/database/production-apply-runbook.md`.

1. **Safety gate — empty target.** Read-only, counts only:
   `SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace WHERE n.nspname = 'public' AND c.relkind IN ('r','p');`
   and `SELECT to_regclass('public."__EFMigrationsHistory"');`. Rehearsal: 0 tables, 0 views,
   0 sequences, 0 functions, no history table. If anything exists, STOP — it may be the wrong
   project.
2. **Role and RLS bypass.** In the rehearsal:
   `SELECT rolbypassrls, rolsuper, rolcreatedb, rolcreaterole FROM pg_roles WHERE rolname = current_user;`
   returned `true / false / true / true`; `has_database_privilege(current_database(), 'CREATE')`,
   `has_schema_privilege('public', 'CREATE')`, `has_schema_privilege('extensions', 'CREATE')` all
   true; `SHOW search_path;` returned `"$user", public, extensions`. `public` is owned by the
   Supabase admin role, not by `postgres`, so ownership of `public` is not what grants access.
3. **`pg_trgm` in `extensions` (before the first migration).** Run
   `CREATE EXTENSION IF NOT EXISTS pg_trgm WITH SCHEMA extensions;` and confirm
   `SELECT extversion, extnamespace::regnamespace FROM pg_extension WHERE extname = 'pg_trgm';`
   returns `1.6`, `extensions`. If the extension already exists in `public`, stop and ask the owner;
   do not move it inside a migration.
4. **Roles.** `anon` and `authenticated` exist on Supabase (observed in the rehearsal, both
   `rolbypassrls = false`).
   After the migrations, confirm they hold no privileges on tables, sequences and functions in
   `public` (queries in the runbook; observed `(none)` for all three after migration 13).
5. **Backup and restore point.** Take a database backup (Supabase Dashboard → Database → Backups or
   `pg_dump`) and check that point-in-time recovery (PITR) is enabled and the latest restorable time
   is recorded. Do not apply without a recorded restore point and a tested restore path.
6. **Rollback plan.** Each migration has a working `Down`. Record the previous migration id, so a
   rollback is `dotnet ef database update <previous>`; forward-only otherwise. The previous id for
   `20261217125509_RevokePublicFunctionExecute` is `20261216115345_Quotations`. A migration is
   never edited once applied or pushed: fix forward with a new migration, or restore from backup.
7. **Apply** from a machine that can reach the session pooler, with `DIRECT_URL` set:
   `npx --yes pnpm@12.26.0 db:migrate` (or `pnpm db:migrate`). Rehearsal: 13 migrations applied,
   exit 0. Never use the transaction pooler (6543) for migrations.
8. **Post-apply verification.** Run the queries in the runbook:
   - RLS guard: `SELECT relname FROM pg_class WHERE relnamespace = 'public'::regnamespace AND relkind = 'r' AND NOT relrowsecurity;`
     must return no rows (rehearsal: 67 of 67 tables with RLS, including `__EFMigrationsHistory`;
     0 policies).
   - Counts: 13 rows in `__EFMigrationsHistory`; 67 tables in `public` (66 application tables plus
     the history table).
   - Privileges: no rows for `anon` or `authenticated` on tables, sequences or functions;
     `aclexplode` on public functions shows no `PUBLIC` EXECUTE grant.
   - `pg_trgm` in `extensions`, 3 valid trigram GIN indexes.
   - Unique and partial unique indexes exist (142 unique indexes, 30 partial), including
     `ux_quotation_offers_one_accepted` on `quotation_offers (quotation_request_id) WHERE status = 'Accepted'`,
     `ux_product_variants_default`, `ux_product_media_primary`, `ix_product_variants_barcode`.
   - The four catalog SQL functions execute and return the expected values;
     `trg_inventory_transactions_append_only` is enabled and blocks `UPDATE` and `DELETE`
     (rehearsal: both statements failed with `inventory_transactions is an append-only ledger`).
9. **Runtime check** against the running API with `DATABASE_URL` (transaction pooler):
   `/api/v1/health` 200, `/api/v1/health/ready` 200 with `{"checks":{"database":"connected"}}`,
   catalog reads and search 200, register/verify/login, and an authenticated write. Observed in the
   2026-12-17 rehearsal on the test project (see the runbook section "Runtime checks").
10. **Do not run the database test suite on the hosted project.** It creates databases
    (`PostgresFixture` creates and drops `souqsmart_test_*`). Run it on a disposable local cluster.
    Never test the Data API with the `anon` key from this repository; the owner runs the curl check
    in the runbook, which must return empty or a permission error.

## Troubleshooting

| Symptom | Cause and fix |
|---|---|
| `DATABASE_URL is required` / `DIRECT_URL or DATABASE_URL is required` | `apps/api/.env` missing or misplaced, or no environment variable set. The loader also accepts a `.env` in the assembly directory. |
| `unknown sslmode '<x>'` | Typo in the query string. Valid: disable, allow, prefer, require, verify-ca, verify-full. |
| `the shared Supabase pooler requires a pooler username of the form '<role>.<project-ref>'` | On `*.pooler.supabase.com` the username is `postgres.<project-ref>`, not `postgres`. |
| `tenant or user not found` (from PostgreSQL) | Same cause: the project ref is missing from the pooler username. |
| `Failed to connect` on the direct host | The direct endpoint is IPv6-only on the free plan. Use the session pooler, or enable the IPv4 add-on. |
| TLS/protocol error | Add `sslmode=require`. For verification use `VerifyFull` with the root certificate, not `Trust Server Certificate`. |
| `password authentication failed` | Reset the database password in Supabase and percent-encode reserved characters. |
| Readiness times out | Raise `connect_timeout` for a cold pooler; check the project is not paused. |
| `/api/v1/health/ready` returns 503 after ~30 s, or Npgsql reports `Exception while reading from stream` | The Npgsql pool reset (`DISCARD ALL`) is reaching the transaction pooler. Use a URL on port 6543 or with `pgbouncer=true` (the code then sets `No Reset On Close=true`); a key/value connection string must include `No Reset On Close=true` itself. |
| Migration warning about port 6543 | Set `DIRECT_URL` to the session pooler (5432) or direct connection. |
| `pg_trgm` ends up in `public` | The extension was not installed in `extensions` before `CatalogCore`. Fix forward with a new migration after owner review; never edit an applied migration. |
| `rpc/catalog_*` answers with the `anon` key | A function grants `EXECUTE` to `PUBLIC`/`anon`/`authenticated`. Migration `RevokePublicFunctionExecute` revokes it; forward-only fix for older schemas. |
| Command not found for `dotnet ef` | Run the `pnpm db:*` scripts (they `cd apps/api`) after `dotnet tool restore` in `apps/api`. |

Error messages never include the URL, the password, or the generated connection string, and the
readiness endpoint only reports `connected` / `disconnected`.

## Local Docker alternative

`docker-compose.yml` still provides PostgreSQL 17 locally and is optional:

```bash
docker compose up -d postgres
```

Then point `DATABASE_URL` at `postgresql://souq_smart:souq_smart_local_password@localhost:5432/souq_smart`.
No `sslmode` is needed locally. Use Supabase for anything shared; the local service requires no
changes to the API and is convenient for offline work.
