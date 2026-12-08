# Phase 02C — Companies & Brands

## Scope

Implement the customer-facing company directory, company profile pages, and brands directory in the existing Next.js storefront. This phase is frontend-only; it does not require Docker, database migrations, API changes, or environment variables.

## Screens

1. `/[locale]/companies` — searchable and filterable company directory.
2. `/[locale]/companies/[slug]` — company profile with seller-specific product offers, supported brands, service areas, and assistance CTA.
3. `/[locale]/brands` — brand directory derived from products currently represented in the preview catalog.

## Data rules

- Company product counts and brand relationships are derived from the seller offers in `productCatalog`.
- Company seller scores are calculated from the corresponding offer ratings.
- Brand product/category counts and seller relationships are derived from `productCatalog`.
- No phone numbers, email addresses, customer counts, or other unverified contact/business facts are fabricated.
- Company service areas and descriptions are illustrative preview content and are labelled accordingly in the UI.

## Integration

- Sidebar navigation now points to the dedicated companies and brands routes and highlights the active route.
- Home-page company and brand preview cards link to their directories.
- Company profile product cards prefer that company's own seller offer for price, stock, and comparison display.
- Catalog search includes all seller offers so a company profile's catalog link can find products even when another seller is the default offer.

## Localization and accessibility

- English and Arabic messages are included.
- Existing locale routing supplies LTR/RTL document direction.
- Directory filters use native labelled controls; links and buttons retain keyboard focus behavior.
- Layouts adapt to tablet/mobile widths and respect reduced-motion preferences.

## Validation

- TypeScript/TSX transpilation syntax check: passed.
- English and Arabic JSON parsing: passed.
- Local import path check: passed.
- CSS brace balance: passed.
- Company/brand relationships evaluated against the existing catalog offers: passed (5 sellers, 5 brands).
- English/Arabic translation key parity and dynamic directory keys: passed.
- Full `typecheck`, `lint`, and `build` should be run in the user's Node 24.23+ monorepo environment after extraction.
