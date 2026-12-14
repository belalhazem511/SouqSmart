# V12 — Payment confirmation and full isolated reference audit

## Scope
V12 builds on V11 and keeps the previously approved storefront screens. Payment confirmation has been reconstructed with a responsive hero, order/product summary, receipt control and trust cards. All confirmation fixture values are limited to explicit development QA mode. The normal route does not claim a payment or create an order. Quotation stage direct links are restricted to development QA; Admin and Company development ports are set to 3001 and 3002.

## Verification performed
- 42/42 reference screens rendered in local Chromium with real compiled UI component source, CSS, React runtime, local fixture data and embedded image assets. The isolated harness mocks Next.js routing and motion and supplies translations and in-memory storage. It is not an end-to-end Next.js execution.
- All 42 final isolated English desktop snapshots (1487×1058) had no captured JavaScript errors, broken images or horizontal overflow.
- Visual difference uses maximum RGB channel difference greater than 32. Exact RGB equality is separately recorded. JPEG compression, fonts, mocks and fixture differences contribute to the observed differences. No screen is certified pixel-perfect.
- TypeScript/CSS/JSON syntax scan passed (143 TS/TSX, 28 CSS, 17 JSON). This is syntax checking, not a project-wide TypeScript typecheck or a full build.
- Strict visual QA comparison self-test passed, including detecting one changed pixel.
- Actual Next.js runtime, full build, lint, interactive workflows, all mobile/RTL viewports and all reference-level details remain unverified. The environment lacks pnpm and the installed Next dependencies and does not satisfy the required Node version. Local URL navigation was also blocked by the browser environment.

## Screen results
| Screen | Pixels with channel difference >32 | Exact differing pixels | Status |
|---|---:|---:|---|
| home | 9.81% | 93.619% | Rendered; not pixel-perfect |
| catalog | 12.44% | 98.025% | Rendered; not pixel-perfect |
| product-details | 11.59% | 96.961% | Rendered; not pixel-perfect |
| companies-directory | 11.94% | 96.837% | Rendered; not pixel-perfect |
| company-profile | 25.85% | 96.352% | Rendered; not pixel-perfect |
| brands | 23.10% | 99.524% | Rendered; not pixel-perfect |
| login | 21.29% | 98.788% | Rendered; not pixel-perfect |
| login-alternate | 21.29% | 98.788% | Rendered; not pixel-perfect |
| register | 31.20% | 97.240% | Rendered; not pixel-perfect |
| forgot | 9.03% | 98.335% | Rendered; not pixel-perfect |
| verify | 11.63% | 99.031% | Rendered; not pixel-perfect |
| reset | 24.76% | 98.284% | Rendered; not pixel-perfect |
| account | 18.93% | 99.397% | Rendered; not pixel-perfect |
| addresses | 14.37% | 98.628% | Rendered; not pixel-perfect |
| notifications | 12.95% | 99.580% | Rendered; not pixel-perfect |
| wishlist | 17.80% | 97.641% | Rendered; not pixel-perfect |
| cart | 7.20% | 97.988% | Rendered; not pixel-perfect |
| checkout | 10.62% | 97.598% | Rendered; not pixel-perfect |
| checkout-success | 12.37% | 96.511% | Rendered; not pixel-perfect |
| orders | 11.60% | 96.330% | Rendered; not pixel-perfect |
| order-details | 12.19% | 97.049% | Rendered; not pixel-perfect |
| order-review | 15.14% | 98.653% | Rendered; not pixel-perfect |
| order-return | 18.66% | 97.146% | Rendered; not pixel-perfect |
| support | 18.41% | 97.770% | Rendered; not pixel-perfect |
| help | 15.89% | 97.830% | Rendered; not pixel-perfect |
| quotations | 13.20% | 99.341% | Rendered; not pixel-perfect |
| quotation-property | 14.73% | 98.458% | Rendered; not pixel-perfect |
| quotation-rooms | 13.85% | 98.197% | Rendered; not pixel-perfect |
| quotation-devices | 17.69% | 97.137% | Rendered; not pixel-perfect |
| quotation-installation | 16.01% | 96.596% | Rendered; not pixel-perfect |
| quotation-brand | 9.88% | 99.418% | Rendered; not pixel-perfect |
| quotation-company | 15.42% | 98.496% | Rendered; not pixel-perfect |
| quotation-review | 16.18% | 99.161% | Rendered; not pixel-perfect |
| quotation-assisted | 11.94% | 97.383% | Rendered; not pixel-perfect |
| quotation-details | 17.15% | 98.753% | Rendered; not pixel-perfect |
| admin-overview | 17.30% | 99.915% | Rendered; not pixel-perfect |
| admin-products | 15.94% | 99.926% | Rendered; not pixel-perfect |
| admin-companies | 17.29% | 99.449% | Rendered; not pixel-perfect |
| admin-quotations | 14.15% | 99.835% | Rendered; not pixel-perfect |
| admin-orders | 12.63% | 99.927% | Rendered; not pixel-perfect |
| admin-payments | 13.92% | 99.875% | Rendered; not pixel-perfect |
| admin-access | 18.49% | 99.853% | Rendered; not pixel-perfect |

## Local verification
Use the workspace Node/pnpm versions in package.json. From the root run `pnpm install`, then in separate terminals start `pnpm dev:storefront` and `pnpm dev:admin` (storefront must have SOUQ_VISUAL_QA=1 in the environment). Run `python tools/visual-qa/verify.py --all` after installing the requirements. The tool writes actual screenshots and fails strict comparison when any pixel differs. Do not treat the isolated audit as a production release certificate.

## Next fixes
Prioritize Register, Company Profile, Reset Password, Brands and Login. Then inspect account flows and the remaining quotation/admin layouts with the actual Next.js runtime.
