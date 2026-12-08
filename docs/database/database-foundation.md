# Database Foundation — Phase 01E

> **Historical note:** this document describes the superseded Prisma backend. The API now uses
> ASP.NET Core 10 + EF Core + Npgsql; connection setup is documented in
> `docs/database/supabase-connection.md`. Treat the Prisma commands and schema notes below as
> history, not current instructions.

## Technology decisions

- Database: PostgreSQL 17, local development through Docker Compose.
- ORM: Prisma ORM 7.10.1.
- PostgreSQL driver: `pg` 8.23.1 with `@prisma/adapter-pg` 7.10.1.
- Prisma CLI and `@prisma/client` are pinned to 7.10.1 together.
- Prisma Client uses the Prisma 7 `prisma-client` generator and is generated into `apps/api/src/generated/prisma/`.
- The generated client is ignored by Git and regenerated from the checked-in schema.

The Prisma 7 CLI is deliberately pinned to v7. Do not replace it with an unqualified `prisma` latest install: Prisma's release-status guidance distinguishes the v8 CLI from the v7 Client line.

## Local environment

Two environment files serve different processes:

- Repository root `.env` — Docker Compose variables (`POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD`, `POSTGRES_PORT`).
- `apps/api/.env` — API and Prisma CLI variables (`NODE_ENV`, `PORT`, `DATABASE_URL`).

Copy each matching `.env.example` file. If you change the local database name, user, password or port, update the API `DATABASE_URL` to match. These values are local-development examples only.

## Database lifecycle

- `pnpm db:up` starts the PostgreSQL service.
- `pnpm db:logs` follows database logs.
- `pnpm db:down` stops containers without deleting the named data volume.
- The named volume `souq-smart-postgres-data` preserves local database files across container recreation.
- Do not use `docker compose down -v` unless intentionally deleting the local database.

The API uses a bounded `pg` pool. Prisma connects lazily on the first query so API liveness does not depend on database availability. Nest shutdown hooks disconnect Prisma cleanly.

## Health endpoints

- `GET /api/v1/health` is a liveness check and does not query PostgreSQL.
- `GET /api/v1/health/ready` executes `SELECT 1`. It returns HTTP 200 when the database is reachable and HTTP 503 when it is not.

## Prisma schema and migrations

The initial `apps/api/prisma/schema.prisma` intentionally contains only generator and PostgreSQL datasource configuration. The candidate entity registry is not a reviewed ERD. No business models or initial migration are created in this phase.

Before adding a model or migration:

1. Review its fields, optionality, indexes, uniqueness, foreign keys, delete behavior and cardinalities against an approved requirement.
2. Identify the owning business module and API impact.
3. Update the schema and exact change plan.
4. Run `pnpm db:validate` and `pnpm db:generate`.
5. Create a development migration with `pnpm db:migrate:dev`.
6. Review the generated SQL before applying it to shared environments.
7. Use `pnpm db:migrate:deploy` for staging/production migration deployment; do not use `migrate dev` against production.

Use fixed-precision `Decimal` or integer minor units for money. Preserve order and financial snapshots. Use transactions for inventory reservations and state transitions. Never silently rewrite settled financial history.

## Commands

From the repository root:

- `pnpm db:validate`
- `pnpm db:generate`
- `pnpm db:migrate:status`
- `pnpm db:migrate:dev` — only after the first approved model is added
- `pnpm db:migrate:deploy` — for reviewed deployment migrations
- `pnpm db:studio`

`DATABASE_URL` must be present in `apps/api/.env` for Prisma CLI commands.
