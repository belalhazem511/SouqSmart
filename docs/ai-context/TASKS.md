> V15 update — This file describes an earlier version. See the root README.md and docs/QA.md for the current design, launch scope and test results.

# TASKS — next work

Rules: start with the `AGENTS.md` file plan; record checks actually run and any failures. Work in the frontend workspace only.

## Current focus

1. Continue the visual redesign batches in `FRONTEND-AUDIT.md`, preserving Arabic/English, RTL/LTR, responsive layouts, accessibility, and reduced motion.
2. Review D-09 design direction in `DESIGN.md` before treating the visual direction as final.

## Backlog

- Unify storefront icons with the shared UI package where it improves consistency.
- Decide whether the current Tailwind setup should remain, based on actual frontend usage.
- Connect real flows only after separate backend contracts and implementation are available.

## Done

- 2026-12-12 — removed unused archive, root environment file, generated frontend build/type caches, and empty workflow directories. No frontend source or dependency changes in this pass; prior frontend checks remain the last run.
- 2026-12-12 — removed the backend and database implementation, obsolete API client/type packages, and backend-only tooling/docs at user request; kept all three web apps, shared UI, animation, visual assets, and relevant design/requirements documentation. Offline frozen install, typecheck, lint, build, and format check passed.
- 2026-12-12 — batch 2 storefront shell and homepage polish; typecheck, lint, build, format check, responsive and RTL checks passed.
- 2026-12-11 — batch 1 shared visual tokens and Button polish; typecheck, lint, build, format check passed.
