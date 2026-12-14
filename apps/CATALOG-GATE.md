# Catalog-only candidate — gate FAILED / not approved

Base: SouqSmart_Reference_Alignment_Source.zip, not a newly exported live repository.
Only catalog-related source files are included. No Home component or style was edited.
The shared shell change is scoped by data-reference-screen="catalog".

## Visual QA
1487×1058, DPR 1. Chromium renders actual catalog JSX through an isolated harness with mocked React/framework hooks and deterministic screenshot data. Product artwork in the QA harness was taken from the reference, only for diagnosis. It is not production code or part of the source patch. Header/sidebar/footer are not rendered by this harness. This is not a full-app test or acceptance screenshot.

Main-content bounds (x249..1469,y63..923):
First isolated capture: 118840 pixels differing by >32 in at least one RGB channel (11.304%).
Final isolated capture: 104931 (9.981%). The strict gate is not passed. These figures exclude the shared shell. The unthresholded differences are not zero.

Measured final preview DOM:
Toolbar y150; filters x250 y201 w223 h697; grid x481 y204; first card w308.25 h226; pagination y887.

## Remaining blockers
- Original apps.zip cannot be read as a complete ZIP. This candidate is based on the last readable source package.
- Monorepo root and workspace packages are missing; full Next.js build, integration and interactions cannot be tested here.
- Existing real preview catalog has 8 products; the reference depicts 24 results, 9 visible switches with exact sellers, prices, ratings and facet counts. No false production data was injected. A controlled fixture or confirmed catalog dataset is required for full visual comparison.
- Fonts, artwork, icons, color, exact text placement and shell still have remaining differences.
- Do not advance to any next screen until the real Catalog passes full-screen visual and functional checks.

## Apply
This is a candidate patch, not an approved release. Back up the repository. Merge the storefront/ directory into apps/storefront/ and do not remove other files. Review the changed files before applying, especially if local changes were made after the previous archive.
