# Domain model — Management

Spec module: Management · Entities: **4** · Slice: **S1** (AuditLog, SystemSetting, Notification) and **S10** (ContentSection)
Owner: platform · Cross-refs: `01-domain-model.md` (common columns, audit), `open-decisions.md` (OD-22).

```mermaid
erDiagram
    UserAccount ||--o{ Notification : receives
    UserAccount ||--o{ AuditLog : actor
    ContentSection ||--o| FileAsset : media
```

## Notification (`notifications`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| UserAccountId | uuid | no | FK→UserAccount | — | |
| Type | varchar(40) | no | IX | — | `OrderUpdate`, `PaymentUpdate`, `QuotationOffer`, `Approval`, `Support`, `System` |
| Channel | varchar(20) | no | IX | `InApp` | `InApp`, `Email`, `Sms` |
| TitleAr / TitleEn | varchar(200) | no | — | — | |
| BodyAr / BodyEn | text | no | — | — | |
| Data | jsonb | no | — | `{}` | Deep-link payload; no secrets |
| Status | varchar(20) | no | IX | `Pending` | `Pending`, `Sent`, `Read`, `Failed` |
| SentAt | timestamptz | yes | — | null | |
| ReadAt | timestamptz | yes | — | null | |
| FailureReason | varchar(300) | yes | — | null | |
| CreatedAt | timestamptz | no | IX | now | |

Constraints: index `(user_account_id, status, created_at desc)`; no update of title/body after `Sent`.

Access: user reads/marks own; Admin may send system notifications; no user can read another user's notifications. Delivery is performed by the outbox worker (Phase 3), not by the request handler.

## ContentSection (`content_sections`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Key | varchar(80) | no | UQ | — | Stable CMS key, e.g. `home.hero` |
| TitleAr / TitleEn | varchar(200) | no | — | — | |
| BodyAr / BodyEn | text | yes | — | null | Rich text |
| MediaFileId | uuid | yes | FK→FileAsset | null | |
| Status | varchar(20) | no | IX | `Draft` | `Draft`, `Published`, `Archived` |
| PublishedAt | timestamptz | yes | — | null | |
| SortOrder | int | no | — | `0` | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(key)`; index `(status, sort_order)`; both languages required before `Published`.

Access: public reads published content; Admin/Super Admin writes. No hard delete; archive only.

## SystemSetting (`system_settings`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Key | varchar(100) | no | UQ | — | Namespaced, e.g. `orders.return_window_days` |
| ValueJson | jsonb | no | — | — | Non-secret configuration |
| ValueType | varchar(20) | no | — | `String` | `String`, `Number`, `Boolean`, `Json` |
| IsPublic | boolean | no | IX | `false` | Public read flag |
| Description | varchar(300) | yes | — | null | |
| UpdatedBy | uuid | yes | FK→UserAccount | null | |
| UpdatedAt | timestamptz | no | — | now | |
| CreatedAt | timestamptz | no | — | now | |

Constraints: unique `(key)`; index `(is_public)`.

Access: public reads `IsPublic` keys only; Admin/Super Admin writes; Super Admin for sensitive operational keys. **Secrets are never stored here** — connection strings, provider keys and passwords stay in environment/secret storage.

## AuditLog (`audit_logs`)

Append-only. No update, no delete, no application-facing write endpoint.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| ActorUserId | uuid | yes | FK→UserAccount | null | Null for system/anonymous |
| ActorRole | varchar(40) | yes | — | null | Role used at action time |
| Action | varchar(80) | no | IX | — | `auth.login`, `role.grant`, `company.approve`, `order.cancel`, `payment.refund` |
| EntityType | varchar(80) | no | IX | — | CLR/table name |
| EntityId | uuid | yes | — | null | |
| Before | jsonb | yes | — | null | Redacted snapshot |
| After | jsonb | yes | — | null | Redacted snapshot |
| IpHash | varchar(64) | yes | — | null | Hashed |
| UserAgent | varchar(512) | yes | — | null | Truncated |
| CorrelationId | varchar(64) | yes | IX | null | Request/trace id |
| CreatedAt | timestamptz | no | IX | now | |

Constraints: index `(entity_type, entity_id, created_at)`, `(actor_user_id, created_at)`, `(action, created_at)`.

Access: Admin reads scoped logs; Super Admin reads all and exports; no write through public API. Passwords, tokens, card data and raw IPs are never written to `Before`/`After`.

## Module access matrix

| Entity | Anonymous | Customer | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| Notification | — | R/W own | R/W own | R send | R send |
| ContentSection | R published | R published | R published | R/W | R/W |
| SystemSetting | R public keys | R public keys | R public keys | R/W | R/W |
| AuditLog | — | — | — | R scoped | R all |

Retention: notifications and audit logs are retained according to a future privacy policy (OD-04); deletion is a scheduled, audited purge, never a user-triggered hard delete.
