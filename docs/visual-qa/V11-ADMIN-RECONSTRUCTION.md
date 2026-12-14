# V11 — Admin portal reconstruction candidate

## Scope
Based on V10. The seven JPEG admin references in references/admin were inspected. The storefront, company app, backend boundaries, workspace manifests and original reference files were not modified. New components use CSS Grid, Flexbox, reusable panels/tables/fields/status badges and separate CSS Modules. Existing non-reference admin sections (settings, support, shipments, returns, refunds) retain the legacy implementation.

| Reference | Implemented |
| --- | --- |
| 05-overview.jpg | Metrics derived from sample records, date selector, CSV export, recent quotations/orders, alerts and daily counts. |
| 04-products.jpg | Catalog tabs, filters, paginated product table, product editor and local draft saving. |
| 07-companies.jpg | Company table, company editor tabs and local draft configuration notes. |
| 03-quotations.jpg | Filters, requests table, selected request summary, timeline, company assignment and local notes. |
| 01-orders.jpg | Metrics, filters, order table, selected order details, existing local dispatch/delivery action workflow. |
| 02-payments.jpg | Payment/manual review/refund tabs, filters, table, selected record details and local review notes. |
| 00-access.jpg | Customer names derived from existing sample orders, staff tab, role policy tab, local permission draft and settings panels. |

## Verification actually executed
- TypeScript parser: 139 application TS/TSX files, no syntax diagnostics.
- CSS parser: 25 application CSS files, no parse errors.
- New reference CSS module class references: no missing classes.
- Admin component-level strict TypeScript: passed with real React type declarations from the user's archive, actual shared UI source, and minimal temporary declarations for Next Link/Image and CSS modules. This is not the full Next.js project typecheck.
- React server rendering: seven sections × two locales = 14/14 rendered without errors, using real React/ReactDOM from the user's archive and mock Next Link/Image. This is static markup, not an interaction or layout test.
- Chromium launch: failed (GPU process unusable in execution environment). No screenshots, browser interactions, responsive behavior or pixel-perfect match verified.
- Full Next build, lint and application runtime: not run; pnpm/Next dependencies and requested Node version unavailable in current environment.
- Original JPEG references: 42 retained. Storefront and company source unchanged from V10.

## Remaining gaps
This is a structural implementation candidate, not a pixel-perfect release. Current admin preview records have fewer rows and different content from reference screenshots. Exact order line items, shipping/payment evidence, return item attachments, independent customer directory, product attributes/variants, company service areas, brands and offer/compatibility datasets are not supplied. Some tabs intentionally display unavailable-data states; not all reference-specific controls exist. Do not treat any simulated staff role, notification setting, payment configuration, order update or refund note as a server-side operation. Local edits are in component state, not persisted to an API. Existing non-reference navigation is preserved. Visual geometry, font and control-level matching remain unverified.

## Local run
Use the workspace's required Node and pnpm versions:
```
pnpm install
pnpm --filter @souq-smart/admin typecheck
pnpm --filter @souq-smart/admin lint
pnpm --filter @souq-smart/admin build
pnpm dev:admin
```
Open /en and /ar and each of /products, /companies, /quotations, /orders, /payments, /access. Use the actual admin server's port. Compare each reference at 1487×1058 DPR 1; record overlays and discrepancies before declaring completion.
