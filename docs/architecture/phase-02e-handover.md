# Phase 02E — Admin & Company Portals Handover

## Delivered applications

Two independent Next.js 16.5.1 applications have been implemented within the existing pnpm workspace. They reuse the existing `@souq-smart/ui` package and the new dependency-free shared `Icon` primitive.

### Admin Portal — 9 approved views

| View | Route |
|---|---|
| Overview | `/en` · `/ar` |
| Products | `/en/products` · `/ar/products` |
| Companies | `/en/companies` · `/ar/companies` |
| Quotations | `/en/quotations` · `/ar/quotations` |
| Orders | `/en/orders` · `/ar/orders` |
| Payments | `/en/payments` · `/ar/payments` |
| Access & roles | `/en/access` · `/ar/access` |
| Support | `/en/support` · `/ar/support` |
| Settings | `/en/settings` · `/ar/settings` |

Included: overview metrics and activity chart, searchable/filterable moderation tables, local company/product review actions, quotation and order oversight, payment/reconciliation preview, staff role matrix, mandatory Admin/Super Admin 2FA policy display, support case status preview, and gated commercial/legal settings.

### Company Portal — 8 approved views

| View | Route |
|---|---|
| Overview | `/en` · `/ar` |
| Quotation requests | `/en/requests` · `/ar/requests` |
| Offers | `/en/offers` · `/ar/offers` |
| Orders | `/en/orders` · `/ar/orders` |
| Installation | `/en/installation` · `/ar/installation` |
| Products & inventory | `/en/products` · `/ar/products` |
| Support | `/en/support` · `/ar/support` |
| Company profile | `/en/profile` · `/ar/profile` |

Included: company dashboard, request review and clarification preview, local offer drafts, vendor order fulfillment status preview, shared-catalog offer and stock preview, support ticket drafts, general company profile editing, legal-change review state, and selling pause/resume preview.

## UX and accessibility

- Separate visual identity within one brand system: Admin uses blue/navy; Company uses teal/navy.
- Responsive sidebar with mobile drawer and overlay.
- Global search filters the current resource view; resource tables include status filters and record detail panels.
- English/Arabic routes, RTL/LTR document direction, localized labels and sample data.
- Visible preview labels, status states, empty states, keyboard focus styles and reduced-motion support.
- CSS Modules keep each portal's visual implementation inside its owning feature.

## Business and security boundaries

- These are front-end preview workspaces only. Sample records and local actions do not write to a server or persist to the production platform.
- Front-end role visibility is not authorization. The API must enforce staff roles, ownership, company approval and cross-vendor isolation when backend integration begins.
- Admin and Super Admin are shown with mandatory 2FA. Real authentication, sessions and 2FA verification are not implemented in this phase.
- A company cannot sell until vendor approval. The company portal sample represents an already-approved seller account.
- Installation access is explicitly gated because installation-provider approval is separate from product-selling approval.
- Existing catalog offers and stock can be previewed. New shared products and shared specification/media changes remain subject to admin review.
- General company profile fields are separated from legal identity fields; legal changes are marked for review.
- Commission rates, subscription fees, payment providers, settlement schedules, taxes, refunds and other undecided commercial policies remain unconfigured. No financial action is executed.

## Installation

Extract the ZIP into the repository root:

`B:\Souq_Smart_Starter_Foundation\souq-smart`

Choose **Replace files** when prompted. The archive contains only the Phase 02E paths and its documentation; it does not replace the Storefront, API, database, environment files or unrelated workspace packages.

No new dependency was added. `pnpm install` is not required for this phase.

## Verification commands

Run from the repository root:

```powershell
pnpm --filter @souq-smart/ui typecheck

pnpm --filter @souq-smart/admin typecheck
pnpm --filter @souq-smart/admin lint
pnpm --filter @souq-smart/admin build

pnpm --filter @souq-smart/company typecheck
pnpm --filter @souq-smart/company lint
pnpm --filter @souq-smart/company build
```

Run the applications on separate ports:

```powershell
pnpm --filter @souq-smart/admin dev -- --port 3001
pnpm --filter @souq-smart/company dev -- --port 3002
```

Manual review:
- Check each of the 9 Admin and 8 Company views in English and Arabic.
- Verify the language switch preserves the current view and updates RTL/LTR direction.
- Verify sidebar navigation, mobile drawer, notifications/profile menus and global search.
- Test status filters, record detail panels, local approval/revision/support actions, offer draft form, stock preview, selling pause/resume and profile form.
- Confirm installation remains gated and legal profile changes are marked for review.
- Confirm preview-only notices are visible and no real server action is implied.
- Review 1440px desktop, tablet and narrow mobile layouts; check reduced-motion preference and keyboard focus.

## Next phase boundary

Phase 02F should reconcile the three frontends, verify end-to-end navigation and shared visual quality, then prepare the API integration contracts. Do not connect these preview actions to real business records until endpoint permissions, DTOs, persistence, audit behavior and unresolved commercial/legal decisions are reviewed.
