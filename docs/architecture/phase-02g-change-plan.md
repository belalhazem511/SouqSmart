# Phase 02G — Customer Experience Completion

Status: approved frontend-only implementation scope.

## Task
Complete the customer-facing identity, help, support, account settings, shipment tracking, and returns/refund-preview journeys in the Storefront.

## Feature / owner
- Application: `apps/storefront`
- Feature owner: `apps/storefront/src/features/customer-services/`
- Existing commerce owner reused: `apps/storefront/src/features/customer-experience/`

## Requirements / acceptance criteria
1. Provide five bilingual auth views: Login, Register, Verify Email, Forgot Password, and Reset Password.
2. Auth forms validate locally and navigate through the preview flow, but never create a session, send email, verify an address, or change a password.
3. Provide a Help Center with searchable FAQs, category filters, and links to policy summaries and support.
4. Provide a Support Center where a visitor can create local preview tickets, inspect them, and append local replies. Attachment names may be previewed, but file bytes are not uploaded.
5. Provide editable account profile and notification preferences stored on the current device.
6. Provide shipment detail pages for existing sample orders, with explicitly illustrative carrier references and timeline events.
7. Upgrade the existing return form to support item/quantity/reason/details/evidence-name preview, and persist local prepared requests. Do not calculate refunds or assert eligibility, time windows, or policy outcomes.
8. Provide a returns-history view for locally prepared requests.
9. Keep English/Arabic, RTL/LTR, keyboard access, responsive behavior, and reduced-motion support.
10. Clearly label all customer-services data and actions as local preview. No backend, database, Docker, or dependency changes.

## Exact file plan

### CREATE — feature implementation
- `apps/storefront/src/features/customer-services/state/customer-services.types.ts` — local preview state and public context types.
- `apps/storefront/src/features/customer-services/state/CustomerServicesProvider.tsx` — device-local state store, persistence, ticket/return/profile/preference actions; never stores passwords or uploaded file bytes.
- `apps/storefront/src/features/customer-services/data/customer-services.data.ts` — help categories/FAQ identifiers and illustrative shipment fixtures.
- `apps/storefront/src/features/customer-services/components/AuthPage.tsx` — shared auth form presentation and local preview flow for five auth routes.
- `apps/storefront/src/features/customer-services/components/HelpCenterPage.tsx` — searchable help, categories, FAQ accordion and support/policy navigation.
- `apps/storefront/src/features/customer-services/components/PoliciesPage.tsx` — bilingual policy summaries with unresolved/legal-review caveats.
- `apps/storefront/src/features/customer-services/components/SupportCenterPage.tsx` — ticket creation, ticket selection/details, local replies and attachment-name preview.
- `apps/storefront/src/features/customer-services/components/AccountSettingsPage.tsx` — editable profile and notification preferences, plus local-preview-data clearing.
- `apps/storefront/src/features/customer-services/components/ShipmentTrackingPage.tsx` — shipment cards and illustrative per-seller tracking timelines.
- `apps/storefront/src/features/customer-services/components/ReturnsHistoryPage.tsx` — history of locally prepared return previews.
- `apps/storefront/src/features/customer-services/customer-services.module.css` — feature-owned responsive styles and restrained motion.
- `apps/storefront/src/components/customer/CustomerPageHeader.tsx` — app-level reusable customer page heading.
- `apps/storefront/src/components/customer/CustomerSectionNav.tsx` — app-level reusable account navigation.
- `apps/storefront/src/components/customer/customer-navigation.module.css` — shared account navigation styles.

### CREATE — App Router routes
- `apps/storefront/src/app/[locale]/auth/login/page.tsx` — Login route.
- `apps/storefront/src/app/[locale]/auth/register/page.tsx` — Register route.
- `apps/storefront/src/app/[locale]/auth/verify/page.tsx` — Email verification preview route.
- `apps/storefront/src/app/[locale]/auth/forgot-password/page.tsx` — Password recovery request preview route.
- `apps/storefront/src/app/[locale]/auth/reset-password/page.tsx` — Password reset preview route.
- `apps/storefront/src/app/[locale]/help/page.tsx` — Help Center route.
- `apps/storefront/src/app/[locale]/help/policies/page.tsx` — Policies route.
- `apps/storefront/src/app/[locale]/support/page.tsx` — Support ticket workspace route.
- `apps/storefront/src/app/[locale]/account/settings/page.tsx` — Account settings route.
- `apps/storefront/src/app/[locale]/account/returns/page.tsx` — Local return-preview history route.
- `apps/storefront/src/app/[locale]/orders/[id]/tracking/page.tsx` — Static-param sample shipment tracking route.

### MODIFY — existing app integration
- `apps/storefront/src/app/[locale]/layout.tsx` — mount the new customer-services provider around the existing Storefront experience.
- `apps/storefront/src/components/layout/StorefrontChrome.tsx` — enable Help navigation and active-route state.
- `apps/storefront/src/components/layout/StorefrontFooter.tsx` — link Help, Privacy, and Terms to the Help/Policies routes.
- `apps/storefront/src/features/customer-experience/components/CustomerSectionNav.tsx` — preserve the established import path as a re-export of the app-level account navigation.
- `apps/storefront/src/features/customer-experience/components/CustomerPageHeader.tsx` — preserve the established import path as a re-export of the app-level customer page header.
- `apps/storefront/src/features/customer-experience/components/AccountOverviewPage.tsx` — expose sign-in/register and customer-service entry points while preserving the existing overview layout.
- `apps/storefront/src/features/customer-experience/components/SecurityPage.tsx` — replace unavailable placeholders with clear guest-preview guidance and working auth/recovery links.
- `apps/storefront/src/features/customer-experience/components/OrderDetailsPage.tsx` — add a dedicated tracking action and support entry point.
- `apps/storefront/src/features/customer-experience/components/OrderReturnPage.tsx` — upgrade the existing preview form and persist prepared return previews locally.
- `apps/storefront/messages/en.json` — add English Auth, Help, Support, settings, tracking, return-history and navigation/footer messages.
- `apps/storefront/messages/ar.json` — add equivalent Arabic messages and maintain key parity.

### CREATE — documentation
- `docs/architecture/phase-02g-change-plan.md` — this exact-path implementation plan.
- `docs/architecture/phase-02g-handover.md` — delivered routes, local-only boundaries, verification and manual QA.

## Existing code to reuse
- `CustomerExperienceProvider` external-store/localStorage pattern.
- Existing `sampleOrders`, `getSampleOrderById`, product lookup and localized product messages.
- Existing `CustomerPageHeader` and account navigation are promoted to app-level customer components while their existing feature import paths remain compatible through re-exports.
- StorefrontChrome/Footer, next-intl route helpers, and current design tokens.
- Existing `Orders.return` namespace and route for the return request.

## Dependencies / API / DB / security impact
- No new dependencies, package manifests, lockfile, API, Prisma, database, environment or Docker changes.
- No authentication/session creation, email delivery, verification, password reset, file upload, ticket submission, shipment-provider request, return submission, refund calculation, or refund processing.
- Password fields remain component-local and are never persisted. Auth preview stores no password or verification code.
- Ticket/profile/return preview data is stored only in the current browser's localStorage. Only attachment filenames are retained; file contents are not read or uploaded. A clear-local-preview action is provided.
- Frontend visibility is not authorization. All live workflows remain deferred to backend/provider integration and approved policy decisions.

## Verification
- Validate both locale JSON files and key parity.
- Validate route/component imports and TypeScript/TSX syntax.
- Run Storefront typecheck, lint and production build when the pinned Node 24.23+/pnpm 12.26 toolchain is available.
- Manual QA: all auth flows; FAQ search/category/accordion; create/select/reply to tickets; edit settings and notifications; track each sample order and seller shipment; prepare return preview with evidence filenames; review returns history; clear local preview data; English/Arabic RTL/LTR; keyboard, mobile and reduced motion.

## Out of scope
- Real identity, sessions, Google OAuth, email/SMS, backend endpoints, database schema, live carrier integration, refunds/payments, approved legal return policy, production support operations, admin/company after-sales screens, and Docker.
