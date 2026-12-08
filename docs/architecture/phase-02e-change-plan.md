# Phase 02E — Admin & Company Portals Change Plan

Task: Implement the bilingual, responsive Admin Portal and Company Portal using the approved 9-view and 8-view sitemap groups.

Feature owners:
- `apps/admin/src/features/admin-portal/` — platform administration.
- `apps/company/src/features/company-portal/` — approved vendor workspace.
- `packages/ui/` — one small, genuinely shared icon primitive.

Requirements / acceptance criteria:
- Admin views: Overview, Products, Companies, Quotations, Orders, Payments, Access, Support, Settings.
- Company views: Overview, Requests, Offers, Orders, Installation, Products, Support, Profile.
- English/Arabic with RTL/LTR, responsive layouts, accessible controls, reduced-motion support, premium reference-led styling.
- Search, status filters, local status actions, forms, mobile navigation, notification/profile menus and language switching must work in the preview UI.
- Sample data must be visibly identified as preview/demo data. No live action may be implied.
- Reflect mandatory Admin/Super Admin 2FA, company approval before selling, legal-profile review, existing-product offers and installation-provider approval boundaries.
- No Docker, backend, database, real authentication, payments, commissions, subscriptions, real company approvals or production writes.

## Exact file plan

### Shared UI
- CREATE `packages/ui/src/icon.tsx` — small dependency-free SVG icon primitive reused by both portals.
- MODIFY `packages/ui/src/index.ts` — export the shared icon primitive and its name type.

### Admin application
- MODIFY `apps/admin/src/app/globals.css` — establish the Admin portal design tokens, typography, reset and reduced-motion baseline.
- MODIFY `apps/admin/src/app/layout.tsx` — update root metadata and document shell.
- MODIFY `apps/admin/src/app/page.tsx` — redirect root entry to `/en`.
- CREATE `apps/admin/src/app/[locale]/layout.tsx` — validate locale, generate `en`/`ar`, apply RTL/LTR wrapper.
- CREATE `apps/admin/src/app/[locale]/page.tsx` — render the Admin overview route.
- CREATE `apps/admin/src/app/[locale]/[section]/page.tsx` — render the eight remaining approved Admin sections using static route params.
- CREATE `apps/admin/src/components/layout/LocaleDocumentAttributes.tsx` — synchronize document `lang` and `dir` with the active locale.
- CREATE `apps/admin/src/features/admin-portal/types/admin-portal.types.ts` — section, status and record contracts.
- CREATE `apps/admin/src/features/admin-portal/data/admin-portal.data.ts` — localized copy, navigation and explicitly illustrative admin records.
- CREATE `apps/admin/src/features/admin-portal/components/AdminPortalShell.tsx` — sidebar, topbar, responsive menu, search, locale switch and account/notification menus.
- CREATE `apps/admin/src/features/admin-portal/components/AdminSectionContent.tsx` — overview analytics, resource tables, filters, approval/revision actions, access policy and settings states.
- CREATE `apps/admin/src/features/admin-portal/components/AdminWorkspace.tsx` — compose the shell and active section.
- CREATE `apps/admin/src/features/admin-portal/admin-portal.module.css` — Admin-only layout, components, responsive and motion styles.

### Company application
- MODIFY `apps/company/src/app/globals.css` — establish the Company portal design tokens, typography, reset and reduced-motion baseline.
- MODIFY `apps/company/src/app/layout.tsx` — update root metadata and document shell.
- MODIFY `apps/company/src/app/page.tsx` — redirect root entry to `/en`.
- CREATE `apps/company/src/app/[locale]/layout.tsx` — validate locale, generate `en`/`ar`, apply RTL/LTR wrapper.
- CREATE `apps/company/src/app/[locale]/page.tsx` — render the Company overview route.
- CREATE `apps/company/src/app/[locale]/[section]/page.tsx` — render the seven remaining approved Company sections using static route params.
- CREATE `apps/company/src/components/layout/LocaleDocumentAttributes.tsx` — synchronize document `lang` and `dir` with the active locale.
- CREATE `apps/company/src/features/company-portal/types/company-portal.types.ts` — section, status and record contracts.
- CREATE `apps/company/src/features/company-portal/data/company-portal.data.ts` — localized copy, navigation and explicitly illustrative vendor records.
- CREATE `apps/company/src/features/company-portal/components/CompanyPortalShell.tsx` — sidebar, topbar, responsive menu, search, locale switch and account/notification menus.
- CREATE `apps/company/src/features/company-portal/components/CompanySectionContent.tsx` — overview, request/offer/order/installation/product/support tables and profile editor.
- CREATE `apps/company/src/features/company-portal/components/CompanyWorkspace.tsx` — compose the shell and active section.
- CREATE `apps/company/src/features/company-portal/company-portal.module.css` — Company-only layout, components, responsive and motion styles.

### Documentation
- CREATE `docs/architecture/phase-02e-change-plan.md` — exact path and scope plan (this file).
- CREATE `docs/architecture/phase-02e-handover.md` — routes, interactions, preview boundaries, installation and verification.

## Existing code to reuse
- Existing `apps/admin` and `apps/company` Next.js 16.5.1 scaffolds from Phase 01B/01D.
- Existing `packages/ui` workspace package and existing `@souq-smart/ui` app dependency.
- Existing pnpm workspace, TypeScript, ESLint and Tailwind v4 configuration.
- Approved sitemap and reference screenshots under `docs/design/`.

## Dependencies / API / DB / security impact
- No new dependencies; no lockfile changes.
- No API, Prisma, database, environment or Docker changes.
- All displayed records and local actions are preview-only. Backend authorization remains mandatory later; frontend visibility is not security enforcement.
- Admin 2FA is displayed as a required policy for Admin and Super Admin; no authentication/session is implemented.
- Company actions do not approve a real vendor, publish a real offer, change inventory, send an offer or update a live order.
- Subscription, commission, tax, settlement and payment policies remain unconfigured pending approved decisions.

## Verification
- Inspect every planned archive path and verify no unrelated storefront files are included.
- ZIP integrity, duplicate-path check, TypeScript syntax/static checks, import resolution, route inventory, localization parity and CSS class checks.
- User-run checks: `pnpm --filter @souq-smart/admin typecheck`, `lint`, `build`; repeat for `@souq-smart/company`; `pnpm --filter @souq-smart/ui typecheck`.
- Manual review in both locales and mobile/desktop breakpoints, including local actions and preview-only notices.

Out of scope: real login, API integration, database persistence, live permissions, payment/settlement execution, subscription activation, actual approval/rejection, file upload and provider integrations.
