# STATE — current status (updated 2026-12-11)

## Phase position (roadmap stages)

- **Done:** stage 0 foundation/baseline · stage 2 workspace init (pinned toolchain, lockfile, scaffolds) · design foundation and visual refinements through phase 02J6 (see `docs/architecture/phase-02*-handover.md`).
- **Active:** none.
- **Not started:** stage 1 final contracts for the first slice (registries remain draft) · stage 4 identity/catalog · stages 5–10.

## Backend (.NET, imported in 02J6)

- Present: ASP.NET Core host, Clean Architecture solution, MediatR/FluentValidation wiring, EF Core/Npgsql infrastructure, bilingual error middleware, request logging, health endpoints, OpenAPI/Scalar, test suite scaffold, CI workflow.
- Missing: business entities/DbSets, migrations, authentication/JWT/OTP/admin 2FA, authorization, catalog, vendors, orders, checkout, quotations, payments, CORS policy.
- The merge handover's restore/build/test were **not executed** in the preparation environment — confirm locally with `pnpm restore:api`, `pnpm build:api`, `pnpm test:api` before relying on them (`docs/architecture/backend-merge-02j6-handover.md`).

## Frontend

- Storefront, admin, and company apps scaffolded and design-refined (02F → 02J6). Guest cart, wishlist, and admin/company preview actions are local preview state until backend-connected phases.
- After any change run: `pnpm typecheck`, `pnpm lint`, `pnpm build`, `pnpm format:check`.
- Baseline checks 2026-12-11: initial failures (storefront TS2322 ×2, DemoImage a11y warning, 5 unformatted files) fixed same day — `pnpm typecheck`, `pnpm lint`, `pnpm build`, `pnpm format:check` all **PASS**. Details in changelog.
- Full audit 2026-12-11: `docs/ai-context/FRONTEND-AUDIT.md` — 40/40 sitemap views covered, prioritized P0–P3 issues, redesign batches, Stitch candidates, acceptance criteria. Notable P0s: stale NestJS/Prisma scaffold in `apps/api` + workspace catalog; remote image hotlinks without `remotePatterns` (2 broken tiles verified); admin/company `dir` flash.
- P0 fixes 2026-12-11: (1) demo imagery now local-only trusted assets (`demo-media.ts` hotlinks removed; home bulb/camera/lock → existing `public/images/products/*.svg`) — all tiles render EN+AR **[V]**; (2) admin/company RTL first-paint flash fixed — `<html lang/dir>` server-rendered from `[locale]` (root `layout.tsx`/`page.tsx` removed, `proxy.ts` redirects `/` → `/en`, `LocaleDocumentAttributes` deleted); (3) storefront cart `title` missing `{count}` i18n error fixed (`SiteHeader.tsx:110`) — was throwing on every page **[V]**. Checks: typecheck/lint/build/format:check PASS. `next.config.ts` unchanged (no remote images remain).
- Batch 1 foundations 2026-12-11: shared token file `packages/ui/styles/tokens.css` (type scale, spacing, radii, borders, shadows, motion, z-index, fonts) imported by all 3 apps; app token files slimmed to brand colors + layout constants (identical values, zero visual change); `packages/ui` Button on motion/type tokens + secondary hover feedback; admin/company globals use vars instead of same-value hex. Checks: typecheck/lint/build/format:check PASS; built CSS asserted for shared tokens + per-app brand colors (blue/teal preserved). Icon unification deferred (storefront lucide ↔ package Icon migration needs codemod batch); Tailwind keep/drop decision deferred.
- Batch 2 storefront shell & homepage 2026-12-12: `storefront-shell.module.css` (914→906 l) and `home.module.css` (1233→~1210 l) consolidated from stacked art-direction layers into single-pass sheets — final effective values kept as baseline, then visible premium refinements: shared type scale for section titles/descriptions/prices, section rhythm, hero depth (eyebrow rule, blue glow, hover parallax, coordinated copy/tile entrances), staggered grid entrances, larger pastel category circles (added missing `blue` tone), refined product cards (uppercase brands, bigger type/price, taller visual), assistance card polish, shell surfaces moved to `--ss-color-canvas`/`--ss-color-sidebar` tokens. Mobile drawer `visibility` a11y fix (closed drawer out of tab order — verified EN/AR via CDP: 0/11 focusables reachable when closed, 10/11 when open at desktop). Content, routes, section order, breakpoints (1260/900/640), RTL, reduced-motion, messages all preserved. Checks: typecheck/lint/build/format:check PASS; built CSS asserted (`home-tile-in`, `--ss-color-canvas`, `sidebarOpen`); screenshots EN/AR ×1440/768/390 in `docs/ai-context/screenshots/batch2/{before,after}`; CDP overflow checks pass at 390/768 (only intentional off-canvas drawer flagged).
- Uncommitted `pnpm-lock.yaml` diff (+2757/−8): adds `apps/api` importer (NestJS/Prisma toolchain) and prunes 3 orphan packages; inspected only, not modified.

## Database

- No business models or migrations; the 74 candidate entities are a draft registry (`docs/database/entity-registry.md`). Supabase is the hosted default; the first migration is created with the first approved feature.

## Decisions and gates

- Open decisions D-01…D-11 in `docs/requirements/open-decisions.md` — never hardcode undecided policy; gate or defer affected functionality.
- Backend supersession and merge scope: `docs/architecture/backend-merge-02j6-handover.md`.

## Agent tooling

- OpenCode with Stitch MCP; 16 Stitch Design Skills installed globally at `~/.config/opencode/skills/`. MCP config uses `{env:STITCH_API_KEY}` (User-scope variable).
- If in-session Stitch calls report a missing credential, the OpenCode process lacks the variable: restart OpenCode from a fresh terminal. Verified 2026-12-11 via in-session read-only MCP call — 3 projects listed.

## Changelog

- 2026-12-12: batch 2 storefront shell & homepage premium refinement — consolidated `storefront-shell.module.css` + `home.module.css` into single-pass sheets (prior layered effective values preserved), type/spacing/motion token adoption, hero + staggered grid entrance choreography, category/product/assistance polish, mobile drawer `visibility` a11y fix; typecheck/lint/build/format:check PASS + built-CSS assertions + EN/AR ×1440/768/390 screenshots + CDP responsive/RTL/drawer checks.
- 2026-12-11: batch 1 premium frontend foundation — shared `packages/ui/styles/tokens.css` (type scale, spacing, radii, borders, shadows, motion, z-index, fonts) wired into all 3 apps; storefront/admin/company token files slimmed to brand colors (values unchanged); `packages/ui` Button uses motion/type tokens + secondary hover feedback; admin/company globals var-adopted; typecheck/lint/build/format:check PASS + built-CSS assertions (blue/teal identities intact). Stitch requests stopped (generation unstable) per user; icon unification + Tailwind decision deferred to later batches.
- 2026-12-11: design direction exploration — dedicated Stitch project `12746473088182923774` with homepage screen `98fdbcbbea074b5986f895583105061f`; direction + motion principles saved in DESIGN.md; awaiting visual approval (D-09). Scope update: frontend-only — backend/NestJS/Prisma/DB tasks externally owned.
- 2026-12-11: P0 foundation fixes (local-only images, admin/company server-side dir, cart i18n title); all JS checks PASS; EN/AR visual verification (storefront home, admin overview); NestJS/Prisma legacy inventory + removal plan recorded in TASKS (not executed).
- 2026-12-11: full frontend audit written (`FRONTEND-AUDIT.md`); visual checks via Chrome headless (storefront en/ar, admin en/ar).
- 2026-12-11: baseline stabilized — SectionHeading `action` link, DemoImage alt, 5 files formatted; all JS checks PASS; pnpm-lock.yaml diff inspected (not modified).
- 2026-12-10: created `docs/ai-context/` (PROJECT, DESIGN, STATE, TASKS); AGENTS.md condensed to v1.1 with the permanent working rules; Stitch skills installed and MCP verified.
