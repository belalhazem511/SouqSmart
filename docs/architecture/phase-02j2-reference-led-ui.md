# Phase 02J2 — Reference-led storefront UI

Task: 02J2 — Reference-led storefront UI refinement, preserve layout.
Owner: apps/storefront; no changes to Admin, Company, API or shared packages.
Acceptance: retain existing DOM, routes, dimensions, padding, grid, control shapes, typography metrics and brand tokens. Improve visual hierarchy through quiet surfaces, commercial image stage, contrast, focused selection and intentional visual motion. Reference crops are illustrative only.
MODIFY apps/storefront/src/features/home/home.module.css — product and logo surface styling, selected states, image transitions.
MODIFY apps/storefront/src/features/products/products.module.css — product surfaces, catalog labels, specification lines, selection feedback.
MODIFY apps/storefront/src/features/companies/companies.module.css — quieter panels and media surfaces.
MODIFY apps/storefront/src/features/customer-experience/customer-experience.module.css — flat commerce panels, clear totals and selections.
MODIFY apps/storefront/src/features/customer-services/customer-services.module.css — replace abstract login art with existing hero scene; flatter support and tracking panels.
MODIFY apps/storefront/src/components/layout/storefront-shell.module.css — crisp navigation feedback, preserve controls and colors.
MODIFY apps/storefront/src/components/customer/customer-navigation.module.css — quiet account navigation.
MODIFY apps/storefront/src/features/products/data/products.data.ts — use larger existing mockup crop for exact AVATTO 3-gang sample only.
MODIFY apps/storefront/public/images/home/products/switch.webp — replace low-resolution crop with larger exact product reference crop; reuse path in catalog.
CREATE docs/architecture/phase-02j2-reference-led-ui.md — record plan and actual checks.
Reuse existing palette tokens, selectors, hero image and supplied product mockup. No API/DB/security/permission/dependency/environment changes. Do not change behavior, layout or business data. Test CSS parsing and compare rendered fixture rectangles with baseline at four widths in both locales; validate asset references and archive. Full app build not available without dependencies. Other product imagery remains illustrative; no invented supplier photography.

## Verification
- Seven CSS patch blocks parsed successfully and checked for visual-only property names.
- 56 isolated Chromium geometry comparisons (seven representative fixtures, LTR and RTL, 390/768/1280/1440px, reduced motion) passed: sampled element bounding rectangles and document width identical. Home fixture uses localized text; other fixtures test direction with representative English text. These are not application integration or full responsive QA.
- AVATTO sample crop is 303 × 266, from the approved original detail mockup, not verified supplier photography. Other sample assets unchanged.
- Catalog image field only changed from SVG to the existing sample WebP path; no business logic or prices changed.
- Full Next build, typecheck, lint and user journeys not run: project dependencies absent.
- Rollback ZIP restores all nine changed application files; documentation can remain as historical record.
