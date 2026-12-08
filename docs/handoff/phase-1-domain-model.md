# Phase 1 handoff — Domain model

## 1. Phase identity and status

| Field | Value |
|---|---|
| Phase | 1 — Domain model (documentation only) |
| Status | **COMPLETE** — pending user acceptance |
| Date | 2026-12-08 |
| Branch | `backend-implemenation` |
| Base | `refactor/dotnet-backend` @ `b0b92cf`; Phase 0 commit `44677ca` |
| Commit made in this phase | `docs(backend): add phase 1 domain model` (docs only, local, not pushed) |
| Next phase | Phase 2 — API contract (only after the user says "start Phase 2") |

## 2. Objective and acceptance criteria

Document the complete domain model for all spec entities plus justified additions, with status machines and concurrency rules, **without writing any code**, so the API contract and the slice-by-slice migrations can be designed against a reviewed model.

Acceptance criteria — all met:

- [x] Every one of the 74 spec entities is documented with fields, types, nullability, keys, FKs, enums, defaults, constraints, indexes.
- [x] Justified additions are documented separately and marked as not in the spec.
- [x] Bilingual, snapshot, archival, ownership and read/write access rules are stated per entity.
- [x] One Mermaid ERD per module plus one overview ERD.
- [x] Status machines written **before** the entity documents and covering all 14 required aggregates.
- [x] Invariants and the required race-condition protections are documented and testable.
- [x] Every entity is mapped to a future vertical slice; no single `InitialCreate` is proposed.
- [x] No entity, `DbSet<>`, EF configuration, migration, controller or handler was created.
- [x] Build 0 warnings / 0 errors; 63/63 tests green; only planned docs changed.

## 3. Deliverables produced (exact paths)

All under `docs/backend/` unless stated. 24 new files + 2 modified files.

| Action | Path | Contents |
|---|---|---|
| CREATE | `01-domain-model.md` | Conventions (IDs, money, bilingual, enums, tenancy, archival, concurrency, audit, files), bounded contexts, 81-entity→slice map, overview ERD, 20 spec challenges |
| CREATE | `01-status-machines.md` | Transition tables (from, event, to, actor, guard, side effects) for 14 aggregates + global rules |
| CREATE | `01-invariants-and-concurrency.md` | INV-01…INV-65 and RACE-01…RACE-18 with protections and required tests |
| CREATE | `01-domain-model-authentication.md` | UserAccount, Role, UserRole, Session, VerificationToken |
| CREATE | `01-domain-model-customers.md` | CustomerProfile, BusinessProfile, Address |
| CREATE | `01-domain-model-companies.md` | Company, CompanyType, CompanyDocument, CompanyBadge, ServiceArea |
| CREATE | `01-domain-model-catalog.md` | Product, ProductVariant, Brand, Category, ProductMedia |
| CREATE | `01-domain-model-specifications.md` | Attribute, CategoryAttribute, AttributeValue |
| CREATE | `01-domain-model-compatibility.md` | CompatibilityRule, ProductCompatibility |
| CREATE | `01-domain-model-sales.md` | SellerOffer, Inventory, InventoryTransaction |
| CREATE | `01-domain-model-shopping.md` | Cart, CartItem, WishlistItem |
| CREATE | `01-domain-model-orders.md` | Order, VendorOrder, OrderItem, OrderStatusHistory |
| CREATE | `01-domain-model-quotations.md` | QuotationRequest, PropertyType, RoomType, QuotationRoom, QuotationItem, QuotationRecipient, QuotationOffer, QuotationOfferItem |
| CREATE | `01-domain-model-finance.md` | PaymentGroup, Payment, CommissionRule, FinancialTransaction, Settlement, Refund, Invoice |
| CREATE | `01-domain-model-shipping.md` | Shipment, ShippingRate |
| CREATE | `01-domain-model-installation.md` | ServiceProvider, InstallationRequest, InstallationAppointment |
| CREATE | `01-domain-model-consultation.md` | ConsultationRequest |
| CREATE | `01-domain-model-marketing.md` | Promotion, Coupon, CouponUsage, AdvertisingCampaign |
| CREATE | `01-domain-model-subscriptions.md` | SubscriptionPlan, CompanySubscription |
| CREATE | `01-domain-model-after-sales.md` | ReturnRequest, ReturnItem, Warranty |
| CREATE | `01-domain-model-support.md` | Review, SupportTicket, Conversation, Message |
| CREATE | `01-domain-model-management.md` | Notification, ContentSection, SystemSetting, AuditLog |
| CREATE | `01-domain-model-approvals.md` | CompanyApprovalReview (spec `CompanyReview`), ProductReviewRequest, BrandRequest |
| CREATE | `01-domain-model-proposed-additions.md` | CompanyMembership, FileAsset, InventoryReservation (pending OD-43), IdempotencyRecord, StockAlert, CategoryRequest, ProductImportJob |
| MODIFY | `open-decisions.md` | Closed OD-15…OD-19, OD-21, OD-26, OD-29, OD-31 in the log; added OD-41…OD-44 |
| MODIFY | `../handoff/README.md` | Appended the Phase 1 index row |
| CREATE | `../handoff/phase-1-domain-model.md` | This handoff |

`docs/backend/00-discovery.md` was **not** modified: Phase 1 re-verified its route-group counts (14/13/11/11/10/15/16/10/21/10/19 = 150) and found no error.

## 4. Decisions and defaults applied

| ID | Answer applied in the documents | Final? |
|---|---|---|
| OD-15 | `Guid` v7, app-generated, `uuid` PK/FK, opaque in URLs | Closed |
| OD-16 | `numeric(18,2)`/`decimal`, EGP + stored currency code, line-level half-away-from-zero, totals summed from rounded lines, tax snapshot | Closed |
| OD-17 | Paired `*Ar`/`*En` behind `LocalizedText`; both required before publish; JSONB only for long rich content | Closed |
| OD-18 | Entity model only (`UserAccount`, `Session`, `VerificationToken`, TOTP/2FA); transport deferred | Closed for model |
| OD-19 | `CompanyMembership`; `CompanyId` resolved from membership, never input | Closed |
| OD-21 | Status + `ArchivedAt`; no delete on orders/payments/invoices/ledgers | Closed |
| OD-26 | Per-aggregate enums + documented transition tables; handlers never assign status | Closed |
| OD-29 | Added `FileAsset`, `IdempotencyRecord`, `StockAlert`, `CategoryRequest`, `ProductImportJob` | Closed |
| OD-31 | Human-readable numbers + immutable order-item snapshots + parent totals | Closed |
| OD-43 | `InventoryReservation` added to the model as the 7th addition | **Pending** — needs confirmation before the S4 migration |
| OD-42 | State names taken as the working vocabulary | **Pending** — business sign-off before each aggregate ships |

Design choices recorded (not commercial policy):

- `CompanyReview` (approval decision) is coded as `CompanyApprovalReview` to avoid collision with the customer `Review` rating. Spec term kept in prose.
- `ServiceArea` has `ServiceKind` (`Shipping`/`Installation`/`Both`) because the spec's single table is ambiguous.
- `PaymentGroup` is the checkout payment attempt grouping one or more `Payment` rows.
- Variant attributes are `jsonb` on `ProductVariant` with a documented `{attributeCode: valueCode}` shape (OD-44).
- `Order` status is derived from vendor orders and persisted; parent-only transitions are limited to pre-payment cancel, expiry and admin force-cancel.
- Money policy (commission source, tax rate, discounts funding, settlement schedule, returns window, privacy) stays **configuration/feature-gated**; the model stores rates and snapshots, never hardcoded values.

## 5. Open decisions that gate the next phase

**Blocking Phase 2 (API contract):** OD-09, OD-10, OD-11, OD-12, OD-13, OD-14, OD-20, OD-32, OD-33.

Also relevant but not blocking the contract shape: OD-42 (state vocabulary), OD-43 (`InventoryReservation`), OD-44 (variant attributes). Blocking Phase 3: OD-23, OD-24, OD-25, OD-27, OD-28, OD-34…OD-40, and **OD-41** (auth transport: cookie session vs JWT, with a cross-origin comparison). Commercial/legal policy OD-01…OD-06 stays open and must remain configurable.

Full detail: `docs/backend/open-decisions.md`.

## 6. Verified repository state

| Item | Verified value |
|---|---|
| Branch / HEAD at phase start | `backend-implemenation` / `44677ca` |
| Working tree before writing | clean |
| Files changed by this phase | 24 new docs + `open-decisions.md` + `handoff/README.md` + this handoff |
| Domain project | `apps/api/src/Core/SouqSmart.Domain` still contains only `Exceptions/` and `Localization/` — **no entity** |
| Application features | `Application/Features/` still only `.gitkeep` — **no handler** |
| EF configurations / migrations / controllers | **0 / 0 / 0**; `SouqSmartDbContext` has no `DbSet<>` |
| Build | `dotnet build apps/api/SouqSmart.slnx -c Release` → **0 warnings, 0 errors** (run at the end of the phase) |
| Tests | `dotnet test apps/api/SouqSmart.slnx -c Release --no-build` → **63 passed, 0 failed, 0 skipped** |
| Database | untouched this phase; live Supabase still has no application tables and no `__EFMigrationsHistory` |
| Secrets | `apps/api/.env` was not opened, printed, copied or committed |
| Spec re-check | 20 modules / 74 entities / 150 routes / 13 admin groups confirmed; route groups 14/13/11/11/10/15/16/10/21/10/19 = 150 |

## 7. Constraints and guardrails for the next agent

- Plan mode stays active. Start Phase 2 **only** when the user says "start Phase 2".
- Read `AGENTS.md` first; produce the exact-path change plan before touching a tracked file.
- Never modify `apps/storefront`, `apps/admin`, `apps/company`, `packages/*`.
- Never open, print, copy or commit `apps/api/.env`; redact hosts/refs/passwords as `<redacted>`.
- Do not duplicate or contradict this model silently: if a field or state must change, edit the owning document and record why in the handoff.
- No migration, no `DbSet<>`, no entity, no controller in Phase 2. Contract and DTO design only.
- No new migration applied to Supabase without explicit approval.
- One commit at the end of Phase 2, message `docs(api): add phase 2 api contract` (subject to the user's confirmation), after the build/test gate.
- Repo wins on stack (ASP.NET Core 10, EF Core 10 + Npgsql, MediatR/CQRS, `/api/v1`, port 4000); spec wins on business rules.
- Commercial/legal policy is never invented. If a contract field depends on OD-01…OD-06, mark it `TBD` and feature-gate it.

## 8. Explicitly not done

- No C# entity, enum, value object, `DbSet<>`, EF configuration or migration.
- No `InitialCreate`; migrations are per vertical slice, sequenced in Phase 4.
- No controller, route, DTO, handler, validator or authorization policy.
- No database change, seed or applied migration.
- No commit of any code; no push, merge or history rewrite.
- No frontend or `packages/*` change.
- No commercial, tax, commission, returns, privacy or guardian-consent policy decided.
- No formal closure of OD-42, OD-43 or OD-44.

## 9. Next phase — first actions

Phase 2 is **API contract**: OpenAPI-first, `/api/v1`, request/response DTOs and the operation matrix for the 13 admin groups. It consumes this domain model; it does not change it without a documented amendment.

Ready-to-use prompt for the next agent:

```text
Start Phase 2 of the Souq Smart backend: the API contract (documentation/OpenAPI only).

Read first, in this order:
1. docs/handoff/README.md and docs/handoff/phase-1-domain-model.md
2. docs/backend/01-domain-model.md and the 21 module files it links
3. docs/backend/01-status-machines.md and docs/backend/01-invariants-and-concurrency.md
4. docs/backend/00-discovery.md, docs/backend/open-decisions.md
5. docs/api/endpoint-registry.md (150 routes) and the spec docx for route intent

Scope for Phase 2:
- Produce docs/backend/02-api-contract.md plus per-module contract docs under docs/backend/contracts/ (or the structure you justify in the change plan), covering all 150 spec routes plus the workflow routes accepted under OD-29.
- For every route: method, path, auth/role, ownership rule, request DTO, response DTO, status codes, error codes, pagination, idempotency, filters/sort, and the domain status transitions it may trigger.
- Resolve OD-09…OD-14, OD-20, OD-32, OD-33 as documented answers; if unanswered, apply the recommended default, record it in the handoff, and keep the item open.
- Include the 13 admin resource groups' explicit operation matrix (OD-11): which of list/detail/create/update/archive is allowed, who may call it, uniqueness and audit rules. Never blanket CRUD.
- Mark any field that depends on open commercial/legal policy OD-01…OD-06 as TBD and feature-gated.
- Do not write C#, controllers, DTO classes, entities, EF configuration or migrations. Documents only. No database contact beyond read-only checks.

Quality gate before the single commit:
- dotnet build apps/api/SouqSmart.slnx -c Release -> 0 warnings, 0 errors
- dotnet test apps/api/SouqSmart.slnx -c Release --no-build -> 63 passed
- git status shows only the planned docs

Finish with docs/handoff/phase-2-api-contract.md in the fixed 10-section format, append it to docs/handoff/README.md, paste the handoff in the reply, commit as docs(backend): add phase 2 api contract, then stop and wait for "start Phase 3".
```

## 10. Handoff acceptance checklist

- [x] All 74 spec entities documented with fields, constraints and access rules.
- [x] Additions separated and justified; `InventoryReservation` explicitly marked pending OD-43.
- [x] Status tables written before entity docs and cover all 14 required aggregates.
- [x] Invariants and race protections are specific enough to write tests from.
- [x] Entity→slice map totals 81 and no single `InitialCreate` is proposed.
- [x] `open-decisions.md` updated with closures, dates and new items; history preserved.
- [x] `00-discovery.md` untouched, with the re-verification stated.
- [x] Build 0 warnings / 0 errors; 63/63 tests green (commands in §6).
- [x] No code, migration, database, secret or frontend change.
- [x] Handoff is self-contained and includes a Phase 2 prompt.
