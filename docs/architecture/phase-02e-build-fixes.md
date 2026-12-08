# Phase 02E — Build Fixes

## Admin build

Removed `dynamicParams = false` from the Admin resource route. Next.js 16.5.1 rejects this route-segment option when `cacheComponents` is enabled. The existing `generateStaticParams()` list and `notFound()` section validation remain intact.

## Company build

Applied the same route-segment correction to the Company resource route, which contained the same incompatible option.

## Company typecheck

Changed the state types for the editable public name, email, phone, and address fields to `string`. Their initial values come from localized demo copy, so TypeScript had inferred narrow string-literal types that rejected normal text input changes.

## No other changes

No design, route list, dependency, global Next.js configuration, lint rule, API, database, or Docker changes were made.

## Verify

```powershell
pnpm --filter @souq-smart/admin typecheck
pnpm --filter @souq-smart/admin lint
pnpm --filter @souq-smart/admin build

pnpm --filter @souq-smart/company typecheck
pnpm --filter @souq-smart/company lint
pnpm --filter @souq-smart/company build
```
