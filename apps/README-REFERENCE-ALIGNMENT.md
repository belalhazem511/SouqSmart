# SouqSmart — Reference alignment pass (partial, NOT pixel-perfect)

Base: SouqSmart_Updated_Frontend.zip, the latest intact source handoff. The original apps.zip could not be opened as a complete ZIP in the current environment. The 42 reference images and screen blueprints were inspected. This is source code for the existing monorepo, not a replacement project.

## Install safely
1. Stop the dev server and back up or commit existing local work.
2. Extract to a staging folder and review `CHANGED-FILES.txt`. Merge only the listed changed paths (relative to your existing `apps` directory); the full archive also contains unchanged application source for convenience. Do not delete the existing apps directory, packages, lockfile, workspace configuration or environment files.
3. From the existing monorepo root run:
   - `pnpm --filter @souq-smart/storefront typecheck`
   - `pnpm --filter @souq-smart/storefront lint`
   - `pnpm --filter @souq-smart/storefront build`
   - `pnpm --filter @souq-smart/admin typecheck`
   - `pnpm --filter @souq-smart/admin lint`
   - `pnpm --filter @souq-smart/admin build`
   - `pnpm dev:storefront`
4. Verify actual screens at 1487x1058, DPR 1 and real responsive/RTL widths before deploying.

## What changed
- Reused Home's desktop header/sidebar/footer geometry across storefront; removed nested main landmark; login has a separate desktop layout.
- Catalog: full-width toolbar; compact cards; removed extra marketing stat boxes and duplicate detail CTA in compact cards; retained comparison via hover/focus on pointer devices; added company, protocol and hub filters driven by existing data, URL state, removable chips and bilingual strings.
- Separate authentication desktop layouts, without changing existing auth preview behavior.
- Admin light sidebar, full-width header, original existing logo asset, tighter panel geometry.
- Customer account, commerce and quotation common spacing and controls; directory/profile CSS.
- Omitted generated tsbuildinfo and old visual-QA artifacts. No dependency changes. No roles removed and no sample counts or commercial data fabricated. Existing feature actions and demo disclosures retained.

## Limitations
Not a completed 42-screen reconstruction. No fresh browser screenshot, runtime build, full typecheck, accessibility or responsive test was executed in this pass: supplied app folders depend on missing monorepo packages, pnpm workspace catalog, lockfile and dependency graph. The original Stitch source, exact artwork for multiple screens, and reference fixture dataset are absent. Existing catalog has eight products, not the reference 24 results; some screens/flows and admin table structures differ substantially. A dedicated quotation details route was not identified. Authentication is an existing local preview, not live authentication. Visual CSS values are implementation targets rather than verified pixels. Additional per-screen work and comparisons are still required.
