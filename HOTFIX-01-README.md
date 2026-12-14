# SouqSmart V14 — Hotfix 01

Apply to V14 only. Back up the current project and stop development servers.
Extract into the monorepo root (the folder containing package.json and apps/).
Replace the six source files included; no dependencies, CSS or reference files are changed.

Fixes:
- Preserve the ReturnRequestPreview literal status through array slicing using a typed object.
- Pass the admin deep-link record ID from the route searchParams under a Suspense boundary.
- Initialize selected records without a synchronous state update inside an effect.
- Validate record IDs against the available preview records; select the refunds tab for refund links.
- Use the Next router for internal dashboard navigation.
- Use next/image for the existing small logo and product assets, without changing their CSS.

Checks performed:
- 15/15 workflow unit tests passed.
- Targeted strict TypeScript check of the updated components and route passed using real React type definitions and temporary Next module declarations (not full Next types).
- Full production build and ESLint not executed in this environment.
- Storefront ESLint output supplied by the user was truncated. No claim is made that its unknown errors are fixed.

Run on the actual workspace:
pnpm test:workflow
pnpm typecheck
pnpm --filter @souq-smart/storefront exec eslint . --format stylish
pnpm --filter @souq-smart/admin exec eslint . --format stylish
pnpm lint
pnpm build

Manually check overview -> View quotation/order, direct ?record= links, browser back/forward, and closing the detail panel.
No backend integration or real payment verification is added by this patch.
