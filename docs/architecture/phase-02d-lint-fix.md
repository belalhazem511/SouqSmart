# Phase 02D — Lint correction

Task: Correct the customer experience provider's hydration and persistence implementation.

Owning feature: `apps/storefront/src/features/customer-experience/state/CustomerExperienceProvider.tsx`.

Change:
- Replace effect-driven state initialization with `useSyncExternalStore`.
- Keep the server snapshot empty to avoid server/client hydration mismatch.
- Load the browser's saved guest cart, wishlist, and quotation product selections from localStorage as the client snapshot.
- Persist mutations through the shared external-store updater.
- Subscribe to cross-tab localStorage changes.
- Preserve the existing public context contract, including `isHydrated`.

No dependency, API, database, Docker, or environment changes.

Verification:
- `pnpm --filter @souq-smart/storefront typecheck`
- `pnpm --filter @souq-smart/storefront lint`
- `pnpm --filter @souq-smart/storefront build`
