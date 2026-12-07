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
4. Review the latest phase plan at `docs/architecture/phase-01d-change-plan.md`.
5. Treat the entity and endpoint registries as draft contracts until the relevant feature is reviewed.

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

The API exposes `GET /api/v1/health` and its OpenAPI UI at `/api/docs`.

## Shared package boundaries

- `@souq-smart/ui` contains visual primitives reused by multiple web applications. App-specific screens and styling remain inside their owning app.
- `@souq-smart/types` contains public contracts shared across the HTTP boundary. It must not contain Prisma models or private persistence details.
- `@souq-smart/api-client` contains the shared HTTP transport. Authentication and business workflows are added only when their contracts are approved.
- `@souq-smart/config` contains shared tooling configuration, not application runtime logic.

Shared packages must never import from `apps/`. Web applications communicate with the API over HTTP; they do not import NestJS internals or Prisma.

## Engineering rules

Follow the repository `AGENTS.md` and Architecture & Engineering Standards. Inspect before changing, plan exact paths, keep code cohesive and straightforward, test the relevant behavior, and report checks honestly.

The workspace is still in foundation setup. Do not treat placeholder routes or the draft entity/endpoint registry as production functionality. Install dependencies only at the approved workspace-installation gate.
