# Phase 02A Hotfix 01 — Localization Namespace

Task: Fix the missing `Navigation.closeMenu` message during Next.js prerendering.

Feature / owner: Storefront shell / layout navigation.

Requirement / acceptance criteria:
- Sidebar close button and mobile backdrop use the existing localized `Header.closeMenu` message.
- English and Arabic both resolve the key without adding duplicate translations.
- No unrelated UI, routing, dependency, or architecture changes.

Files:
- MODIFY `apps/storefront/src/components/layout/StorefrontChrome.tsx` — add the `Header` translation hook and use it for the two close-menu accessible labels.

Existing code to reuse:
- `Header.closeMenu` already exists in both `apps/storefront/messages/en.json` and `apps/storefront/messages/ar.json`.

Dependencies / API / DB / security impact:
- None.

Verification:
- Confirm exactly two close-menu labels use `headerT("closeMenu")`.
- Confirm the original `Navigation` translations remain unchanged.
- Run storefront typecheck, lint, and production build in the user's repository.

Out of scope:
- No changes to message JSON, packages, dependencies, routes, design, API, or database.
