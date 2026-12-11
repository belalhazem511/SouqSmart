# Domain model — Support

Spec module: Support · Entities: **4** · Slice: **S9 After-sales & support** · Owner: customer + platform
Cross-refs: `01-status-machines.md` (SupportTicket), `01-domain-model-approvals.md` (name collision warning), `01-domain-model-catalog.md`.

```mermaid
erDiagram
    Product ||--o{ Review : rated
    OrderItem ||--o| Review : verified_by
    CustomerProfile ||--o{ Review : writes
    UserAccount ||--o{ SupportTicket : opens
    SupportTicket ||--o{ Conversation : has
    Conversation ||--o{ Message : contains
    UserAccount ||--o{ Message : sends
```

> Naming: `Review` is a **customer rating**. `CompanyReview` in Approvals is an **approval decision**; it is documented as `CompanyApprovalReview` to prevent confusion. `ProductReviewRequest` is a publication request, not a rating.

## Review (`reviews`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| ProductId | uuid | no | FK→Product | — | |
| ProductVariantId | uuid | yes | FK→ProductVariant | null | |
| OrderItemId | uuid | yes | UQ, FK→OrderItem | null | Verified-purchase link |
| CustomerUserId | uuid | no | FK→UserAccount | — | |
| Rating | smallint | no | IX | — | 1–5 |
| TitleAr / TitleEn | varchar(200) | yes | — | null | |
| BodyAr / BodyEn | text | yes | — | null | |
| Status | varchar(20) | no | IX | `Pending` | `Pending`, `Published`, `Hidden`, `Rejected` |
| VendorReplyAr / VendorReplyEn | text | yes | — | null | |
| VendorRepliedAt | timestamptz | yes | — | null | |
| PublishedAt | timestamptz | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(order_item_id)` where not null (one verified review per purchased item); index `(product_id, status, published_at desc)`, `(customer_user_id)`; check `rating between 1 and 5`.

Access: public reads `Published`; customer creates for own delivered item and can edit before moderation; vendor replies only to reviews on own products; Admin moderates/hides; Super Admin deletes only via archival/hide (no hard delete). Eligibility (delivered, not fully refunded) is validated in the handler.

## SupportTicket (`support_tickets`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| TicketNumber | varchar(32) | no | UQ | — | |
| CustomerUserId | uuid | no | FK→UserAccount | — | |
| CompanyId | uuid | yes | FK→Company | null | Vendor-related ticket |
| OrderId | uuid | yes | FK→Order | null | |
| Subject | varchar(200) | no | — | — | |
| Category | varchar(30) | no | IX | `General` | `General`, `Order`, `Payment`, `Product`, `Installation`, `Account`, `Other` |
| Priority | varchar(20) | no | IX | `Normal` | `Low`, `Normal`, `High`, `Urgent` |
| Status | varchar(20) | no | IX | `Open` | See status machine |
| AssignedToUserId | uuid | yes | FK→UserAccount | null | Staff |
| CreatedAt | timestamptz | no | IX | now | |
| ClosedAt | timestamptz | yes | — | null | |
| LastMessageAt | timestamptz | yes | IX | null | |

Constraints: unique `(ticket_number)`; index `(customer_user_id, created_at desc)`, `(status, priority)`, `(assigned_to_user_id, status)`.

Access: customer reads/creates own; vendor reads tickets linked to own company/orders; Admin reads all and assigns; Super Admin for closure/deletion (archive only).

## Conversation (`conversations`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| SupportTicketId | uuid | no | FK→SupportTicket | — | |
| Subject | varchar(200) | yes | — | null | Optional sub-thread |
| Status | varchar(20) | no | IX | `Open` | `Open`, `Closed` |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: index `(support_ticket_id)`.

Access: participants of the ticket; Admin. Internal conversations (`IsInternal` messages) are invisible to the customer and vendor.

## Message (`messages`)

Append-only.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| ConversationId | uuid | no | FK→Conversation | — | |
| SenderUserId | uuid | no | FK→UserAccount | — | |
| Body | text | no | — | — | |
| AttachmentFileId | uuid | yes | FK→FileAsset | null | Private |
| IsInternal | boolean | no | IX | `false` | Staff-only note |
| ReadAt | timestamptz | yes | — | null | |
| CreatedAt | timestamptz | no | IX | now | |

Constraints: index `(conversation_id, created_at)`; check body not empty.

Access: ticket participants; internal messages only Admin. Messages are never updated or deleted; moderation hides content through the parent review/ticket status.

## Module access matrix

| Entity | Anonymous | Customer | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| Review | R published | R/W own | R product reviews, W reply | R/W moderate | R/W |
| SupportTicket | — | R/W own | R linked only | R/W assign | R/W |
| Conversation | — | R own tickets | R linked | R all | R all |
| Message | — | R/W own visible | R/W linked visible | R/W, internal | R/W |

Abuse controls: a review requires a delivered, non-refunded order item; a vendor reply is one per review unless the review is edited; message attachment access uses signed URLs scoped to the ticket.
