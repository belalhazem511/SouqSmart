# SouqSmart V14.2 — Complete restore package

This archive combines V14, Hotfix 01, and Hotfix 02 in the original application paths.
No separate patches are required. No dependency versions or UI files have been changed beyond those patches.

The user reported 20/20 workflow tests passing, successful typecheck and lint, and
successful production builds for storefront, admin, and company after applying these
two hotfixes. This restore archive preserves those exact source files; it is not a
backup of any additional local edits, browser storage, or uncommitted PC files.

Extract into a new souq-smart folder, open a terminal in the folder containing package.json,
and use Node >=24.23.0 <25 and pnpm 12.26.0.

    pnpm install --frozen-lockfile
    pnpm test:workflow
    pnpm typecheck
    pnpm lint
    pnpm build

Start in separate terminals:
    pnpm dev:storefront  # http://localhost:3000/en
    pnpm dev:admin       # http://localhost:3001/en
    pnpm dev:company     # http://localhost:3002/en

This is a frontend preview. Real payments, authentication, company approvals, secure
uploads and persistence still require backend integration. Visual matching is not certified
as 100%. No node_modules, build output, secrets, or Git history are included.
