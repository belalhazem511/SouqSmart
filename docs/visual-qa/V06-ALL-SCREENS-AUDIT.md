# V06 — all-screen source alignment audit

This is a cumulative source candidate, not a pixel-perfect certification. The 42 original reference JPEGs are unchanged. The first three screens were previously accepted visually by the user; their feature and shell source files have not been edited in this pass. All other screens are unverified in a live Next.js browser. The reference data and current preview data differ. Do not mark a screen passed until its actual screenshot and functionality are checked.

| # | Screen | Source work | Live visual gate |
|---:|---|---|---|
| 1 | home | Existing approved source preserved. | Prior user acceptance; not re-captured |
| 2 | catalog | Existing approved source preserved. | Prior user acceptance; not re-captured |
| 3 | product-details | Existing approved source preserved. | Prior user acceptance; not re-captured |
| 4 | companies-directory | V05 directory components and fixture retained. | Not verified |
| 5 | company-profile | Profile banner, columns, tabs, products, contact/quote panels sized to reference regions. | Not verified |
| 6 | brands | Four-column cards, logos, artwork stages, metrics and trust strip sizing. | Not verified |
| 7 | login | Split panel, story content, login options and form geometry. | Not verified |
| 8 | login-alternate | Same login route; duplicate reference retained. | Not verified |
| 9 | register | Two separate responsive panels and field sizes; remaining form differences require review. | Not verified |
| 10 | forgot | Card width/height and form alignment; artwork and placement still need comparison. | Not verified |
| 11 | verify | Six-slot OTP control backed by one real input; form sizing. | Not verified |
| 12 | reset | Banner and form panel geometry; password requirements still require comparison. | Not verified |
| 13 | account | Stats within banner, order list, related quotation panel and profile-aware data. | Not verified |
| 14 | addresses | Reference column ratio, panel minimum heights and address-card sizing; data remains local. | Not verified |
| 15 | notifications | Unread tabs, notification preferences with real local state, two-column layout. | Not verified |
| 16 | wishlist | Three-column responsive cards, stock status, clear action, heart and remove buttons. | Not verified |
| 17 | cart | Full-width seller groups and separate total panel; reference seller-level checkout still differs. | Not verified |
| 18 | checkout | Five-step indicator and separate contact/address sections; existing preview shipping/payment options retained. | Not verified |
| 19 | checkout-success | Full-width result panel; live payment and reference summary content not implemented. | Not verified |
| 20 | orders | Horizontal order cards and toolbar geometry; existing data and filters retained. | Not verified |
| 21 | order-details | Reference two-column ratio and panel styling; existing data/actions retained. | Not verified |
| 22 | order-review | Two review panels and independent ratings with product context; no upload backend added. | Not verified |
| 23 | order-return | Form/aside column ratio and spacing. | Not verified |
| 24 | support | Support banner, two-column ticket form and list; ticket behavior retained. | Not verified |
| 25 | help | Search banner, category grids and FAQ/policies layout. | Not verified |
| 26 | quotations | Quotation cards, corrected status classes, real detail links. | Not verified |
| 27 | quotation-property | Step-specific full-width responsive flow; existing property inputs retained. | Not verified |
| 28 | quotation-rooms | Room rows and summary columns. | Not verified |
| 29 | quotation-devices | Stacked device rows and reference-like summary columns. | Not verified |
| 30 | quotation-installation | Full-width workflow with existing form and separate summary. | Not verified |
| 31 | quotation-brand | Three-column brand choice cards and summary sizing. | Not verified |
| 32 | quotation-company | Two-column selection and summary geometry. | Not verified |
| 33 | quotation-review | Existing review data and common wizard layout; reference review sections still differ. | Not verified |
| 34 | quotation-assisted | Existing assistance state, common responsive wizard layout; standalone form still differs. | Not verified |
| 35 | quotation-details | New real route for existing sample records, two-column panels; unavailable requirements explicitly shown. | Not verified |
| 36 | admin-overview | KPI dimensions, notice placement and two-column grid; existing dashboard data retained. | Not verified |
| 37 | admin-products | Responsive list/detail columns, selected initial record and navy header. | Not verified |
| 38 | admin-companies | Responsive list/detail columns with existing actions. | Not verified |
| 39 | admin-quotations | Shared admin spacing and detail styles; existing table/actions retained. | Not verified |
| 40 | admin-orders | Responsive list/detail columns with existing actions. | Not verified |
| 41 | admin-payments | Responsive list/detail columns with existing actions. | Not verified |
| 42 | admin-access | Navy heading and shared admin panels; existing access rules retained. | Not verified |

## Checks actually executed

- TypeScript parser: 132 TS/TSX files, no syntax errors.
- PostCSS parser: 19 CSS files, no syntax errors.
- JSON parser: 16 JSON files, no errors.
- Static CSS module class scan: no missing direct references in touched TSX files.
- TypeScript: admin, company and shared UI passed; storefront has the same four TS2305 errors as baseline, caused by incomplete dependencies (motion/react useReducedMotion/AnimatePresence; next-intl hasLocale).
- Strict QA self-test passed, including exact one-pixel difference and all 42 reference paths. This is a unit test of the comparison tool, not a browser visual pass.
- Full Next.js runtime/build, interactions, responsive rendering and exact pixel equality were not verified. Runtime in this container: Node 22.16.0; workspace requires >=24.23.0 <25; next executable, React runtime, framer-motion and use-intl not present in supplied dependency tree.

## Run on a complete local installation

```powershell
pnpm install
pnpm typecheck
pnpm dev:storefront
```
In another terminal: `pnpm dev:admin` (set port 3001 if needed). With storefront launched using `$env:SOUQ_VISUAL_QA = "1"`, run:

```powershell
py -m pip install -r tools/visual-qa/requirements.txt
py -m playwright install chromium
py tools/visual-qa/verify.py --all --storefront http://localhost:3000 --admin http://localhost:3001
```
The all-screen audit records failures instead of stopping. Strict gate remains available with `--from-screen`. JPEG rasterization noise is not silently waived. Do not use exact-equality claims for this candidate.
