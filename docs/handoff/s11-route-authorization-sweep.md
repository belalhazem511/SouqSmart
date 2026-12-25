# S11 Part 3 — Authorization sweep of all 160 served routes

Generated from the host route table (`EndpointDataSource`) onto `docs/handoff/s11-route-authorization-sweep.md` on 2026-12-20. Every route served by the API appears once. The generator fails if a served route has no row or a row has no served route: 160 rows in, 160 rows out.

Result: **0 implementation defects found, 9 test gaps closed.** Every ownership or role check the sweep looked for was already enforced in the handler or controller. The gaps were missing proof: the S4 vendor/admin routes had no anonymous 401 test for 16 of them, `DELETE /account/addresses/{id}` had no foreign-id test, `PATCH /notifications/{id}/read` only used a random id, `POST /files/uploads/{id}/complete`, `POST /payments/{id}/retry`, `POST /payments/{id}/transfer-proof`, `GET`/`POST /admin/companies` wrong role, `POST /admin/settlements` wrong role, and `POST /conversations` with another customer's order had no test. All are now in `Authorization/AuthorizationSweepGapTests.cs` (8 tests) and `S11/S11HttpTests.cs` (1 test). One expectation was wrong during the sweep, not the code: `POST /vendor/products/{productId}/offers` is not ownership-scoped because Product is a shared catalog row (INV-13); the test now records the real rule.

Columns: **Caller** = identity/role/capability that may call the route; **Scope / ownership rule** = the rule the handler enforces; **401** = test that refuses an anonymous caller; **403** = test that refuses a wrong role; **Foreign id** = test that refuses a non-owner's resource id (404, or 400 where the contract says so).

## Legend (test shorthands)

All tests are in `apps/api/tests/SouqSmart.Tests/`. A method name without a class prefix is not used;
every shorthand maps to one exact test.

| Code | Test |
|---|---|
| A401 | `S1.AuthorizationTests.Anonymous_caller_gets_401_on_every_protected_route` (S1/S2/file routes) |
| S4A | `Authorization.AuthorizationSweepGapTests.Every_S4_route_refuses_an_anonymous_caller` |
| S5A | `S5.S5RouteAccessTests.Every_S5_vendor_route_refuses_an_anonymous_caller` |
| S6A-W | `S6.S6RouteAccessTests.Wishlist_routes_need_an_identity` |
| S6A-C | `S6.S6RouteAccessTests.The_signed_in_cart_routes_need_an_identity_but_the_guest_read_does_not` |
| S7A | `S7.S7RouteAccessTests.Checkout_and_order_routes_need_an_identity` |
| S8A | `S8.S8RouteAccessTests.Every_finance_route_refuses_an_anonymous_caller` |
| S9A | `S9.S9RouteAccessTests.Every_protected_route_answers_401_without_a_session` |
| S10A | `S10.S10RouteAccessTests.Every_s10_route_answers_401_without_a_session` |
| S11A | `S11.S11HttpTests.Every_S11_route_answers_401_without_a_session` |
| CM | `S2.CompanyMembershipTests.A_customer_session_cannot_reach_a_vendor_route` |
| CM-S | `S2.CompanyAdminTests.Staff_cannot_read_the_company_review_list` |
| GAP-ADM | `Authorization.AuthorizationSweepGapTests.Admin_company_routes_refuse_a_customer` |
| GAP-SET | `Authorization.AuthorizationSweepGapTests.Creating_a_settlement_is_an_admin_capability` |
| S4C | `S4.VendorProductTests.Unauthenticated_calls_are_401_and_a_customer_context_is_403` |
| S4Q | `S4.BrandCategoryRequestTests.The_request_queues_are_admin_only_and_reject_a_customer_context` |
| S4ADM | `S4.AdminProductTests.The_review_queue_is_reachable_only_with_the_admin_permission` |
| S5C | `S5.S5RouteAccessTests.Every_S5_vendor_route_refuses_a_customer_without_a_company` |
| SWP-ADM | `Authorization.AuthorizationSweepTests.Every_admin_write_route_refuses_a_customer` |
| S8C | `S8.S8RouteAccessTests.A_customer_cannot_reach_vendor_or_admin_finance` |
| S8V | `S8.S8RouteAccessTests.A_vendor_cannot_read_admin_finance_or_another_companys_ledger` |
| S9R | `S9.S9RouteAccessTests.Wrong_roles_get_403_and_foreign_rows_get_404` |
| S10S | `S10.S10RouteAccessTests.Staff_role_gets_403_on_every_s10_route` |
| S10X | `S10.S10RouteAccessTests.Vendor_provider_and_admin_roles_have_no_cross_role_access` |
| S10O | `S10.S10RouteAccessTests.Ownership_role_and_admin_2fa_boundaries_match_the_contract` |
| S11-RET | `S11.S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database` |
| S11-REV | `S11.S11HttpTests.Reviews_enforce_purchase_eligibility_uniqueness_author_only_and_aggregates` |
| S11-WAR | `S11.S11HttpTests.Warranties_list_requires_customer_and_returns_only_the_callers_rows` |
| S11-SUP | `S11.S11HttpTests.Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters` |
| ADDR-P | `S1.AuthorizationTests.A_customer_cannot_read_another_customers_address` |
| ADDR-D | `Authorization.AuthorizationSweepGapTests.Another_user_cannot_delete_an_address_they_do_not_own` |
| NOTIF | `Authorization.AuthorizationSweepGapTests.Another_users_real_notification_cannot_be_marked_read` |
| FILE-G | `S2.FileAssetTests.A_file_of_another_user_is_404` |
| FILE-C | `Authorization.AuthorizationSweepGapTests.Another_user_cannot_complete_someone_elses_upload` |
| DOC-A | `S2.VendorOnboardingTests.A_document_of_another_company_cannot_be_attached` (refused 400) |
| DOC-R | `S2.VendorOnboardingTests.A_company_id_the_caller_does_not_belong_to_is_not_accepted` |
| PROD-P | `S4.VendorProductTests.Patch_another_companys_product_is_404_with_the_same_body_as_a_missing_row` |
| PROD-L | `S4.VendorProductTests.List_returns_only_the_submitting_company_rows` |
| IMP-F | `S4.ProductImportTests.A_job_or_file_of_another_company_is_not_reachable` |
| OFFER-O | `Authorization.AuthorizationSweepGapTests.Creating_an_offer_needs_an_approved_seller_and_a_published_product_not_product_ownership` (INV-13: shared catalog, no product ownership) |
| OFFER-F | `S5.VendorOfferHttpSecurityTests.A_foreign_offer_is_not_listed_and_is_404_like_a_missing_row` |
| INV-F | `S5.VendorInventoryHttpSecurityTests.A_foreign_inventory_row_is_not_listed_and_patch_is_404_like_a_missing_row` |
| CART-L | `S6.CartHttpTests.Another_customer_can_not_read_or_delete_your_line`; `Authorization.AuthorizationSweepTests.Another_customers_cart_line_is_not_found_for_patch_and_survives_a_delete` |
| CART-G | `Authorization.AuthorizationSweepTests.A_signed_in_caller_cannot_touch_another_browsers_guest_cart`; `S6.CartHttpTests.A_guest_cart_is_private_to_its_token` |
| WISH-F | `S6.WishlistHttpTests.A_foreign_wishlist_row_is_not_found_and_stays_with_its_owner` |
| ORD-F | `S7.S7CrossOwnerTests.Another_customer_cannot_read_track_or_cancel_an_order` |
| VORD-F | `S7.S7CrossOwnerTests.Another_company_cannot_read_or_update_a_vendor_order` |
| SHIP-F | `S7.S7CrossOwnerTests.Another_customer_cannot_see_the_order_in_a_list_and_only_the_buyer_reads_its_shipment`; `Authorization.AuthorizationSweepTests.Another_company_cannot_track_a_shipment_it_does_not_own` |
| PAY-F | `S8.S8PaymentHttpTests.Another_customer_cannot_read_a_payment_or_an_order_invoice` |
| PAY-RP | `Authorization.AuthorizationSweepGapTests.Another_customer_cannot_retry_or_submit_a_transfer_proof_for_someone_elses_payment` |
| CONV-O | `S11.S11HttpTests.Starting_an_order_conversation_with_another_customers_order_is_404` |
| CONV-V | `S11.S11HttpTests.Vendor_conversations_do_not_cross_companies` |

A "—" in a column means the column does not apply: the route is public by design, has no role gate,
or takes no resource id that a foreign caller could name. `n/a (admin)` means the route needs an admin
capability and has no owner-scoped row: every admin reaches the same rows, and ownership is not the
gate. The S11 routes also carry a per-route coverage guard
(`S11.S11HttpTests.Every_served_S11_route_has_a_recorded_HTTP_test_in_each_applicable_column`).


## The table (160 routes)

| # | Route | Caller | Scope / ownership rule | 401 | Wrong-role 403 | Foreign id |
|---|---|---|---|---|---|---|
| 1 | `DELETE api/v1/account/addresses/{id:guid}` | any signed-in user | address.UserAccountId == caller | A401 | — | ADDR-D |
| 2 | `DELETE api/v1/cart/coupon` | guest cart token or signed-in cart | own cart only | S6A-C | — | CART-G |
| 3 | `DELETE api/v1/cart/items/{itemId:guid}` | guest cart token or signed-in cart | cart.UserAccountId / cart guest token == caller | guest by design; signed-in covered by CART-L | S6.S6RouteAccessTests.A_role_without_the_cart_capability_is_not_allowed | CART-L; CART-G |
| 4 | `DELETE api/v1/wishlist/items/{itemId:guid}` | customer (signed-in) | wishlist row owner == caller | S6A-W | — | WISH-F |
| 5 | `GET api/v1/account/addresses` | any signed-in user | own addresses only | A401 | — | — |
| 6 | `GET api/v1/account/profile` | any signed-in user | own profile only | A401 | — | — |
| 7 | `GET api/v1/admin/brand-requests` | admin | n/a (admin) | S4A | S4Q | — |
| 8 | `GET api/v1/admin/category-requests` | admin | n/a (admin) | S4A | S4Q | — |
| 9 | `GET api/v1/admin/companies` | admin (admin.companies.read) | n/a (admin): every admin sees the same review queue | A401 | CM-S; GAP-ADM | — |
| 10 | `GET api/v1/admin/installations` | admin | n/a (admin) | S10A | S10S | — |
| 11 | `GET api/v1/admin/payments` | admin (admin.finance.read) | n/a (admin) | S8A | S8C; S8V | — |
| 12 | `GET api/v1/admin/products` | admin (admin.products.read) | n/a (admin) | S4A | S4ADM | — |
| 13 | `GET api/v1/admin/settlements` | admin (admin.finance.read) | n/a (admin) | S8A | S8C; S8V | — |
| 14 | `GET api/v1/auth/me` | any signed-in user | own account only (no id in the route) | A401 | — | — |
| 15 | `GET api/v1/brands` | anonymous | anonymous by design (public read/write) | n/a (anonymous) | n/a (anonymous) | — |
| 16 | `GET api/v1/brands/{id}/products` | anonymous | anonymous by design (public read/write) | n/a (anonymous) | n/a (anonymous) | — |
| 17 | `GET api/v1/cart` | anonymous | anonymous (guest cart cookie; absent cart is an empty 200) | n/a (anonymous) | n/a (anonymous) | — |
| 18 | `GET api/v1/categories` | anonymous | anonymous by design (public read/write) | n/a (anonymous) | n/a (anonymous) | — |
| 19 | `GET api/v1/categories/{id}/attributes` | anonymous | anonymous by design (public read/write) | n/a (anonymous) | n/a (anonymous) | — |
| 20 | `GET api/v1/companies` | anonymous | anonymous; approved companies only | n/a (anonymous) | n/a (anonymous) | — |
| 21 | `GET api/v1/companies/{companyId:guid}/reviews` | anonymous | anonymous; published reviews of this company (cursor + summary) | n/a (anonymous) | n/a (anonymous) | — |
| 22 | `GET api/v1/companies/{id}` | anonymous | anonymous; approved companies only | n/a (anonymous) | n/a (anonymous) | — |
| 23 | `GET api/v1/companies/{id}/products` | anonymous | anonymous by design (public read/write) | n/a (anonymous) | n/a (anonymous) | — |
| 24 | `GET api/v1/consultations` | customer | own consultations only | S10A | S10S | S10O |
| 25 | `GET api/v1/consultations/{id:guid}` | customer owner or admin | consultation.CustomerUserId == caller | S10A | S10S | S10O |
| 26 | `GET api/v1/conversations` | customer, vendor or staff | own conversations only (staff: support queue) | S11A | S11-SUP | S11-SUP |
| 27 | `GET api/v1/conversations/{id:guid}/messages` | conversation participant or staff | participant-only: customer owner, active company or staff | S11A | S11-SUP | S11-SUP |
| 28 | `GET api/v1/files/{id:guid}` | any signed-in user | asset owner = caller (or a company document of the caller's company) | A401 | — | FILE-G |
| 29 | `GET api/v1/installations` | customer | own installations only | S10A | S10X | S10O |
| 30 | `GET api/v1/installations/{id:guid}` | customer owner, assigned provider or admin | installation.CustomerUserId == caller or assigned provider company | S10A | S10X | S10O |
| 31 | `GET api/v1/notifications` | any signed-in user | own notifications only | A401 | — | — |
| 32 | `GET api/v1/orders` | customer (signed-in) | own orders only | S7A | — | ORD-F |
| 33 | `GET api/v1/orders/{id:guid}` | customer (or owning vendor/admin) | order.CustomerUserId == caller (or a vendor of its sub-order) | S7A | — | ORD-F; VORD-F |
| 34 | `GET api/v1/orders/{id:guid}/invoices` | customer | order.CustomerUserId == caller | S8A | — | PAY-F |
| 35 | `GET api/v1/orders/{id:guid}/tracking` | customer | order.CustomerUserId == caller | S7A | — | ORD-F |
| 36 | `GET api/v1/payments/{id:guid}` | customer or owning vendor (redacted) | payment.order.CustomerUserId == caller or a vendor of the order | S8A | — | PAY-F |
| 37 | `GET api/v1/products` | anonymous | anonymous by design (public read/write) | n/a (anonymous) | n/a (anonymous) | — |
| 38 | `GET api/v1/products/{id}` | anonymous | anonymous by design (public read/write) | n/a (anonymous) | n/a (anonymous) | — |
| 39 | `GET api/v1/products/{id}/variants` | anonymous | anonymous by design (public read/write) | n/a (anonymous) | n/a (anonymous) | — |
| 40 | `GET api/v1/products/{productId:guid}/offers` | anonymous | anonymous by design (public read/write) | n/a (anonymous) | n/a (anonymous) | — |
| 41 | `GET api/v1/products/{productId:guid}/reviews` | anonymous | anonymous; published reviews of this product (cursor + summary) | n/a (anonymous) | n/a (anonymous) | — |
| 42 | `GET api/v1/property-types` | anonymous | anonymous by design (public read/write) | n/a (anonymous) | n/a (anonymous) | — |
| 43 | `GET api/v1/provider/installations` | provider company | installations assigned to the active provider company | S10A | S10X | S10O |
| 44 | `GET api/v1/quotation-offers/{id:guid}/pdf` | customer owner or the offer's vendor | offer's request owner or offer.CompanyId == active company | S9A | S9R | S9R |
| 45 | `GET api/v1/quotations` | customer | own requests only (vendor sees invited only) | S9A | S9R | S9R |
| 46 | `GET api/v1/quotations/{id:guid}` | customer owner, invited vendor or admin | request.CustomerUserId == caller or invited company | S9A | S9R | S9R |
| 47 | `GET api/v1/quotations/{id:guid}/offers` | customer owner or invited vendor/admin | request owner, invited company or admin; offers private | S9A | S9R | S9R |
| 48 | `GET api/v1/returns/{id:guid}` | customer owner, owning vendor or admin | return of the caller's order, the active company's sub-order or admin | S11A | S11-RET | S11-RET |
| 49 | `GET api/v1/room-types` | anonymous | anonymous by design (public read/write) | n/a (anonymous) | n/a (anonymous) | — |
| 50 | `GET api/v1/search` | anonymous | anonymous by design (public read/write) | n/a (anonymous) | n/a (anonymous) | — |
| 51 | `GET api/v1/shipments/{id:guid}/tracking` | customer or owning vendor | shipment of the caller's order or the active company's sub-order | S7A | — | SHIP-F |
| 52 | `GET api/v1/shipping/areas` | anonymous | anonymous by design (public read/write) | n/a (anonymous) | n/a (anonymous) | — |
| 53 | `GET api/v1/support/tickets` | customer, vendor or staff | own tickets; staff see the queue; a foreign ticket is never listed | S11A | S11-SUP | S11-SUP |
| 54 | `GET api/v1/support/tickets/{id:guid}` | ticket owner (customer or company) or staff | ticket.UserAccountId == caller / active company / staff | S11A | S11-SUP | S11-SUP |
| 55 | `GET api/v1/vendor/inventory` | vendor | inventory of the active company only | S5A | S5C | — |
| 56 | `GET api/v1/vendor/offers` | vendor | offers of the active company only | S5A | S5C | — |
| 57 | `GET api/v1/vendor/orders` | vendor | sub-orders of the active company only | S7A | — | VORD-F |
| 58 | `GET api/v1/vendor/orders/{id:guid}` | vendor | vendor order.CompanyId == active company | S7A | — | VORD-F |
| 59 | `GET api/v1/vendor/products` | vendor | rows of the active company only | S4A | S4C | — |
| 60 | `GET api/v1/vendor/profile` | vendor (active company context) | active company from the session membership | A401 | CM | — |
| 61 | `GET api/v1/vendor/quotation-requests` | vendor | requests that invite the active company only | S9A | S9R | S9R |
| 62 | `GET api/v1/vendor/quotation-requests/{id:guid}` | vendor (invited) | request invites the active company | S9A | S9R | S9R |
| 63 | `GET api/v1/vendor/settlements` | vendor | settlements of the active company only | S8A | S8C | S8V |
| 64 | `GET api/v1/vendor/transactions` | vendor | ledger of the active company only | S8A | S8C | S8V |
| 65 | `GET api/v1/warranties` | customer | own warranty rows only | S11A | S11-WAR | S11-WAR |
| 66 | `GET api/v1/wishlist` | customer (signed-in) | own wishlist only | S6A-W | — | WISH-F |
| 67 | `PATCH api/v1/account/addresses/{id:guid}` | any signed-in user | address.UserAccountId == caller | A401 | — | ADDR-P |
| 68 | `PATCH api/v1/account/profile` | any signed-in user | own profile only | A401 | — | — |
| 69 | `PATCH api/v1/admin/companies/{id:guid}/status` | admin (suspend); super_admin (reinstate/archive) | n/a (admin) | A401 | SWP-ADM | — |
| 70 | `PATCH api/v1/cart/items/{itemId:guid}` | guest cart token or signed-in cart | cart.UserAccountId / cart guest token == caller | guest by design; signed-in covered by CART-L | S6.S6RouteAccessTests.A_role_without_the_cart_capability_is_not_allowed | CART-L; CART-G |
| 71 | `PATCH api/v1/notifications/{id:guid}/read` | any signed-in user | notification.UserAccountId == caller | A401 | — | NOTIF |
| 72 | `PATCH api/v1/quotations/{id:guid}` | customer owner | request.CustomerUserId == caller | S9A | S9R | S9R |
| 73 | `PATCH api/v1/reviews/{id:guid}` | review author | review.UserAccountId == caller (and before any moderation) | S11A | S11-REV | S11-REV |
| 74 | `PATCH api/v1/vendor/inventory/{inventoryId:guid}` | vendor | inventory.CompanyId == active company | S5A | S5C | INV-F |
| 75 | `PATCH api/v1/vendor/offers/{offerId:guid}` | vendor | offer.CompanyId == active company | S5A | S5C | OFFER-F |
| 76 | `PATCH api/v1/vendor/orders/{id:guid}/status` | vendor (active, approved, not paused) | vendor order.CompanyId == active company | S7A | — | VORD-F |
| 77 | `PATCH api/v1/vendor/products/{id:guid}` | vendor | product.CompanyId == active company | S4A | S4C | PROD-P |
| 78 | `PATCH api/v1/vendor/profile` | vendor (active company context) | active company only | A401 | CM | — |
| 79 | `PATCH api/v1/vendor/quotation-offers/{id:guid}` | vendor | offer.CompanyId == active company | S9A | S9R | S9R |
| 80 | `PATCH api/v1/vendor/selling-status` | vendor | active company only | S5A | S5C | — |
| 81 | `POST api/v1/account/addresses` | any signed-in user | row created for the caller only | A401 | — | — |
| 82 | `POST api/v1/account/deactivate` | any signed-in user | own account only | A401 | — | — |
| 83 | `POST api/v1/account/switch-role` | any signed-in user | own session; staff cannot switch role | A401 | S1.AuthorizationTests.Staff_caller_cannot_switch_role_and_gets_no_admin_permission_from_me | — |
| 84 | `POST api/v1/admin/brand-requests/{id:guid}/approve` | admin | n/a (admin) | S4A | SWP-ADM | — |
| 85 | `POST api/v1/admin/brand-requests/{id:guid}/reject` | admin | n/a (admin) | S4A | SWP-ADM | — |
| 86 | `POST api/v1/admin/category-requests/{id:guid}/approve` | admin | n/a (admin) | S4A | SWP-ADM | — |
| 87 | `POST api/v1/admin/category-requests/{id:guid}/reject` | admin | n/a (admin) | S4A | SWP-ADM | — |
| 88 | `POST api/v1/admin/companies` | admin (admin.companies.write) | n/a (admin) | A401 | GAP-ADM | — |
| 89 | `POST api/v1/admin/companies/{id:guid}/approve` | admin | n/a (admin) | A401 | SWP-ADM | — |
| 90 | `POST api/v1/admin/companies/{id:guid}/reject` | admin | n/a (admin) | A401 | SWP-ADM | — |
| 91 | `POST api/v1/admin/installations/{id:guid}/assign` | admin (admin 2FA) | n/a (admin) | S10A | S10S | S10O |
| 92 | `POST api/v1/admin/payments/{id:guid}/confirm` | admin (admin.finance.write; admin 2FA) | n/a (admin) | S8A | S8C | — |
| 93 | `POST api/v1/admin/products/{id:guid}/approve` | admin | n/a (admin) | S4A | SWP-ADM | — |
| 94 | `POST api/v1/admin/products/{id:guid}/reject` | admin | n/a (admin) | S4A | SWP-ADM | — |
| 95 | `POST api/v1/admin/quotations/{id:guid}/assign` | admin | n/a (admin) | S9A | S9R | — |
| 96 | `POST api/v1/admin/returns/{id:guid}/approve` | admin | n/a (admin) | S11A | S11-RET | — |
| 97 | `POST api/v1/admin/returns/{id:guid}/inspect` | admin | n/a (admin) | S11A | S11-RET | — |
| 98 | `POST api/v1/admin/returns/{id:guid}/receive` | admin | n/a (admin) | S11A | S11-RET | — |
| 99 | `POST api/v1/admin/returns/{id:guid}/reject` | admin | n/a (admin) | S11A | S11-RET | — |
| 100 | `POST api/v1/admin/settlements` | admin (admin.finance.write; admin 2FA) | n/a (admin) | S8A | S8C; GAP-SET | — |
| 101 | `POST api/v1/auth/2fa/enable` | any signed-in user | own account only | A401 | — | — |
| 102 | `POST api/v1/auth/2fa/setup` | any signed-in user | own account only | A401 | — | — |
| 103 | `POST api/v1/auth/forgot-password` | anonymous | anonymous by design (credential/verification endpoint); no session required | n/a (anonymous) | n/a (anonymous) | — |
| 104 | `POST api/v1/auth/google` | anonymous | anonymous by design (credential/verification endpoint); no session required | n/a (anonymous) | n/a (anonymous) | — |
| 105 | `POST api/v1/auth/login` | anonymous | anonymous by design (credential/verification endpoint); no session required | n/a (anonymous) | n/a (anonymous) | — |
| 106 | `POST api/v1/auth/logout` | any signed-in user | revokes the caller's session only | A401 | — | — |
| 107 | `POST api/v1/auth/recover-2fa` | anonymous | anonymous by design (credential/verification endpoint); no session required | n/a (anonymous) | n/a (anonymous) | — |
| 108 | `POST api/v1/auth/register` | anonymous | anonymous by design (credential/verification endpoint); no session required | n/a (anonymous) | n/a (anonymous) | — |
| 109 | `POST api/v1/auth/resend-code` | anonymous | anonymous by design (credential/verification endpoint); no session required | n/a (anonymous) | n/a (anonymous) | — |
| 110 | `POST api/v1/auth/reset-password` | anonymous | anonymous by design (credential/verification endpoint); no session required | n/a (anonymous) | n/a (anonymous) | — |
| 111 | `POST api/v1/auth/verify-2fa` | anonymous | anonymous by design (credential/verification endpoint); no session required | n/a (anonymous) | n/a (anonymous) | — |
| 112 | `POST api/v1/auth/verify-email` | anonymous | anonymous by design (credential/verification endpoint); no session required | n/a (anonymous) | n/a (anonymous) | — |
| 113 | `POST api/v1/cart/apply-coupon` | any signed-in user | own cart only | S6A-C | — | CART-G |
| 114 | `POST api/v1/cart/items` | anonymous | anonymous (guest cart cookie) or signed-in cart | n/a (anonymous) | n/a (anonymous) | — |
| 115 | `POST api/v1/cart/merge` | any signed-in user | own cart and own guest token only | S6A-C | — | CART-G |
| 116 | `POST api/v1/checkout/confirm` | customer (signed-in) | caller's own cart; order created for the caller | S7A | — | — |
| 117 | `POST api/v1/checkout/shipping-options` | customer (signed-in) | caller's own cart only | S7A | — | — |
| 118 | `POST api/v1/checkout/validate` | customer (signed-in) | caller's own cart only | S7A | — | — |
| 119 | `POST api/v1/compatibility/check` | anonymous | anonymous by design (public read/write) | n/a (anonymous) | n/a (anonymous) | — |
| 120 | `POST api/v1/consultations` | customer | consultation created for the caller | S10A | S10S | — |
| 121 | `POST api/v1/conversations` | customer or vendor | order.CustomerUserId == caller (Order type); vendor only for its own sub-order | S11A | S11-SUP | CONV-O; CONV-V |
| 122 | `POST api/v1/conversations/{id:guid}/messages` | conversation participant or staff | participant-only; idempotency key bound to the body | S11A | S11-SUP | S11-SUP |
| 123 | `POST api/v1/conversations/{id:guid}/read` | customer or vendor participant | participant-only; clears only the caller's unread counter | S11A | S11-SUP | S11-SUP |
| 124 | `POST api/v1/files/uploads` | any signed-in user | asset owner = caller | A401 | — | — |
| 125 | `POST api/v1/files/uploads/{id:guid}/complete` | any signed-in user | asset owner = caller | A401 | — | FILE-C |
| 126 | `POST api/v1/installations` | customer | installation created for the caller | S10A | S10X | — |
| 127 | `POST api/v1/installations/{id:guid}/confirm` | customer owner | installation.CustomerUserId == caller | S10A | S10X | S10O |
| 128 | `POST api/v1/installations/{id:guid}/reschedule` | customer owner | installation.CustomerUserId == caller | S10A | S10X | S10O |
| 129 | `POST api/v1/orders/{id:guid}/cancel` | customer | order.CustomerUserId == caller | S7A | — | ORD-F |
| 130 | `POST api/v1/payments` | customer | order.CustomerUserId == caller; one payment per order and attempt | S8A | — | ORD-F |
| 131 | `POST api/v1/payments/{id:guid}/retry` | customer | payment.order.CustomerUserId == caller | S8A | — | PAY-RP |
| 132 | `POST api/v1/payments/{id:guid}/transfer-proof` | customer | payment.order.CustomerUserId == caller | S8A | — | PAY-RP |
| 133 | `POST api/v1/products/{productId:guid}/stock-alerts` | anonymous | anonymous by design (e-mail based alert) | n/a (anonymous) | n/a (anonymous) | — |
| 134 | `POST api/v1/products/compare` | anonymous | anonymous by design (public read/write) | n/a (anonymous) | n/a (anonymous) | — |
| 135 | `POST api/v1/provider/installations/{id:guid}/complete` | provider company (assigned) | installation.AssignedProviderCompanyId == active company | S10A | S10X | S10O |
| 136 | `POST api/v1/provider/installations/{id:guid}/fail` | provider company (assigned) | installation.AssignedProviderCompanyId == active company | S10A | S10X | S10O |
| 137 | `POST api/v1/provider/installations/{id:guid}/start` | provider company (assigned) | installation.AssignedProviderCompanyId == active company | S10A | S10X | S10O |
| 138 | `POST api/v1/quotations` | customer | request created for the caller | S9A | S9R | — |
| 139 | `POST api/v1/quotations/{id:guid}/accept-offer` | customer owner | request.CustomerUserId == caller | S9A | S9R | S9R |
| 140 | `POST api/v1/quotations/{id:guid}/cancel` | customer owner | request.CustomerUserId == caller | S9A | S9R | S9R |
| 141 | `POST api/v1/quotations/{id:guid}/compare` | customer owner | request.CustomerUserId == caller | S9A | S9R | S9R |
| 142 | `POST api/v1/quotations/{id:guid}/submit` | customer owner | request.CustomerUserId == caller | S9A | S9R | S9R |
| 143 | `POST api/v1/returns` | customer | order.CustomerUserId == caller; delivered items only | S11A | S11-RET | S11-RET; ORD-F |
| 144 | `POST api/v1/returns/{id:guid}/cancel` | customer owner | return of the caller's order | S11A | S11-RET | S11-RET |
| 145 | `POST api/v1/returns/{id:guid}/ship` | customer owner | return of the caller's order | S11A | S11-RET | S11-RET |
| 146 | `POST api/v1/reviews` | customer (verified purchaser of a delivered item) | order item belongs to the caller's delivered order; one review per order item | S11A | S11-REV | S11-REV |
| 147 | `POST api/v1/support/tickets` | customer or vendor (staff via the same route) | ticket and conversation created for the caller | S11A | S11-SUP | S11-SUP |
| 148 | `POST api/v1/vendor/application` | vendor (active company context) | active company only | A401 | CM | — |
| 149 | `POST api/v1/vendor/application/reopen` | vendor (active company context) | active company only | A401 | CM | — |
| 150 | `POST api/v1/vendor/brand-requests` | vendor | active company only | S4A | S4Q | — |
| 151 | `POST api/v1/vendor/category-requests` | vendor | active company only | S4A | S4Q | — |
| 152 | `POST api/v1/vendor/documents` | vendor (active company context) | active company; file asset of another company is refused | A401 | CM | DOC-A |
| 153 | `POST api/v1/vendor/offers/{offerId:guid}/archive` | vendor | offer.CompanyId == active company | S5A | S5C | OFFER-F |
| 154 | `POST api/v1/vendor/products` | vendor (approved company) | row created for the active company | S4A | S4C | — |
| 155 | `POST api/v1/vendor/products/{productId:guid}/offers` | vendor (approved) | shared catalog (INV-13): product must be Published and the variant must belong to it; no product ownership rule | S5A | S5C | OFFER-O |
| 156 | `POST api/v1/vendor/products/import/confirm` | vendor | job and file of the active company only | S4A | S4C | IMP-F |
| 157 | `POST api/v1/vendor/products/import/preview` | vendor | job and file of the active company only | S4A | S4C | IMP-F |
| 158 | `POST api/v1/vendor/quotation-offers` | vendor (invited) | request invites the active company | S9A | S9R | S9R |
| 159 | `POST api/v1/webhooks/payments/{provider}` | anonymous | anonymous by design; fails closed without a valid signature (S8.Webhook) | n/a (anonymous) | n/a (anonymous) | — |
| 160 | `POST api/v1/wishlist/items` | customer (signed-in) | row created for the caller only | S6A-W | — | WISH-F |

Total: 160 routes (62 GET, 80 POST, 14 PATCH, 4 DELETE).
