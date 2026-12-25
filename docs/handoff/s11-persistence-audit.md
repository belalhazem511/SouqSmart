# S11 — persistence audit: every untracked read on a write path

Status: **2 defects found, 2 fixed, 5 new real-PostgreSQL tests, 2 mutation proofs (M27, M28).**
Remaining unproven routes are recorded as the PERSISTENCE AUDIT gate for S12 (bottom of this file).

## The defect class

A store method loads a row `AsNoTracking` (or as a projection). A handler then mutates that row and
calls `SaveChangesAsync`. EF Core has no change to save, so the response looks correct while the
database keeps the old value. In-memory stores and the test host hide it; the S11 real-API smoke
found it on the admin product approval.

## The two defects

| # | Store method | Handler | Route | Mutated fields | Persisted before | Persisted now | Proof |
|---|---|---|---|---|---|---|---|
| 1 | `CatalogGovernanceStore.FindProductRowAsync` | `ApproveProductHandler` (also `RejectProductHandler`) | `POST /api/v1/admin/products/{id}/approve` | `ApplySharedFields`, `Publish` (status, published_at) | **No** — review Approved, product stayed Draft | **Yes** | `ProductApprovalPersistenceTests.A_product_row_mutated_through_the_governance_store_persists_publication`, `GovernancePersistenceTests.Admin_approval_publishes_the_product_in_postgresql_not_only_in_the_response`, M27 |
| 2 | `CatalogGovernanceStore.FindVendorProductAsync` | `UpdateVendorProductHandler` | `PATCH /api/v1/vendor/products/{id}` | `ApplySharedFields` (name, descriptions, brand, category) | **No** — edit was in the response only | **Yes** | `GovernancePersistenceTests.A_vendor_edit_of_a_draft_product_is_stored_in_postgresql`, M28 |

Both methods now load the row tracked, with a comment that says why. Each call site was checked:
`FindProductRowAsync` has one write caller (approve/reject); `FindVendorProductAsync` has one write
caller (update) and two read-back callers that run after `SaveChangesAsync`, so tracking adds no risk.

## Negative cases (the fix must not leak a change)

| Case | Route | Assertion | Proof |
|---|---|---|---|
| Reject | `POST /api/v1/admin/products/{id}/reject` | product stays Draft, `published_at` null, name unchanged; only the review row changes | `GovernancePersistenceTests.Admin_rejection_changes_the_review_only_and_leaves_the_product_unchanged` |
| Failed approval on drift (409) | `POST /api/v1/admin/products/{id}/approve` | product keeps only the explicit saved edit, no publish, review stays Pending | `GovernancePersistenceTests.An_approval_with_a_drifted_product_is_409_and_writes_nothing` |
| Foreign review id (404) | same | product Draft, review Pending | `GovernancePersistenceTests.An_approval_with_a_foreign_review_id_leaves_the_product_and_the_review_untouched` |
| Cancel (order) | `POST /api/v1/orders/{id}/cancel` | conditional SQL claim (`TryMarkOrderCancelledAsync`), not change tracking, so an untracked read cannot leak | existing S7 tests; handler read in this audit |

There is no withdraw route for a product review request (the domain method exists, no route serves it),
so no withdraw case is testable over HTTP. The return cancel path is covered by the S11 return tests.

## The scan

The scan listed every store method that returns one entity (not a list, not a projection) and loads it
`AsNoTracking` — 52 methods across 14 stores. Each was matched to its call sites in
`apps/api/src/Core/SouqSmart.Application/Features`:

- **Write paths where the row is mutated: 2** (the table above). Fixed and tested.
- **Read-only paths: 46.** The handler reads the row to decide, to authorize, or to build the response.
  Examples: `AfterSalesStore.FindOrderAsync/FindProductAsync/FindCompanyAsync`, `CatalogStore.FindBrandAsync/
  FindCategoryAsync/FindPublishedProductAsync` (projections), `FinanceStore.*`, `InstallationStore.*`,
  `OrderStore.FindByNumberAsync/FindOwnedAsync` (cancel and expiry use conditional SQL, not tracking),
  `WishlistStore.FindRowAsync`, `OffersStore.FindInventoryAsync` (comment: stock writes are conditional SQL),
  `QuotationStore.LockRequestAsync/FindRecipientAsync`, `ConsultationStore.*`, `CartStore` (item reads are tracked).
- **Create-or-get helpers: `FindBrandByNameAsync`, `FindCategoryByNameAsync`, `FindOpenBrandRequestAsync`,
  `FindOpenCategoryRequestAsync`.** Used only to answer 409/duplicate; the row is not mutated after the read.
- **Read back after save: `CreateVendorProductHandler` (line 297) and `UpdateVendorProductHandler` (line 487).**

## PERSISTENCE AUDIT — remaining, gate before S12

The audit proved every route that the S11 smoke and this scan reach. These state-changing routes have no
real-PostgreSQL "response equals the stored row" test yet, and the S4/S2 tests that cover them run on the
in-memory host, which is exactly what hid defect 1:

1. `POST /api/v1/admin/companies/{id}/approve` and `/reject` (S2 company approval) — status, approved_at, profile state.
2. `POST /api/v1/admin/brand-requests/{id}/approve|reject` and `/admin/category-requests/{id}/approve|reject` — brand/category creation and request status.
3. `POST /api/v1/vendor/products/import/preview` and `/import/{jobId}/confirm` — imported rows persisted.
4. `POST /api/v1/vendor/brand-requests` and `/vendor/category-requests` — new request rows.
5. `PATCH /api/v1/vendor/products/{id}` with `submitForReview=true` — revision row stored, product not edited.
6. S1 admin 2FA setup/enable/challenge persistence (sessions, 2FA secret state).
7. `POST /api/v1/admin/products/{id}/reject` when the same request also mutates notification rows (notification row is written; product is not).

Until each has a real-PostgreSQL test that reads the row back with a fresh `DbContext`, S11 stays
HARDENED and the S12 prompt carries this list as its first gate.

**Part 4 update:** items 1–7 now each have a real-PostgreSQL read-back test in
`apps/api/tests/SouqSmart.Tests/S11/Database/OnboardingPersistenceTests.cs` (9 tests) plus the
notification assertion in `GovernancePersistenceTests`. The structural guard is
`PersistenceReadbackMetaTests` with the registry `PersistenceReadbackRegistry.cs`.


## Part 4 — mutating-route read-back table (mechanical)

Source: the 98 mutating routes (POST, PUT, PATCH, DELETE) extracted from the served route
table in `s11-route-authorization-sweep.md` (160 routes). `42` have a named real-PostgreSQL
read-back test; `50` are in the frozen known-gap list of `PersistenceReadbackRegistry.cs`.
The meta-test `PersistenceReadbackMetaTests.Every_served_mutating_route_has_a_readback_entry_and_every_named_test_exists`
reads the real `EndpointDataSource` and fails on any served mutating route without a registry row
or any named test that does not exist or does not run on real PostgreSQL.

Not yet in this table: the handler method and the entity list per route, and the store loading
method (tracked / AsNoTracking). These are recorded in the tests for the 42 covered routes.

| # | Route | Read-back test | Status |
|---|---|---|---|
| 1 | `DELETE api/v1/account/addresses/{id:guid}` | `AccountPersistenceTests.Addresses_create_update_default_archive_and_refusals_are_stored` | covered (part 5) |
| 2 | `DELETE api/v1/cart/coupon` | GAP | known gap |
| 3 | `DELETE api/v1/cart/items/{itemId:guid}` | GAP | known gap |
| 4 | `DELETE api/v1/wishlist/items/{itemId:guid}` | GAP | known gap |
| 5 | `PATCH api/v1/account/addresses/{id:guid}` | `AccountPersistenceTests.Addresses_create_update_default_archive_and_refusals_are_stored` | covered (part 5) |
| 6 | `PATCH api/v1/account/profile` | `AccountPersistenceTests.Profile_patch_is_stored_and_an_invalid_patch_changes_nothing` | covered (part 5) |
| 7 | `PATCH api/v1/admin/companies/{id:guid}/status` | GAP | known gap |
| 8 | `PATCH api/v1/cart/items/{itemId:guid}` | GAP | known gap |
| 9 | `PATCH api/v1/notifications/{id:guid}/read` | GAP | known gap |
| 10 | `PATCH api/v1/quotations/{id:guid}` | GAP | known gap |
| 11 | `PATCH api/v1/reviews/{id:guid}` | `S11HttpTests.Reviews_enforce_purchase_eligibility_uniqueness_author_only_and_aggregates` | covered |
| 12 | `PATCH api/v1/vendor/inventory/{inventoryId:guid}` | GAP | known gap |
| 13 | `PATCH api/v1/vendor/offers/{offerId:guid}` | GAP | known gap |
| 14 | `PATCH api/v1/vendor/orders/{id:guid}/status` | `CodOrderTests.Cod_order_is_processed_shipped_and_delivered_then_captured_once_and_can_be_returned` | covered |
| 15 | `PATCH api/v1/vendor/products/{id:guid}` | `GovernancePersistenceTests.A_vendor_edit_of_a_draft_product_is_stored_in_postgresql` | covered |
| 16 | `PATCH api/v1/vendor/profile` | GAP | known gap |
| 17 | `PATCH api/v1/vendor/quotation-offers/{id:guid}` | GAP | known gap |
| 18 | `PATCH api/v1/vendor/selling-status` | GAP | known gap |
| 19 | `POST api/v1/account/addresses` | `AccountPersistenceTests.Addresses_create_update_default_archive_and_refusals_are_stored` | covered (part 5) |
| 20 | `POST api/v1/account/deactivate` | `AccountPersistenceTests.Deactivate_marks_the_account_and_revokes_the_sessions_in_postgresql` | covered (part 5) |
| 21 | `POST api/v1/account/switch-role` | `AccountPersistenceTests.Switch_role_stores_the_active_role_and_company_and_refuses_a_non_member` | covered (part 5) |
| 22 | `POST api/v1/admin/brand-requests/{id:guid}/approve` | `OnboardingPersistenceTests.Vendor_brand_request_and_admin_approval_persist_the_request_and_the_brand` | covered |
| 23 | `POST api/v1/admin/brand-requests/{id:guid}/reject` | `OnboardingPersistenceTests.Admin_brand_request_rejection_is_stored_and_creates_no_brand` | covered |
| 24 | `POST api/v1/admin/category-requests/{id:guid}/approve` | `OnboardingPersistenceTests.Vendor_category_request_and_admin_approval_persist_the_request_and_the_category` | covered |
| 25 | `POST api/v1/admin/category-requests/{id:guid}/reject` | `OnboardingPersistenceTests.Admin_category_request_rejection_is_stored_and_creates_no_category` | covered |
| 26 | `POST api/v1/admin/companies` | GAP | known gap |
| 27 | `POST api/v1/admin/companies/{id:guid}/approve` | `OnboardingPersistenceTests.Admin_company_approval_is_stored_with_the_notification` | covered |
| 28 | `POST api/v1/admin/companies/{id:guid}/reject` | `OnboardingPersistenceTests.Admin_company_rejection_is_stored_and_the_company_is_not_approved` | covered |
| 29 | `POST api/v1/admin/installations/{id:guid}/assign` | GAP | known gap |
| 30 | `POST api/v1/admin/payments/{id:guid}/confirm` | GAP | known gap |
| 31 | `POST api/v1/admin/products/{id:guid}/approve` | `GovernancePersistenceTests.Admin_approval_publishes_the_product_in_postgresql_not_only_in_the_response` | covered |
| 32 | `POST api/v1/admin/products/{id:guid}/reject` | `GovernancePersistenceTests.Admin_rejection_changes_the_review_only_and_leaves_the_product_unchanged` | covered |
| 33 | `POST api/v1/admin/quotations/{id:guid}/assign` | GAP | known gap |
| 34 | `POST api/v1/admin/returns/{id:guid}/approve` | `S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database` | covered |
| 35 | `POST api/v1/admin/returns/{id:guid}/inspect` | `S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database` | covered |
| 36 | `POST api/v1/admin/returns/{id:guid}/receive` | `S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database` | covered |
| 37 | `POST api/v1/admin/returns/{id:guid}/reject` | `S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database` | covered |
| 38 | `POST api/v1/admin/settlements` | GAP | known gap |
| 39 | `POST api/v1/auth/2fa/enable` | `OnboardingPersistenceTests.Two_factor_enrolment_is_stored_and_the_setup_sessions_are_revoked` | covered |
| 40 | `POST api/v1/auth/2fa/setup` | `OnboardingPersistenceTests.Two_factor_enrolment_is_stored_and_the_setup_sessions_are_revoked` | covered |
| 41 | `POST api/v1/auth/forgot-password` | `AuthPersistenceTests.Forgot_and_reset_password_replace_the_hash_and_revoke_all_sessions` | covered (part 5) |
| 42 | `POST api/v1/auth/google` | `AuthPersistenceTests.Google_sign_in_answers_not_configured_and_writes_nothing` | covered (part 5) |
| 43 | `POST api/v1/auth/login` | `AuthPersistenceTests.Login_stores_the_session_and_a_wrong_password_counts_a_failed_attempt` | covered (part 5) |
| 44 | `POST api/v1/auth/logout` | `AuthPersistenceTests.Logout_revokes_the_caller_session_or_every_session_with_all_devices` | covered (part 5) |
| 45 | `POST api/v1/auth/recover-2fa` | `AuthPersistenceTests.Recovery_code_consumes_once_revokes_old_sessions_and_rejects_reuse` | covered (part 5) |
| 46 | `POST api/v1/auth/register` | `AuthPersistenceTests.Register_stores_the_account_role_profile_and_token_and_refuses_a_duplicate` | covered (part 5) |
| 47 | `POST api/v1/auth/resend-code` | `AuthPersistenceTests.Resend_code_supersedes_the_old_token_and_answers_the_same_for_unknown_or_verified_emails` | covered (part 5) |
| 48 | `POST api/v1/auth/reset-password` | `AuthPersistenceTests.Forgot_and_reset_password_replace_the_hash_and_revoke_all_sessions` | covered (part 5) |
| 49 | `POST api/v1/auth/verify-2fa` | `AuthPersistenceTests.Two_factor_login_accepts_one_totp_code_once_and_rejects_a_replay` | covered (part 5) |
| 50 | `POST api/v1/auth/verify-email` | `AuthPersistenceTests.Verify_email_marks_the_account_consumes_the_token_and_creates_a_session` | covered (part 5) |
| 51 | `POST api/v1/cart/apply-coupon` | GAP | known gap |
| 52 | `POST api/v1/cart/items` | `CodOrderTests.Cod_order_is_processed_shipped_and_delivered_then_captured_once_and_can_be_returned` | covered |
| 53 | `POST api/v1/cart/merge` | GAP | known gap |
| 54 | `POST api/v1/checkout/confirm` | `CodOrderTests.Cod_order_is_processed_shipped_and_delivered_then_captured_once_and_can_be_returned` | covered |
| 55 | `POST api/v1/checkout/shipping-options` | GAP | known gap |
| 56 | `POST api/v1/checkout/validate` | GAP | known gap |
| 57 | `POST api/v1/compatibility/check` | GAP | known gap |
| 58 | `POST api/v1/consultations` | GAP | known gap |
| 59 | `POST api/v1/conversations` | `S11HttpTests.Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters` | covered |
| 60 | `POST api/v1/conversations/{id:guid}/messages` | `S11HttpTests.Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters` | covered |
| 61 | `POST api/v1/conversations/{id:guid}/read` | `S11HttpTests.Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters` | covered |
| 62 | `POST api/v1/files/uploads` | GAP | known gap |
| 63 | `POST api/v1/files/uploads/{id:guid}/complete` | GAP | known gap |
| 64 | `POST api/v1/installations` | GAP | known gap |
| 65 | `POST api/v1/installations/{id:guid}/confirm` | GAP | known gap |
| 66 | `POST api/v1/installations/{id:guid}/reschedule` | GAP | known gap |
| 67 | `POST api/v1/orders/{id:guid}/cancel` | `CodOrderTests.Cod_order_cancelled_before_shipping_restores_stock_once_and_never_captures_payment` | covered |
| 68 | `POST api/v1/payments` | GAP | known gap |
| 69 | `POST api/v1/payments/{id:guid}/retry` | GAP | known gap |
| 70 | `POST api/v1/payments/{id:guid}/transfer-proof` | GAP | known gap |
| 71 | `POST api/v1/products/{productId:guid}/stock-alerts` | GAP | known gap |
| 72 | `POST api/v1/products/compare` | GAP | known gap |
| 73 | `POST api/v1/provider/installations/{id:guid}/complete` | GAP | known gap |
| 74 | `POST api/v1/provider/installations/{id:guid}/fail` | GAP | known gap |
| 75 | `POST api/v1/provider/installations/{id:guid}/start` | GAP | known gap |
| 76 | `POST api/v1/quotations` | GAP | known gap |
| 77 | `POST api/v1/quotations/{id:guid}/accept-offer` | GAP | known gap |
| 78 | `POST api/v1/quotations/{id:guid}/cancel` | GAP | known gap |
| 79 | `POST api/v1/quotations/{id:guid}/compare` | GAP | known gap |
| 80 | `POST api/v1/quotations/{id:guid}/submit` | GAP | known gap |
| 81 | `POST api/v1/returns` | `S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database` | covered |
| 82 | `POST api/v1/returns/{id:guid}/cancel` | `S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database` | covered |
| 83 | `POST api/v1/returns/{id:guid}/ship` | `S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database` | covered |
| 84 | `POST api/v1/reviews` | `S11HttpTests.Reviews_enforce_purchase_eligibility_uniqueness_author_only_and_aggregates` | covered |
| 85 | `POST api/v1/support/tickets` | `S11HttpTests.Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters` | covered |
| 86 | `POST api/v1/vendor/application` | GAP | known gap |
| 87 | `POST api/v1/vendor/application/reopen` | GAP | known gap |
| 88 | `POST api/v1/vendor/brand-requests` | `OnboardingPersistenceTests.Vendor_brand_request_and_admin_approval_persist_the_request_and_the_brand` | covered |
| 89 | `POST api/v1/vendor/category-requests` | `OnboardingPersistenceTests.Vendor_category_request_and_admin_approval_persist_the_request_and_the_category` | covered |
| 90 | `POST api/v1/vendor/documents` | GAP | known gap |
| 91 | `POST api/v1/vendor/offers/{offerId:guid}/archive` | GAP | known gap |
| 92 | `POST api/v1/vendor/products` | GAP | known gap |
| 93 | `POST api/v1/vendor/products/{productId:guid}/offers` | GAP | known gap |
| 94 | `POST api/v1/vendor/products/import/confirm` | `OnboardingPersistenceTests.Import_preview_persists_the_job_and_confirm_persists_the_products_once` | covered |
| 95 | `POST api/v1/vendor/products/import/preview` | `OnboardingPersistenceTests.Import_preview_persists_the_job_and_confirm_persists_the_products_once` | covered |
| 96 | `POST api/v1/vendor/quotation-offers` | GAP | known gap |
| 97 | `POST api/v1/webhooks/payments/{provider}` | GAP | known gap |
| 98 | `POST api/v1/wishlist/items` | GAP | known gap |


## Part 5 — gap closure log

- **Group (a) account: 6 of 16 closed** (above). **Group (a) auth: 10 of 16 closed** by
  `AuthPersistenceTests` (9 tests): register, verify-email, resend-code, login, logout,
  forgot-password, reset-password, verify-2fa, recover-2fa, google. Group (a) is CLOSED.
- The frozen gap baseline is `PersistenceReadbackFrozenGaps.cs` (was 66, now 50; Maximum 50).
- Remaining gap groups: (b) 13 money routes (cart x5, checkout x2, admin/payments confirm,
  admin/settlements, payments x3, webhooks/payments); (c) 37 routes. See
  `phase-6-s11-hardening5-progress.md` for the exact list and the work order.
- No defect was found in the auth routes. Mutation proofs M34 (no `token.Consume` in
  verify-email) and M35 (no `session.Revoke` in logout) each made the named test FAIL, then passed
  again after the restore: the tests do fail when the route stops writing.
