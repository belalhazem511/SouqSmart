# Contract — Admin operations (19 routes)

**S4 implementation note (2026-12-10).** Nine admin routes are live: `GET /admin/products`, `POST /admin/products/:id/approve`, `…/reject` (S4) and `GET /admin/brand-requests`, `…/approve`, `…/reject`, `GET /admin/category-requests`, `…/approve`, `…/reject` (PA-15…PA-20). Divergences: `approve` requires the body `reviewRequestId` (no default) and answers `409 CONFLICT` when the live shared fields no longer hash to the stored snapshot; `reject` requires `reasonCode` from a closed set plus both reason languages; the admin product list returns `changesSummary` as the field names the pending revision would change; `slaDueAt` is always `null` (no SLA policy in force, OD-01 family); Staff holds no catalog-admin permission (A-9).

Owner modules: all. Admin routes are the **only** cross-tenant surface and are audited on every call (OD-22).

Entities: `UserAccount`, `Role`, `UserRole`, `Session`, `Company`, `CompanyApprovalReview`, `CompanyDocument`, `CompanyBadge`, `Product`, `ProductReviewRequest`, `Order`, `VendorOrder`, `QuotationRequest`, `Payment`, `PaymentGroup`, `Settlement`, `FinancialTransaction`, `ReturnRequest`, `Refund`, `Invoice`, `AuditLog`, `SystemSetting`, `Notification`, `FileAsset`.

Access model: `admin` for reads and routine decisions; `superadmin` for irreversible/money-moving operations. `staff` is limited to support reads (tickets, conversations) and to the dashboard's own scope. **Never blanket CRUD** — the authoritative per-resource matrix is `02-admin-operation-matrix.md`; this file covers the 19 registry routes only.

Shared DTO: `AdminPageMeta` — every admin page is `PaginatedResponse<T>` and additionally returns `{ appliedFilters, generatedAt }` inside the body's sibling fields where the route says so.

---

#### `GET /admin/dashboard`

| Field | Value |
|---|---|
| Purpose | Platform overview |
| Access | `admin`, `staff` (staff sees the support subset; money widgets are `admin` only) |
| Request | query `range?` (`Today`\|`7d`\|`30d`\|`90d`\|`custom`), `from?`, `to?`, `compare?: bool` |
| Response | `200 DashboardDto` — `{ range, kpis: [{ key, labelAr, labelEn, value, previous?, deltaPct?, currency? }], series: [{ key, points: [{ at, value }] }], queues: [{ key, labelAr, labelEn, count, oldestAt }], money: { gmv, commission: TBD(OD-02), refunds, settlementsPending }, alerts: [{ code, severity, messageAr, messageEn, link? }] }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `VALIDATION_ERROR`, `FORBIDDEN` (staff requesting `money`) |
| Page / sort / filter | n/a — `range` bounds every series; series capped at 90 points |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Order`, `VendorOrder`, `Payment`, `Settlement`, `Refund`, `Company`, `SupportTicket`, `ReturnRequest`, `ProductReviewRequest` (aggregates only) |
| INV / RACE | INV-05 (2FA), INV-45 (no mutation) |

Notes: `commission` is `TBD(OD-02)` — the figure is returned only when a commission policy is configured, otherwise `null` with a documented reason. `queues` is the actionable part of the dashboard (companies awaiting review, products awaiting review, settlements awaiting approval, returns awaiting inspection) and each count must match the corresponding list route's `totalCount` for the same filters — a mismatch is a bug.

---

#### `GET /admin/users`

| Field | Value |
|---|---|
| Purpose | List users |
| Access | `admin` (read); `staff` read of non-sensitive fields |
| Request | query `q?` (email/name), `role?` (repeatable), `status?`, `companyId?`, `twoFactorEnabled?`, `createdFrom?`, `createdTo?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<AdminUserDto>` — `{ id, email, displayName, phone, roles: string[], status, emailVerified, twoFactorEnabled, companies: [{ id, nameAr, nameEn, role }], ordersCount, createdAt, lastLoginAt?, suspendedReason? }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `INVALID_FILTER`, `INVALID_SORT`, `FORBIDDEN` |
| Page / sort / filter | offset default 20, `pageSize` ≤ 200; sort `createdAt`, `lastLoginAt`, `email` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `UserAccount`, `UserRole`, `CompanyMembership`, `Company`, `Session` (count) |
| INV / RACE | INV-05, INV-07 is **not** applied here (cross-tenant read is the point) — but every call is audited with the actor and the filters used |

Notes: `email` is returned in full to `admin` and masked to `staff`. This is the only place cross-user listing is legitimate; the audit row records `actorId`, filters and result count so a data-browsing pattern is detectable.

---

#### `PATCH /admin/users/:id/status`

| Field | Value |
|---|---|
| Purpose | Manage account status |
| Access | `admin` for `Suspend`/`Reactivate`; **`superadmin`** for elevation/demotion of privileged roles |
| Request | `SetUserStatusRequest` — `action: "Suspend"\|"Reactivate"\|"ForceLogout"`, `reason` (required), `roleChange?: { add?: string[], remove?: string[] }` |
| Response | `200 AdminUserDto` + `ETag` |
| Status codes | `200`, `400`, `403`, `404`, `409`, `412`, `428` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `FORBIDDEN` (role escalation without `superadmin`), `ILLEGAL_STATE_TRANSITION`, `CONCURRENCY_CONFLICT` |
| Page / sort / filter | n/a |
| Idempotency | Idempotent per action (`Suspend` twice → `200`) |
| Transitions | `UserAccount`: `Active ↔ Suspended`; `Session`: all `Active → Revoked` on `Suspend`/`ForceLogout`; `UserRole`: add/remove audited |
| Entities touched | `UserAccount`, `Session`, `UserRole`, `Role`, `CompanyMembership` (suspended membership when a vendor loses access), `AuditLog` |
| INV / RACE | **INV-05** (an admin can never remove the last Super Admin — `409`), **INV-06**; RACE-18 (revocation effective next request) |

Notes: the role change is in this route because the registry has no dedicated role route; it is restricted to `superadmin` and refuses to remove the last active `SuperAdmin` or to demote yourself. A suspended user's open orders are not cancelled — suspension blocks new actions, not obligations.

---

#### `GET /admin/companies`

| Field | Value |
|---|---|
| Purpose | List companies with application state |
| Access | `admin`, `staff` (read) |
| Request | query `status?` (repeatable), `companyTypeId?`, `q?`, `documentsMissing?`, `awaitingReview?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<AdminCompanyDto>` — `{ id, nameAr, nameEn, slug, companyType, status, isVerified, documents: { required, verified, pending, missing[] }, submittedAt?, reviewedAt?, reviewerId?, sellingPaused, ordersCount, gmv: TBD(OD-02), createdAt }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset default 20; sort `submittedAt`, `createdAt`, `name`, `status`; default `submittedAt` asc when `awaitingReview=true` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Company`, `CompanyDocument`, `CompanyApprovalReview`, `CompanyMembership`, `CompanyType` |
| INV / RACE | INV-08 semantics (admin sees archived), audit on read |

---

#### `POST /admin/companies`

| Field | Value |
|---|---|
| Purpose | Create a company on a vendor's behalf (onboarding support) |
| Access | `admin` |
| Request | `AdminCreateCompanyRequest` — company fields + `ownerUserId` (existing user) + `companyTypeId`, `taxId`, `commercialRegister`, `skipApplication?: false` (**must be false**: this route creates a `Draft`, it does not approve) |
| Response | `201 AdminCompanyDto` with `status: "Draft"` |
| Status codes | `201`, `400`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND` (owner user), `OWNER_ALREADY_EXISTS` (that user already owns another company), `CONFLICT` (duplicate tax id / commercial register) |
| Page / sort / filter | n/a |
| Idempotency | Not keyed; duplicate tax-id/register is the guard |
| Transitions | `Company`: `— → Draft`; `CompanyMembership`: `— → Owner` for `ownerUserId` |
| Entities touched | `Company`, `CompanyMembership`, `CompanyType`, `AuditLog`, `Notification` |
| INV / RACE | **INV-04** (one active owner), INV-05 |

Notes: deliberately **cannot** approve. Admin-created companies go through the same document + review path, so there is no privileged bypass of the approval workflow — a mismatch here would be a compliance hole rather than a convenience.

---

#### `POST /admin/companies/:id/approve`

| Field | Value |
|---|---|
| Purpose | Approve company |
| Access | `admin` |
| Request | `ApproveCompanyRequest` — `note?`, `badgeIds?: uuid[]`, `verificationLevel?` (**TBD(OD-04)**), `acceptedDocuments: uuid[]` (each must be `Pending` or `Verified`) |
| Response | `200 AdminCompanyDto` with `status: "Approved"` |
| Status codes | `200`, `400`, `403`, `404`, `409`, `412` |
| Error codes | `VALIDATION_ERROR`, `DOCUMENT_REQUIRED` (a required type is missing/unverified), `ILLEGAL_STATE_TRANSITION` (only `PendingReview`), `CONCURRENCY_CONFLICT` |
| Page / sort / filter | n/a |
| Idempotency | Idempotent while already `Approved` → `200` |
| Transitions | `Company`: `PendingReview → Approved` (`ApprovedAt`, `IsVerified`); `CompanyApprovalReview`: `Pending → Approved`; `CompanyDocument`: `Pending → Verified`; `CompanyBadge` attach |
| Entities touched | `Company`, `CompanyApprovalReview`, `CompanyDocument`, `CompanyBadge`, `Notification`, `AuditLog` |
| INV / RACE | **§11 status machine** ("approval without documents" is forbidden); RACE-06-style concurrency on the reviewer row |

Notes: the review row is the audit object — one decision, one reviewer, one timestamp. `If-Match` on the company prevents two reviewers approving concurrently. Approval does **not** auto-activate offers: a suspended-for-approval vendor must resume selling explicitly (see `/vendor/selling-status`).

---

#### `POST /admin/companies/:id/reject`

| Field | Value |
|---|---|
| Purpose | Reject with reason |
| Access | `admin` |
| Request | `RejectCompanyRequest` — `reasonCode` (closed set: `DocumentsInvalid`, `DocumentsMissing`, `IneligibleCategory`, `Duplicate`, `PolicyViolation`, `Other`), `reasonAr`, `reasonEn`, `allowResubmit: bool` (default `true`) |
| Response | `200 AdminCompanyDto` with `status: "Rejected"` |
| Status codes | `200`, `400`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR` (both reason languages required), `ILLEGAL_STATE_TRANSITION`, `NOT_FOUND` |
| Page / sort / filter | n/a |
| Idempotency | Not idempotent-but-harmless: a second reject is `409` (the decision is already made) |
| Transitions | `Company`: `PendingReview → Rejected`; `CompanyApprovalReview`: `Pending → Rejected` |
| Entities touched | `Company`, `CompanyApprovalReview`, `Notification`, `AuditLog` |
| INV / RACE | §11 |

Notes: `reasonCode` is a closed enum so reporting can aggregate rejections; the free-text pair is for the vendor. A rejected company is never deleted; it can reopen to `Draft` and resubmit (which supersedes the rejection with a new review revision).

---

#### `PATCH /admin/companies/:id/status`

| Field | Value |
|---|---|
| Purpose | Manage company status (suspend / reinstate / archive) |
| Access | `admin` for `Suspend`; **`superadmin`** for `Reinstate` and `Archive` |
| Request | `SetCompanyStatusRequest` — `action: "Suspend"\|"Reinstate"\|"Archive"`, `reason` (required), `notifyVendor: bool` (default `true`) |
| Response | `200 AdminCompanyDto` + `ETag` |
| Status codes | `200`, `400`, `403`, `404`, `409`, `412`, `428` |
| Error codes | `VALIDATION_ERROR`, `FORBIDDEN` (reinstate/archive without `superadmin`), `ILLEGAL_STATE_TRANSITION`, `CONCURRENCY_CONFLICT` |
| Page / sort / filter | n/a |
| Idempotency | Idempotent per action |
| Transitions | `Company`: `Approved → Suspended`, `Suspended → Approved`, `Approved/Suspended → Archived`; suspending sets `SellingPaused` and hides offers; archiving sets `ArchivedAt` |
| Entities touched | `Company`, `SellerOffer` (paused), `CompanyMembership` (sessions unaffected), `InventoryReservation` (existing honoured), `Notification`, `AuditLog` |
| INV / RACE | **INV-05**; RACE-10 (in-flight carts fail at checkout), INV-02 |

Notes: suspend **never** cancels open customer orders — they must be fulfilled or cancelled per order policy; doing otherwise would leave customers with paid, abandoned orders. `Archive` requires no open obligations (unsettled balance, open orders) — otherwise `409` with the blocking reasons.

---

#### `GET /admin/products`

| Field | Value |
|---|---|
| Purpose | List product submissions for review |
| Access | `admin`, `staff` (read) |
| Request | query `reviewStatus?` (`Pending`\|`ChangesRequested`\|`Approved`\|`Rejected`\|`Withdrawn`), `status?`, `companyId?`, `categoryId?`, `q?`, `awaitingReview?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<AdminProductDto>` — `{ id, nameAr, nameEn, sku(s), brand, category, company, status, reviewStatus, reviewVersion, submittedAt?, slaDueAt?, hasMedia, hasBilingualContent, changesSummary?, rejectionReason? }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset default 20; default `submittedAt` asc when `awaitingReview=true`; sort `submittedAt`, `updatedAt`, `status` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Product`, `ProductReviewRequest`, `ProductVariant`, `ProductMedia`, `Brand`, `Category`, `Company` |
| INV / RACE | INV-10 (completeness flags), audit on read |

Notes: `slaDueAt` is a review-SLA hint computed from a configured target (configuration, not policy in code). `changesSummary` exists because most reviews are revisions of an already-live product — approving blind is the failure mode to avoid.

---

#### `POST /admin/products/:id/approve`

| Field | Value |
|---|---|
| Purpose | Approve product (or a revision) |
| Access | `admin` |
| Request | `ApproveProductRequest` — `reviewRequestId` (required: which revision is being approved), `note?`, `publishImmediately: bool` (default `true`) |
| Response | `200 AdminProductDto` with `status: "Published"` |
| Status codes | `200`, `400`, `403`, `404`, `409`, `412` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `REVIEW_REQUIRED` (no open review request), `ILLEGAL_STATE_TRANSITION` (already approved at this revision), `CONFLICT` (snapshot hash differs from the current product — §12 "approving a request whose snapshot differs"), `CONCURRENCY_CONFLICT` |
| Page / sort / filter | n/a |
| Idempotency | Idempotent per `reviewRequestId` |
| Transitions | `ProductReviewRequest`: `Pending → Approved`; `Product`: `Draft → Published` (or stays `Published` with new values); offers become publishable |
| Entities touched | `ProductReviewRequest`, `Product`, `SellerOffer`, `ProductMedia`, `AuditLog`, `Notification` |
| INV / RACE | **INV-10, INV-15**; §12 forbidden transitions |

Notes: the hash check is the substance of this route: the reviewer approves **a snapshot**, and if the product changed after the review request was created, approval must fail (`409`) rather than publish unreviewed content. `publishImmediately: false` approves the content but leaves the product `Draft` for a scheduled publish.

---

#### `POST /admin/products/:id/reject`

| Field | Value |
|---|---|
| Purpose | Reject with reason |
| Access | `admin` |
| Request | `RejectProductRequest` — `reviewRequestId`, `reasonCode` (`IncompleteContent`, `WrongCategory`, `Prohibited`, `Misleading`, `Duplicate`, `PricingPolicy`, `Other`), `reasonAr`, `reasonEn`, `fieldPaths?: string[]` |
| Response | `200 AdminProductDto` |
| Status codes | `200`, `400`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `ILLEGAL_STATE_TRANSITION` |
| Page / sort / filter | n/a |
| Idempotency | Second reject → `409` |
| Transitions | `ProductReviewRequest`: `Pending → Rejected`; `Product`: stays `Draft` (or keeps the published revision when rejecting a change to a live product) |
| Entities touched | `ProductReviewRequest`, `Product`, `Notification`, `AuditLog` |
| INV / RACE | §12 |

Notes: rejecting a **revision** of a live product must not unpublish the live version — the `Product` keeps its approved values and the review row is `Rejected`. `fieldPaths` lets the vendor UI jump to the offending fields; it is advisory, not validated against the schema.

---

#### `GET /admin/orders`

| Field | Value |
|---|---|
| Purpose | List orders (cross-tenant) |
| Access | `admin`, `staff` (read, PII-masked) |
| Request | query `status?`, `companyId?`, `customerId?`, `paymentStatus?`, `createdFrom?`, `createdTo?`, `minTotal?`, `maxTotal?`, `q?` (order number / email), `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<AdminOrderDto>` — `{ id, orderNumber, status, customer: { id, displayName, emailMasked }, placedAt, itemCount, grandTotal, paymentStatus, vendorOrders: [{ id, vendorOrderNumber, companyId, status }], flags: string[] }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset default 20, `pageSize` ≤ 200; sort `placedAt`, `grandTotal`, `status` |
| Idempotency | safe GET |
| Transitions | none (status changes are **not** on an admin GET; force-cancel is proposed) |
| Entities touched | `Order`, `VendorOrder`, `PaymentGroup`, `OrderItem` (count) |
| INV / RACE | INV-36 read-only consistency view; audit on read |

Notes: there is **no** `PATCH /admin/orders/:id/status` in the registry, which is correct: order status is derived (see `contracts/orders-payments.md`). The only legitimate admin status action is force-cancel, proposed separately. `flags` surfaces anomalies (`PaymentMismatch`, `OpenReturn`, `StalePendingPayment`).

---

#### `GET /admin/quotations`

| Field | Value |
|---|---|
| Purpose | List quotation requests (oversight and assignment) |
| Access | `admin`, `staff` (read) |
| Request | query `status?`, `cityId?`, `propertyTypeId?`, `expiresBefore?`, `hasOffers?`, `assignedCompanyId?`, `createdFrom?`, `createdTo?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<AdminQuotationDto>` — `{ id, reference, status, customer: { displayName, emailMasked }, propertyType, city, roomCount, itemCount, recipientCount, offerCount, acceptedOfferId?, convertedOrderId?, createdAt, expiresAt }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset default 20; sort `createdAt`, `expiresAt`, `offerCount` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `QuotationRequest`, `QuotationRecipient`, `QuotationOffer`, `Order` |
| INV / RACE | INV-50 (admin may see all; vendors may not), audit on read |

Notes: the assignment action (`Submitted → Open` with recipients) has no admin route in the registry — proposed in `02-proposed-additions.md` because a request nobody is assigned to is otherwise stuck. The list alone cannot unstick it.

---

#### `GET /admin/payments`

| Field | Value |
|---|---|
| Purpose | List payments |
| Access | `admin` |
| Request | query `status?`, `method?`, `provider?`, `orderId?`, `companyId?`, `createdFrom?`, `createdTo?`, `minAmount?`, `maxAmount?`, `hasTransferProof?`, `needsReview?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<AdminPaymentDto>` — `{ id, paymentGroupId, orderId, orderNumber, status, method, amount, currency, provider?, providerReference?, createdAt, paidAt?, transferProof?: DocumentRefDto, refundedTotal, flags: string[] }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset default 20; sort `createdAt`, `amount`, `paidAt` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Payment`, `PaymentGroup`, `Order`, `Refund`, `FileAsset` |
| INV / RACE | INV-43 (no card data — only a provider reference ever appears), audit on read |

Notes: `needsReview` surfaces orphan captures (RACE-05) and manual transfers awaiting confirmation. Confirming a transfer is **not** in the registry — proposed, and it is the only way a transfer payment becomes `Paid` (INV-41).

---

#### `GET /admin/settlements`

| Field | Value |
|---|---|
| Purpose | List settlements |
| Access | `admin` (read, create draft); `superadmin` (approve) |
| Request | query `status?`, `companyId?`, `periodFrom?`, `periodTo?`, `needsApproval?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<AdminSettlementDto>` — `{ id, company: { id, nameAr, nameEn }, period: { from, to }, status, grossSales, commissionTotal, refundTotal, adjustmentTotal, netPayable, currency, approvedBy?, approvedAt?, paidAt?, paymentReference?, unreconciledCount }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset default 20; sort `period.to`, `netPayable`, `status` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Settlement`, `FinancialTransaction`, `Company`, `Refund` |
| INV / RACE | INV-46, audit on read |

---

#### `POST /admin/settlements`

| Field | Value |
|---|---|
| Purpose | Create an authorized settlement (generate a draft for a company/period) |
| Access | `admin` (draft + submit); **`superadmin`** to approve/process in the same call is **not** allowed — approval is a separate step |
| Request | `CreateSettlementRequest` — `companyId`, `periodFrom`, `periodTo`, `adjustments?: [{ amount, reason, reference? }]`, `note?` |
| Response | `201 AdminSettlementDto` with `status: "Draft"` |
| Status codes | `201`, `400`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND` (company), `CONFLICT` (a settlement already exists for that company+period — INV-46), `POLICY_TBD` (commission/settlement schedule not configured, **OD-02**) |
| Page / sort / filter | n/a |
| Idempotency | **`Idempotency-Key` required**; unique `(company, period)` is the backstop |
| Transitions | `Settlement`: `— → Draft` (`Generate`); submission to `PendingApproval` is a separate action |
| Entities touched | `Settlement`, `FinancialTransaction` (aggregation), `Company`, `AuditLog` |
| INV / RACE | **INV-46, INV-47**; **RACE-13** (no double payout — the unique constraint is here, the payout guard is on the state machine) |

Notes: this route **generates numbers, it does not move money**. Approving and paying are separate transitions requiring `superadmin` and a unique payout reference; they are proposed as explicit routes rather than folded in here. Without an approved commission policy the totals cannot be computed honestly, hence `POLICY_TBD` instead of a guessed split.

---

#### `GET /admin/returns`

| Field | Value |
|---|---|
| Purpose | List return requests |
| Access | `admin`, `staff` (read) |
| Request | query `status?`, `companyId?`, `orderId?`, `createdFrom?`, `createdTo?`, `needsInspection?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<AdminReturnDto>` — `{ id, reference, status, orderId, orderNumber, company, customer: { displayName, emailMasked }, itemCount, requestedAmount?, approvedAmount?, createdAt, updatedAt, inspectionPending, evidenceCount }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset default 20; sort `createdAt`, `updatedAt`, `status` |
| Idempotency | safe GET |
| Transitions | none (approve/inspect actions have no registry route — proposed) |
| Entities touched | `ReturnRequest`, `ReturnItem`, `Refund`, `Order`, `FileAsset` |
| INV / RACE | INV-60, INV-61; audit on read |

Notes: the list is read-only in the registry, which means the whole return **decision** workflow (approve, reject, inspect, refund) is missing from the spec. That is a real gap, not a documentation choice — see `02-proposed-additions.md`.

---

#### `GET /admin/reports`

| Field | Value |
|---|---|
| Purpose | View reports |
| Access | `admin`; `superadmin` for financial reports that reconcile with settlements |
| Request | query `type` (required: `Sales`\|`Orders`\|`Products`\|`Companies`\|`Customers`\|`Returns`\|`Payments`\|`Settlements`\|`Inventory`\|`Support`), `from`, `to`, `groupBy?` (`day`\|`week`\|`month`\|`company`\|`category`\|`governorate`), `format?` (`Json`\|`Csv`), `companyId?`, `categoryId?` |
| Response | `200 ReportDto` (Json) — `{ type, range, groupBy, columns: [{ key, labelAr, labelEn, type }], rows: [], totals: {}, generatedAt, truncated }`; `format=Csv` returns `text/csv` with `Content-Disposition` |
| Status codes | `200`, `400`, `403`, `413` |
| Error codes | `VALIDATION_ERROR` (unknown type, range > 366 days), `PAYLOAD_TOO_LARGE` (row cap), `FORBIDDEN` (financial report by non-superadmin) |
| Page / sort / filter | **not paginated** by design: reports are bounded by range and `groupBy`, capped at 10 000 rows (`truncated: true`); a larger export is a proposed async job |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | depends on `type`; read-only aggregates over `Order`, `VendorOrder`, `Payment`, `Settlement`, `Refund`, `Company`, `Product`, `Inventory`, `SupportTicket` |
| INV / RACE | INV-45 (no mutation); **money columns are `TBD(OD-02)`** when they depend on commission policy |

Notes: a synchronous report route that streams 10 000 rows is a performance trap; the cap and `truncated` flag are contractual so the frontend can offer an export job instead of hanging. `Sales`/`Settlements` totals must reconcile with the settlement formulas (INV-46) or the report is wrong — Phase 5 must test that equality, not just the route.

---

#### `GET /admin/audit-logs`

| Field | Value |
|---|---|
| Purpose | View authorized audit history |
| Access | `admin` (own-scope actions); `superadmin` (all, including money and role changes) |
| Request | query `actorId?`, `action?` (repeatable), `entityType?`, `entityId?`, `from`, `to`, `severity?`, `cursor`, `limit` |
| Response | `200 CursorPage<AuditLogDto>` — `{ id, occurredAt, actor: { id, displayName, roles }, action, entityType, entityId, before?: {}, after?: {}, reason?, ipHash?, correlationId }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `VALIDATION_ERROR` (range > 90 days without `entityId`), `INVALID_CURSOR`, `FORBIDDEN` |
| Page / sort / filter | **cursor** (append-only, high volume), newest-first, `limit` ≤ 100 |
| Idempotency | safe GET |
| Transitions | none — this table is **append-only** (INV-45); no route writes, edits or deletes it |
| Entities touched | `AuditLog` (read only) |
| INV / RACE | **INV-45**, OD-22; `before`/`after` are redacted projections, never full rows with secrets or card data |

Notes: `ipHash` is a salted hash, not the raw address; `correlationId` links every row of one request so an incident can be reconstructed. Audit **retention** is `TBD(OD-22)` — the route enforces a 90-day unbounded query limit to keep scans bounded while retention is undecided. There is no purge route by design: retention is a job, not an admin action.

---

## Company routes — implemented notes (S2)

Shipped 2026-12-08 in slice S2. Divergences and the enforced permission split:

| Point | Implementation | Why |
|---|---|---|
| `GET /admin/companies` permission | `admin.companies.review` | Staff does **not** hold it and gets `403`; Staff keeps exactly its S1 permission set (A-9). |
| Approve / reject permission | `admin.companies.review` | Only Admin and Super Admin hold the catalogue's admin capabilities. |
| `PATCH /admin/companies/:id/status` | `admin.companies.manage`; `Suspend` for Admin, `Reinstate`/`Archive` additionally require the `SuperAdmin` role | The contract splits the actions; an Admin calling `Reinstate` gets `403`. |
| `POST /admin/companies` with `skipApplication = true` | `400 VALIDATION_ERROR` | The contract forbids a privileged approval bypass; the flag is rejected rather than silently ignored. |
| `POST /admin/companies` | the body must carry an existing `ownerUserId`; the owner gets an `Owner` membership and the `Vendor` role in the same transaction | Members are created with the company; the owner then completes the application. PA-21 (invitations) is still deferred. |
| Reject body | `reasonCode`, `reasonAr` **and** `reasonEn` are required | Both languages are shown to the vendor; an empty string fails validation. |
