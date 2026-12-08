# Phase 4 — Delivery plan

Status: **plan** · Date: 2026-12-08 · Companion: `04-implementation-slices.md`, `04-dependency-graph.md`, `04-acceptance-matrix.md`

The plan is expressed in **slice order**, not calendar dates: the team size and velocity are unknown, and a date invented here would be a guess. What is fixed is the order, the parallelism, the gates, and what must be decided before each slice can ship.

---

## 1. Delivery waves

| Wave | Slices | Outcome the business can see | Gate to leave the wave |
|---|---|---|---|
| **W0 — Foundation** | S1 | A user can register, verify, log in (admins with 2FA), edit a profile, manage addresses, read notifications; files can be uploaded and referenced | auth + CSRF + authorization pipeline proven; anonymous-route matrix passes; no unrelated table created |
| **W1 — Supply side** | S2 + S3 (parallel), then S4, S5 | A company can apply and be approved; the catalog is browsable; vendors submit products; offers and stock exist | a vendor can create an offer on an approved product; review and publish guards hold; stock ledger reconciles |
| **W2 — Demand side** | S6 → S7 | A buyer can fill a cart, check out, get an order split per vendor, and a vendor can fulfil | last-unit race, double-submit, expiry sweep and order-status derivation proven |
| **W3 — Money** | S8 | Payments captured by verified webhook, transfers confirmed, refunds, invoices, ledger, settlements | duplicate webhook, over-refund, double payout and settlement formula proven |
| **W4 — Growth** | S9, S10, S11, S12 (parallel after S8) | Quotations, installation/consultation, returns/reviews/support, promotions and plans | each slice's dead-end proposal decided (see §5) |
| **W5 — Oversight** | S13 | Admin console reads the platform | dashboard counts reconcile with list routes; reports reconcile with settlement formulas |

A wave ships as a unit **only if** every slice in it meets its acceptance matrix. Partial waves are allowed internally but the wave is not "done" until all its slices are.

---

## 2. Sequencing constraints inside a wave

| Wave | Serial part | Parallel part | Why |
|---|---|---|---|
| W1 | S2 and S3 in parallel → S4 (needs both) → S5 (needs S3+S4) | S2 ‖ S3 | the shared catalog has no `CompanyId`; only S4 joins them |
| W2 | S6 → S7 | none | a cart needs offers; an order needs a cart |
| W3 | S8 | none | a payment needs an order; everything financial follows it |
| W4 | S9 needs S7+S8 | S9 ‖ S10 ‖ S11 ‖ S12 | independent tables; S10 needs only S7, S11 needs S8, S12 needs S7 |
| W5 | S13 last | none | pure projections over W1–W4 |

**Recommended staffing shape** (not a commitment): one backend stream on the critical path (S1→S2→S4→S5→S6→S7→S8), one backend stream on S3, and a frontend stream that starts against S1's auth and S3's catalog while W1 is in progress.

---

## 3. Frontend work that can start before the backend slice exists

The Phase 2 contract is frozen, so the three Next.js apps can build against **generated types + mocks** before a route is implemented:

| Frontend work | Backend dependency | When it can start |
|---|---|---|
| Auth screens + session handling | S1 | during W0 (contract + CSRF shape are decided) |
| Catalog browse, filters, facets | S3 | during W0/W1 |
| Vendor onboarding wizard | S2 | during W1 |
| Product submission + import UI | S4 | during W1 |
| Offers + inventory screens | S5 | during W1 |
| Cart + wishlist | S6 | during W2 |
| Checkout flow | S7 | during W2 (prices/stock final at S7) |
| Payment screens | S8 | during W3 |
| Admin console shell | S13 | during W5 (reads only) |

Rule: the frontend never hand-writes a request shape (ADR-08); it consumes generated types, so a contract change appears as a compile error rather than a runtime `404`.

---

## 4. Feature flags

Every gated capability is off at launch and controlled by configuration, never by a code edit (OD-07, OD-01…OD-06).

| Flag | Gates | Slice | Default | Closes with |
|---|---|---|---|---|
| `subscriptions.enabled` | `GET /subscription-plans`, `GET|POST /vendor/subscription` | S12 | **off** | OD-01 (plan catalogue, pricing, entitlements) |
| `campaigns.enabled` | `/vendor/campaigns` (3 routes) | S12 | **off** | OD-02, OD-03 (funding model, billing, provider) |
| `promotions.paid_placements` | curated placements in `POST /vendor/promotions` | S12 | **off** | OD-02 |
| `sms.enabled` | SMS channel behind `Notification` delivery | S1 (adapter), S12 (delivery) | **off** | OD-37 |
| `payments.card` | card method in `POST /payments` | S8 | **off** | OD-03 (provider) |
| `payments.cod` | cash on delivery | S8 | **on** (model only) | — |
| `payments.bank_transfer` | bank transfer + proof | S8 | **on** (model only) | — |
| `multi_currency` | `Money.Currency` beyond EGP | all money slices | **off** | OD-08 |
| `consultations.paid` | a price on a consultation | S10 | **off** | OD-01 |
| `installation.paid` | installation as a paid line | S10 | **off** | OD-05 |
| `returns.window` | the return-window job and eligibility | S11 | **off until a window is configured** | OD-04 |
| `tax.enabled` | tax computation and invoice tax lines | S7/S8 | **off until a rate is configured** | OD-04 |
| `search.external` | reserved, unused | S3 | **off** | OD-28 (only if volume demands) |

Contract behaviour when a flag is off: `403 FEATURE_DISABLED` for a whole route, `403 POLICY_TBD` when the route exists but a required policy value is unset. There is no "silently return zero".

---

## 5. Policy and decision items that must close before a slice ships

| Slice | Blocking decision | Why it cannot ship without it | If it stays open |
|---|---|---|---|
| S1 | **PA-55…PA-57 (file upload)** — not an OD, an accepted-route decision | every `fileAssetId` field (documents, media, proofs) has no way to be filled | S2 document upload cannot be exercised; S2 blocks |
| S2 | — (company approval workflow is decided) | | |
| S4 | **PA-15…PA-20** (brand/category decisions) | requests can be created and never decided — a dead end | feature incomplete but not broken; acceptable as a documented gap |
| S5 | OD-02 (commission source) **only for pricing display**; publishing still works with `null` | offers can be created without a commission rate | `TBD` fields, no guessing |
| S7 | **A-7** (stock decrement timing) — a Phase 1 amendment, not a policy | it changes observable `QuantityOnHand` behaviour | cannot merge the orders migration safely |
| S7 | OD-03 (payment methods available) is **not** blocking: COD/transfer work as models | | card method stays `PAYMENT_METHOD_UNAVAILABLE` |
| S8 | OD-03 (provider) for real capture; OD-02 for commission amounts in settlements | a settlement cannot be computed honestly without a commission rule | manual/COD only; settlements return `POLICY_TBD` |
| S9 | **PA-22** (admin assignment) | `Submitted → Open` is unreachable | quotations are created but never opened to vendors |
| S9 | OD-04 (offer terms wording in PDF, if legally required) | PDF content | PDF ships with customer-provided content only |
| S10 | **PA-30…PA-35** (provider surface) | providers cannot act | installation requests are created but never completed |
| S11 | **PA-42…PA-46** (return decisions) | returns can be requested but never approved/refunded | feature incomplete |
| S11 | OD-04 (return window, warranty length, review edit window) | eligibility windows | `RETURN_WINDOW_CLOSED` cannot be evaluated; flag off |
| S12 | OD-01, OD-02, OD-03 | pricing and billing | all gated off (default) |
| S13 | none | reads only | |

**This is the decision the user must make before W2 and W4:** accept the eight blocking PA families, or accept that those slices ship with a documented dead end. Silently shipping the dead end is not an option the plan allows.

---

## 6. Quality gates per slice (all must pass before merge)

| Gate | Detail |
|---|---|
| Build | `dotnet build -c Release` → 0 warnings, 0 errors (**G-05** must be fixed in S1: `TreatWarningsAsErrors` becomes `true` in `Directory.Build.props`, approved as a one-line change) |
| Existing tests | the 63 baseline tests stay green in every slice |
| Slice tests | the acceptance matrix for the slice (`04-acceptance-matrix.md`) |
| Migration | exactly one; applies on empty DB; reverses per the rollback posture; no later-slice table |
| Contract | every served route is documented; the OpenAPI artifact regenerates without an undocumented route; **coverage report** updated (150 documented / N implemented) |
| Authorization | the endpoint matrix test passes: every non-public route is `401` for anonymous; cross-tenant reads are `404` |
| Secrets | no secret, host, connection string or key in the diff; `.env` untouched |
| Docs | the slice's routes match `contracts/*.md`; any deviation documented in the handoff |

---

## 7. Risk register

| # | Risk | Likelihood | Impact | Mitigation | Owner |
|---|---|---|---|---|---|
| R-01 | **S7 is too large** (checkout + orders + fulfilment + 2 jobs + idempotency + UoW) | high | slip in the critical path, money bugs | split internally into 7a (checkout/orders) and 7b (vendor fulfilment + jobs) while keeping **one** migration; the slice is not "done" until 7b | backend lead |
| R-02 | **Auth transport assumption fails** (frontends land on different registrable domains or preview URLs) | medium | auth rework in every frontend | ADR-04 §6.1 trigger list; decide the production domain plan **before S1 ships**; the fallback (hybrid B2) is pre-specified | product + platform |
| R-03 | **A-7 unresolved** at S7 | medium | stock counted wrong or migration rewritten | close A-7 in S5 review, before the orders migration | user + domain owner |
| R-04 | **Blocking PA families rejected late** (uploads, returns, refunds, provider surface, quotation assignment) | high | slices ship with dead ends; frontends cannot complete flows | decide all eight in W0; the plan lists them; no silent workaround | user |
| R-05 | **Policy (OD-01…OD-06) stays open** past W3 | medium | settlements and returns cannot compute money | feature gates keep the system honest; sell "manual settlement" explicitly or close OD-02 | business |
| R-06 | **Concurrency bugs found late** (RACE tests written after the feature) | medium | oversell / double charge in production | RACE tests are part of the slice's exit criteria, not a later task | backend |
| R-07 | **Search performance** (jsonb filters + facets) | medium | slow catalog, lost conversion | measure at S3 with realistic data; the normalisation path (OD-44) is pre-planned | backend |
| R-08 | **OpenAPI drift** (controllers without contract entries) | high if CI gates are skipped | broken generated clients | ADR-08 four CI gates are part of S1, not "later" | platform |
| R-09 | **Admin read auditing cost** (one row per request) | low | write amplification on a hot page | batch one row per request (already specified), monitor in S13 | backend |
| R-10 | **Worker inside the API process** is scaled horizontally and duplicates work | low | wasted CPU, possible confusion | claim semantics make it correct; document the throughput limit (ADR-06) | platform |
| R-11 | **Two frontends diverge on generated types** after a contract change | medium | runtime errors | generated types + drift gate in CI (ADR-08) | frontend |
| R-12 | **Hosted database migration without approval** | low | production data risk | migrations are a separate approved step; CI uses ephemeral containers only | platform |

---

## 8. Rollout posture

- Slices merge to the working branch; the hosted database is migrated only on an explicit, approved step per wave, never per commit.
- Each wave has a rollback plan at the **application** level (previous container image) because the database is forward-only from W2 onward.
- Feature flags let a wave ship "dark" (routes present, behaviour gated) so the frontend can integrate before the business policy is approved.
- No slice is "released" on the basis of a build passing; the wave gate is the acceptance matrix.

---

## 9. What this plan does not decide

- Calendar dates, team size and budget (unknown inputs).
- Which PA families to accept (user decision, §5).
- The payment/email/storage vendors (OD-03/OD-25/OD-37).
- Any commercial or legal policy.

## 10. Phase 5 resolution of the gate table

The eight blocking groups in §5 are **decided** (`05-decision-resolution.md` §4). All eight are **ACCEPT** with a minimum route set; four of them (PA-15…PA-20, PA-22, PA-30…PA-35, PA-42…PA-46) are single-workflow completions, and the upload family (PA-55…PA-57) is scheduled to **S2**, not S1.

| Slice | Gate before Phase 5 | State after Phase 5 |
|---|---|---|
| S1 | PA-55…PA-57, A-9, G-05, G-01/G-10 | **closed** — A-9 implemented; G-05, G-01, G-10 closed in S1; upload moved to S2 |
| S2 | PA-03, PA-55…PA-57 | **closed** — accepted |
| S4 | PA-15…PA-20 | **closed** — accepted |
| S7 | PA-25…PA-29, A-7 | **closed** — accepted; A-7 amended (AM-01) |
| S8 | PA-36…PA-41 | **closed** — accepted |
| S9 | PA-22 | **closed** — accepted |
| S10 | PA-30…PA-35 | **closed** — accepted |
| S11 | PA-42…PA-46 | **closed** — accepted |

Risk **R-04** (blocking PA families rejected late) is **retired** for this release. Risk **R-07** (a feature flag with no closing decision) is unchanged. The 2FA **enrolment** gap is closed in Phase 5.1: PA-08/PA-09 are accepted and implemented in S1 (`2fa/setup`, `2fa/enable`), so no gate survives for S1. Recovery codes and rate limiting remain open for S2.
