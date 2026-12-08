# Phase 0 — Open decision register

Status: **OPEN** · Date: 2026-12-08 · Companion to `docs/backend/00-discovery.md`
Scope: planning only. Nothing in this file authorises code, migrations or routes.

## How to use this register

1. Every decision has an **ID**, **options**, a **recommended default**, the **impact if the default is wrong**, and a **gate** (the phase or event before which an answer is required).
2. A decision is only "closed" when the answer is written in this file (or a linked ADR) with a date and the person who decided. Silence is not an answer.
3. If a gate is reached and no answer exists, the phase owner applies the recommended default, records it in the phase handoff, and keeps the item open for revision. Defaults are **reversible implementation choices**, never commercial or legal policy.
4. Undecided business policy must be expressed as configuration, a strategy interface or a feature gate — never as a hardcoded constant (see `docs/requirements/open-decisions.md`).
5. The spec's original items `D-01…D-11` are folded in below and cross-referenced so nothing is lost.

## Decisions required before Phase 1 (domain model) can be finalised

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
| OD-09 | When are requirements, cardinalities, DTOs, route permissions and admin actions considered final? Cross-ref `D-07`. | (a) Finalise all 150 routes up front; (b) finalise per vertical slice; (c) publish a draft contract and iterate. | (b) per slice, with the Phase 2 contract as the reviewed baseline. | Analysis paralysis or contract drift. | Before implementing each slice |
| OD-10 | Process for resolving endpoint gaps and new routes. Cross-ref `D-11`. | (a) Implement only the 150; (b) add routes as needed with review; (c) freeze the registry. | (b) additions go through this register (OD-29) and a documented change plan. | Frontends blocked by missing workflows. | Requirements review |
| OD-11 | Operation matrix for the 13 admin resource groups (list/detail/create/update/archive, permissions, uniqueness, audit). | (a) Blanket CRUD; (b) explicit per-resource matrix. | (b) explicit matrix in Phase 2; destructive operations require Super Admin and audit. | Accidental data loss; privilege gaps. | Phase 2 |
| OD-12 | Mapping the 57 reference views to the 150 routes. | (a) 1:1 mapping; (b) many-to-many with documented view→route table. | (b) a view→route table in Phase 2; some views consume several routes. | Frontend integration surprises. | Phase 2 |
| OD-13 | API versioning and deprecation policy for `/api/v1`. | (a) URL version only; (b) URL + media type; (c) no policy. | (a) URL version, additive changes only inside v1, deprecation headers and a documented window. | Breaking the three frontends. | Phase 2 |
| OD-14 | Canonical contract source: hand-written `packages/types` vs OpenAPI-generated client types. | (a) Hand-written types; (b) generate from OpenAPI; (c) both with a check. | (b) OpenAPI as the source, generated client types, CI drift check; no frontend edits in backend phases. | Contract drift between API and frontends. | Phase 2 |

## C. Core data modelling (OD-15…OD-26)

| ID | Decision | Options | Recommended default | Impact if wrong | Gate |
|---|---|---|---|---|---|
| OD-15 | Primary-key type for all entities. | (a) `bigint` identity; (b) `Guid` v4; (c) `Guid` v7; (d) natural keys. | (c) `Guid` v7 (`Guid.CreateVersion7()`), opaque in URLs, index-friendly ordering, generated in the app. | Every table and FK; URL shape; merge/import behaviour. | **Phase 1** |
| OD-16 | Money storage and rounding. | (a) `numeric(18,2)`; (b) integer minor units; (c) `numeric(12,4)` with display rounding. | (a) `decimal`/`numeric(18,2)`, EGP, round half-away-from-zero at line level, totals summed from rounded lines, currency code stored. | Off-by-one cent errors, reconciliation failures. | **Phase 1** |
| OD-17 | Bilingual (AR/EN) content modelling. | (a) paired `*Ar`/`*En` columns; (b) translation table; (c) JSONB document. | (a) paired columns for searchable/sortable fields (`NameAr`, `NameEn`, `DescriptionAr`, `DescriptionEn`) behind a value object; JSONB only for long rich content (`ContentSection`). Both languages required before publish. | Every catalog/content table; search; validation. | **Phase 1** |
| OD-18 | Authentication, session and 2FA scheme. | (a) ASP.NET Core Identity + cookie sessions; (b) custom JWT + refresh tokens; (c) Supabase Auth. | (a) Identity with EF stores, httpOnly secure cookie, server-side `Session` row for revocation, TOTP for admin 2FA, Google external login; no card/secret data stored. | All auth routes, `Session`, `VerificationToken`, CSRF/CORS. | **Phase 1** |
| OD-19 | Company membership and the "one vendor account per company" rule. | (a) One login per company; (b) membership table with Owner/Manager roles; (c) shared credentials. | (b) `CompanyMembership` linking users to a company with roles; vendor routes resolve company from membership, never from client input. | Ownership model, invites, audit, isolation. | **Phase 1** |
| OD-20 | Pagination strategy per collection. | (a) Offset everywhere; (b) cursor for large/search collections; (c) mixed by endpoint. | (c) offset (`PaginatedResponse`) for admin/stable lists, cursor for catalog search and activity feeds. | Performance and contract shape. | Phase 2 |
| OD-21 | Soft delete vs archival vs hard delete. | (a) `IsDeleted` flag; (b) status + `ArchivedAt`; (c) hard delete with cascades. | (b) status and `ArchivedAt` on catalog; **no delete** on orders, payments, invoices; global query filters exclude archived by default. | History loss, FK breakage. | Phase 1 |
| OD-22 | Audit trail scope and fields. | (a) Logs only; (b) append-only `AuditLog` table; (c) full event sourcing. | (b) append-only `AuditLog` for sensitive actions (auth, roles, money, approvals, status changes) plus `CreatedAt/By`, `UpdatedAt/By` on aggregates. | Compliance, dispute resolution. | Phase 1 |
| OD-23 | Concurrency and stock reservation. | (a) Optimistic `rowversion`; (b) DB row locks; (c) reservation table + optimistic check. | (c) transactional reservation with expiry (15 min default), `xmin`/rowversion concurrency token, decrement on confirm, release on expiry. | Oversell and double-sell. | Phase 3 |
| OD-24 | Idempotency mechanism for checkout, payments, webhooks, offer acceptance. | (a) Unique constraints only; (b) `Idempotency-Key` header + record table; (c) client-side only. | (b) `IdempotencyRecord` (scope, key, request hash, status, stored response, expiry) for the four critical operations. | Duplicate orders/payments. | Phase 3 |
| OD-25 | File and media storage. | (a) DB bytea; (b) local disk; (c) object storage with signed URLs (Supabase Storage or S3-compatible). | (c) object storage + `FileAsset` metadata (owner, purpose, mime, size, virus-scan state); API returns signed URLs; no public buckets for documents. | Media, vendor documents, transfer proofs, return evidence. | Phase 3 |
| OD-26 | Status machines for order, vendor order, payment, quotation, offer, return, installation, company application, product review, subscription. | (a) Free-form strings; (b) enums + explicit transition tables; (c) workflow library. | (b) enums plus documented transition tables and guards, one table per aggregate in Phase 1. | Illegal states, broken UI, refund errors. | **Phase 1** |

## D. Platform and operations (OD-27…OD-40)

| ID | Decision | Options | Recommended default | Impact if wrong | Gate |
|---|---|---|---|---|---|
| OD-27 | Row-level security and DB privilege model on Supabase. | (a) App-layer authz only (current direct `postgres` connection); (b) app authz + RLS with a restricted runtime role; (c) RLS only. | (a) now, with (b) as a hardening item before production; never rely on RLS alone while the API connects as owner. | Cross-tenant leakage; migration complexity. | Phase 3 |
| OD-28 | Arabic search strategy. | (a) `ILIKE`/`pg_trgm`; (b) PostgreSQL FTS with simple config + normalization; (c) external search engine. | (b) `pg_trgm` + normalized Arabic text columns first; evaluate external only if volume demands. | Search quality and index size. | Phase 3 |
| OD-29 | Proposed entities and routes missing from the registry. | (a) Reject; (b) add after review; (c) implement workarounds. | (b) add `StockAlert`, `CategoryRequest`, `ProductImportJob`, `IdempotencyRecord`, `FileAsset`; add refund, shipment, installation-provider, support-moderation, auth-session and 2FA routes listed in `00-discovery.md` §5.3. | Blocked frontends and ad-hoc workarounds. | **Phase 1/2** |
| OD-30 | Compatibility result model. | (a) Boolean; (b) 4-state enum with evidence; (c) score. | (b) `Compatible / Conditional / Incompatible / Unknown`, evidence reference required for anything other than `Unknown`. | Wrong product recommendations. | Phase 1 |
| OD-31 | Order numbering and financial snapshots. | (a) DB id only; (b) human-readable number + snapshot columns; (c) event log only. | (b) `OrderNumber`/`VendorOrderNumber` (prefix + sequence), snapshot product name/variant/attributes, unit price, discount, tax, commission, currency on `OrderItem`; totals on parent. | Invoices, disputes, historical accuracy. | **Phase 1** |
| OD-32 | Coupon and promotion rules. | (a) Simple code + percentage; (b) rules engine; (c) manual only. | (a) with explicit scope (product/category/vendor/order), limits, stacking policy and usage tracking (`CouponUsage`); no stacking by default. | Discount abuse and margin loss. | Phase 2 |
| OD-33 | Quotation lifecycle, offer expiry and privacy. | (a) Open-ended; (b) time-boxed with withdrawal/decline; (c) auction-style. | (b) request expiry, one accepted offer per request enforced by a unique constraint, offer PDF link with short-lived signed URL, vendor sees only assigned requests. | Duplicate conversions, leaked offers. | Phase 2 |
| OD-34 | Returns, refunds and warranty workflow. | (a) Manual notes; (b) `ReturnRequest`/`ReturnItem` state machine + refund records; (c) external. | (b) full state machine, evidence files, admin approval, refund tied to `Payment`/`FinancialTransaction`. | Financial and legal exposure. | Phase 3 |
| OD-35 | Shipment management. | (a) Tracking number field only; (b) `Shipment` aggregate with events and proof of delivery; (c) provider API. | (b) `Shipment` with carrier, tracking, status events, proof-of-delivery file; provider adapter later. | Fulfilment visibility and disputes. | Phase 3 |
| OD-36 | Installation and consultation lifecycle. | (a) Request-only; (b) assignment + appointment + completion + evidence; (c) external marketplace. | (b) `InstallationRequest` → provider assignment → `InstallationAppointment` → completion with evidence; consultation follows the same pattern. | Service quality and payment gating. | Phase 3 |
| OD-37 | Notification, email and SMS delivery. | (a) In-app only; (b) in-app + email; (c) in-app + email + SMS. | (b) in-app `Notification` + transactional email behind an adapter; SMS behind a flag. | Verification, order updates, admin alerts. | Phase 3 |
| OD-38 | Background jobs, outbox and webhook retries. | (a) None; (b) hosted service + outbox table; (c) external queue. | (b) transactional outbox + hosted worker for emails, webhooks, reservation expiry, PDF generation; idempotent consumers. | Lost events, duplicate side effects. | Phase 3 |
| OD-39 | CORS, security headers and rate limiting. | (a) Allow all; (b) explicit origin allowlist + headers + per-route limits; (c) gateway only. | (b) three known frontend origins, HSTS/CSP basics, rate limits on auth and public write routes. | Browser breakage or abuse. | Phase 3 |
| OD-40 | Testing strategy for the database and contracts. | (a) Unit only; (b) Testcontainers PostgreSQL + integration tests; (c) shared staging DB. | (b) Testcontainers for repository/migration/webhook tests, contract tests from OpenAPI, keep the current 63 unit tests green. | Regressions in money/stock/auth. | Phase 3 |

---

## Decision log

Closed decisions are appended here, never deleted.

| ID | Answer | Decided by | Date | Notes |
|---|---|---|---|---|
| — | — | — | — | No decision has been formally closed yet. |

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
