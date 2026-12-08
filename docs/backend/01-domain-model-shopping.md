# Domain model — Shopping

Spec module: Shopping · Entities: **3** · Slice: **S5 Cart & wishlist** · Owner: customer
Cross-refs: `01-domain-model-sales.md`, `01-domain-model-orders.md`, `01-invariants-and-concurrency.md` (price change, stock).

```mermaid
erDiagram
    UserAccount ||--o{ Cart : owns
    Cart ||--o{ CartItem : contains
    SellerOffer ||--o{ CartItem : selected
    UserAccount ||--o{ WishlistItem : saves
    ProductVariant ||--o{ WishlistItem : saved_variant
```

## Cart (`carts`)

Exactly one owner: a registered user **or** a guest token. Guest carts merge into the user cart on login (rule in the invariants document).

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| UserAccountId | uuid | yes | FK→UserAccount | null | XOR with GuestTokenHash |
| GuestTokenHash | varchar(128) | yes | UQ | null | Hash of an httpOnly random token; never the raw token |
| Status | varchar(20) | no | IX | `Active` | `Active`, `Converted`, `Abandoned`, `Expired` |
| Currency | char(3) | no | — | `EGP` | |
| ExpiresAt | timestamptz | no | IX | now + 30 days | Guest and idle carts |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: check `(user_account_id is null) <> (guest_token_hash is null)`; unique `(guest_token_hash)`; partial unique active cart per user; index `(status, expires_at)`.

Access: registered owner reads/writes own; guest accesses only through the token cookie; Admin reads for support (no write). A cart is never deleted; it expires or becomes `Converted`/`Abandoned`.

## CartItem (`cart_items`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| CartId | uuid | no | FK→Cart | — | |
| SellerOfferId | uuid | no | FK→SellerOffer | — | Offer must be active at add/update |
| Quantity | int | no | — | `1` | > 0; revalidated at every read and checkout |
| UnitPriceSnapshot | numeric(18,2) | no | — | — | Price when added; display only |
| Currency | char(3) | no | — | `EGP` | |
| AddedAt | timestamptz | no | — | now | |
| UpdatedAt | timestamptz | yes | — | null | |

Constraints: unique `(cart_id, seller_offer_id)`; check `quantity > 0`; index `(seller_offer_id)`.

Access: cart owner only; stock and price are **not** trusted from the client — checkout recomputes.

## WishlistItem (`wishlist_items`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| UserAccountId | uuid | no | FK→UserAccount | — | |
| ProductVariantId | uuid | no | FK→ProductVariant | — | |
| CreatedAt | timestamptz | no | — | now | |

Constraints: unique `(user_account_id, product_variant_id)`; index `(user_account_id)`.

Access: owner reads/writes own; admin read-only for analytics. No guest wishlist.

## Module access matrix

| Entity | Anonymous (guest token) | Customer / Business | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| Cart | R/W own token | R/W own | R/W own buyer cart | R support | R |
| CartItem | R/W own cart | R/W own cart | R/W own cart | R | R |
| WishlistItem | — | R/W own | R/W own buyer wishlist | R | R |

Guest rule: a guest cart cannot be checked out; it merges into the authenticated cart, and only the user cart can create an order.
