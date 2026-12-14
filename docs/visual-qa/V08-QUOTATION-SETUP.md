# V08 — Quotation setup stages

Cumulative update to V07. This is a source candidate, not a pixel-perfect certification.

## Implemented
- Property (35-quotation-property.jpg): three illustrated radio cards, area and size fields, finishing status, navy title bar, full-width layout. Individual building illustrations cropped from the reference; no screenshot backgrounds or static UI. Existing commercial-property option is not shown separately because the supplied screen has three choices.
- Rooms (34-quotation-rooms.jpg): editable room rows, quantity controls, area and notes, add/duplicate/delete/clear actions; area and count calculated from actual row state. Table scrolls within its own wrapper on narrow screens; no fixed row count. Summary uses selected catalog costs, not invented reference estimates.
- Installation (21-quotation-installation.jpg): supply-only / supply-and-install options, neutral wire radio group, existing devices, local plan selection with size/extension validation and removal, additional notes. Files are not uploaded. State survives forward/back navigation inside the wizard.
- Property/installation use a single-column layout; rooms use responsive two-column grid. Reusable field headings and controls, scoped CSS Module, EN/AR message keys. Existing remaining wizard stages are retained: the primary seven-step progress indicator is shown first, and the two existing additional stages appear when reached. Reference images have inconsistent step counts, so exact stepper variants are not yet reproduced.
- Review includes the new property, room and installation details. The existing request is a local preview; no API submission was added.

## Verification
- Static parse: 135 TypeScript/TSX, 23 CSS, 17 JSON files; zero syntax/parse errors.
- New CSS classes checked against source; no missing classes.
- All 42 original reference images remain unchanged.
- Browser preview was attempted but navigation was blocked by the execution environment (ERR_BLOCKED_BY_ADMINISTRATOR). No screenshots or browser interaction pass claimed for V08.
- Full Next.js build/typecheck/lint not run in this turn; previous missing dependency issue remains unresolved.
- Added `tools/visual-qa/test_quotation_setup.py` for local Playwright interaction checks (not executed).
- All other screen source files preserved, except the shared quotation translations and the wizard itself. Previously approved screens untouched.

## Run locally
Install workspace dependencies, then run `pnpm dev:storefront` from the root. Open `/en/quotations/new`.
Run `py tools/visual-qa/test_quotation_setup.py` with Chromium installed for the interaction smoke test.
Run the existing visual QA verifier against the actual server for each quotation screen.
No exact-match approval for these three screens or for any new screen. Devices, brands, company selection, review and other remaining screens still need detailed reconstruction/verification.
