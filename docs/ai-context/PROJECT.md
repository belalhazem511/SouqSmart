# PROJECT — Souq Smart

## What it is

Bilingual (Arabic/English, RTL/LTR) hybrid multi-vendor marketplace for smart systems: direct platform sales plus vendor offers, quotation flows, B2C and B2B customers, Egypt first. Confirmed direction and business rules: `docs/requirements/business-baseline.md`.

## Workspace

```text
souq-smart/
  apps/storefront/   customer website
  apps/admin/        platform administration
  apps/company/      vendor portal
  apps/api/          ASP.NET Core 10 modular monolith
  packages/ui|types|api-client|config
  docs/  AGENTS.md  package.json  pnpm-workspace.yaml
```

## Stack (pinned — do not install unpinned tooling)

- Node `24.23.x`, pnpm `12.26.0`, TypeScript `6.0.3`, Next.js `16.5.1`, React `19.3.1`, Tailwind `4.3.3`, next-intl, Motion (`pnpm-workspace.yaml` catalog).
- .NET SDK 10 (`apps/api/global.json`), EF Core 10 + Npgsql, PostgreSQL 17 — Supabase hosted default, Docker Compose for offline (`README.md` → Local database setup).
- REST `/api/v1`; OpenAPI at `/api/docs`; health: `GET /api/v1/health`, `GET /api/v1/health/ready`.

## Commands (repository root)

- Dev: `pnpm dev:storefront` · `pnpm dev:admin` · `pnpm dev:company` · `pnpm dev:api`
- JS checks: `pnpm build` · `pnpm lint` · `pnpm typecheck` · `pnpm format:check`
- API checks: `pnpm restore:api` · `pnpm build:api` · `pnpm test:api`
- Database: `pnpm db:up|down|logs|migrate|migrate:add|migrate:status`
- Full descriptions: `README.md` → Development commands.

## Package boundaries

`packages/*` never import `apps/`. Apps call the API over HTTP only; `types` holds public contracts (no EF entities); `api-client` is the shared transport; `config` is tooling only. Details: `README.md` → Shared package boundaries.

## Requirements and contracts (draft until reviewed)

| Document | Content |
|---|---|
| `docs/requirements/business-baseline.md` | Confirmed BA/BR business rules |
| `docs/requirements/sitemap.md` | 57 reference views (40 storefront, 9 admin, 8 company) |
| `docs/database/entity-registry.md` | 74 candidate entities — draft |
| `docs/api/endpoint-registry.md` | Endpoint draft contract |
| `docs/requirements/implementation-roadmap.md` | Stages 0–10 with exit criteria |
| `docs/requirements/open-decisions.md` | Gates D-01…D-11 |

## Key facts

- No business entities or migrations exist yet; the first migration ships with the first approved feature.
- The historical Engineering Standards' NestJS/Prisma sections are superseded by the .NET backend: `docs/architecture/backend-merge-02j6-handover.md`.
- API requires `DATABASE_URL` in `apps/api/.env` (see `docs/database/supabase-connection.md`).

## Sibling context docs

`DESIGN.md` — visual rules · `STATE.md` — current phase and status · `TASKS.md` — next work.
