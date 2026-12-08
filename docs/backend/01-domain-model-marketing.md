# Domain model — Marketing

Spec module: Marketing · Entities: **4** · Slice: **S6** (Promotion, Coupon, CouponUsage) and **S10** (AdvertisingCampaign)
Owner: platform + company (campaigns) · Cross-refs: `01-invariants-and-concurrency.md` (coupon limits), `01-domain-model-orders.md`.

```mermaid
erDiagram
    Promotion ||--o{ Coupon : issues
    Coupon ||--o{ CouponUsage : redeemed
    Order ||--o{ CouponUsage : applied_to
    UserAccount ||--o{ CouponUsage : uses
    Company ||--o{ AdvertisingCampaign : buys
```

> Policy status: discount funding, stacking and settlement treatment are open (OD-02). The model supports a simple, explicit rule set and defaults to **no stacking**.

## Promotion (`promotions`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| NameAr / NameEn | varchar(150) | no | — | — | |
| Type | varchar(20) | no | IX | — | `Percentage`, `FixedAmount`, `FreeShipping`, `Bundle` |
| Scope | varchar(20) | no | IX | `Order` | `Order`, `Product`, `Category`, `Brand`, `Company` |
| Value | numeric(18,2) | no | — | — | Percent (0–100) or amount |
| MaxDiscountAmount | numeric(18,2) | yes | — | null | Caps percentage discounts |
| MinOrderAmount | numeric(18,2) | no | — | `0` | |
| StartsAt | timestamptz | no | IX | — | |
| EndsAt | timestamptz | yes | — | null | |
| MaxUses | int | yes | — | null | Global cap |
| MaxUsesPerUser | int | yes | — | null | |
| Status | varchar(20) | no | IX | `Draft` | `Draft`, `Scheduled`, `Active`, `Paused`, `Expired`, `Archived` |
| Stackable | boolean | no | — | `false` | No stacking by default |
| CreatedBy | uuid | yes | FK→UserAccount | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: index `(status, starts_at, ends_at)`; checks `value >= 0`, percentage `<= 100`, `min_order_amount >= 0`.

Access: public reads active promotions (display); Admin/Super Admin write; a company may request a campaign but cannot activate a discount on another company's offers.

## Coupon (`coupons`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| PromotionId | uuid | no | FK→Promotion | — | |
| Code | varchar(40) | no | UQ | — | Uppercase, trimmed |
| Status | varchar(20) | no | IX | `Active` | `Active`, `Paused`, `Expired`, `Archived` |
| RedeemedCount | int | no | — | `0` | Atomic increment under concurrency |
| MaxRedemptions | int | yes | — | null | Global cap |
| MaxPerUser | int | yes | — | null | |
| ExpiresAt | timestamptz | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(code)`; index `(promotion_id, status)`; checks `redeemed_count >= 0`.

Access: customer validates/uses a code at checkout (no listing of all codes); Admin writes; vendor sees only coupons scoped to their offers.

## CouponUsage (`coupon_usages`)

Append-only redemption record; the unique `(coupon_id, order_id)` is the idempotency guard.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| CouponId | uuid | no | FK→Coupon | — | |
| UserAccountId | uuid | no | FK→UserAccount | — | |
| OrderId | uuid | no | FK→Order | — | |
| DiscountAmount | numeric(18,2) | no | — | — | Snapshot |
| UsedAt | timestamptz | no | — | now | |

Constraints: unique `(coupon_id, order_id)`; index `(coupon_id, user_account_id)`; check `discount_amount >= 0`.

Access: customer reads own; Admin reads all; no update/delete.

## AdvertisingCampaign (`advertising_campaigns`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Name | varchar(200) | no | — | — | |
| CompanyId | uuid | yes | FK→Company | null | Null = platform campaign |
| Placement | varchar(30) | no | IX | — | `HomeBanner`, `CategoryBanner`, `Search`, `ProductRail` |
| StartsAt | timestamptz | no | IX | — | |
| EndsAt | timestamptz | no | — | — | |
| Budget | numeric(18,2) | yes | — | null | |
| SpentAmount | numeric(18,2) | no | — | `0` | |
| Status | varchar(20) | no | IX | `Draft` | `Draft`, `Scheduled`, `Active`, `Paused`, `Ended`, `Archived` |
| CreativeFileId | uuid | yes | FK→FileAsset | null | |
| TargetUrl | varchar(500) | yes | — | null | Validated internal/external URL |
| CreatedBy | uuid | yes | FK→UserAccount | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: index `(placement, status, starts_at)`; check dates ordered and `spent_amount <= budget` when budget is set.

Access: public sees active creatives through the storefront read model; vendor reads own campaign; Admin writes/approves; Super Admin for budget changes.

## Module access matrix

| Entity | Anonymous | Customer | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| Promotion | R active | R | R own-scoped | R/W | R/W |
| Coupon | — | validate/use | R own-scoped | R/W | R/W |
| CouponUsage | — | R own | R own offers | R all | R all |
| AdvertisingCampaign | R creative | R | R/W own | R/W | R/W |

Concurrency: coupon redemption is capped by a conditional update on `Coupon.RedeemedCount` and a unique usage row, not by a read-then-write check.
