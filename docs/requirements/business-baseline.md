# Business baseline — Souq Smart

Status: consolidated planning record. Explicit user selections are labeled confirmed; later rules chosen by the assistant under delegated discretion are implementation defaults, not validated commercial/legal policies.

## BA-01–09 | Confirmed direction
- Egypt first, then international expansion. B2C and B2B have equal priority; all smart system categories are supported in the launch scope.
- Hybrid marketplace: Souq Smart sells directly and approved vendors sell through the platform. Companies can self-register or be onboarded by admin. MVP then expand, with broad commercial capabilities at launch.
- Arabic and English UI with RTL/LTR, separate individual and business customer account types, guest browsing and registration required for purchasing.
- One vendor account per company, switching between buyer and seller roles with the same identity. Admin and Super Admin only for initial platform staff. New products need approval; installation may involve platform, vendors or independent providers subject to separate authorization. Shipping may be platform or vendor fulfilled.
- Nationwide shipping and installation according to provider coverage. All price ranges and quality-reviewed brands. Compete on price, variety, vendors, quotation and integrated solutions.
- All revenue streams targeted: direct sales, sales/quotation commissions, installation, shipping, B2B, promoted products, featured companies, advertising and paid advanced consultation. Subscription policy remains undecided despite preliminary free/paid selection.
- Vendor pricing subject to admin review. One shared product with multiple seller offers; unified cart and parent/vendor sub-orders. Default and vendor/category commission overrides. Support platform and direct vendor collection, online payment, COD and bank transfer, flexible settlement. Free quotation requests; advanced consultation paid; send to one, multiple or all eligible companies; payment per accepted offer; offers private to customer, owning vendor and authorized admin.

## BA-10 | BR-01–03 confirmed user choices
### BR-01 Accounts
Email/password, Google login, mandatory email verification, optional phone verification; guest cart merges after sign-in; quotation requires registration before starting. Business buyer automatically activated after verification, optional commercial verification. Vendor document requirements configurable by company type; vendor account blocked until approval except controlled onboarding/status/revision access. Admin and Super Admin 2FA required. Deactivation only as MVP UI policy, subject to lawful data rights. No demo accounts. Minors only with an approved guardian-consent and supervision policy; legal validation is a launch gate.

### BR-02 Vendor management
Multiple company types; vendor account sales only by default; installation requires separate provider approval (delegated reconciliation). Existing approved brands or new brand request. General profile edits direct, legal edits reviewed. One address per company for MVP. Admin suspension and vendor self-pause; rejection with reason and resubmission. Additional verification badges. Public profile only after company approval and profile review. Platform messaging plus approved contact details.

### BR-03 Catalog
Admin manages categories/attributes; vendors can request additions. Existing product offer publishes directly for approved vendor. Shared specifications and primary images require review; price/stock direct updates. Out-of-stock products visible with alert subscription. Default seller highest-rated eligible seller. Automated advanced compatibility checks with verified rules and Unknown when evidence is insufficient. One price for personal and business buyers. Arabic and English product data required before publication; compare both products and seller offers. Individual entry and Excel/CSV bulk import. Images required, video/3D optional.

## BR-04–16 | Delegated implementation defaults
| Package | Baseline rules |
|---|---|
| BR-04 Pricing & commissions | Company+category > company > category > default; single effective rule; percentage/fixed/combined; product amount after discount before tax/shipping with funding recorded; independent service/quotation rules; price review and suspension; EGP; fixed-precision money; preserve financial snapshots and effective dates; record direct-sales costs. |
| BR-05 Cart & checkout | Unified cart, merge and revalidate, selectable seller, temporary stock reservation (15 minutes initial configurable assumption), coupons and shipping validation, registration required, final totals shown, warn on confirmed incompatibility, idempotent retry. |
| BR-06 Orders | Parent order + vendor orders; independent tracking and partial fulfillment/cancellation; order and price snapshots; audit transitions; preserve prior obligations on vendor suspension. Separate payment, shipping, return and installation states. |
| BR-07 Payments & settlements | Online/COD/bank transfer; proof review; provider adapters and authenticated callbacks; payment groups where required; prevent duplicate effects; auditable ledger, reconciliation, partial quotation payments and refunds. Mixed collection depends on provider agreements. |
| BR-08 Quotations | Draft, property/room/device configuration, optional brands, recipient selection, compatibility check, offers with expiry and revisions, private comparison, one accepted offer per request, idempotent order conversion, PDF export, cancellation before acceptance. |
| BR-09 Installation | Platform or separately approved provider; coverage, scheduling, assignment, progress, completion, ratings and service warranty. |
| BR-10 Shipping | All governorates subject to actual coverage; vendor/platform/carrier; rates, estimates, tracking, multiple shipments, failed delivery and proof of delivery. |
| BR-11 Returns/warranty | Partial returns, reasons/evidence, review, refunds, reverse relevant commission, inspect before stock restoration, warranty and disputes. Legal durations/conditions pending. |
| BR-12 Promotions | Fixed/percentage discounts, scoped and scheduled coupons, one coupon by default, limits, funding attribution, server-calculated totals. |
| BR-13 Subscriptions/ads | Configurable plans gated until approved; promoted products/companies, ad placement, explicit sponsored labels, scheduling and reporting. No invented subscription prices. |
| BR-14 Reviews/support | Verified transaction reviews, 1–5 stars, moderation, vendor reply, tickets, messages, notifications. Seller tie-break: number of verified ratings then price; unrated fallback price/availability. |
| BR-15 Administration | Super Admin controls staff; admin 2FA, approval, business/content settings, financial permission, audit logs, analytics, export, feature flags, ownership isolation. |
| BR-16 Localization | Arabic/English, RTL/LTR, EGP, Egypt geography, localized SEO and notifications; no premature international complexity. |

## BA-11–13 | Scope and viability
Launch target includes catalog, compatibility, orders, finance, quotation, vendor/admin portals, shipping/installation, returns, marketing, paid consultation, content and premium bilingual UX. Subscription activation is pending. Native apps, real-time property 3D, international operations and advanced BI are future scope. This is a broad launch target, not an estimate of delivery time or budget.

Market and competitor hypotheses require primary validation. No financial feasibility result, confirmed market share, legal advice or tested provider compatibility is asserted. Key risks: scope creep, financial integration, catalog quality, compatibility accuracy, security, supplier operations and animation performance. Use staged releases, tested contracts, verified evidence, audit logs and feature gates.
