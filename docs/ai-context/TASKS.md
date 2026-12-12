# TASKS — next work

Rules: every task starts with the `AGENTS.md` file plan; on completion record date and checks actually run; do not invent facts or dates.

## Current focus

0. **Design direction approval (D-09)** — Stitch homepage exploration ready: project `projects/12746473088182923774`, screen `98fdbcbbea074b5986f895583105061f`; direction, motion principles, and design-system token corrections in DESIGN.md → "Proposed design direction". Stitch calls paused per user (generation unstable); direction continues to be applied via direct frontend batches. Status: awaiting user.
1. **Local verification pass (frontend part)** — remaining: `pnpm install --frozen-lockfile`. Frontend JS checks all PASS (2026-12-11). **Externally owned:** `pnpm restore:api`, `pnpm build:api`, `pnpm test:api` (backend developer).
2. **Frontend redesign prep** — audit complete (`docs/ai-context/FRONTEND-AUDIT.md`). P0s: images + admin/company dir flash **done 2026-12-11**; NestJS/Prisma removal = item 3 (externally owned). **Batch 1 foundations done 2026-12-11** (shared tokens in `packages/ui/styles/tokens.css`, Button polish, admin/company var adoption). **Batch 2 storefront shell & homepage done 2026-12-12** (shell + home CSS consolidated single-pass, token/type/motion adoption, entrance choreography, drawer visibility a11y fix; checks PASS, screenshots + CDP verification). Next: remaining audit redesign batches (see `FRONTEND-AUDIT.md`), then icon unification (codemod storefront lucide → package Icon) and Tailwind keep/drop decision. Status: batch 2 complete.
3. **NestJS/Prisma removal plan — EXTERNALLY OWNED (backend developer); frontend must not investigate, modify, remove, test, or refactor backend/NestJS/Prisma/DB/dependencies.** Identified 2026-12-11 for handoff only — delete tracked JS scaffold: `apps/api/{package.json,nest-cli.json,tsconfig.json,tsconfig.build.json,prisma.config.ts,prisma/schema.prisma,prisma/migrations/.gitkeep,src/main.ts,src/app.module.ts,src/health.controller.ts,src/config/env.validation.ts,src/database/database.module.ts,src/database/prisma.service.ts}` + local artifacts `apps/api/{src/generated/,dist/,tsconfig.build.tsbuildinfo}`; drop `pnpm-workspace.yaml` NestJS/Prisma catalog block + `allowBuilds` prisma entries; delete `packages/config/tsconfig/nest.json`; prune Prisma entries in `.gitignore`; decide `packages/types` fate (sole consumer was NestJS health controller); regenerate lockfile via `pnpm install`. **Preserve:** all .NET tooling (`SouqSmart.slnx`, `global.json`, `Directory.Build.props`, `src/Core|Infrastructure|Presentation`, `tests/`, `.github/workflows/api.yml`, `restore/build/test:api`, `db:*`, docker-compose). API contracts unchanged for frontend.
4. **First-slice contracts (roadmap stage 1 exit)** — actor/permission matrix, acceptance criteria for the first slice, route-map reconciliation against the 57 reference views (audit already maps 40/40 storefront + extras), logical ERD and DTOs. Gated by D-07 and D-11; entity/endpoint registries are draft until reviewed. Status: not started.

## Backlog (only after stage 1 contracts are approved)

- Stage 4 — identity and catalog: verified account flow, admin 2FA, vendor approval, shared catalog, product review.
- Stage 5 — first storefront journey against the real API or explicitly labeled fixtures.
- Stage 6 — commerce (payments gated by D-03) · Stage 7 — quotation · Stage 8 — fulfillment/after-sales · Stage 9 — commercial operations · Stage 10 — release hardening.
- Detail and exit criteria: `docs/requirements/implementation-roadmap.md`.

## Gated — approval required before implementation

D-01 subscriptions · D-02 commissions and fees · D-03 payment providers · D-04 tax/legal/privacy · D-05 fulfillment partners · D-06 compatibility evidence · D-09 design finalization · D-10 launch planning. See `docs/requirements/open-decisions.md`.

## Done

- 2026-12-12 — batch 2 storefront shell & homepage: consolidated `storefront-shell.module.css` + `home.module.css` from stacked art-direction layers into single-pass sheets (final effective values as baseline), shared type/spacing/motion token adoption, hero depth + coordinated copy/tile entrance choreography, category/product/assistance refinement, mobile drawer `visibility` a11y fix; typecheck/lint/build/format:check PASS; built-CSS assertions; EN/AR ×1440/768/390 before/after screenshots (`docs/ai-context/screenshots/batch2/`); CDP overflow + drawer focus-order checks (390/768, EN/AR).
- 2026-12-11 — batch 1 premium frontend foundation: shared `packages/ui/styles/tokens.css` imported by all 3 apps (type scale, spacing, radii, borders, shadows, motion, z-index, fonts); app token files keep brand colors only; `Button` on motion/type tokens + secondary hover; admin/company globals var-adopted; typecheck/lint/build/format:check PASS; built CSS verified for shared tokens and per-app brand colors. Icon mass-migration and Tailwind keep/drop deferred (documented).
- 2026-12-11 — design direction exploration: dedicated Stitch project + homepage screen created, direction/motion principles recorded in DESIGN.md; scope updated to frontend-only (backend externally owned).
- 2026-12-11 — P0 foundation fixes: local-only demo imagery (hotlinks removed, 3 missing webp → local SVGs), admin/company server-side `lang/dir` (root layout/page → `[locale]` html + `proxy.ts`, `LocaleDocumentAttributes` deleted), cart title i18n fix; typecheck/lint/build/format:check PASS; EN/AR screenshots verified.
- 2026-12-11 — full frontend audit (`FRONTEND-AUDIT.md`): route/sitemap reconciliation, tokens, motion, RTL, a11y, duplication, stale refs; visual checks (storefront/admin en+ar) via Chrome headless.
- 2026-12-11 — frontend baseline stabilized: SectionHeading action link, DemoImage alt, 5 files formatted; typecheck/lint/build/format:check PASS.
- 2026-12-10 — agent context docs created; AGENTS.md v1.1; 16 Stitch Design Skills installed globally; Stitch MCP verified (3 projects listed, read-only).
- Earlier phases (workspace init, design 02A–02J6, backend merge): see `docs/architecture/` handovers.
