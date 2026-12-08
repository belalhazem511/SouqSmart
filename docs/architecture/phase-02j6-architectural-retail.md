# Phase 02J6 — Architectural retail / luxury art direction
Task: respond to dissatisfaction with J5, deliver a visibly distinct, coherent navy/blue luxury storefront. Owner: Storefront shell, homepage and product catalog only. Acceptance: keep DOM, grids, original labels, link destinations, data and business behavior; use brand palette. Adopt navy navigation as a deliberate new visual treatment of the existing sidebar, white retail canvas, editorial typography and product gallery tiles. Remove pastel category backgrounds using local preview image cutouts, no supplier-photo claim. No dependency, API, schema, permissions, security or environment changes. Reuse existing CSS Modules, tokens, image URLs, and interactions.
Files:
- MODIFY apps/storefront/src/features/home/home.module.css — hero composition, partner strips, category stages, product presentation and interaction styling.
- MODIFY apps/storefront/src/components/layout/storefront-shell.module.css — navy sidebar, restrained header/footer and white content surface.
- MODIFY apps/storefront/src/features/products/products.module.css — consistent product gallery and catalog treatment.
- MODIFY apps/storefront/public/images/home/categories/curtains.webp — restage preview cutout.
- MODIFY apps/storefront/public/images/home/categories/hubs.webp — restage preview cutout.
- MODIFY apps/storefront/public/images/home/categories/lighting.webp — restage preview cutout.
- MODIFY apps/storefront/public/images/home/categories/security.webp — restage preview cutout.
- MODIFY apps/storefront/public/images/home/categories/sensors.webp — restage preview cutout.
- MODIFY apps/storefront/public/images/home/categories/switches.webp — restage preview cutout.
- CREATE docs/architecture/phase-02j6-architectural-retail.md — scope, actual verification and rollback.
Verification: compare isolated J5/J6 geometry and scroll width for home, shell and catalog at 390/768/1280/1440 in RTL/LTR; inspect full-page fixture, CSS parse, decode images, confirm unchanged code and rollback archive. No live production build available. Out of scope: real product photography, new pages or business functionality, admin/company/backend.

Actual verification: 3/3 CSS patches parsed; 24/24 isolated Chromium geometry comparisons (home, catalog, layout; 4 widths x 2 languages each) had zero changed element rectangles and unchanged document width. Category WebP files decoded at 192x192. Full desktop homepage fixture inspected visually. No Next.js build or live functional/interaction test performed (dependencies unavailable). The dark navy sidebar is an intentional visual design decision using the existing palette; restore J5 using rollback archive if undesired. Product imagery remains illustrative, not verified supplier photography. Existing application logic and backend unchanged.
Rollback: extract Souq_Smart_Rollback_02J6_to_02J5.zip into root; remove this phase documentation if desired.
