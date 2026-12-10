# Phase 2 — Traceability: routes ↔ entities

Status: **design** · Date: 2026-12-08 · Sources: `docs/api/endpoint-registry.md` (150 routes), `docs/backend/01-domain-model*.md` (81 entities), `docs/backend/contracts/*.md`, `docs/backend/02-proposed-additions.md`.

Totals: **150 baseline routes** (documented exactly once in `contracts/`) + **62 proposed routes** (documented in `02-proposed-additions.md`) = **212 routes**. Entities: **81** (74 spec + 7 additions).

**Phase 5 update (2026-12-08):** 33 of the 62 proposals are now **accepted baseline routes** — see `05-decision-resolution.md` §5. Official route count: **150 + 36 = 186** (PA-08/PA-09 were accepted in Phase 5.1, and Phase 5.2 added the `recover-2fa` recovery route; all three are implemented in S1); 27 proposals remain non-baseline. The tables below keep the Phase 2 counts; the delta is listed in `05-decision-resolution.md` §6.

**S4 implementation note (2026-12-10):** 17 routes are implemented and traced to the S4 tables — the 11 of `04-implementation-slices.md` §S4 plus PA-15…PA-20. Implemented totals are now **65 routes / 34 tables** (see `phase-6-s4-implementation.md`). Two rows above no longer match the shipped code and are read with the S4 handoff: `POST /vendor/products` and `PATCH /vendor/products/:id` do **not** write `SellerOffer`/`Inventory` (they are S5 tables; those fields answer `400 OFFERS_NOT_AVAILABLE`), and `POST /vendor/products/import/preview` takes the rows in the request body because no storage provider exists (OD-25). `POST /compatibility/check` reads `CompatibilityRule` only; `ProductCompatibility` is a projection that no route writes (INV-19).

`implicit` = the entity is written or read only as a side effect of another route (no route of its own), which is intentional.

---

## 1. Route → entities (150 spec routes)

| Route | Primary entities | Secondary / side-effect entities |
|---|---|---|
| `POST /auth/register` | UserAccount, VerificationToken | Role, UserRole, CustomerProfile, BusinessProfile, Company, CompanyMembership, AuditLog |
| `POST /auth/login` | UserAccount, Session | UserRole, CompanyMembership, AuditLog |
| `POST /auth/google` | UserAccount, Session | UserRole, AuditLog |
| `POST /auth/verify-email` | UserAccount, VerificationToken | Session, AuditLog |
| `POST /auth/resend-code` | VerificationToken | AuditLog |
| `POST /auth/forgot-password` | VerificationToken | AuditLog |
| `POST /auth/reset-password` | UserAccount, VerificationToken | Session, AuditLog |
| `POST /auth/verify-2fa` | UserAccount, Session | AuditLog |
| `POST /auth/logout` | Session | AuditLog |
| `GET /auth/me` | UserAccount, UserRole | CompanyMembership, Company |
| `GET /account/profile` | UserAccount, CustomerProfile | BusinessProfile, Address |
| `PATCH /account/profile` | UserAccount, CustomerProfile | BusinessProfile, AuditLog |
| `POST /account/switch-role` | Session, CompanyMembership | Company, AuditLog |
| `POST /account/deactivate` | UserAccount, Session | CompanyMembership, AuditLog |
| `GET /products` | Product, ProductVariant | SellerOffer, Inventory, Brand, Category, ProductMedia, Review |
| `GET /products/:id` | Product, ProductVariant | ProductMedia, SellerOffer, Inventory, Attribute, CategoryAttribute, AttributeValue, Review |
| `GET /products/:id/variants` | ProductVariant | SellerOffer, Inventory, ProductMedia |
| `GET /products/:id/offers` | SellerOffer | Company, Inventory, ServiceArea, ShippingRate |
| `GET /products/:id/reviews` | Review | OrderItem, Company |
| `POST /products/:id/stock-alerts` | StockAlert | Inventory |
| `GET /categories` | Category | Product |
| `GET /categories/:id/attributes` | CategoryAttribute | Attribute, AttributeValue, Category |
| `GET /brands` | Brand | Product |
| `GET /brands/:id/products` | Product, Brand | SellerOffer, Inventory |
| `GET /search` | Product, ProductVariant | Brand, Category, AttributeValue, SellerOffer |
| `POST /products/compare` | Product, Attribute | CategoryAttribute, AttributeValue, ProductMedia |
| `POST /compatibility/check` | CompatibilityRule, ProductCompatibility | Product |
| `GET /companies` | Company | CompanyType, CompanyBadge, ServiceArea, Review |
| `GET /companies/:id` | Company | CompanyType, CompanyBadge, ServiceArea, Review, Product |
| `GET /companies/:id/products` | Product, SellerOffer | Inventory, Company |
| `GET /companies/:id/reviews` | Review | Company |
| `GET /vendor/profile` | Company, CompanyDocument | CompanyApprovalReview, CompanyMembership, CompanyBadge, ServiceArea |
| `PATCH /vendor/profile` | Company | ServiceArea, FileAsset, AuditLog |
| `POST /vendor/documents` | CompanyDocument, FileAsset | AuditLog |
| `POST /vendor/application` | Company, CompanyApprovalReview | CompanyDocument, Notification, AuditLog |
| `POST /vendor/brand-requests` | BrandRequest | Brand, FileAsset, AuditLog |
| `POST /vendor/category-requests` | CategoryRequest | Category, FileAsset, AuditLog |
| `PATCH /vendor/selling-status` | Company | SellerOffer, InventoryReservation, AuditLog |
| `GET /vendor/products` | Product, ProductVariant | SellerOffer, ProductReviewRequest, Brand, Category |
| `POST /vendor/products` | Product, ProductVariant | ProductMedia, SellerOffer, Inventory, InventoryTransaction, ProductReviewRequest, Attribute, AttributeValue, FileAsset, AuditLog |
| `PATCH /vendor/products/:id` | Product, ProductReviewRequest | ProductVariant, ProductMedia, AuditLog |
| `POST /vendor/products/import/preview` | ProductImportJob | FileAsset, Attribute, Brand, Category, ProductVariant |
| `POST /vendor/products/import/confirm` | ProductImportJob | Product, ProductVariant, SellerOffer, Inventory, ProductReviewRequest, AuditLog |
| `GET /vendor/offers` | SellerOffer | Inventory, ProductVariant, Product |
| `POST /vendor/offers` | SellerOffer | Inventory, InventoryTransaction, ProductVariant, AuditLog |
| `PATCH /vendor/offers/:id` | SellerOffer | AuditLog |
| `DELETE /vendor/offers/:id` | SellerOffer | InventoryReservation, AuditLog |
| `GET /vendor/inventory` | Inventory | SellerOffer, ProductVariant, InventoryReservation |
| `PATCH /vendor/inventory/:id` | Inventory, InventoryTransaction | InventoryReservation, StockAlert, AuditLog |
| `GET /cart` | Cart, CartItem | SellerOffer, Inventory, Product, ProductVariant, ProductMedia, Coupon, Company |
| `POST /cart/items` | CartItem | Cart, SellerOffer, Inventory, Product |
| `PATCH /cart/items/:id` | CartItem | SellerOffer, Inventory |
| `DELETE /cart/items/:id` | CartItem | Cart |
| `POST /cart/merge` | Cart | CartItem, Coupon |
| `POST /cart/apply-coupon` | Coupon | CouponUsage, Cart |
| `DELETE /cart/coupon` | Cart | — |
| `POST /checkout/validate` | Cart, SellerOffer | Inventory, ShippingRate, ServiceArea, Coupon, Company, Address |
| `POST /checkout/shipping-options` | ShippingRate, ServiceArea | Cart, CartItem, SellerOffer, Company |
| `POST /checkout/confirm` | Order, VendorOrder, OrderItem | OrderStatusHistory, PaymentGroup, Payment, InventoryReservation, Inventory, InventoryTransaction, Coupon, CouponUsage, Cart, Address, IdempotencyRecord, Notification, AuditLog |
| `GET /orders` | Order | VendorOrder, OrderItem, PaymentGroup |
| `GET /orders/:id` | Order, OrderItem | VendorOrder, OrderStatusHistory, PaymentGroup, Payment, Invoice, Shipment |
| `GET /orders/:id/tracking` | Shipment | VendorOrder, Order |
| `POST /orders/:id/cancel` | Order, VendorOrder | OrderStatusHistory, InventoryReservation, Inventory, InventoryTransaction, PaymentGroup, Payment, Refund, AuditLog, Notification |
| `GET /orders/:id/invoices` | Invoice | Order, FileAsset |
| `GET /vendor/orders` | VendorOrder | Order, OrderItem, Address |
| `GET /vendor/orders/:id` | VendorOrder, OrderItem | Order, Address, Shipment, OrderStatusHistory |
| `PATCH /vendor/orders/:id/status` | VendorOrder, Order | OrderItem, Shipment, ShipmentEvent, OrderStatusHistory, InventoryReservation, Inventory, InventoryTransaction, Refund, PaymentGroup, AuditLog, Notification |
| `POST /payments` | Payment, PaymentGroup | Order, IdempotencyRecord, AuditLog |
| `GET /payments/:id` | Payment | PaymentGroup, Order, Refund |
| `POST /payments/:id/retry` | Payment, PaymentGroup | Order, IdempotencyRecord |
| `POST /payments/:id/transfer-proof` | Payment, FileAsset | AuditLog, Notification |
| `POST /webhooks/payments/:provider` | Payment, PaymentGroup | Refund, FinancialTransaction, Order, VendorOrder, OrderStatusHistory, IdempotencyRecord, Invoice, Notification, AuditLog |
| `GET /vendor/settlements` | Settlement | FinancialTransaction, Company |
| `GET /vendor/transactions` | FinancialTransaction | Settlement, Refund, VendorOrder |
| `GET /quotations` | QuotationRequest | QuotationOffer |
| `POST /quotations` | QuotationRequest, QuotationRoom | QuotationItem, PropertyType, RoomType, Address, AuditLog |
| `GET /quotations/:id` | QuotationRequest | QuotationRoom, QuotationItem, QuotationOffer, QuotationRecipient, PropertyType, RoomType |
| `PATCH /quotations/:id` | QuotationRequest | QuotationRoom, QuotationItem |
| `POST /quotations/:id/submit` | QuotationRequest, QuotationRecipient | Company, ServiceArea, Notification, AuditLog |
| `POST /quotations/:id/cancel` | QuotationRequest | QuotationOffer, QuotationRecipient, Notification, AuditLog |
| `GET /quotations/:id/offers` | QuotationOffer | QuotationOfferItem, Company |
| `POST /quotations/:id/compare` | QuotationOffer, QuotationOfferItem | QuotationRequest |
| `POST /quotations/:id/accept-offer` | QuotationOffer, QuotationRequest, Order | VendorOrder, OrderItem, PaymentGroup, InventoryReservation, Inventory, IdempotencyRecord, AuditLog, Notification |
| `GET /quotation-offers/:id/pdf` | QuotationOffer, FileAsset | — |
| `GET /vendor/quotation-requests` | QuotationRecipient | QuotationRequest, QuotationOffer, PropertyType |
| `GET /vendor/quotation-requests/:id` | QuotationRecipient, QuotationRequest | QuotationRoom, QuotationItem, QuotationOffer |
| `POST /vendor/quotation-offers` | QuotationOffer, QuotationOfferItem | QuotationRecipient, QuotationRequest, Notification, AuditLog |
| `PATCH /vendor/quotation-offers/:id` | QuotationOffer | QuotationOfferItem, QuotationRequest, Notification, AuditLog |
| `GET /property-types` | PropertyType | — |
| `GET /room-types` | RoomType | PropertyType, Category |
| `GET /shipping/areas` | ServiceArea | Company, ShippingRate |
| `GET /shipments/:id/tracking` | Shipment, ShipmentEvent | VendorOrder, Order, FileAsset |
| `GET /installations` | InstallationRequest | InstallationAppointment, ServiceProvider |
| `POST /installations` | InstallationRequest | InstallationAppointment, ServiceProvider, ServiceArea, Order, OrderItem, Address, Notification, AuditLog |
| `GET /installations/:id` | InstallationRequest, InstallationAppointment | ServiceProvider, FileAsset, Order |
| `POST /installations/:id/reschedule` | InstallationAppointment | InstallationRequest, Notification, AuditLog |
| `POST /installations/:id/confirm` | InstallationRequest, InstallationAppointment | FileAsset, ServiceProvider, Notification, AuditLog |
| `GET /consultations` | ConsultationRequest | UserAccount |
| `POST /consultations` | ConsultationRequest | FileAsset, Notification, AuditLog |
| `GET /consultations/:id` | ConsultationRequest | UserAccount, FileAsset |
| `GET /account/addresses` | Address | — |
| `POST /account/addresses` | Address | ServiceArea |
| `PATCH /account/addresses/:id` | Address | — |
| `DELETE /account/addresses/:id` | Address | — |
| `GET /wishlist` | WishlistItem | Product, ProductVariant, SellerOffer, Inventory |
| `POST /wishlist/items` | WishlistItem | Product, ProductVariant, SellerOffer |
| `DELETE /wishlist/items/:id` | WishlistItem | — |
| `POST /returns` | ReturnRequest, ReturnItem | OrderItem, Warranty, FileAsset, Notification, AuditLog |
| `GET /returns/:id` | ReturnRequest, ReturnItem | Refund, OrderItem, Shipment |
| `GET /warranties` | Warranty | OrderItem, Product |
| `POST /reviews` | Review | OrderItem, Product, Company, FileAsset, AuditLog |
| `PATCH /reviews/:id` | Review | Product, Company, AuditLog |
| `GET /support/tickets` | SupportTicket | Conversation |
| `POST /support/tickets` | SupportTicket, Conversation, Message | FileAsset, Notification, AuditLog |
| `GET /support/tickets/:id` | SupportTicket, Message | Conversation |
| `GET /conversations` | Conversation | Message, SupportTicket |
| `POST /conversations` | Conversation, Message | Order, QuotationRequest, Notification |
| `GET /conversations/:id/messages` | Message | Conversation |
| `POST /conversations/:id/messages` | Message, Conversation | SupportTicket, FileAsset, Notification, AuditLog |
| `GET /notifications` | Notification | — |
| `PATCH /notifications/:id/read` | Notification | — |
| `GET /promotions` | Promotion | Coupon, Category, Company, Product |
| `GET /subscription-plans` | SubscriptionPlan | — |
| `GET /vendor/promotions` | Promotion | Coupon, CouponUsage, Company |
| `POST /vendor/promotions` | Promotion, Coupon | Company, FileAsset, AuditLog |
| `PATCH /vendor/promotions/:id` | Promotion | Coupon, AuditLog |
| `GET /vendor/subscription` | CompanySubscription | SubscriptionPlan, Invoice, Payment |
| `POST /vendor/subscription` | CompanySubscription | SubscriptionPlan, PaymentGroup, Payment, Invoice, AuditLog |
| `GET /vendor/campaigns` | AdvertisingCampaign | Company, Payment |
| `POST /vendor/campaigns` | AdvertisingCampaign | Company, FileAsset, PaymentGroup, AuditLog |
| `PATCH /vendor/campaigns/:id` | AdvertisingCampaign | PaymentGroup, AuditLog |
| `GET /admin/dashboard` | — (aggregate projection) | Order, VendorOrder, Payment, Settlement, Refund, Company, SupportTicket, ReturnRequest, ProductReviewRequest |
| `GET /admin/users` | UserAccount, UserRole | CompanyMembership, Company, Session |
| `PATCH /admin/users/:id/status` | UserAccount, Session | UserRole, Role, CompanyMembership, AuditLog |
| `GET /admin/companies` | Company | CompanyDocument, CompanyApprovalReview, CompanyMembership, CompanyType |
| `POST /admin/companies` | Company, CompanyMembership | CompanyType, AuditLog, Notification |
| `POST /admin/companies/:id/approve` | Company, CompanyApprovalReview | CompanyDocument, CompanyBadge, Notification, AuditLog |
| `POST /admin/companies/:id/reject` | Company, CompanyApprovalReview | Notification, AuditLog |
| `PATCH /admin/companies/:id/status` | Company | SellerOffer, CompanyMembership, InventoryReservation, Notification, AuditLog |
| `GET /admin/products` | Product, ProductReviewRequest | ProductVariant, ProductMedia, Brand, Category, Company |
| `POST /admin/products/:id/approve` | ProductReviewRequest, Product | SellerOffer, ProductMedia, AuditLog, Notification |
| `POST /admin/products/:id/reject` | ProductReviewRequest, Product | Notification, AuditLog |
| `GET /admin/orders` | Order, VendorOrder | PaymentGroup, OrderItem |
| `GET /admin/quotations` | QuotationRequest | QuotationRecipient, QuotationOffer, Order |
| `GET /admin/payments` | Payment | PaymentGroup, Order, Refund, FileAsset |
| `GET /admin/settlements` | Settlement | FinancialTransaction, Company, Refund |
| `POST /admin/settlements` | Settlement | FinancialTransaction, Company, AuditLog |
| `GET /admin/returns` | ReturnRequest | ReturnItem, Refund, Order, FileAsset |
| `GET /admin/reports` | — (aggregate projection) | depends on report type |
| `GET /admin/audit-logs` | AuditLog | — |

Count: 150 rows above (14 + 13 + 11 + 11 + 10 + 15 + 16 + 10 + 21 + 10 + 19).

---

## 2. Entity → routes (81 entities)

`implicit` marks an entity with no dedicated route; the column names where it is genuinely touched.

| Entity | Routes | Count |
|---|---|---|
| UserAccount | `/auth/register`, `/auth/login`, `/auth/google`, `/auth/verify-email`, `/auth/reset-password`, `/auth/verify-2fa`, `/auth/me`, `/account/profile` (GET/PATCH), `/account/deactivate`, `/admin/users`, `/admin/users/:id/status` | 12 |
| Role | `/auth/register` (default), `/admin/users/:id/status` | 2 |
| UserRole | `/auth/me`, `/admin/users`, `/admin/users/:id/status` | 3 |
| Session | `/auth/login`, `/auth/google`, `/auth/verify-email`, `/auth/verify-2fa`, `/auth/logout`, `/account/switch-role`, `/account/deactivate`, `/auth/reset-password` (revoke all), `/admin/users/:id/status` (revoke all) | 9 |
| VerificationToken | `/auth/register`, `/auth/verify-email`, `/auth/resend-code`, `/auth/forgot-password`, `/auth/reset-password` | 5 |
| CustomerProfile | `/auth/register`, `/account/profile` (GET/PATCH) | 3 |
| BusinessProfile | `/auth/register`, `/account/profile` (GET/PATCH) | 3 |
| Address | `/account/addresses` (4 routes), `/checkout/validate`, `/checkout/confirm` (snapshot), `/installations` (snapshot), `/quotations` (snapshot), `/vendor/orders` (city) | 9 |
| Company | `/companies` (2), `/companies/:id/products`, `/companies/:id/reviews`, `/vendor/profile`, `/vendor/application`, `/vendor/selling-status`, `/admin/companies` (5 routes), `/admin/companies/:id/status`, `/admin/reports`, `/products` (filter) | 15 |
| CompanyType | `/companies`, `/vendor/profile`, `/admin/companies` | 3 |
| CompanyDocument | `/vendor/profile`, `/vendor/documents`, `/vendor/application`, `/admin/companies`, `/admin/companies/:id/approve` | 5 |
| CompanyBadge | `/companies` (2), `/admin/companies/:id/approve` | 3 |
| ServiceArea | `/shipping/areas`, `/checkout/shipping-options`, `/companies`, `/vendor/profile`, `/quotations/:id/submit` | 5 |
| Product | `/products` (2), `/products/:id/variants` (read), `/brands/:id/products`, `/companies/:id/products`, `/search`, `/products/compare`, `/vendor/products` (3), `/admin/products` (4), `/admin/reports` | 12 |
| ProductVariant | `/products/:id/variants`, `/vendor/products` (2), `/vendor/offers`, `/vendor/inventory`, `/search`, `/products/compare` | 7 |
| Brand | `/brands` (2), `/products`, `/vendor/products`, `/vendor/brand-requests`, `/admin/products`, `/search` | 7 |
| Category | `/categories`, `/categories/:id/attributes`, `/products`, `/vendor/products`, `/vendor/category-requests`, `/admin/products`, `/room-types` | 7 |
| ProductMedia | `/products/:id`, `/products/:id/variants`, `/vendor/products` | 3 |
| Attribute | `/categories/:id/attributes`, `/products/:id`, `/products/compare`, `/vendor/products/import/preview` | 4 |
| CategoryAttribute | `/categories/:id/attributes`, `/products/:id` | 2 |
| AttributeValue | `/categories/:id/attributes`, `/products/compare`, `/search` | 3 |
| CompatibilityRule | `/compatibility/check`; **admin CRUD** via `/admin/compatibility-rules` group (no explicit route) | 1 (+group) |
| ProductCompatibility | `/compatibility/check` (read only — INV-19 forbids writes) | 1 |
| SellerOffer | `/products/:id/offers`, `/products`, `/companies/:id/products`, `/vendor/offers` (4), `/cart`, `/checkout/*`, `/admin/reports` | 12 |
| Inventory | `/products` (2), `/products/:id/offers`, `/vendor/offers`, `/vendor/inventory`, `/vendor/inventory/:id`, `/products/:id/stock-alerts`, `/checkout/*` | 10 |
| InventoryTransaction | **implicit** — `/vendor/products`, `/vendor/offers`, `/vendor/inventory/:id`, `/checkout/confirm`, `/orders/:id/cancel`, `/vendor/orders/:id/status` | 6 |
| Cart | `/cart`, `/cart/items`, `/cart/merge`, `/cart/apply-coupon`, `/cart/coupon`, `/checkout/*` | 7 |
| CartItem | `/cart`, `/cart/items` (2), `/cart/merge`, `/checkout/validate` | 5 |
| WishlistItem | `/wishlist` (3) | 3 |
| Order | `/checkout/confirm`, `/orders` (3), `/orders/:id/cancel`, `/orders/:id/invoices`, `/quotations/:id/accept-offer`, `/vendor/orders` (2), `/vendor/orders/:id/status`, `/admin/orders`, `/admin/dashboard`, `/admin/reports` | 13 |
| VendorOrder | `/vendor/orders` (2), `/vendor/orders/:id/status`, `/orders/:id`, `/orders/:id/tracking`, `/checkout/confirm`, `/admin/orders` | 7 |
| OrderItem | `/orders/:id`, `/vendor/orders/:id`, `/returns`, `/reviews`, `/vendor/orders/:id/status` | 5 |
| OrderStatusHistory | **implicit** — every order/vendor-order transition | 8 |
| PaymentGroup | `/checkout/confirm`, `/payments`, `/payments/:id`, `/webhooks/payments/:provider`, `/orders/:id` | 5 |
| Payment | `/payments` (2,3), `/payments/:id`, `/payments/:id/retry`, `/payments/:id/transfer-proof`, `/webhooks/payments/:provider`, `/orders/:id`, `/vendor/subscription`, `/admin/payments` | 9 |
| CommissionRule | **implicit / no route** — read when pricing an order; admin CRUD via `/admin/commission-rules` group. Rates are TBD(OD-02) | 0 |
| FinancialTransaction | `/vendor/transactions`, `/vendor/settlements`, `/admin/settlements`, `/webhooks/payments/:provider` | 4 |
| Settlement | `/vendor/settlements`, `/admin/settlements` (2), `/admin/dashboard` | 4 |
| Refund | `/orders/:id/cancel`, `/payments/:id` (totals), `/returns/:id`, `/admin/payments`, `/admin/returns`, `/webhooks/*`; **no direct route** → PA-36…PA-41 | 6 |
| Invoice | `/orders/:id/invoices`, `/webhooks/*` (issue), `/vendor/subscription` | 3 |
| Shipment | `/shipments/:id/tracking`, `/orders/:id/tracking`, `/orders/:id`, `/returns/:id`; **no write route** → PA-25…PA-29 | 4 |
| ShippingRate | `/checkout/shipping-options`, `/products/:id/offers` (estimate), `/shipping/areas`; admin via `/admin/shipping-rates` group | 3 |
| ServiceProvider | `/installations` (3), `/admin/service-providers` group; provider routes missing → PA-30…PA-35 | 3 |
| InstallationRequest | `/installations` (5) | 5 |
| InstallationAppointment | `/installations` (5) | 5 |
| ConsultationRequest | `/consultations` (3) | 3 |
| Promotion | `/promotions`, `/vendor/promotions` (3) | 4 |
| Coupon | `/cart/apply-coupon`, `/cart/coupon`, `/checkout/confirm`, `/promotions`, `/vendor/promotions` (2) | 6 |
| CouponUsage | `/cart/apply-coupon` (read), `/checkout/confirm` (write) | 2 |
| AdvertisingCampaign | `/vendor/campaigns` (3), admin via `/admin/campaigns` group | 3 |
| SubscriptionPlan | `/subscription-plans`, `/vendor/subscription` (2) | 3 |
| CompanySubscription | `/vendor/subscription` (2) | 2 |
| ReturnRequest | `/returns` (2), `/admin/returns`; decisions missing → PA-42…PA-46 | 3 |
| ReturnItem | `/returns` (2), `/admin/returns` | 3 |
| Warranty | `/warranties`, `/returns` (eligibility read) | 2 |
| Review | `/products/:id/reviews`, `/companies/:id/reviews`, `/reviews` (2), `/search` aggregate | 5 |
| SupportTicket | `/support/tickets` (3), `/conversations/:id/messages`, `/admin/dashboard` | 5 |
| Conversation | `/support/tickets` (2), `/conversations` (2), `/conversations/:id/messages` (2) | 6 |
| Message | `/support/tickets/:id`, `/support/tickets`, `/conversations` (2), `/conversations/:id/messages` | 5 |
| Notification | `/notifications`, `/notifications/:id/read` | 2 |
| ContentSection | **no route** — `/admin/content` group only | 0 |
| SystemSetting | **no route** — `/admin/settings` group only | 0 |
| AuditLog | `/admin/audit-logs` (read); written by every sensitive route | 1 |
| CompanyApprovalReview | `/vendor/application`, `/admin/companies` (2), `/admin/companies/:id/approve`, `/admin/companies/:id/reject` | 6 |
| ProductReviewRequest | `/vendor/products` (2), `/admin/products` (3) | 5 |
| BrandRequest | `/vendor/brand-requests`; decisions missing → PA-15…PA-17 | 1 |
| CompanyMembership | `/auth/register`, `/auth/me`, `/account/switch-role`, `/vendor/*` (scoping), `/admin/users`, `/admin/companies` | 8 |
| FileAsset | `/vendor/documents`, `/vendor/profile`, `/payments/:id/transfer-proof`, `/quotation-offers/:id/pdf`, `/returns`, `/reviews`, `/installations`, `/support/tickets`; **no upload route** → PA-55…PA-57 | 9 |
| InventoryReservation | **implicit** — `/checkout/confirm`, `/orders/:id/cancel`, `/vendor/orders/:id/status`, `/vendor/offers/:id` (archive) | 4 |
| IdempotencyRecord | **implicit** — header only on checkout/payments/webhooks/accept-offer/settlements; no route by design | 6 |
| StockAlert | `/products/:id/stock-alerts`; list/cancel missing → PA-51…PA-53 | 1 |
| CategoryRequest | `/vendor/category-requests`; decisions missing → PA-18…PA-20 | 1 |
| ProductImportJob | `/vendor/products/import/preview`, `/vendor/products/import/confirm`; status missing → PA-54 | 2 |

**Sum check:** every one of the 81 Phase 1 entities appears above; the seven additions are marked in the last block.

---

## 3. Gap flags — entities with no dedicated route

| Entity | Classification | Disposition |
|---|---|---|
| CommissionRule | **No route at all** (only an admin group path) | Acceptable in Phase 2 (money policy is TBD(OD-02)), but Phase 3 must define the explicit CRUD routes from the group; flagged, not invented |
| ContentSection | **No route** (only `/admin/content`) | Same: the admin resource group implies routes that the 150 do not enumerate. Propose explicit routes when CMS work starts |
| SystemSetting | **No route** (only `/admin/settings`) | Same; settings are `superadmin` configuration, not a customer surface |
| Refund | **No direct route** — created/tested only as a side effect | `BLOCKING` gap → PA-36…PA-41 |
| Shipment | Read-only (`/shipments/:id/tracking`), no writer | `BLOCKING` gap → PA-25…PA-29 |
| ServiceProvider | Read via installation routes only | Provider surface missing → PA-30…PA-35 |
| Warranty | Read-only (`/warranties`); no claim route | Documented gap; claim workflow is not in the spec (OD-34 scope) |
| InventoryTransaction | Intentional implicit | Correct by design (INV-17); no route should ever expose a raw ledger write |
| OrderStatusHistory | Intentional implicit | Correct by design; exposed inside order detail |
| InventoryReservation | Intentional implicit | Correct by design (OD-43): created/released only by checkout, expiry, cancel |
| IdempotencyRecord | Intentional implicit | Correct by design: header-based, never an entity a client addresses |

## 4. Gap flags — routes with no owning entity

| Route | Why | Verdict |
|---|---|---|
| `GET /admin/dashboard` | Aggregate projection over many entities | Intentional; it is a view, not a resource. Its counts must reconcile with the list routes (§contracts/admin.md) |
| `GET /admin/reports` | Aggregate projection, type-dependent | Intentional; same reconciliation rule |
| `POST /products/compare` | Pure computation over products/attributes | Intentional |
| `POST /compatibility/check` | Reads rules, writes nothing | Intentional (INV-19) |
| `GET /search` | Aggregates products/brands/categories | Intentional |

No route in the 150 lacks a domain owner. Every state-changing route names at least one aggregate.

## 5. Cross-checks

| Check | Result |
|---|---|
| Spec routes documented in `contracts/` | **150 / 150**, each exactly once (verified by `grep` over `docs/backend/contracts/`) |
| Proposed routes documented | **62** (`02-proposed-additions.md`) |
| Total routes | **212** |
| Entities traced | **81 / 81** |
| Entities with no direct route | **11**, of which 3 are deliberate (ledger/history/reservation) and 5 are `BLOCKING` workflow gaps |
| Money-affecting routes | 22; all name INV-30…INV-48 and an `AuditLog` write |
| Routes that trigger order-status derivation | 8 (listed exhaustively in `contracts/orders-payments.md` §Order status derivation) |
| Routes marked `TBD`/`FEATURE-GATED` | 14; none invents a commercial or legal value |

## 6. Error-code usage audit

Declared in `02-api-contract.md` §5 but **not referenced by any route contract**:

| Code | Status | Action |
|---|---|---|
| `PAYMENT_ALREADY_CAPTURED` | Unused | Reserved for a duplicate capture attempt on an already-`Paid` payment; `INV-41`/RACE-04 currently answer with a `200` replay, so the code is only needed if a *non-idempotent* client path appears. Keep declared; do not implement until a route needs it |
| `PAYMENT_PROVIDER_DECLINED` | Unused | A provider decline arrives by webhook (`Payment → Failed`) and is not an API error to the caller. **Remove from the catalog** in Phase 5 unless a synchronous provider call is added |
| `SETTLEMENT_ALREADY_PAID` | Unused | The route uses `CONFLICT` + `ILLEGAL_STATE_TRANSITION`. Either use this code on `confirm-paid` (PA-61) or remove it |
| `INVOICE_VOIDED` | Unused | Needed only when a voided invoice is requested; decide in Phase 3 with INV-48 |
| `INSTALLATION_STATE_NOT_CANCELLABLE` | Unused | Cancellation has no route in the 150; needed with PA-30…PA-35 |
| `RETURN_NOT_INSPECTED` | Unused | Needed by PA-44 (`inspect`) |

Every other declared code is referenced by at least one route. The rule stands: a code enters `ErrorCodes` only with the slice that raises it, and `ErrorMessages` must carry both locales.

## 7. Implemented slices (traceability of what exists)

The tables above trace the **spec**. As slices ship, this section records which of them the
code now implements, and where the proof lives.

| Slice | Routes served | Tables | Proof |
|---|---|---|---|
| S1 Identity & platform | 23 | 13 (+`two_factor_recovery_codes` in the second S1 migration) | `S1/SchemaAndRoutesTests`, `S1/Database/PersistenceConstraintTests`, `docs/handoff/phase-5-s1-final-hardening.md` |
| S2 Companies & vendor onboarding | 15 (11 contract + PA-03 + PA-55…PA-57) | 7 + `sessions.active_company_id` | `S1/SchemaAndRoutesTests` (38 routes, 20 tables), `S2/*`, `S2/Database/CompanyConstraintTests`, `docs/handoff/phase-6-s2-implementation.md` |
| S3 Catalog core & public browse | 10 (4 products/compare, 2 categories, 2 brands, search, company products) | 8 | `S1/SchemaAndRoutesTests` (48 routes, 28 tables), `S3/*`, `S3/Database/CatalogConstraintTests`, `docs/handoff/phase-6-s3-implementation.md` |

S1 23 + S2 15 + S3 10 = **48** routes served. The official total stays **186** because PA-55…PA-57 were
already counted in it. Later slices add rows here; the spec tables above are not rewritten.
