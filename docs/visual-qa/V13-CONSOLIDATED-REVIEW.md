# SouqSmart V13 — consolidated corrections and visual review

## Status
This archive contains the cumulative V12 project plus V13 changes. It is a review candidate, not a certified production build or pixel-perfect release. All 42 original JPEG reference files are byte-identical to V12.

## Changes in this batch
- Rebuilt authentication form layout for login, registration, forgot password, verification and reset; separate scoped CSS, real native inputs, password visibility, password rules, consent, recovery and email-preview actions.
- Used cropped decorative artwork from the user-supplied reference images for the auth, brand and company hero/product illustration areas. No complete UI screenshot is used as the page background.
- Brands directory: header artwork, grid, logos, product imagery, metrics, native sort and real product navigation.
- Company profile: compact reusable product cards and their CSS tokens, layout, hero artwork, brand links and quotation link.
- Customer overview: reusable metric and order cards, profile controls and quotation links. Addresses: editable form, default address management and in-memory tab-session records. Wishlist: real saved products, clear action and 3-column card layout.
- Removed 110 obsolete auth CSS selectors (selector count, not file count); all auth views now use their own module. Existing preview auth does not create accounts or send verification codes.
- Retained original approved Home, Catalog and Product Details component source; login-only CSS is scoped. Test fixture seed was updated for a filled wishlist.

## Checks
- Syntax/parse: 140 TypeScript/TSX/MTS files (excluding declaration files), 31 CSS files and 15 JSON files under apps/packages/tools. No diagnostics in this scan.
- All 42 reference screens rendered in isolated Chromium at 1487×1058, with no captured JS errors, no detected horizontal overflow, and no broken `<img>` elements.
- Focused rechecks after final fixes replaced the results for company-profile, account, addresses and wishlist.
- Full Next.js typecheck, lint, build, live route navigation, real backend/auth/payment integration, and full responsive/RTL verification were not performed in this environment. Node v22.16.0 is installed; workspace requires Node >=24.23.0 <25; pnpm and the complete runtime dependencies are unavailable.
- The isolated harness uses actual transpiled components with mocked framework dependencies, and its setup differs from V12 in that CSS background image URLs are embedded and the wishlist fixture is populated. The figures should not be interpreted as a controlled V12-to-V13 regression benchmark.
- Exact pixel equality: none of the 42 images is certified. Data, typography, component styling and rasterization differ. The >32 measure is diagnostic only. Some screens still require corrections. Screens other than those described in the changes list retain prior versions; rendering is not evidence that every control has been audited or that all functions work.

## Screen-by-screen results

| Screen | RGB channel difference >32 | Exact differing pixels | Isolated render |
|---|---:|---:|---|
| home | 9.86% | 93.642% | PASS (render only; visual NOT APPROVED) |
| catalog | 12.58% | 98.025% | PASS (render only; visual NOT APPROVED) |
| product-details | 11.64% | 96.961% | PASS (render only; visual NOT APPROVED) |
| companies-directory | 11.96% | 96.837% | PASS (render only; visual NOT APPROVED) |
| company-profile | 19.88% | 96.502% | PASS (render only; visual NOT APPROVED) |
| brands | 12.69% | 98.396% | PASS (render only; visual NOT APPROVED) |
| login | 18.10% | 98.826% | PASS (render only; visual NOT APPROVED) |
| login-alternate | 18.10% | 98.826% | PASS (render only; visual NOT APPROVED) |
| register | 16.75% | 97.372% | PASS (render only; visual NOT APPROVED) |
| forgot | 9.07% | 99.238% | PASS (render only; visual NOT APPROVED) |
| verify | 13.81% | 98.712% | PASS (render only; visual NOT APPROVED) |
| reset | 13.14% | 97.599% | PASS (render only; visual NOT APPROVED) |
| account | 15.58% | 99.421% | PASS (render only; visual NOT APPROVED) |
| addresses | 12.80% | 98.229% | PASS (render only; visual NOT APPROVED) |
| notifications | 12.96% | 99.581% | PASS (render only; visual NOT APPROVED) |
| wishlist | 15.44% | 97.115% | PASS (render only; visual NOT APPROVED) |
| cart | 7.16% | 97.988% | PASS (render only; visual NOT APPROVED) |
| checkout | 10.66% | 97.598% | PASS (render only; visual NOT APPROVED) |
| checkout-success | 12.42% | 96.511% | PASS (render only; visual NOT APPROVED) |
| orders | 11.65% | 96.330% | PASS (render only; visual NOT APPROVED) |
| order-details | 12.19% | 97.050% | PASS (render only; visual NOT APPROVED) |
| order-review | 15.18% | 98.653% | PASS (render only; visual NOT APPROVED) |
| order-return | 18.66% | 97.146% | PASS (render only; visual NOT APPROVED) |
| support | 18.38% | 97.770% | PASS (render only; visual NOT APPROVED) |
| help | 15.89% | 97.830% | PASS (render only; visual NOT APPROVED) |
| quotations | 13.24% | 99.342% | PASS (render only; visual NOT APPROVED) |
| quotation-property | 14.76% | 98.458% | PASS (render only; visual NOT APPROVED) |
| quotation-rooms | 13.86% | 98.197% | PASS (render only; visual NOT APPROVED) |
| quotation-devices | 17.72% | 97.137% | PASS (render only; visual NOT APPROVED) |
| quotation-installation | 16.02% | 96.597% | PASS (render only; visual NOT APPROVED) |
| quotation-brand | 9.89% | 99.419% | PASS (render only; visual NOT APPROVED) |
| quotation-company | 15.42% | 98.496% | PASS (render only; visual NOT APPROVED) |
| quotation-review | 16.18% | 99.161% | PASS (render only; visual NOT APPROVED) |
| quotation-assisted | 11.89% | 97.384% | PASS (render only; visual NOT APPROVED) |
| quotation-details | 17.19% | 98.753% | PASS (render only; visual NOT APPROVED) |
| admin-overview | 17.30% | 99.915% | PASS (render only; visual NOT APPROVED) |
| admin-products | 15.94% | 99.926% | PASS (render only; visual NOT APPROVED) |
| admin-companies | 17.29% | 99.449% | PASS (render only; visual NOT APPROVED) |
| admin-quotations | 14.15% | 99.835% | PASS (render only; visual NOT APPROVED) |
| admin-orders | 12.63% | 99.927% | PASS (render only; visual NOT APPROVED) |
| admin-payments | 13.92% | 99.875% | PASS (render only; visual NOT APPROVED) |
| admin-access | 18.49% | 99.853% | PASS (render only; visual NOT APPROVED) |

## Local verification
Use the Node and pnpm versions required by package.json. Run `pnpm install`, `pnpm typecheck`, `pnpm lint`, and `pnpm build`. Start the storefront with SOUQ_VISUAL_QA=1 and admin in separate terminals. Run `py -m pip install -r tools/visual-qa/requirements.txt`, `py -m playwright install chromium`, then `py tools/visual-qa/verify.py --all`. This creates live screenshots and actual pixel differences. Do not change production data to force a reference match.

## Files
- `docs/visual-qa/v13-isolated/results.json`: full numeric audit.
- `docs/visual-qa/v13-isolated/*.png`: 42 isolated captures.
- `V13-CHANGED-FILES.txt`: 27 application, tool and artwork changes.
