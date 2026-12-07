# Souq Smart — Engineering Workspace

Souq Smart is a bilingual hybrid multi-vendor marketplace for smart systems, supporting B2C and B2B customers, direct sales, quotations, vendor operations and centralized administration.

## Workspace

```text
souq-smart/
  apps/
    storefront/   # Customer website
    admin/        # Platform administration
    company/      # Vendor portal
    api/          # NestJS modular monolith
  packages/
    ui/           # Reusable visual primitives
    types/        # Shared public API contracts
    api-client/   # Typed HTTP transport
    config/       # Shared TypeScript and formatting configuration
  docs/
  AGENTS.md
  package.json
  pnpm-workspace.yaml
```

## Start here

1. Read `AGENTS.md`. Exact file placement must be planned before every implementation change.
2. Read `docs/architecture/Souq_Smart_Architecture_and_Engineering_Standards.docx`.
3. Review the approved requirements, entity registry, endpoint registry and design references in `docs/`.
4. Review the latest phase plan in `docs/architecture/`.
5. Treat the entity and endpoint registries as draft contracts until the relevant feature is reviewed.

## Toolchain

- Node.js `24.23.x`
- pnpm `12.26.0`
- TypeScript `6.0.3`
- NestJS `12.6.3`
- Prisma CLI, Prisma Client and PostgreSQL adapter `7.10.1`
- PostgreSQL `17` for local Docker development

Use the versions already declared in `pnpm-workspace.yaml`; do not install an unpinned latest Prisma CLI. Prisma CLI 8 is a separate major line from the Prisma 7 Client used by this project.

## Local database setup

Copy the two environment templates before installing or running the API:

1. Copy repository `.env.example` to `.env` for Docker Compose.
2. Copy `apps/api/.env.example` to `apps/api/.env` for NestJS and Prisma CLI.
3. If you change the local PostgreSQL name, user, password or port, update `apps/api/.env` so `DATABASE_URL` matches.
4. Run `pnpm install`.
5. Start PostgreSQL with `pnpm db:up`.
6. Validate and generate the Prisma Client with `pnpm db:validate` and `pnpm db:generate`.
7. Start the API with `pnpm dev:api`.

The example credentials are for local development only. Never reuse them in staging or production.

### Database commands

- `pnpm db:up` — start local PostgreSQL.
- `pnpm db:logs` — follow PostgreSQL logs.
- `pnpm db:down` — stop containers without deleting the persistent database volume.
- `pnpm db:validate` — validate the Prisma schema.
- `pnpm db:generate` — generate the Prisma Client.
- `pnpm db:migrate:status` — inspect migration status.
- `pnpm db:migrate:dev` — create/apply a development migration after an approved model change.
- `pnpm db:migrate:deploy` — apply reviewed migrations in a deployment environment.
- `pnpm db:studio` — open Prisma Studio.

The initial Prisma schema deliberately has no business models or migration. The 74 candidate entities remain a draft registry pending ERD and requirements review. Do not run `db:migrate:dev` until the first domain model has been approved.

## API health

- `GET /api/v1/health` — liveness; confirms the API process is running.
- `GET /api/v1/health/ready` — readiness; checks PostgreSQL with `SELECT 1`.
- `GET /api/docs` — OpenAPI documentation.

Liveness remains available when PostgreSQL is temporarily down; readiness returns HTTP 503 until the database is reachable.

## Shared package boundaries

- `@souq-smart/ui` contains visual primitives reused by multiple web applications. App-specific screens and styling remain inside their owning app.
- `@souq-smart/types` contains public contracts shared across the HTTP boundary. It must not contain Prisma models or private persistence details.
- `@souq-smart/api-client` contains the shared HTTP transport. Authentication and business workflows are added only when their contracts are approved.
- `@souq-smart/config` contains shared tooling configuration, not application runtime logic.

Shared packages must never import from `apps/`. Web applications communicate with the API over HTTP; they do not import NestJS internals or Prisma.

## Development commands

Run commands from the repository root:

- `pnpm dev:storefront` — customer website
- `pnpm dev:admin` — platform administration
- `pnpm dev:company` — vendor portal
- `pnpm dev:api` — backend API
- `pnpm build` — build all workspaces that define a build script
- `pnpm typecheck` — type-check all workspaces that define a typecheck script
- `pnpm lint` — lint all workspaces that define a lint script
- `pnpm format:check` — verify formatting for application configuration and shared-package source files

Follow the repository `AGENTS.md` and Architecture & Engineering Standards. Inspect before changing, plan exact paths, keep code cohesive and straightforward, test the relevant behavior, and report checks honestly.
