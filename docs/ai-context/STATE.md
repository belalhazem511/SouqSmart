> V15 update — This file describes an earlier version. See the root README.md and docs/QA.md for the current design, launch scope and test results.

# STATE — current status (updated 2026-12-12)

## Scope

- Frontend workspace only: storefront, admin, company, shared UI and tooling, animation, assets, and design/requirements context.
- The API, database implementation, API transport/contracts, and backend-only tooling were removed at the user's request, including ignored local files under `apps/api/` such as `.env` and build output. The UI remains a preview driven by local data and state; real commerce, account, and administration actions are not connected.
- No deployed service or database was changed.

## Frontend progress

- All 40 reference storefront views are represented; admin and company previews are present. Arabic/English and RTL/LTR remain required.
- The frontend audit is in `FRONTEND-AUDIT.md`. Batch 1 established shared visual tokens and Button polish. Batch 2 refined the storefront shell and homepage, including responsive and reduced-motion behavior.
- After cleanup, offline frozen-lockfile installation, `pnpm typecheck`, `pnpm lint`, `pnpm build`, and `pnpm format:check` passed on 2026-12-12. All three frontend apps built successfully.
- Design direction and motion principles are in `DESIGN.md`. The Stitch exploration remains a reference, with final design approval pending (D-09).

## Decisions and gates

- `docs/requirements/open-decisions.md` remains the source for unapproved policy. UI previews must not imply those policies are active.
- Frontend integration with a future backend requires separately approved contracts and implementation.

## Changelog

- 2026-12-12: removed unused `apps/apps.zip`, root `.env`, generated `.next`/TypeScript caches, and empty `.github` workflow directories. Frontend source, dependencies, and design assets remain. The API workflow file had already been deleted in the preceding cleanup.
- 2026-12-12: removed backend/database files, unused API packages, and backend-only workspace commands; retained all three frontend apps, shared UI, motion, design references, and requirements. Offline frozen install, typecheck, lint, build, and format check passed.
- 2026-12-12: batch 2 storefront shell and homepage refinement; typecheck, lint, build, format check, responsive and RTL visual checks passed.
- 2026-12-11: batch 1 shared token foundation and Button polish; typecheck, lint, build, format check passed.
- 2026-12-11: frontend audit, local imagery fixes, first-paint RTL fixes, and cart title localization fix.


## V06 source alignment (2026-12-13)
All reference groups were reviewed together; responsive source-layout changes cover supplier pages, authentication, account, checkout, orders, quotations, support/help and administration. Prior accepted feature source is preserved. Live pixel verification remains blocked by the incomplete runtime dependencies. See docs/visual-qa/V06-ALL-SCREENS-AUDIT.md and V06-LAYOUT-GUIDE.md. No new screen has passed the live visual gate.
