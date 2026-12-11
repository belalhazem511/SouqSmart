# Phase 4 — Slice dependency graph

Status: **plan** · Date: 2026-12-08 · Companion: `04-implementation-slices.md`

This document explains **why** the slice order is what it is, and where work can run in parallel. It records only real couplings — a dependency exists when a slice needs a **table**, a **policy**, or a **runtime** that another slice creates.

---

## 1. The graph

```mermaid
flowchart LR
    S1["S1 Identity & platform<br/>12 entities · 20 routes"]
    S2["S2 Companies<br/>7 entities · 11 routes"]
    S3["S3 Catalog core<br/>8 entities · 10 routes"]
    S4["S4 Catalog governance<br/>6 entities · 11 routes"]
    S5["S5 Offers & inventory<br/>6 entities · 9 routes"]
    S6["S6 Cart, wishlist, coupons<br/>5 entities · 10 routes"]
    S7["S7 Checkout, orders, fulfilment<br/>9 entities · 12 routes"]
    S8["S8 Payments & finance<br/>4 entities · 11 routes"]
    S9["S9 Quotations<br/>8 entities · 16 routes"]
    S10["S10 Installation & consultation<br/>4 entities · 8 routes"]
    S11["S11 After-sales & support<br/>7 entities · 14 routes"]
    S12["S12 Marketing & subscriptions<br/>5 entities · 10 routes"]
    S13["S13 Admin oversight<br/>0 entities · 8 routes"]

    S1 --> S2
    S1 --> S3
    S1 --> S6
    S2 --> S4
    S3 --> S4
    S3 --> S5
    S2 --> S5
    S4 --> S5
    S5 --> S6
    S5 --> S7
    S6 --> S7
    S2 --> S7
    S7 --> S8
    S7 --> S10
    S7 --> S12
    S8 --> S9
    S8 --> S11
    S9 --> S13
    S11 --> S13
    S10 --> S13
    S12 --> S13
```

Reading the graph: an arrow means "must exist first". `S1 → S6` is drawn because coupons and carts need identity; `S1 → S13` is implied through S11/S12 and skipped for readability.

**Critical path:** `S1 → S2 → S4 → S5 → S6 → S7 → S8 → S9/S11 → S13` (9 slices deep). Every other edge is shorter.

---

## 2. Every edge, with its reason

| Edge | Type | Concrete reason | What breaks without it |
|---|---|---|---|
| S1 → S2 | table | `CompanyMembership.UserId` FK → `UserAccount`; `Company.CreatedBy` → `UserAccount` | the company tables cannot be created (FK to a missing table) |
| S1 → S3 | table + policy | `Product.CreatedBy`, `ProductMedia.FileId` → `FileAsset`; admin/product reads need the authorization context | table creation fails; no route can be authorized |
| S1 → S6 | table | `Cart.UserId`, `Coupon.CreatedBy` | cart tables fail |
| S2 → S4 | table | `BrandRequest.CompanyId`, `CategoryRequest.CompanyId`, `ProductReviewRequest.CompanyId` | vendor submissions cannot be company-scoped (and INV-02 becomes unenforceable) |
| S3 → S4 | table | review requests reference `Product`; `CompatibilityRule` references `ProductVariant` | governance tables fail |
| S2 → S5 | table + policy | `SellerOffer.CompanyId`, `Inventory` per offer, selling-pause flag | offers cannot be owned; suspension cannot hide them |
| S3 → S5 | table | `SellerOffer.VariantId` → `ProductVariant`; `StockAlert.ProductId` | offers fail |
| S4 → S5 | policy | INV-15: an offer may not be published for a product that never passed review | the publish guard has nothing to read |
| S5 → S6 | table + rule | `CartItem.OfferId`, cart price/availability from offers; INV-24 needs offer status | cart lines cannot exist |
| S5 → S7 | table + rule | `InventoryReservation`, INV-16/17; checkout reserves stock | checkout would oversell by design |
| S6 → S7 | table | `Order` is created **from** a cart; `Cart → Converted`; coupon redemption writes `CouponUsage` | no source of lines; INV-21 (guest never orders) is unenforceable |
| S2 → S7 | table | `ShippingRate.ServiceAreaId`; vendor order split by `Company` | no shipping options; no per-vendor split |
| S7 → S8 | table | `PaymentGroup` is created by checkout; `Refund.PaymentId` | a payment cannot reference an order that does not exist |
| S7 → S9 | table + runtime | accept-offer creates an `Order` and reserves stock (INV-53) | conversion has no order to create |
| S8 → S9 | runtime | the created order returns `paymentGroupId` and instructions | accept-offer would return an order that cannot be paid |
| S7 → S10 | table | `InstallationRequest.OrderItemId`; installation needs **delivered** items | no eligibility check possible |
| S7 → S11 | table | `ReturnRequest.OrderItemId`, `Review.OrderItemId` (INV-63) | returns/reviews have nothing to verify against |
| S8 → S11 | table | `ReturnRequest` refund → `Refund`; inspection gates refund (INV-61) | the refund cannot be created |
| S7 → S12 | table | `Promotion.CompanyId`, `CompanySubscription` billing → `PaymentGroup` | promotions/subscription payments fail |
| S9, S10, S11, S12 → S13 | read model | the dashboard and lists aggregate those tables | the admin pages would be empty or broken |

**No edge is "architectural taste".** Every row names a column, an invariant or a route that would be wrong if the order were reversed.

---

## 3. The couplings the architecture forces (called out explicitly)

1. **S1 before every authorized route.** ADR-04/ADR-09 put authentication and the permission catalogue in the first slice. A route shipped before S1 would have no caller identity and would have to be reopened later — the cheapest way to ship an insecure endpoint by accident.
2. **S2 before S5, not only before S4.** `SellerOffer` is company-owned; without `CompanyMembership` there is no way to decide **which** company is selling (INV-03). A "temporary" `companyId` in the request body is exactly the bug INV-03 forbids.
3. **S4 before S5.** INV-15 (no publish without an approved review) is a *policy* dependency: the offer route reads the latest approved review revision. Shipping offers first means shipping a publish path that bypasses review and then retrofitting the guard — the expensive direction.
4. **S5 before S7 (reservations before the expiry job).** The expiry job in S7 can only be tested against reservations created by checkout in the same slice; the *table and index* (S5, A-8) must exist first.
5. **S7 before S8.** `PaymentGroup` is a checkout artefact. Payments without orders would need a placeholder order — the wrong model.
6. **S7 before S9.** Quotation acceptance is a second order-creation path; it must reuse the same pricing, snapshot and reservation machinery. Building it first would duplicate that machinery, and the duplication would then diverge (INV-53).
7. **S8 before S11.** A return whose refund cannot be issued is a dead end; the acceptance criterion for S11 depends on `Refund`.

---

## 4. Parallel work

```mermaid
flowchart TB
    subgraph Track1["Track 1 (backend, serial)"]
        A1["S1"] --> A2["S2"] --> A4["S4"] --> A5["S5"] --> A6["S6"] --> A7["S7"] --> A8["S8"]
    end
    subgraph Track2["Track 2 (after S1)"]
        B3["S3 Catalog core"]
    end
    subgraph Track3["Track 3 (after S8)"]
        C9["S9 Quotations"]
        C10["S10 Installation"]
        C11["S11 After-sales"]
        C12["S12 Marketing"]
    end
    A2 --> A4
    B3 --> A4
    A8 --> C9
    A7 --> C10
    A8 --> C11
    A7 --> C12
```

| Parallel window | Slices | Why it is safe | Shared resources to watch |
|---|---|---|---|
| After S1 | **S2 and S3** | catalog has no `CompanyId`; the only shared entity is `FileAsset` (read-only use) | `FileAsset`, the permission catalogue, the OpenAPI artifact |
| After S7 | **S10 and S12** | installation reads order items; marketing reads company + payment group; neither writes the other's tables | `Order`, `PaymentGroup`, `Company` |
| After S8 | **S9 and S11** | independent tables; both depend on finance | `Refund`, `Order` |
| Frontend track | storefront against S3/S6/S7 as they land | routes are contract-frozen in Phase 2 | generated client must be regenerated per slice |

**Not parallelisable:** S2 and S4 (vendor submissions need companies), S5 and S6 (cart lines need offers), S7 and S8 (a payment needs an order), S7 and S9 (conversion needs order creation).

---

## 5. Contract-to-slice coverage

| Phase 2 module | Routes | Slices |
|---|---:|---|
| Authentication & accounts | 14 | S1 |
| Catalog & products | 13 | S3 (10) + S4 (compatibility) + S5 (`offers`, `stock-alerts`) |
| Companies | 11 | S2 (7) + S3 (`:id/products`) + S4 (brand/category requests) + S5 (selling-status) + S11 (`:id/reviews`) |
| Vendor products & inventory | 11 | S4 (5) + S5 (6) |
| Cart & checkout | 10 | S6 (7) + S7 (3) |
| Orders & payments | 15 | S7 (7) + S8 (5) + S13 (`/admin/orders`) |
| Quotations | 16 | S9 |
| Shipping, installation & consultation | 10 | S7 (2 shipping) + S10 (8) |
| Customer services | 21 | S1 (6) + S6 (3) + S11 (9) + S8 (invoices) + S9 — see note |
| Marketing & subscriptions | 10 | S12 |
| Admin operations | 19 | S2 (5) + S4 (3) + S8 (3) + S13 (8) |

Note on customer services: the group mixes addresses (S1), wishlist (S6), returns/warranties/reviews/support (S11) and invoices under orders (S8). This is why slices — not URL groups — own routes.

**Sum check:** 14 + 13 + 11 + 11 + 10 + 15 + 16 + 10 + 21 + 10 + 19 = 150, distributed without loss or duplication (each route appears once in `04-implementation-slices.md`).

---

## 6. What would change the graph

| Change | Effect |
|---|---|
| Accepting PA-55…PA-57 (file upload) | none on order; it joins S1 and unblocks every `fileAssetId` field |
| Accepting PA-03 / PA-15…PA-20 / PA-22 / PA-25…PA-29 / PA-30…PA-35 / PA-36…PA-41 / PA-42…PA-46 | none on order; each joins its marked slice and removes a dead end |
| Choosing a payment provider (OD-03) | S8 gains an adapter; no new slice |
| Enabling subscriptions (OD-01) | S12 gains billing behaviour that already depends on S8 |
| Normalising variant attributes (OD-44) | S3 migration changes shape; S5 filtering follows — **the only change that would force an earlier migration to be revised** |
| Splitting S7 (orders vs fulfilment) | possible, at the cost of a shipment-less vendor status route; not recommended |

A new ADR is required for any row in this table that changes a Phase 3 decision. None does today.

## 7. Phase 5 delta — accepted routes

The 33 accepted former proposals (`05-decision-resolution.md` §6) attach to existing edges and add **no new dependency**:

| Slice | Accepted routes | Edge it uses | New dependency? |
|---|---|---|---|
| S2 | PA-03, PA-55…PA-57 | S1 (session) + S2 (`Company`, `FileAsset`) | no — `FileAsset` already in S1's migration |
| S4 | PA-15…PA-20 | S2 (`BrandRequest`/`CategoryRequest` created there) | no |
| S7 | PA-25…PA-29 | S7 (`Shipment`, `VendorOrder`) | no |
| S8 | PA-36…PA-41 | S7 (`Payment`) | no |
| S9 | PA-22 | S9 (`QuotationRecipient`) | no |
| S10 | PA-30…PA-35 | S10 (`InstallationRequest`) | no |
| S11 | PA-42…PA-46 | S8 (`Refund`) | no — already an edge |

Coverage after the delta: 150 baseline routes (module sum above, unchanged) + 33 accepted = **183 official routes**. S1 still owns 20.
