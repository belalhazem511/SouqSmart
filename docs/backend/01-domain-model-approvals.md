# Domain model — Approvals

Spec module: Approvals · Entities: **3** · Slice: **S2** (company) and **S3** (product, brand)
Owner: platform · Cross-refs: `01-status-machines.md` (company application, product review, brand/category request), `01-domain-model-companies.md`, `01-domain-model-catalog.md`.

> Naming: the spec's `CompanyReview` is an **approval decision**, not a customer rating. Code name: `CompanyApprovalReview`, table `company_approval_reviews`. `ProductReviewRequest` is a publication request, not a product rating.

```mermaid
erDiagram
    Company ||--o{ CompanyApprovalReview : reviewed
    UserAccount ||--o{ CompanyApprovalReview : reviewer
    Product ||--o{ ProductReviewRequest : submitted
    Company ||--o{ BrandRequest : requests
    Company ||--o{ CategoryRequest : requests
    BrandRequest ||--o| Brand : creates
    CategoryRequest ||--o| Category : creates
```

## CompanyApprovalReview (`company_approval_reviews`) — spec name `CompanyReview`

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| CompanyId | uuid | no | FK→Company | — | |
| ReviewerUserId | uuid | no | FK→UserAccount | — | |
| Decision | varchar(20) | no | IX | — | `Approved`, `Rejected`, `ChangesRequested` |
| ReasonAr / ReasonEn | varchar(500) | yes | — | null | Required for reject/changes |
| Notes | text | yes | — | null | Internal |
| Snapshot | jsonb | no | — | `{}` | Company fields at decision time |
| ReviewedAt | timestamptz | no | IX | now | |
| CreatedAt | timestamptz | no | — | now | |

Constraints: index `(company_id, reviewed_at desc)`, `(decision)`.

Access: vendor reads own decisions (reason only, not internal notes); Admin creates decisions; Super Admin for reversal. Decisions are append-only; a reversal is a new review row.

## ProductReviewRequest (`product_review_requests`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| ProductId | uuid | no | FK→Product | — | |
| SubmittedByUserId | uuid | no | FK→UserAccount | — | |
| CompanyId | uuid | yes | FK→Company | null | Null for platform submissions |
| Status | varchar(20) | no | IX | `Pending` | `Pending`, `ChangesRequested`, `Approved`, `Rejected`, `Withdrawn` |
| Revision | int | no | — | `1` | Increments on resubmission |
| ReviewNotes | text | yes | — | null | Staff feedback |
| Snapshot | jsonb | no | — | `{}` | Submitted payload |
| ReviewedBy | uuid | yes | FK→UserAccount | null | |
| ReviewedAt | timestamptz | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(product_id, revision)`; index `(status, created_at)`, `(company_id, status)`.

Access: vendor reads/writes own pending request and resubmits; Admin reviews; customer never. A product cannot publish without an `Approved` request when it is new or changes shared fields.

## BrandRequest (`brand_requests`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| RequestedByCompanyId | uuid | no | FK→Company | — | |
| NameAr / NameEn | varchar(150) | no | — | — | |
| LogoFileId | uuid | yes | FK→FileAsset | null | |
| Website | varchar(300) | yes | — | null | |
| Status | varchar(20) | no | IX | `Pending` | `Pending`, `Approved`, `Rejected`, `Withdrawn` |
| ReviewedBy | uuid | yes | FK→UserAccount | null | |
| ReviewedAt | timestamptz | yes | — | null | |
| Reason | varchar(500) | yes | — | null | |
| CreatedBrandId | uuid | yes | UQ, FK→Brand | null | Set on approval |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: index `(status, created_at)`, `(requested_by_company_id)`; partial unique `(created_brand_id)`.

Access: vendor creates/reads own; Admin approves/rejects; public never. Approval creates a `Brand`; rejection keeps the request for audit.

## Module access matrix

| Entity | Anonymous | Customer | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| CompanyApprovalReview | — | — | R own, reason only | R/W decide | R/W reverse |
| ProductReviewRequest | — | — | R/W own submission | R/W decide | R/W |
| BrandRequest | — | — | R/W own | R/W decide | R/W |

Approval rule: a decision is always a new row or a status transition with `ReviewedBy`, `ReviewedAt` and a reason; no approval state is set by a vendor request.
