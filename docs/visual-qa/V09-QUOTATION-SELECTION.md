# V09 — Devices, brand and company selection

Cumulative source update to V08. The original three reference images inspected were
`41-quotation-devices.jpg`, `25-quotation-brand.jpg`, and `33-quotation-company.jpg`.

## Implementation
- Device planning: room tabs, room creation, switch gang controls, quantity counters,
  uncertainty checkboxes, calculated per-room and project totals. Quantities apply to
  every room represented by a room entry's quantity. Removed rooms are excluded from
  totals and their device plan is pruned. The existing catalog product references
  remain in the wizard state and review; they can be changed through the catalog.
- Brand selection: three pictured brands, radio cards, original available logos,
  help-me-choose option, optional budget dropdown, live summary. Budget is user input,
  not an invented quoted price. Other brands are not offered as separate cards on this
  screen; the help-me-choose option remains.
- Company selection: single supplier radio cards, removable brand and location filter
  chips, supplier rating and brand/area data from existing directory, selected supplier
  summary. The previous wizard's multiple/all-recipient modes are replaced by single
  selection to follow this reference. Actual company names and availability are not
  overwritten to resemble screenshot data. The existing wizard is still a local preview.
- Shared stage primitives for headings, progress, navigation, counters, and summary
  panels. CSS grid/flex, responsive breakpoints, logical properties, scoped CSS module.
  Separate reference-specific progress layouts retain navigation into the existing
  wizard. Existing property, rooms and installation components are retained.
- Added bilingual selection strings. Isolated AC illustration cropped from the source
  image; all controls remain real DOM elements. No full-page screenshot backgrounds.
- Prior approved Home, Catalog, Product Details source files unchanged.

## Validation performed
- 136 TS/TSX files parsed using TypeScript 5.8.3: no syntax errors.
- 24 CSS files parsed: no errors. 17 JSON files parsed.
- Static selection translation keys in EN/AR and CSS module references: no missing keys.
- Executed device aggregation unit check: PASS (quantity multiplier, gang totals,
  unsure status and excluded removed rooms).
- All 42 reference JPEGs unchanged from V08 by SHA-256.
- No live browser or Next.js build/typecheck/lint run. The current environment has
  Node 22.16.0, no pnpm and no workspace node_modules; the workspace specifies Node 24.
  A local Playwright smoke test is included but unexecuted.
- Data differences, artwork, exact geometry, typography, and all responsive interactions
  remain subject to browser validation. None of these three screens is certified pixel-perfect.

## Local verification
Run `pnpm install` and `pnpm dev:storefront` using the workspace Node version.
Open `/en/quotations/new`, then navigate to Devices, Brand and Company.
Run `py tools/visual-qa/test_quotation_selection.py`.
Compare each stage via `py tools/visual-qa/verify.py --screen quotation-devices`,
`--screen quotation-brand`, and `--screen quotation-company`.
The visual checker uses actual data plus its existing isolated browser fixtures; stage
values may differ from reference unless configured to match manually.
Remaining stages: review, details, quotations list, admin detailed reconstruction,
and full visual/functionality verification of all outstanding screens.
