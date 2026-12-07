# Candidate REST endpoint registry v0.1

Base path: `/api/v1`. Transcribed from the original Word registry, not a live API or complete OpenAPI contract. Review request/response shapes, permissions, status codes, retries and gaps before implementation. Admin resource groups are not blanket permission to implement destructive CRUD.

## Authentication & accounts

| Method | Path (relative to /api/v1) | Purpose |
| --- | --- | --- |
| POST | /auth/register | Register an individual, business or vendor account |
| POST | /auth/login | Authenticate by email and password |
| POST | /auth/google | Google authentication |
| POST | /auth/verify-email | Verify email |
| POST | /auth/resend-code | Resend verification code |
| POST | /auth/forgot-password | Start recovery |
| POST | /auth/reset-password | Reset password |
| POST | /auth/verify-2fa | Verify admin second factor |
| POST | /auth/logout | End session |
| GET | /auth/me | Current identity and roles |
| GET | /account/profile | View profile |
| PATCH | /account/profile | Update profile |
| POST | /account/switch-role | Switch authorized buyer/seller mode |
| POST | /account/deactivate | Deactivate account |

## Catalog & products

| Method | Path (relative to /api/v1) | Purpose |
| --- | --- | --- |
| GET | /products | Browse and filter catalog |
| GET | /products/:id | Product details |
| GET | /products/:id/variants | Product variants |
| GET | /products/:id/offers | Seller offers |
| GET | /products/:id/reviews | Product reviews |
| POST | /products/:id/stock-alerts | Request availability notification |
| GET | /categories | Category hierarchy |
| GET | /categories/:id/attributes | Category attributes |
| GET | /brands | List brands |
| GET | /brands/:id/products | Brand catalog |
| GET | /search | Search catalog |
| POST | /products/compare | Compare product specifications |
| POST | /compatibility/check | Check documented compatibility |

## Companies

| Method | Path (relative to /api/v1) | Purpose |
| --- | --- | --- |
| GET | /companies | List public companies |
| GET | /companies/:id | Company profile |
| GET | /companies/:id/products | Company products |
| GET | /companies/:id/reviews | Company reviews |
| GET | /vendor/profile | Own company profile |
| PATCH | /vendor/profile | Update own profile |
| POST | /vendor/documents | Submit required documents |
| POST | /vendor/application | Submit or resubmit application |
| POST | /vendor/brand-requests | Request a brand |
| POST | /vendor/category-requests | Request a category |
| PATCH | /vendor/selling-status | Pause or resume sales |

## Vendor products & inventory

| Method | Path (relative to /api/v1) | Purpose |
| --- | --- | --- |
| GET | /vendor/products | List own catalog submissions |
| POST | /vendor/products | Submit a new product |
| PATCH | /vendor/products/:id | Submit product changes |
| POST | /vendor/products/import/preview | Validate and preview import |
| POST | /vendor/products/import/confirm | Confirm import |
| GET | /vendor/offers | List own offers |
| POST | /vendor/offers | Create seller offer |
| PATCH | /vendor/offers/:id | Update own offer |
| DELETE | /vendor/offers/:id | Archive own offer |
| GET | /vendor/inventory | View own stock |
| PATCH | /vendor/inventory/:id | Update own stock |

## Cart & checkout

| Method | Path (relative to /api/v1) | Purpose |
| --- | --- | --- |
| GET | /cart | Retrieve current cart |
| POST | /cart/items | Add seller offer to cart |
| PATCH | /cart/items/:id | Change quantity |
| DELETE | /cart/items/:id | Remove item |
| POST | /cart/merge | Merge guest cart after login |
| POST | /cart/apply-coupon | Apply coupon |
| DELETE | /cart/coupon | Remove coupon |
| POST | /checkout/validate | Validate stock and price |
| POST | /checkout/shipping-options | Get eligible delivery options |
| POST | /checkout/confirm | Create order and payment instructions |

## Orders & payments

| Method | Path (relative to /api/v1) | Purpose |
| --- | --- | --- |
| GET | /orders | List own purchases |
| GET | /orders/:id | Order details |
| GET | /orders/:id/tracking | Track order and sub-orders |
| POST | /orders/:id/cancel | Request eligible cancellation |
| GET | /orders/:id/invoices | Retrieve invoices |
| GET | /vendor/orders | List own sales orders |
| GET | /vendor/orders/:id | View own vendor order |
| PATCH | /vendor/orders/:id/status | Update fulfillment state |
| POST | /payments | Initiate payment |
| GET | /payments/:id | Get payment status |
| POST | /payments/:id/retry | Retry eligible payment |
| POST | /payments/:id/transfer-proof | Submit bank transfer proof |
| POST | /webhooks/payments/:provider | Receive verified provider event |
| GET | /vendor/settlements | View own settlements |
| GET | /vendor/transactions | View own financial transactions |

## Quotations

| Method | Path (relative to /api/v1) | Purpose |
| --- | --- | --- |
| GET | /quotations | List own quotation requests |
| POST | /quotations | Create quotation draft |
| GET | /quotations/:id | View request |
| PATCH | /quotations/:id | Edit eligible draft |
| POST | /quotations/:id/submit | Send to selected eligible companies |
| POST | /quotations/:id/cancel | Cancel eligible request |
| GET | /quotations/:id/offers | List received offers |
| POST | /quotations/:id/compare | Compare offers |
| POST | /quotations/:id/accept-offer | Accept one offer and create order |
| GET | /quotation-offers/:id/pdf | Retrieve offer PDF |
| GET | /vendor/quotation-requests | List assigned requests |
| GET | /vendor/quotation-requests/:id | View assigned request |
| POST | /vendor/quotation-offers | Submit an offer |
| PATCH | /vendor/quotation-offers/:id | Revise eligible offer |
| GET | /property-types | List property types |
| GET | /room-types | List room types |

## Shipping, installation & consultation

| Method | Path (relative to /api/v1) | Purpose |
| --- | --- | --- |
| GET | /shipping/areas | List service areas |
| GET | /shipments/:id/tracking | Track authorized shipment |
| GET | /installations | List own installation requests |
| POST | /installations | Request installation |
| GET | /installations/:id | View installation details |
| POST | /installations/:id/reschedule | Request new appointment |
| POST | /installations/:id/confirm | Confirm completion |
| GET | /consultations | List own consultations |
| POST | /consultations | Request consultation |
| GET | /consultations/:id | View consultation details |

## Customer services

| Method | Path (relative to /api/v1) | Purpose |
| --- | --- | --- |
| GET | /account/addresses | List saved addresses |
| POST | /account/addresses | Create address |
| PATCH | /account/addresses/:id | Update address |
| DELETE | /account/addresses/:id | Remove address |
| GET | /wishlist | View wishlist |
| POST | /wishlist/items | Add wishlist item |
| DELETE | /wishlist/items/:id | Remove wishlist item |
| POST | /returns | Request return |
| GET | /returns/:id | View return status |
| GET | /warranties | View applicable warranties |
| POST | /reviews | Create verified review |
| PATCH | /reviews/:id | Edit own review |
| GET | /support/tickets | List tickets |
| POST | /support/tickets | Create support ticket |
| GET | /support/tickets/:id | View ticket |
| GET | /conversations | List conversations |
| POST | /conversations | Start conversation |
| GET | /conversations/:id/messages | Read messages |
| POST | /conversations/:id/messages | Send message |
| GET | /notifications | List notifications |
| PATCH | /notifications/:id/read | Mark notification read |

## Marketing & subscriptions

| Method | Path (relative to /api/v1) | Purpose |
| --- | --- | --- |
| GET | /promotions | List active promotions |
| GET | /subscription-plans | List available plans if enabled |
| GET | /vendor/promotions | List own promotions |
| POST | /vendor/promotions | Create promotion |
| PATCH | /vendor/promotions/:id | Update promotion |
| GET | /vendor/subscription | View own subscription |
| POST | /vendor/subscription | Select plan when enabled |
| GET | /vendor/campaigns | List own campaigns |
| POST | /vendor/campaigns | Create advertising campaign |
| PATCH | /vendor/campaigns/:id | Update campaign |

## Admin operations

| Method | Path (relative to /api/v1) | Purpose |
| --- | --- | --- |
| GET | /admin/dashboard | Platform overview |
| GET | /admin/users | List users |
| PATCH | /admin/users/:id/status | Manage account status |
| GET | /admin/companies | List companies |
| POST | /admin/companies | Create company |
| POST | /admin/companies/:id/approve | Approve company |
| POST | /admin/companies/:id/reject | Reject with reason |
| PATCH | /admin/companies/:id/status | Manage company status |
| GET | /admin/products | List product submissions |
| POST | /admin/products/:id/approve | Approve product |
| POST | /admin/products/:id/reject | Reject with reason |
| GET | /admin/orders | List orders |
| GET | /admin/quotations | List quotation requests |
| GET | /admin/payments | List payments |
| GET | /admin/settlements | List settlements |
| POST | /admin/settlements | Create authorized settlement |
| GET | /admin/returns | List return requests |
| GET | /admin/reports | View reports |
| GET | /admin/audit-logs | View authorized audit history |

## Administrative resource groups

| Resource path | Resource path |
| --- | --- |
| /admin/categories | /admin/attributes |
| /admin/brands | /admin/commission-rules |
| /admin/compatibility-rules | /admin/shipping-rates |
| /admin/service-providers | /admin/promotions |
| /admin/subscription-plans | /admin/campaigns |
| /admin/content | /admin/settings |
| /admin/staff |  |
