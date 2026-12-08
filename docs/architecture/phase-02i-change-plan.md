# Phase 02I — Premium UI/UX first pass

Task: reference-led visual and interaction upgrade. Owner: existing storefront, admin, company and shared UI. Acceptance: preserve structural grid, spacing, control sizes, routes and preview business logic; improve contrast, legibility, product presentation, interaction feedback and reduced motion.

## Exact file plan
- MODIFY `apps/storefront/src/styles/tokens.css` — surface, ink, contrast and elevation tokens.
- MODIFY `apps/storefront/src/styles/typography.css` — typographic rendering and Arabic tracking.
- MODIFY `apps/storefront/src/components/layout/storefront-shell.module.css` — header, navigation and footer treatment.
- MODIFY `apps/storefront/src/components/customer/customer-navigation.module.css` — customer navigation treatment.
- MODIFY `apps/storefront/src/features/home/home.module.css` — product-forward home, hero choreography and card feedback.
- MODIFY `apps/storefront/src/features/products/products.module.css` — catalog, product details and interactive states.
- MODIFY `apps/storefront/src/features/companies/companies.module.css` — company directory and brands visual hierarchy.
- MODIFY `apps/storefront/src/features/customer-experience/customer-experience.module.css` — commerce, quotation, forms and account surfaces.
- MODIFY `apps/storefront/src/features/customer-services/customer-services.module.css` — auth, help, support, tracking and returns visual hierarchy.
- MODIFY `apps/admin/src/features/admin-portal/admin-portal.module.css` — admin console table, chart and navigation hierarchy.
- MODIFY `apps/company/src/features/company-portal/company-portal.module.css` — vendor console table, chart and navigation hierarchy.
- MODIFY `packages/ui/src/button.module.css` — shared control state styling.
- MODIFY `apps/storefront/src/components/layout/SiteHeader.tsx` — animate visible cart count on changes.
- MODIFY `apps/storefront/src/features/home/components/ProductCard.tsx` — make product image navigable and announce cart feedback.
- MODIFY `apps/storefront/src/features/products/components/CatalogProductGrid.tsx` — announce cart feedback with check icon.
- MODIFY `apps/storefront/src/features/home/components/HomePageContent.tsx` — avoid competing reveal animations on hero.
- MODIFY `apps/storefront/src/animations/components/ScrollReveal.tsx` — reduced-motion-safe non-hidden section entrance.
- CREATE `docs/architecture/phase-02i-change-plan.md` — pre-change record.
- CREATE `docs/architecture/phase-02i-handover.md` — actual validation and known limits.

Reuse existing assets, Link, Button, customer provider, icons, Motion, local CSS modules. No new package, API, database, permission, environment or backend change. Verify CSS parse, TSX syntax, CSS class references, unchanged layout declarations and ZIP integrity. Full runtime/build and browser visual regression require installed project dependencies. Out of scope: new routes, real authentication/payment/shipping/refunds, production photography, large structural redesign.
