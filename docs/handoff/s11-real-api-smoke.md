# S11 — real-API smoke (part 4: onboarding end to end, COD, rejection and resubmission)

Status: **PASSED — `SMOKE4 OK: 51 checks passed`** on 2026-12-25.
Redacted: the script printed check names only. No token, cookie, password, TOTP secret, connection
string, host, project ref or `.env` value appears in this file or in the run output.

## How it ran

- One separate API process (Release build, `ASPNETCORE_ENVIRONMENT=Development`, `PORT=5310`; the
  app's own `Program.cs` binds `0.0.0.0:<PORT>`) on a disposable local PostgreSQL 16.4 with all 15
  migrations applied from zero to a fresh database `souqsmart_smoke4` (host checked inside the
  command as `LOCAL`).
- `Auth:LogVerificationCodes=true` so the driver reads the e-mail verification code from the API
  log. Admin 2FA is enrolled through the real API with a TOTP code computed by the driver.
- The driver is a Node script with a cookie jar per actor, CSRF header (`X-CSRF-TOKEN`) and SPA
  `Origin`, sending every request through the real middleware.
- The smoke raised the rate-limit bursts through environment variables for its own client only.
- The database was dropped at cleanup. Part 3's 42-check smoke (returns, reviews, support) still
  describes the same API; this run replaces it and adds the onboarding, COD and product-review
  paths.

## SQL rows written outside the API (complete list)

1. `user_roles`: one row granting the `Admin` role to the registered admin user. No route and no
   seed job creates the first Admin (documented gap).
2. `file_assets` rows only, because upload answers 503 (OD-25): two `CompanyDocument` rows and one
   `ProductMedia` row, owned by the vendor user.

No other business state was seeded.

## Checks (the log, verbatim, values redacted)

```
STEP 1 admin: register, verify, grant Admin role (SQL role grant), 2FA through the API
  ok  admin: registered (201)
  ok  admin: verification code issued in the API log
  ok  admin: email verified (200)
  ok  admin: signed in (200)
  ok  admin: 2FA setup answered 200 with a secret
  ok  admin: 2FA enabled with a real TOTP code (200)
  ok  admin: login answers a 2FA challenge
  ok  admin: verify-2fa answered 200 (session with Admin role)
  ok  admin: admin route answers 200
STEP 2 vendor: register, verify, admin creates the company draft, documents attached through the API
  ok  vendor: registered (201)
  ok  vendor: verification code issued in the API log
  ok  vendor: email verified (200)
  ok  vendor: signed in (200)
  ok  company draft created by the admin route
  ok  company id is known
  ok  vendor: switched to the Vendor role (200)
  ok  vendor: two documents attached through POST /vendor/documents (201)
  ok  vendor: application submitted (200, PendingReview)
  ok  admin: company approved through the real route (200)
  ok  company is Approved in PostgreSQL
STEP 3 vendor: category request, product create with offer, submit, admin approve, Published read back
  ok  vendor: vendor mode active after approval (200)
  ok  vendor: category request created (201)
  ok  admin: category request approved (200)
  ok  category row created
  ok  vendor: product created with offer (201)
  ok  product review request is Pending
  ok  admin: product approved (200)
  ok  product is Published in PostgreSQL
  ok  vendor: draft offer activated (200)
  ok  offer is Active at 25
  ok  public product detail answers 200 (Published read back)
STEP 4 customer: register, verify, cart, COD checkout, vendor delivers, payment captured
  ok  customer: registered (201)
  ok  customer: verification code issued in the API log
  ok  customer: email verified (200)
  ok  customer: signed in (200)
  ok  customer: product added to the cart (200)
  ok  customer: COD checkout confirmed (200)
  ok  checkout returned order and vendor order ids
  ok  vendor: COD order moved to Processing (200)
  ok  vendor: COD order moved to Shipped (200)
  ok  vendor: COD order moved to Delivered (200)
  ok  order is Delivered in PostgreSQL
  ok  COD payment is Paid in PostgreSQL
STEP 5 rejection and resubmission
  ok  vendor: second product created for the rejection path (201)
  ok  admin: product rejected (200)
  ok  product is Draft in PostgreSQL after the rejection
  ok  vendor: product resubmitted (200)
  ok  a new Pending review request exists (revision 2)
  ok  admin: resubmitted product approved (200)
  ok  resubmitted product is Published in PostgreSQL
  ok  resubmitted revision is Approved
SMOKE4 OK: 51 checks passed
```

## Defects the smoke found (fixed, failing test first)

1. **Rejected product could not be resubmitted and approved.** A Draft product's
   `PATCH /vendor/products/{id}` with `submitForReview=true` left the live row unchanged, so the
   approval's live-row hash check answered 409 CONFLICT; a resubmission with no further field
   change created no review at all. Fixed in `UpdateVendorProductHandler`; test
   `ProductRevisionTests.Rejected_product_is_edited_resubmitted_and_approved_then_published`.
2. **A published product's revision could not be approved.** The live-row hash check always failed
   for a proposal, and `publishImmediately` (default true) tried to publish a Published product
   again. Fixed in `ApproveProductHandler`; test
   `ProductRevisionTests.Published_product_revision_is_submitted_and_approved_and_applies_the_snapshot`.

The first COD attempt in part 3 also showed the COD defect (`PendingPayment → Processing` refused);
fixed in `aa70a61` and proven by `CodOrderTests`.

## Documented gaps this smoke shows

- No route creates the first Admin user; one `user_roles` row was seeded.
- No vendor route creates the company draft; admin `POST /admin/companies` does.
- Upload answers 503 (OD-25); file asset rows were seeded, documents and media were attached
  through the real routes.

## Not verified by this smoke

- Upload of real bytes (object storage 503, OD-25).
- Return decision by the owner (gated `POLICY_TBD`) and every refund path (gated
  `FEATURE_DISABLED`).
- Review moderation, ticket assignment (S13), consultations admin/provider routes (S13).
- Rate limits on a proxied or multi-instance deployment.
