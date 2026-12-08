# Domain model — Consultation

Spec module: Consultation · Entities: **1** · Slice: **S8 Fulfilment & services** · Owner: platform
Cross-refs: `01-status-machines.md` (ConsultationRequest), `open-decisions.md` (OD-04/OD-36).

```mermaid
erDiagram
    CustomerProfile ||--o{ ConsultationRequest : books
    BusinessProfile ||--o{ ConsultationRequest : books
    UserAccount ||--o{ ConsultationRequest : assigned_consultant
```

## ConsultationRequest (`consultation_requests`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| RequestNumber | varchar(32) | no | UQ | — | |
| CustomerUserId | uuid | no | FK→UserAccount | — | |
| BusinessProfileId | uuid | yes | FK→BusinessProfile | null | B2B consultation |
| Topic | varchar(30) | no | IX | `General` | `General`, `ProductAdvice`, `Installation`, `Business` |
| Description | text | no | — | — | |
| PreferredDate | date | yes | — | null | |
| ScheduledAt | timestamptz | yes | — | null | |
| AssignedToUserId | uuid | yes | FK→UserAccount | null | Platform consultant |
| Status | varchar(20) | no | IX | `Requested` | See status machine |
| MeetingReference | varchar(300) | yes | — | null | Opaque meeting id, never a public link |
| CompletedAt | timestamptz | yes | — | null | |
| Notes | varchar(1000) | yes | — | null | Internal |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(request_number)`; index `(customer_user_id, created_at desc)`, `(assigned_to_user_id, status)`, `(status, scheduled_at)`.

Access: customer reads/creates own; assigned consultant reads/writes own; Admin reads all and assigns; Super Admin for cancellation. Payment for consultations is **not modelled** until the commercial policy (OD-04) is approved; no price field is invented here.

## Module access matrix

| Entity | Anonymous | Customer / Business | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| ConsultationRequest | — | R/W own | R own buyer requests | R/W assign | R/W |

Privacy: meeting references are opaque, access is restricted to the customer and the assigned consultant, and notes are internal-only.
