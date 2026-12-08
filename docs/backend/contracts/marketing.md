# Contract — Marketing & subscriptions (10 routes)

Owner modules: `01-domain-model-marketing.md`, `01-domain-model-subscriptions.md`.

Entities: `Promotion`, `Coupon`, `CouponUsage`, `AdvertisingCampaign`, `SubscriptionPlan`, `CompanySubscription`, `Company`, `Order`, `Payment`, `Invoice`, `AuditLog`.

Most of this module is **feature-gated**: subscriptions (OD-01), campaigning (OD-02/OD-03) and promotional pricing policy are unapproved. The routes exist so the frontends can code against them; they return `403 FEATURE_DISABLED` until the owning flag is on, and every monetary field is `TBD` until policy is approved. **No price, discount or entitlement value is invented here.**

---

#### `GET /promotions`

| Field | Value |
|---|---|
| Purpose | List active promotions (public merchandising) |
| Access | `anonymous` |
| Request | query `placement?` (`HomeHero`\|`CategoryBanner`\|`ProductRail`\|`Checkout`), `categoryId?`, `companyId?`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<PromotionDto>` — `{ id, titleAr, titleEn, subtitleAr?, subtitleEn?, image: MediaDto?, placement, startsAt, endsAt, linkType: "Product"\|"Category"\|"Brand"\|"Company"\|"Url", linkTarget, couponCode? (only if public), priority }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `INVALID_FILTER`, `INVALID_SORT`, `FEATURE_DISABLED` (campaign-funded placements) |
| Page / sort / filter | offset default 20; sorted by `priority` desc then `startsAt`; no client sort parameter (merchandising order is curated) |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Promotion`, `Category`, `Company`, `Product`, `Coupon` (code visibility) |
| INV / RACE | INV-08 (only active, non-archived, in-window promotions) |

Notes: `couponCode` is exposed **only** when the coupon is marked `IsPublic` — a targeted coupon must never leak through a public merchandising route. Discount amounts are not returned: the title/link is the merchandising contract, and the actual discount is computed inside checkout (OD-32).

---

#### `GET /subscription-plans`

| Field | Value |
|---|---|
| Purpose | List available plans (if enabled) |
| Access | `anonymous` (public pricing page) |
| Request | none (bounded catalogue) |
| Response | `200 SubscriptionPlanDto[]` — `{ id, code, nameAr, nameEn, descriptionAr, descriptionEn, billingPeriod: "Monthly"\|"Quarterly"\|"Yearly", price: MoneyDto \| null, currency, trialDays?, entitlements: [{ key, limit?, descriptionAr, descriptionEn }], isPopular, isActive }` |
| Status codes | `200`, `403` |
| Error codes | `FEATURE_DISABLED` (subscriptions not enabled at launch — the default, OD-01) |
| Page / sort / filter | not paginated; sorted by `sortOrder`, then price |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `SubscriptionPlan` |
| INV / RACE | INV-08 |

Notes: `price` is `null` while pricing is unapproved — this is the one place where `null` is deliberate rather than an omission, so the UI can render "coming soon" instead of `0`. Entitlement keys are a **closed, documented set** (listing limits, badge, commission discount); a free-form key/value bag is rejected by design.

---

#### `GET /vendor/promotions`

| Field | Value |
|---|---|
| Purpose | List own promotions |
| Access | `vendor` (`owner`, `manager`) |
| Request | query `status?` (`Draft`\|`Scheduled`\|`Active`\|`Ended`\|`Archived`), `placement?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<VendorPromotionDto>` — `PromotionDto` + `{ status, approvalStatus, approvedAt?, rejectionReason?, coupon?: { code, usageCount, maxRedemptions? } }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `MEMBERSHIP_REQUIRED`, `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset, default `-startsAt`; sort `startsAt`, `endsAt`, `status` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `Promotion`, `Coupon`, `CouponUsage`, `Company` |
| INV / RACE | INV-02, INV-07 |

---

#### `POST /vendor/promotions`

| Field | Value |
|---|---|
| Purpose | Create promotion |
| Access | `vendor` (`owner`, `manager`) |
| Request | `CreatePromotionRequest` — `titleAr`, `titleEn`, `subtitleAr?`, `subtitleEn?`, `imageFileAssetId?`, `placement`, `startsAt`, `endsAt`, `linkType`, `linkTarget`, `coupon?: { code?, discountType: "Percentage"\|"Fixed", value, scope: "Product"\|"Category"\|"Vendor"\|"Order", scopeIds?: uuid[], minOrderAmount?, maxRedemptions?, perUserLimit?, isPublic }` |
| Response | `201 VendorPromotionDto` with `status: "Draft"` or `"PendingApproval"` (**placement-dependent**, see notes) |
| Status codes | `201`, `400`, `403`, `409`, `422` |
| Error codes | `VALIDATION_ERROR` (both languages, `endsAt > startsAt`, value ≤ 0, percentage > 100), `COMPANY_NOT_ACTIVE`, `SELLING_PAUSED`, `CONFLICT` (duplicate coupon code), `FEATURE_DISABLED` (paid placements / campaigns), `POLICY_TBD` (discount funding not approved, **OD-02**) |
| Page / sort / filter | n/a |
| Idempotency | Not keyed; a duplicate coupon `code` is a unique violation → `409` |
| Transitions | `Promotion`: `— → Draft`; `Coupon`: `— → Active`/`Inactive`; `PendingApproval` when the placement is home-page/curated |
| Entities touched | `Promotion`, `Coupon`, `Company`, `FileAsset`, `AuditLog` |
| INV / RACE | INV-14 family (value bounds), **RACE-08** (usage cap enforced at redemption, not here) |

Notes: **who funds a vendor discount** (vendor margin vs platform) is `TBD(OD-02)`; the route accepts the discount but must not compute the funding split. Coupon `code` is optional (auto-generated if absent) and unique platform-wide, case-insensitive. A coupon's `maxRedemptions`/`perUserLimit` are enforced at checkout with a conditional update (RACE-08) — creating the row here does not reserve usage.

---

#### `PATCH /vendor/promotions/:id`

| Field | Value |
|---|---|
| Purpose | Update promotion |
| Access | `vendor` (`owner`, `manager`) for its own |
| Request | any create field; `archive?: bool` (**the registry has no delete route** — this is the only way to retire a promotion) |
| Response | `200 VendorPromotionDto` + `ETag` |
| Status codes | `200`, `400`, `403`, `404`, `409`, `412`, `428` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `ILLEGAL_STATE_TRANSITION` (an `Active` promotion's discount scope cannot change — end it and create a new one), `CONCURRENCY_CONFLICT`, `PRECONDITION_REQUIRED` |
| Page / sort / filter | n/a |
| Idempotency | idempotent (`archive` especially) |
| Transitions | `Promotion`: `Draft → Scheduled/Active`, `Active → Ended`, any → `Archived` (via `archive`); `Coupon`: `Active → Inactive` on end |
| Entities touched | `Promotion`, `Coupon`, `AuditLog` |
| INV / RACE | INV-02; orders already discounted keep their snapshots (INV-32) |

Notes: ending a promotion **never** rewrites the discounts already applied to placed orders — those are `OrderItem.Discount` snapshots. Changing `scope`/`value` on a live promotion would silently alter what customers expect, hence `409`; the correct action is archive + create.

---

#### `GET /vendor/subscription`

| Field | Value |
|---|---|
| Purpose | View own subscription |
| Access | `vendor` (`owner`) |
| Request | none |
| Response | `200 CompanySubscriptionDto` — `{ id, plan: SubscriptionPlanDto, status: "Trialing"\|"Active"\|"PastDue"\|"Cancelled"\|"Expired", startedAt, currentPeriodEnd, cancelAtPeriodEnd, entitlementsUsage: [{ key, used, limit? }], invoices: InvoiceRefDto[] }` |
| Status codes | `200`, `401`, `403`, `404` |
| Error codes | `MEMBERSHIP_REQUIRED`, `NOT_FOUND` (no subscription exists), `FEATURE_DISABLED` (subscriptions off — returns `404` instead is **not** allowed: `403 FEATURE_DISABLED` keeps the surface honest) |
| Page / sort / filter | invoices inline (last 12) |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `CompanySubscription`, `SubscriptionPlan`, `Invoice`, `Payment` |
| INV / RACE | INV-02; entitlement enforcement points are **TBD(OD-01)** |

---

#### `POST /vendor/subscription`

| Field | Value |
|---|---|
| Purpose | Select a plan (when enabled) |
| Access | `vendor` (`owner`) |
| Request | `SelectSubscriptionRequest` — `planId`, `billingPeriod?`, `paymentMethod`, `acceptTerms: true` |
| Response | `201 CompanySubscriptionDto` + `paymentGroupId` when payment is required |
| Status codes | `201`, `400`, `403`, `409` |
| Error codes | `VALIDATION_ERROR`, `FEATURE_DISABLED`, `POLICY_TBD` (pricing unapproved), `CONFLICT` (an active subscription already exists → the route is for selection/upgrade with a documented proration rule, which is **TBD(OD-01)**), `PAYMENT_METHOD_UNAVAILABLE` |
| Page / sort / filter | n/a |
| Idempotency | **`Idempotency-Key` recommended** (it creates a payment group) |
| Transitions | `CompanySubscription`: `— → Trialing` or `— → Active`; a plan change creates a new period rather than mutating history |
| Entities touched | `CompanySubscription`, `SubscriptionPlan`, `PaymentGroup`, `Payment`, `Invoice`, `AuditLog` |
| INV / RACE | INV-40/INV-41 apply to the created payment; proration, trial and cancellation policy are `TBD(OD-01)` |

Notes: this route is the reason `FEATURE_DISABLED` exists in the error catalogue. It must not be implemented with a guessed price: if the plan's `price` is `null`, the answer is `403 POLICY_TBD`, not a free subscription.

---

#### `GET /vendor/campaigns`

| Field | Value |
|---|---|
| Purpose | List own advertising campaigns |
| Access | `vendor` (`owner`, `manager`) |
| Request | query `status?`, `placement?`, `createdFrom?`, `createdTo?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<CampaignDto>` — `{ id, name, status: "Draft"\|"PendingApproval"\|"Active"\|"Paused"\|"Ended"\|"Rejected", placement, startsAt, endsAt, budget?: MoneyDto, spend?: MoneyDto, impressions?, clicks?, ctr?, rejectionReason? }` |
| Status codes | `200`, `400`, `403` |
| Error codes | `MEMBERSHIP_REQUIRED`, `INVALID_FILTER`, `INVALID_SORT`, `FEATURE_DISABLED` |
| Page / sort / filter | offset, default `-createdAt`; sort `createdAt`, `startsAt`, `spend` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `AdvertisingCampaign`, `Company`, `Payment` (spend) |
| INV / RACE | INV-02, INV-07 |

---

#### `POST /vendor/campaigns`

| Field | Value |
|---|---|
| Purpose | Create advertising campaign |
| Access | `vendor` (`owner`) |
| Request | `CreateCampaignRequest` — `name`, `placement`, `startsAt`, `endsAt`, `budget: MoneyDto`, `targeting?: { categoryIds?, cityIds?, brandIds? }`, `creative: { headlineAr, headlineEn, bodyAr?, bodyEn?, imageFileAssetId, landingType, landingTarget }`, `billingModel: "Cpc"\|"Cpm"\|"Flat"` (**TBD(OD-02)**) |
| Response | `201 CampaignDto` with `status: "PendingApproval"` |
| Status codes | `201`, `400`, `403`, `409` |
| Error codes | `VALIDATION_ERROR`, `FEATURE_DISABLED` (campaigns off at launch), `POLICY_TBD` (billing model/pricing unapproved), `COMPANY_NOT_ACTIVE` |
| Page / sort / filter | n/a |
| Idempotency | Not keyed; duplicate names allowed (a campaign name is not an identifier) |
| Transitions | `AdvertisingCampaign`: `— → PendingApproval` (never straight to `Active` — paid placement is always reviewed) |
| Entities touched | `AdvertisingCampaign`, `Company`, `FileAsset`, `PaymentGroup` (budget hold — **TBD**), `AuditLog` |
| INV / RACE | INV-40 family for a budget payment; approval is `contracts/admin.md` |

Notes: budget reservation and spend accounting are **not** designed here — they depend on OD-02/OD-03 (provider, settlement, who funds discounts). Returning `403 FEATURE_DISABLED` is the correct behaviour until then; the shape exists for the frontend.

---

#### `PATCH /vendor/campaigns/:id`

| Field | Value |
|---|---|
| Purpose | Update campaign (pause, resume, edit draft creative) |
| Access | `vendor` (`owner`, `manager`) for its own |
| Request | `UpdateCampaignRequest` — `name?`, `status?: "Paused"\|"Active"` (resume requires approval), `endsAt?`, `budget?` (increase only), `creative?` |
| Response | `200 CampaignDto` + `ETag` |
| Status codes | `200`, `400`, `403`, `404`, `409`, `412` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND`, `ILLEGAL_STATE_TRANSITION` (edit after `Active` beyond budget increase/pause; resume of a `Rejected`), `CONCURRENCY_CONFLICT`, `PRECONDITION_REQUIRED` |
| Page / sort / filter | n/a |
| Idempotency | idempotent (`Paused` twice is a no-op) |
| Transitions | `AdvertisingCampaign`: `Active ↔ Paused`, `Draft → PendingApproval`, `PendingApproval → Draft` (withdraw), `Active → Ended` (schedule) |
| Entities touched | `AdvertisingCampaign`, `PaymentGroup`, `AuditLog` |
| INV / RACE | INV-02; budget changes must be additive (a decrease after spend is `409`) |

Notes: a resumed campaign keeps its approved creative; changing creative mid-flight requires re-approval (`409 ILLEGAL_STATE_TRANSITION` with `detail = "CREATIVE_CHANGE_REQUIRES_REVIEW"`). Impressions/clicks are `TBD` — no analytics pipeline is in scope for this phase.
