# Phase 5 — Decision resolution

Status: **decided** · Date: 2026-12-08 · Supersedes nothing; it resolves the items Phase 2–4 left open for S1.

Inputs: `open-decisions.md`, `phase-2-api-contract.md` §4 (A-1…A-5), `phase-3-architecture.md` §4 (A-6…A-9), `04-implementation-slices.md` §4, `02-proposed-additions.md`.

**No historical decision is rewritten.** Where a Phase 1 or Phase 2 statement changes, this document records an amendment and the owning document carries an "Amendment (Phase 5)" block that points here.

---

## 1. Amendment decisions

### A-7 — Inventory and stock decrement timing → **ACCEPTED**

Adopted lifecycle:

| Event | `QuantityOnHand` | `QuantityReserved` | `InventoryTransaction` |
|---|---|---|---|
| Reservation created (checkout confirm) | unchanged | **+qty** | `Reserve` |
| Reservation confirmed (payment captured) | unchanged | unchanged | — (the hold becomes a sale hold) |
| Order cancelled / reservation expired / released | unchanged | **−qty** | `Release` / `ReservationExpired` |
| Order fulfilled (shipment delivered / vendor order completed) | **−qty** | **−qty** | `Fulfil` |

Rules that follow: `AvailableQuantity = QuantityOnHand − QuantityReserved` is always derived, never stored; the database check `0 ≤ reserved ≤ on_hand` is the backstop; fulfilment decrements both columns in one statement so a double fulfilment cannot happen (the guard is the order line's shipped/completed state).

Why this shape: a paid order that is later cancelled before shipping must not need stock "re-added"; keeping on-hand intact until fulfilment means **every** quantity change has exactly one ledger row and exactly one direction.

Phase 1 said "decrement on confirm". That wording is amended by **AM-01** in `01-amendments.md`; the transitions themselves are unchanged.

### A-8 — Partial expiry index → **ACCEPTED**

`inventory_reservations (expires_at) WHERE status = 'Active'`. Created in the S5 migration. The sweeper query in ADR-05 depends on it; a full-table index would scan terminal rows forever.

### A-9 — `Staff` role → **ACCEPTED (first-class role)**

| Aspect | Decision |
|---|---|
| Model | a `Role` row with `Code = "Staff"`, assigned through `UserRole` like every other role. **No boolean flag.** |
| Permissions | a closed catalogue (§2). `Staff` holds the support/read subset; it does **not** inherit `Admin`. |
| Company scope | `Staff` has **no** vendor capability and no company context; company-scoped permissions stay isolated (INV-02/INV-03). |
| `GET /auth/me` | returns the **effective** permission list for the caller (union of role permissions, minus anything the account state forbids). |
| S1 scope | the role row, the catalogue, and the `/auth/me` projection. Support actions that use the staff permissions arrive in S11/S13; the permissions exist from S1 so the frontend can gate UI. |
| Tests | Staff cannot call an admin-only capability; Staff cannot read another user's profile; Staff cannot acquire a company context. |

### A-6 — `Session.ActiveCompanyId` → **ACCEPTED, implemented in S2**

The column needs `Company`, which S2 creates. S1 ships `POST /account/switch-role` in **customer mode only**; vendor mode is enabled in S2 in the same change that adds the column.

---

## 2. Phase 2 amendments A-1…A-5

| Ref | Original recommendation | Verification against Phase 3/4 | Decision |
|---|---|---|---|
| A-1 | `POST /vendor/application` performs `Rejected → Draft → PendingReview` as one audited operation because §11 requires `Reopen` with no route | compatible, but two transitions in one command violates ADR-03's "one aggregate transition per command" | **MODIFIED** — the two-step behaviour is replaced by an explicit route (`PA-03`, accepted, S2). S2 implements `Rejected → Draft` and then the existing submit; the combined shortcut is withdrawn |
| A-2 | Vendor selling pause is a `SellingPaused` flag, not a `CompanyStatus` transition | compatible with §11 and INV-08 | **ACCEPTED** |
| A-3 | `InstallationAppointment` gains `Requested/Scheduled/InProgress/Completed/Failed/Cancelled/Rescheduled` | compatible; extends the appointment, not the request | **ACCEPTED** |
| A-4 | A `GET` never performs `Submitted → Viewed`; the transition moves to `POST /quotations/:id/compare` (and an optional detail read) | compatible with ADR-02 ("queries never mutate") | **ACCEPTED**; the optional detail read `PA-23` is **deferred** — compare already covers the customer's viewing |
| A-5 | Vendors see only the **area** (governorate/city) of a quotation address until their offer is accepted | compatible; privacy-conservative, no contract change needed | **ACCEPTED** as the working rule; the privacy policy itself remains `TBD(OD-04)` |

---

## 3. `PA-55`…`PA-57` — upload routes → **ACCEPTED as baseline routes**

They are no longer "proposed". The definitions move to `docs/backend/contracts/files.md` and the traceability/route counts include them.

| Route | Purpose |
|---|---|
| `POST /files/uploads` | declare an upload, receive a short-lived signed upload target + `FileAssetId` |
| `POST /files/uploads/:id/complete` | confirm the upload finished, start scanning |
| `GET /files/:id` | authorised metadata + short-lived signed read URL |

**Implementation slice: S2, not S1.** S1 has no route that consumes a file; building storage before its first consumer would ship an unused upload surface. S1 still creates the `file_assets` table (already in the S1 migration plan), so S2 adds routes and an adapter, not a migration.

Storage rules (unchanged from ADR-12): private bucket, per-purpose MIME/size allow-list, scan state, ownership re-checked on every read, no credential ever returned.

---

## 4. The eight blocking proposal groups — decisions

Rule applied: accept the **minimum** routes that make the documented workflow operable; defer anything not needed for the current release; reject anything an existing baseline route already covers.

| # | Group | PAs | Workflow that cannot finish without it | Minimum routes | Baseline route can satisfy? | Decision | Slice | Depends on |
|---|---|---|---|---|---|---|---|---|
| 1 | Vendor application reopen | PA-03 | `Rejected → Draft → resubmit` (§11 requires `Reopen`; the registry has no route) | 1: `POST /vendor/application/reopen` | no | **ACCEPT** | S2 | S2 entities |
| 2 | Brand / category request decisions | PA-15…PA-20 | a vendor creates a request (baseline) that nobody can decide | 6: list+approve+reject for brands and for categories | no | **ACCEPT** | S4 | `Brand`, `Category` |
| 3 | Shipment management | PA-25…PA-29 | `ShipPartial`/`ShipAll`/`Deliver` need a shipment, events and POD evidence (INV-62) | 5: list, create, update, events, POD | no | **ACCEPT** | S7 | `Shipment` |
| 4 | Provider surface | PA-30…PA-35 | `Requested → Assigned → Scheduled → InProgress → Completed` is unreachable for a provider | 6: admin queue+assign, provider list/start/complete/fail | no | **ACCEPT** | S10 | `InstallationRequest` |
| 5 | Refund processing | PA-36…PA-41 | a refund cannot be requested, approved, processed or confirmed; a bank transfer never becomes `Paid` (INV-41) | 6: admin list/create/approve/process, customer view, transfer confirmation | no | **ACCEPT** | S8 | `Refund`, `Payment` |
| 6 | Returns workflow | PA-42…PA-46 | a return can be created but never decided, inspected or refunded (INV-61) | 5: approve, reject, inspect, customer cancel, customer ship | no | **ACCEPT** | S11 | `ReturnRequest`, `Refund` |
| 7 | Quotation assignment | PA-22 | `Submitted → Open` has no route, so no vendor is ever assigned | 1: `POST /admin/quotations/:id/assign` | no | **ACCEPT** | S9 | `QuotationRecipient` |
| 8 | File assets | PA-55…PA-57 | every `fileAssetId` field is unfillable | 3 (see §3) | no | **ACCEPT** | S2 | `FileAsset` |

**Deferred (not blocking, explicitly not accepted now):** PA-01, PA-02, PA-04, PA-05 (application status/revision/document listing — useful, but `GET /vendor/profile` already returns application state and documents); PA-06…PA-11 (session list, 2FA setup, email change — `POST /auth/verify-2fa` works without an enrolment route only if a secret exists; **enrolment is the one gap**, see §7); PA-12…PA-14 (request-changes, company-documents review, product review queue — the reject path covers the workflow, the queue is a convenience over `GET /admin/products?awaitingReview=true`); PA-21 (company members list); PA-23 (single offer read); PA-24 (explicit withdraw — `PATCH` with `withdraw` covers it); PA-47…PA-50 (staff ticket queue/actions — S11 may request them); PA-51…PA-53 (stock alert list/cancel/vendor signal); PA-54 (import job status); PA-58 (force-cancel — the vendor/admin cancel path covers the current release); PA-59…PA-61 (settlement transitions — `POST /admin/settlements` creates a draft and `GET` reads it; paying a settlement is not in the current release); PA-62 (read-all notifications).

**Rejected (duplicate of an existing route):** none of the eight groups. Previously rejected items (order delete, admin status write, review delete, secret read, direct publish, reserved-quantity edit, all-stock offers) stay rejected in `02-proposed-additions.md` and are not revisited.

---

## 5. Route count after this phase

| Set | Before | Accepted now | After |
|---|---:|---:|---:|
| Baseline spec routes | 150 | 0 | **150** |
| Accepted former proposals | 0 | **33** | **33** |
| **Official routes** | 150 | 36 (PA-08/PA-09 in Phase 5.1, `recover-2fa` in Phase 5.2) | **186** |
| Still proposed (not baseline) | 62 | −33 | **29** |

Accepted list (33): PA-03, PA-15…PA-20 (6), PA-22, PA-25…PA-29 (5), PA-30…PA-35 (6), PA-36…PA-41 (6), PA-42…PA-46 (5), PA-55…PA-57 (3). = 1+6+1+5+6+6+5+3 = 33.

S1 implements **20 of the 150** baseline routes and **0** accepted proposals.

---

## 6. Updated slice and migration ownership

| Slice | Routes before | Accepted now | After | Migration |
|---|---:|---:|---:|---|
| S1 | 20 | **+3** (PA-08, PA-09, `recover-2fa`) | **23** | `InitialIdentityAndPlatform` + `TwoFactorRecoveryCodes` |
| S2 | 11 | **+4** (PA-03, PA-55…57) | **15** | `CompaniesAndMembership` (no new table; routes only) |
| S3 | 10 | 0 | 10 | `CatalogCore` |
| S4 | 11 | **+6** | **17** | `CatalogGovernance` |
| S5 | 9 | 0 | 9 | `OffersInventoryAndReservations` |
| S6 | 10 | 0 | 10 | `CartWishlistAndCoupons` |
| S7 | 12 | **+5** | **17** | `OrdersAndFulfilment` |
| S8 | 11 | **+6** | **17** | `FinanceAndSettlements` |
| S9 | 16 | **+1** | **17** | `Quotations` |
| S10 | 8 | **+6** | **14** | `InstallationAndConsultation` |
| S11 | 14 | **+5** | **19** | `AfterSalesAndSupport` |
| S12 | 10 | 0 | 10 | `MarketingSubscriptionsAndContent` |
| S13 | 8 | 0 | 8 | none |
| **Total** | **150** | **+36** | **186** | 13 migrations (S1 now has two) |

Migration ownership does not change: every accepted route reads or writes tables that an existing slice already creates. **No new table, no new migration, no re-ordering.**

---

## 7. Blockers closed for S1, and what remains

| Item | State after this document |
|---|---|
| A-7 stock timing | **closed** (AM-01 written in `01-amendments.md`) |
| A-8 expiry index | **closed** (S5 migration task) |
| A-9 Staff role | **closed** (S1 implements the row, catalogue and projection) |
| A-6 company context | closed as a plan; **implemented in S2** — `sessions.active_company_id` set only by `POST /account/switch-role` after a server-side membership check, re-validated on every request, foreign/missing company → `404`, invalid context → `401` |
| G-01 fallback 404 envelope | **closed in S1** (aligned to `ErrorResponse`, `ROUTE_NOT_FOUND`); the existing test is updated |
| G-05 warnings as errors | **closed in S1** (`TreatWarningsAsErrors=true`) |
| G-10 unique violation → `409` | **closed in S1** (DbContext-level mapping for S1 constraints) |
| PA-55…PA-57 | accepted, **implemented in S2** (fail closed with `503 STORAGE_NOT_CONFIGURED` until a deployment configures storage; ADR-12 makes the vendor deployment configuration, so OD-25 stays closed — see `docs/handoff/phase-6-s2-readiness-audit.md`) |
| Two-factor **enrolment** | **closed in Phase 5.1** — PA-08 (`2fa/setup`) and PA-09 (`2fa/enable`) are accepted and implemented in S1. A privileged account without a factor gets a setup-only session (no roles, no permissions); a code is accepted once per 30 s step |
| Rate limiting (OD-39, ADR-13) | **closed in Phase 5.2** — token buckets per address and per account on every credential route, `429 RATE_LIMITED` + `Retry-After`, limits in configuration. Per-route quotas of `02-api-contract.md` §9 are unified into one pair; the divergence is recorded in the contract |
| Two-factor **recovery** | **closed in Phase 5.2** — 10 single-use codes issued once at enrolment, stored as `SHA-256(userId + code)`, consumed by one conditional `UPDATE`, `POST /auth/recover-2fa` sign-in path that revokes every session. ADR-15 |
| OD-01…OD-08, OD-22, OD-30, OD-44 | **open**, feature-gated, not touched |

---

## 8. What this document does not change

No Phase 3 ADR is superseded. The authentication transport (ADR-04), the transaction model (ADR-10), the outbox (ADR-07), the OpenAPI strategy (ADR-08) and the authorization model (ADR-09) stay as written. A-7 refines an inventory rule inside INV-16/INV-17; it does not change a decision record.
