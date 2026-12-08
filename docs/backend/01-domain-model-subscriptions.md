# Domain model — Subscriptions

Spec module: Subscriptions · Entities: **2** · Slice: **S10 Growth, content & subscriptions** · Owner: platform + company
Cross-refs: `open-decisions.md` (OD-01 open: pricing, plans, entitlements), `01-domain-model-finance.md`.

> Policy status: subscription pricing, plan names, trial length and entitlements are **undecided**. The schema supports configuration; it does not seed prices or entitlements as policy.

```mermaid
erDiagram
    SubscriptionPlan ||--o{ CompanySubscription : chosen
    Company ||--o{ CompanySubscription : subscribes
    CompanySubscription ||--o{ PaymentGroup : billed_by
```

## SubscriptionPlan (`subscription_plans`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Code | varchar(40) | no | UQ | — | Stable key |
| NameAr / NameEn | varchar(150) | no | — | — | |
| DescriptionAr / DescriptionEn | text | yes | — | null | |
| Price | numeric(18,2) | no | — | — | Configured value; not seeded as policy |
| Currency | char(3) | no | — | `EGP` | |
| BillingPeriod | varchar(20) | no | — | `Monthly` | `Monthly`, `Yearly` |
| TrialDays | int | no | — | `0` | |
| Entitlements | jsonb | no | — | `{}` | Documented shape: `maxOffers`, `featuredSlots`, `commissionDiscountPercent`, `badges[]` |
| IsActive | boolean | no | IX | `false` | Activated only after pricing approval |
| SortOrder | int | no | — | `0` | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(code)`; checks `price >= 0`, `trial_days >= 0`, entitlements keys validated in handler.

Access: public reads active plans; Admin/Super Admin writes. No plan is hard-deleted; deactivate or archive.

## CompanySubscription (`company_subscriptions`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| CompanyId | uuid | no | FK→Company | — | |
| PlanId | uuid | no | FK→SubscriptionPlan | — | |
| Status | varchar(20) | no | IX | `Trialing` | `Trialing`, `Active`, `PastDue`, `Cancelled`, `Expired` |
| StartsAt | timestamptz | no | — | now | |
| CurrentPeriodStart | timestamptz | no | — | — | |
| CurrentPeriodEnd | timestamptz | no | — | — | |
| TrialEndsAt | timestamptz | yes | — | null | |
| CancelledAt | timestamptz | yes | — | null | |
| AutoRenew | boolean | no | — | `false` | |
| LastPaymentGroupId | uuid | yes | FK→PaymentGroup | null | |
| CreatedAt / UpdatedAt | timestamptz | no | — | — | |

Constraints: partial unique `(company_id)` where `status in ('Trialing','Active','PastDue')` (one live subscription); index `(status, current_period_end)`; check `current_period_end > current_period_start`.

Access: vendor reads own; Admin reads all and changes status; Super Admin for overrides. Billing is gated by OD-01; no charge is created until a plan is approved and a payment provider is configured.

## Module access matrix

| Entity | Anonymous | Customer | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| SubscriptionPlan | R active | R | R | R/W | R/W |
| CompanySubscription | — | — | R own | R/W status | R/W |

No entitlement is enforced until a plan is activated; when activated, entitlements are read from the snapshot/plan and validated server-side, never trusted from the client.
