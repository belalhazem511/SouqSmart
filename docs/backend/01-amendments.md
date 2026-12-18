# Phase 1 — Amendment register

Status: **open register** · Created 2026-12-08 (Phase 5) · Companions: `01-invariants-and-concurrency.md`, `01-status-machines.md`, `01-domain-model.md`

Phase 1 documents are historical. When a later phase changes a Phase 1 rule, the change is recorded **here** and the original text is left untouched. Read this register together with the Phase 1 document it amends.

Decisions that produced these amendments: `05-decision-resolution.md`.

---

## AM-01 — Inventory decrement timing (A-7)

**Amends:** `01-invariants-and-concurrency.md` INV-16, INV-17; `01-status-machines.md` §1 (Order) and §2 (VendorOrder) notes on stock; `01-domain-model-sales.md` (`SellerOffer` quantity columns); `01-domain-model-orders.md` (`OrderItem` reservation note).

**Phase 1 wording that is amended:** "stock is decremented when the order is confirmed".

**Amended rule (authoritative):**

| Event | `QuantityOnHand` | `QuantityReserved` |
|---|---|---|
| Reservation created (checkout confirm) | unchanged | `+qty` |
| Reservation confirmed (payment captured) | unchanged | unchanged |
| Released: cancel, expiry, payment failure | unchanged | `−qty` |
| Fulfilled (shipment delivered / vendor order completed) | `−qty` | `−qty`, in one statement |

`AvailableQuantity` is always computed as `QuantityOnHand − QuantityReserved` and is never stored.

**Unchanged by this amendment:** the transitions themselves, INV-18 (`available ≥ 0`), INV-19 (no oversell under concurrency), the reservation → order link (OD-43), and the single-writer rule per offer row.

**Consequences for later slices:** S5 creates `inventory_reservations` and the `0 ≤ reserved ≤ on_hand` check; S7 reserves on confirm and releases on cancel/expiry; S7 fulfils (both columns). Every quantity change writes exactly one `InventoryTransaction` row with a matching type.

---

## AM-02 — Partial index on reservation expiry (A-8)

**Amends:** `01-invariants-and-concurrency.md` (index list for `InventoryReservation`).

**Amended rule:** the expiry index is partial — `(expires_at) WHERE status = 'Active'` — not a full-table index. Created in the S5 migration together with the table. The sweeper in ADR-05 depends on it; terminal reservations (`Released`, `Expired`, `Consumed`) must not be scanned.

---

## AM-03 — `Staff` role (A-9)

**Amends:** `01-domain-model-authentication.md` (role catalogue) and the `RoleCode` list used by `UserRole`.

**Amended rule:** `Staff` is a first-class role row with its own permission set. It does **not** inherit `Admin` permissions, has no vendor capability, and carries no company context. `GET /auth/me` returns the caller's effective permissions. Implemented in S1; the staff *actions* that use these permissions arrive in S11/S13.

---

## AM-04 — Installation appointment statuses and consultation topics (A-3)

**Amends:** `01-domain-model-installation.md` (`InstallationAppointment.Status`); `01-domain-model-consultation.md` (`ConsultationRequest.Topic`).

**Phase 1 wording that is amended:** `InstallationAppointment.Status` is `Scheduled`, `Confirmed`, `InProgress`, `Completed`, `NoShow`, `Cancelled`. The consultation topic set is not fixed in the domain model; the Phase 1 proposal used a different list.

**Amended rule (authoritative):**

- `InstallationAppointmentStatus` is `Requested | Scheduled | InProgress | Completed | Failed | Cancelled | Rescheduled`. `Requested` is the new appointment row created by a reschedule; `Rescheduled` is terminal for the old row; `Failed` records a failed visit. `Confirmed` and `NoShow` are not used.
- `ConsultationTopic` is `Design | ProductSelection | Installation | Other`, exactly the values of the `POST /consultations` contract.

**Unchanged by this amendment:** the `InstallationRequest` state machine (`Requested → Assigned → Scheduled → InProgress → Completed/Failed/Cancelled`), INV-62 (provider evidence before customer confirmation), and the rule that appointments are rows and never change time in place.

**Consequences for later slices:** S10 implements both enums in `InstallationEnums.cs`; the migration `InstallationAndConsultation` creates the tables with these values. S11 and later slices must use these values.
