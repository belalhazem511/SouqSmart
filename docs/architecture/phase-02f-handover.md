# Phase 02F — UI Refinement & Interaction Polish Handover

## Delivered

This phase refines the existing Storefront, Admin and Company interfaces using the approved reference-led composition. Existing routes, component order, grids, content widths, sidebar/header dimensions and established control sizing are preserved.

### Visual system
- Storefront keeps blue `#0866FF` and navy `#092B50`.
- Admin keeps blue/navy; Company keeps teal `#078A78`/navy.
- Refined shared surface, border, focus, radius, shadow and motion tokens.
- Reduced generic gradients, glass effects, decorative shadows and floating-card hover movement.
- Product and company imagery remains the visual focus; card feedback relies more on borders, color and restrained image movement.
- Shared `@souq-smart/ui` Button fallback colors and interaction states now align with the platform brand.
- Corrected the malformed Arabic heading selector in Storefront typography.

### Motion and interaction
- Storefront `ScrollReveal` now uses a shorter, more restrained reveal and continues to respect reduced motion.
- Added subtle hero image reveal, portal popover/toast entrance and active control feedback.
- Admin and Company mobile navigation drawers and popovers close with Escape.
- Mobile menu controls expose `aria-expanded` and `aria-controls`; the sidebar has a stable controlled id.
- Admin and Company table search fields are editable and compose with the global search. Reset clears the local table query and status filter.
- Global search now filters the Admin Access table and Company Installation table too.
- Existing local record actions, filters, forms, cart, wishlist and quotation-preview state remain in place.

## Exact changed paths

### Storefront
- `apps/storefront/src/styles/tokens.css`
- `apps/storefront/src/styles/typography.css`
- `apps/storefront/src/app/globals.css`
- `apps/storefront/src/components/layout/storefront-shell.module.css`
- `apps/storefront/src/components/layout/StorefrontChrome.tsx`
- `apps/storefront/src/components/layout/SiteHeader.tsx`
- `apps/storefront/src/animations/components/ScrollReveal.tsx`
- `apps/storefront/src/features/home/home.module.css`
- `apps/storefront/src/features/products/products.module.css`
- `apps/storefront/src/features/companies/companies.module.css`
- `apps/storefront/src/features/customer-experience/customer-experience.module.css`

### Admin
- `apps/admin/src/app/globals.css`
- `apps/admin/src/features/admin-portal/admin-portal.module.css`
- `apps/admin/src/features/admin-portal/components/AdminPortalShell.tsx`
- `apps/admin/src/features/admin-portal/components/AdminSectionContent.tsx`

### Company
- `apps/company/src/app/globals.css`
- `apps/company/src/features/company-portal/company-portal.module.css`
- `apps/company/src/features/company-portal/components/CompanyPortalShell.tsx`
- `apps/company/src/features/company-portal/components/CompanySectionContent.tsx`

### Shared and documentation
- `packages/ui/src/button.module.css`
- `docs/design/reference-guide.md`
- `docs/architecture/phase-02f-change-plan.md`
- `docs/architecture/phase-02f-handover.md`

## Dependencies and backend boundary

- No dependency or lockfile changes; `pnpm install` is not required.
- No API, database, Prisma, Docker, environment, authentication or payment changes.
- Admin and Company sample actions remain local preview only.
- Storefront cart, wishlist and quotation selections remain the existing guest-side local preview state.
- Real login/session/2FA, server-side persistence, inventory reservation, checkout/payment, live quotation/order mutations, refunds, settlement and support submission remain backend/provider work.

## Verification performed in the build environment

- All 13 CSS files parse without syntax errors.
- All repository JSON files parse successfully.
- The 7 changed TSX files pass TypeScript transpilation syntax checks.
- Static interaction audit found no enabled HTML `<button>` without an action handler or submit behavior. The Storefront Help item remains intentionally disabled and labelled as coming soon.
- Changed-file inventory matches the Phase 02F plan; no new package or lockfile changes were made.

## Verification not performed

Full project typecheck, ESLint and Next.js production builds were not run in this environment. The supplied project requires Node `>=24.23.0 <25`; the available build container has Node `22.16.0` and does not have pnpm installed. The syntax check used the globally available TypeScript `5.8.3`, not the project's pinned workspace TypeScript version.

## User verification commands

Run from the repository root on the project's Node 24.23+ / pnpm 12.26 environment:

```powershell
pnpm --filter @souq-smart/ui typecheck

pnpm --filter @souq-smart/storefront typecheck
pnpm --filter @souq-smart/storefront lint
pnpm --filter @souq-smart/storefront build

pnpm --filter @souq-smart/admin typecheck
pnpm --filter @souq-smart/admin lint
pnpm --filter @souq-smart/admin build

pnpm --filter @souq-smart/company typecheck
pnpm --filter @souq-smart/company lint
pnpm --filter @souq-smart/company build
```

No Docker or database startup is required for this phase.

For visual review, run the three frontends separately:

```powershell
pnpm --filter @souq-smart/storefront dev
pnpm --filter @souq-smart/admin dev -- --port 3001
pnpm --filter @souq-smart/company dev -- --port 3002
```

Review English and Arabic at desktop, tablet and narrow mobile widths. Check menu Escape behavior, global/local table search, status filters, record detail panels, local preview actions, product-card interactions, reduced-motion behavior and keyboard focus.

## Remaining limitations

This phase improves the current frontend preview experience; it does not turn sample data into live marketplace data. Do not treat a local toast/status change as a persisted company approval, payment, stock update, order transition or customer submission.
