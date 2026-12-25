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
