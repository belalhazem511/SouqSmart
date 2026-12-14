# FRONTEND AUDIT — 2026-12-11 (analysis only, pre-redesign)

Scope at audit time: storefront, admin, company, packages/ui|types|api-client|config. Code-only unless marked **[V]** (visually verified via Chrome headless: storefront `/en` `/ar` home, admin `/en` `/ar` overview). No source changes.

Historical note (2026-12-12): the backend, NestJS/Prisma scaffold, unused API packages, and backend catalog entries described below have been removed. The remaining frontend work is tracked in `TASKS.md`.

## Design inventory

- **Storefront**: 34 routes → all 40 sitemap views (quotation = 9 wizard steps in `features/customer-experience/components/QuotationWizard.tsx`; Help Ticket = state machine in `features/customer-services/components/SupportCenterPage.tsx`); 3 extra routes (`account/settings`, `account/returns`, `orders/[id]/tracking`). Shell: `components/layout/StorefrontChrome.tsx` + `storefront-shell.module.css` (914 l). Tokens: `src/styles/{tokens,typography}.css` (`--ss-*`, no type-scale tokens).
- **Admin/Company**: dynamic `[section]` routes; 12/10 sections (sitemap 9/8 + shipments/returns/refunds extras). Bilingual data objects, no `messages/`. Shared pattern: `*PortalShell.tsx` + `*-portal.module.css`, near-identical across apps.
- **packages/ui**: `Button` (2 storefront imports), `Icon`/`iconNames` (4 admin/company imports, 95 names) — CSS Modules. **packages/types** (health contracts) and **api-client** (fetch wrapper): 0 app imports; used only by stale NestJS `apps/api`.
- **Motion**: `motion@14.14.0` (storefront only: `src/animations/components/ScrollReveal.tsx`, `StorefrontChrome.tsx`); no gsap/lenis/three. 11 CSS keyframes; global reduced-motion kill-switch.
- **i18n**: storefront `messages/{en,ar}.json` 1112 leaf keys each, exact parity; 86 logical-CSS decls, 0 physical. Admin/company: inline `isRtl` ternaries.
- **Assets**: 22 files in `public/`; `demo-media.ts` hotlinks 24 remote images (no `remotePatterns` in `next.config.ts`); mock data in `features/*/data/*.ts`.
- **Tooling**: Tailwind 4 loaded but **0 utility classes used**; `format:check` skips app `src/**`; no playwright/puppeteer (Chrome/Edge available for manual screenshots).

## Prioritized issues

**P0 — correctness/robustness**
1. Stale NestJS/Prisma scaffold coexists with .NET backend: `apps/api/package.json` (nest+prisma scripts), `apps/api/{nest-cli.json,prisma/schema.prisma,src/main.ts,src/app.module.ts}`, catalog block `pnpm-workspace.yaml:27-39`, `allowBuilds` lines 6–7, `packages/config/tsconfig/nest.json`, `.gitignore` Prisma note. Root `pnpm build`/`typecheck` run `prisma generate && nest build` via `pnpm -r`.
2. Remote hotlinks without `images.remotePatterns` and with fragile hosts (`src/components/media/demo-media.ts`) — **[V]** broken product image (SONOFF bulb card, EN+AR home) and odd company logo tile (EN+AR).
3. Admin/company first-paint direction flash: `apps/{admin,company}/src/app/layout.tsx:15` hardcodes `lang="en" dir="ltr"`, fixed post-hydration in `LocaleDocumentAttributes.tsx:7-10`.

**P1 — design system debt**
4. 673 hardcoded hex not matching tokens in storefront modules (worst: `home.module.css` 179, `products.module.css` 138, `customer-experience.module.css` 135); admin/company ~228/252 raw hex each in single module files; no shared token package.
5. No font-size scale tokens: 373 hardcoded `rem` sizes + 15 `clamp()`; admin/company have 39/48 declarations ≤10px (e.g. `admin-portal.module.css:51` 9px).
6. Two parallel icon systems: `lucide-react` (~25 storefront files) vs `packages/ui/src/icon.tsx` (admin/company); 2 duplicated class-name families across 28 class names in ≥2 storefront modules (`emptyState`, `pageHeader*`, `accountNav*`, `primaryButton`…).
7. Admin↔company structural duplication: `*PortalShell.tsx`, `*-portal.module.css` (0–2 line diffs), mirrored data/types files; storefront re-export indirection `features/customer-experience/components/{CustomerPageHeader,CustomerSectionNav}.tsx`.

**P2 — a11y/UX**
8. Closed mobile sidebars keyboard-reachable: `storefront-shell.module.css` (translate-only), `admin-portal.module.css:228-233`, `company-portal.module.css:249-253` (no visibility/inert); storefront sidebar no focus trap (`StorefrontChrome.tsx:56-65`).
9. `<th>` without `scope` (`AdminSectionContent.tsx:182`, `CompanySectionContent.tsx:248`); breadcrumb `<div>` not `<nav>`; `aria-label` on role-less div (both shells); popovers `aria-expanded` without `aria-controls`.
10. RTL icon mirroring incomplete: `:dir(rtl)` rules only in storefront `home.module.css`/`storefront-shell.module.css` — `ArrowRight` unmirrored in companies/checkout; fixed `chevron-right` in both portal shells (`AdminPortalShell.tsx:128` etc.); **[V]** admin AR bar chart time axis not mirrored (Jun→Dec stays LTR).
11. No `loading.tsx`/`error.tsx`/`not-found.tsx` in any app; footer `© 2026 SouqSmart` hardcoded outside i18n (`StorefrontFooter.tsx:37`).
12. Tailwind loaded but unused (dead weight in all 3 apps); `packages/types`+`api-client` unused by apps; `iconNames` export unused.

**P3 — motion/perf**
13. `StorefrontChrome` backdrop opacity JS-driven — bypasses CSS reduced-motion (code-only).
14. CSS bulk: `products.module.css` 2295 l, `customer-services.module.css` 1690 l, `home.module.css` 1233 l; `transition: all` = 0 (good), motion tokens used 124× vs 24 hardcoded ms.
15. Admin entrance animations re-trigger on section switch (inline `animationDelay` `AdminSectionContent.tsx:34`) — **[V]** cards captured mid-fade; keep subtle.

## Preserve vs improve

- **Preserve**: sitemap route coverage (incl. quotation wizard + help ticket states); bilingual key parity (1112/1112); logical-property CSS (0 physical); `ScrollReveal` reduced-motion pattern; `DemoImage` fallback wrapper; focus-visible/`aria-current`/dialog+aria-live usage; blue/navy + teal identities; admin calm preview-labeling ("Preview only", "sample data").
- **Improve**: items P0–P2 above; consolidate tokens before redesign batches.

## Recommended redesign batches

1. **Foundations** — shared token package (color/type-scale/spacing) consumed by all 3 apps; retire Tailwind-or-CSS-Modules duplication decision; unify icon system; fix D-09-gated palette approval first.
2. **Storefront shell & home** — `storefront-shell.module.css` + home sections (largest hex concentration, verified visuals); local-first imagery replacing hotlinks; RTL arrow audit.
3. **Catalog + product** — `products.module.css` (2295 l) dedupe, card grid, purchase panel.
4. **Account/orders/checkout flows** — shared `pageHeader`/`emptyState` primitives; boundaries (loading/error).
5. **Admin/company portals** — extract common portal shell into `packages/ui`; token adoption; a11y fixes; RTL chart/chevrons.
6. **Cleanup** — NestJS/Prisma removal decision (needs approval: package boundaries, lockfile), `format:check` scope for app src.

## Stitch design candidates

- Storefront home (hero + sections) and product-detail — highest visual debt, D-09 palette exploration.
- Catalog results grid + filters (storefront `products`).
- Admin overview + table-heavy section template (Payments/Orders).
- Company requests/offers workspace.
- Shared primitives: page header, empty state, section heading with action (exists: `home/components/SectionHeading.tsx`).

## Acceptance criteria

1. `pnpm typecheck|lint|build|format:check` pass; `format:check` extended to app `src/**`.
2. All 57 sitemap views still reachable; no route/sitemap drift.
3. en/ar key parity maintained; zero physical-direction CSS; RTL screenshots show mirrored icons/charts (storefront + admin verified baseline).
4. Token coverage: ≥90% of colors/font-sizes via tokens in touched modules; no new hardcoded hex.
5. No broken imagery (all `demo-media` sources local or verified); `images.remotePatterns` configured if remote kept.
6. Closed drawers/sidebars removed from tab order; `th[scope]`, `nav` breadcrumb, popover aria complete.
7. Reduced-motion neutralizes all nonessential animation (incl. JS-driven).
8. NestJS/Prisma removal (if approved) leaves `pnpm build`/`typecheck` green without `apps/api` JS toolchain; lockfile reviewed.
9. No dependency additions beyond approved redesign scope.
