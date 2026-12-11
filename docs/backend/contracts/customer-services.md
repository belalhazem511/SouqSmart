# Contract — Customer services (21 routes)

Owner modules: `01-domain-model-customers.md` (`Address`), `01-domain-model-shopping.md` (`WishlistItem`), `01-domain-model-after-sales.md`, `01-domain-model-support.md`, `01-domain-model-management.md` (`Notification`).

Entities: `Address`, `WishlistItem`, `Product`, `ReturnRequest`, `ReturnItem`, `OrderItem`, `Refund`, `Warranty`, `Review`, `SupportTicket`, `Conversation`, `Message`, `Notification`, `FileAsset`, `UserAccount`.

Four clusters: addresses (4), wishlist (3), after-sales (reviews/returns/warranties: 5), support & messaging & notifications (9).

Shared DTOs:

- `AddressDto` — `{ id, label?, recipientName, phone, governorate: { id, nameAr, nameEn }, city: { id, nameAr, nameEn }, district?, line1, building?, floor?, apartment?, postalCode?, isDefault, createdAt }`
- `ReturnSummaryDto` — `{ id, reference, status, orderId, itemCount, requestedAt, updatedAt, refundAmount?: MoneyDto, canCancel }`
- `TicketDto` — `{ id, reference, subject, category, status, priority, createdAt, lastMessageAt, unreadCount, assignedTo?: { displayName } }`
- `MessageDto` — `{ id, conversationId, body, attachments: DocumentRefDto[], isFromMe: bool, isInternal: false, sentAt, readAt? }` — `isInternal` is only ever `true` on staff/admin routes
- `NotificationDto` — `{ id, type, titleAr, titleEn, bodyAr, bodyEn, link?, isRead, createdAt, readAt? }`

---

## Addresses

#### `GET /account/addresses`

| Field | Value |
|---|---|
| Purpose | List saved addresses |
| Access | `customer` / `business` |
| Request | none (a person's address book is bounded; no pagination) |
| Response | `200 AddressDto[]`, default first |
| Status codes | `200`, `401` |
| Error codes | `UNAUTHORIZED` |
| Page / sort / filter | not paginated; sort `isDefault` desc, then `createdAt` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Address` |
| INV / RACE | INV-07 |

#### `POST /account/addresses`

| Field | Value |
|---|---|
| Purpose | Create address |
| Access | `customer` / `business` |
| Request | `CreateAddressRequest` — all `AddressDto` fields except `id`/`createdAt`; `setAsDefault?` |
| Response | `201 AddressDto` |
| Status codes | `201`, `400`, `409` |
| Error codes | `VALIDATION_ERROR` (phone format, unknown governorate/city), `AREA_NOT_COVERED` (address outside every service area — a warning-level `409` only when the caller passes `requireCoverage: true`) |
| Page / sort / filter | n/a |
| Idempotency | Not keyed; duplicates are allowed (people legitimately save near-identical addresses) |
| Transitions | `Address`: `— → Active`; if `setAsDefault`, previous default cleared in the same transaction |
| Entities touched | `Address`, `ServiceArea` (coverage read) |
| INV / RACE | INV-07; INV-38 (orders snapshot the address, so later edits cannot rewrite history) |

Notes: setting a default is a two-row update; the "only one default" rule is enforced by a partial unique index, not by a read-then-write (a user with two tabs can otherwise get two defaults).

#### `PATCH /account/addresses/:id`

| Field | Value |
|---|---|
| Purpose | Update address |
| Access | `customer` / `business` (own) |
| Request | any mutable field + `setAsDefault?` |
| Response | `200 AddressDto` + `ETag` |
| Status codes | `200`, `400`, `404`, `412`, `428` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND` (not owned → `404`), `CONCURRENCY_CONFLICT` |
| Page / sort / filter | n/a |
| Idempotency | idempotent |
| Transitions | none |
| Entities touched | `Address` |
| INV / RACE | INV-07, INV-38 |

#### `DELETE /account/addresses/:id`

| Field | Value |
|---|---|
| Purpose | Remove address |
| Access | `customer` / `business` (own) |
| Request | none |
| Response | `204 No Content` |
| Status codes | `204`, `404`, `409` |
| Error codes | `NOT_FOUND`, `CONFLICT` (address referenced by an open order/installation — historical records hold snapshots, so this is only refused while an **open** order is being fulfilled to it) |
| Page / sort / filter | n/a |
| Idempotency | Idempotent (`204` for an already-removed row) |
| Transitions | `Address`: `Active → Removed` (soft, `ArchivedAt`); never hard-deleted while referenced |
| Entities touched | `Address` |
| INV / RACE | INV-38 (history intact), OD-21 |

---

## Wishlist

#### `GET /wishlist`

| Field | Value |
|---|---|
| Purpose | View wishlist |
| Access | `customer` |
| Request | query `cursor?`, `limit?` (default 24, max 100) |
| Response | `200 CursorPage<WishlistItemDto>` — `{ id, productId, variantId?, productCard, priceWhenAdded?: MoneyDto, currentPrice?: MoneyDto, priceDropped: bool, inStock, addedAt }` |
| Status codes | `200`, `401` |
| Error codes | `INVALID_CURSOR`, `UNAUTHORIZED` |
| Page / sort / filter | cursor, `-addedAt` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `WishlistItem`, `Product`, `ProductVariant`, `SellerOffer`, `Inventory` |
| INV / RACE | INV-07, INV-08 |

Notes: `priceDropped` is computed against `priceWhenAdded` — that is the reason the field is stored, and it must be a snapshot at add time, not a live comparison against itself.

#### `POST /wishlist/items`

| Field | Value |
|---|---|
| Purpose | Add wishlist item |
| Access | `customer` |
| Request | `AddWishlistItemRequest` — `productId`, `variantId?` |
| Response | `201 WishlistItemDto` (`200` when it already existed) |
| Status codes | `201`, `200`, `400`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND` (product not published) |
| Page / sort / filter | n/a |
| Idempotency | Unique `(userId, productId, variantId)` — repeat returns the existing row with `200` |
| Transitions | `WishlistItem`: `— → Active` |
| Entities touched | `WishlistItem`, `Product`, `ProductVariant`, `SellerOffer` |
| INV / RACE | INV-07 |

#### `DELETE /wishlist/items/:id`

| Field | Value |
|---|---|
| Purpose | Remove wishlist item |
| Access | `customer` (own) |
| Request | none |
| Response | `204 No Content` |
| Status codes | `204`, `404` |
| Error codes | `NOT_FOUND` |
| Page / sort / filter | n/a |
| Idempotency | Idempotent |
| Transitions | `WishlistItem`: `Active → Removed` (hard delete is fine — a wishlist line is not a record) |
| Entities touched | `WishlistItem` |
| INV / RACE | INV-07 |

---

## After-sales

#### `POST /returns`

| Field | Value |
|---|---|
| Purpose | Request a return |
| Access | `customer` / `business` (own order) |
| Request | `CreateReturnRequest` — `orderId`, `items: [{ orderItemId, quantity, reason, note? }]`, `evidenceFileAssetIds?: uuid[]`, `preferredResolution: "Refund"\|"Exchange"\|"Repair"` (availability is **TBD(OD-34)**), `pickupAddressId?` |
| Response | `201 ReturnSummaryDto` + `items` with accepted quantities |
| Status codes | `201`, `400`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `RETURN_WINDOW_CLOSED`, `RETURN_QUANTITY_EXCEEDED`, `ILLEGAL_STATE_TRANSITION` (item not delivered), `POLICY_TBD` (exchange/repair not approved) |
| Page / sort / filter | n/a |
| Idempotency | Not keyed; quantity safety comes from the row lock (RACE-15), not from a key |
| Transitions | `ReturnRequest`: `— → Requested`; `ReturnItem`: `— → Requested` |
| Entities touched | `ReturnRequest`, `ReturnItem`, `OrderItem` (locked, quantity check), `Warranty` (eligibility read), `FileAsset`, `Notification`, `AuditLog` |
| INV / RACE | **INV-60, INV-61**; **RACE-15** (parallel returns) |

Notes: the return window length is `TBD(OD-04)` — configuration read from order snapshots/settings, and the route must return `RETURN_WINDOW_CLOSED` rather than invent 14 or 30 days. Refund amounts are **never** accepted from the client (INV-61); `refundAmount` in the response is computed from the order snapshot.

#### `GET /returns/:id`

| Field | Value |
|---|---|
| Purpose | View return status |
| Access | `customer` (own); `vendor` (own order's return); `admin` |
| Request | path `id` |
| Response | `200 ReturnDetailDto` — `{ summary, items: [{ orderItemId, name, quantity, reason, condition?, refundAmount? }], timeline: StatusEventDto[], refund?: RefundSummaryDto, evidence: DocumentRefDto[], allowedActions }` |
| Status codes | `200`, `401`, `403`, `404` |
| Error codes | `NOT_FOUND` |
| Page / sort / filter | timeline capped at 50 |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `ReturnRequest`, `ReturnItem`, `Refund`, `OrderItem`, `Shipment` (return leg) |
| INV / RACE | INV-07, INV-60, INV-02 |

#### `GET /warranties`

| Field | Value |
|---|---|
| Purpose | View applicable warranties |
| Access | `customer` / `business` (own) |
| Request | query `status?` (`Active`\|`Expired`\|`Claimed`), `productId?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<WarrantyDto>` — `{ id, orderId, orderItemId, productNameAr, productNameEn, serialNumber?, startsAt, endsAt, durationMonths, provider: "Vendor"\|"Manufacturer"\|"Platform" \| TBD, status, coverageSummaryAr?, coverageSummaryEn? }` |
| Status codes | `200`, `400`, `401` |
| Error codes | `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset, default `-endsAt`; sort `endsAt`, `startsAt` |
| Idempotency | safe GET |
| Transitions | none (warranty claim workflow is **not in the spec** — proposed in `02-proposed-additions.md`) |
| Entities touched | `Warranty`, `OrderItem`, `Product` |
| INV / RACE | INV-07; warranty **duration and coverage wording** are `TBD(OD-04)` — the route returns what the order snapshot recorded, never a computed guess |

#### `POST /reviews`

| Field | Value |
|---|---|
| Purpose | Create a verified review |
| Access | `customer` / `business` (delivered order item) |
| Request | `CreateReviewRequest` — `orderItemId`, `rating` (1–5), `title?`, `body?`, `mediaFileAssetIds?: uuid[]` (≤ 5), `reviewCompany?: bool` (adds a company rating for the same order) |
| Response | `201 ReviewDto` |
| Status codes | `201`, `400`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `REVIEW_NOT_ELIGIBLE` (not delivered, or fully refunded), `REVIEW_ALREADY_SUBMITTED` |
| Page / sort / filter | n/a |
| Idempotency | **Unique `(orderItemId)`** for the product review (INV-63) — a repeat is `409 REVIEW_ALREADY_SUBMITTED` |
| Transitions | `Review`: `— → Published` (no moderation queue in v1; abuse handling is proposed) |
| Entities touched | `Review`, `OrderItem`, `Product` (aggregate), `Company` (aggregate), `FileAsset`, `AuditLog` |
| INV / RACE | **INV-63**; rating aggregates are recomputed in the same transaction |

Notes: "verified" is enforced by eligibility, not by a flag the client sends. Media is optional and scanned. A review is **published immediately** — pre-moderation, profanity filtering and vendor dispute are not in the spec; proposals are listed separately.

#### `PATCH /reviews/:id`

| Field | Value |
|---|---|
| Purpose | Edit own review |
| Access | `customer` (own) |
| Request | `UpdateReviewRequest` — `rating?`, `title?`, `body?`, `mediaFileAssetIds?` |
| Response | `200 ReviewDto` + `ETag` |
| Status codes | `200`, `400`, `403`, `404`, `409`, `412` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `ILLEGAL_STATE_TRANSITION` (edit window elapsed — `TBD(OD-04)`), `CONCURRENCY_CONFLICT` |
| Page / sort / filter | n/a |
| Idempotency | idempotent |
| Transitions | none (content edit only) |
| Entities touched | `Review`, `Product`, `Company`, `AuditLog` |
| INV / RACE | INV-07, INV-63 |

Notes: whether an edited review keeps its original publish date or resets it is a policy choice — the contract keeps `createdAt` immutable and adds `updatedAt`; the UI decides, not the API.

---

## Support, conversations & notifications

#### `GET /support/tickets`

| Field | Value |
|---|---|
| Purpose | List tickets |
| Access | `customer` / `business` (own); `staff` / `admin` (all, audited) |
| Request | query `status?`, `category?`, `createdFrom?`, `createdTo?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<TicketDto>` |
| Status codes | `200`, `400`, `401` |
| Error codes | `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset, default `-lastMessageAt`; sort `lastMessageAt`, `createdAt`, `status` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `SupportTicket`, `Conversation` (unread count) |
| INV / RACE | INV-07 (customer), INV-64 (internal messages excluded) |

#### `POST /support/tickets`

| Field | Value |
|---|---|
| Purpose | Create support ticket |
| Access | `customer` / `business` |
| Request | `CreateTicketRequest` — `subject` (≤ 200), `category` (`Order`\|`Payment`\|`Return`\|`Account`\|`Technical`\|`Other`), `description`, `orderId?`, `attachments?: uuid[]`, `priority?: "Low"\|"Normal"\|"High"` (a request; staff may re-prioritise) |
| Response | `201 TicketDto` with a `conversationId` for the first message |
| Status codes | `201`, `400`, `401`, `429` |
| Error codes | `VALIDATION_ERROR`, `RATE_LIMITED` |
| Page / sort / filter | n/a |
| Idempotency | Not keyed; an identical open ticket within 5 minutes → `409 CONFLICT` with the existing id (anti-spam) |
| Transitions | `SupportTicket`: `— → Open`; `Conversation`: `— → Active`; first `Message`: `— → Sent` |
| Entities touched | `SupportTicket`, `Conversation`, `Message`, `FileAsset`, `Notification`, `AuditLog` |
| INV / RACE | INV-65 |

#### `GET /support/tickets/:id`

| Field | Value |
|---|---|
| Purpose | View ticket (with conversation) |
| Access | `customer` (own); `staff` / `admin` |
| Request | path `id`; query `messageCursor?`, `messageLimit?` |
| Response | `200 TicketDetailDto` — `{ ticket, messages: CursorPage<MessageDto>, allowedActions }` |
| Status codes | `200`, `401`, `403`, `404` |
| Error codes | `NOT_FOUND` |
| Page / sort / filter | messages cursor, newest-first with a reverse option |
| Idempotency | safe GET |
| Transitions | none — reading does not move `WaitingCustomer → InProgress` (a `GET` must not mutate); the reply route does that |
| Entities touched | `SupportTicket`, `Conversation`, `Message` |
| INV / RACE | INV-07, **INV-64** (internal messages invisible to customer/vendor) |

#### `GET /conversations`

| Field | Value |
|---|---|
| Purpose | List conversations |
| Access | `customer` / `business` / `vendor` / `staff` (participant only) |
| Request | query `type?` (`Support`\|`Order`\|`Quotation`\|`Vendor`), `unreadOnly?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<ConversationDto>` — `{ id, type, subject, participants: [{ displayName, role }], lastMessagePreview?, lastMessageAt, unreadCount, ticketId? }` |
| Status codes | `200`, `400`, `401` |
| Error codes | `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset, default `-lastMessageAt` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Conversation`, `Message`, `SupportTicket` |
| INV / RACE | INV-07, INV-64 |

#### `POST /conversations`

| Field | Value |
|---|---|
| Purpose | Start a conversation (e.g. with a vendor about an order) |
| Access | `customer` / `business`; `vendor` (reply-initiating, own orders only) |
| Request | `StartConversationRequest` — `type`, `subject?`, `orderId?` / `quotationRequestId?` (one context), `participantCompanyId?`, `firstMessage` |
| Response | `201 ConversationDto` |
| Status codes | `201`, `400`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND` (order/quotation not owned), `CONFLICT` (an open conversation already exists for this context → returns it with `200`) |
| Page / sort / filter | n/a |
| Idempotency | Unique open conversation per `(context, participant pair)`; repeat returns the existing one |
| Transitions | `Conversation`: `— → Active` |
| Entities touched | `Conversation`, `Message`, `Order`/`QuotationRequest` (ownership check), `Notification` |
| INV / RACE | INV-07, INV-64 |

Notes: a vendor can only be a participant through a real order/quotation context — there is no "message any vendor" route, because that would be an unmoderated cold-contact channel.

#### `GET /conversations/:id/messages`

| Field | Value |
|---|---|
| Purpose | Read messages |
| Access | participants only (own side); `staff` where assigned |
| Request | path `id`; query `cursor?`, `limit?`, `direction?` (`older`\|`newer`) |
| Response | `200 CursorPage<MessageDto>` |
| Status codes | `200`, `401`, `403`, `404` |
| Error codes | `NOT_FOUND`, `INVALID_CURSOR` |
| Page / sort / filter | cursor, newest-first default, `limit` ≤ 100 |
| Idempotency | safe GET |
| Transitions | none (reads do not mark read; that is the proposed read-receipt route) |
| Entities touched | `Message`, `Conversation` |
| INV / RACE | INV-07, **INV-64**, INV-65 |

Notes: reads are side-effect-free by design; unread counts are updated by `POST .../messages` and by the proposed `POST /conversations/:id/read`. Smuggling a write into a paginated `GET` breaks cursor stability.

#### `POST /conversations/:id/messages`

| Field | Value |
|---|---|
| Purpose | Send message |
| Access | participants (customer/vendor); `staff` where assigned |
| Request | `SendMessageRequest` — `body` (≤ 5000), `attachments?: uuid[]` (≤ 5), `isInternal?: bool` (**staff only** — ignored/rejected for others) |
| Response | `201 MessageDto` |
| Status codes | `201`, `400`, `403`, `404`, `409`, `429` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `MESSAGE_TICKET_CLOSED` (reopen first), `RATE_LIMITED` |
| Page / sort / filter | n/a |
| Idempotency | Not keyed; a duplicate body within 2 s is rejected as spam (`429`) rather than silently deduplicated |
| Transitions | `Conversation.LastMessageAt` updated; `SupportTicket`: `WaitingCustomer → InProgress` (customer reply) or `Open/Reopened → InProgress`; `InProgress → WaitingCustomer` (staff reply); status and timestamp updated **in the same transaction as the message** (INV-65) |
| Entities touched | `Message`, `Conversation`, `SupportTicket`, `FileAsset`, `Notification`, `AuditLog` |
| INV / RACE | **INV-64, INV-65** |

Notes: `isInternal` is a staff-only capability and is rejected (`403`) for customer/vendor rather than silently downgraded — a silent downgrade leaks internal notes into the public thread, which is exactly INV-64's failure mode.

#### `GET /notifications`

| Field | Value |
|---|---|
| Purpose | List notifications |
| Access | any authenticated |
| Request | query `unreadOnly?`, `type?`, `cursor?`, `limit?` |
| Response | `200 CursorPage<NotificationDto>` + `{ unreadCount }` |
| Status codes | `200`, `401` |
| Error codes | `INVALID_CURSOR`, `UNAUTHORIZED` |
| Page / sort / filter | cursor, `-createdAt`, `limit` ≤ 100 |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Notification` |
| INV / RACE | INV-07 |

#### `PATCH /notifications/:id/read`

| Field | Value |
|---|---|
| Purpose | Mark notification read |
| Access | any authenticated (own) |
| Request | `MarkReadRequest` — `read: bool` (default `true`, allows un-read) |
| Response | `200 NotificationDto` |
| Status codes | `200`, `401`, `404` |
| Error codes | `NOT_FOUND`, `NOTIFICATION_NOT_OWNED` |
| Page / sort / filter | n/a |
| Idempotency | Idempotent |
| Transitions | `Notification`: `Unread → Read` / `Read → Unread` |
| Entities touched | `Notification` |
| INV / RACE | INV-07 |

Notes: marking another user's notification returns `404` (INV-02); the existence of a notification id is not confirmed to a non-owner. Delivery of email/SMS behind these in-app rows is **OD-37** (Phase 3) and is not part of this contract.
