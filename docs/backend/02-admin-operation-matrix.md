# Phase 2 — Admin operation matrix (OD-11)

Status: **design** · Date: 2026-12-08 · Implements OD-11 **CLOSED-DEFAULT** (explicit per-resource matrix, never blanket CRUD).

Legend: **L** list · **D** detail · **C** create · **U** update · **A** archive. `—` = not allowed. `SA` = `superadmin` only. `AD` = `admin`. `ST` = `staff` (read subset). Every allowed cell names the **uniqueness / guard** and the **audit rule**. Every admin call is audited (OD-22); the column records what is specifically captured.

Global rules:

1. **No hard delete anywhere.** "A" means archive (`ArchivedAt`) or a terminal status. Orders, payments, invoices, settlements, refunds, transactions and audit logs are never archived either — they are immutable.
2. Archive requires no open obligations (open orders, unsettled balance); otherwise `409` naming the blockers.
3. All writes require `If-Match` (global contract §8) and an `AuditLog` row in the same transaction.
4. Destructive/irreversible actions are `superadmin`; everything else `admin`. `staff` never writes.
5. Financial and legal values (commission, tax, settlement schedule, return window) are configuration, not per-row admin edits, until OD-01…OD-06 close.

## The 13 admin resource groups

| Group | L | D | C | U | A | Who | Uniqueness / guard | Audit |
|---|---|---|---|---|---|---|---|---|
| `/admin/categories` | ✅ | ✅ | ✅ AD | ✅ AD | ✅ SA | create/update by `admin`, archive by `superadmin` | unique `(parentId, slug)`; cannot archive a category with published products or children; both languages required | name/slug/parent before+after; actor |
| `/admin/attributes` | ✅ | ✅ | ✅ AD | ✅ AD | ✅ SA | as categories | unique `code`; `dataType` immutable after first use; cannot delete a value referenced by a published variant | code, `isFilterable`, values added/removed |
| `/admin/brands` | ✅ | ✅ | ✅ AD | ✅ AD | ✅ SA | as categories | unique normalized `nameEn` + `slug`; merging brands is a separate proposed operation (not a U) | merge/rename captured with the affected product count |
| `/admin/commission-rules` | ✅ | ✅ | ✅ SA | ✅ SA | ✅ SA | `superadmin` only — money policy | effective-date ranges must not overlap for the same scope+priority; rate within configured bounds; **rates are TBD(OD-02)** and the route returns `POLICY_TBD` until policy is approved | full before+after, effective dates, approver |
| `/admin/compatibility-rules` | ✅ | ✅ | ✅ AD | ✅ AD | ✅ SA | publish requires verified evidence (INV-18) | unique `(sourceVariant, targetVariant, ruleType)`; `Conditional` needs both condition texts; no publish without verifier+timestamp+reference | evidence reference, verifier, publish decision |
| `/admin/shipping-rates` | ✅ | ✅ | ✅ AD | ✅ AD | ✅ SA | `admin` | unique `(serviceArea, method, weightBand?)`; cannot remove a rate used by an open shipment; **carrier contracts are TBD(OD-05)** | rate before+after, affected areas |
| `/admin/service-providers` | ✅ | ✅ | ✅ AD | ✅ AD | ✅ SA | `admin` | unique contact identity; qualification documents required before `Active`; provider sees only its own assignments (INV-62) | qualification, assignment changes, status |
| `/admin/promotions` | ✅ | ✅ | ✅ AD | ✅ AD | ✅ SA | `admin` approves vendor promotions, `superadmin` archives | coupon code unique platform-wide; scope+value immutable while `Active`; **discount funding TBD(OD-02)** | approval decision, scope, value, funding note |
| `/admin/subscription-plans` | ✅ | ✅ | ✅ SA | ✅ SA | ✅ SA | `superadmin` — pricing | unique `code`; a plan with active subscribers cannot be archived (must be retired instead: `isActive=false`); **prices TBD(OD-01)** | every price and entitlement change with effective date |
| `/admin/campaigns` | ✅ | ✅ | — (vendor creates; admin reviews) | ✅ AD (approve/pause) | ✅ SA | `admin` review | creative change after approval requires re-approval; budget decrease after spend refused; **billing model TBD(OD-02)** | approval, pause, spend adjustments |
| `/admin/content` | ✅ | ✅ | ✅ AD | ✅ AD | ✅ SA | `admin` | unique `key` per section; publishing requires both languages; rich content may be JSONB but its **schema is fixed** and validated | publish/unpublish with version |
| `/admin/settings` | ✅ | ✅ | — | ✅ SA | — | `superadmin` only | key/value with a declared type and default; secrets are **never** settings (they live in configuration/secret store and are `<redacted>`); changing a policy key requires the OD reference in the reason | key, old value (redacted for sensitive types), new value, reason, OD reference |
| `/admin/staff` | ✅ | ✅ | ✅ SA | ✅ SA | ✅ SA | `superadmin` — privilege | unique email; roles assigned explicitly; cannot remove the last `SuperAdmin`; 2FA mandatory before the account is active (INV-05) | invitation, role grant/revoke, 2FA state |

**Not in any group's matrix:** create or delete of orders, payments, invoices, settlements, refunds, financial transactions, audit logs, reviews' history, messages, status history. They simply have no C/A operation, which is why the registry exposes no such route.

## Order and financial records — explicit prohibition

| Record | List | Detail | Create via admin | Update | Archive / delete |
|---|---|---|---|---|---|
| Order | ✅ | ✅ | — (created by checkout/quotation only) | — (status derived) | — (Super Admin force-cancel is a status transition, not a delete) |
| VendorOrder | ✅ | ✅ | — | — (status via vendor route; admin cancel is a transition) | — |
| OrderItem | via order | via order | — | — (snapshot immutable, INV-32) | — |
| Payment / PaymentGroup | ✅ | ✅ | — (admin confirms a transfer, which is a transition) | — | — |
| Invoice | ✅ | ✅ | system | — (a wrong invoice is `Void`, INV-48) | — |
| Refund | ✅ | ✅ | admin requests/approves (proposed route) | — (state transitions only) | — |
| Settlement | ✅ | ✅ | ✅ draft generation | — (approve/process are transitions) | — |
| FinancialTransaction | ✅ | ✅ | system (append-only) | — | — |
| AuditLog | ✅ | ✅ | system (append-only) | — | — |

## Unique-constraint map used by the matrix

These are the database-level guards the matrix relies on (Phase 1 owns the definitions):

| Guard | Purpose |
|---|---|
| `(parentId, slug)` on category | no duplicate siblings |
| `code` on attribute / plan (`code`) / content (`key`) | stable machine keys |
| normalized `nameEn` + `slug` on brand | no duplicate brands (also used by vendor requests) |
| `(sourceVariant, targetVariant, ruleType)` on compatibility | one rule per pair+type |
| `(serviceArea, method, weightBand)` on shipping rate | no overlapping rates |
| `(company, period)` on settlement | INV-46 |
| `(provider, providerReference)` on payment | INV-42 (webhooks) |
| `code` on coupon | no duplicate codes |
| partial unique on `is_default` / `is_primary` | INV-12 |
| partial unique `(variant, company) where archived_at is null` on offer | INV-13 |

A matrix cell that depends on a guard not listed here is a defect in this table, not in implementation.

## Reviewer separation

- The **creator** of a company/product review request never approves it: `CompanyApprovalReview.ReviewerId` must differ from the submitter's user id. A company cannot approve itself (§11 forbidden transitions).
- Two reviewers cannot both decide: `If-Match` + the review row's status guard makes one decision win.
- `superadmin` is not a licence to bypass a guard: it changes *who may call*, never *whether the transition is legal*.
