> V15 update — This file describes an earlier version. See the root README.md and docs/QA.md for the current design, launch scope and test results.

# PROJECT — Souq Smart

## What it is

Bilingual (Arabic/English, RTL/LTR) smart systems marketplace interface for customers, platform staff, and vendors. The business direction and UI content rules are in `docs/requirements/business-baseline.md`.

## Workspace

```text
apps/storefront/  customer website
apps/admin/       administration preview
apps/company/     vendor portal preview
packages/ui/      shared visual components and tokens
packages/config/  shared tooling configuration
docs/design/      design references and assets
```

Node 24.23.x, pnpm 12.26.0, TypeScript 6.0.3, Next.js 16.5.1, React 19.3.1, Tailwind 4.3.3, next-intl, and Motion are pinned in the workspace catalog.

## Commands

`pnpm dev:storefront` · `pnpm dev:admin` · `pnpm dev:company` · `pnpm typecheck` · `pnpm lint` · `pnpm build` · `pnpm format:check`.

## Current boundary

The three apps are frontend previews using local data and state. There is no API or database implementation in this workspace. Shared packages never import from `apps/`.

## References

`docs/requirements/sitemap.md` covers the reference views. `docs/requirements/open-decisions.md` records unresolved policy that must not be invented in UI copy or behavior. `DESIGN.md` holds visual direction, `STATE.md` holds current status, and `TASKS.md` holds next work.
