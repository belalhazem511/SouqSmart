# Phase 01E — Database & Infrastructure Foundation

**Task:** Add local PostgreSQL infrastructure, Prisma ORM 7 configuration, API database lifecycle, environment validation and readiness checks.

**Feature / owner:** Backend infrastructure; `apps/api` owns database access and connection lifecycle. Root workspace owns local Docker Compose commands.

## Acceptance criteria

- PostgreSQL 17 starts through Docker Compose with a health check and persistent named volume.
- Root and API environment templates are distinct and contain local-only example values, not real credentials.
- API validates `NODE_ENV`, `PORT` and `DATABASE_URL` before listening.
- Prisma CLI, Prisma Client and PostgreSQL adapter are pinned together at 7.10.1.
- Prisma uses the v7 `prisma.config.ts`, `prisma-client` generator, explicit output path and PostgreSQL driver adapter.
- Prisma Client is generated under `apps/api/src/generated/prisma/` and excluded from Git.
- DatabaseModule exports PrismaService; Prisma disconnects on Nest shutdown.
- Liveness remains independent from database availability; readiness performs `SELECT 1` and reports HTTP 503 when unavailable.
- No unreviewed business entity or migration is introduced.

## Files

### CREATE

- `.env.example` — local Docker Compose variables.
- `apps/api/.env.example` — local API and Prisma CLI variables.
- `docker-compose.yml` — PostgreSQL 17 service, health check and persistent volume.
- `apps/api/prisma.config.ts` — Prisma 7 CLI configuration and migrations path.
- `apps/api/prisma/schema.prisma` — initial generator and PostgreSQL datasource; intentionally no domain models.
- `apps/api/prisma/migrations/.gitkeep` — preserve the migration directory without inventing a migration.
- `apps/api/src/config/env.validation.ts` — validate required runtime environment without another dependency.
- `apps/api/src/database/prisma.service.ts` — Prisma Client and PostgreSQL driver adapter lifecycle.
- `apps/api/src/database/database.module.ts` — provide and export PrismaService.
- `docs/database/database-foundation.md` — local database, health and migration operating guide.
- `docs/architecture/phase-01e-change-plan.md` — exact phase paths, acceptance and verification record.

### MODIFY

- `.gitignore` — ignore the deterministic generated Prisma Client directory while keeping `.env.example` files visible.
- `package.json` — add root database lifecycle and Prisma command scripts; extend formatting checks.
- `pnpm-workspace.yaml` — add exact Prisma, pg and dotenv catalog versions.
- `README.md` — document environment setup, install, database startup, Prisma generation and API health endpoints.
- `apps/api/package.json` — set ESM package type, add Prisma/pg/dotenv dependencies and database scripts.
- `apps/api/src/main.ts` — load API `.env`, validate environment and use validated port.
- `apps/api/src/app.module.ts` — import DatabaseModule.
- `apps/api/src/health.controller.ts` — preserve liveness and add database readiness endpoint.
- `packages/types/src/index.ts` — add public readiness response contracts.

## Existing code to reuse

- Existing pnpm 12 workspace and dependency catalog.
- Existing Node 24.23+ and TypeScript 6.0.3 toolchain.
- Existing NestJS 12.6.3 ESM-compatible TypeScript setup and shutdown hooks.
- Existing `/api/v1/health` route and `ApiHealthResponse` contract.
- Existing `.gitignore` environment-template exceptions.
- Existing candidate entity registry and architecture rules as review inputs only.

## Dependencies / API / DB / security impact

- Add Prisma CLI, Prisma Client and `@prisma/adapter-pg` at exactly 7.10.1.
- Add `pg` 8.23.1 and `dotenv` 18.0.10.
- Switch the API package to ESM to align with the Prisma 7 generated client and NestJS 12 guidance.
- Add a local PostgreSQL 17 container and persistent Docker volume.
- Add `GET /api/v1/health/ready`; retain the existing liveness response unchanged.
- No user, company, product, order, payment or quotation table is created.
- No production database, credential, external database host or live provider is configured.

## Verification

Static checks before handoff:
- Parse all JSON manifests.
- Confirm all catalog references resolve to declared catalog keys.
- Confirm Docker Compose YAML structure and both env templates.
- Confirm the Prisma generator output path matches the PrismaService import and Git ignore rule.
- Confirm all planned source and documentation paths are present.
- Confirm ZIP integrity.

After installation and local environment setup:
- `pnpm install`
- `pnpm db:up`
- `pnpm db:validate`
- `pnpm db:generate`
- `pnpm --filter @souq-smart/api typecheck`
- `pnpm --filter @souq-smart/api build`
- `pnpm dev:api`
- Verify `/api/v1/health` and `/api/v1/health/ready` with the database up.
- Stop PostgreSQL and verify liveness remains HTTP 200 while readiness returns HTTP 503.

These runtime checks are instructions for the local repository and are not claimed as already executed in the handoff environment.

## Out of scope

- Final ERD and implementation of the 74 candidate entities.
- User authentication, accounts and authorization modules.
- Business-domain migrations or seed data.
- Production hosting, managed PostgreSQL, backups, observability or CI deployment.
- Payment, tax, commission, subscriptions and legal policies.
