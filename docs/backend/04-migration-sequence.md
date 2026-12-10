# Phase 4 — Migration sequence

Status: **plan** · Date: 2026-12-08 · Companion: `04-implementation-slices.md`, `04-dependency-graph.md`

Planning baseline. Migrations 1–3 are now **implemented** (S1: 1–2, S2: 3); rows 4–13 are still plan only. The hosted database is not touched — every verification ran on a disposable PostgreSQL.

---

## 1. The starting point (verified, not assumed)

| Fact | Value |
|---|---|
| `SouqSmartDbContext` | exists, `OnModelCreating` applies configurations from the Infrastructure assembly, **no entity, no `DbSet<>`** |
| EF configurations | **0** |
| Migrations | **0**; no `Migrations/` folder exists |
| Hosted database | PostgreSQL with **no application tables and no `__EFMigrationsHistory`** (Phase 1 §6) |
| Target folder | `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Write/Migrations/` (AGENTS.md §3) |
| Tooling | `dotnet-ef` pinned in `apps/api/.config/dotnet-tools.json`; connection resolved by `DatabaseConnection.Resolve` |

Consequence: the **first** migration is a real schema creation, not a baseline. There is no "squash" step and no seed migration hidden inside it.

---

## 2. Rules for every migration

1. **One migration per slice**, named after the slice's schema concern, not the slice's number (`CatalogCore`, not `Slice3`).
2. **A migration only creates or alters tables its own slice owns** — plus, in exactly one case, adds a column to an earlier table when the foreign key target is created by the same migration (S2 adds `sessions.active_company_id`).
3. **No slice depends on a later slice's schema.** Enforced by the rule that a route ships only when every table it touches exists (`04-implementation-slices.md` §1).
4. **Forward-only in production, reversible in development.** Every migration must have a working `Down` that an empty database can follow in reverse order (proven in CI), but production applies forward only; a mistake is corrected by a new migration, never by a `Down` on live data.
5. **No data migration inside a schema migration** unless the slice owns the data. Backfills are separate, idempotent, and re-runnable.
6. **Destructive operations are forbidden** in a slice migration: no `DROP COLUMN`, no `DROP TABLE` on a table with rows, no narrowing a type. A rename is `add → backfill → switch reads → drop in a later migration`.
7. **Every migration is reviewed against its slice's invariants**: the constraints (unique, partial unique, check) that a slice's races depend on must be created **in that migration**, not "later".
8. **Idempotent scripts are not a substitute for migrations.** The repo has one path: `dotnet ef migrations add` / `database update`.

---

## 3. Sequence

| # | Migration | Slice | Creates | Key constraints created here |
|---|---|---|---|---|
| 1 | `InitialIdentityAndPlatform` | S1 | `user_accounts`, `roles`, `user_roles`, `sessions`, `verification_tokens`, `customer_profiles`, `business_profiles`, `addresses`, `audit_logs`, `system_settings`, `notifications`, `file_assets` | unique `lower(email)`, unique `phone` (partial), unique `token_hash` on session and token, unique `(user_id, role_id)`, FK `created_by`/`updated_by` |
| 2 | `CompaniesAndMembership` — **applied and verified** | S2 | `companies`, `company_types`, `company_documents`, `company_badges`, `service_areas`, `company_approval_reviews`, `company_memberships` **+ column `sessions.active_company_id`** | unique `slug`, partial unique `tax_registration_number` / `commercial_register_number`, unique `(company_id, user_id)` membership, **partial unique one active owner per company**, FK for the new session column |
| 3 | `CatalogCore` — **applied and verified** | S3 | `products`, `product_variants`, `product_media`, `brands`, `categories`, `attributes`, `category_attributes`, `attribute_values` | unique `sku`, partial unique `barcode`, **partial unique one default variant** and **one primary image**, unique `(parent_id, slug)` category, unique attribute `code`, `jsonb` `attributes` on variants, **GIN `jsonb_path_ops`** + `pg_trgm` indexes (ADR-12) |
| 4 | `CatalogGovernance` — **generated, reviewed, applied to the disposable database only** | S4 | `product_review_requests`, `brand_requests`, `category_requests`, `product_import_jobs`, `compatibility_rules`, `product_compatibility` | unique `(product_id, revision)`, unique `(source_product_id, target_product_id, effective_from)`, unique `(product_id, compatible_with_product_id)`, partial uniques `ux_brand_requests_pending_name` / `ux_category_requests_pending_name` (raw SQL: `lower(name_en)` while pending), partial unique `created_brand_id` / `created_category_id`, checks `ck_compatibility_rules_distinct`, `ck_compatibility_rules_published_evidence` (INV-18), `ck_product_compatibility_distinct`, `ck_product_import_jobs_counts` |
| 5 | `OffersInventoryAndReservations` | S5 | `seller_offers`, `inventories`, `inventory_transactions`, `inventory_reservations`, `stock_alerts`, `commission_rules` | **partial unique `(variant_id, company_id) WHERE archived_at IS NULL`**, check `price > 0`, `compare_at_price > price`, `min_order_quantity >= 1`, **check `quantity_reserved <= quantity_on_hand`** and both `>= 0`, **partial index `(expires_at) WHERE status='Active'`** (A-8) |
| 6 | `CartWishlistAndCoupons` | S6 | `carts`, `cart_items`, `wishlist_items`, `coupons`, `coupon_usages` | **check `user_id XOR guest_token_hash`**, partial unique active cart per user, unique `(cart_id, offer_id)`, check `quantity > 0`, unique coupon `code`, unique `(coupon_id, order_id)` usage |
| 7 | `OrdersAndFulfilment` | S7 | `orders`, `vendor_orders`, `order_items`, `order_status_history`, `payment_groups`, `payments`, `idempotency_records`, `shipments`, `shipping_rates` | order-number sequence + unique `order_number`/`vendor_order_number`, unique `(order_id, company_id)` vendor order, **partial unique one `Paid` group per order**, unique `(provider, provider_reference)`, unique `(scope, key_hash)` idempotency, check `grand_total` formula components `>= 0`, snapshot columns `NOT NULL` |
| 8 | `FinanceAndSettlements` | S8 | `financial_transactions`, `settlements`, `refunds`, `invoices` | unique `(company_id, period_start, period_end)` settlement, unique settlement `payment_reference`, unique refund provider reference, invoice number unique, checks on non-negative amounts |
| 9 | `Quotations` | S9 | `quotation_requests`, `property_types`, `room_types`, `quotation_rooms`, `quotation_items`, `quotation_recipients`, `quotation_offers`, `quotation_offer_items` | **partial unique `(quotation_request_id) WHERE status='Accepted'`**, unique `(request_id, company_id, version)`, unique `(request_id, company_id)` recipient, unique `converted_order_id` (partial) |
| 10 | `InstallationAndConsultation` | S10 | `service_providers`, `installation_requests`, `installation_appointments`, `consultation_requests` | unique provider contact identity, unique `(installation_request_id, scheduled_at)` appointment attempt, FK to `order_items` |
| 11 | `AfterSalesAndSupport` | S11 | `return_requests`, `return_items`, `warranties`, `reviews`, `support_tickets`, `conversations`, `messages` | **unique `(order_item_id)` review** (INV-63), unique `(return_request_id, order_item_id)`, check `quantity > 0`, FK ticket↔conversation |
| 12 | `MarketingSubscriptionsAndContent` | S12 | `promotions`, `advertising_campaigns`, `subscription_plans`, `company_subscriptions`, `content_sections` | unique plan `code`, unique content `key`, unique `(company_id, plan_id, started_at)` subscription period |
| — | *(none)* | S13 | — | read-only slice: **no migration** |

| 1b | `TwoFactorRecoveryCodes` | S1 (second) | `two_factor_recovery_codes` | unique `(user_id, code_hash)`, partial index `(user_id) WHERE consumed_at IS NULL`, FK to `user_accounts` with cascade |

**Totals:** 13 migrations, 82 tables (plus `sessions.active_company_id`), 0 seed migrations.

**Why S1 has a second migration (Phase 5.2).** The first migration was already applied to the disposable databases used for verification, so it is not rewritten. `TwoFactorRecoveryCodes` only adds a table and no column, so it applies cleanly on top and an empty database reaches the same schema in two steps. Rule 1 ("one migration per slice") is kept in spirit: the first migration is the slice's schema, the second is the security follow-up that closed PA-08/PA-09 and the recovery-code gap.

---

## 4. Ordering constraints that are not obvious

| Constraint | Why | What would break if ignored |
|---|---|---|
| `sessions.active_company_id` is added in migration 2, not 1 | the FK target `companies` does not exist in migration 1 | migration 1 fails to apply (FK to a missing relation) |
| `coupons` in migration 6, not 12 | `POST /cart/apply-coupon` (S6) reads it; `CouponUsage` references `orders`? **No** — `CouponUsage.OrderId` is nullable until S7 | keep `coupon_usages.order_id` nullable in migration 6, add the FK to `orders` in migration 7 |
| `payment_groups`/`payments` in migration 7, not 8 | checkout returns `paymentGroupId`; `Refund.PaymentId` (migration 8) needs the table | S8 migration would have a dangling FK |
| `commission_rules` in migration 5 | offer creation snapshots a commission rate; the read must exist before S7 prices an order | pricing would invent a rate |
| `idempotency_records` in migration 7 | checkout is the first route that requires a key | the first money path would ship without duplicate protection |
| `inventory_reservations` in migration 5 with the partial expiry index | the S7 expiry job scans that exact predicate | a full scan on a growing table |
| `reviews` in migration 11 but `GET /products/:id/reviews` ships in S11 | no product page dependency — the route appears when the data exists | the Phase 2 route would be served as an empty stub earlier |
| `refunds` in migration 8 before `return_requests` in migration 11 | S11's inspection gate creates a `Refund` | returns could not complete |

Each row above is a place where a naive "one migration per module" would fail.

---

## 5. Rollback posture per migration

| Migration | Production posture | Reason |
|---|---|---|
| 1 Identity | forward-only after first production apply | rows exist immediately (accounts); a `Down` would delete users |
| 1b Recovery codes | forward-only after apply | revoking a recovery set is a security action, never a rollback |
| 2 Companies | forward-only after apply | same |
| 3 Catalog core | forward-only after apply | media/attribute rows |
| 4 Catalog governance | forward-only after apply | review history is evidence |
| 5 Offers & inventory | forward-only after apply | **ledger rows**; rolling back loses stock history |
| 6 Cart, coupons | reversible **if** no coupon has been redeemed; otherwise forward-only | carts are disposable; coupons are not |
| 7 Orders & fulfilment | **forward-only, no exceptions** | orders, payments and snapshots are financial records (OD-21) |
| 8 Finance | **forward-only, no exceptions** | ledger, refunds, settlements, invoices |
| 9 Quotations | forward-only after the first conversion | an accepted offer and its order are linked |
| 10 Installations | reversible while no appointment exists | operational data, not financial |
| 11 After-sales & support | forward-only after the first refund-linked return | refunds + review eligibility history |
| 12 Marketing | reversible while no subscription period is active | plans/content are configuration-like |

"Forward-only" does not mean unreliable: it means a defect is corrected by a **new** migration (add nullable column → backfill → switch → drop later), which is also the only safe pattern under concurrent traffic.

Development and CI apply and reverse the full chain against an empty Testcontainers database on every build (ADR-12, OD-40), so a broken `Down` fails before release.

---

## 6. How the empty baseline becomes migration 1

1. S1 adds the 12 entity classes, 12 `IEntityTypeConfiguration<T>` classes in `Persistence/Configurations/`, and the `DbSet<>` properties.
2. `dotnet ef migrations add InitialIdentityAndPlatform -o Persistence/Write/Migrations` is run from `apps/api` (the folder the tooling expects).
3. The generated migration is reviewed by hand: naming (`snake_case`), precision, check constraints, partial indexes, and that **no table outside S1 appears**.
4. CI applies it to an empty PostgreSQL container, then reverses it, then re-applies — proving the baseline is clean.
5. Only then is the S1 slice considered mergeable. The hosted database is **not** migrated as part of the slice; applying migrations there is a separate, approved step.

There is deliberately **no** `AddInitialCreate` covering everything, and no seed data in migration 1 except reference rows for `Role` (A-9 adds `Staff`) and `CompanyType`, which are configuration-like and are inserted by an idempotent seed script, not by the migration.

---

## 7. Verification checklist per slice (before merge)

| Check | How |
|---|---|
| Migration count is exactly one | `dotnet ef migrations list` shows one new entry per slice |
| No later-slice table appears | grep the generated migration for the forbidden table names of later slices |
| Applies on empty DB | CI: `database update` from zero |
| Reverses | CI: `database update <previous>` while the rollback posture allows it |
| Constraints present | a test inserts a duplicate / a negative quantity and expects a constraint violation, not a handler check |
| No data loss | no `DropTable`, no `DropColumn`, no `AlterColumn` to a narrower type (CI diff check) |
| Snapshot columns are `NOT NULL` | order-item migration assertions |

---

## 8. What this document does not decide

- When a migration is applied to the hosted database (approval step, not scheduled here).
- Whether a later slice re-shapes an earlier table (only OD-44 normalisation is known to be able to; it would be a new migration, not an edit).
- Seeding beyond `Role`/`CompanyType` reference rows.
