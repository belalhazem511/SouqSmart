# SouqSmart V14 — Workflow, code quality and defensive security audit

**Release status: frontend preview only; not approved for production, live payments or handling real customer documents.**

## Scope
Continued from V13. Preserved the existing apps, routing, source assets and original reference images; no CSS changes or new package dependencies. This pass targets behavior, data validation and accidental exposure, not another visual redesign.

## Verified behavior
- 15/15 automated validation tests passed (see V14-unit-results.txt).
- 18/18 isolated Chromium scenario groups passed (see V14-browser-results.json). Actual React components were rendered with mocked Next.js router, translation and browser-state adapters, using synthetic data. No real server/network transactions.
- Admin: 11 sections rendered; tested local product draft, company status, quotation assignment, orders, payment notes and permissions drafts.
- Company: 10 sections rendered; tested offer draft, stock, request progression, shipment, profile and brand-request feedback.
- Customer: tested cart/variant/wishlist/quantity, checkout preview, quotation wizard, registration preview, support, return and address controls.
- Four pure TypeScript utility modules passed strict standalone type checking. Source syntax checks passed for 143 TS/TSX, 31 CSS, 15 JSON. This is not a full Next.js typecheck/lint/build.

## Fixes
- Centralized catalog-based cart validation, recalculation of preview prices, duplicate merging, quantity/line/storage limits and stock guards.
- Centralized contact, room, area and plan-file selection validation. Bound room count, file count/size, allowed formats and required review fields. Files are selected locally, not uploaded.
- Checkout requires valid contact/address; repeated preparation blocked and changed-cart state invalidates prepared result. Payment success sample restricted to development QA; normal route does not claim verified payment.
- Registration validates fields and password confirmation, does not retain password/code or falsely claim a verification email was sent.
- Bounded support/return state, blocked resolved ticket replies, invalid return quantities, invalid file selection and non-delivered returns.
- Fixed company draft ID generation for preview origins. Stock changes no longer activate unapproved draft products. Constrained local status transitions.
- Validated admin editor fields/notes and centralized safer CSV cell serialization.
- Configured security headers for all three apps. Admin/company production previews default to unavailable unless explicitly opted in as a public demonstration. This is NOT authentication, a complete CSP or access control.
- Added reproducible pure validation tests and an optional real-server route smoke script. Smoke script was NOT run against full Next.js.

## Production workflow blockers
| Workflow | Existing state | Required server implementation |
|---|---|---|
| Customer signup/sign-in/OTP | Local preview | Verified identity, secure sessions, password reset, throttling |
| Cart/checkout | Local preparation | Authoritative pricing, stock, shipping, transactional orders |
| Payment/refund | No provider or verified settlement | Hosted PSP checkout, signed event verification, idempotency, reconciliation, refunds |
| Quotation | Local wizard and preview records | Durable drafts, actual submission, ownership and supplier assignment |
| Company onboarding | Profile preview only | Signup, private document upload/storage, review queue, approval and rejection |
| Product/brand onboarding | Local draft/offer and brand request UI | Server review, approval gates, publication and audit |
| Admin dashboard | Local preview state | Server permissions, role/tenant checks, durable actions and audit logs |
| Support/returns | Local browser state | Authorized durable records, private attachments and real resolution |
| Performance | Input caps and duplicate checks | Staging load/concurrency tests, DB indexes, caching, observability |

## Defensive security checklist before launch
- Server-enforced authentication, MFA for privileged accounts, role and tenant ownership checks on every protected action.
- Secure cookies/session expiry, CSRF protection where applicable, validation on server, private documents with restricted access and scanning, short-lived download links.
- Server-owned price, inventory, order status and payment status; do not trust browser state. Payment provider hosted forms; never store raw card details. Verify provider callbacks and reconcile financial records.
- Rate limits and resource quotas; transaction/concurrency tests, safe logging and secrets management; dependency/security audit with actual installed versions.
- Authorized staging tests using synthetic accounts across customer/company/admin roles. No real payments, uploads, intrusion attempts, capacity benchmark or production security certification performed.

## Run on the intended development machine
Required by package.json: Node >=24.23.0 <25 and pnpm 12.26.0.

```powershell
pnpm install --frozen-lockfile
pnpm test:workflow
pnpm typecheck
pnpm lint
pnpm build
```

Run each app in a separate terminal: `pnpm dev:storefront`, `pnpm dev:admin`, `pnpm dev:company`. Ports 3000, 3001, 3002 respectively. To run optional local route smoke after starting all three:

```powershell
py -m pip install -r tools/visual-qa/requirements.txt
py -m playwright install chromium
py tools/workflow-qa/live_smoke.py
```

This smoke checks routes, not production commerce. Do not enable public preview access for live operations. Do not enter real customer data or documents into the preview.

## Environment limitations
Audit environment Node v22.16.0, missing pnpm and complete Next.js dependencies, no external network. Full project typecheck/build, dependency CVE audit, full live end-to-end tests, cross-account authorization and performance/load tests were not performed. Backend/API/database/payment service not supplied. No 100% pixel-perfect regression claim for V14.

## Archive
Includes the source workspace, original references and test reports. Previous V12/V13 rendered comparison images are omitted to reduce archive size; their JSON/report results remain. The original reference screenshots are retained.
