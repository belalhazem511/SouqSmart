# Phase 02I-R1 — Bespoke control craft

Task: refine controls in the existing reference-led design, without a new layout.
Owner: shared UI and existing storefront/admin/company feature styles.
Acceptance: existing DOM, brand colors, control dimensions, padding, radii, labels, handlers, routes and responsive grids remain unchanged. Distinguish solid, outline and icon actions via precise edge, surface, focus and press treatments; avoid blanket transforms and decorative motion. Keep disabled and selected states legible. Keyboard focus and reduced motion must work in both directions.

Files:
- MODIFY `packages/ui/src/button.module.css` — shared button variants and interaction states.
- MODIFY `apps/storefront/src/styles/tokens.css` — semantic control finish and motion variables.
- MODIFY `apps/admin/src/app/globals.css` — same control finish tokens for admin palette.
- MODIFY `apps/company/src/app/globals.css` — same control finish tokens for company palette.
- MODIFY `apps/storefront/src/components/layout/storefront-shell.module.css` — search submit, header icon controls.
- MODIFY `apps/storefront/src/features/home/home.module.css` — hero/assistance/wishlist controls.
- MODIFY `apps/storefront/src/features/products/products.module.css` — catalog/filter/quick-add/quantity controls.
- MODIFY `apps/storefront/src/features/companies/companies.module.css` — company and brand actions.
- MODIFY `apps/storefront/src/features/customer-experience/customer-experience.module.css` — commerce actions, form controls and search.
- MODIFY `apps/storefront/src/features/customer-services/customer-services.module.css` — auth/support/settings actions and fields.
- MODIFY `apps/admin/src/features/admin-portal/admin-portal.module.css` — admin controls and fields.
- MODIFY `apps/company/src/features/company-portal/company-portal.module.css` — company controls and fields.
- CREATE `docs/architecture/phase-02i-r1-change-plan.md` — this plan and verification record.

Reuse existing CSS module classes and native input/button semantics. No new dependencies, API, DB, permissions, environment changes or JavaScript. No changes to SVG glyphs or icon sizes. No change to business logic or auth previews. No change to navigation layout, product cards, tables, or backend; those have separate phases.

Verification: CSS syntax, exact planned path diff, browser fixture using actual stylesheet rules before/after; compare control bounding boxes, focus, disabled behavior, reduced motion, both directions and palettes. Actual Next.js build, lint and full visual/functional QA must be separately run if workspace dependencies unavailable.

## Verification results
- Parsed all 12 modified CSS files with tinycss2; no syntax errors detected.
- Chromium isolated fixture comparisons: 9 control groups, 2 viewport widths (390/1440), 2 text directions; 36/36 passed. Control bounding rectangles before/after matched in each fixture. Verified pressed shadow changes without transforms, native disabled button click suppression where applicable, focus, and no document overflow. Fixtures use reduced motion and actual stylesheets, not rendered Next.js routes.
- No TypeScript, component DOM, route, data, dependency, or API changes. Existing local fixes remain unaffected.
- Full Next.js build/lint and actual route-level visual/functional tests were not run: Node 22.16 and no pnpm/project dependency installation in this environment. No claim of full UI completion.
- Install: extract at repository root over Phase 02I; only the 12 CSS files and this document are included.
