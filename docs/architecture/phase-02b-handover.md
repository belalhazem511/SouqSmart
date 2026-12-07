# Phase 02B — Product Catalog & Product Details Handover

## Delivered scope

- Localized product listing at `/en/products` and `/ar/products`.
- Localized product detail routes at `/[locale]/products/[slug]` for the eight included preview products.
- Search, category, brand, min/max price, in-stock and sorting controls use URL query parameters.
- Product cards link to product details and include an in-memory wishlist preview.
- Product comparison supports up to three selected products and compares brand, starting price, rating, default seller, availability, connectivity other seller offers, and hub requirement.
- Product details include seller offers, the default eligible seller, variants/colors where present, quantity preview, technical specifications, and clearly labeled illustrative reviews.
- Header search, sidebar Products navigation, homepage Browse Products CTA, category cards and featured product titles now route into the catalog. Language switching preserves the current route query and hash.
- English and Arabic messages have matching key structures and the storefront direction continues to come from the locale layout.

## Product and seller preview rules

- The catalog data is illustrative and local to `features/products/data/products.data.ts`.
- A product may contain multiple seller offers; every included preview offer is assumed to be from an already-approved seller.
- The displayed default offer prioritizes available offers, then the highest seller rating, then the lower price as a tie-breaker. If all offers are unavailable, the highest-rated unavailable offer is displayed.
- The current prices, ratings, review counts, sold counts, availability, seller names and delivery estimates are not live or authoritative.
- Wishlist and comparison state exist only in the current page session; they are not saved to an account.
- Add-to-cart and add-to-quotation buttons remain disabled until those workflows are implemented in later phases.

## Installation

No new package or dependency was added in this phase. Extract the ZIP into the repository root and replace the listed files. Do not replace `pnpm-lock.yaml`, `node_modules`, `.env`, or any backend files.

## Local verification

Run from the repository root:

```powershell
pnpm --filter @souq-smart/storefront typecheck
pnpm --filter @souq-smart/storefront lint
pnpm --filter @souq-smart/storefront build
```

Then run:

```powershell
pnpm dev:storefront
```

Manual routes and states to verify:

- `/en/products`
- `/ar/products`
- `/en/products?category=switches`
- `/en/products?brand=AVATTO&sort=price-asc`
- `/en/products?inStock=1`
- `/en/products?q=camera`
- `/en/products/avatto-3-gang-smart-switch`
- `/ar/products/avatto-3-gang-smart-switch`
- An unknown product slug should show the Next.js not-found page.
- Select two or three products and open the comparison dialog.
- Change language from both listing and detail routes.
- Check mobile filter layout, two-column product cards, compare tray, detail columns, keyboard focus and reduced-motion behavior.

## Checks performed for this handoff

- JSON parse and English/Arabic message-key parity: passed.
- Eight unique product slugs and eight matching localized product message entries: passed.
- All 29 product specification keys have English and Arabic labels: passed.
- All local product image references exist and all eight product SVG files parse as XML: passed.
- Product feature CSS-module class references: passed.
- TypeScript parser check using the available global compiler: no syntax/parser diagnostics. Full project typecheck, ESLint and Next.js production build must be run in the user's Node 24.23 / pnpm 12.26 repository because this handoff environment does not contain the project's installed dependencies.

## Out of scope

Live API integration, persistent wishlist/compare, cart, checkout, payments, quotation submission, customer authentication, real product media, real seller ratings, live inventory and pricing, partner directory pages, admin and company portals.
