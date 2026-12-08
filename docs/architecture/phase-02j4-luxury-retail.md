# Phase 02J4 — Architectural luxury retail

Task: evolve J3 into a quieter premium smart-technology storefront, preserving layout, brand colors and behaviors.
Owner: Storefront. Acceptance: retain all existing element tracks, navigation, controls, responsive geometry and preview workflows. Use existing navy/deep navy/blue tokens, neutral blue-tinted surfaces and existing images; no gold, new marketing claims or generic glow.

## Exact file plan
- MODIFY `apps/storefront/src/features/home/home.module.css` — refine feature-local color, surface, media or motion; no layout declarations changed.
- MODIFY `apps/storefront/src/components/layout/storefront-shell.module.css` — refine feature-local color, surface, media or motion; no layout declarations changed.
- MODIFY `apps/storefront/src/features/products/products.module.css` — refine feature-local color, surface, media or motion; no layout declarations changed.
- MODIFY `apps/storefront/src/features/companies/companies.module.css` — refine feature-local color, surface, media or motion; no layout declarations changed.
- MODIFY `apps/storefront/src/features/customer-experience/customer-experience.module.css` — refine feature-local color, surface, media or motion; no layout declarations changed.
- MODIFY `apps/storefront/src/features/customer-services/customer-services.module.css` — refine feature-local color, surface, media or motion; no layout declarations changed.
- MODIFY `apps/storefront/src/components/customer/customer-navigation.module.css` — refine feature-local color, surface, media or motion; no layout declarations changed.
- CREATE `docs/architecture/phase-02j4-luxury-retail.md` — record scope and verification.

Reuse existing components, CSS Modules, tokens, bundled preview media and motion. No API, database, authorization, environment, dependency or shared-package changes. Out of scope: admin/company, new product imagery, full app browser testing, production backend. Verification: CSS declarations, before/after isolated component geometry across both languages and four widths, archive integrity. Visual assets remain preview-only.

## Verification results
- CSS declaration/syntax checks passed for all 7 changed stylesheets.
- Chromium isolated component fixtures: 56/56 exact geometry comparisons (390, 768, 1280, 1440 px; English and Arabic; reduced motion).
- No production build or full application functional tests performed; dependencies unavailable in this environment. Existing product and hero images are preview assets.
