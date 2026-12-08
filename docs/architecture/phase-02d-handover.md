# Phase 02D — Customer Commerce & Account Experience Handover

## Delivered scope

The customer storefront now includes the full customer-facing preview journey:

- Cart: one guest cart, visually grouped by seller, with quantity and removal controls.
- Checkout: delivery, shipping preference, payment preference, order summary, and registration gate.
- Checkout result routes: illustrative success, pending, and failed states.
- Quotation wizard: Property, Rooms, Devices, Installation, Brand, Company, Review, Assistance, and Request Details.
- Account: overview, wishlist, addresses, notifications, security preview, and quotation history.
- Orders: order list, parent-order details with seller sub-orders, installation milestones, return-request preview, and review preview.
- Shared guest state: cart, wishlist, and quotation product selections persist in localStorage on the current device.
- Product actions: homepage cards, catalog cards, and product detail actions share the same local cart and wishlist state.
- Catalog quick-add: adds the selected preferred/available offer to the shared guest cart.
- Arabic and English labels are supplied for all customer-facing views, with RTL/LTR inherited from the locale layout.

## Route map

| Route | Purpose |
|---|---|
| `/[locale]/cart` | Guest cart grouped by seller |
| `/[locale]/checkout` | Delivery, shipping, payment and review preview |
| `/[locale]/checkout/success` | Illustrative success state |
| `/[locale]/checkout/pending` | Illustrative pending state |
| `/[locale]/checkout/failed` | Illustrative failed state |
| `/[locale]/quotations/new` | Nine-step quotation wizard |
| `/[locale]/account` | Customer account overview |
| `/[locale]/account/wishlist` | Saved products |
| `/[locale]/account/addresses` | Local address preview |
| `/[locale]/account/notifications` | Notification center preview |
| `/[locale]/account/security` | Authentication/security placeholder |
| `/[locale]/account/quotations` | Quotation history preview |
| `/[locale]/orders` | Order history preview |
| `/[locale]/orders/[id]` | Parent order and seller sub-orders |
| `/[locale]/orders/[id]/installation` | Installation milestones preview |
| `/[locale]/orders/[id]/return` | Return request form preview |
| `/[locale]/orders/[id]/review` | Product review form preview |

## Data and safety boundaries

- Cart, wishlist, and selected quotation products are guest-only local state. This is not an authenticated or server-side cart.
- Sample orders, quotations, and notifications are illustrative fixtures.
- Checkout form preparation does not place an order, reserve stock, calculate final shipping/tax, or process payment.
- Checkout result pages are visual examples only; no payment provider is called.
- Quotation completion does not submit or send a request to any company.
- Address changes are held in the current page session only.
- Return and review forms only prepare a local preview; no return, refund, or review is submitted.
- Backend validation must remain authoritative for prices, inventory, compatibility, seller eligibility, shipping, tax, commissions, and financial snapshots.
- No Docker, PostgreSQL, API, authentication, or backend service is required for this phase.

## Installation

Extract the ZIP into the repository root:

`B:\Souq_Smart_Starter_Foundation\souq-smart`

Allow replacement of the listed modified files. No new dependencies are introduced, so `pnpm install` is not required.

## Verification

Run from the repository root:

```powershell
pnpm --filter @souq-smart/storefront typecheck
pnpm --filter @souq-smart/storefront lint
pnpm --filter @souq-smart/storefront build
```

Then run:

```powershell
pnpm dev:storefront
```

Manual checks:
- Add products from homepage, catalog quick-add, and product details; confirm the header cart count updates.
- Refresh and confirm guest cart and wishlist remain.
- Change quantities and remove cart items.
- Confirm cart rows group by the correct seller and subtotals match.
- Verify checkout requires customer registration for a real purchase and remains preview-only.
- Complete all nine quotation wizard steps in English and Arabic.
- Check all account and order routes, including sample order action pages.
- Verify responsive behavior and reduced-motion settings.
- Confirm no real order, payment, quotation, return, or review is submitted.

## Next phase boundary

Authentication, real customer sessions, server-side cart, checkout submission, payment-provider integration, order/quotation persistence, and live account data are intentionally deferred to later backend-connected phases.
