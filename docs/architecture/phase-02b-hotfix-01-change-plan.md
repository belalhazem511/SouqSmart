# Phase 02B Hotfix 01 — Suspense Boundary for Catalog Search Parameters

Task: Fix the Next.js 16.5.1 Cache Components prerender error on `/[locale]/products`.

Feature / owner: Storefront product catalog route.

Requirement / acceptance criteria:
- The catalog route keeps its URL-driven search, category, brand, price, stock, and sort filters.
- Access to the asynchronous `searchParams` value occurs inside a React Suspense boundary.
- The route can prerender its static shell and stream the catalog content when search parameters resolve.
- Do not disable Cache Components, turn off prerendering, or remove URL-backed filtering.
- Provide a responsive loading skeleton and respect reduced-motion preferences.

Files:
- MODIFY `apps/storefront/src/app/[locale]/products/page.tsx` — make the route entry point synchronous, wrap the async catalog content in `Suspense`, and move the existing search-parameter parsing/filtering work into `ProductCatalogContent`.
- MODIFY `apps/storefront/src/features/products/products.module.css` — add responsive catalog skeleton styles and disable shimmer animation for reduced-motion users.
- CREATE `docs/architecture/phase-02b-hotfix-01-change-plan.md` — record this exact-path hotfix plan.

Existing code to reuse:
- Existing `ProductsPageProps`, URL parsing helpers, catalog data functions, `ProductCatalogPage`, and the existing product CSS module.
- Existing Next.js Cache Components and React Suspense support.

Dependencies / API / DB / security impact:
- None. No new dependencies, API calls, database changes, or environment changes.

Verification:
- Confirm `ProductsPage` no longer awaits `searchParams` before entering the Suspense boundary.
- Confirm the async `ProductCatalogContent` contains the original unchanged filter/sort logic.
- Confirm loading styles have responsive breakpoints and reduced-motion handling.
- Run storefront typecheck, lint, and production build in the user's repository.
- Manually verify `/en/products`, `/ar/products`, and URL query filters after the build succeeds.

Out of scope:
- No change to product data, filters, sorting rules, translations, navigation, product details, backend, or Docker setup.
