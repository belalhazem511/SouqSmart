# Editing SouqSmart V18

## First run

Keep a copy of any local changes. Merge the patch into V17 at the root next to `package.json`. Keep all files that the ZIP does not contain. Either previous homepage update can already be installed. Use Node 24.23 or later in the 24.x series with pnpm 12.26.0.

Run `pnpm install --frozen-lockfile` once if dependencies are missing. Run `pnpm build` followed by `pnpm preview`. On Windows you can also use `START-PREVIEW.cmd`. Keep the terminal open. Use the same browser profile and host for all three tabs.

| Screen | English | Arabic |
| --- | --- | --- |
| Store | http://127.0.0.1:3000/en | http://127.0.0.1:3000/ar |
| Admin | http://127.0.0.1:3001/en | http://127.0.0.1:3001/ar |
| Company | http://127.0.0.1:3002/en | http://127.0.0.1:3002/ar |

For a storefront edit, stop the preview and run `pnpm dev:storefront` for live updates. Rebuild before starting the three-app preview again.

## Pick the smallest place to edit

Start inside `apps/storefront/src/features/` for the paths in this table. A component draws part of a screen. A hook (a function starting with `use`) manages its state and events. Data files supply the examples shown in the preview.

| Goal | Start here |
| --- | --- |
| Move a homepage section | `home/components/HomePageContent.tsx` |
| Adjust spacing between circles | `home/components/departments.module.css` and `home/home.module.css` |
| Edit a product price | `products/data/products.data.ts` in the seller offer and any affected variants |
| Change a product card or comparison | `products/components/catalog/CatalogProductCard.tsx` or `ProductCompareDialog.tsx` |
| Change product options or the buy panel | `products/components/detail/ProductOptions.tsx` or `PurchasePanel.tsx` |
| Adjust company search | `companies/components/directory/useCompanyDirectory.ts` |
| Edit checkout | `customer-experience/components/checkout/` has one file per step and `useCheckout.ts` for behavior |
| Edit quotation questions | `customer-experience/components/setup/` for rooms and installation, `selection/` for devices and suppliers, `wizard/` for navigation, contact and summary |
| Change login or support behavior | `customer-services/components/auth/useAuthForm.ts` or `customer-services/components/support/useSupportCenter.ts` |
| Check saved customer data | `customer-services/state/customerStorage.ts` for account features and `customer-experience/state/customer-storage.ts` for shopping |

For example, to rename a shipping option, find its translation key in `ShippingStep.tsx`. Edit both `apps/storefront/messages/en.json` and `ar.json`. Keep the internal option value unchanged. Select the option and verify the review step in both languages.

## Change a department

Open Admin and choose **Departments**. Enter both names and select one or more categories. The first category supplies the picture. Save and verify the new circle on the storefront, then select it to check the matching products. Removing a circle leaves catalog products intact.

For a permanent default, edit `defaultDepartments` in `packages/ui/src/department-config.ts`. Use a unique ID and existing keys from `categoryOptions`. A saved menu overrides the defaults. Check new defaults in a fresh browser profile. Adding a new category also requires catalog products with that category and a matching image.

## Shared layout and portal records

Use `packages/ui/styles/tokens.css` for shared fonts, palette, spacing and radii. Use feature CSS modules for page-specific layout and responsive rules. Keep both text directions in mind when changing margins or alignment.

The portal folders are `apps/admin/src/features/admin-portal/` and `apps/company/src/features/company-portal/`. Each contains data, types and components. Start with `AdminWorkspace.tsx` or `CompanyWorkspace.tsx` under components to follow a section. Admin overview, commerce and access use `AdminReferenceWorkspace.tsx`. Other admin records use `AdminRecords.tsx`. Company profile, installation, overview and records each have their own file.

Under `packages/ui/src/`, edit `PortalRecords.tsx` for the shared table, filter controls and headings. Edit `records.ts` for search matching and `usePortalRecords.ts` for selection, filters and messages. Keep seller actions in the company feature and refund actions in the admin feature. The installation list is read-only. Its old inactive View action was removed.

## Demo data and the future backend

The local checkout writes an order via `packages/ui/src/services/order-preview.ts`. The adapter stores the seller, display lines, total, reference and stage. The two dashboards communicate with the storefront through `apps/storefront/public/demo-bridge.js`. It checks the parent window and local origins and separates department edits from order updates. The dashboards also contain independent sample records. Editing those examples does not modify the catalog.

Use fictional details. Anyone controlling the browser can modify local state. The demo login, role screens, delivery stages and refund actions are simulations. Keep the preview private.

When connecting the backend, replace the synchronous preview store with an asynchronous API client and handle loading, errors and retries in callers. Remove the demo bridge and demo session flags. The server must verify identity and permissions, enforce seller and buyer ownership, check inventory, calculate totals and validate each order transition. Use a payment provider and verify refunds on the server. Keep all secrets off the client.

## Before handing over a change

1. Run `pnpm check` for unit tests, type checking, lint and all three builds.
2. Run `pnpm format:check` for the configured shared files.
3. Run `pnpm preview` and follow [QA.md](QA.md) in a second terminal.
4. Check the edited screen in English and Arabic on mobile and desktop. Check an empty result, a valid submission and a reload.
