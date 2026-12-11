# Phase 0 — Open decision register

Status: **PARTIALLY CLOSED** · Created 2026-12-08 · Updated 2026-12-08 after Phase 1 · Companions: `docs/backend/00-discovery.md`, `docs/backend/01-domain-model.md`
Scope: planning only. Nothing in this file authorises code, migrations or routes.

## How to use this register

1. Every decision has an **ID**, **options**, a **recommended default**, the **impact if the default is wrong**, and a **gate** (the phase or event before which an answer is required).
2. A decision is only "closed" when the answer is written in this file (or a linked ADR) with a date and the person who decided. Silence is not an answer.
3. If a gate is reached and no answer exists, the phase owner applies the recommended default, records it in the phase handoff, and keeps the item open for revision. Defaults are **reversible implementation choices**, never commercial or legal policy.
4. Undecided business policy must be expressed as configuration, a strategy interface or a feature gate — never as a hardcoded constant (see `docs/requirements/open-decisions.md`).
5. The spec's original items `D-01…D-11` are folded in below and cross-referenced so nothing is lost.

**Current state (2026-12-08, after Phase 3):** OD-15, OD-16, OD-17, OD-18 (entity model), OD-19, OD-21, OD-26, OD-29, OD-31, OD-42 and OD-43 are **closed**; OD-09…OD-14, OD-20, OD-32 and OD-33 are **CLOSED-DEFAULT**; **OD-23, OD-24, OD-25, OD-27, OD-28, OD-34…OD-41 are CLOSED in Phase 3** by ADR-04…ADR-13 (`docs/backend/architecture/03-architecture-decisions.md`). Still **open**: OD-01…OD-08 (commercial/legal policy, launch sequencing), OD-22 (audit retention/redaction), OD-30 (compatibility model detail), OD-44 (jsonb variant attributes, Phase 5 catalog slice). The tables below keep their original wording; a closed row's gate reads `CLOSED`.

## Decisions required before Phase 1 (domain model) can be finalised

All eight are closed. This table is kept for history.

| ID | Why it blocks the schema |
|---|---|
| OD-15 | Primary-key type appears on all 74 entities and every FK. |
| OD-16 | Money columns, rounding and snapshots appear on offers, orders, payments, refunds, settlements. |
| OD-17 | Bilingual fields change every catalog/content table and the search strategy. |
| OD-18 | `UserAccount`, `Session`, `VerificationToken` shape depends on the auth scheme. |
| OD-19 | `Company`, `CustomerProfile`, `BusinessProfile`, `UserAccount` relationships depend on membership. |
| OD-26 | Status enums are columns; they cannot be retrofitted cheaply. |
| OD-29 | Proposed entities (`StockAlert`, `CategoryRequest`, `ProductImportJob`, `IdempotencyRecord`, `FileAsset`) change the model. |
| OD-31 | Snapshot columns must exist on the first order-related migration. |

Everything else can be defaulted and revised later without a destructive migration.

---

## A. Business and commercial policy (OD-01…OD-08)

| ID | Decision | Options | Recommended default | Impact if wrong | Gate |
|---|---|---|---|---|---|
| OD-01 | Subscription plans: plan catalogue, price, billing period, trial, entitlements (listing limits, badges, commission discount). Cross-ref `D-01`. | (a) No subscriptions at launch; (b) flat single plan; (c) tiered plans; (d) usage-based. | (c) tiered plans stored in `SubscriptionPlan` with entitlements in a typed table; feature-gated off at launch until pricing is approved. | Schema for entitlements and billing; invoicing; vendor onboarding copy. | Before subscription activation |
| OD-02 | Commission model: rate source (category, vendor, product), fixed fees, who funds discounts, settlement schedule, accounting treatment. Cross-ref `D-02`. | (a) Global percentage; (b) per-category; (c) per-vendor override; (d) hybrid with `CommissionRule` precedence. | (d) `CommissionRule` with explicit precedence and effective dates; snapshotted on `OrderItem`; no rates hardcoded. | Wrong money split on every order; retroactive reconciliation. | Before commercial activation |
| OD-03 | Payments: providers, collection model (platform vs vendor), split payments, COD, bank-transfer reconciliation, refunds. Cross-ref `D-03`. | (a) Platform collects all; (b) vendor direct; (c) hybrid; providers: card, wallet, COD, transfer. | Platform-collect with a provider adapter interface; one sandbox adapter first; COD modelled as a payment method with its own state; no provider assumptions beyond a verified contract. | Checkout, settlement, refund architecture; provider lock-in. | Before payment implementation for each method |
| OD-04 | Tax, invoicing, consumer returns, warranty, privacy, account deletion, guardian consent. Cross-ref `D-04`. | Varies by Egyptian law and provider; needs legal/accounting input. | Model tax as a configurable rate + snapshot fields, invoice as generated document, returns/warranty as state machines; leave valuation and legal wording empty until approved. | Compliance and financial reporting. | Before affected workflows go live |
| OD-05 | Shipping partners, coverage, installation responsibility, service-provider qualification. Cross-ref `D-05`. | (a) Platform-fulfilled; (b) vendor-fulfilled; (c) third-party providers; (d) mixed. | (d) mixed, with `Shipment` and `ServiceProvider` records carrying fulfilment mode and coverage; responsibility terms left blank. | Fulfilment workflow and cost allocation. | Before live fulfilment |
| OD-06 | Compatibility evidence: verified identifiers, firmware/installation constraints, who signs off. Cross-ref `D-06`. | (a) Free-text notes; (b) structured evidence per rule; (c) external database integration. | (b) structured `CompatibilityRule` + `ProductCompatibility` with source, evidence reference, reviewer and timestamp; default result `Unknown`. | False compatibility claims; liability. | Before publishing compatibility claims |
| OD-07 | Launch sequencing and scope gating: which of the 20 modules ship in MVP. Cross-ref `D-10`. | (a) Everything at once; (b) vertical slices; (c) commerce-first then quotations. | (b) vertical slices in the roadmap order produced in Phase 4 planning; subscriptions, campaigns and consultation behind flags. | Delivery risk and rework. | Before implementation planning |
| OD-08 | Currency scope: EGP only at launch, or multi-currency from day one. | (a) EGP only; (b) EGP + display currencies; (c) full multi-currency. | (a) EGP only, but every money row stores a currency code and an FX snapshot field stays reserved. | Retrofitting currency into money tables is costly. | Phase 1 |

## B. Scope, contracts and governance (OD-09…OD-14)

| ID | Decision | Options | Recommended default | Impact if wrong | Gate |
|---|---|---|---|---|---|
| OD-09 | When are requirements, cardinalities, DTOs, route permissions and admin actions considered final? Cross-ref `D-07`. | (a) Finalise all 150 routes up front; (b) finalise per vertical slice; (c) publish a draft contract and iterate. | (b) per slice, with the Phase 2 contract as the reviewed baseline. | Analysis paralysis or contract drift. | **CLOSED-DEFAULT** (2026-12-08) |
| OD-10 | Process for resolving endpoint gaps and new routes. Cross-ref `D-11`. | (a) Implement only the 150; (b) add routes as needed with review; (c) freeze the registry. | (b) additions go through this register (OD-29) and a documented change plan. | Frontends blocked by missing workflows. | **CLOSED-DEFAULT** (2026-12-08) |
| OD-11 | Operation matrix for the 13 admin resource groups (list/detail/create/update/archive, permissions, uniqueness, audit). | (a) Blanket CRUD; (b) explicit per-resource matrix. | (b) explicit matrix in Phase 2; destructive operations require Super Admin and audit. | Accidental data loss; privilege gaps. | **CLOSED-DEFAULT** (2026-12-08) |
| OD-12 | Mapping the 57 reference views to the 150 routes. | (a) 1:1 mapping; (b) many-to-many with documented view→route table. | (b) a view→route table in Phase 2; some views consume several routes. | Frontend integration surprises. | **CLOSED-DEFAULT** (2026-12-08) |
| OD-13 | API versioning and deprecation policy for `/api/v1`. | (a) URL version only; (b) URL + media type; (c) no policy. | (a) URL version, additive changes only inside v1, deprecation headers and a documented window. | Breaking the three frontends. | **CLOSED-DEFAULT** (2026-12-08) |
| OD-14 | Canonical contract source: hand-written `packages/types` vs OpenAPI-generated client types. | (a) Hand-written types; (b) generate from OpenAPI; (c) both with a check. | (b) OpenAPI as the source, generated client types, CI drift check; no frontend edits in backend phases. | Contract drift between API and frontends. | **CLOSED-DEFAULT** (2026-12-08) |

## C. Core data modelling (OD-15…OD-26)

| ID | Decision | Options | Recommended default | Impact if wrong | Gate |
|---|---|---|---|---|---|
| OD-15 | Primary-key type for all entities. | (a) `bigint` identity; (b) `Guid` v4; (c) `Guid` v7; (d) natural keys. | (c) `Guid` v7 (`Guid.CreateVersion7()`), opaque in URLs, index-friendly ordering, generated in the app. | Every table and FK; URL shape; merge/import behaviour. | **CLOSED** — log |
| OD-16 | Money storage and rounding. | (a) `numeric(18,2)`; (b) integer minor units; (c) `numeric(12,4)` with display rounding. | (a) `decimal`/`numeric(18,2)`, EGP, round half-away-from-zero at line level, totals summed from rounded lines, currency code stored. | Off-by-one cent errors, reconciliation failures. | **CLOSED** — log |
| OD-17 | Bilingual (AR/EN) content modelling. | (a) paired `*Ar`/`*En` columns; (b) translation table; (c) JSONB document. | (a) paired columns for searchable/sortable fields (`NameAr`, `NameEn`, `DescriptionAr`, `DescriptionEn`) behind a value object; JSONB only for long rich content (`ContentSection`). Both languages required before publish. | Every catalog/content table; search; validation. | **CLOSED** — log |
| OD-18 | Authentication, session and 2FA scheme. | (a) ASP.NET Core Identity + cookie sessions; (b) custom JWT + refresh tokens; (c) Supabase Auth. | (a) Identity with EF stores, httpOnly secure cookie, server-side `Session` row for revocation, TOTP for admin 2FA, Google external login; no card/secret data stored. | All auth routes, `Session`, `VerificationToken`, CSRF/CORS. | **CLOSED for the entity model** — transport is OD-41 |
| OD-19 | Company membership and the "one vendor account per company" rule. | (a) One login per company; (b) membership table with Owner/Manager roles; (c) shared credentials. | (b) `CompanyMembership` linking users to a company with roles; vendor routes resolve company from membership, never from client input. | Ownership model, invites, audit, isolation. | **CLOSED** — log |
| OD-20 | Pagination strategy per collection. | (a) Offset everywhere; (b) cursor for large/search collections; (c) mixed by endpoint. | (c) offset (`PaginatedResponse`) for admin/stable lists, cursor for catalog search and activity feeds. | Performance and contract shape. | **CLOSED-DEFAULT** (2026-12-08) |
| OD-21 | Soft delete vs archival vs hard delete. | (a) `IsDeleted` flag; (b) status + `ArchivedAt`; (c) hard delete with cascades. | (b) status and `ArchivedAt` on catalog; **no delete** on orders, payments, invoices; global query filters exclude archived by default. | History loss, FK breakage. | **CLOSED** — log |
| OD-22 | Audit trail scope and fields. | (a) Logs only; (b) append-only `AuditLog` table; (c) full event sourcing. | (b) append-only `AuditLog` for sensitive actions (auth, roles, money, approvals, status changes) plus `CreatedAt/By`, `UpdatedAt/By` on aggregates. | Compliance, dispute resolution. | Phase 3 (model set in Phase 1; retention/redaction open) |
| OD-23 | Concurrency and stock reservation. | (a) Optimistic `rowversion`; (b) DB row locks; (c) reservation table + optimistic check. | (c) transactional reservation with expiry (15 min default), `xmin`/rowversion concurrency token, decrement on confirm, release on expiry. | Oversell and double-sell. | **CLOSED** (2026-12-08 · Phase 3) |
| OD-24 | Idempotency mechanism for checkout, payments, webhooks, offer acceptance. | (a) Unique constraints only; (b) `Idempotency-Key` header + record table; (c) client-side only. | (b) `IdempotencyRecord` (scope, key, request hash, status, stored response, expiry) for the four critical operations. | Duplicate orders/payments. | **CLOSED** (2026-12-08 · Phase 3) |
| OD-25 | File and media storage. | (a) DB bytea; (b) local disk; (c) object storage with signed URLs (Supabase Storage or S3-compatible). | (c) object storage + `FileAsset` metadata (owner, purpose, mime, size, virus-scan state); API returns signed URLs; no public buckets for documents. | Media, vendor documents, transfer proofs, return evidence. | **CLOSED** (2026-12-08 · Phase 3) |
| OD-26 | Status machines for order, vendor order, payment, quotation, offer, return, installation, company application, product review, subscription. | (a) Free-form strings; (b) enums + explicit transition tables; (c) workflow library. | (b) enums plus documented transition tables and guards, one table per aggregate in Phase 1. | Illegal states, broken UI, refund errors. | **CLOSED** — log; state vocabulary sign-off is OD-42 |

## D. Platform and operations (OD-27…OD-40)

| ID | Decision | Options | Recommended default | Impact if wrong | Gate |
|---|---|---|---|---|---|
| OD-27 | Row-level security and DB privilege model on Supabase. | (a) App-layer authz only (current direct `postgres` connection); (b) app authz + RLS with a restricted runtime role; (c) RLS only. | (a) now, with (b) as a hardening item before production; never rely on RLS alone while the API connects as owner. | Cross-tenant leakage; migration complexity. | **CLOSED** (2026-12-08 · Phase 3) |
| OD-28 | Arabic search strategy. | (a) `ILIKE`/`pg_trgm`; (b) PostgreSQL FTS with simple config + normalization; (c) external search engine. | (b) `pg_trgm` + normalized Arabic text columns first; evaluate external only if volume demands. | Search quality and index size. | **CLOSED** (2026-12-08 · Phase 3) |
| OD-29 | Proposed entities and routes missing from the registry. | (a) Reject; (b) add after review; (c) implement workarounds. | (b) add `StockAlert`, `CategoryRequest`, `ProductImportJob`, `IdempotencyRecord`, `FileAsset`; add refund, shipment, installation-provider, support-moderation, auth-session and 2FA routes listed in `00-discovery.md` §5.3. | Blocked frontends and ad-hoc workarounds. | **CLOSED** — log; `InventoryReservation` is OD-43 |
| OD-30 | Compatibility result model. | (a) Boolean; (b) 4-state enum with evidence; (c) score. | (b) `Compatible / Conditional / Incompatible / Unknown`, evidence reference required for anything other than `Unknown`. | Wrong product recommendations. | Phase 1 |
| OD-31 | Order numbering and financial snapshots. | (a) DB id only; (b) human-readable number + snapshot columns; (c) event log only. | (b) `OrderNumber`/`VendorOrderNumber` (prefix + sequence), snapshot product name/variant/attributes, unit price, discount, tax, commission, currency on `OrderItem`; totals on parent. | Invoices, disputes, historical accuracy. | **CLOSED** — log |
| OD-32 | Coupon and promotion rules. | (a) Simple code + percentage; (b) rules engine; (c) manual only. | (a) with explicit scope (product/category/vendor/order), limits, stacking policy and usage tracking (`CouponUsage`); no stacking by default. | Discount abuse and margin loss. | **CLOSED-DEFAULT** (2026-12-08) |
| OD-33 | Quotation lifecycle, offer expiry and privacy. | (a) Open-ended; (b) time-boxed with withdrawal/decline; (c) auction-style. | (b) request expiry, one accepted offer per request enforced by a unique constraint, offer PDF link with short-lived signed URL, vendor sees only assigned requests. | Duplicate conversions, leaked offers. | **CLOSED-DEFAULT** (2026-12-08) |
| OD-34 | Returns, refunds and warranty workflow. | (a) Manual notes; (b) `ReturnRequest`/`ReturnItem` state machine + refund records; (c) external. | (b) full state machine, evidence files, admin approval, refund tied to `Payment`/`FinancialTransaction`. | Financial and legal exposure. | **CLOSED** (2026-12-08 · Phase 3) |
| OD-35 | Shipment management. | (a) Tracking number field only; (b) `Shipment` aggregate with events and proof of delivery; (c) provider API. | (b) `Shipment` with carrier, tracking, status events, proof-of-delivery file; provider adapter later. | Fulfilment visibility and disputes. | **CLOSED** (2026-12-08 · Phase 3) |
| OD-36 | Installation and consultation lifecycle. | (a) Request-only; (b) assignment + appointment + completion + evidence; (c) external marketplace. | (b) `InstallationRequest` → provider assignment → `InstallationAppointment` → completion with evidence; consultation follows the same pattern. | Service quality and payment gating. | **CLOSED** (2026-12-08 · Phase 3) |
| OD-37 | Notification, email and SMS delivery. | (a) In-app only; (b) in-app + email; (c) in-app + email + SMS. | (b) in-app `Notification` + transactional email behind an adapter; SMS behind a flag. | Verification, order updates, admin alerts. | **CLOSED** (2026-12-08 · Phase 3) |
| OD-38 | Background jobs, outbox and webhook retries. | (a) None; (b) hosted service + outbox table; (c) external queue. | (b) transactional outbox + hosted worker for emails, webhooks, reservation expiry, PDF generation; idempotent consumers. | Lost events, duplicate side effects. | **CLOSED** (2026-12-08 · Phase 3) |
| OD-39 | CORS, security headers and rate limiting. | (a) Allow all; (b) explicit origin allowlist + headers + per-route limits; (c) gateway only. | (b) three known frontend origins, HSTS/CSP basics, rate limits on auth and public write routes. | Browser breakage or abuse. | **CLOSED** (2026-12-08 · Phase 3) |
| OD-40 | Testing strategy for the database and contracts. | (a) Unit only; (b) Testcontainers PostgreSQL + integration tests; (c) shared staging DB. | (b) Testcontainers for repository/migration/webhook tests, contract tests from OpenAPI, keep the current 63 unit tests green. | Regressions in money/stock/auth. | **CLOSED** (2026-12-08 · Phase 3) |

## E. Decisions raised in Phase 1 (OD-41…OD-44)

| ID | Decision | Options | Recommended default | Impact if wrong | Gate |
|---|---|---|---|---|---|
| OD-41 | **Auth transport** (entity model is settled by OD-18): httpOnly cookie session vs JWT access + refresh. Three frontends likely on different origins; SameSite/CORS/CSRF differ per option. | (a) httpOnly secure cookie + server-side `Session` (revocation on next request); (b) JWT access (short) + refresh token in httpOnly cookie; (c) JWT access + refresh in memory/localStorage. | (a) cookie + server-side session, because three first-party apps + admin 2FA benefit from instant revocation and no token storage in JS; Phase 3 must still run the cross-origin comparison before implementing. | CSRF exposure, CORS breakage, logout/revocation bugs, admin risk. | **CLOSED** (2026-12-08 · ADR-04) |
| OD-42 | **Status vocabulary sign-off** for the 14 aggregates in `01-status-machines.md`. Names may change; transition shape should not. | (a) Accept the documented names as-is; (b) rename per UI wording; (c) merge states. | (a) accept; renaming later is a display-layer mapping, not a schema change. | Frontend mapping churn; migrations if states are removed. | **CLOSED** (2026-12-08) |
| OD-43 | **`InventoryReservation`** as a first-class entity (7th addition). Required for RACE-01/02/11 and expiry; `Inventory` alone cannot express a hold with a TTL. | (a) add the table (recommended); (b) hold reservations only in a cache; (c) no reservation, decrement on order only. | (a) add the table; expiry via the hosted worker (OD-38) with a conditional release. | Oversell, double release, no auditable hold. | **CLOSED** (2026-12-08) |
| OD-44 | **Variant attributes**: `jsonb` on `ProductVariant` vs a normalised `ProductVariantAttribute` join table. | (a) `jsonb` now, normalise only if filter performance needs it; (b) join table from day one; (c) both. | (a) `jsonb` with a documented shape and a validation handler; revisit after real filter usage. | Faceted search performance; data migration later. | Phase 5 catalog slice |

---

## Decision log

Closed decisions are appended here, never deleted.

| ID | Answer | Decided by | Date | Notes |
|---|---|---|---|---|
| OD-15 | `Guid` v7, generated in the application, opaque in URLs | User | 2026-12-08 | All PK/FK use `uuid`; no natural keys |
| OD-16 | `numeric(18,2)` + `decimal`, EGP, currency code stored, line-level rounding half-away-from-zero, snapshots | User | 2026-12-08 | Tax stays configurable; no hardcoded rate |
| OD-17 | Paired `*Ar`/`*En` columns behind `LocalizedText`; both required before publish | User | 2026-12-08 | Arabic search normalisation deferred (OD-28) |
| OD-18 | Entity model accepted: `UserAccount`, `Session`, `VerificationToken`, TOTP/2FA data | User | 2026-12-08 | Transport split to OD-41 |
| OD-19 | `CompanyMembership` table; company resolved from membership, never client input | User | 2026-12-08 | Owner/Manager/Staff roles |
| OD-21 | Status + `ArchivedAt`; no delete on orders, payments, invoices, ledgers | User | 2026-12-08 | Global query filters hide archived |
| OD-26 | Per-aggregate status enums + documented transition tables | User | 2026-12-08 | Tables in `01-status-machines.md`; vocabulary sign-off OD-42 |
| OD-29 | Add `FileAsset`, `IdempotencyRecord`, `StockAlert`, `CategoryRequest`, `ProductImportJob` + missing workflow routes | User | 2026-12-08 | `InventoryReservation` split out as OD-43 |
| OD-31 | Human-readable order numbers + product/price/discount/tax/commission snapshots on `OrderItem` | User | 2026-12-08 | Parent totals persisted; history immutable |
| OD-09 | **CLOSED-DEFAULT** — requirements/DTOs/permissions are the Phase 2 contract as the reviewed baseline; each vertical slice finalises its own route set against it | Phase 2 default (user authorised defaults) | 2026-12-08 | Applied: `docs/backend/02-api-contract.md` + `contracts/` |
| OD-10 | **CLOSED-DEFAULT** — additions go through the register + change plan (no silent extra routes) | Phase 2 default | 2026-12-08 | 62 additions catalogued in `02-proposed-additions.md`, none implemented |
| OD-11 | **CLOSED-DEFAULT** — explicit per-resource admin matrix; destructive ops Super Admin + audit; never blanket CRUD | Phase 2 default | 2026-12-08 | `02-admin-operation-matrix.md` (13 groups) |
| OD-12 | **CLOSED-DEFAULT** — documented view→route mapping is many-to-many; the reference-view table is filled by the frontend phase against the contract | Phase 2 default | 2026-12-08 | Route surface fixed here; the 57-view table itself is not backend-owned |
| OD-13 | **CLOSED-DEFAULT** — URL version only (`/api/v1`), additive changes inside v1, deprecation headers + 90-day window | Phase 2 default | 2026-12-08 | `02-api-contract.md` §1 |
| OD-14 | **CLOSED-DEFAULT** — OpenAPI is the canonical source, client types generated, CI drift check; no frontend edits in backend phases | Phase 2 default | 2026-12-08 | Contract is authored so OpenAPI can be generated from it |
| OD-20 | **CLOSED-DEFAULT** — mixed by endpoint: offset (`PaginatedResponse`) for admin/stable lists, cursor for catalog search/feeds/messages/audit | Phase 2 default | 2026-12-08 | `02-api-contract.md` §3 |
| OD-32 | **CLOSED-DEFAULT** — simple code + percentage/fixed with scope, limits, per-user cap, **no stacking** by default, usage tracked via `CouponUsage` | Phase 2 default | 2026-12-08 | `contracts/cart-checkout.md`, RACE-08 |
| OD-33 | **CLOSED-DEFAULT** — time-boxed requests; one accepted offer per request (partial unique index); versioned offers; short-lived signed PDFs; vendors see only assigned requests | Phase 2 default | 2026-12-08 | `contracts/quotations.md` |
| OD-42 | **CLOSED** — the state names in `01-status-machines.md` are the working vocabulary; renaming later is a display mapping, not a schema change | User | 2026-12-08 | Contract returns these enum names verbatim |
| OD-43 | **CLOSED** — `InventoryReservation` approved as the 7th addition; entity total 81 | User | 2026-12-08 | Reservations are implicit (checkout/expiry/cancel only), never a client-facing route |
| OD-23 | **CLOSED** — reservation with TTL; expiry via the database-claim sweep; Read Committed + conditional updates, `xmin` for ETags, three targeted `FOR UPDATE` locks (quotation accept, refund remainder, return quantity) | Phase 3 (ADR-05, ADR-10) | 2026-12-08 | `03-inventory-reservation-expiry.md`, `03-transactions-and-concurrency.md` |
| OD-24 | **CLOSED** — `Idempotency-Key` + `IdempotencyRecord` (scope = route template + principal, request hash, stored response, 24 h / 7 d retention, replay header); webhooks dedupe by provider reference instead | Phase 3 (ADR-11) | 2026-12-08 | Validation failures are not stored so a corrected retry may reuse the key |
| OD-25 | **CLOSED** — private object storage behind `IFileStorage` + `FileAsset` + signed URLs (≤5 min) + scan state; **the storage vendor is deployment configuration, not part of the architecture** | Phase 3 (ADR-12) | 2026-12-08 | No SDK type may escape the adapter |
| OD-27 | **CLOSED** — application-layer authorization is authoritative now; a restricted runtime role replaces the privileged connection before production; RLS remains defence-in-depth and is re-evaluated at that point, never relied on alone | Phase 3 (ADR-09) | 2026-12-08 | Trigger: production hardening review |
| OD-28 | **CLOSED** — `pg_trgm` GIN on normalized `name_ar`/`name_en` + a normalized search column; no external engine until measured volume demands it | Phase 3 (ADR-12) | 2026-12-08 | Arabic normalization rules fixed in the catalog slice |
| OD-34 | **CLOSED (architecture)** — `ReturnRequest`/`ReturnItem` state machine with evidence, inspection-gated refund, refund tied to `Payment`+`FinancialTransaction`; **window length, warranty coverage and legal wording remain `TBD(OD-04)`** | Phase 3 (ADR-10) | 2026-12-08 | Workflow shape decided; policy not decided |
| OD-35 | **CLOSED** — `Shipment` aggregate with status events and proof of delivery; carrier adapter later, no provider selected | Phase 3 | 2026-12-08 | Provider remains `TBD(OD-05)` |
| OD-36 | **CLOSED** — assignment → appointment → completion-with-evidence for installation; consultation follows the same pattern | Phase 3 | 2026-12-08 | Provider qualification and pricing `TBD(OD-05/OD-01)` |
| OD-37 | **CLOSED** — in-app `Notification` + transactional email behind an adapter, both via outbox; SMS behind a feature flag | Phase 3 (ADR-07) | 2026-12-08 | Providers not selected |
| OD-38 | **CLOSED** — in-process hosted workers on a shared base (interval, jitter, bounded batch, backoff, heartbeat) + transactional outbox + idempotent consumers; no Quartz/Hangfire/broker | Phase 3 (ADR-06, ADR-07) | 2026-12-08 | Scaling to N instances is safe via claim semantics |
| OD-39 | **CLOSED** — explicit CORS origin allow-list from configuration (never wildcard with credentials), security headers, ASP.NET Core built-in rate limiter with the Phase 2 §9 limits | Phase 3 (ADR-13) | 2026-12-08 | Distributed counters (Redis) become an ADR when scaling beyond one instance |
| OD-40 | **CLOSED** — Testcontainers PostgreSQL for repository/migration/race/webhook tests, contract tests generated from the OpenAPI artifact, existing 63 unit tests kept green | Phase 3 | 2026-12-08 | In-memory provider cannot test any RACE-xx |
| OD-41 | **CLOSED** — httpOnly `__Host-` cookie + server-side `Session` (opaque secret, hashed at rest), `SameSite=Lax`, CORS credentials with exact origins, CSRF double-submit + `Origin` check; JWT (B2) and `localStorage` (B1) rejected. **Trigger conditions that force re-opening are listed in ADR-04 §6.1** | Phase 3 (ADR-04) | 2026-12-08 | `03-authentication-architecture.md` |

## Cross-reference: spec items folded into this register

| Spec item | Register IDs |
|---|---|
| D-01 Subscription plans | OD-01 |
| D-02 Commissions and settlement | OD-02 |
| D-03 Payments and refunds | OD-03, OD-34 |
| D-04 Tax, returns, privacy, consent | OD-04 |
| D-05 Shipping/installation responsibility | OD-05, OD-35, OD-36 |
| D-06 Compatibility evidence | OD-06, OD-30 |
| D-07 Final requirements and contracts | OD-09, OD-10, OD-11, OD-12 |
| D-08 Tooling versions | Already resolved: SDK pin 10.0.112, `net10.0`, `dotnet-ef` 10.0.15 |
| D-09 Visual design | Out of backend scope |
| D-10 Budget/sequencing | OD-07 |
| D-11 Endpoint gaps and view reconciliation | OD-10, OD-12, OD-29 |

---

## Phase 5 closures (2026-12-08)

Decided in `05-decision-resolution.md`. No row above changes; this section records the answers.

| Ref | Item | Decision | Where |
|---|---|---|---|
| A-7 | Stock decrement timing | **ACCEPTED** — reservation lifecycle; on-hand drops at fulfilment | `01-amendments.md` AM-01 |
| A-8 | Reservation expiry index | **ACCEPTED** — partial index on active rows, S5 | `01-amendments.md` AM-02 |
| A-9 | `Staff` role | **ACCEPTED** — first-class role, own permissions, no Admin inheritance | `01-amendments.md` AM-03 |
| A-6 | `Session.ActiveCompanyId` | **ACCEPTED**, implemented in S2 | `05-decision-resolution.md` §1 |
| A-1…A-5 | Phase 2 amendments | A-1 **MODIFIED** (explicit reopen route, PA-03); A-2…A-5 **ACCEPTED** | `05-decision-resolution.md` §2 |
| PA-55…PA-57 | Upload routes | **ACCEPTED** as baseline, implemented in S2 | `contracts/files.md` |
| Eight PA groups | Formerly blocking | all **ACCEPT** with a minimum route set (33 routes total) | `05-decision-resolution.md` §4 |
| G-01, G-05, G-10 | Shell gaps | closed in S1 | `05-decision-resolution.md` §7 |

Still open and unchanged: **OD-01…OD-08, OD-22, OD-30, OD-44**. PA-08 (2FA enrolment) stays deferred and is the one documented gap in S1's authentication flow.
