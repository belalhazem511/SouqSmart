# Phase 02F — Reference-led UI Refinement & Interaction Polish

Task: Refine the visual quality and motion of the existing three frontends without changing their approved layout geometry, routes, component ownership, or business scope.

Feature / owner:
- `apps/storefront` — customer shopping, catalog, quotation and account experience.
- `apps/admin` — platform administration preview.
- `apps/company` — approved vendor workspace preview.
- `packages/ui` — shared button primitive.
- `docs/design` — canonical visual and motion guidance.

Requirement / acceptance criteria:
- Preserve the current page composition, component order, grid definitions, content widths, sidebar/header geometry, card placement, and established control dimensions.
- Retain the approved visual identities: Storefront blue/navy, Admin blue/navy, Company teal/navy.
- Refine visual hierarchy, typography rendering, color contrast, borders, surface treatment, shadows, button states, focus states and hover states without replacing the existing layouts with a new dashboard template.
- Remove or reduce generic visual patterns where present: excessive gradients, unnecessary glass effects, repeated floating-card hover effects and decorative shadows.
- Add deliberate, restrained motion for existing page reveals, hero/product imagery, navigation, controls, popovers, and status feedback. Motion must not change layout geometry, block tasks, or compete over the same element/property.
- Preserve responsive behavior and Arabic RTL / English LTR behavior.
- Respect `prefers-reduced-motion`.
- Keep all existing preview interactions and their honest preview-only boundaries. Do not imply that local sample actions are persisted to the live platform.
- Make the Admin and Company resource-table search fields genuinely editable and composable with the existing global search; reset clears the local table query as well as the status filter. Ensure global search also filters the Admin access table and Company installation table.
- Ensure all three mobile navigation drawers close with Escape and expose their expanded/controlled state accessibly; Admin and Company popovers also close with Escape.
- No new dependencies, API changes, schema changes, environment variables, Docker services, or backend integration.

Files:

CREATE
- `docs/architecture/phase-02f-change-plan.md` — record this exact implementation scope and acceptance criteria.
- `docs/architecture/phase-02f-handover.md` — summarize implemented paths, visual changes, preview boundaries, verification commands and remaining limitations after implementation.

MODIFY
- `apps/storefront/src/styles/tokens.css` — refine semantic visual tokens for the existing blue/navy identity, surface hierarchy, border, shadow, radius and motion values.
- `apps/storefront/src/styles/typography.css` — refine the existing typography hierarchy and correct the malformed Arabic heading selector without changing route or layout structure.
- `apps/storefront/src/app/globals.css` — refine global rendering, focus, selection and motion defaults.
- `apps/storefront/src/components/layout/storefront-shell.module.css` — refine header, sidebar, navigation, footer and responsive menu states while preserving existing geometry.
- `apps/storefront/src/components/layout/StorefrontChrome.tsx` — add Escape-to-close behavior and a stable sidebar target id without changing navigation behavior.
- `apps/storefront/src/components/layout/SiteHeader.tsx` — expose the mobile menu expanded state and controlled sidebar relationship to assistive technology.
- `apps/storefront/src/features/home/home.module.css` — refine existing hero, company/brand/category sections, assistance card and product-card presentation while preserving their grids and dimensions.
- `apps/storefront/src/features/products/products.module.css` — refine existing catalog filters, product cards, product details, purchase controls, badges and responsive states without changing the established composition.
- `apps/storefront/src/features/companies/companies.module.css` — refine company/brand directory and profile surfaces while preserving their existing layout.
- `apps/storefront/src/features/customer-experience/customer-experience.module.css` — refine cart, checkout, quotation, account, order and form surfaces; keep checkout motion calm.
- `apps/storefront/src/animations/components/ScrollReveal.tsx` — refine the existing shared reveal motion to be more restrained and consistent; retain reduced-motion support.
- `apps/admin/src/app/globals.css` — refine the Admin blue/navy semantic tokens and global interaction/accessibility baseline.
- `apps/admin/src/features/admin-portal/admin-portal.module.css` — refine Admin sidebar, topbar, dashboard, tables, details, status states and responsive motion without changing layout geometry.
- `apps/admin/src/features/admin-portal/components/AdminSectionContent.tsx` — make the existing resource-table search field editable and combine its query with the global search; clear it on Reset and apply global search to the Access table.
- `apps/admin/src/features/admin-portal/components/AdminPortalShell.tsx` — add Escape-to-close for the mobile drawer and popovers, localized mobile menu labeling, and expanded/controls accessibility state.
- `apps/company/src/app/globals.css` — refine the Company teal/navy semantic tokens and global interaction/accessibility baseline.
- `apps/company/src/features/company-portal/company-portal.module.css` — refine Company sidebar, topbar, dashboard, tables, profile, status states and responsive motion without changing layout geometry.
- `apps/company/src/features/company-portal/components/CompanySectionContent.tsx` — make the existing resource-table search field editable and combine its query with the global search; clear it on Reset and apply global search to the Installation table.
- `apps/company/src/features/company-portal/components/CompanyPortalShell.tsx` — add Escape-to-close for the mobile drawer and popovers, localized mobile menu labeling, and expanded/controls accessibility state.
- `packages/ui/src/button.module.css` — align shared button fallback tokens and interactive states with the existing application brand tokens.
- `docs/design/reference-guide.md` — record the refined, reference-led visual rules and motion principles after implementation.

Existing code to reuse:
- Existing page/component structures and CSS Modules in all three frontends.
- Existing design tokens and locale direction support.
- Existing `ScrollReveal` component and installed `motion` package in Storefront.
- Existing responsive breakpoints and `prefers-reduced-motion` rules.
- Existing original screenshots in `docs/design/references/` and sitemap references.
- Existing local preview state, global search, filtering, form, record-detail and status-action logic; extend rather than replace it.

Dependencies / API / DB / security impact:
- No new dependencies.
- No API, Prisma, database, migration, environment, Docker or authentication changes.
- Admin and Company actions remain local preview actions; Storefront cart/wishlist/quotation state remains the existing guest-side preview state.
- Actual login/session/2FA, live product/order/quotation persistence, stock reservation, payment processing, settlements, refunds and support submission remain backend/provider work and are not represented as live by this phase.

Verification:
- Validate the ZIP path list and ensure only the listed paths are included.
- Run `pnpm --filter @souq-smart/ui typecheck`.
- Run `typecheck`, `lint`, and `build` for Storefront, Admin and Company.
- Run the root formatting check where compatible with the existing repository.
- Inspect localization JSON and existing CSS module class references for accidental changes.
- Manual review by the user: 1440px desktop, tablet and narrow mobile; English/Arabic; sidebar and menus; product and commerce controls; portal search/status filters/detail panels/forms; keyboard focus; reduced-motion preference.
- Report any checks that cannot be executed in the build environment. Do not claim manual browser QA unless it was performed.

Out of scope:
- Changing page positions, content order, grid structure, widths/heights, established control dimensions or the 57-view sitemap.
- Replacing the approved brand identities or introducing a generic new template.
- Real authentication, backend integration, database persistence, payment execution, live approvals, real stock/order/quotation mutations, and provider workflows.
- Adding GSAP, Lenis, Three.js, charting libraries, or other dependencies without a demonstrated feature requirement.
