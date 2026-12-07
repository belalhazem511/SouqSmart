# Phase 02B — Product Catalog & Product Details

**Task:** Implement the customer catalog listing and product detail views.

**Feature / owner:** Storefront / `features/products`.

**Requirement / acceptance criteria:**
- Provide `/[locale]/products` and `/[locale]/products/[slug]` routes in English and Arabic.
- Listing supports query search, category and brand filters, min/max price, in-stock filtering, and sorting through URL query parameters.
- Product cards link to their detail pages and support local preview wishlist and up-to-three-product comparison interactions.
- Product detail shows localized title/description, product facts, seller panel, stock state, variants/colors where available, technical specifications, and clearly illustrative reviews.
- Header search, sidebar Products, homepage Browse Products, category cards, and featured product cards navigate to the catalog/details routes; language switching preserves the current catalog query and hash.
- Preserve the existing feature-first architecture, current locale routing, shared UI package, and 02A localization hotfix.
- No API, database, authentication, cart, checkout, or payment behavior is introduced.

## CREATE
- `docs/architecture/phase-02b-change-plan.md` — record the exact-path implementation plan and verification gate.
- `apps/storefront/src/app/[locale]/products/page.tsx` — server route; parse URL search parameters and prepare localized filtered catalog results.
- `apps/storefront/src/app/[locale]/products/[slug]/page.tsx` — server route; resolve a product slug, generate static params and localized metadata, and return not-found for unknown slugs.
- `apps/storefront/src/features/products/data/products.data.ts` — typed illustrative catalog records, categories, variants, specifications, and lookup helpers.
- `apps/storefront/src/features/products/components/ProductCatalogPage.tsx` — catalog page composition, page heading, result toolbar, filters, and product grid.
- `apps/storefront/src/features/products/components/CatalogFilters.tsx` — accessible GET form for URL-backed search, category, brand, price, stock, and sorting controls.
- `apps/storefront/src/features/products/components/CatalogProductGrid.tsx` — local compare selection state, product grid, and comparison dialog presentation.
- `apps/storefront/src/features/products/components/ProductDetailsPage.tsx` — localized product detail composition, breadcrumb, seller information, specifications, and sample reviews.
- `apps/storefront/src/features/products/components/ProductPurchasePanel.tsx` — local quantity/variant/color preview; shopping actions remain disabled until the cart/quotation phases.
- `apps/storefront/src/features/products/products.module.css` — catalog, filters, cards, compare panel, and product detail responsive styles.
- `apps/storefront/public/images/products/smart-motion-sensor.svg` — original local vector illustration for a motion sensor.
- `apps/storefront/public/images/products/smart-curtain-motor.svg` — original local vector illustration for a curtain motor.
- `apps/storefront/public/images/products/smart-home-hub.svg` — original local vector illustration for a smart-home hub.
- `apps/storefront/public/images/products/video-doorbell.svg` — original local vector illustration for a video doorbell.
- `docs/architecture/phase-02b-handover.md` — phase scope, installation, routes, checks, and mock-data limitations.

## MODIFY
- `apps/storefront/messages/en.json` — add the complete `Catalog` translation namespace.
- `apps/storefront/messages/ar.json` — add the matching Arabic `Catalog` translation namespace.
- `apps/storefront/src/components/layout/StorefrontChrome.tsx` — route Products to `/products`, highlight the current Home/Products route, route homepage anchors through `/`, and preserve the `Header.closeMenu` hotfix.
- `apps/storefront/src/components/layout/SiteHeader.tsx` — direct marketplace search to the localized Products route and preserve query/hash when switching languages.
- `apps/storefront/src/features/home/components/HeroBanner.tsx` — route Browse Products to `/products`.
- `apps/storefront/src/features/home/components/CategorySection.tsx` — route each category card to `/products?category=<key>`.
- `apps/storefront/src/features/home/components/ProductCard.tsx` — link the product title to its detail route.
- `apps/storefront/src/features/home/data/home.data.ts` — add catalog slugs to the four existing featured product previews.
- `apps/storefront/src/features/home/home.module.css` — style the featured product detail link without changing the existing card layout.

## Existing code to reuse
- Existing Next.js 16 App Router, next-intl locale routing, `Link`, `useLocale`, Motion installation, Lucide icons, CSS tokens, and shared `@souq-smart/ui` Button.
- Existing four product SVGs and the existing homepage product preview records.
- Existing root navigation, header, and responsive shell; do not replace the global layout.

## Dependencies / API / DB / security impact
- No new dependencies and no lockfile changes.
- No API calls, endpoints, database tables, migrations, secrets, or environment changes.
- Catalog data is static illustrative preview data only. Prices, stock, seller ratings, sales counts, and reviews are not live or authoritative.
- Wishlist and comparison state are in-memory UI previews only; no persistence or account data is implied.
- Add-to-cart and add-to-quotation controls remain disabled and clearly marked as coming in later phases.

## Verification
- Parse English and Arabic JSON and verify identical message key structures.
- Validate all new SVGs as XML and verify all local image paths exist.
- Verify product slugs are unique and all category/message keys resolve.
- Run storefront `typecheck`, `lint`, and production `build` in the user's local environment after extraction.
- Manually verify `/en/products`, `/ar/products`, a known detail slug, unknown-slug not-found, query filters/sort, comparison, language switching, keyboard access, and responsive layouts.

## Out of scope
- Live API integration, real prices/availability/reviews, persisted wishlist/compare, cart, checkout, payment, quotations, account/auth, partner directories, and admin/company portals.
