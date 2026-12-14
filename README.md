# SouqSmart V18

**Replacement patch for V17.** Stop the preview. Back up any edits, then merge the ZIP contents into the folder containing the existing package.json and pnpm-workspace.yaml. Keep the existing folders and replace matching files. Both earlier homepage patches are included. No dependency changes are required.

Start with [the developer guide](docs/DEVELOPER_GUIDE.md) for the new component map, local data flow and testing instructions.

A bilingual marketplace frontend for electrical supplies, light current, lighting and smart home. Open docs/SouqSmart_V17_Folio.pdf for an eleven-page walkthrough. The storefront and the two dashboards use illustrative data. No real payment, order, quote, account or file is transmitted to a business service.

## Explore the interactive homepage

Drag the villa or use the rotation controls. Try the light, curtains and front door, then follow the shopping link. Open 3D on any of the four featured smart home cards to try the device, check its price and add it to the cart. The villa and the four device models are illustrative. The WebGL 2 viewer loads separately and uses a static image on unsupported browsers. No physical device is connected.

The homepage menu sits on the left in English and mirrors in Arabic. Narrow screens use the menu drawer. Companies, brands and departments come directly after the banner. Select a department to update the shelf below it. Try VOL-201 in search to open a matching product.

## Start the local presentation

Use Node 24.23 or newer in the 24.x series and pnpm 12.26.0. Run these commands in the directory containing this README.

```sh
pnpm install --frozen-lockfile
pnpm build
pnpm preview
```

On Windows, START-PREVIEW.cmd runs the same steps if Node and pnpm are installed. Leave the terminal open. Use Ctrl+C to stop.

| App | English | Arabic |
| --- | --- | --- |
| Customer | http://127.0.0.1:3000/en | http://127.0.0.1:3000/ar |
| Admin | http://127.0.0.1:3001/en | http://127.0.0.1:3001/ar |
| Company | http://127.0.0.1:3002/en | http://127.0.0.1:3002/ar |

The local preview launcher binds all three apps to loopback and opts into sample portals for those processes only. Production portal access is blocked by default. Keep the preview private and use fictional contact details. Use a fresh browser profile for presentations. Guest cart and wishlist data can survive reloads.

## Try the order and return flow

Keep all three apps open in tabs in the same browser profile. Use the exact 127.0.0.1 addresses above. Allow storage for the demo. Mixing localhost with 127.0.0.1 separates storage.

1. Visit http://127.0.0.1:3000/en/auth/login and enter a fictional email and sample password. The form turns on a demo flag. Remember me keeps this flag after closing the tab. Sign out on the account screen. Guest checkout also works.
2. Add products to the cart. Check out one seller at a time. Enter sample contact and address details and save each step. Select Prepare checkout preview and then Place demo order.
3. On http://127.0.0.1:3002/en/shipments choose Dispatch and Confirm delivery for the new order.
4. On http://127.0.0.1:3000/en/orders choose Request return for the delivered order.
5. On http://127.0.0.1:3002/en/returns choose Receive return.
6. On http://127.0.0.1:3001/en/refunds choose Simulate refund. The order timeline in My orders updates automatically.

The local demo panel appears when a matching order exists. Each record includes an ID, seller, item labels and quantities, subtotal and step. The demo refunds the entire merchandise subtotal. Tax, freight, partial refunds, courier integration and real transfers are outside this simulation. A new private browser profile starts a separate demo. Sign-out only clears the demo login flag.

## Edit the project

For hot reload, run pnpm dev:storefront, pnpm dev:company or pnpm dev:admin in separate terminals instead of the built preview. Stop the preview first. Rebuild after editing before using pnpm preview again.

| Change | Start here |
| --- | --- |
| Departments and category links | apps/storefront/src/features/products/data/departments.ts |
| Sample inventory and prices | apps/storefront/src/features/products/data/market.data.ts |
| New product renders | apps/storefront/public/images/market/ |
| Search matching and suggestions | apps/storefront/src/features/products/data/search.ts and apps/storefront/src/components/layout/ProductSearch.tsx |
| Order timeline and local tab sync | packages/ui/src/services/order-preview.ts, packages/ui/src/demo-orders.tsx and apps/storefront/public/demo-bridge.js |
| EN and AR text | apps/storefront/messages/en.json and ar.json |
| Page order | apps/storefront/src/features/home/components/HomePageContent.tsx |
| Villa, device shapes, interactions and rendering | apps/storefront/src/features/home/showroom/ (villa.ts, devices.ts, SmartHome.tsx and renderer.ts) |
| 3D controls and dialog | apps/storefront/src/features/home/showroom/showroom.module.css |
| Hero and cards | apps/storefront/src/features/home/home.module.css |
| Featured product order | apps/storefront/src/features/home/data/home.data.ts |
| Product details, images, offers, variants | apps/storefront/src/features/products/data/products.data.ts |
| Catalog filters and styles | apps/storefront/src/features/products/components/CatalogFilters.tsx and catalog-reference.module.css in its parent feature |
| Companies | apps/storefront/src/features/companies/data/companies.data.ts |
| Navigation | apps/storefront/src/components/layout/StorefrontChrome.tsx |
| App colors and shared fonts | apps/storefront/src/styles/tokens.css and packages/ui/styles/tokens.css |
| Cart and checkout rules | apps/storefront/src/features/customer-experience/state/cart-validation.ts and seller-cart.ts |
| Local storage | apps/storefront/src/features/customer-experience/state/customer-storage.ts |
| Quote screens | apps/storefront/src/features/customer-experience/components/QuotationWizard.tsx |
| Portal data and components | apps/admin/src/features/admin-portal and apps/company/src/features/company-portal |

For example, to change the hero, edit Home.hero.title in both message files. Check both languages at phone and desktop widths. To change a price, edit the seller offer and any associated variant prices in the catalog. Featured products and cart validation read from that catalog. Keep slugs stable because saved items use them.

Run pnpm check and pnpm format:check before sharing. See docs/QA.md for interactive tests. Previous releases are documented in docs/history/v14. The original images and reference-matching instructions are retained for history. Earlier visual references are historical. The current walkthrough shows V17.

## Production scope

The uploaded V14.2 restore package excluded the API and database. New demo orders are shared in one browser profile on the three preview ports. The existing admin and vendor tables, metrics, seeded orders and quotation records are separate examples. The company portal can handle all demo sellers. There is no user isolation or access control. Sample prices, stock, seller claims, reviews, compatibility, delivery and warranty information need verification. Some preview controls only change local state. A printable quote is a draft.

Before taking real orders, implement authenticated sessions and role permissions, database-backed product and vendor records, verified inventory and server-side pricing, secure file storage, quote dispatch, order processing, payment and refund handling, and fulfillment. Approve provider contracts, tax rules, content rights and customer policies. Re-test end to end in staging with real service integrations, accessibility checks, operational monitoring and backup recovery. See docs/requirements/open-decisions.md.
