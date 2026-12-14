# V07 — Layout and interaction refinement

This cumulative candidate continues V06. It includes all three frontend apps and the original 42 reference images. **Not a 100% pixel-match release.** The user previously accepted Home, Catalog and Product Details visually; their page styles are unchanged. The Home assistance CTA now opens the new standalone consultation route; the shared shell changes the active visual highlight only on cart, checkout and assisted-quotation routes. No backend or payment submission was added.

## Changes implemented

- Cart: reference-style seller-specific panels, table headings, separate unit prices/quantity/totals, quantity controls, remove action, seller link and per-seller checkout. Unknown offers cannot silently fall back to another seller. Data comes from the existing cart/product providers; seller names and actual prices remain unchanged.
- Checkout: selected seller enforced; contact/address/shipping use real save/edit panels, a five-step indicator, payment radio choices and per-seller summary. Bank transfer remains available through a collapsed optional section; notes are optional. Preparation is local only. No payment is processed. The dev-only reference seed is enabled only with `SOUQ_VISUAL_QA=1` and `visualQA=1`; normal checkout starts unfilled. A Suspense boundary wraps query-dependent rendering.
- Assisted quotation: dedicated route, navy header, two-column form/illustration/benefits layout, real input constraints, consent and local preview confirmation. No consultation submission to an API.
- CSS: 3 independently scoped CSS Modules. Normal layout flow using CSS Grid, Flexbox, gaps, paddings and radii. 61 obsolete rules removed and 35 obsolete selector entries trimmed in shared customer-experience CSS; complex selectors retained conservatively. Approved page layout styles preserved.
- Visual QA: checkout/assistance routes corrected, fixture initialization no longer repeats on same-tab navigation, redirect/console errors and incorrect wizard steps are reported, incomplete/broken images detected.

## Actual isolated browser comparison

Tested actual React source components in Chromium, DPR 1, 1487×1058. The browser harness mocked Next.js navigation, image optimization, translations, motion and browser storage, and used the user's included React/lucide runtime. It is not a running Next.js server and not a final integration test. Screenshots and overlays are in `v07-preview/`.

| Screen | Pixels with maximum RGB channel difference >32 | Exact differing pixels | Footer top | Status |
|---|---:|---:|---:|---|
| cart | 7.16% | 1,541,595 | 947px | Not pixel-perfect |
| checkout | 10.66% | 1,535,456 | 947px | Not pixel-perfect |
| assisted | 11.89% | 1,532,084 | 947px | Not pixel-perfect |

The exact differing-pixel count includes JPEG compression and all actual mismatches. The >32 diagnostic threshold is **not** the approval gate. Data and artwork are still different (e.g. Aura/Aqara versus Hazer/Delta in the reference, prices, logos, icons, copy and some component details). No further screenshot is certified 100%.

## Tests actually performed

- PASS cart: quantity update, distinct seller checkout links, remove item
- PASS checkout: selected seller only, edit/save contact, prepare local preview
- PASS consultation: valid form, required consent, prepare local preview
- PASS normal checkout: blank state blocks submission until contact, address and shipping saved; valid preview succeeds

- 12 isolated responsive observations (390px and 768px, EN and AR): no document horizontal overflow, no recorded JavaScript/console errors. These observations precede the final minor checkout spacing adjustment.
- Static parsing: 134 TS/TSX, 22 CSS, 16 JSON files, no syntax errors.
- Direct CSS class references of the three reconstructed components: no missing classes.
- TypeScript 6 compiler with developer-provided extracted declarations: four existing TS2305 errors remain in `motion/react` (`useReducedMotion`, `AnimatePresence`) and `next-intl` (`hasLocale`, twice), caused by missing transitive dependencies in the uploaded installation. No new TypeScript errors found. This is not a successful full typecheck.
- Strict one-pixel gate self-test and 42 reference paths: pass.
- All 42 reference JPEG byte hashes unchanged from V06.

## Remaining work

The other screens retain the V06 implementation and V06 audit; see `V06-ALL-SCREENS-AUDIT.md`. They were not visually recaptured or certified in V07. Full Next.js build, lint, all-screen live runtime, integration and full responsive checks remain outstanding. The container has Node 22.16.0 while the project declares Node >=24.23.0 <25; the archive lacks use-intl and framer-motion. Package versions remain unchanged. The company and admin source was not modified in V07.

## Local verification

Extract the project to a fresh directory or merge after backup. Install with the workspace's declared Node/pnpm versions and complete dependencies. Run `pnpm install`, `pnpm typecheck`, `pnpm lint`, `pnpm build`. Start storefront and admin (ports 3000/3001). Start storefront with `$env:SOUQ_VISUAL_QA = "1"` when running screenshot QA.

`py -m pip install -r tools/visual-qa/requirements.txt`
`py -m playwright install chromium`
`py tools/visual-qa/verify.py --all --storefront http://localhost:3000 --admin http://localhost:3001`

The strict single-pixel gate remains unchanged. Do not use a screenshot as the application UI or claim passing screenshots when they have mismatches.
