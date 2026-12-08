# Phase 02E — Build Fix Change Plan

Task: Resolve the reported Admin and Company application build/typecheck failures without changing application architecture or global compiler/linter settings.

## Exact file plan

- MODIFY `apps/admin/src/app/[locale]/[section]/page.tsx`
  - Remove the `dynamicParams = false` route-segment export because it is incompatible with the repository's enabled Next.js Cache Components configuration.
  - Preserve `generateStaticParams()` and runtime section validation with `notFound()`.

- MODIFY `apps/company/src/app/[locale]/[section]/page.tsx`
  - Apply the same Next.js route-segment compatibility correction. The Company route contains the same incompatible export and would encounter the same build failure.

- MODIFY `apps/company/src/features/company-portal/components/CompanySectionContent.tsx`
  - Explicitly type the four editable profile field states as `string` so input changes are not restricted to the demo values' inferred string-literal types.

- CREATE `docs/architecture/phase-02e-build-fixes.md`
  - Record the failure causes, exact corrections, and verification commands.

## Existing code to reuse

- Existing Admin and Company route components, `generateStaticParams()` implementations, section allowlists, and `notFound()` validation.
- Existing localized Company profile copy and form controls.

## Dependencies / API / DB / security impact

- No new dependencies.
- No package manifest or lockfile changes.
- No API, database, environment, authentication, authorization, or Docker changes.
- No changes to Next.js cache settings, TypeScript strictness, or ESLint rules.

## Verification

- ZIP integrity and exact file inventory.
- Confirm neither route exports `dynamicParams`.
- Confirm both routes retain `generateStaticParams()` and `notFound()`.
- Confirm all four profile states are explicitly `string`.
- User-run typecheck, lint, and production build for both applications.

Out of scope: redesign, route restructuring, backend integration, and unrelated cleanup.
