# Phase 2 — Proposed additions (NOT in the spec)

Status: **proposal** · Date: 2026-12-08 · These routes are **not** part of the 150-route registry. They are listed so the frontend and Phase 3 do not invent ad-hoc workarounds. Each is subject to OD-10 (additions go through this register and a change plan) and none is implemented in Phase 2.

Totals: **150 spec routes + 62 proposed routes = 212 documented routes.**

**Phase 5.1 update:** PA-08 and PA-09 are **accepted** (minimum enrolment form, implemented in S1) — 35 accepted, 27 still proposal.

**Phase 5 status (2026-12-08): 33 accepted, 0 rejected in this phase, 29 still proposal.** The eight blocking groups are decided in `05-decision-resolution.md` §4; the full accepted list is in §5 there. Accepted: PA-03; PA-15…PA-20; PA-22; PA-25…PA-29; PA-30…PA-35; PA-36…PA-41; PA-42…PA-46; PA-55…PA-57. PA-55…PA-57 are written out in `contracts/files.md`. The rows below keep their `BLOCKING`/`RECOMMENDED`/`OPTIONAL` marks as historical evidence of why each was proposed.

Status key: `BLOCKING` = a workflow in the spec cannot complete without it; `RECOMMENDED` = the frontend would otherwise poll or fake it; `OPTIONAL` = quality of life.

---

## A. Vendor application status & revision — `BLOCKING`

| ID | Method | Path | Purpose | Why the spec needs it |
|---|---|---|---|---|
| PA-01 | GET | `/vendor/application` | Read the current application: status, reviewer note (both languages), missing fields/documents, revision number | `POST /vendor/application` only writes; a vendor cannot check progress or see why it was rejected |
| PA-02 | GET | `/vendor/application/revisions` | Revision history with decisions and timestamps | Approvals are reviewed per revision; without it a vendor cannot see what changed between attempts |
| PA-03 | POST | `/vendor/application/reopen` | `Rejected → Draft` so the vendor can edit and resubmit | §11 has `Rejected → Draft` (`Reopen`) but the registry has **no route** for it; `POST /vendor/application` currently has to perform two transitions implicitly |
| PA-04 | GET | `/vendor/documents` | List own documents with status and expiry | `POST /vendor/documents` only writes; a vendor cannot see which document was rejected |
| PA-05 | DELETE | `/vendor/documents/:id` | Retire a superseded document (soft, `ArchivedAt`) | Replacing a document otherwise leaves no way to remove a wrong upload; never a hard delete |

## B. Account & session management — `RECOMMENDED`

| ID | Method | Path | Purpose | Why |
|---|---|---|---|---|
| PA-06 | GET | `/auth/sessions` | List active sessions (device, last seen, mode) | `Session` rows exist and support revocation, but a user cannot see or manage them |
| PA-07 | DELETE | `/auth/sessions/:id` | Revoke one session | Logout is current-session-only; a lost device needs targeted revocation (OD-41 dependency) |
| PA-08 | POST | `/auth/2fa/setup` | Start TOTP enrolment, return provisioning material | Admin 2FA is mandatory (INV-05) but the registry has no enrolment route — `verify-2fa` assumes a secret exists |
| PA-09 | POST | `/auth/2fa/enable` | Confirm enrolment with a first code, return recovery codes | Completing enrolment must be verified, not assumed |
| PA-10 | POST | `/account/email/change` | Request an email change (verification sent to both addresses) | Profile update deliberately excludes email; without this there is no supported path |
| PA-11 | POST | `/account/email/verify` | Confirm the email change | The change must be verified before it takes effect |

## C. Admin review of profiles, brands and categories — `BLOCKING`

| ID | Method | Path | Purpose | Why |
|---|---|---|---|---|
| PA-12 | POST | `/admin/companies/:id/request-changes` | `PendingReview → ChangesRequested` with a reason | §11 defines `RequestChanges`; the registry has approve/reject/status only, so reviewers must reject a nearly-correct application |
| PA-13 | GET | `/admin/companies/:id/documents` | Review the submitted documents (metadata + signed read URL) | Approve requires `acceptedDocuments[]`, but nothing lists them |
| PA-14 | GET | `/admin/product-review-requests` | The product review queue (by revision) | `/admin/products` lists products, not review requests; approvals are per revision and need a queue |
| PA-15 | GET | `/admin/brand-requests` | Brand request queue | Vendors can create requests (`POST /vendor/brand-requests`) that nobody can see or decide |
| PA-16 | POST | `/admin/brand-requests/:id/approve` | Approve and create the `Brand` | A request with no decision route is a dead end |
| PA-17 | POST | `/admin/brand-requests/:id/reject` | Reject with a reason | Same |
| PA-18 | GET | `/admin/category-requests` | Category request queue | Same gap as brands |
| PA-19 | POST | `/admin/category-requests/:id/approve` | Approve and create the `Category` | Same |
| PA-20 | POST | `/admin/category-requests/:id/reject` | Reject with a reason | Same |
| PA-21 | GET | `/admin/companies/:id/members` | View company memberships and roles | Admin suspension/ownership transfer needs to see who is the owner (INV-04) |

## D. Quotation gaps — `BLOCKING`

| ID | Method | Path | Purpose | Why |
|---|---|---|---|---|
| PA-22 | POST | `/admin/quotations/:id/assign` | Assign eligible companies (`Submitted → Open`) | `Submitted → Open` is admin/system per §6, but the registry has no assignment route; a request nobody is assigned to is stuck |
| PA-23 | GET | `/quotation-offers/:id` | Read one offer (marks `Submitted → Viewed`) | `GET` must not mutate, so the "viewed" signal needs a dedicated read path |
| PA-24 | POST | `/vendor/quotation-offers/:id/withdraw` | Withdraw a submitted offer explicitly | The registry has only `PATCH`; withdrawal is currently folded into `PATCH` with a flag, which is a worse contract |

## E. Shipment management — `BLOCKING` (OD-35)

| ID | Method | Path | Purpose | Why |
|---|---|---|---|---|
| PA-25 | GET | `/vendor/shipments` | List own shipments | A vendor cannot see what it has shipped; tracking exists only per shipment id |
| PA-26 | POST | `/vendor/shipments` | Create a shipment for order items | `PATCH /vendor/orders/:id/status` currently has to create shipments inline — a heavy side effect inside a status route |
| PA-27 | PATCH | `/vendor/shipments/:id` | Update carrier/tracking/estimated delivery | A typo in a tracking number otherwise needs a support ticket |
| PA-28 | POST | `/vendor/shipments/:id/events` | Append a tracking event | Events exist in the model with no writer |
| PA-29 | POST | `/vendor/shipments/:id/proof-of-delivery` | Attach POD evidence | `Deliver` requires POD or carrier evidence, with no route to upload it |

## F. Installation management — `BLOCKING` (OD-36)

| ID | Method | Path | Purpose | Why |
|---|---|---|---|---|
| PA-30 | GET | `/admin/installations` | Installation queue | Assignments (`Requested → Assigned`) have no admin list to work from |
| PA-31 | POST | `/admin/installations/:id/assign` | Assign a verified provider | §9 `Assign` has no route |
| PA-32 | GET | `/provider/installations` | Provider's own assignment list | Providers see nothing; INV-62 scoping is unimplementable without it |
| PA-33 | POST | `/provider/installations/:id/start` | `Scheduled → InProgress` | §9 `Start` has no route |
| PA-34 | POST | `/provider/installations/:id/complete` | Complete **with evidence** | `POST /installations/:id/confirm` is the customer's confirmation; INV-62 requires provider evidence first |
| PA-35 | POST | `/provider/installations/:id/fail` | Record a failed visit with reason | §9 `Fail` has no route; reschedule depends on it |

## G. Refund processing — `BLOCKING` (OD-34)

| ID | Method | Path | Purpose | Why |
|---|---|---|---|---|
| PA-36 | GET | `/admin/refunds` | Refund queue | `Refund` exists in the model and the state machine, with no admin surface |
| PA-37 | POST | `/admin/refunds` | Request a refund against a payment | `Requested` state has no creator route |
| PA-38 | POST | `/admin/refunds/:id/approve` | `Requested → Approved` | No route |
| PA-39 | POST | `/admin/refunds/:id/process` | `Approved → Processing` (provider call) | No route |
| PA-40 | GET | `/refunds/:id` | Customer view of a refund's state | Customers are told "a refund was issued" with no way to check |
| PA-41 | POST | `/admin/payments/:id/confirm-transfer` | Confirm a manual bank transfer as `Paid` | INV-41 requires explicit admin confirmation; the registry has the customer's proof upload but no confirmation |

## H. Returns workflow — `BLOCKING` (OD-34)

| ID | Method | Path | Purpose | Why |
|---|---|---|---|---|
| PA-42 | POST | `/admin/returns/:id/approve` | `Requested → Approved` | `POST /returns` can be created and listed, never decided |
| PA-43 | POST | `/admin/returns/:id/reject` | Reject with reason | Same |
| PA-44 | POST | `/admin/returns/:id/inspect` | `Received → Inspecting → RefundPending` | Refund creation is gated on inspection (INV-61) |
| PA-45 | POST | `/returns/:id/cancel` | Customer cancels before shipment | §8 `Cancel` has no route |
| PA-46 | POST | `/returns/:id/ship` | Customer records the return shipment | §8 `Ship` has no route |

## I. Support moderation — `RECOMMENDED`

| ID | Method | Path | Purpose | Why |
|---|---|---|---|---|
| PA-47 | GET | `/admin/support/tickets` | Staff ticket queue | `GET /support/tickets` is customer-scoped; staff has no queue |
| PA-48 | PATCH | `/admin/support/tickets/:id` | Assign / reprioritise / resolve / close | §14 transitions have no route |
| PA-49 | POST | `/conversations/:id/read` | Mark a conversation read (unread counts) | Reads must not mutate, so unread state needs an explicit route |
| PA-50 | POST | `/admin/reviews/:id/hide` | Hide an abusive review (never delete) | Reviews publish immediately (INV-63 has no moderation step); abuse handling needs *some* lever |

## J. Stock alerts — `RECOMMENDED`

| ID | Method | Path | Purpose | Why |
|---|---|---|---|---|
| PA-51 | GET | `/account/stock-alerts` | List own alerts | `POST /products/:id/stock-alerts` creates rows a customer can never see or cancel |
| PA-52 | DELETE | `/account/stock-alerts/:id` | Cancel an alert | Consent withdrawal (OD-04) |
| PA-53 | GET | `/vendor/stock-alerts` | Demand signal per variant | The vendor that would satisfy the alert cannot see the demand |

## K. Import job — `RECOMMENDED`

| ID | Method | Path | Purpose | Why |
|---|---|---|---|---|
| PA-54 | GET | `/vendor/products/import/:jobId` | Job status, progress and per-row errors | `confirm` returns `202`; without a status route the client polls nothing |

## L. File assets — `BLOCKING` (infrastructure)

| ID | Method | Path | Purpose | Why |
|---|---|---|---|---|
| PA-55 | POST | `/files/uploads` | Declare an upload, return a short-lived signed target | Every route that accepts a `fileAssetId` has no way to obtain one (OD-25) |
| PA-56 | POST | `/files/uploads/:id/complete` | Confirm the upload, trigger scan | Scan state must not be client-asserted |
| PA-57 | GET | `/files/:id` | Metadata + signed read URL (owner or authorized reader) | Document previews need a route; direct storage URLs must not be public |

## M. Order & settlement administration — `RECOMMENDED`

| ID | Method | Path | Purpose | Why |
|---|---|---|---|---|
| PA-58 | POST | `/admin/orders/:id/force-cancel` | Super Admin force-cancel with reason and audit | §1/§2 `ForceCancel` is defined but unreachable |
| PA-59 | POST | `/admin/settlements/:id/submit` | `Draft → PendingApproval` | `POST /admin/settlements` creates a draft that cannot move |
| PA-60 | POST | `/admin/settlements/:id/approve` | `PendingApproval → Approved` (Super Admin) | INV-47 requires approval |
| PA-61 | POST | `/admin/settlements/:id/confirm-paid` | `Processing → Paid` with unique payout reference | Payout confirmation otherwise has no route |
| PA-62 | PATCH | `/notifications/read-all` | Mark all notifications read | Bulk action; the per-row route is 30 calls for a normal inbox |

---

## Explicitly rejected proposals

| Idea | Verdict | Reason |
|---|---|---|
| `DELETE /admin/orders/:id` | **Rejected** | Orders, payments, invoices are never deleted (OD-21, INV-48). Force-cancel is the only correct lever. |
| `PATCH /admin/orders/:id/status` | **Rejected** | Parent status is derived from vendor orders (INV-36); a free-form status write would corrupt it. |
| `DELETE /reviews/:id` | **Rejected** | Hide, never delete; the review is evidence in a dispute. |
| `GET /admin/settings/:key/secrets` | **Rejected** | Secrets live in configuration/secret storage, never in the settings table or an API response. |
| `POST /vendor/products/:id/publish` (direct publish) | **Rejected** | Contradicts INV-15 (approval required for new products and shared-spec changes). Approved existing products publish through an offer. |
| `PATCH /vendor/inventory/:id` with `quantityReserved` | **Rejected** | Reservations are only created/released by checkout, expiry and cancel (OD-43); a direct edit breaks INV-16. |
| `GET /products/:id/offers` returning all vendor stock | **Rejected** | Stock per company is confidential; only availability is public. |

## Registration

Each accepted proposal becomes an `OD-29` addition entry (entity + route) with a change plan before implementation. The entities these routes need already exist or are in the Phase 1 model: `CompanyApprovalReview`, `BrandRequest`, `CategoryRequest`, `ProductReviewRequest`, `Shipment`, `ShipmentEvent`, `InstallationAppointment`, `Refund`, `StockAlert`, `ProductImportJob`, `FileAsset`. **No new entity is proposed here.**
