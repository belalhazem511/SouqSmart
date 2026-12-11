# Phase 3 — OpenAPI strategy

Status: **decision** (ADR-08) · Date: 2026-12-08 · Owner: platform · Slices: **S1 onward**, CI from the first controller

Inputs: `open-decisions.md` OD-14 (CLOSED-DEFAULT: OpenAPI is canonical, generated clients, CI drift check), OD-13 (URL versioning), `02-api-contract.md` (envelope, roles, pagination), `02-traceability.md` (150 + 62 routes), existing `Extensions.cs` / `Program.cs`.

**Nothing here is implemented.** No generator configuration, no artifact, no CI job is added in this phase. No package is installed.

---

## 1. What already exists

| Element | Verified |
|---|---|
| Generator | `Microsoft.AspNetCore.OpenApi` **10.0.15** + `Microsoft.OpenApi` **2.13.0**, registered with `services.AddOpenApi()` |
| Document | served at `/openapi/{documentName}.json` (default document name `v1`) |
| UI | Scalar at `/api/docs`, mapped unconditionally |
| Controllers | mapped with `LowercaseRouteConvention`, JSON enums as strings |
| Version | `/api/v1` is hardcoded in controller route templates; no versioning package |

So OpenAPI is **already switched on**; what is missing is discipline: schemas, security, error responses, an artifact, and a CI comparison.

---

## 2. Target

| Decision | Value |
|---|---|
| Specification version | **OpenAPI 3.1.0** |
| Why 3.1 | JSON Schema 2020-12 alignment (`type: [string, "null"]`, `examples`, no `nullable`), which matches C# nullable reference types better than 3.0's `nullable: true`; the installed `Microsoft.OpenApi` 2.x line targets 3.1 |
| Verification | the emitted artifact's root must read `openapi: 3.1.0`; **Phase 5 must assert this in CI** and fail if the generator regresses to 3.0 (a version bump can change the default) |
| Document count | **one** document for v1 (`/openapi/v1.json`). No per-module documents: a single client artifact is simpler and the surface is one API |
| Media type | `application/json` only; `text/csv` for reports is documented as a second response content type, not a separate route |

---

## 3. Source of truth (the honest version)

There are three artifacts and they must not be confused:

| Artifact | Role |
|---|---|
| `docs/backend/contracts/*.md` + `02-api-contract.md` | **design source**: the reviewed intent, 150 spec routes + 62 proposals. Written first, by hand |
| The runtime OpenAPI document (`/openapi/v1.json`) | **implementation truth**: what the API actually serves. Generated from controllers + attributes + XML comments |
| `docs/backend/contracts/route-manifest.txt` (to be produced in Phase 5) | **the join**: a generated, checked-in list of `METHOD path` from the runtime document, compared against the contract |

OD-14 says "OpenAPI is canonical for client generation". That is true **for consumers**, and it is not the same as "the runtime document is the design". The runtime document reflects what exists; the contract reflects what was agreed. The CI check is what keeps them from drifting apart.

### 3.1 The rule that prevents fake documentation

**The OpenAPI document contains implemented routes only.** Phase 5 must not fabricate operations for routes that do not exist, because a generated client would then offer methods that return `404` — worse than a missing method. The gap between the contract and the implemented surface is reported by a **coverage artifact**, not hidden:

```
docs/backend/contracts/route-coverage.md   (generated, checked in)
spec routes documented: 150
spec routes implemented:  N
missing:                 (list, grouped by module)
proposed routes (PA-xx): 62 — never in OpenAPI until accepted and implemented
```

This is the only honest way to represent 150 spec routes while the API is being built slice by slice.

---

## 4. Schema conventions

| Concern | Rule |
|---|---|
| Component naming | stable, explicit: `ErrorResponse`, `ValidationErrorResponse`, `ValidationMessage`, `PaginatedOfProductCardDto`, `CursorPageOfProductCardDto`, `MoneyDto`, `LocalizedTextDto`. OpenAPI has no generics, so a generic wrapper yields one named schema per closed type |
| Nullability | C# nullable annotations → `type: [T, "null"]`; never `nullable: true` |
| Enums | string enums with the exact PascalCase names from `01-status-machines.md` (OD-42), e.g. `OrderStatus: [PendingPayment, Paid, Processing, PartialShipped...]` — **generated from the same source as the C# enum**, never hand-written twice |
| Money | `MoneyDto { amount: number (multipleOf 0.01), currency: string (3) }`; documented as decimal, not float |
| Dates | `format: date-time` (UTC) and `format: date`; the description states UTC and that clients localize |
| IDs | `format: uuid`; path params documented as "uuid or slug" only where the route accepts both (`/products/:id`, `/companies/:id`) |
| Bilingual | every `*Ar`/`*En` pair is a separate property with the same schema; no single `name` field |
| Examples | at least one `example` per request/response body and per enum |
| Descriptions | from XML doc comments on DTOs; the generator is configured to read them (Phase 5) |
| Deprecated | `deprecated: true` on the operation plus the `Deprecation`/`Sunset` response headers documented (Phase 2 §1) |

---

## 5. Errors

Every operation declares its error responses explicitly, using the **existing** classes so the schema cannot drift:

| Schema | Used by |
|---|---|
| `ErrorResponse { statusCode, code, errorMessage, detail }` | `401`, `403`, `404`, `409`, `412`, `428`, `429`, `500` |
| `ValidationErrorResponse` (extends the above with `errors: ValidationMessage[]`) | `400 VALIDATION_ERROR` |
| Inline `HealthResponse` | health endpoints (outside the 150) |

Rules:

1. Error response schemas are registered **once** as components and referenced; no per-operation copies.
2. The documented `code` values are **not** enumerated in the schema (it would freeze a growing catalogue); the description links to `02-api-contract.md` §5 and each operation lists the codes it can actually return in its `description`.
3. `429` documents `Retry-After`; `412` documents the `ETag` semantics (Phase 2 §8).
4. `ProblemDetails` (`RFC 9457`) is **not** used: the repository already has an envelope and Phase 2 preserved it. Introducing a second error format because it is standard would be exactly the drift the contract forbids.

---

## 6. Authentication documentation

Per ADR-04, security is a session cookie plus a CSRF header:

| Component | Declaration |
|---|---|
| `securitySchemes.sessionCookie` | `type: apiKey`, `in: cookie`, `name: __Host-souq_session` |
| `securitySchemes.csrfHeader` | `type: apiKey`, `in: header`, `name: X-XSRF-TOKEN` (only on unsafe methods) |
| Global | `security: [{ sessionCookie: [] }]` as the default; public operations override with `security: []` |

Until authentication is implemented (S1), the document declares **no** security scheme — an aspirational scheme in the artifact would be a lie to the generated client. Phase 5 adds the scheme in the same change that adds the middleware, and the "anonymous" set is asserted by the endpoint test in `03-authorization-architecture.md` §8 (test 8), which reads the same metadata.

If OD-41 is ever re-opened to the JWT variant (§6.1 of the auth document), the scheme changes to `http: bearer` and **only** the scheme block changes — another reason the contract describes roles, not transport.

---

## 7. Pagination, filtering and sorting in the document

- Pagination wrappers are named schemas (§4); the two shapes are documented as distinct (`PaginatedOf…` vs `CursorPageOf…`) so a client cannot confuse them.
- Query parameters are generated from the query object, with `pageIndex`/`pageSize` bounds and `cursor`/`limit` documented per collection.
- Sorting is an **enum** where the allowed fields are fixed (`sort=price_asc|price_desc|...`), and a free string where the field set is dynamic — with the allowed values listed in the description.
- Filter parameters: the static ones are explicit parameters; the dynamic catalog `attr.<code>` family is documented as one parameter with a `deepObject`-free description and a link to `02-catalog-filtering.md`. OpenAPI cannot express a wildcard parameter, so the description carries the contract. This is a documented limitation, not an oversight.

---

## 8. Localization in the document

| Element | Documentation |
|---|---|
| `x-locale` / `Accept-Language` | optional header parameters on every operation, with the fallback order (`x-locale` → `Accept-Language` → `en`) |
| Response text | `errorMessage` documented as "localized; may change between versions — branch on `code`" |
| Content | `*Ar`/`*En` both returned; no variant responses |
| No `?lang=` parameter | deliberately absent: a query parameter would fragment caches and cursors |

---

## 9. Versioning and deprecation

- One document per major URL version (`v1`). A future `v2` is a second document, not a mutated `v1`.
- Additive changes only inside `v1` (new optional request fields, new response fields, new routes, new enum members with a "clients must tolerate unknown values" note on every enum).
- Deprecation: `deprecated: true`, `Sunset` header, 90-day minimum window (Phase 2 §1). The OpenAPI document is the place where "this is deprecated" is machine-readable.
- A route that leaves the contract is **removed from the document only when it stops being served**.

---

## 10. Generated clients and the frontends

| Step | Rule |
|---|---|
| Artifact | CI emits `openapi/v1.json` from the built API |
| Client types | generated from that artifact into `packages/api-client` (OD-14). The generator choice is a Phase 5 decision (TypeScript type generator vs a full client); the **artifact contract** is fixed here, not the tool |
| Drift gate | if the generated types differ from what is committed, CI fails with the diff. Frontends consume generated types; they never hand-write a request shape |
| No backend edits to `packages/*` | per the phase rules, generation is a Phase 5/CI task; Phase 3 touches nothing there |
| Breaking-change detection | a separate CI step diffs the artifact against the previous release and classifies changes (additive = ok, removal/tightening = blocking). Recommended tool: `oasdiff`; not added in this phase |

---

## 11. Documentation exposure

| Environment | Behaviour |
|---|---|
| Development | Scalar at `/api/docs`, document at `/openapi/v1.json` — for free |
| Staging | same, behind an IP allow-list or basic auth |
| Production | **off by default**; enabled only by `ENABLE_API_DOCS=true` and never on the public hostname without an allow-list. The artifact is still produced in CI for clients |

**[GAP] G-06:** today `MapScalarApiReference("/api/docs")` and `MapOpenApi` are mapped unconditionally. Recommended fix in Phase 5: gate both on `app.Environment.IsDevelopment() || configuration.GetValue<bool>("ENABLE_API_DOCS")`, and add a test that the production configuration does not expose `/api/docs`.

---

## 12. CI contract validation (target pipeline)

```mermaid
flowchart LR
    B["dotnet build"] --> G["Generate openapi/v1.json"]
    G --> V1{"openapi: 3.1.0?"}
    V1 -->|no| F1["fail: version drift"]
    V1 -->|yes| V2{"schema validation<br/>(spectral / openapi lint)"}
    V2 -->|errors| F2["fail: invalid document"]
    V2 -->|ok| D{"diff vs committed artifact"}
    D -->|changed| F3["fail: regenerate + commit"]
    D -->|same| C{"route coverage:<br/>every served route is in contracts/*.md"}
    C -->|mismatch| F4["fail: undocumented route"]
    C -->|ok| X["generate coverage report<br/>150 documented / N implemented"]
    X --> P["pass"]
```

Four gates, each cheap: version, validity, drift, and coverage. The coverage gate is what stops a controller being added without a contract entry, and it is bidirectional — an undocumented route fails, and a contract route with no implementation is reported (not failed) because the API is being built slice by slice.

---

## 13. Representing the 150 spec routes and the 62 proposals

| Set | In `contracts/*.md` | In runtime OpenAPI | In generated client | Reported by |
|---|---|---|---|---|
| 150 spec routes, implemented | yes | **yes** | yes | coverage report |
| 150 spec routes, not yet implemented | yes | no | no | coverage report (grouped by module) |
| 62 proposed routes (PA-xx) | yes (separate document) | **never** | no | not counted in v1 coverage |
| Health endpoints | no (outside the 150) | yes | excluded by tag filter | — |
| Webhook endpoint | yes | yes, with an explicit "provider-signed, no user identity" description | excluded from client generation | — |

The webhook operation deserves its own line: it must be documented (a provider integrator needs it) but must never appear in a client as a callable authenticated method.

---

## 14. Non-goals

- No OpenAPI-first code generation (no "spec → controllers"). The contract is hand-reviewed; the document is generated from code.
- No per-module documents, no `x-` vendor extensions beyond what a generator strictly needs.
- No `ProblemDetails`, no second error shape.
- No generator or CI job implemented in this phase.

---

## 15. Related

ADR-08 (this strategy), ADR-04 (security scheme), ADR-09 (per-operation metadata source), ADR-14 (error envelope). Phase 2 inputs: `02-api-contract.md` §1, §4, §5, §9; `02-traceability.md` §5.
