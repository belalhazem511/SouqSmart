# Domain model — Installation

Spec module: Installation · Entities: **3** · Slice: **S8 Fulfilment & services** · Owner: platform + company + provider
Cross-refs: `01-domain-model-shipping.md`, `01-status-machines.md` (InstallationRequest), `open-decisions.md` (OD-05/OD-36).

```mermaid
erDiagram
    Order ||--o{ InstallationRequest : requests
    VendorOrder ||--o{ InstallationRequest : fulfils
    CustomerProfile ||--o{ InstallationRequest : asks
    ServiceProvider ||--o{ InstallationRequest : assigned
    ServiceProvider ||--o{ InstallationAppointment : performs
    InstallationRequest ||--o{ InstallationAppointment : schedules
```

## ServiceProvider (`service_providers`)

Platform staff, a vendor company, or an independent technician. Company providers may reuse `ServiceArea`; independent providers store coverage as a JSON array.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| NameAr / NameEn | varchar(200) | no | — | — | |
| Type | varchar(20) | no | IX | — | `Platform`, `Company`, `Independent` |
| CompanyId | uuid | yes | FK→Company | null | Required when `Type = Company` |
| ContactEmail | varchar(320) | no | — | — | |
| ContactPhone | varchar(32) | no | — | — | |
| CoverageGovernorates | jsonb | no | — | `[]` | Array of governorate names; used for independent providers |
| IsVerified | boolean | no | IX | `false` | |
| Status | varchar(20) | no | IX | `Pending` | `Pending`, `Approved`, `Suspended`, `Archived` |
| RatingAverage | numeric(3,2) | no | — | `0.00` | |
| RatingCount | int | no | — | `0` | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: index `(type, status)`, `(company_id)`; check `type <> 'Company' or company_id is not null`; check JSON array shape in handler.

Access: customer reads approved providers when choosing; vendor staff manage their company provider; Admin approves/suspends; independent providers read/update own profile (Phase 2 provider routes).

## InstallationRequest (`installation_requests`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| RequestNumber | varchar(32) | no | UQ | — | |
| OrderId | uuid | yes | FK→Order | null | Null for standalone requests |
| VendorOrderId | uuid | yes | FK→VendorOrder | null | |
| CustomerUserId | uuid | no | FK→UserAccount | — | |
| ServiceProviderId | uuid | yes | FK→ServiceProvider | null | Assigned later |
| AddressSnapshot | jsonb | no | — | — | Immutable |
| Status | varchar(20) | no | IX | `Requested` | See status machine |
| RequestedDate | date | yes | — | null | Customer preference |
| ScheduledAt | timestamptz | yes | — | null | Earliest appointment |
| CompletedAt | timestamptz | yes | — | null | |
| Price | numeric(18,2) | yes | — | null | Policy open (OD-05); null until priced |
| Currency | char(3) | yes | — | null | |
| Notes | varchar(1000) | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(request_number)`; index `(customer_user_id, created_at desc)`, `(service_provider_id, status)`, `(order_id)`.

Access: customer reads/creates own; assigned provider reads/updates own appointment subset; vendor reads requests for own vendor orders; Admin assigns/updates; Super Admin for cancellation. Installation fee/payment is gated until policy is approved.

## InstallationAppointment (`installation_appointments`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| InstallationRequestId | uuid | no | FK→InstallationRequest | — | |
| ServiceProviderId | uuid | no | FK→ServiceProvider | — | |
| ScheduledStart | timestamptz | no | IX | — | |
| ScheduledEnd | timestamptz | no | — | — | |
| Status | varchar(20) | no | IX | `Scheduled` | `Scheduled`, `Confirmed`, `InProgress`, `Completed`, `NoShow`, `Cancelled` |
| TechnicianName | varchar(200) | yes | — | null | |
| CompletionNotes | varchar(1000) | yes | — | null | |
| EvidenceFileId | uuid | yes | FK→FileAsset | null | Private completion evidence |
| RescheduledFromId | uuid | yes | FK→InstallationAppointment | null | Chain of reschedules |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: index `(installation_request_id)`, `(service_provider_id, scheduled_start)`; check `scheduled_end > scheduled_start`.

Access: assigned provider writes status/appointment; customer reads and may reschedule before start; Admin reads all and reassigns. Completion requires evidence before the request can be marked `Completed`.

## Module access matrix

| Entity | Anonymous | Customer | Vendor | Service provider | Admin | Super Admin |
|---|---|---|---|---|---|---|
| ServiceProvider | — | R approved | R/W own company provider | R/W own | R/W approve | R/W |
| InstallationRequest | — | R/W own | R own vendor orders | R assigned | R/W assign | R/W |
| InstallationAppointment | — | R own, reschedule | R own vendor orders | R/W assigned | R/W | R/W |

No provider may see another provider's appointments or the customer's full order history.
