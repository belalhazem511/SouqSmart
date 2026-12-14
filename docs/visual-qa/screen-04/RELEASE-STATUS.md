# SouqSmart consolidated frontend — candidate, NOT pixel-perfect certified

This archive combines the last readable three-app source package, Catalog and Product Details patches, and the new Companies Directory reconstruction. The user reviewed the first three screens; that review is not a zero-pixel-difference certification.

## Apply
Back up your repository. Archive directories `storefront`, `admin`, `company` correspond to `apps/storefront`, `apps/admin`, `apps/company` in the existing monorepo. Copy only paths in CHANGED-SINCE-ALIGNMENT.txt if you already installed the alignment package; merge translation JSON keys if local changes exist. Do not replace root workspace files, secrets, node_modules, or other local changes. QA is not runtime code. Full original monorepo and current local working tree were not supplied. The original apps.zip could not be opened as a complete archive.

## Screen 04 — Companies Directory
Reference 39, route /en/companies. Rebuilt three-filter bar, results and sort, horizontal card header, service tags, metrics, action buttons, and real pagination. The quotation link preselects the selected company in the existing wizard. All changes are scoped to this screen except the small route handling and translation additions. Existing company and brand data are retained. The real catalog contains fewer companies than the reference; missing customer counts are shown as a dash, and verification is not asserted without data. No production data was fabricated. Reference hero art is an artwork-only crop (no text or controls).

## Visual QA
Isolated Chromium at 1487×1058 DPR 1 using actual JSX, mocked framework/React hooks, Arial and approximate icon paths. The QA-only fixture matches the depicted six names and sample stats; it is not installed into runtime data. Actual-data and fixture captures included. The shared shell was not rendered. No interaction or full-app build was verified. Mobile overflow checks at 390/768 passed in the isolated actual-data rendering.
- Main content region x246..1469,y63..927: 14.19% differing pixels (maximum RGB channel difference >32). Exact differences: 97.29%. Not a strict pass.
- Intro x249 y63 w1220 h154; filters x249 y217 w1220 h56; grid x246 y334 w1223 h543; first card x246 y334 w391.17 h265; action row x259 y550 h35; pagination y892.
- Remaining differences: fonts, icon rendering, data and count, pager page count (24 results / 6 = 4, reference shows 5), copy, artwork, shell, minor geometry and colors. Demo note retained. 
- Syntax: 122 TS/TSX files transpiled with no diagnostics; 17 CSS files parsed with no top-level errors; 9 JSON files parsed. No full typecheck, lint, Next.js build or runtime integration test.
- Screen 04 is NOT approved. Screens 05–42 have not received individual reconstruction and verification in this pass. Do not represent this as a completed pixel-perfect project.

## Next gate
On actual monorepo run pnpm --filter @souq-smart/storefront typecheck, lint, build, then pnpm dev:storefront. Capture /en/companies at the reference viewport with fonts loaded and appropriate test fixtures. Compare against original full screenshot, resolve differences, verify filters, pagination and quotation routing, then proceed.
