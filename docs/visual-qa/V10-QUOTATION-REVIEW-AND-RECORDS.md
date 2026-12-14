# V10 — Quotation Review, Details and My Quotations

Base: cumulative V09 workspace. This is a source-level candidate, not a visually approved release.

## Implementation
- Review: numbered seven-step indicator, breadcrumbs, six reusable panels, editable contact section, property/device/brand/supplier summaries, consent and preview-only completion.
- Existing optional assistance and request-detail steps remain accessible from contact edit mode and return to review. The existing wizard data stays in memory.
- My Quotations: functional status filters and search, status badges, responsive card layouts, product thumbnails and draft progress for reference fixtures.
- Details: navy header, project facts, room-requirement table, company contact panel, copy summary and timeline.
- Reference-specific records SQ1024/SQ1023/SQ1022 are only selected by the development route when SOUQ_VISUAL_QA=1 and ?visualQA=1. The normal illustrative records and existing URLs remain available. No actual requests are sent and no real contact history is fabricated.
- The WhatsApp control is disabled without a verified contact. The reference-only View Profile control is disabled rather than routing to an unrelated real supplier. Normal company profiles link to existing matching suppliers.
- No persisted draft restoration or submission backend exists in the supplied workspace. Continue Draft in QA opens the existing builder; normal sample drafts are labeled Create New Quotation rather than implying restoration.
- Review uses the actual wizard selections, so missing fields (e.g. occupancy/floors, actual selected brand or contact values) can differ from reference. No fake defaults added to production data.

## Checks executed
- 135 TS/TSX source files parsed using TypeScript API, no syntax diagnostics.
- 25 CSS files parsed; new module declarations checked, no parser errors.
- 17 JSON files parsed.
- All 79 new translation keys have EN/AR parity. Literal translation keys and new CSS module references resolved.
- Newly referenced local images exist. All 42 JPEG references byte-identical to V09.
- Storefront typecheck with available temporary type dependencies returned four pre-existing dependency-export errors (motion/react useReducedMotion and AnimatePresence; next-intl hasLocale in two files). No diagnostics in edited files.
- Shared UI typecheck passed in temporary verification tree. Admin/Company typecheck could not resolve their dependencies in that tree; not a fresh pass.
- Full Next.js build, actual-browser screenshot comparison, responsive behavior and click-through QA NOT verified in this run. No 100% pixel-match claim.

## Local verification
Run pnpm install and pnpm dev:storefront from the project root in your normal environment.
For reference fixtures set $env:SOUQ_VISUAL_QA = "1" before starting the dev server.
Then run:
- py tools/visual-qa/verify.py --screen quotation-review
- py tools/visual-qa/verify.py --screen quotations
- py tools/visual-qa/verify.py --screen quotation-details

Next phase: Admin Portal detailed reconstruction, plus pending real-browser comparisons and final QA.
