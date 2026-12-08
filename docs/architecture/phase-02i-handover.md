# Phase 02I — Premium UI/UX first pass

Apply at repository root over 02H and the locally tested 02G warning fix. No install, environment or backend change. This is a focused visual/interaction upgrade, not a completed production design review.

- Brand colors retained; neutral product stages, improved contrast, larger key table text, tabular figures and clearer controls.
- Hero image edge now blends into the navy surface. Staged hero entrance, cart quantity response, temporary add confirmation, saved/compare feedback and portal bar reveal; honors reduced motion.
- Home product images link to existing product detail pages. Add confirmation uses existing customer provider; timers cleared on unmount. No new business rules or endpoints.
- Existing product illustrations and hero are still preview assets; authentic SKU photography not supplied. No live authentication, support, payment, refund or shipping.
- Checked 121 TS/TSX files for syntax (TypeScript 5.8.3 parser, not full project typecheck), 12 modified stylesheets with tinycss2, and referenced CSS classes in the three changed interactive components. Static Chromium home fixture checked 1440/390px and LTR/RTL direction with reduced motion; no document horizontal overflow in those samples. The fixture is not the actual Next.js app and uses sample text. No browser functional or end-to-end test was run. Node 22.16 and no installed pnpm/project dependencies in this environment; actual production builds, lint, responsive QA on all screens, and interaction tests remain necessary.
- Existing structural grid and box dimensions retained except the new image link's internal width and minor visual border/text metric changes. Long translated text can affect wrapping; confirm actual Arabic and English pages.

Recommended checks: `pnpm --filter @souq-smart/ui typecheck`, then `typecheck`, `lint`, and `build` for storefront, admin and company. Verify repeated cart adds, image navigation, wishlist/compare, all portal actions, mobile layouts and reduced-motion preferences.
