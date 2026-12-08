# Contract — Shipping, installation & consultation (10 routes)

Owner modules: `01-domain-model-shipping.md`, `01-domain-model-installation.md`, `01-domain-model-consultation.md`, `01-domain-model-companies.md` (`ServiceArea`).

Entities: `ServiceArea`, `ShippingRate`, `Shipment`, `ShipmentEvent`, `ServiceProvider`, `InstallationRequest`, `InstallationAppointment`, `ConsultationRequest`, `Company`, `Order`, `VendorOrder`, `FileAsset`, `Notification`, `AuditLog`.

Responsibility for fulfilment and installation (platform vs vendor vs third party) is **TBD(OD-05)**; the contract fixes the shapes and returns `TBD` where a decision is needed. Provider assignment and completion (`OD-36`) are Phase 3.

---

#### `GET /shipping/areas`

| Field | Value |
|---|---|
| Purpose | List service areas (coverage lookup for checkout and address forms) |
| Access | `anonymous` |
| Request | query `governorateId?`, `cityId?`, `serviceKind?` (`Shipping`\|`Installation`\|`Both`), `companyId?` |
| Response | `200 ServiceAreaDto[]` — `{ id, governorate: { id, nameAr, nameEn }, city: { id, nameAr, nameEn }, districts?: string[], serviceKind, isNationwide, deliveryDays: { min, max }?, codAvailable, installationAvailable }` |
| Status codes | `200`, `400` |
| Error codes | `INVALID_FILTER` |
| Page / sort / filter | not paginated (bounded by governorate/city count); sorted by governorate then city |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `ServiceArea`, `Company`, `ShippingRate` (coverage join) |
| INV / RACE | INV-08; `serviceKind` exists because the spec's single table is ambiguous (`ServiceArea.ServiceKind`, Phase 1 decision) |

Notes: this is a **lookup**, not an eligibility guarantee — checkout re-evaluates coverage with the cart's companies and returns `SHIPPING_UNAVAILABLE`/`AREA_NOT_COVERED` (`contracts/cart-checkout.md`). Cache `max-age=300`.

---

#### `GET /shipments/:id/tracking`

| Field | Value |
|---|---|
| Purpose | Track one authorized shipment |
| Access | `customer` (own order); `vendor` (own vendor order); `admin`; `provider` (assigned installation/shipment only) |
| Request | path `id`; query `includeEvents?` (default `true`) |
| Response | `200 ShipmentTrackingDto` — `{ id, orderId, vendorOrderId, status, carrier?, trackingNumber?, trackingUrl?, shippedAt?, estimatedDelivery?, deliveredAt?, events: [{ at, code, descriptionAr, descriptionEn, location? }], proofOfDeliveryUrl? }` |
| Status codes | `200`, `401`, `403`, `404` |
| Error codes | `NOT_FOUND` (not owned/assigned → `404`, INV-02) |
| Page / sort / filter | events newest first, capped at 100 |
| Idempotency | safe GET |
| Transitions | none (tracking reads; carrier events arrive out of band) |
| Entities touched | `Shipment`, `ShipmentEvent`, `VendorOrder`, `Order`, `FileAsset` |
| INV / RACE | INV-07, INV-02; OD-35 (carrier aggregation) pending |

Notes: `trackingUrl` (carrier page) is allowed; the API never proxies an unverified external status into `events` without recording the source. If no carrier integration exists, `events` is empty and `status` is the vendor order's — no invented steps.

---

#### `GET /installations`

| Field | Value |
|---|---|
| Purpose | List own installation requests |
| Access | `customer` / `business` |
| Request | query `status?`, `createdFrom?`, `createdTo?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<InstallationSummaryDto>` — `{ id, reference, status, productSummary, city, requestedAt, appointment?: { id, scheduledAt, windowEnd, status }, canReschedule, canConfirm }` |
| Status codes | `200`, `400`, `401` |
| Error codes | `UNAUTHORIZED`, `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset, default `-requestedAt`; sort `requestedAt`, `appointment.scheduledAt`, `status` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `InstallationRequest`, `InstallationAppointment`, `ServiceProvider` |
| INV / RACE | INV-07 |

---

#### `POST /installations`

| Field | Value |
|---|---|
| Purpose | Request installation |
| Access | `customer` / `business` |
| Request | `CreateInstallationRequest` — `orderId`, `orderItemIds: uuid[]` (must belong to the caller's order), `addressId` or inline `address`, `preferredWindows: [{ date, from, to }]` (1–3), `contact: { name, phone }`, `notes?`, `accessNotes?` |
| Response | `201 InstallationDetailDto` with `status: "Requested"` |
| Status codes | `201`, `400`, `401`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND` (order/item), `AREA_NOT_COVERED`, `ILLEGAL_STATE_TRANSITION` (item not delivered / not installed-eligible), `PROVIDER_NOT_AVAILABLE` (no provider covers the area — `detail` lists the searched area) |
| Page / sort / filter | n/a |
| Idempotency | Unique open request per `(orderItemIds)` set; a repeat returns the existing request (`200`) |
| Transitions | `InstallationRequest`: `— → Requested`; `InstallationAppointment`: none yet (created by `Schedule`) |
| Entities touched | `InstallationRequest`, `InstallationAppointment` (scheduled windows), `ServiceProvider` (eligibility read), `ServiceArea`, `Order`, `OrderItem`, `Address` (snapshot), `Notification`, `AuditLog` |
| INV / RACE | INV-38 (address snapshot), INV-62 (provider scoped); installation eligibility per product is **TBD(OD-05)** |

Notes: whether installation is purchased (paid line item) or free/after-sales is **TBD(OD-05)** — the contract does not add a price field; if it becomes paid, a `Payment` purpose is added with a documented OD reference. Requiring `Delivered` items is a deliberate guard: installing undelivered goods is a scheduling trap.

---

#### `GET /installations/:id`

| Field | Value |
|---|---|
| Purpose | View installation details |
| Access | `customer` (own); `vendor`/`provider` (assigned); `admin` |
| Request | path `id` |
| Response | `200 InstallationDetailDto` — `{ id, reference, status, order: { id, orderNumber }, items, address (snapshot), contact, appointments: [{ id, scheduledAt, windowEnd, status, provider?: { id, nameAr, nameEn, phone? }, notes? }], evidence: DocumentRefDto[], history: StatusEventDto[], allowedActions }` |
| Status codes | `200`, `401`, `403`, `404` |
| Error codes | `NOT_FOUND` |
| Page / sort / filter | appointments/appointments history inline (bounded) |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `InstallationRequest`, `InstallationAppointment`, `ServiceProvider`, `FileAsset`, `Order` |
| INV / RACE | INV-07, **INV-62**, INV-02 |

Notes: provider phone is revealed to the customer only once an appointment is `Scheduled` — before that there is nobody to call. Providers see only their own assignments.

---

#### `POST /installations/:id/reschedule`

| Field | Value |
|---|---|
| Purpose | Request a new appointment |
| Access | `customer` (own); `admin`; `provider` (its own appointment, when it must move) |
| Request | `RescheduleInstallationRequest` — `preferredWindows: [{ date, from, to }]` (1–3), `reason` |
| Response | `200 InstallationDetailDto` with a **new** appointment row and the old one `Rescheduled` |
| Status codes | `200`, `400`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `APPOINTMENT_SLOT_UNAVAILABLE`, `ILLEGAL_STATE_TRANSITION` (after `Completed`/`Cancelled`), `INSTALLATION_STATE_NOT_CANCELLABLE`? — use the specific state code below |
| Page / sort / filter | n/a |
| Idempotency | Not idempotent (each call requests a new window); guard by rejecting an identical open request within a short window (`409`) |
| Transitions | `InstallationAppointment`: `Scheduled → Rescheduled` (terminal); new appointment `— → Requested`; `InstallationRequest`: `Scheduled → Assigned` (awaiting re-schedule) |
| Entities touched | `InstallationRequest`, `InstallationAppointment`, `Notification`, `AuditLog` |
| INV / RACE | INV-62; slot capacity/availability is configuration (OD-36) |

Notes: appointments are **rows, never mutated into a different time** — the old appointment keeps its history (`Rescheduled`) and a new row is created. That is what makes "who moved it and when" answerable. The state machine in `01-status-machines.md` §9 has no `Rescheduled` state on the request; the request returns to `Assigned` and the appointment carries the outcome. A mismatch would be a model change, so the appointment status enum must include `Requested|Scheduled|InProgress|Completed|Failed|Cancelled|Rescheduled` — recorded as an amendment in the Phase 2 handoff (it extends `InstallationAppointment`, not `InstallationRequest`).

---

#### `POST /installations/:id/confirm`

| Field | Value |
|---|---|
| Purpose | Confirm completion |
| Access | `customer` (own) — the customer's acceptance; `admin` on their behalf |
| Request | `ConfirmInstallationRequest` — `satisfied: bool`, `rating?: 1..5`, `comment?`, `signatureFileAssetId?`, `photos?: uuid[]` |
| Response | `200 InstallationDetailDto` with `status: "Completed"` (or `Failed` when `satisfied=false` and the reason qualifies) |
| Status codes | `200`, `400`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `ILLEGAL_STATE_TRANSITION` (not `InProgress`/`Scheduled`), `INSTALLATION_COMPLETION_EVIDENCE_REQUIRED` (provider evidence missing), `NOT_FOUND` |
| Page / sort / filter | n/a |
| Idempotency | Idempotent (already `Completed` → `200`, `satisfied` must match or `409`) |
| Transitions | `InstallationRequest`: `InProgress → Completed` (or `Failed` when the customer reports failure with evidence); `InstallationAppointment`: `InProgress → Completed`/`Failed` |
| Entities touched | `InstallationRequest`, `InstallationAppointment`, `FileAsset`, `Notification`, `AuditLog`, `ServiceProvider` (quality counters) |
| INV / RACE | **INV-62** — completion impossible without provider evidence; the customer confirms, it does not create evidence |

Notes — deliberate split of duties: the **provider** supplies completion evidence (that is `INV-62`), the **customer** confirms satisfaction. This route cannot complete an installation that has no evidence (`409`), which prevents a customer from "completing" work that never happened. A `satisfied=false` confirmation records a failure and notifies admin; whether it triggers a refund or re-visit is `TBD(OD-05/OD-34)`.

---

#### `GET /consultations`

| Field | Value |
|---|---|
| Purpose | List own consultation requests |
| Access | `customer` / `business` |
| Request | query `status?`, `createdFrom?`, `createdTo?`, `sort`, `pageIndex`, `pageSize` |
| Response | `200 PaginatedResponse<ConsultationSummaryDto>` — `{ id, reference, topic, status, requestedAt, scheduledAt?, consultantName?, canCancel }` |
| Status codes | `200`, `400`, `401` |
| Error codes | `UNAUTHORIZED`, `INVALID_FILTER`, `INVALID_SORT` |
| Page / sort / filter | offset, default `-requestedAt`; sort `requestedAt`, `scheduledAt`, `status` |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `ConsultationRequest`, `UserAccount` (consultant) |
| INV / RACE | INV-07 |

---

#### `POST /consultations`

| Field | Value |
|---|---|
| Purpose | Request a consultation |
| Access | `customer` / `business` |
| Request | `CreateConsultationRequest` — `topic` (`Design`\|`ProductSelection`\|`Installation`\|`Other`), `description` (≤ 2000), `preferredChannel: "Phone"\|"Video"\|"InPerson"` (**FEATURE-GATED**, OD-36), `preferredSlots?: [{ date, from, to }]`, `contact: { name, phone }`, `attachmentFileAssetIds?: uuid[]` |
| Response | `201 ConsultationDetailDto` with `status: "Requested"` |
| Status codes | `201`, `400`, `401`, `403`, `409` |
| Error codes | `VALIDATION_ERROR`, `POLICY_TBD` (a **paid** consultation without approved pricing), `FEATURE_DISABLED` (channel not enabled) |
| Page / sort / filter | n/a |
| Idempotency | Not keyed; a duplicate open request for the same topic within a short window → `409 CONFLICT` with the existing id |
| Transitions | `ConsultationRequest`: `— → Requested` |
| Entities touched | `ConsultationRequest`, `FileAsset`, `Notification`, `AuditLog` |
| INV / RACE | INV-01; pricing is `TBD(OD-01/OD-06 family)` and the route must not invent a fee |

Notes: `Expire` is a system transition (no slot within the configured window) — there is no client route for it. Whether consultations are free, paid or bundled with a subscription is **TBD**; the contract exposes no amount field, so adding pricing later is additive.

---

#### `GET /consultations/:id`

| Field | Value |
|---|---|
| Purpose | View consultation details |
| Access | `customer` / `business` (own); `admin`; the assigned consultant |
| Request | path `id` |
| Response | `200 ConsultationDetailDto` — `{ id, reference, topic, description, status, channel, contact: { name, phone }, preferredSlots: [{ date, from, to }], scheduledAt?, consultant?: { displayName, phone? }, notesAr?, notesEn? (consultant notes, customer-visible subset), attachments: DocumentRefDto[], outcome?: { summaryAr, summaryEn } , history: StatusEventDto[], canCancel }` |
| Status codes | `200`, `401`, `403`, `404` |
| Error codes | `NOT_FOUND` |
| Page / sort / filter | history inline, capped at 50 |
| Idempotency | safe GET |
| Transitions | none |
| Entities touched | `ConsultationRequest`, `UserAccount` (consultant), `FileAsset` |
| INV / RACE | INV-07; consultant notes must be split into internal vs customer-visible fields, not filtered in the client |

Notes: consultant phone is revealed only after `Scheduled` — the same rule as an installation provider, for the same reason: before scheduling there is nobody to call. Cancellation has no registry route (see `02-proposed-additions.md`); until it exists, the customer cancels through support, which is a real gap and is recorded as such rather than invented here.
