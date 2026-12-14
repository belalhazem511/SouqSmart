# SouqSmart V14 — Hotfix 02 (Cache Components / prerendering)

Apply over V14 + Hotfix 01. Extract into the repository root and replace the six files in this archive. Do not remove existing files or reinstall dependencies.

## Changes
- Checkout success: production renders Pending without reading request searchParams. The development-only visual fixture requires SOUQ_VISUAL_QA=1 and visualQA=1, and the runtime query read is inside a Suspense boundary.
- Companies directory and account quotation list: production renders normal data without reading visual QA query parameters.
- New quotation: supplier deep links and optional QA step selection are read inside Suspense.
- Quotation details: async route data is read inside Suspense; unknown IDs retain notFound behavior and production does not read the QA query.
- Five additional route-level regression tests.

No CSS, dependencies, lockfile, Cache Components settings, or payment integration changes.

## Verify on your actual Next.js 16.5.1 workspace
```
pnpm test:workflow
pnpm typecheck
pnpm lint
pnpm build
```
Expected workflow test count: 20. Run all commands separately; investigate any new errors.

The 20 tests passed using Node 22.16.0 and a local TypeScript transpilation harness. The five new route tests use JSX/runtime stubs, not a real Next.js server or production build. Full build remains unverified in this environment.

After building, test both /en/checkout/success and /ar/checkout/success, including ?visualQA=1 on the production server. They must show Pending, never a confirmed payment. In development with SOUQ_VISUAL_QA=1 the exact visualQA=1 query should render the demo confirmation; ordinary navigation should remain Pending. Check normal supplier links to quotations/new and both valid and unknown quotation IDs. This is not a payment gateway or production security certification.
