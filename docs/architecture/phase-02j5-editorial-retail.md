# Phase 02J5 — Editorial smart-home retail

Task: reference-led evolution of J4. Owner: Storefront (home, catalog, shell, customer services).
Acceptance: brighter retail surfaces, richer natural imagery, an actual promotional art treatment in the existing assistance panel, clear blue purchase actions and navy hero; preserve layout tracks, all control positions/dimensions, existing content, local-preview behavior and bilingual navigation. References: supplied TechBazaar and EchoNest screenshots and original SouqSmart homepage/assisted quotation mockups. No imitation of competitor branding.

Files:
- MODIFY `apps/storefront/src/features/home/home.module.css` — refine existing hero, partner strips, categories, product stages, and assistance panel.
- MODIFY `apps/storefront/src/features/products/products.module.css` — carry the brighter product-stage treatment into catalog/details, preserving actions and selected states.
- MODIFY `apps/storefront/src/components/layout/storefront-shell.module.css` — refine the existing navigation and branded footer surfaces.
- MODIFY `apps/storefront/src/features/customer-services/customer-services.module.css` — align existing login artwork with the home campaign.
- CREATE `apps/storefront/public/images/home/assistance-interior.webp` — cropped preview artwork from the supplied original assisted quotation mockup; not a supplier photo.
- CREATE `docs/architecture/phase-02j5-editorial-retail.md` — change plan, actual checks, caveats and rollback instructions.

Reuse existing hero/photo preview assets, CSS Modules, color tokens and behavior; CSS only plus local WebP artwork. No dependency/API/database/permission/environment/TypeScript changes. No new marketing claims, ratings or offers. Out of scope: Admin/Company, official product photography, real backend operations. Verification: verify J4 input files against released patch, validate CSS, compare isolated component geometry in English/Arabic at 390/768/1280/1440px; inspect screenshots; verify archives. Full Next.js build unavailable in this environment.

## Verification results
- Four CSS additions parsed successfully; all changed declarations are presentation-only.
- 32 before/after isolated Chromium geometry comparisons passed (home, catalog, customer services, shell; four viewport sizes; both direction modes).
- Inspected the representative full shell, homepage and authentication fixture screenshots. These are reconstructed browser fixtures, not screenshots of the live Next.js application.
- Production build, ESLint and application E2E are not run; the pinned dependencies/toolchain are unavailable.
- No TSX, logic, lockfile, backend or shared package changes.
- Rollback ZIP replaces the four CSS files with their exact J4 contents; the unused illustration and this documentation may remain harmlessly on disk.
- Imagery is preview artwork from supplied design mockups, not verified supplier photography.
