> V15 update — This file describes an earlier version. See the root README.md and docs/QA.md for the current design, launch scope and test results.

# SouqSmart Version3 | visual implementation

Edit the existing frontend. The 42 JPEGs are the design specification. Match each at 1487×1058 CSS pixels, DPR 1, English, 100% zoom. No redesign, extra labels, substituted illustrations, global scale tricks or screenshot-based UI. Use live components and selectable text. Preserve routes, actions, state, preview safeguards, responsive layout and Arabic RTL. Use isolated preview fixtures for pictured data and counts. Keep business logic unchanged.

Read repository rules. Start with storefront/15-home.jpg. Work by feature using only the current reference and relevant source files. Use existing CSS Modules, tokens, next-intl and Lucide. Reuse original project assets first, then individual artwork in art/. Never publish reference screens. Keep the admin and storefront shells separate.

## Desktop anchors from 15, in pixels

- Pale blue canvas, navy text, bright blue primary. Header h56, logo x44, search x276 y11 w671 h35. Sidebar x18 y72 w213, 38px selected row. Account stays in header. Main x249 w1220.
- Hero y63 h249 radius15. Copy x319 y98, bold 42px, break after “home”. Buttons y236 h42. Villa on right. Companies y328 with five tiles y373 h63. Brands y453 in one row with four logos. Six category circles y513, diameter ~124, labels below.
- Assistance x238 y666 w210 h281. Four product cards x460 y716, ~243×230, 10px gaps. Navy footer x18 y958 w1451 h64, legal row below. Other pages follow their own references.

## Screen map

Filenames identify routes under apps/storefront and apps/admin. Use the existing locale prefix. 11 and 12 are alternate login references without sidebar. Use 12 for the default, 11 for the alternate header. Map the quotation wizard to 35 → 34 → 41 → 21 → 25 → 33 → 29. Use 23 for assisted entry and 30 for quotation details. Preserve existing step behavior. Match pictured populated, selected, success and drawer states. Admin 00 maps to access, 05 to overview. Leave apps/company alone.

## Verification

Use Playwright. Wait for fonts, images and animations. Compare screenshots to originals by overlay or pixel diff. Fix geometry first, then typography, imagery and color. Repeat for every distinct state. Check RTL and mobile overflow at 390 and 768px, run lint, typecheck and build. Report only coverage, failed checks and remaining visible differences. Never claim exact parity without verification.
