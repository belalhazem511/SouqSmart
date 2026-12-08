# Phase 02G — Customer Experience Completion Handover

## Delivered scope

Phase 02G completes the customer-facing preview journeys in the Storefront. It adds no backend, database, Docker, environment or dependency changes.

### Authentication preview
Routes:
- `/[locale]/auth/login`
- `/[locale]/auth/register`
- `/[locale]/auth/verify`
- `/[locale]/auth/forgot-password`
- `/[locale]/auth/reset-password`

The forms validate locally and demonstrate the intended navigation. They do not create accounts, authenticate users, open sessions, send email, verify email addresses, call Google OAuth, or change passwords. Passwords and verification codes are never persisted. The short-lived registration/recovery email draft remains in browser memory only.

### Help and policies
Routes:
- `/[locale]/help`
- `/[locale]/help/policies`

Help includes searchable FAQ answers, category filters, expandable answers, policy section anchors and a Support Center entry point. Policy summaries are explicitly marked as drafts pending legal and operating approval.

### Support Center
Route:
- `/[locale]/support`

Visitors can create local ticket previews, choose a category/priority, view their ticket, and append follow-up messages. The browser stores ticket text and selected attachment filenames only. File contents are never read, uploaded or retained. No ticket is delivered to a support team and no agent response is simulated.

### Account settings
Route:
- `/[locale]/account/settings`

Profile fields and notification preferences are stored in this browser preview. The language selector changes the current locale. The page includes links to account security and support, and a confirmation flow to clear customer-services preview data. The clear action does not remove the existing commerce cart or wishlist.

### Shipment tracking
Route:
- `/[locale]/orders/[id]/tracking`

Static sample routes are generated from the existing sample orders. Each seller sub-order has a separate illustrative shipment timeline and a clearly fake `PREVIEW-*` tracking reference. Carrier, locations, dates and events are sample data only; there is no carrier API, live tracking, ETA or delivery confirmation.

### Returns and refunds
Routes:
- Existing `/[locale]/orders/[id]/return` upgraded with item, quantity, reason, details and evidence-filename preview.
- New `/[locale]/account/returns` lists locally prepared return previews.

Only evidence filenames are saved. The frontend does not calculate a refund amount, evaluate legal eligibility, submit a return, arrange pickup, inspect an item, reverse commission or process a refund. Return windows and conditions remain pending policy approval.

## Shared architecture

- Added `customer-services` as a feature-first Storefront module.
- Added a dedicated `CustomerServicesProvider` using an external-store subscription and localStorage persistence.
- Promoted the reusable customer page header and account navigation into `apps/storefront/src/components/customer/`; existing customer-experience import paths remain compatible through re-exports.
- Enabled the existing Help sidebar item and connected footer Help, Privacy and Terms links.
- Added the Returns and Settings items to the account navigation.
- Reused the existing sample order fixtures, product lookup, next-intl routing and design tokens.
- Added matching English and Arabic messages. RTL/LTR follows the active locale.

## Local preview data and privacy

Storage key: `souq-smart:customer-services-preview:v1`

Persisted locally:
- Customer profile fields and notification preferences.
- Support ticket text, replies and attachment filenames.
- Prepared return-preview records and evidence filenames.

Not persisted:
- Passwords.
- Verification codes.
- Authentication sessions.
- Attachment bytes.

Do not enter sensitive personal, identity or payment data into this preview. Use Account Settings → Clear local preview data to remove the stored customer-services preview state. The existing cart and wishlist are intentionally separate.

## Exact implementation paths

### Created
- `apps/storefront/src/features/customer-services/state/customer-services.types.ts`
- `apps/storefront/src/features/customer-services/state/CustomerServicesProvider.tsx`
- `apps/storefront/src/features/customer-services/data/customer-services.data.ts`
- `apps/storefront/src/features/customer-services/components/AuthPage.tsx`
- `apps/storefront/src/features/customer-services/components/HelpCenterPage.tsx`
- `apps/storefront/src/features/customer-services/components/PoliciesPage.tsx`
- `apps/storefront/src/features/customer-services/components/SupportCenterPage.tsx`
- `apps/storefront/src/features/customer-services/components/AccountSettingsPage.tsx`
- `apps/storefront/src/features/customer-services/components/ShipmentTrackingPage.tsx`
- `apps/storefront/src/features/customer-services/components/ReturnsHistoryPage.tsx`
- `apps/storefront/src/features/customer-services/customer-services.module.css`
- `apps/storefront/src/components/customer/CustomerPageHeader.tsx`
- `apps/storefront/src/components/customer/CustomerSectionNav.tsx`
- `apps/storefront/src/components/customer/customer-navigation.module.css`
- `apps/storefront/src/app/[locale]/auth/login/page.tsx`
- `apps/storefront/src/app/[locale]/auth/register/page.tsx`
- `apps/storefront/src/app/[locale]/auth/verify/page.tsx`
- `apps/storefront/src/app/[locale]/auth/forgot-password/page.tsx`
- `apps/storefront/src/app/[locale]/auth/reset-password/page.tsx`
- `apps/storefront/src/app/[locale]/help/page.tsx`
- `apps/storefront/src/app/[locale]/help/policies/page.tsx`
- `apps/storefront/src/app/[locale]/support/page.tsx`
- `apps/storefront/src/app/[locale]/account/settings/page.tsx`
- `apps/storefront/src/app/[locale]/account/returns/page.tsx`
- `apps/storefront/src/app/[locale]/orders/[id]/tracking/page.tsx`
- `docs/architecture/phase-02g-change-plan.md`
- `docs/architecture/phase-02g-handover.md`

### Modified
- `apps/storefront/src/app/[locale]/layout.tsx`
- `apps/storefront/src/components/layout/StorefrontChrome.tsx`
- `apps/storefront/src/components/layout/StorefrontFooter.tsx`
- `apps/storefront/src/features/customer-experience/components/CustomerSectionNav.tsx`
- `apps/storefront/src/features/customer-experience/components/CustomerPageHeader.tsx`
- `apps/storefront/src/features/customer-experience/components/AccountOverviewPage.tsx`
- `apps/storefront/src/features/customer-experience/components/SecurityPage.tsx`
- `apps/storefront/src/features/customer-experience/components/OrderDetailsPage.tsx`
- `apps/storefront/src/features/customer-experience/components/OrderReturnPage.tsx`
- `apps/storefront/messages/en.json`
- `apps/storefront/messages/ar.json`

## Verification performed in the build environment

- TypeScript/TSX transpilation syntax check: 142 files, 0 syntax diagnostics.
- CSS parsing: 2 new CSS Modules, 0 parse errors.
- Locale JSON: both files parse and have identical key structure.
- Local `@/` import resolution: no missing Storefront imports.
- CSS Module class audit: no missing referenced classes in the new customer-services components or shared customer components.
- Feature boundary audit: customer-services components do not import customer-experience modules; the app route composes the existing order fixture with the new tracking view.
- ZIP integrity and exact changed-file inventory are checked when packaging.

## Verification not performed

The build container has Node 22.16.0, no pnpm and no project `node_modules`. The repository requires Node `>=24.23.0 <25` and pnpm `12.26.0`. Therefore the actual workspace typecheck, ESLint and Next.js production build were not run here. They must be run in the user's project environment.

## User verification commands

Run from the repository root:

```powershell
pnpm --filter @souq-smart/storefront typecheck
pnpm --filter @souq-smart/storefront lint
pnpm --filter @souq-smart/storefront build
```

No `pnpm install` is required for this phase; no dependency changed.

Run the Storefront:

```powershell
pnpm dev:storefront
```

Manual acceptance:
1. Visit Login → Register → Verify and confirm every screen is reachable; all notices must clearly say that no account, session or email is created.
2. Test Forgot Password → Reset Password; confirm no password changes and no email is sent.
3. Search Help topics, filter each category, open/close FAQs, and use policy section links.
4. Create a support ticket, select it, append a reply and verify it remains after refresh. Confirm the UI says it is local only.
5. Edit profile fields, toggle notification preferences, switch language and refresh.
6. Use Clear local preview data and confirm tickets, returns and profile preferences clear while cart/wishlist remain.
7. Open both sample orders and inspect each seller shipment timeline. Confirm all tracking references are labelled as sample data.
8. Prepare a return preview with a selected item, quantity, reason, details and evidence filenames; inspect Account → Returns. Confirm no refund amount or submitted status is shown.
9. Repeat in English and Arabic; verify RTL/LTR, keyboard focus, Escape where applicable, narrow mobile layout and reduced-motion behavior.

## Next phase boundary

Phase 02G is frontend-only. Live authentication, sessions, Google OAuth, email verification, password reset, support delivery, private file storage, live carrier integration, return eligibility, refund calculation and payment processing remain deferred to backend/provider phases and approved policies.
