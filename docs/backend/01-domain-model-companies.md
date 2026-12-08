# Domain model — Companies

Spec module: Companies · Entities: **5** · Slice: **S2 Companies & vendor onboarding** · Owner: platform + company
Cross-refs: `01-domain-model-authentication.md` (membership), `01-domain-model-approvals.md` (approval decision), `01-status-machines.md` (company application).

```mermaid
erDiagram
    CompanyType ||--o{ Company : classifies
    Company ||--o{ CompanyMembership : has
    Company ||--o{ CompanyDocument : submits
    Company ||--o{ CompanyBadge : earns
    Company ||--o{ ServiceArea : covers
    Company ||--o{ SellerOffer : sells
    Company ||--o{ CompanyApprovalReview : reviewed_by
```

## Company (`companies`)

The vendor/business entity. One login identity may belong to several companies through `CompanyMembership`; only one membership role may act as vendor at a time per request. `Company` is **not** the business-buyer profile.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Slug | varchar(160) | no | UQ | — | URL-safe, immutable after approval |
| LegalNameAr / LegalNameEn | varchar(200) | no | — | — | Both required at submission |
| DisplayNameAr / DisplayNameEn | varchar(200) | no | — | — | Public storefront name |
| DescriptionAr / DescriptionEn | text | yes | — | null | Both required before approval |
| CompanyTypeId | uuid | no | FK→CompanyType | — | |
| LogoFileId | uuid | yes | FK→FileAsset | null | Private until approved |
| Email | varchar(320) | no | — | — | Contact, not login |
| Phone | varchar(32) | no | — | — | |
| Website | varchar(300) | yes | — | null | |
| TaxRegistrationNumber | varchar(50) | yes | UQ | null | Partial unique |
| CommercialRegisterNumber | varchar(50) | yes | UQ | null | Partial unique |
| YearFounded | smallint | yes | — | null | |
| Status | varchar(30) | no | IX | `Draft` | See status machine |
| IsVerified | boolean | no | IX | `false` | Set by approval, never by the vendor |
| ApprovedAt | timestamptz | yes | — | null | |
| RejectionReason | varchar(500) | yes | — | null | |
| RatingAverage | numeric(3,2) | no | — | `0.00` | 0–5, recalculated from published reviews |
| RatingCount | int | no | — | `0` | |
| ArchivedAt | timestamptz | yes | — | null | Archival only; no delete |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(slug)`, unique `(email)` optional (Phase 2), partial unique on both registration numbers; index `(status)`, `(company_type_id)`, `(is_verified)`.

Access: anonymous reads approved public fields; vendor staff read/write own draft/profile with membership role; Admin reads all and changes status; Super Admin for suspension/archival. Financial and document fields are admin/vendor-only.

## CompanyType (`company_types`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Code | varchar(40) | no | UQ | — | e.g. `Vendor`, `Installer`, `Distributor`, `ServiceProvider` |
| NameAr / NameEn | varchar(100) | no | — | — | |
| DescriptionAr / DescriptionEn | varchar(300) | yes | — | null | |
| IsActive | boolean | no | — | `true` | |
| SortOrder | int | no | — | `0` | |

Access: public read of active values; Admin writes. Seeded reference data, no delete.

## CompanyDocument (`company_documents`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| CompanyId | uuid | no | FK→Company | — | |
| FileAssetId | uuid | no | FK→FileAsset | — | Private storage only |
| DocumentType | varchar(40) | no | IX | — | `CommercialRegister`, `TaxCard`, `VendorAgreement`, `BankLetter`, `Other` |
| Status | varchar(20) | no | IX | `Pending` | `Pending`, `Approved`, `Rejected`, `Expired` |
| IssuedAt | date | yes | — | null | |
| ExpiresAt | date | yes | — | null | |
| ReviewedBy | uuid | yes | FK→UserAccount | null | |
| ReviewedAt | timestamptz | yes | — | null | |
| RejectionReason | varchar(500) | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: index `(company_id, document_type)`; one active `Pending` document per type enforced in the handler.

Access: vendor staff upload/read own; Admin reads and reviews; public never. Replacing a document archives the previous `FileAsset` reference, never deletes it.

## CompanyBadge (`company_badges`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| CompanyId | uuid | no | FK→Company | — | |
| BadgeType | varchar(40) | no | IX | — | `Verified`, `Premium`, `TopRated`, `FastShipper`, `AuthorizedInstaller` |
| AwardedAt | timestamptz | no | — | now | |
| ExpiresAt | timestamptz | yes | — | null | Null = no expiry |
| AwardedBy | uuid | yes | FK→UserAccount | null | System awards may be null |
| Reason | varchar(300) | yes | — | null | |

Constraints: unique `(company_id, badge_type, awarded_at)`; index `(company_id, expires_at)`.

Access: public read of active, non-expired badges; Admin/Super Admin award and revoke (revoke = expiry, never delete).

## ServiceArea (`service_areas`)

Resolves the spec ambiguity with an explicit `ServiceKind`.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| CompanyId | uuid | no | FK→Company | — | |
| ServiceKind | varchar(20) | no | IX | — | `Shipping`, `Installation`, `Both` |
| CountryCode | char(2) | no | — | `EG` | |
| Governorate | varchar(100) | no | IX | — | |
| City | varchar(100) | no | — | `''` | Empty string = whole governorate |
| District | varchar(100) | no | — | `''` | Empty string = whole city |
| IsActive | boolean | no | — | `true` | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(company_id, service_kind, governorate, city, district)`; index `(governorate, service_kind)`.

Access: public read of active coverage for approved companies; vendor writes own; Admin writes on behalf. Shipping coverage and installation coverage are separate rows so a company can offer one without the other.

## Module access matrix

| Entity | Anonymous | Customer | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| Company | R approved public | R | R/W own | R all, W status | R/W, archive |
| CompanyType | R active | R | R | R/W | R/W |
| CompanyDocument | — | — | R/W own | R all, W review | R/W |
| CompanyBadge | R active | R | R own | R/W | R/W |
| ServiceArea | R active | R | R/W own | R/W | R/W |

Vendor writes always resolve `CompanyId` from `CompanyMembership` for the authenticated user; a client-supplied company id is rejected.
