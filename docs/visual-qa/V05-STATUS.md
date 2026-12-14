# SouqSmart V05 — directory reference QA and workspace corrections

## Changes
- Preserved the previously user-accepted Home, Catalog and Product Details code byte for byte.
- Refined directory-only CSS: filter geometry, min-width-safe grid tracks, card interior insets, reference verified mark and artwork sizing.
- Separated reference-only company names, content, count and six cards into a dev-gated snapshot fixture. The normal company data source, routes, actions and all other pages remain unchanged.
- Extracted individual logo and product-photo artwork from the user-supplied directory reference; no screenshot-backed UI.
- Restored root Prettier config by re-exporting the existing shared config.
- Added a 42-image Playwright screenshot manifest, a strict fail-closed pixel comparator and local QA instructions.

## Validation
- Actual local TypeScript compiler 6.0.3: admin PASS, company PASS. Storefront still reports the same four missing-export errors as V04 (transitive framer-motion and use-intl declarations absent). No new TypeScript diagnostics.
- QA comparator self-test PASS: exact equality accepted, one differing pixel rejected even below RGB threshold 32, all 42 reference paths found.
- Actual browser runtime: BLOCKED in this environment. Node 22.16.0 rather than required 24.23+, no pnpm executable, incomplete Windows dependency artifacts (including no React/Next runtime JS and missing transitive dependencies). No full build, screenshot, accessibility or interaction test is certified.
- The original apps.zip cannot be opened as a complete ZIP here; the prior verified cumulative V04 workspace was used instead. Root API-client and types directories remain empty; they are not imported by the frontend. No invented API or replacement type declarations were added.
- No new page is visually approved. Companies Directory remains NOT APPROVED. Do not advance until the actual running application's comparison is reviewed. The missing quotation-details route is recorded in the QA manifest.
- This is a full SOURCE workspace handoff, not a finished 100%-matched frontend. Install actual pinned dependencies locally and use the included verification gate.

## Local use
See tools/visual-qa/README.md. The reference-only Companies snapshot is available in development at /en/companies?visualQA=1 when SOUQ_VISUAL_QA=1. It is read-only: the reference only provides one page; ordinary /en/companies remains interactive, retains demo disclaimers and uses the existing data. In a fresh browser context the QA script seeds sample cart/profile state, without changing normal customer state.
