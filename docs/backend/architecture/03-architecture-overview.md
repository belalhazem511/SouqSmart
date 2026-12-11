# Phase 3 — Architecture overview

Status: **design** · Date: 2026-12-08 · Companion documents: `03-authentication-architecture.md`, `03-inventory-reservation-expiry.md`, `03-transactions-and-concurrency.md`, `03-authorization-architecture.md`, `03-integrations-and-reliability.md`, `03-openapi-strategy.md`, `03-architecture-decisions.md`

Inputs: `docs/backend/01-domain-model*.md` (81 entities), `01-status-machines.md` (14 aggregates), `01-invariants-and-concurrency.md` (INV-01…INV-65, RACE-01…RACE-18), `docs/backend/02-api-contract.md` + `contracts/*.md` (150 routes), `open-decisions.md`.

Marker legend used throughout Phase 3:

- **[EXISTING]** — verified in the repository today; the architecture must not fight it.
- **[PROPOSED]** — designed in this phase; no code exists yet.
- **[GAP]** — a verified inconsistency or missing capability, with an owner phase.

**Nothing in this document is implemented.** Phase 5+ writes code. This phase only fixes the technical shape.

---

## 1. What the repository actually is

| Concern | Verified state |
|---|---|
| Host | `WebApplication.CreateBuilder` → `DotEnvFile.LoadIfPresent()` → Serilog → `PORT` (default `4000`), `UseUrls("http://0.0.0.0:{port}")` |
| Pipeline | `RequestLoggingMiddleware` → `GlobalExceptionHandlingMiddleware` → OpenAPI JSON + Scalar → health → `MapControllers()` → fallback 404 |
| Application layer | MediatR 12.4.1, FluentValidation 11.11.0, two pipeline behaviors (`LoggingBehavior`, `ValidationBehavior`) |
| Infrastructure | EF Core 10.0.15 + Npgsql 10.0.0, `SouqSmartDbContext` with an empty model |
| Domain | `Exceptions/` (`AppException` + five subtypes) and `Localization/` (`ErrorCodes`, `ErrorMessages`) only |
| Data | **0** entities, **0** `DbSet<>`, **0** configurations, **0** migrations |
| Auth | **none** — no authentication handler, no authorization policy, no `[Authorize]` anywhere |
| Jobs | **none** — no `IHostedService`, no queue, no outbox |

The project is therefore a **clean shell with a decided shape**: layered projects exist, CQRS tooling is wired, error handling is centralized, and the API contract is complete. Phase 3 fits the architecture into that shell instead of proposing a different one.

---

## 2. High-level architecture

```mermaid
flowchart TB
    subgraph Clients["Clients (first-party)"]
        SF["apps/storefront<br/>Next.js · customer + business"]
        AD["apps/admin<br/>Next.js · admin + staff"]
        CO["apps/company<br/>Next.js · vendor members"]
    end

    subgraph API["apps/api — SouqSmart.API (Presentation) [EXISTING]"]
        MW["Middleware: correlation, exception envelope,<br/>authn/authz [PROPOSED], rate limit [PROPOSED], CORS [PROPOSED]"]
        CT["Controllers · thin · /api/v1"]
        OA["OpenAPI 3.1 + Scalar"]
        HC["Health checks"]
    end

    subgraph APP["SouqSmart.Application [EXISTING scaffold]"]
        CMD["Commands + handlers"]
        QRY["Queries + handlers"]
        BEH["Pipeline behaviors:<br/>Logging, Validation [EXISTING]<br/>Transaction, Idempotency, Authorization [PROPOSED]"]
        VAL["FluentValidation validators"]
    end

    subgraph DOM["SouqSmart.Domain [EXISTING scaffold]"]
        ENT["Aggregates · value objects · status transitions"]
        INV["Invariants INV-xx · domain services"]
        ERR["AppException + ErrorCodes"]
    end

    subgraph INF["SouqSmart.Infrastructure [EXISTING scaffold]"]
        EF["EF Core 10 + Npgsql · configurations · migrations"]
        REPO["Repository + Unit of Work [PROPOSED]"]
        ADP["Adapters: payment, storage, email, PDF [PROPOSED]"]
        OUT["Outbox + hosted workers [PROPOSED]"]
    end

    DB[("PostgreSQL")]
    EXT["External providers<br/>(payment, shipping, email, object storage)"]

    SF --> MW
    AD --> MW
    CO --> MW
    MW --> CT
    CT --> BEH
    BEH --> CMD
    BEH --> QRY
    CMD --> ENT
    QRY --> REPO
    CMD --> REPO
    CMD --> VAL
    ENT --> INV
    ENT --> ERR
    REPO --> EF
    EF --> DB
    OUT --> DB
    OUT --> ADP
    ADP --> EXT
    OA -.documents.-> CT
```

Reading the diagram: controllers never touch EF Core; the application layer never references ASP.NET Core; the domain references nothing; infrastructure implements the ports the application declares but is referenced only by the host (composition root).

---

## 3. Layer responsibilities

| Layer | Owns | Must not |
|---|---|---|
| **Presentation** (`SouqSmart.API`) | HTTP concerns: routing, model binding, status codes, authN/authZ middleware wiring, OpenAPI metadata, health, rate limiting, CORS, the exception→envelope mapping | Contain business rules, query the database, reference `Infrastructure` types other than through DI registration |
| **Application** (`SouqSmart.Application`) | Use-case orchestration: commands/queries, handlers, validators, DTOs, authorization requirements, transaction scope declaration, idempotency keys, calls to ports | Reference EF Core, Npgsql, HTTP, or `SouqSmart.API`; hold domain rules that belong to aggregates |
| **Domain** (`SouqSmart.Domain`) | Aggregates, entities, value objects (`LocalizedText`, money), status transition methods, invariants, domain services, domain events, `AppException` subtypes | Reference any other project or external package |
| **Infrastructure** (`SouqSmart.Infrastructure`) | EF Core `DbContext`, entity configurations, migrations, repositories, unit of work, outbox store, adapters for payments/storage/email/PDF, background workers | Contain business rules; be referenced by `Application` |
| **Tests** (`SouqSmart.Tests`) | Unit tests, handler tests, integration tests (Testcontainers), contract tests | Change production behaviour |

**[EXISTING]**, verified: the four projects and their references already follow this table, and `Domain` has no package reference beyond the BCL.

---

## 4. Dependency direction

```mermaid
flowchart LR
    API["SouqSmart.API<br/>(Presentation)"]
    INFRA["SouqSmart.Infrastructure"]
    APP["SouqSmart.Application"]
    DOM["SouqSmart.Domain"]
    TESTS["SouqSmart.Tests"]

    API --> APP
    API --> INFRA
    INFRA --> APP
    APP --> DOM
    TESTS --> API
    TESTS --> INFRA
    TESTS --> APP
    TESTS --> DOM
```

Rules:

1. `API → Application` and `API → Infrastructure` exist **only** for composition (`AddApplicationServices`, `AddInfrastructureServices`) and for nothing else.
2. `Infrastructure → Application` is allowed because infrastructure implements application-declared ports (e.g. `IUnitOfWork`, `IPaymentGateway`, `IFileStorage`). This is the only "downward" reference and it is the standard clean-architecture inversion.
3. `Application → Domain` yes; `Application → Infrastructure` **never**.
4. `Domain → anything` **never**.
5. Enforced in review plus an architecture test (`NetArchTest`-style assertion is **[PROPOSED]**; no package is added in this phase).

**[GAP] G-09:** the solution currently has no test that fails when a dependency direction is violated. Recommended owner: Phase 5 (one test, not a framework).

---

## 5. Bounded contexts

The 20 spec modules are **not** 20 microservices and **not** 20 projects. They are namespaces inside the four existing projects, grouped into four contexts that share one database and one transaction boundary where required.

| Context | Modules (from Phase 1) | Key aggregates |
|---|---|---|
| **Identity & access** | authentication, customers, companies, approvals | `UserAccount`, `Session`, `CompanyMembership`, `Company`, `CompanyApprovalReview` |
| **Catalog & supply** | catalog, specifications, compatibility, sales, vendor offers/inventory | `Product`, `ProductVariant`, `SellerOffer`, `Inventory`, `InventoryReservation`, `CompatibilityRule` |
| **Commerce** | shopping, orders, finance, shipping, marketing, subscriptions | `Cart`, `Order`, `VendorOrder`, `PaymentGroup`, `Payment`, `Refund`, `Settlement`, `Shipment`, `Coupon` |
| **Engagement & service** | quotations, installation, consultation, after-sales, support, management | `QuotationRequest`, `QuotationOffer`, `InstallationRequest`, `ReturnRequest`, `Review`, `SupportTicket`, `Notification` |

Why not separate projects per context: the invariants cross contexts in one transaction (checkout reads offers, reserves inventory, prices commission, writes an order and a payment group — INV-30…INV-42, RACE-01/03). Splitting them into projects with their own `DbContext` would force distributed transactions or eventual consistency for a money path that must be atomic. One modulo, four namespaces.

**[PROPOSED]** namespace convention (folder mirrors namespace):

```
SouqSmart.Application/Features/<Context>/<Module>/<UseCase>/
    <UseCase>Command.cs            (+ handler nested or beside)
    <UseCase>CommandValidator.cs
    <UseCase>Result.cs             (or shared DTO under Module/Dtos)
SouqSmart.Application/Features/<Context>/<Module>/Queries/<Name>/
SouqSmart.Infrastructure/Persistence/Configurations/<Module>/<Entity>Configuration.cs
```

This matches `AGENTS.md` §2.1 (`Application/Features/<Feature>/`) and §3 (EF configurations under `Persistence/`).

---

## 6. CQRS architecture

**Shape: one database, one model, separated write and read *use cases*, not separated read stores.** No event sourcing, no second read database, no eventual consistency between a command and the immediately following query.

| Side | Handler | Returns | Rule |
|---|---|---|---|
| Command | `IRequest<TResult>` where the handler mutates | the authoritative representation (id + minimal state) or `Unit` | exactly one aggregate root transition per command, plus the side effects the transition owns |
| Query | `IRequest<T>` | a DTO/projection | **never** mutates; no `GET` performs a status transition (this is why `GET /quotations/:id/offers` does not set `Viewed`, Phase 2 amendment 4) |
| Streaming/report | query with a cap or a cursor | bounded page | reports are capped and `truncated`, never unbounded |

Why not full CQRS + read models now: the traffic is unknown, the domain is money-sensitive, and a read model would immediately need to be transactionally consistent with the write model (order totals, stock). The correct sequence is measure first (Phase 5 instrumentation), denormalize later if a specific query is proven slow.

**[EXISTING]** MediatR is registered with `RegisterServicesFromAssembly` and `AddValidatorsFromAssembly`; both behaviors are transient.

**[PROPOSED]** behaviors, in execution order (outermost first):

1. `LoggingBehavior` **[EXISTING]** — request name + duration, currently logs at `Information` for every request. Keep, but demote noisy query logs to `Debug` in the query slice (perf, not correctness).
2. `AuthorizationBehavior` **[PROPOSED]** — resolves the caller's identity context and evaluates the command's authorization requirement **before** any handler work.
3. `IdempotencyBehavior` **[PROPOSED]** — only for commands carrying an `Idempotency-Key`; reserves the key, replays a stored response, or rejects a hash mismatch.
4. `TransactionBehavior` **[PROPOSED]** — opens one database transaction for the command and commits on success (see §10); queries bypass it.
5. `ValidationBehavior` **[EXISTING]** — FluentValidation, throws `ValidationException` → `400 VALIDATION_ERROR`.

Open/close ordering matters: validation *before* the transaction would avoid opening one for a bad request; but validation must run *after* authorization to avoid leaking validation detail to an unauthorised caller. Recommended order: Authorization → Validation → Idempotency → Transaction. This is recorded as ADR-03 and must be re-checked in Phase 5 because MediatR behavior order is registration order (last registered = outermost by default in MediatR 12).

---

## 7. Command and query execution flows

```mermaid
sequenceDiagram
    autonumber
    participant C as Controller
    participant M as MediatR
    participant AB as AuthorizationBehavior [PROPOSED]
    participant VB as ValidationBehavior [EXISTING]
    participant IB as IdempotencyBehavior [PROPOSED]
    participant TB as TransactionBehavior [PROPOSED]
    participant H as CommandHandler [PROPOSED]
    participant D as Aggregate (Domain)
    participant U as UnitOfWork / EF [PROPOSED]
    participant DB as PostgreSQL

    C->>M: Send(command)
    M->>AB: resolve identity + requirement
    AB-->>M: ok / 401 / 403 / 404 (no existence leak)
    M->>VB: FluentValidation
    VB-->>M: 400 VALIDATION_ERROR on failure
    M->>IB: reserve Idempotency-Key (if present)
    IB-->>M: replay stored response, or 409s
    M->>TB: begin transaction
    TB->>H: Handle()
    H->>U: load aggregate (repository)
    H->>D: transition method (guard inside aggregate)
    D-->>H: domain event(s) + state
    H->>U: persist + outbox rows (same transaction)
    U->>DB: SaveChanges (xmin check)
    TB->>DB: COMMIT
    TB-->>M: result
    M-->>C: result (200/201/204)
    C-->>C: shape response + ETag
```

Query flow has no transaction behavior, no aggregate loading, and projects straight to a DTO:

```mermaid
flowchart LR
    Q["Query + filters"] --> AQ["AuthorizationBehavior"]
    AQ --> PQ["Query handler"]
    PQ --> PROJ["EF projection (Select → DTO)<br/>AsNoTracking"]
    PROJ --> PAGE{"Offset or cursor?"}
    PAGE -->|offset| P1["PaginatedResponse"]
    PAGE -->|cursor| P2["CursorPage"]
    P1 --> R["200"]
    P2 --> R
```

Rules: queries use `AsNoTracking()` and project in SQL; a query must never load an aggregate graph to map it in memory. Any query that needs a snapshot (order history) reads the snapshot columns, not the live catalog (INV-32).

---

## 8. Request lifecycle

```mermaid
flowchart TD
    A["HTTP request"] --> B["RequestLoggingMiddleware [EXISTING]<br/>x-correlation-id, timing"]
    B --> C["GlobalExceptionHandlingMiddleware [EXISTING]"]
    C --> D{"CORS preflight? [PROPOSED]"}
    D -->|OPTIONS| D1["204 + allowed origin"]
    D -->|no| E["Authentication [PROPOSED]<br/>resolve identity or anonymous"]
    E --> F["Authorization policies [PROPOSED]<br/>role + company context"]
    F --> G["Rate limiter [PROPOSED]"]
    G --> H["Controller action"]
    H --> I["MediatR pipeline"]
    I --> J{"Threw?"}
    J -->|ValidationException| K["400 VALIDATION_ERROR + errors[]"]
    J -->|AppException| L["mapped status + code"]
    J -->|other| M["500 SERVER_ERROR (logged, no detail)"]
    J -->|no| N["Response DTO + ETag"]
    K --> O["ErrorResponse envelope"]
    L --> O
    M --> O
```

Two pipeline-order facts worth stating because they are easy to break:

1. `RequestLoggingMiddleware` is **outside** `GlobalExceptionHandlingMiddleware` **[EXISTING]**. That is the correct order for logging every request including failures, and it must be preserved when authentication is inserted.
2. Authentication/authorization must sit **inside** the exception middleware so that a malformed credential produces the standard envelope, and **outside** the rate limiter so that unauthenticated floods are still limited by IP.

**[GAP] G-01:** the fallback 404 (`RouteNotFoundHandler`) returns `{ message, error, statusCode }`, which is not the Phase 2 envelope (`{ statusCode, code, errorMessage, detail }`). Two error shapes for one API is exactly the drift the contract forbids (`02-api-contract.md` §4). Recommended fix in Phase 5: return `ErrorResponse` with `code = ROUTE_NOT_FOUND` and keep the human `message` inside `detail`; the existing middleware test already asserts the envelope, so the fallback test must be updated in the same change.

---

## 9. Repository and Unit of Work

The backend exception in `AGENTS.md` §2.1 permits these abstractions. They are justified here for three concrete reasons, not by habit:

1. **Transaction ownership.** Checkout writes `Order` + `VendorOrder` + `OrderItem` + `PaymentGroup` + `InventoryReservation` + `CouponUsage` + `OutboxMessage` and must commit atomically (INV-30…INV-42). A unit of work gives exactly one commit point.
2. **Outbox coupling.** The outbox row must be written in the same transaction as the aggregate change (OD-38). Coupling that write to the UoW avoids "someone forgot the outbox" in a handler.
3. **Testability of money paths.** Race tests (RACE-01, RACE-03, RACE-08) need to control commit timing; a UoW boundary is where those tests hook.

**[PROPOSED] contract sketch (shape only, no C# in this phase):**

| Port | Responsibility | Notes |
|---|---|---|
| `IUnitOfWork` | `SaveChangesAsync`, `BeginTransactionAsync`, `CommitAsync`, `RollbackAsync` | one instance per scope; `TransactionBehavior` owns its lifetime |
| `IRepository<T>` | `GetByIdAsync`, `Add`, `Remove`, `Query()` (composable, for queries only) | no `SaveChanges` on the repository — saving is the UoW's job |
| Module repositories | e.g. `IOrderRepository.GetForUpdateAsync(id)` | offered **only** where a lock or a specific eager load is required |

Deliberate restraint: **no repository per entity, no generic `IRepository<T>` used as a data-access god object**. A handler may query through `DbContext`-backed query objects for reads; it must not scatter `SaveChanges` calls. The rule is "one write boundary per command", not "every entity has a repository".

---

## 10. Transaction boundaries

| Rule | Detail |
|---|---|
| One command = at most one transaction | `TransactionBehavior` opens it; nested `BeginTransaction` is a no-op or an exception (decide in Phase 5: throw, to make accidental nesting loud) |
| Queries are not transactional | a multi-statement read may use a repeatable-read snapshot **only** if it must be consistent (e.g. an admin report); default is a single statement |
| One aggregate transition per command | two transitions in one command means two commands, unless the invariant demands simultaneity (`Order` + `VendorOrder` derivation, INV-36) |
| Side effects are outboxed | email, webhooks, PDF generation and notifications are written to the outbox in the same transaction, never sent inline (OD-38) |
| External calls are never inside the transaction | a payment provider call happens **before** the local commit (initiate) or **after** (confirm/via webhook). A network call inside an open transaction holds locks for its duration |
| Failure = rollback, no partial writes | a validation or domain exception rolls back; the idempotency record is not committed for a validation failure (Phase 2 §7) |

Isolation: **Read Committed (PostgreSQL default) plus explicit conditional updates and targeted row locks.** Blanket `Serializable` is rejected (ADR-10): it converts every conflict into a serialization failure the client must retry, which is a worse contract for a mobile checkout than a precise `409 OUT_OF_STOCK`. Details and the per-race table are in `03-transactions-and-concurrency.md`.

---

## 11. Domain events vs integration events

| Kind | Written by | Delivered to | Transaction | Examples |
|---|---|---|---|---|
| **Domain event** | aggregate method, collected by the UoW | in-process handlers **inside** the same transaction | same transaction | `OrderPlaced`, `ReservationConfirmed`, `OfferAccepted`, `InventoryAdjusted` |
| **Integration event** | application handler or a domain-event handler | outbox → worker → other context / external provider | outbox row in the same transaction, delivery later | `SendOrderConfirmationEmail`, `NotifyVendorNewOrder`, `CreateInvoicePdf`, `PushPaymentToProvider` |

Rules:

- A domain event is **not** an integration event with a different name. Domain events are facts about one aggregate and are handled synchronously; integration messages cross a process or a provider boundary and are always asynchronous.
- An integration event is written to `OutboxMessage` in the same transaction (Phase 1 entity). If the transaction rolls back, the message never existed.
- Consumers are **idempotent** by a message id + handler key, so a retry cannot send two emails or apply two refunds (`InboxMessage`-style dedupe or a unique `(messageId, handler)` row).
- No event bus, no broker, no message queue is introduced (AGENTS.md §2 forbids the speculative ones, and there is no operational need yet).

---

## 12. Cross-module communication

| Direction | Allowed mechanism | Forbidden |
|---|---|---|
| Within a context | direct aggregate/repository use inside one transaction | — |
| Across contexts, same transaction | an exported **domain service** declared by the owning module (e.g. pricing calls the catalog's offer reader, checkout calls inventory's reservation service) | writing another module's tables directly |
| Across contexts, asynchronous | integration event through the outbox | synchronous HTTP between modules (there are no modules as services) |
| Read-model composition | a query handler may join across modules through EF projections | mutating another module's aggregate from a handler |

The one cross-context write that must stay synchronous is **checkout → inventory reservation → order creation** because INV-33/INV-34 and RACE-01 demand it. That is a domain-service call inside one transaction, which is why the contexts share a `DbContext`.

---

## 13. External service boundaries

Every external system sits behind an application-declared port, implemented in `Infrastructure/<Provider>/` (AGENTS.md §3). No provider is chosen in this phase except where an open decision was already closed (storage class, search strategy).

| Port | Used by | Sync/async | Notes |
|---|---|---|---|
| `IPaymentGateway` | `POST /payments`, retry, refunds | initiate = sync; settle/refund = async callback | Card data never crosses this API (INV-43); provider is TBD(OD-03) |
| `IFileStorage` | uploads, documents, POD, PDFs | sync (signed URL), async (scan) | private bucket, signed URLs ≤ 5 min, `FileAsset` metadata |
| `IEmailSender` / `ISmsSender` | verification, order updates, admin alerts | async via outbox | SMS behind a flag (OD-37) |
| `IPdfGenerator` | invoice, quotation offer | async | deterministic output, stored as `FileAsset` |
| `IShippingProvider` | tracking events | async (webhook/poll) | not selected (OD-05/OD-35) |
| `IAiAssistant` | not in the 150 routes | — | no AI integration is specified; do not invent one |

Reliability rules (timeouts, retries, circuit breaking, dead letters) are in `03-integrations-and-reliability.md`.

---

## 14. Error propagation

```mermaid
flowchart LR
    AGG["Aggregate guard fails"] -->|throws| APP["AppException subtype<br/>(NotFound / Conflict / BadRequest / Forbidden / UnAuthorized)"]
    VAL["FluentValidation fails"] -->|throws| VEX["ValidationException"]
    APP --> MW["GlobalExceptionHandlingMiddleware [EXISTING]"]
    VEX --> MW
    MW --> ENV["ErrorResponse / ValidationErrorResponse [EXISTING]"]
    UNK["Unexpected exception"] -->|caught| MW
    MW --> ENV5["500 SERVER_ERROR (detail hidden, logged with correlationId)"]
```

Rules that follow from the existing code and must not be broken:

- The middleware is the **single** place that shapes an error; handlers throw, they do not return error DTOs.
- `AppException.Code` is the stable machine code from `ErrorCodes`; `ErrorMessages` must have both `ar` and `en` entries for it (Phase 2 §5).
- `400` from FluentValidation always carries `errors[]`; `409` never does.
- A `409` for an illegal transition carries the current state in `detail` (Phase 2 §8 distinguishes `409` from `412`).
- Logging: `AppException` → `Warning`; unknown → `Error` with the correlation id. **[EXISTING]** behaviour, keep it.

---

## 15. Validation strategy

| Layer | Validates | Failure shape |
|---|---|---|
| **Transport** | JSON shape, enum names, path/query types, size limits | `400 VALIDATION_ERROR` |
| **FluentValidation** (Application) | required fields, lengths, formats, cross-field rules that need no database (e.g. `compareAtPrice > price`, both languages present) | `400 VALIDATION_ERROR` + `errors[]` |
| **Domain (aggregate)** | state transitions, guards that depend on current state, money formulas, quantity bounds | `409`/`400` with a specific code |
| **Database** | uniqueness, check constraints, FKs, `xmin` | unique violation → mapped to the documented `409` (never a raw `500`) |
| **Authorization** | role, ownership, company context | `401`/`403`, or `404` for a non-owned resource (INV-02) |

Duplicate validation is a defect: a rule belongs in exactly one layer. The pattern that must hold is "cheap and stateless → FluentValidation; stateful → aggregate; never re-implementable in the client". Client-side validation is UX only.

**[GAP] G-10:** nothing maps a PostgreSQL unique-violation (`23505`) to a documented `409` yet. Without it, INV-11/INV-13/INV-42 surface as `500`. Owner: Phase 5, in the UoW/`SaveChanges` path.

---

## 16. Architectural gaps and their owners

| ID | Gap | Risk | Owner |
|---|---|---|---|
| G-01 | Fallback 404 envelope differs from `ErrorResponse` | two error shapes; client drift | Phase 5 |
| G-02 | No authentication/authorization pipeline | nothing enforces Phase 2 roles | Phase 5 (auth slice, after ADR-04) |
| G-03 | No transaction/UoW behavior | multi-entity commands cannot be atomic | Phase 5 |
| G-04 | No outbox/worker | expiry, email, webhook retry have no home | Phase 5 |
| G-05 | `TreatWarningsAsErrors=false` but gate requires 0 warnings | silent warning accumulation | Phase 5 (one-line build prop, needs approval) |
| G-06 | Scalar UI publicly mapped | API surface disclosure in production | Phase 5 |
| G-07 | No CORS policy | frontends cannot call the API cross-origin | Phase 5 |
| G-08 | No rate limiting | auth endpoints brute-forceable | Phase 5 |
| G-09 | No dependency-direction test | layer erosion | Phase 5 |
| G-10 | No unique-violation → `409` mapping | constraint violation becomes `500` | Phase 5 |
| G-11 | No API versioning package; `/api/v1` hardcoded per controller | acceptable per OD-13, but no mechanical guard that a route stays in v1 | Phase 6 (contract CI) |

---

## 17. Non-goals of this phase

- No code, DTO, controller, entity, configuration, migration, package or pipeline change.
- No microservices, message broker, event sourcing, read-model database, GraphQL or gRPC.
- No new project; the four existing projects stay.
- No business policy: commission, tax, settlement schedule, return window, privacy retention remain `TBD(OD-0x)`.
- No frontend change; the three Next.js apps are consumers only.

---

## 18. Related documents

| Topic | Document |
|---|---|
| Auth transport, roles, sessions, 2FA | `03-authentication-architecture.md` (ADR-04) |
| Reservation expiry job and its races | `03-inventory-reservation-expiry.md` (ADR-05, ADR-06) |
| Transactions, isolation, every RACE-01…RACE-18 | `03-transactions-and-concurrency.md` (ADR-10, ADR-11) |
| Policies, ownership, company context, admin audit | `03-authorization-architecture.md` (ADR-09) |
| Providers, retries, outbox, dead letters, tracing | `03-integrations-and-reliability.md` (ADR-07, ADR-12, ADR-13) |
| OpenAPI 3.1, contract CI, docs exposure | `03-openapi-strategy.md` (ADR-08) |
| Decision records | `03-architecture-decisions.md` |
