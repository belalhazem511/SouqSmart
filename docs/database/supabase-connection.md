# Supabase Connection — API Guide

The API uses **ASP.NET Core 10 + EF Core 10 + Npgsql** against **PostgreSQL**. Supabase is the
hosted PostgreSQL provider; nothing in the data access stack is Supabase-specific. This document
covers how `apps/api` turns `DATABASE_URL` and `DIRECT_URL` into an Npgsql connection string, which
Supabase endpoint to use, and how to troubleshoot it.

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

The scripts run `dotnet ef` from `apps/api` so the local tool manifest (`.config/dotnet-tools.json`)
is found. The design-time factory loads `apps/api/.env` itself, so no shell export is needed.

No migration exists yet; the first one is created with the first real feature (see
`docs/database/database-foundation.md`).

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
| Unknown parameters | ignored (`pgbouncer=true` is a Prisma hint with no meaning for Npgsql) |
| Key/value strings | returned unchanged; no URL rules apply |

Percent-encode passwords where possible; the literal-character support above is best-effort. A
password containing `&`, `#`, `?` or a space should always be encoded; `@`, `:` and `/` are handled
by the parser but encoding them is still recommended.

## Timeouts and pooling

- Default connect `Timeout` is **5 seconds**, so `/api/v1/health/ready` fails quickly when the
  database is unreachable. Raise it per URL with `connect_timeout=<seconds>`; a cold pooler or a
  distant region may need 10–15.
- Keep the application-side `Maximum Pool Size` modest (a handful of connections) when using the
  shared poolers; Supabase limits how many clients each pooler accepts.
- Leave `Max Auto Prepare` at Npgsql's default `0`. The shared transaction pooler does not support
  prepared statements, and Npgsql does not pipeline by default either.
- Do not set `No Reset On Close=true`. It is a performance knob, not a requirement, and it leaks
  session state (search path, temporary tables) between requests.

## Row Level Security

The API connects directly as `postgres` and bypasses RLS. RLS still matters if the Supabase Data
API (REST/GraphQL) is ever exposed to a browser: keep it disabled for tables the frontend must not
reach, or write policies. The frontend talks to this API, not to Supabase.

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
| Migration warning about port 6543 | Set `DIRECT_URL` to the session pooler (5432) or direct connection. |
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
