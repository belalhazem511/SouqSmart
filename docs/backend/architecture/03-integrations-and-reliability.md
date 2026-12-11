# Phase 3 — External integrations and reliability

Status: **decision** (ADR-07, ADR-12, ADR-13) · Date: 2026-12-08 · Owner: platform · Slices: **S5 Payments & finance**, **S3 Vendor catalog**, **S6 Quotations**, **S9 After-sales**

Inputs: `02-api-contract.md` §10–§12 (files, webhooks), `contracts/orders-payments.md` (`/webhooks/payments/:provider`), `01-domain-model-proposed-additions.md` (`FileAsset`, `OutboxMessage`, `IdempotencyRecord`), `01-invariants-and-concurrency.md` (INV-41…INV-48), `open-decisions.md` OD-25, OD-34…OD-39.

**Nothing here is implemented.** **No provider is selected by this document.** Where the spec or the policy has not chosen a provider, the port exists and the adapter is absent.

---

## 1. The boundary rule

Every external system sits behind an **application-declared port**, implemented in `Infrastructure/<Provider>/` (AGENTS.md §3). The application layer never sees an SDK type, a provider DTO, a URL or a secret. Consequences:

- Swapping a provider is an infrastructure change, not a business change.
- Tests use a fake port; no test ever calls a real provider.
- The provider's retry/timeout semantics cannot leak into domain code.

| Port | Direction | Sync or async | Provider status |
|---|---|---|---|
| `IPaymentGateway` | API → provider, provider → webhook | initiate sync, settle async | **not selected** (`TBD(OD-03)`); COD and bank transfer are methods, not providers |
| `IFileStorage` | API ↔ object storage | sync metadata + signed URL, async scan | class decided (private object storage, `FileAsset`, signed URLs); vendor **not selected — deployment configuration per ADR-12, not an open decision**; S2 registers `UnconfiguredFileStorage`, so signed-URL routes answer `503 STORAGE_NOT_CONFIGURED` |
| `IEmailSender` | API → provider | **async via outbox** | not selected (`TBD(OD-37)`) |
| `ISmsSender` | API → provider | async, behind a flag | not selected, feature-gated |
| `IPdfGenerator` | in-process or provider | async (outbox job) | implementation detail, `TBD(OD-38)` |
| `IShippingProvider` | provider → webhook, or poll | async | not selected (`TBD(OD-05/OD-35)`) |
| AI provider | — | — | **no AI integration exists in the 150 routes**; do not invent one |

An adapter that is not selected must not be stubbed with fake behaviour in production paths. The correct pre-selection behaviour is `503`/`403 PAYMENT_METHOD_UNAVAILABLE` (payments) or `FEATURE_DISABLED` (SMS), exactly as the contract says.

---

## 2. Synchronous vs asynchronous — the dividing line

| Operation | Mode | Why |
|---|---|---|
| Authentication, catalog browse, cart, order read | sync | must answer in the request |
| Checkout confirm | sync (local transaction only) | money and stock must be decided now; **no external call** |
| Payment initiation | sync call to provider, then local commit of the attempt | the user needs a redirect/handle now |
| Payment confirmation | **async** (webhook) | the provider decides; the API cannot block |
| Refund processing | **async** (outbox → provider → callback) | never block an admin request on a bank |
| Emails, SMS, notifications | **async** (outbox) | user waits for nothing |
| PDF generation (invoice, offer) | **async** (outbox job) | seconds-long work |
| File upload | sync for the signed URL, **async** for scanning | storage is external; scanning is slow |
| Shipment tracking updates | **async** (webhook/poll) | carrier-driven |
| Reports/exports | sync up to a row cap; larger is a proposed async job | bounded latency |

The rule: **a request does local work only; anything that can fail slowly or arbitrarily is an outbox message plus an idempotent consumer.**

---

## 3. Outbox and inbox

### 3.1 Outbox (reliable publish)

```mermaid
flowchart LR
    H["Command handler"] -->|same transaction| T[("OutboxMessage")]
    H -->|same transaction| AGG["Aggregate change"]
    T --> D["Outbox dispatcher (hosted worker)"]
    D -->|claim SKIP LOCKED| T
    D --> P["Port (email / payment / pdf)"]
    P -->|success| M["ProcessedAt set"]
    P -->|failure| R["Attempts+1, AvailableAt backoff"]
    R --> T
```

Rules:

1. The message is written **inside** the aggregate's transaction. A rollback means the message never existed.
2. The dispatcher claims rows with `FOR UPDATE SKIP LOCKED`, bounded batch, one message per transaction, so a slow provider does not block the queue.
3. Delivery is **at-least-once**. Every consumer must be idempotent; the message carries a stable `messageId` and the consumer records `(messageId, handler)` so a redelivery is a no-op.
4. `AvailableAt` implements exponential backoff (1 s, 5 s, 30 s, 2 min, 10 min, 1 h), attempts capped (e.g. 8), then the message is `Dead` — kept, never deleted, with the last error.
5. Ordering is not guaranteed across messages. Anything that needs ordering (e.g. "payment then invoice") is encoded as one message or as a state check in the consumer, not as a queue-order assumption.

### 3.2 Inbox (idempotent receive)

For inbound webhooks and provider callbacks, the inbox is the **domain record itself** plus a dedupe record:

| Source | Dedupe key | Effect on duplicate |
|---|---|---|
| Payment webhook | `(provider, providerReference)` unique on `Payment` + event id | `200`, no second ledger row (RACE-04) |
| Shipping event | `(provider, eventId)` unique | `200`, no duplicate `ShipmentEvent` |
| Outbound consumer | `(messageId, handlerKey)` | skip |

No separate inbox table is added beyond `IdempotencyRecord` (which covers webhooks per Phase 2 §7) and the uniques above — adding a second generic table would duplicate what the constraints already guarantee.

---

## 4. Provider call discipline

| Concern | Rule |
|---|---|
| Timeouts | every outbound call has an explicit timeout (connect 2 s, total 10 s default; payment initiation 20 s; configured per adapter). No infinite waits, no default `HttpClient` timeout of 100 s |
| Retries | only on idempotent operations and only on transport/5xx errors; never on a `4xx` refusal; never on a capture/refund that is not keyed by a provider idempotency key |
| Idempotency keys | sent to the provider whenever it supports them (capture, refund, payout), derived from our own ids (`paymentId`, `refundId`, `settlementId`) so a retry is the same operation |
| Circuit breaker | a simple consecutive-failure breaker per adapter (5 failures → open 30 s, half-open probe). **No Polly package is added in this phase**; Phase 5 decides whether the built-in `Microsoft.Extensions.Http.Resilience` handler suffices (it is the recommended path, one package, no bespoke code) |
| Fallbacks | none that change meaning. A payment provider outage is a `503`/`PAYMENT_METHOD_UNAVAILABLE`, not a silent switch to COD |
| Bulkheads | the outbox dispatcher isolates each port; a dead email provider cannot stall payment webhooks (separate queues by message type) |
| Secrets | provider keys live in configuration/secret storage, never in the repo, never in a response, never in a log line. Tests use fakes |

---

## 5. Webhooks — the inbound contract

Already fixed in `02-api-contract.md` §12; the architecture adds the mechanics:

| Step | Rule |
|---|---|
| Read raw body | before model binding, size-capped (256 KiB), so the signature covers exactly what was sent |
| Verify signature | constant-time comparison; failure → `401 WEBHOOK_SIGNATURE_INVALID`, nothing parsed, event logged with the provider's event id only |
| Dedupe | unique `(provider, providerReference)`; existing record → `200` immediately |
| Apply | one transaction: payment/refund state guard, ledger rows, order derivation, outbox rows |
| Unknown event type | `200`, logged as `WEBHOOK_EVENT_UNKNOWN`, no retry storm |
| Provider retry semantics | a `5xx` means "retry later"; a `4xx` means "stop" — so we **never** return `4xx` for a well-formed event we chose to ignore |
| Ordering | events are treated as unordered; the handler re-reads current state and only applies legal transitions |
| Late capture | recorded for reconciliation, **not** applied (RACE-05, and the reservation variant in `03-inventory-reservation-expiry.md` §7.2) |
| Response time | the handler must answer within the provider's timeout; anything slow is outboxed, the acknowledgement is still `200` |
| Replay attack | signature includes a timestamp where the provider supports it; a stale timestamp is rejected |

---

## 6. Files, PDFs and downloads

| Concern | Decision |
|---|---|
| Upload | declare → signed target → direct upload → `complete` (scan) → `FileAssetId` used by business routes. The API never proxies bytes for upload |
| Read | short-lived signed URL (≤5 min) returned in the body; ownership re-checked on **every** call (the URL is not the authorization) |
| Buckets | documents private; product images may be public-but-immutable (content-addressed names) |
| Scanning | `FileAsset.ScanStatus` (`Pending`/`Clean`/`Infected`); a pending asset is not served to other users; infected → quarantined, event logged, uploader notified |
| MIME/size | allow-list per purpose (image types for product media, PDF for documents), size caps per purpose; enforced at the signed-URL declaration, not only after upload |
| PDFs | generated asynchronously from a stored snapshot (never from live data), deterministic content for the same snapshot, stored as `FileAsset`, regenerable |
| Deletion | soft only (`ArchivedAt`); a `FileAsset` referenced by an invoice or a review is never removed (OD-21 logic) |
| EXIF/PII | images are re-encoded server-side where the pipeline allows, stripping GPS metadata |

---

## 7. Background processing infrastructure (ADR-06)

One `BackgroundService` base in `Infrastructure/BackgroundJobs/` provides: interval, jitter, bounded batch, per-item transaction, exponential backoff on failure, structured log per batch, heartbeat timestamp exposed to health checks. Jobs on top of it: reservation sweeper, payment-window expiry, outbox dispatcher, cleanup (sessions/idempotency), return-window completion (feature-gated). Details and the comparison against Quartz/Hangfire are in `03-inventory-reservation-expiry.md` §4 and ADR-06.

Constraints accepted with this choice:

- The worker runs **inside the API process**. If the API is scaled to N instances, N workers run; correctness is preserved by claim semantics, throughput by `SKIP LOCKED`. This is deliberate: no extra deployment unit.
- If a future requirement needs independent scaling or a job dashboard, that is a new ADR (Quartz/Hangfire), not a silent addition.

---

## 8. Rate limiting and abuse control (ADR-13)

Phase 2 §9 fixed the limits; the architecture fixes the mechanism.

| Concern | Decision |
|---|---|
| Mechanism | ASP.NET Core built-in rate limiter (`AddRateLimiter`, .NET 10) — **no package** |
| Partitioning | per IP for anonymous, per authenticated `UserId` for identity routes, per (IP + account) for `/auth/login`; webhooks per provider |
| Storage | in-memory by default (single instance). With >1 instance, a **distributed** counter is required — Redis becomes necessary at that point, and that is a deployment decision with an ADR, not an assumption |
| Response | `429 RATE_LIMITED` + `Retry-After` (Phase 2 §9) |
| Auth endpoints | strictest: login/register/forgot/resend/verify-2fa; an account lockout (`423`) is separate from the request rate limit and neither replaces the other |
| Exemptions | webhooks are never throttled into rejection (a verified event is queued, not dropped); health endpoints exempt |
| Abuse beyond rate | request-size caps, JSON depth limits, cursor caps, `q` length caps — already in the contract |

---

## 9. Logging, tracing and correlation

| Concern | Existing | Proposed |
|---|---|---|
| Structured logs | Serilog compact JSON → console | keep; add `traceId`/`spanId` enrichment once OpenTelemetry is added |
| Correlation | `x-correlation-id` accepted or generated, echoed in the response, logged per request | propagate into outbox rows and worker logs so a job can be traced back to the request that caused it |
| Tracing | none | OpenTelemetry (ASP.NET Core + Npgsql + `HttpClient`) — **recommended, not installed**; sampled, no PII in span attributes |
| Metrics | none | counters/histograms named in the sweeper document; expose on an internal-only endpoint |
| Log hygiene | redaction of card data, tokens, password, `Authorization` header | extend the redaction list to provider payloads and signed URLs |
| PII | `IpHash` on session, masked emails for staff | never log full email/phone; log ids |

The correlation id is the one mechanism that must exist from the first slice: without it, a failed webhook is untraceable across three systems.

---

## 10. Failure modes and what the user sees

| Failure | User-visible behaviour | Data consequence |
|---|---|---|
| Payment provider down at initiation | `503` / `PAYMENT_METHOD_UNAVAILABLE`, cart intact | no attempt row left dangling (rolled back) |
| Provider captures but webhook is delayed | order stays `PendingPayment`; the UI polls; reservation may expire → reconciliation | money captured, order flagged (never silently lost) |
| Webhook arrives twice | nothing (idempotent) | one ledger row |
| Webhook arrives for a cancelled order | recorded, not applied | reconciliation queue, no silent refund |
| Email provider down | nothing user-visible; notification row exists | outbox retries, ends `Dead` after cap |
| Storage down | upload fails with `503`; existing documents unaffected | no orphan `FileAsset` row (complete step fails) |
| PDF generation fails | `409 PDF_NOT_AVAILABLE`; retried by the job | no half-written invoice |
| Search degraded | catalog list still works, `/search` returns `503` | no data impact |
| Database failover | `503` from readiness; requests fail fast | in-flight transactions roll back |

---

## 11. Non-goals

- No message broker (Kafka/RabbitMQ/SQS), no event bus, no service mesh.
- No provider selection; no SDK added.
- No multi-region, no active-active.
- No AI integration — none of the 150 routes require one, and inventing one would be an unapproved feature.
- No custom resilience framework: one HTTP resilience handler or none.

---

## 12. Related

ADR-06 (background processing), ADR-07 (outbox/inbox), ADR-12 (storage/search), ADR-13 (rate limiting). Races referenced: RACE-04, RACE-05, RACE-12, RACE-13. Invariants: INV-41…INV-48, INV-55 (private PDFs), INV-64 (message visibility).
