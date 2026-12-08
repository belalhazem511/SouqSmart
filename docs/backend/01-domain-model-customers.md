# Domain model — Customers

Spec module: Customers · Entities: **3** · Slice: **S1 Identity & platform** · Owner: customer
Cross-refs: `01-domain-model-authentication.md`, `01-domain-model-companies.md`.

```mermaid
erDiagram
    UserAccount ||--o| CustomerProfile : has
    CustomerProfile ||--o| BusinessProfile : may_have
    CustomerProfile ||--o{ Address : owns
    Company ||--o{ Address : may_own
```

## CustomerProfile (`customer_profiles`)

One per customer identity. A vendor user also has a customer profile when they switch to buyer mode; the spec allows the same identity to buy and sell.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| UserAccountId | uuid | no | UQ, FK→UserAccount | — | Exactly one profile per account |
| Type | varchar(20) | no | IX | `Individual` | `Individual`, `Business` |
| FirstName | varchar(100) | no | — | — | |
| LastName | varchar(100) | no | — | — | |
| DateOfBirth | date | yes | — | null | Guardian-consent policy is OD-04 |
| PreferredLanguage | varchar(2) | no | — | `ar` | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |
| CreatedBy / UpdatedBy | uuid | yes | FK→UserAccount | null | |

Constraints: unique `(user_account_id)`; index `(type)`.

Access: customer reads/updates own; Admin reads and may update for support with audit; never exposes another customer's profile.

## BusinessProfile (`business_profiles`)

B2B buyer profile. Separate from vendor `Company`; a vendor company can also hold a business-buyer profile under the same identity.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| CustomerProfileId | uuid | no | UQ, FK→CustomerProfile | — | One per business customer |
| LegalNameAr / LegalNameEn | varchar(200) | no | — | — | Both required at submission |
| TaxRegistrationNumber | varchar(50) | yes | UQ | null | Partial unique; validation rule in Phase 2 |
| CommercialRegisterNumber | varchar(50) | yes | UQ | null | Partial unique |
| ContactEmail | varchar(320) | no | — | — | |
| ContactPhone | varchar(32) | no | — | — | |
| VerificationStatus | varchar(20) | no | IX | `Unverified` | `Unverified`, `Pending`, `Verified`, `Rejected` |
| VerifiedAt | timestamptz | yes | — | null | |
| RejectionReason | varchar(500) | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(customer_profile_id)`; partial unique on tax and commercial numbers where not null.

Access: business buyer reads/updates own until `Verified` (identity fields locked after verification); Admin reads/verifies; documents are `FileAsset` rows (Phase 2 route gap).

## Address (`addresses`)

Shipping/billing address for a customer **or** a company pickup/return address. Exactly one owner must be set.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| CustomerProfileId | uuid | yes | FK→CustomerProfile | null | XOR with CompanyId |
| CompanyId | uuid | yes | FK→Company | null | XOR with CustomerProfileId |
| Label | varchar(50) | no | — | — | e.g. "Home", "Warehouse" |
| RecipientName | varchar(200) | no | — | — | |
| Phone | varchar(32) | no | — | — | |
| CountryCode | char(2) | no | — | `EG` | ISO 3166-1 alpha-2 |
| Governorate | varchar(100) | no | IX | — | |
| City | varchar(100) | no | — | — | |
| District | varchar(100) | yes | — | null | |
| StreetLine1 | varchar(300) | no | — | — | |
| StreetLine2 | varchar(300) | yes | — | null | |
| BuildingNumber | varchar(20) | yes | — | null | |
| Floor | varchar(20) | yes | — | null | |
| Apartment | varchar(20) | yes | — | null | |
| PostalCode | varchar(20) | yes | — | null | |
| Latitude | numeric(9,6) | yes | — | null | |
| Longitude | numeric(9,6) | yes | — | null | |
| IsDefaultShipping | boolean | no | — | `false` | At most one per owner (enforced in handler + partial unique) |
| IsDefaultBilling | boolean | no | — | `false` | |
| ArchivedAt | timestamptz | yes | — | null | Soft archive only |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: check `(customer_profile_id is null) <> (company_id is null)`; partial unique default shipping/billing per owner; index `(customer_profile_id)`, `(company_id)`, `(governorate)`.

Access: customer owns own addresses; vendor staff read/write company addresses; Admin reads for order support; archived addresses remain readable on historical orders through snapshots.

Snapshot rule: `Order` and `Shipment` store an address **snapshot** (jsonb) at placement; editing an address never changes history.

## Module access matrix

| Entity | Anonymous | Customer / Business | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| CustomerProfile | — | R/W own | R/W own buyer profile | R all, W support | R/W |
| BusinessProfile | — | R/W own until verified | R/W own buyer profile | R all, W verify | R/W |
| Address | — | R/W own | R/W company addresses | R support | R/W |

Anonymity: guest browsing is allowed; guest checkout is **not** (registration required before purchasing, per business baseline).
