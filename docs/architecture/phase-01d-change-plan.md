# Phase 01D — Shared Packages & Engineering Standards

**Task:** Initialize the shared workspace packages and centralize reusable TypeScript and formatting configuration.

**Feature / owner:** Repository foundation; shared packages owned by the workspace and consumed by the three web applications and the API where applicable.

## Acceptance criteria

- Shared packages have clear boundaries and do not import from `apps/`.
- Web applications consume the shared UI and API transport packages through `workspace:*`.
- Public API types contain only transport contracts, not Prisma or private persistence models.
- The API health endpoint and shared health response type use one canonical contract.
- Next.js and NestJS applications extend the appropriate shared TypeScript configuration.
- No new third-party runtime dependency is introduced in this phase.
- Existing Next.js caching and Turbopack settings are preserved.

## Files

### CREATE

- `packages/config/package.json` — declare the shared configuration workspace package.
- `packages/config/prettier.config.mjs` — define the shared formatting rules.
- `packages/config/tsconfig/base.json` — shared strict TypeScript defaults.
- `packages/config/tsconfig/next.json` — Next.js compiler defaults.
- `packages/config/tsconfig/nest.json` — NestJS compiler defaults.
- `packages/config/tsconfig/library.json` — compiler defaults for shared TypeScript packages.
- `packages/types/package.json` — declare the public type-contract package.
- `packages/types/tsconfig.json` — type-check the public contracts.
- `packages/types/src/index.ts` — define the already-implemented API health response contract.
- `packages/api-client/package.json` — declare the shared HTTP transport package.
- `packages/api-client/tsconfig.json` — type-check the transport package.
- `packages/api-client/src/index.ts` — provide a small typed fetch client and HTTP error.
- `packages/ui/package.json` — declare the reusable UI package and React peer dependencies.
- `packages/ui/tsconfig.json` — type-check the UI package.
- `packages/ui/src/index.ts` — expose the shared UI public entry point.
- `packages/ui/src/button.tsx` — provide the initial accessible shared Button primitive.
- `packages/ui/src/button.module.css` — style the Button using overridable semantic CSS variables.
- `packages/ui/src/styles.d.ts` — type the CSS Module import.
- `prettier.config.mjs` — expose the shared Prettier configuration at the repository root.
- `docs/architecture/phase-01d-change-plan.md` — retain this phase's exact file and verification record.

### MODIFY

- `package.json` — add Admin and Company development commands and a formatting check.
- `README.md` — document workspace boundaries and development commands.
- `apps/storefront/package.json` — add shared workspace dependencies.
- `apps/storefront/tsconfig.json` — extend the shared Next.js configuration.
- `apps/storefront/next.config.ts` — enable transpilation of the shared UI and API client packages.
- `apps/admin/package.json` — add shared workspace dependencies.
- `apps/admin/tsconfig.json` — extend the shared Next.js configuration.
- `apps/admin/next.config.ts` — enable transpilation of the shared UI and API client packages.
- `apps/company/package.json` — add shared workspace dependencies.
- `apps/company/tsconfig.json` — extend the shared Next.js configuration.
- `apps/company/next.config.ts` — enable transpilation of the shared UI and API client packages.
- `apps/api/package.json` — add the shared public types package.
- `apps/api/tsconfig.json` — extend the shared NestJS configuration.
- `apps/api/src/health.controller.ts` — use the shared health response type.

## Existing code to reuse

- The existing pnpm workspace catalog and package names.
- Existing Next.js 16.5.1, React 19.3.1, Tailwind 4.3.3 and TypeScript 6.0.3 selections.
- Existing NestJS 12.6.3 API application and `/api/v1/health` route.
- Existing Next.js `cacheComponents`, `partialPrefetching` and Turbopack CSS settings.
- Existing root `AGENTS.md` and Architecture & Engineering Standards.

## Dependencies / API / DB / security impact

- No new third-party package version is introduced.
- Internal packages use `workspace:*`.
- React remains a peer dependency of the shared UI package.
- The API health response is a type-only shared contract; the HTTP route and response body do not change.
- No database schema, authentication, authorization, CORS, environment secret or external provider behavior changes.

## Verification

- Validate all JSON manifests and the ZIP archive.
- Confirm every shared `tsconfig` extension path exists.
- Confirm each web application declares the three shared package dependencies.
- Confirm the API imports the health contract as a type-only import.
- After the approved installation phase, run workspace typecheck, formatting check, lint and production builds. Do not report those runtime checks as passed before they are run.

## Out of scope

- Prisma schema, migrations and PostgreSQL service setup.
- Authentication, authorization and business-domain modules.
- Final brand tokens, page design, localization routing and animation libraries.
- Additional business contracts from the draft entity and endpoint registries.
- Test framework setup and CI pipelines.
