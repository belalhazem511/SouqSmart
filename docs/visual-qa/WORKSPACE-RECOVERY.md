# SouqSmart — merged workspace, visual gate still open

## Source and merge
- `souq-smart2.zip`: root package.json, pnpm-workspace.yaml, pnpm-lock.yaml, packages/config, packages/ui, documentation, original artwork, and all 42 reference JPEGs.
- `SouqSmart_Consolidated_Frontend_04_Candidate.zip`: the latest cumulative three-app frontend source, including the user-approved Home, Catalog and Product Details, and the Companies Directory candidate.
- The app source files were kept byte-for-byte identical to that candidate. No newly completed screen or 100% match is claimed.
- The previous `apps.zip` supplied original dependency declarations for local type checking, not runtime dependencies shipped in this archive.
- Archived node_modules, .next, .git, .env, and tsbuildinfo are excluded. Historical screenshots under docs/ai-context/screenshots are omitted from this compact handoff; retain your existing local copies.
- The new root archive does not contain apps. The original apps archive and cumulative candidate complement it.
- packages/types and packages/api-client have no source or package manifests in the supplied root archive. Their empty source directories are retained; no replacement code is invented. The three frontend apps directly declare @souq-smart/ui only as a workspace dependency.
- The root lockfile is preserved unmodified. The root archive does not supply a root prettier.config.mjs or root AGENTS.md; preserve the copies in your existing repository, if present.

## Verification performed
Used TypeScript 6.0.3 and dependency declaration files recovered from the original apps archive.
- Admin typecheck: PASS (tsc --noEmit --incremental false).
- Company typecheck: PASS.
- Shared UI typecheck: PASS.
- Storefront typecheck: BLOCKED, four missing-export diagnostics related to transitive dependencies not supplied in the archive: framer-motion (motion/react), and use-intl (next-intl). No assertion that these are bugs in application source. Install the real workspace dependencies and rerun.
- All 15 source JSON files parsed successfully.
- All 42 reference JPEGs present.
- No new visual screenshot or full runtime/build verification was performed: Node 22.16.0 is available here instead of the project's required Node >=24.23.0 <25, pnpm is not installed here, and the supplied Windows node_modules do not include complete transitive dependencies or native Linux bindings.

## Strict visual gate
Home, Catalog, Product Details: accepted by user, not certified as exact pixel equality.
Companies Directory: candidate; current reference is `references/storefront/38-companies.jpg`, route `/en/companies`. Earlier candidate release note incorrectly called it reference 39. Prior isolated result was 14.19% differing pixels in the main content region at RGB difference >32. No new result is claimed.
Remaining screens: not certified. Do not advance to Company Profile until Companies Directory passes review.

## Use in the existing repository
Back up the working tree. Merge the archive into your existing project root rather than deleting the project. Preserve your current local secrets, Git history, any newer changes, existing root configs, and lockfile if it is newer than the supplied one.
With the project's supported Node and pnpm versions installed, run:
```powershell
pnpm install
pnpm --filter @souq-smart/storefront typecheck
pnpm --filter @souq-smart/admin typecheck
pnpm --filter @souq-smart/company typecheck
pnpm --filter @souq-smart/storefront lint
pnpm --filter @souq-smart/storefront build
pnpm dev:storefront
```
Capture the live `/en/companies` page at 1487x1058 DPR 1, compare with 38-companies.jpg, and preserve the already-approved screens. Do not replace live business data with reference-only data outside isolated QA.
