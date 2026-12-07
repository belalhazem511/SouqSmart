# Phase 02A — Storefront Foundation & Design System

**Task:** Establish the bilingual customer storefront shell, visual tokens, reusable layout primitives, motion baseline and a reference-led homepage preview.

**Feature / owner:** Customer storefront; `apps/storefront` owns customer-facing routes, layout and feature UI. Existing shared packages remain independently owned.

## Acceptance criteria

- Preserve the existing pnpm monorepo, app boundaries, shared packages and Next.js 16.5.1 configuration.
- Use `/en` and `/ar` locale-prefixed routes with working language switching and correct `lang` / `dir`.
- Reuse `@souq-smart/ui` Button and the existing shared package boundaries.
- Apply the supplied Souq Smart reference palette: blue `#0866FF`, navy `#092B50`, background `#EEF4FA`, white and text `#101828`.
- Implement the first customer storefront shell: header, search, sidebar navigation, footer and responsive mobile navigation.
- Implement the first homepage slice: hero, companies, brands, categories, featured product cards and assistance panel.
- Search filters the local preview catalog; wishlist hearts provide local visual state.
- Account, notifications, cart and quotation submission remain clearly disabled until their feature phases.
- Use Motion only for deliberate reveal / interaction behavior; CSS owns simple hover and focus transitions.
- Respect reduced motion, keyboard focus, accessible labels and responsive RTL/LTR layouts.
- Keep preview product prices, companies and product content clearly documented as non-live sample data.
- No backend, database, authentication, checkout, order or quotation submission is introduced.

## CREATE

- `apps/storefront/src/proxy.ts` — Next.js 16 locale proxy.
- `apps/storefront/src/i18n/routing.ts` — supported locales and default locale.
- `apps/storefront/src/i18n/navigation.ts` — locale-aware navigation helpers.
- `apps/storefront/src/i18n/request.ts` — request-scoped message loading.
- `apps/storefront/messages/en.json` — English messages.
- `apps/storefront/messages/ar.json` — Arabic messages.
- `apps/storefront/src/app/[locale]/layout.tsx` — locale root layout with correct HTML language / direction, static params, metadata and client provider.
- `apps/storefront/src/app/[locale]/page.tsx` — homepage route and query extraction.
- `apps/storefront/src/styles/tokens.css` — semantic brand, spacing, radius, shadow and motion tokens.
- `apps/storefront/src/styles/typography.css` — English / Arabic system font stacks.
- `apps/storefront/src/components/layout/BrandLogo.tsx` — reusable brand mark.
- `apps/storefront/src/components/layout/SiteHeader.tsx` — responsive header, search and language switch.
- `apps/storefront/src/components/layout/StorefrontChrome.tsx` — sidebar, mobile drawer and page shell.
- `apps/storefront/src/components/layout/StorefrontFooter.tsx` — shared storefront footer.
- `apps/storefront/src/components/layout/storefront-shell.module.css` — shell and navigation styles.
- `apps/storefront/src/animations/components/ScrollReveal.tsx` — reduced-motion-aware reveal primitive.
- `apps/storefront/src/features/home/data/home.data.ts` — typed illustrative homepage data.
- `apps/storefront/src/features/home/components/HomePageContent.tsx` — homepage composition.
- `apps/storefront/src/features/home/components/SectionHeading.tsx` — feature-owned reusable section heading.
- `apps/storefront/src/features/home/components/HeroBanner.tsx` — hero and primary navigation anchors.
- `apps/storefront/src/features/home/components/CompanySection.tsx` — company showcase.
- `apps/storefront/src/features/home/components/BrandSection.tsx` — brand showcase.
- `apps/storefront/src/features/home/components/CategorySection.tsx` — category navigation.
- `apps/storefront/src/features/home/components/FeaturedProductsSection.tsx` — local preview search and product list.
- `apps/storefront/src/features/home/components/ProductCard.tsx` — product preview card and local wishlist state.
- `apps/storefront/src/features/home/components/AssistanceCard.tsx` — quotation assistance preview.
- `apps/storefront/src/features/home/home.module.css` — homepage component styles.
- `apps/storefront/public/images/smart-home-hero.png` — clean crop of the user-supplied homepage hero reference.
- `apps/storefront/public/images/products/smart-switch.svg` — local product illustration.
- `apps/storefront/public/images/products/rgb-bulb.svg` — local product illustration.
- `apps/storefront/public/images/products/indoor-camera.svg` — local product illustration.
- `apps/storefront/public/images/products/smart-lock.svg` — local product illustration.
- `apps/storefront/README.md` — storefront structure and phase behavior.
- `docs/architecture/phase-02a-change-plan.md` — exact change plan.
- `docs/architecture/phase-02a-handover.md` — installation, verification and scope notes.

## DELETE

- `apps/storefront/src/app/layout.tsx` — move the root layout under `[locale]` so the document receives the active locale and direction.
- `apps/storefront/src/app/page.tsx` — locale proxy handles `/` and redirects to the negotiated locale; remove the unlocalized page.

## MODIFY

- `pnpm-workspace.yaml` — add exact catalog versions for `next-intl`, `motion` and `lucide-react`; preserve existing catalog and build policy.
- `apps/storefront/package.json` — add the three storefront dependencies using workspace catalog references.
- `apps/storefront/next.config.ts` — wrap the existing Next.js configuration with the next-intl plugin.
- `apps/storefront/src/app/globals.css` — load Tailwind, semantic tokens and typography; add base and reduced-motion rules.

## Existing code to reuse

- Next.js 16.5.1, React 19.3.1, TypeScript 6.0.3 and Tailwind 4.3.3.
- Existing `@souq-smart/ui` Button.
- Existing `@souq-smart/types` and `@souq-smart/api-client` boundaries; no frontend persistence models are introduced.
- Existing `transpilePackages`, `cacheComponents`, `partialPrefetching` and Turbopack CSS configuration.
- Supplied homepage reference, design reference guide and customer sitemap.

## Dependencies / API / DB / security impact

- Add `next-intl` 4.16.2, `motion` 14.14.0 and `lucide-react` 0.575.0 to the workspace catalog and storefront.
- `pnpm-lock.yaml` is updated by `pnpm install` after extracting this phase; it is not replaced by this ZIP.
- No backend endpoint, API contract, schema, migration, database, Docker or secret changes.
- Local preview search and wishlist state are presentation-only and are not authoritative customer data.
- Navigation entries for unimplemented features are disabled rather than linking to missing routes.

## Verification

Static handoff checks:
- Parse all JSON files.
- Parse all SVG assets as XML and verify the local PNG hero asset.
- Validate English and Arabic message key parity.
- Confirm every planned file is included and every referenced local image exists.
- Confirm ZIP integrity and exact archive paths.

Local verification after extraction:
- `pnpm install`
- `pnpm --filter @souq-smart/storefront typecheck`
- `pnpm --filter @souq-smart/storefront lint`
- `pnpm --filter @souq-smart/storefront build`
- `pnpm dev:storefront`
- Check `/en` and `/ar`, language switching, search, mobile navigation, keyboard focus and reduced-motion behavior.

These local runtime checks are instructions and are not claimed as executed in the handoff environment.

## Out of scope

- Full catalog filters, product details, company details and brand detail pages.
- Real account, authentication, notifications, wishlist persistence and cart behavior.
- Quotation wizard, checkout, payments, orders, support tickets and customer data.
- API integration, server-state caching, database and deployment.
- Admin and company portals.
