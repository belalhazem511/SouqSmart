# Phase 02J3 — Retail interface craft

Task: evolve J2 to a sharper retail interface while preserving page geometry, behavior and brand palette.
Owner: Storefront. Acceptance: existing grid, placement, dimensions, controls, responsive RTL/LTR and preview logic.

## Exact file plan
- MODIFY `apps/storefront/src/components/layout/storefront-shell.module.css` — feature-local visual treatment, retaining layout declarations.
- MODIFY `apps/storefront/src/features/home/home.module.css` — feature-local visual treatment, retaining layout declarations.
- MODIFY `apps/storefront/src/features/products/products.module.css` — feature-local visual treatment, retaining layout declarations.
- MODIFY `apps/storefront/src/features/companies/companies.module.css` — feature-local visual treatment, retaining layout declarations.
- MODIFY `apps/storefront/src/features/customer-experience/customer-experience.module.css` — feature-local visual treatment, retaining layout declarations.
- MODIFY `apps/storefront/src/features/customer-services/customer-services.module.css` — feature-local visual treatment, retaining layout declarations.
- MODIFY `apps/storefront/src/components/customer/customer-navigation.module.css` — feature-local visual treatment, retaining layout declarations.
- CREATE `docs/architecture/phase-02j3-retail-interface.md` — document changes and verification.

Reuse existing CSS Modules, tokens, components, images, and motion. No dependency, API, DB, permissions, environment, or shared package changes. Out of scope: backend, portals, production assets, actual payment/authentication. Verification: CSS syntax, component geometry, archive integrity.

## Verification performed
- Parsed seven appended CSS patches using tinycss2 and restricted declarations to non-layout properties.
- 56 Chromium before/after static fixture geometry comparisons passed (7 surfaces × 2 languages × 4 viewport widths: 390, 768, 1280, 1440). All measured element rectangles and scroll widths matched.
- Reviewed homepage fixture screenshot; fixture omits full header/sidebar and uses existing preview product imagery.
- Full Next.js build, lint, and application E2E were not run: workspace dependencies unavailable, Node 22.16.0 instead of required 24.23+.
- No source logic or routes changed. This does not certify all interactions or backend integration.
