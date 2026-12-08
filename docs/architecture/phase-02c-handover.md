# Phase 02C — Handover

## Apply

Extract `Souq_Smart_Phase_02C_Companies_and_Brands.zip` into the repository root and choose **Replace files** when prompted.

## Routes to review

- `/en/companies`
- `/ar/companies`
- `/en/companies/hazer`
- `/ar/companies/hazer`
- `/en/brands`
- `/ar/brands`

## Local checks

From the monorepo root:

```powershell
pnpm --filter @souq-smart/storefront typecheck
pnpm --filter @souq-smart/storefront lint
pnpm --filter @souq-smart/storefront build
```

No Docker or database service is needed for this phase.

## Important notes

The directory is intentionally based on the current preview product catalog. It currently resolves five sellers and five product brands from existing offer data. Descriptive copy and service-area coverage are sample content and are clearly marked as preview information; no unverified contact details are shown.
