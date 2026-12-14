# Product Details — verification gate (NOT APPROVED)
Reference: 40-product-details.jpg; route /en/products/avatto-3-gang-smart-switch.
Only Product Details has been reconstructed; Home and Catalog must remain untouched.
Apply these paths under apps/ (archive root is storefront/). Back up current files. For messages/en.json and messages/ar.json, merge only the Catalog.detail object/keys if local translations changed after the Catalog candidate. The StorefrontChrome change is scoped to product-detail routes, matching the screenshot's Home highlight while retaining aria-current for the actual route.

Implemented gallery thumbnails and arrows, wishlist, product price and variants (default model selected first), color, quantity, actual cart and quotation actions, seller/store link, hub notice, delivery cards, tabs, specification table and review layout. Review writing routes through My Orders; real questions and full reviews are not available from the current data/API. The existing ProductPurchasePanel.tsx is no longer imported in the supplied source; it can be deleted after verifying that no local files import it. Shared products.module.css is retained because other screens use it.

Validation: TS/TSX transpile syntax, CSS parsing, JSON parsing passed. Actual JSX was rendered in an isolated Chromium preview with mocked framework/providers, Arial, approximate icon paths and no app shell. No horizontal overflow at 390 and 768 pixels in that preview. This is NOT full Next.js execution, typecheck, lint, build or interactive integration validation.
Measured content-region differing pixels (maximum RGB channel difference >32): 9.83%. This is not an exact-pixel pass. JPEG artifacts, mock icons, fonts, colors, and real data mismatch remain.
The current product catalog names its default seller Aura, not Hazer, and labels this product bestSeller rather than officialBrand. Seller rating count and question count are unavailable. These were not fabricated. Product specs and real offers have been preserved. Gallery-only image crops contain artwork, not UI. The original monorepo root/dependencies and live data are not available for verification. Do not proceed to the next screen until the actual route is reviewed and approved.

## Isolated DOM bounds (x, y, width, height)
- gallery: 253.00, 109.00, 404.00, 431.00
- summary: 681.00, 109.00, 400.00, 418.00
- seller: 1094.00, 109.00, 375.00, 107.00
- purchase: 1094.00, 216.00, 390.00, 321.00
- tabs: 253.00, 540.00, 1216.00, 43.00
- specifications: 253.00, 595.00, 535.66, 334.00
- reviews: 804.66, 595.00, 664.34, 334.00
- cart: 1249.00, 345.00, 220.00, 37.00
- variantGrid: 681.00, 397.00, 400.00, 48.00
- features: 681.00, 307.00, 400.00, 49.00
- quotation: 1109.00, 395.00, 360.00, 37.00

## Files
- storefront/src/features/products/components/ProductDetailsPage.tsx
- storefront/src/features/products/product-detail-reference.module.css
- storefront/src/app/[locale]/products/[slug]/page.tsx
- storefront/src/components/layout/StorefrontChrome.tsx
- storefront/messages/en.json
- storefront/messages/ar.json
- storefront/public/images/products/detail-switch/back.webp
- storefront/public/images/products/detail-switch/flat.webp
- storefront/public/images/products/detail-switch/front.webp
- storefront/public/images/products/detail-switch/main.webp
- storefront/public/images/products/detail-switch/room.webp