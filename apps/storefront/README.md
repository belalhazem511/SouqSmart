# Souq Smart Storefront

Customer-facing Next.js application for the Souq Smart marketplace.

## Run locally

From the monorepo root:

```powershell
pnpm install
pnpm dev:storefront
```

Open `http://localhost:3000`. The locale proxy redirects the root route to a supported locale. English is available at `/en` and Arabic at `/ar`.

## Structure

- `src/app/` — locale-aware routes and layouts only.
- `src/features/` — feature-owned UI and behavior.
- `src/components/` — app-wide layout and reusable presentation.
- `src/i18n/` — locale routing, navigation and request configuration.
- `src/styles/` — design tokens and typography.
- `src/animations/` — shared motion primitives.
- `messages/` — English and Arabic translations.
- `public/images/` — static, bundled illustrations.

## Phase 02A notes

- The homepage is a storefront foundation preview based on the supplied Souq Smart reference.
- Company, brand and product cards use illustrative local preview data. They are not live offers, prices, ratings or inventory.
- Search filters the local preview product list only.
- Wishlist hearts are local UI state and are not persisted.
- Account, notifications, cart and quotation submission remain disabled until their owning features are implemented.
- No API or database connection is required for this phase.

## Localization

The `[locale]` segment is the root layout so each route sets the document's actual `lang` and `dir` attributes.

- English: `/en`
- Arabic: `/ar`
- The locale segment controls document language and text direction.
- Translation content lives in `messages/en.json` and `messages/ar.json`.

## Quality commands

```powershell
pnpm --filter @souq-smart/storefront typecheck
pnpm --filter @souq-smart/storefront lint
pnpm --filter @souq-smart/storefront build
```
