# Phase 2 — API contract: global conventions

Status: **design** · Date: 2026-12-08 · Companion files: `contracts/*.md`, `02-admin-operation-matrix.md`, `02-proposed-additions.md`, `02-catalog-filtering.md`, `02-traceability.md`

Scope: transport-level rules that every route obeys. Per-route detail lives in `contracts/`. **No code, DTO class, controller, entity, EF configuration or migration is produced in Phase 2.**

Read with `docs/backend/01-domain-model.md` (conventions), `01-status-machines.md` (state names), `01-invariants-and-concurrency.md` (INV/RACE ids).

---

## 1. Base path, versioning, encoding

| Rule | Value |
|---|---|
| Base path | `/api/v1` — every route in `contracts/` is relative to it. Paths are **lowercase, kebab-case**, plural nouns, `:id` is an opaque `uuid` (OD-15). |
| Versioning | URL version only (OD-13). Inside `v1` only **additive** changes: new optional request fields, new response fields, new routes, new enum members that clients must tolerate. Removing/renaming a field, tightening validation or changing a status code is `v2`. |
| Deprecation | A deprecated route or field returns `Deprecation: true` and `Sunset: <HTTP-date>` headers and is listed in this file's §13; minimum window 90 days. |
| Request/response body | `application/json; charset=utf-8`, **camelCase** property names (`JsonSerializerDefaults.Web`). |
| Nulls | Optional properties are omitted rather than sent as `null` unless the field is explicitly nullable-and-cleared (PATCH uses `null` to clear). |
| Unknown request fields | Rejected with `400 VALIDATION_ERROR` (no silent ignore) so contract drift surfaces in CI. |
| Trailing slash | Not significant; redirect-free normalisation at the edge. |
| Health/meta | `GET /health`, `GET /health/ready` exist already in `apps/api`; they are **not** part of the 150-route registry and stay out of `contracts/`. |

## 2. Identity, transport neutrality, roles

**Auth transport is not decided in Phase 2 (OD-41).** Every contract says *authenticated identity + roles + company context* and never names a cookie, header or token. Phase 3 owns the transport comparison; the contract must not presuppose it. Consequences that hold for every option:

- The server resolves the caller's `UserAccountId`, roles and active buyer/vendor mode itself. **No request body or query parameter ever carries `userId`, `roleId` or `companyId` for authorization.**
- A caller may send `x-locale`/`Accept-Language`; nothing else about identity is client-asserted.
- Unauthenticated access to a route that requires a role returns `401 UNAUTHORIZED`. An authenticated caller lacking the role returns `403 FORBIDDEN`. A resource that exists but is not owned by the caller returns `404 NOT_FOUND` (no existence leak, INV-02).

### Roles

| Role token | Meaning | Typical routes |
|---|---|---|
| `anonymous` | No identity. | public catalog, companies, promotions, plans, property/room types |
| `customer` | Authenticated individual buyer. | cart, orders, addresses, wishlist, reviews, returns, tickets, quotations |
| `business` | Authenticated buyer with a `BusinessProfile` (B2B purchasing). | customer routes + business fields on profile/quotation |
| `vendor` | Authenticated member of an **approved** company; `vendor.owner` / `vendor.manager` / `vendor.staff` refine rights. | `/vendor/*`, own orders/settlements/transactions |
| `admin` | Platform staff. Requires `TwoFactorEnabled = true` for a privileged session (INV-05). | `/admin/*` read + most write |
| `staff` | Support/operations staff with a narrower scope than `admin` (tickets, conversations, reads). | `/admin/*` read-only subsets, support moderation |
| `superadmin` | Destructive/irreversible operations only. | approvals of settlements, force-cancel, archive, settings |

Role tokens are contract vocabulary, not claims transport. Naming an actor as `Vendor` in a transition table means "authenticated member of the owning company".

### Company context rule

- `/vendor/*` routes derive the company from the caller's **active `CompanyMembership`** in the same request, revalidated against current roles (INV-03, INV-06).
- Exactly one active membership per company per user; at most one active `Owner` (INV-04). A caller belonging to several companies selects the company through `/account/switch-role` semantics — the selected company is server-side state, never a request field.
- Suspended or archived companies fail every `/vendor/*` write with `403 COMPANY_NOT_ACTIVE`. Reads of own historical orders remain allowed.
- `admin` acting "on behalf of" a company uses `/admin/*` routes; an admin is never implicitly a vendor member.

## 3. Pagination, sorting, filtering

Two shapes, chosen per collection by size/stability (OD-20, CLOSED-DEFAULT — mixed by endpoint):

### 3.1 Offset (admin, stable lists, "my" lists)

Preserves the existing `PaginatedResponse` from `apps/api`:

```json
{ "pageIndex": 1, "pageSize": 20, "totalCount": 137, "totalPages": 7, "data": [] }
```

| Parameter | Rule |
|---|---|
| `pageIndex` | 1-based, default `1`, min `1`. |
| `pageSize` | default `20`, min `1`, max `100` (admin may use `200`). Out of range → `400 VALIDATION_ERROR`. |
| Out-of-range page | `200` with empty `data`, `totalCount` unchanged (never `404`). |

### 3.2 Cursor (catalog search, activity feeds, messages, audit)

```json
{ "data": [], "nextCursor": "eyJpZCI6Ii4uLiJ9", "hasMore": true }
```

| Parameter | Rule |
|---|---|
| `limit` | default `20`, max `48` for catalog, `100` for feeds. |
| `cursor` | Opaque, signed, encodes the last sort key; invalid/expired → `400 INVALID_CURSOR`. |
| Stability | Cursor order is `(sortKey, id)`; the cursor is only valid for the same filter+sort combination, otherwise `400 INVALID_CURSOR`. |

### 3.3 Sorting

`sort=<field>` ascending, `sort=-<field>` descending; multiple fields comma-separated (`sort=-createdAt,id`). Allowed fields are listed per route. An unsupported field → `400 INVALID_SORT`. Every sort ends with `id` as a tiebreaker so pagination is deterministic. Sort by money is only allowed on `numeric` columns, never on derived strings.

### 3.4 Filtering

- Simple equality/ranges as dotted query parameters: `status=Pending`, `createdFrom=2026-12-01`, `createdTo=2026-12-31`, `companyId`, `categoryId`.
- Repeated parameters mean **OR** within the same key (`status=Paid&status=Shipped`). Different keys mean **AND**.
- Dynamic catalog attribute filters and facets: `docs/backend/02-catalog-filtering.md` (OD-44 open).
- Unknown filter key → `400 INVALID_FILTER` (not silently ignored).
- Free-text `q` is capped at 120 characters, normalized before matching (OD-28, Phase 3).

## 4. Error envelope (preserved from `apps/api`)

`GlobalExceptionHandlingMiddleware` already owns error shaping. The contract **preserves it exactly** — no parallel envelope is introduced.

```json
{
  "statusCode": 409,
  "code": "OUT_OF_STOCK",
  "errorMessage": "الكمية المطلوبة غير متوفرة",
  "detail": null
}
```

Validation failures add one property:

```json
{
  "statusCode": 400,
  "code": "VALIDATION_ERROR",
  "errorMessage": "طلب غير صالح",
  "detail": null,
  "errors": [ { "field": "items[0].quantity", "errors": ["must be greater than 0"] } ]
}
```

| Field | Contract |
|---|---|
| `statusCode` | Mirrors the HTTP status. |
| `code` | Stable SCREAMING_SNAKE machine code (catalog §5). Clients branch on this, never on `errorMessage`. |
| `errorMessage` | Localized human text resolved from `ErrorMessages` using `x-locale`/`Accept-Language`; may change freely. |
| `detail` | Optional non-localized diagnostic (e.g. the current state on a conflict). Never contains secrets, tokens, PII or SQL. |
| `errors` | Only on `VALIDATION_ERROR`; `field` is the JSON path, `errors` the messages. |

Additions required in Phase 5 (recorded, not written now): new codes must be added to `ErrorCodes` + `ErrorMessages` (both locales) and mapped to an `AppException` subtype, so the middleware keeps a single exit path. Per-route error codes below must be drawn from §5.

Rules: no stack traces, exception types or provider payloads in `detail`; a `429` carries `Retry-After`; a `503` from the database health check keeps the existing health response shape.

## 5. Error-code catalog

Codes already implemented in `ErrorCodes` are marked *(existing)* and must not be renamed. New codes follow `RESOURCE_REASON` and are introduced by the slice that owns them.

### 5.1 Generic *(existing)*

| Code | HTTP | Meaning |
|---|---|---|
| `VALIDATION_ERROR` | 400 | FluentValidation failure; carries `errors`. |
| `BAD_REQUEST` | 400 | Malformed/unprocessable request that is not a field validation error. |
| `UNAUTHORIZED` | 401 | No or invalid identity. |
| `FORBIDDEN` | 403 | Authenticated but not allowed. |
| `NOT_FOUND` | 404 | Resource absent **or** not owned (INV-02). |
| `CONFLICT` | 409 | Generic state conflict; prefer a specific code. |
| `ROUTE_NOT_FOUND` | 404 | No route matched *(existing)*. |
| `SERVER_ERROR` | 500 | Unexpected failure; logged with a correlation id. |

### 5.2 Cross-cutting

| Code | HTTP | Meaning |
|---|---|---|
| `RATE_LIMITED` | 429 | Per-route limit exceeded; `Retry-After` present. |
| `IDEMPOTENCY_KEY_REUSED` | 409 | Same `Idempotency-Key` with a different request hash. |
| `IDEMPOTENCY_IN_PROGRESS` | 409 | Original request still running; retry after a short delay. |
| `CONCURRENCY_CONFLICT` | 412 | `If-Match` did not match the current version. |
| `PRECONDITION_REQUIRED` | 428 | Mutating route requires `If-Match` and none was sent. |
| `UNSUPPORTED_MEDIA_TYPE` | 415 | Body is not JSON (or not the expected upload content type). |
| `PAYLOAD_TOO_LARGE` | 413 | Body or upload exceeds the documented limit. |
| `INVALID_CURSOR` | 400 | Cursor malformed, expired or paired with different filters/sort. |
| `INVALID_SORT` | 400 | Unsupported `sort` field. |
| `INVALID_FILTER` | 400 | Unknown or malformed filter parameter. |
| `FEATURE_DISABLED` | 403 | Route exists but its capability flag is off (subscriptions, campaigns, paid consultation, multi-currency). |
| `POLICY_TBD` | 403 | The operation depends on an unapproved commercial/legal policy (OD-01…OD-06). Never a silent default. |

### 5.3 Identity, company and catalog

`EMAIL_ALREADY_REGISTERED`, `INVALID_CREDENTIALS`, `EMAIL_NOT_VERIFIED`, `ACCOUNT_SUSPENDED`, `CODE_INVALID_OR_EXPIRED`, `TWO_FACTOR_REQUIRED`, `TWO_FACTOR_INVALID`, `ROLE_SWITCH_NOT_PERMITTED`, `ACCOUNT_DEACTIVATION_BLOCKED` (open orders/obligations).
`COMPANY_NOT_ACTIVE`, `COMPANY_NOT_APPROVED`, `APPLICATION_ALREADY_SUBMITTED`, `DOCUMENT_REQUIRED`, `MEMBERSHIP_REQUIRED`, `OWNER_ALREADY_EXISTS`, `SELLING_PAUSED`.
`OFFER_NOT_ACTIVE`, `SKU_ALREADY_EXISTS`, `BARCODE_ALREADY_EXISTS`, `PRODUCT_NOT_PUBLISHED`, `REVIEW_REQUIRED`, `DUPLICATE_BRAND`, `DUPLICATE_CATEGORY`, `IMPORT_VALIDATION_FAILED`, `STOCK_CORRECTION_BELOW_RESERVED`.

### 5.4 Cart, order and money

`CART_EMPTY`, `CART_ITEM_UNAVAILABLE`, `MIN_QUANTITY_NOT_MET`, `MAX_QUANTITY_EXCEEDED`, `COUPON_INVALID`, `COUPON_EXPIRED`, `COUPON_EXHAUSTED`, `COUPON_NOT_STACKABLE`, `OUT_OF_STOCK`, `PRICE_CHANGED`, `SHIPPING_UNAVAILABLE`, `CANCEL_NOT_ALLOWED`, `ILLEGAL_STATE_TRANSITION`, `ORDER_ALREADY_PAID`, `PAYMENT_AMOUNT_MISMATCH`, `PAYMENT_ALREADY_CAPTURED`, `PAYMENT_METHOD_UNAVAILABLE`, `PAYMENT_PROVIDER_DECLINED`, `WEBHOOK_SIGNATURE_INVALID`, `WEBHOOK_EVENT_UNKNOWN`, `REFUND_EXCEEDS_CAPTURED`, `SETTLEMENT_ALREADY_PAID`, `INVOICE_VOIDED`.

### 5.5 Quotation, service, after-sales

`QUOTATION_NOT_DRAFT`, `QUOTATION_EXPIRED`, `OFFER_ALREADY_ACCEPTED`, `OFFER_NOT_LATEST`, `OFFER_VALIDITY_ELAPSED`, `NOT_ASSIGNED_TO_REQUEST`, `OFFER_ALREADY_DECIDED`, `PDF_NOT_AVAILABLE`.
`INSTALLATION_COMPLETION_EVIDENCE_REQUIRED`, `APPOINTMENT_SLOT_UNAVAILABLE`, `INSTALLATION_STATE_NOT_CANCELLABLE`, `PROVIDER_NOT_AVAILABLE`, `AREA_NOT_COVERED`.
`RETURN_WINDOW_CLOSED`, `RETURN_QUANTITY_EXCEEDED`, `RETURN_NOT_INSPECTED`, `REVIEW_NOT_ELIGIBLE`, `REVIEW_ALREADY_SUBMITTED`, `MESSAGE_TICKET_CLOSED`, `NOTIFICATION_NOT_OWNED`.

Codes are added only when a route in `contracts/` lists them; `02-traceability.md` §6 audits unused codes.

## 6. Validation

- Shape/length/format failures → `400 VALIDATION_ERROR` with one `errors[]` entry per field path; all failures in one response (FluentValidation collects, it does not fail fast).
- Business-rule failures are **not** validation errors: they are `409` (state) or `403` (policy) with a specific code, because they depend on server state the client cannot check.
- Bilingual fields: `nameAr` and `nameEn` are both required on create and on publish; a missing language returns `VALIDATION_ERROR` on that field, never a silent copy of the other (OD-17).
- Money inputs are decimals with at most 2 fraction digits; more precision → `VALIDATION_ERROR` (OD-16).
- Enums are accepted case-insensitively by name; an unknown member → `VALIDATION_ERROR`.
- Body size limit 1 MiB for JSON; uploads are out of band (§10).
- `PATCH` is a partial update: absent field = unchanged, explicit `null` = clear where the field is clearable. A `PATCH` with no recognised field → `VALIDATION_ERROR`.

## 7. Idempotency

Mechanism: `Idempotency-Key` header + `IdempotencyRecord` (OD-24 / OD-29, entity approved in Phase 1).

| Rule | Value |
|---|---|
| Header | `Idempotency-Key: <uuid>` — required on the routes marked *required* in `contracts/`; optional elsewhere. |
| Required on | `POST /checkout/confirm`, `POST /payments`, `POST /payments/:id/retry`, `POST /payments/:id/transfer-proof`, `POST /quotations/:id/accept-offer`, `POST /vendor/orders/:id/status` when it creates a shipment, `POST /admin/settlements`. |
| Scope | `scope` = `route template` + authenticated principal; two different users may use the same key without collision. |
| Request hash | SHA-256 over method + path + canonical JSON body. Same key + different hash → `409 IDEMPOTENCY_KEY_REUSED`. |
| Replay | A completed record replays the original status code and body (including `201` and the created id) and adds `Idempotent-Replay: true`. |
| In-flight | A concurrent duplicate while the original runs → `409 IDEMPOTENCY_IN_PROGRESS`; the client retries with the **same** key. |
| Retention | 24 h for checkout/payment, 7 days for webhooks; expired records are purged by the worker (OD-38). After expiry the key may create a new resource — clients must not reuse keys. |
| Failure records | A `4xx` caused by validation is **not** stored (the client may correct and retry with the same key). A `5xx` stores nothing so the retry re-executes. |
| Webhooks | Idempotency is by provider event id + unique `(provider, providerReference)`; the header is not used (INV-42, RACE-04). |

## 8. Concurrency

**Choice: `ETag`/`If-Match` on mutable resources, backed by the PostgreSQL `xmin` concurrency token, plus an explicit `version` field in responses.** Justification:

- `xmin` needs no extra column, is maintained by PostgreSQL itself and cannot drift from the row it protects.
- An HTTP validator is the only mechanism that also protects clients that are not going to re-read before writing (the admin panel), and it keeps the conflict visible at the transport layer instead of hiding it in a 500.
- A `version` integer in the body makes the same protection usable by clients that batch or replay offline; it is the `xmin` value projected, not a second counter.

| Rule | Value |
|---|---|
| Response header | `ETag: "<version>"` on every single-resource `GET` and on create/update responses. |
| Update/transition request | `If-Match: "<version>"` **required** on destructive/irreversible and money/stock-affecting mutations (order transitions, offers, settlements, product approval, inventory). Optional on plain profile/address edits, where last-write-wins is acceptable. |
| Missing header where required | `428 PRECONDITION_REQUIRED`. |
| Mismatch | `412 CONCURRENCY_CONFLICT` with `detail` naming the current version; the row is unchanged. |
| `409` vs `412` | `412` = the caller's copy is stale. `409` = the caller's copy was current but the **business rule** forbids the transition (e.g. `ILLEGAL_STATE_TRANSITION`, `OUT_OF_STOCK`). Clients must handle both distinctly. |
| Stock | Never an ETag-only protection: reservation is a conditional `UPDATE` (RACE-01) and cannot be made safe by a version check. |
| Idempotent retries | `If-Match` and `Idempotency-Key` are independent; a replayed idempotent request does not re-check `If-Match`. |

## 9. Caching and rate limits

| Class | Rule |
|---|---|
| Public catalog reads (`GET /products*`, `/categories*`, `/brands*`, `/search`, `/companies`, `/promotions`, `/subscription-plans`, `/property-types`, `/room-types`, `/shipping/areas`) | `Cache-Control: public, max-age=60, stale-while-revalidate=300`; `ETag` supported; `Vary: Accept-Language, x-locale`. |
| Authenticated reads | `Cache-Control: private, no-store` (personalized, must never be shared). |
| Mutations | `Cache-Control: no-store`. |
| Money and status reads | `no-store` even for public-ish company data: staleness is unacceptable for anything financial. |
| Rate limits (Phase 3 implements, OD-39) | `POST /auth/login`, `/auth/register`, `/auth/forgot-password`, `/auth/resend-code`, `/auth/verify-2fa`: per IP + per account, e.g. 5/min burst 10. Public writes (`POST /reviews`, `/returns`, `/support/tickets`, `/compatibility/check`, `/products/compare`, `POST /quotations`): per identity 30/min. Webhooks: 600/min per provider (never block a verified event — queue instead). Catalog reads: per IP 300/min. Authenticated reads: 600/min. Limits are configuration, never literals in handlers. |
| `429` | `Retry-After` in seconds; `code = RATE_LIMITED`. |

Caching is a hint, not a contract: the API never relies on a client cache for correctness, and every write returns the authoritative representation.

## 10. Files, uploads and PDFs

- Uploads never pass through a JSON body. `POST` a metadata declaration, receive a short-lived signed upload target, upload directly to object storage, then reference the resulting `FileAssetId` (OD-25, Phase 3). **Contract now, storage later.**
- `FileAsset` rules: owner, purpose (`ProductImage`, `CompanyDocument`, `TransferProof`, `ReturnEvidence`, `InstallationEvidence`, `OfferPdf`, `Invoice`), MIME allowlist per purpose, max size per purpose, virus-scan state; documents are never public.
- Downloads (`GET /quotation-offers/:id/pdf`, invoices, return evidence) are `302`-free: the API returns `200` with a short-lived signed URL in the body (`{ "url": "...", "expiresAt": "..." }`) or streams the bytes with `Content-Disposition: attachment`. **Decision: return the signed URL** so the client can retry without a second authorization round-trip; the URL TTL is ≤ 5 minutes.
- Every PDF route re-checks ownership on **every** call; the signed URL is never the authorization mechanism.
- Serve with `Cache-Control: private, no-store` and `X-Content-Type-Options: nosniff`.

## 11. Localization (AR/EN), money, dates

| Concern | Rule |
|---|---|
| Locale selection | `x-locale: ar|en` first, then `Accept-Language` quality order, then `en`. Unknown value → fall back, never `400`. |
| Localized content | Both `*Ar` and `*En` are returned in the same payload for catalog/content/company objects (clients pick); `errorMessage` is returned in the resolved locale only. |
| Numbers and money | JSON number with exactly the stored scale: `{ "amount": 1250.00, "currency": "EGP" }`. Amounts are `decimal(18,2)`; clients must use decimal arithmetic. Never formatted with separators, never a string, never a float. |
| Currency | `EGP` at launch (OD-08); the `currency` field exists on every money object so multi-currency is additive. |
| Dates | ISO 8601 UTC, `2026-12-08T21:15:00Z`; date-only fields `2026-12-08`. Clients localize to `Africa/Cairo`; the API never returns a local-time string. |
| Ranges | `createdFrom` inclusive, `createdTo` exclusive-end-of-day resolved in UTC. |
| Enums | Returned as the PascalCase name from `01-status-machines.md` (OD-42). Clients display localized labels themselves. |
| Text direction | Not an API concern; no bidi control characters in responses. |

## 12. Webhooks

`POST /webhooks/payments/:provider` is the only inbound webhook family.

| Rule | Value |
|---|---|
| Authentication | Provider signature over the raw body, verified before parsing (`WEBHOOK_SIGNATURE_INVALID`, `401`). A shared secret or provider public key lives in configuration (`<redacted>`), never in code or the repo. |
| Response | `200` (or `204`) means **processed or already processed**. Any `5xx` asks the provider to retry. Processing that must be deferred is queued and still acknowledged with `200`. |
| Idempotency | Unique `(provider, providerReference)` + `IdempotencyRecord` scope `webhook.<provider>` (RACE-04). A duplicate returns the stored result. |
| Unknown event types | `200` + `WEBHOOK_EVENT_UNKNOWN` logged (providers retry endlessly on `4xx`); never `400`. |
| Ordering | Events are treated as unordered; the handler re-reads current state and applies only legal transitions. A late capture for a cancelled group is **recorded for reconciliation, not applied** (RACE-05). |
| Amount checks | Captured amount must equal the amount due for its purpose (`PAYMENT_AMOUNT_MISMATCH`); a mismatch is not auto-applied. |
| Body | Read raw before model binding; size limit 256 KiB; no `Idempotency-Key` header expected. |
| Secrets in logs | Payload fields that look like card data are redacted before any log line (INV-43). |

## 13. Route-level rules that apply everywhere

- **Never delete** orders, payments, invoices, financial transactions, settlements, refunds, audit logs, messages, status history (INV-45, INV-48). "Delete" routes in the registry archive (`DELETE /vendor/offers/:id` → `ArchivedAt`), cancel, or remove a cart/wishlist/address row only.
- Every list route is scoped by ownership before filters are applied (INV-07); an admin list is the only cross-tenant read and is audited.
- Every state-changing route names its transition; an illegal one returns `409 ILLEGAL_STATE_TRANSITION` with the current state in `detail`.
- Every route that changes money, stock, approvals or roles writes an `AuditLog` row in the same transaction (OD-22).
- Deprecated routes: none at v1 launch (§1 is the policy).
- Feature-gated routes (`FEATURE_DISABLED`): subscriptions, advertising campaigns, paid consultations, multi-currency, SMS. They exist in the contract so the frontend can code against them; they return `403 FEATURE_DISABLED` until the owning policy (OD-01…OD-06) is approved.

## 14. Open policy markers

| Marker | Meaning |
|---|---|
| `TBD` | Field or value depends on an unapproved commercial/legal policy; the shape is fixed, the value is configuration or absent. |
| `FEATURE-GATED` | Route/field may return `403 FEATURE_DISABLED` until a flag is enabled. |
| `TBD(OD-0x)` | Names the decision that must close before the route can return a real answer. |

Nothing in this contract decides tax rates, commission percentages, return windows, warranty lengths, settlement schedules, privacy/retention periods or guardian-consent rules. They are configuration read at runtime and surfaced as `TBD` fields where relevant.
