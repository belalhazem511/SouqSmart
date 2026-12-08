# Contract — Cart & checkout (10 routes)

Owner modules: `01-domain-model-shopping.md`, `01-domain-model-sales.md`, `01-domain-model-orders.md`, `01-domain-model-marketing.md` (`Coupon`), `01-domain-model-shipping.md`.

Entities: `Cart`, `CartItem`, `SellerOffer`, `Inventory`, `InventoryReservation`, `Order`, `VendorOrder`, `OrderItem`, `PaymentGroup`, `Coupon`, `CouponUsage`, `ShippingRate`, `ServiceArea`, `Address`, `IdempotencyRecord`.

Guest carts are supported (INV-20, INV-21): an `anonymous` caller with a guest token owns a cart, but **checkout requires identity**. Cart prices are display-only (INV-23).

Shared DTOs:

- `CartDto` — `{ id, ownerType: "User"\|"Guest", groups: CartGroupDto[], coupon?: AppliedCouponDto, summary: CartSummaryDto, warnings: CartWarningDto[], updatedAt, version }`
- `CartGroupDto` — `{ company: CompanySummaryDto, items: CartItemDto[], subtotal: MoneyDto, shipping?: MoneyDto, available: bool }`
- `CartItemDto` — `{ id, offerId, productId, variantId, sku, nameAr, nameEn, image: MediaDto?, unitPrice: MoneyDto, quantity, lineTotal: MoneyDto, minOrderQuantity, maxOrderQuantity?, availableQuantity, isAvailable, unavailableReason? }`
- `CartSummaryDto` — `{ itemCount, subtotal, discount, tax: MoneyDto \| null /* TBD(OD-04) */, shipping: MoneyDto \| null, grandTotal, currency }`
- `CartWarningDto` — `{ code, itemId?, messageAr, messageEn }`

---

#### `GET /cart`

| Field | Value |
|---|---|
| Purpose | Retrieve the current cart |
| Access | `customer` / `business`; `anonymous` with a guest cart token (guest cart is created on first add) |
| Request | none (guest token is transport state, not a query parameter) |
| Response | `200 CartDto`; an absent cart returns an **empty** `CartDto`, never `404` |
| Status codes | `200`, `401` |
| Error codes | `UNAUTHORIZED` |
| Page / sort / filter | n/a (a cart is bounded; a cart with hundreds of lines is a modelling signal, not a pagination case) |
| Idempotency | safe GET |
| Transitions | none (`Cart`: `— → Active` on first read of a guest is allowed) |
| Entities touched | `Cart`, `CartItem`, `SellerOffer`, `Inventory`, `Product`, `ProductVariant`, `ProductMedia`, `Coupon`, `Company` |
| INV / RACE | INV-20, INV-22, INV-23, INV-24; availability recomputed on every read (RACE-09, RACE-10) |

Notes: `warnings` is how a dead item stays visible instead of vanishing (INV-24): `CART_ITEM_UNAVAILABLE`, `MIN_QUANTITY_NOT_MET`, `OUT_OF_STOCK`, `PRICE_CHANGED`. `cache-control: private, no-store`.

---

#### `POST /cart/items`

| Field | Value |
|---|---|
| Purpose | Add a seller offer to the cart |
| Access | `customer` / `business`; `anonymous` + guest token |
| Request | `AddCartItemRequest` — `offerId`, `quantity` (≥ `minOrderQuantity`), `replace?: bool` (default `false`) |
| Response | `200 CartDto` (or `201` when a new cart was created) |
| Status codes | `200`, `201`, `400`, `401`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND` (offer), `OFFER_NOT_ACTIVE`, `OUT_OF_STOCK`, `MIN_QUANTITY_NOT_MET`, `MAX_QUANTITY_EXCEEDED`, `CART_ITEM_UNAVAILABLE` (product not published / company paused) |
| Page / sort / filter | n/a |
| Idempotency | Additive semantics are **not** idempotent; the unique `(cart, offer)` index merges into the existing line (INV-22). A retry with `replace: true` is idempotent |
| Transitions | `CartItem`: `— → Active`; quantity increased on an existing line |
| Entities touched | `Cart`, `CartItem`, `SellerOffer`, `Inventory` (display availability only), `Product` |
| INV / RACE | INV-21, INV-22, INV-23, INV-24; RACE-10 (offer archived concurrently) |

Notes: adding never reserves stock — a cart is not a hold (OD-23 reservation starts at checkout). `quantity` above `availableQuantity` is allowed up to `maxOrderQuantity`? **No**: the contract rejects `quantity > availableQuantity` with `409 OUT_OF_STOCK` so the UI cannot collect an impossible quantity. Stock may still vanish before checkout; that is RACE-01's job.

---

#### `PATCH /cart/items/:id`

| Field | Value |
|---|---|
| Purpose | Change quantity |
| Access | `customer` / `business` (own cart only); `anonymous` + guest token |
| Request | `UpdateCartItemRequest` — `quantity` (> 0) |
| Response | `200 CartDto` + `ETag` |
| Status codes | `200`, `400`, `403`, `404`, `409`, `412` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND` (item not in this cart → `404`, not `403`), `MIN_QUANTITY_NOT_MET`, `MAX_QUANTITY_EXCEEDED`, `OUT_OF_STOCK`, `CONCURRENCY_CONFLICT` |
| Page / sort / filter | n/a |
| Idempotency | Setting an absolute quantity is idempotent |
| Transitions | `CartItem`: quantity change only; `quantity = 0` is not a transition — use `DELETE` |
| Entities touched | `CartItem`, `SellerOffer`, `Inventory` |
| INV / RACE | INV-22, INV-24, INV-07 |

---

#### `DELETE /cart/items/:id`

| Field | Value |
|---|---|
| Purpose | Remove item |
| Access | `customer` / `business` (own cart); `anonymous` + guest token |
| Request | none |
| Response | `204 No Content` |
| Status codes | `204`, `401`, `404` |
| Error codes | `NOT_FOUND` |
| Page / sort / filter | n/a |
| Idempotency | Idempotent — second delete is `404` or `204`? **Decision: `204`** (the caller's intent is satisfied; no information gained either way) |
| Transitions | `CartItem`: `Active → Removed` (hard removal is allowed here — a cart line is not a financial record, OD-21 applies to orders) |
| Entities touched | `CartItem`, `Cart` (recalculate) |
| INV / RACE | INV-07, INV-22 |

---

#### `POST /cart/merge`

| Field | Value |
|---|---|
| Purpose | Merge a guest cart after login |
| Access | `customer` / `business` (the guest token is presented by the client transport) |
| Request | `MergeCartRequest` — none (guest token is transport state); optional `strategy: "Sum"\|"Max"\|"KeepUser"` (default `Sum`) |
| Response | `200 CartDto` |
| Status codes | `200`, `400`, `401`, `409` |
| Error codes | `UNAUTHORIZED`, `CONFLICT` (guest cart already `Converted` → `200` with the user cart is returned instead) |
| Page / sort / filter | n/a |
| Idempotency | **Idempotent** — guest cart `Active → Converted` by conditional update; only the winner merges (RACE-16) |
| Transitions | `Cart` (guest): `Active → Converted`; target `Cart` quantities summed under the `(cart, offer)` unique index |
| Entities touched | `Cart` (both), `CartItem`, `Coupon` (guest coupon revalidated, not trusted) |
| INV / RACE | **INV-20, INV-21**; **RACE-16** (double merge) |

Notes: a guest cart can never become an order (INV-21). Merging twice must not double quantities — the conditional `Converted` transition is the guard. Items that became unavailable merge as warning rows, not silently dropped.

---

#### `POST /cart/apply-coupon`

| Field | Value |
|---|---|
| Purpose | Apply a coupon to the cart |
| Access | `customer` / `business` |
| Request | `ApplyCouponRequest` — `code` |
| Response | `200 CartDto` with `coupon` + recalculated `summary` |
| Status codes | `200`, `400`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `COUPON_INVALID`, `COUPON_EXPIRED`, `COUPON_EXHAUSTED`, `COUPON_NOT_STACKABLE`, `NOT_FOUND` |
| Page / sort / filter | n/a |
| Idempotency | Idempotent (applying the same coupon twice → `200`, one application) |
| Transitions | `Coupon`: no status change at cart time; usage is **not** consumed here (only at order placement) |
| Entities touched | `Coupon`, `CouponUsage` (eligibility read), `Cart` |
| INV / RACE | **RACE-08** is not prevented here — cart-time validation is advisory; the authoritative check runs inside `POST /checkout/confirm` |

Notes: only **one** coupon per cart in v1 (no stacking by default, OD-32 default). Rules engine, stacking and per-vendor scoping are configuration; scope (`product`/`category`/`vendor`/`order`), limits and per-user caps come from `Coupon` rows, never from code. A coupon that becomes invalid between cart and checkout fails at confirm with the same codes.

---

#### `DELETE /cart/coupon`

| Field | Value |
|---|---|
| Purpose | Remove the applied coupon |
| Access | `customer` / `business` |
| Request | none |
| Response | `200 CartDto` |
| Status codes | `200`, `401` |
| Error codes | `UNAUTHORIZED` |
| Page / sort / filter | n/a |
| Idempotency | Idempotent (no coupon → `200`) |
| Transitions | none (`Cart.CouponId` cleared) |
| Entities touched | `Cart` |
| INV / RACE | — |

---

#### `POST /checkout/validate`

| Field | Value |
|---|---|
| Purpose | Validate stock, price, shipping and totals before confirmation |
| Access | `customer` / `business` |
| Request | `ValidateCheckoutRequest` — `addressId` or inline `address`, `shippingRateId?`, `paymentMethod: "Card"\|"Wallet"\|"BankTransfer"\|"Cod"`, `couponCode?`, `notes?` |
| Response | `200 CheckoutValidationDto` — `{ valid, items: [{ cartItemId, offerId, isAvailable, unitPrice, quantity, lineTotal, issues?: [{ code, messageAr, messageEn }] }], totals: CartSummaryDto, shippingOptions: ShippingOptionDto[], paymentMethodAvailable, blockers: [{ code, scope: "Item"\|"Cart"\|"Account", messageAr, messageEn }], priceChanges: [{ offerId, oldPrice, newPrice }], expiresInSeconds }` |
| Status codes | `200`, `400`, `401`, `409` |
| Error codes | `VALIDATION_ERROR`, `CART_EMPTY`, `OUT_OF_STOCK`, `PRICE_CHANGED`, `CART_ITEM_UNAVAILABLE`, `SHIPPING_UNAVAILABLE`, `COUPON_INVALID`, `PAYMENT_METHOD_UNAVAILABLE` |
| Page / sort / filter | n/a |
| Idempotency | safe (read-only; **does not reserve stock**) |
| Transitions | none |
| Entities touched | `Cart`, `CartItem`, `SellerOffer`, `Inventory`, `ShippingRate`, `ServiceArea`, `Coupon`, `Company`, `Address` |
| INV / RACE | INV-23, INV-24; RACE-09 (returns `priceChanges`, not a silent re-price) |

Notes and rationale: a validation call that reserves stock would be a denial-of-stock vector (anyone could hold inventory by validating). Therefore validation is a **dry run** and `409` codes are returned inside a `200` body as `blockers[]` unless the cart itself is structurally invalid (`CART_EMPTY` → `400`). The explicit exception is `PRICE_CHANGED`/`OUT_OF_STOCK` for the whole cart: those also set `valid: false` so a naive client cannot proceed. `expiresInSeconds` communicates the checkout window before re-validation is required.

---

#### `POST /checkout/shipping-options`

| Field | Value |
|---|---|
| Purpose | Eligible delivery options for the current cart and address |
| Access | `customer` / `business` |
| Request | `ShippingOptionsRequest` — `addressId` or inline `address` (governorate/city), optional `cartItemIds` to price a subset |
| Response | `200 ShippingOptionDto[]` — `{ id (shippingRateId), companyId?, companyNameAr?, companyNameEn?, method: "Standard"\|"Express"\|"Pickup"\|"Installation", price: MoneyDto, estimatedDays: { min, max }, isFree, codAvailable }` |
| Status codes | `200`, `400`, `401`, `409` |
| Error codes | `VALIDATION_ERROR`, `CART_EMPTY`, `SHIPPING_UNAVAILABLE` (no rate covers the area), `AREA_NOT_COVERED` |
| Page / sort / filter | sorted server-side by `price` asc then `estimatedDays.min`; no client sort parameter |
| Idempotency | safe |
| Transitions | none |
| Entities touched | `ShippingRate`, `ServiceArea`, `Cart`, `CartItem`, `SellerOffer`, `Company` |
| INV / RACE | INV-24; fulfilment responsibility split is **TBD(OD-05)** |

Notes: options are per company group; a multi-vendor cart can produce several shipping lines, and the totals in `/checkout/validate` must reflect all of them. Whether installation can be bought at checkout is **FEATURE-GATED** (`Installation` method) pending OD-05. Never invent a fallback rate: no rate covering the area is `AREA_NOT_COVERED`, not free shipping.

---

#### `POST /checkout/confirm`

| Field | Value |
|---|---|
| Purpose | Create the order and payment instructions |
| Access | `customer` / `business` (**never** a guest cart, INV-21) |
| Request | `ConfirmCheckoutRequest` — `addressId` or inline `address` snapshot, `shippingRateId` (per company group when multi-vendor), `paymentMethod`, `couponCode?`, `notes?`, `acceptTerms: true`, `expectedGrandTotal: MoneyDto` (client's last-seen total for change detection) |
| Response | `201 CheckoutConfirmationDto` — `{ orderId, orderNumber, status: "PendingPayment", grandTotal, paymentGroupId, paymentInstructions: { method, redirectUrl?, reference?, bankDetails?: TBD, expiresAt }, vendorOrders: [{ id, vendorOrderNumber, companyId, subtotal, status }], reservationExpiresAt }` |
| Status codes | `201`, `400`, `401`, `403`, `409`, `412`, `428`, `503` |
| Error codes | `VALIDATION_ERROR`, `CART_EMPTY`, `OUT_OF_STOCK`, `PRICE_CHANGED`, `CART_ITEM_UNAVAILABLE`, `COUPON_INVALID`/`COUPON_EXPIRED`/`COUPON_EXHAUSTED`, `SHIPPING_UNAVAILABLE`, `PAYMENT_METHOD_UNAVAILABLE`, `IDEMPOTENCY_KEY_REUSED`, `IDEMPOTENCY_IN_PROGRESS`, `CONCURRENCY_CONFLICT` |
| Page / sort / filter | n/a |
| Idempotency | **`Idempotency-Key` required** (global §7, RACE-03). Replay returns the same `201` body + `Idempotent-Replay: true` |
| Transitions | `Order`: `— → PendingPayment`; `VendorOrder[]`: `— → PendingPayment`; `PaymentGroup`: `— → Pending`; `InventoryReservation[]`: `— → Active`; `Coupon.redeemedCount` conditional increment; `Cart`: `Active → Converted` |
| Entities touched | `Order`, `VendorOrder`, `OrderItem` (with snapshots), `OrderStatusHistory`, `PaymentGroup`, `Payment` (row for COD/transfer), `InventoryReservation`, `Inventory`, `InventoryTransaction`, `Coupon`, `CouponUsage`, `Cart`, `Address` (snapshot), `IdempotencyRecord`, `Notification`, `AuditLog` |
| INV / RACE | **INV-30…INV-38** (totals, snapshots, one vendor order per company), INV-40…INV-42; **RACE-01** (conditional reserve), **RACE-03** (double submit), **RACE-08** (coupon cap), **RACE-09** (price change), **RACE-14** (unique numbers) |

Notes — the whole point of this route:

1. Everything is re-priced **inside** the transaction from `SellerOffer` rows; cart prices and `expectedGrandTotal` are never trusted (INV-23). A mismatch between `expectedGrandTotal` and the computed total returns `409 PRICE_CHANGED` with the new total, so the customer consciously accepts it.
2. Stock is reserved per line with a **conditional update** (RACE-01); 0 rows affected ⇒ `409 OUT_OF_STOCK` for that item and the whole transaction rolls back. No partial orders.
3. One `VendorOrder` per company (INV-34), with `OrderItem` snapshots of names, SKU, attributes, unit price, discount, tax, commission and currency (INV-32).
4. `paymentInstructions.bankDetails` is **TBD(OD-03)** for `BankTransfer` — the field exists, the account data is configuration and never a literal.
5. The reservation TTL (15 min default, configuration) is surfaced as `reservationExpiresAt`; expiry is the Phase 3 job (OD-23/OD-38/OD-43).
6. `Order` is created `PendingPayment` and the parent status is **derived** from its vendor orders in this same transaction (`02-orders-payments.md` §Order status derivation).
