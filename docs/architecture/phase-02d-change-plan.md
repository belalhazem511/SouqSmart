# Phase 02D — Customer Commerce & Account Experience

Task: Implement the customer-facing commerce and post-purchase experience in the existing Souq Smart storefront.

Feature / owner: `apps/storefront` / customer-experience feature.

Requirement / acceptance criteria:
- Deliver the 25 customer views in the approved sitemap groups: Quotation (9 wizard steps), Checkout (Cart, Checkout, Success, Pending, Failed), Account (Overview, Wishlist, Addresses, Notifications, Security, Quotations), and Orders (Orders, Details, Installation, Return, Review).
- Keep one unified guest cart grouped visually into seller baskets; persist guest cart, wishlist, and quotation product selections locally and safely.
- Product actions add items to the same cart/wishlist/quotation state across the homepage, catalog, and product detail views.
- Checkout is a UI preview only. Registration is required before purchase; no order is submitted and no payment is processed in this frontend-only phase.
- Quotation wizard contains Property, Rooms, Devices, Installation, Brand, Company, Review, Assistance, and Request Details steps. Quotation requests require registration; no request is submitted in this preview.
- Account, order, quotation, notification, address, and fulfillment examples are clearly labelled illustrative preview data. No live account, order, delivery, refund, review, or support claims are made.
- Arabic/English parity, RTL/LTR, keyboard access, responsive layouts, calm checkout motion, and reduced-motion support are maintained.

Files:

CREATE
- `apps/storefront/src/features/customer-experience/state/customer-experience.types.ts` — shared local cart, wishlist, and quotation-draft state types.
- `apps/storefront/src/features/customer-experience/state/CustomerExperienceProvider.tsx` — guest preview state and safe localStorage persistence.
- `apps/storefront/src/features/customer-experience/data/customer-experience.data.ts` — explicitly illustrative order, quotation, and notification fixtures derived from the current product catalog.
- `apps/storefront/src/features/customer-experience/utils/format-price.ts` — shared EGP formatting helper for customer flows.
- `apps/storefront/src/features/customer-experience/components/CustomerPageHeader.tsx` — consistent customer page heading and preview note.
- `apps/storefront/src/features/customer-experience/components/CustomerSectionNav.tsx` — account section navigation.
- `apps/storefront/src/features/customer-experience/components/CartPage.tsx` — unified cart with seller-grouped baskets and quantity/removal controls.
- `apps/storefront/src/features/customer-experience/components/CheckoutPage.tsx` — address, shipping, payment-method and review UI with registration gate.
- `apps/storefront/src/features/customer-experience/components/CheckoutResultPage.tsx` — clearly illustrative success/pending/failed checkout states.
- `apps/storefront/src/features/customer-experience/components/QuotationWizard.tsx` — nine-step property-to-request quotation preview.
- `apps/storefront/src/features/customer-experience/components/AccountOverviewPage.tsx` — customer workspace overview.
- `apps/storefront/src/features/customer-experience/components/WishlistPage.tsx` — saved products from shared local state.
- `apps/storefront/src/features/customer-experience/components/AddressesPage.tsx` — local preview address management.
- `apps/storefront/src/features/customer-experience/components/NotificationsPage.tsx` — illustrative notification center.
- `apps/storefront/src/features/customer-experience/components/SecurityPage.tsx` — account security preview with authentication actions gated until the auth phase.
- `apps/storefront/src/features/customer-experience/components/AccountQuotationsPage.tsx` — illustrative quotation list and statuses.
- `apps/storefront/src/features/customer-experience/components/OrdersPage.tsx` — illustrative order list and status filters.
- `apps/storefront/src/features/customer-experience/components/OrderDetailsPage.tsx` — parent order and seller sub-order detail view.
- `apps/storefront/src/features/customer-experience/components/OrderInstallationPage.tsx` — illustrative installation milestones.
- `apps/storefront/src/features/customer-experience/components/OrderReturnPage.tsx` — return request form preview; no submission.
- `apps/storefront/src/features/customer-experience/components/OrderReviewPage.tsx` — verified-purchase review form preview; no publication.
- `apps/storefront/src/features/customer-experience/customer-experience.module.css` — responsive styles for all customer-experience views.
- `apps/storefront/src/app/[locale]/cart/page.tsx` — cart route.
- `apps/storefront/src/app/[locale]/checkout/page.tsx` — checkout route.
- `apps/storefront/src/app/[locale]/checkout/success/page.tsx` — illustrative success state route.
- `apps/storefront/src/app/[locale]/checkout/pending/page.tsx` — illustrative pending state route.
- `apps/storefront/src/app/[locale]/checkout/failed/page.tsx` — illustrative failed state route.
- `apps/storefront/src/app/[locale]/quotations/new/page.tsx` — quotation wizard route.
- `apps/storefront/src/app/[locale]/account/page.tsx` — account overview route.
- `apps/storefront/src/app/[locale]/account/wishlist/page.tsx` — wishlist route.
- `apps/storefront/src/app/[locale]/account/addresses/page.tsx` — addresses route.
- `apps/storefront/src/app/[locale]/account/notifications/page.tsx` — notifications route.
- `apps/storefront/src/app/[locale]/account/security/page.tsx` — security route.
- `apps/storefront/src/app/[locale]/account/quotations/page.tsx` — account quotations route.
- `apps/storefront/src/app/[locale]/orders/page.tsx` — order list route.
- `apps/storefront/src/app/[locale]/orders/[id]/page.tsx` — order detail route.
- `apps/storefront/src/app/[locale]/orders/[id]/installation/page.tsx` — installation detail route.
- `apps/storefront/src/app/[locale]/orders/[id]/return/page.tsx` — return request route.
- `apps/storefront/src/app/[locale]/orders/[id]/review/page.tsx` — review route.
- `docs/architecture/phase-02d-handover.md` — route map, fixture boundaries, install and verification steps.

MODIFY
- `apps/storefront/src/app/[locale]/layout.tsx` — mount the customer experience provider around the existing storefront shell.
- `apps/storefront/src/components/layout/SiteHeader.tsx` — connect account, notifications, and cart links; show the shared cart count.
- `apps/storefront/src/components/layout/StorefrontChrome.tsx` — enable the quotation, orders, account, quotations, and wishlist navigation routes with correct active states.
- `apps/storefront/src/features/home/components/ProductCard.tsx` — connect product-card wishlist and add-to-cart actions to shared state.
- `apps/storefront/src/features/products/components/CatalogProductGrid.tsx` — connect catalog wishlist and quick-add actions to shared state.
- `apps/storefront/src/features/products/components/ProductPurchasePanel.tsx` — enable add-to-cart and add-to-quotation actions using the selected offer, variant, color, and quantity.
- `apps/storefront/src/features/home/components/AssistanceCard.tsx` — route the existing homepage assistance CTA into the quotation wizard.
- `apps/storefront/src/features/products/products.module.css` — style the product purchase feedback message.
- `apps/storefront/src/components/layout/storefront-shell.module.css` — style interactive header links and the cart-count badge.
- `apps/storefront/messages/en.json` — add English customer-commerce namespaces and navigation/header labels.
- `apps/storefront/messages/ar.json` — add matching Arabic customer-commerce namespaces and navigation/header labels.

Existing code to reuse:
- `productCatalog`, `getProductBySlug`, `getDefaultOffer`, `isProductInStock`, `companyDirectory`, and `brandDirectory`.
- Existing Next.js locale routing, `next-intl`, `@souq-smart/ui` Button, Motion, Lucide icons, design tokens, and layout shell.
- Existing sitemap and original customer screenshots retained in `docs/design/references/`.

Dependencies / API / DB / security impact:
- No new dependencies, API, database, migrations, environment variables, Docker, or backend changes.
- Guest cart, wishlist, and quote-product selections use localStorage only. This is not an authenticated cart and does not replace backend price/stock/compatibility validation.
- No card data is stored. Payment, checkout submission, account authentication, quotation submission, order mutation, delivery, return, and review publication remain unavailable until their approved backend/provider workflows exist.
- Do not hardcode undecided tax, shipping, return, warranty, consultation, subscription, or payment-provider policies.

Verification:
- Validate English/Arabic JSON parse and key parity.
- Validate all local imports, route paths, product fixture references, and CSS module class references.
- Run storefront typecheck, lint, and production build in the user's Node 24.23+ / pnpm 12.26 environment.
- Manually verify add/remove/update cart across routes, seller grouping, wishlist persistence, quotation step progression, checkout gate, account pages, order detail/action previews, Arabic/English switching, mobile layouts, and reduced-motion behavior.

Out of scope:
- Authentication screens and real sessions (next Auth phase).
- Help center, support ticket submission, Admin and Company portals.
- Real order/quotation submission, payment processing, stock reservation, shipping rates, installation scheduling, return/refund processing, or review publication.
