# Souq Smart — Engineering Workspace

Souq Smart is a bilingual hybrid multi-vendor marketplace for smart systems, supporting B2C and B2B customers, direct sales, quotations, vendor operations and centralized administration.

## Workspace

```text
souq-smart/
  apps/
    storefront/   # Customer website
    admin/        # Platform administration
    company/      # Vendor portal
    api/          # ASP.NET Core 10 modular monolith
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
- .NET SDK 10 (pinned in `apps/api/global.json`)
- EF Core 10 with Npgsql
- PostgreSQL `17` — Supabase (hosted) by default; Docker Compose for offline development

Use the versions declared in `pnpm-workspace.yaml` and `apps/api/global.json`; do not install unpinned tooling.

## Local database setup

The API is ASP.NET Core 10 with EF Core + Npgsql. It needs PostgreSQL; Supabase is the hosted
default, and the Docker Compose service remains available for offline work. Endpoints, connection
syntax and troubleshooting are documented in `docs/database/supabase-connection.md`.

1. Copy repository `.env.example` to `.env` only if you use the local Docker database.
2. Copy `apps/api/.env.example` to `apps/api/.env` and fill in `DATABASE_URL` and `DIRECT_URL` from
   Supabase Dashboard → Connect. For a persistent local .NET API, the session pooler (5432) is a practical choice for both values, per the connection guide. Never commit this file. Docker is not required.
3. From `apps/api`, run `dotnet tool restore` and `dotnet restore SouqSmart.slnx`. Return to the repository root.
4. Start the API from the repository root with `pnpm dev:api`.
5. Optional local database: `pnpm db:up`, then set `DATABASE_URL` to
   `postgresql://souq_smart:souq_smart_local_password@localhost:5432/souq_smart`.

The API reads `apps/api/.env` even when started from the repository root. Real environment variables
always override the file, so deployments inject `DATABASE_URL` directly.

The example credentials are for local development only. Never reuse them in staging or production.

### Database commands

- `pnpm db:migrate` — apply migrations; uses `DIRECT_URL` when set.
- `pnpm db:migrate:add <Name>` — create a migration after an approved model change.
- `pnpm db:migrate:status` — list migrations and their state.
- `pnpm db:up` — start local PostgreSQL.
- `pnpm db:logs` — follow PostgreSQL logs.
- `pnpm db:down` — stop containers without deleting the persistent database volume.

There are no business models or migrations yet. The 74 candidate entities remain a draft registry
pending ERD and requirements review; the first migration is created with the first approved feature.

## API health

- `GET /api/v1/health` — liveness; confirms the API process is running.
- `GET /api/v1/health/ready` — readiness; checks that PostgreSQL accepts a connection.
- `GET /api/docs` — OpenAPI documentation.

Liveness remains available when PostgreSQL is temporarily down; readiness returns HTTP 503 until the database is reachable.

## Shared package boundaries

- `@souq-smart/ui` contains visual primitives reused by multiple web applications. App-specific screens and styling remain inside their owning app.
- `@souq-smart/types` contains public contracts shared across the HTTP boundary. It must not contain EF Core entities or private persistence details.
- `@souq-smart/api-client` contains the shared HTTP transport. Authentication and business workflows are added only when their contracts are approved.
- `@souq-smart/config` contains shared tooling configuration, not application runtime logic.

Shared packages must never import from `apps/`. Web applications communicate with the API over HTTP; they do not import API internals or database libraries.

## Development commands

Run commands from the repository root:

- `pnpm dev:storefront` — customer website
- `pnpm dev:admin` — platform administration
- `pnpm dev:company` — vendor portal
- `pnpm dev:api` — backend API
- `pnpm build` — build JavaScript workspaces (does not build the .NET backend)
- `pnpm restore:api` — restore .NET solution packages
- `pnpm build:api` — build the .NET solution in Release
- `pnpm test:api` — execute the .NET solution tests
- `pnpm typecheck` — type-check JavaScript workspaces; C# compilation is covered by `pnpm build:api`
- `pnpm lint` — lint all workspaces that define a lint script
- `pnpm format:check` — verify formatting for application configuration and shared-package source files

The backend-specific NestJS/Prisma sections of the historical Engineering Standards are superseded by the .NET architecture in `AGENTS.md`. See `docs/architecture/backend-merge-02j6-handover.md` for scope and verification.

Follow the repository `AGENTS.md` and Architecture & Engineering Standards. Inspect before changing, plan exact paths, keep code cohesive and straightforward, test the relevant behavior, and report checks honestly.
