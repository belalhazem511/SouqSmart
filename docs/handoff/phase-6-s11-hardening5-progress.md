# Phase 6 — S11 hardening PART 5 progress (soak closure and read-back gaps)

Branch: `backend-implementation` (local only). S11 stays HARDENED until A–E of part 5 are proven.
Part 4 ended at `3a1c0d5` (S11 HARDENED: soak E not completed, 66 read-back gaps).

## Owner decisions (recorded)

1. Finish the soak BEFORE S12, on the FINAL commit, and repeat the final gate before any COMPLETE
   claim. **CLOSED.**
2. Close the 66 read-back gaps BEFORE any S12 feature, in this order: (a) auth and account,
   (b) cart, checkout, orders and payments (money paths), (c) everything else. **CLOSED.**
3. First Admin creation: do NOT build it now. It is the FIRST task of S12: a one-time CLI or dev
   tool, not referenced by the API project and excluded from publish output, refuses a non-local
   database unless `SOUQ_ALLOW_REMOTE_MIGRATE=yes` is set in that shell, takes the email and the
   initial password from the process environment or a hidden prompt (never command-line arguments,
   never logged or written to a file), idempotent, writes an audit entry, creates the account with
   the Admin role and forces 2FA enrolment before any admin permission works. The gap stays
   documented until then. **CLOSED.**
4. Who decides returns stays OPEN (hybrid behind configuration recommended; no behaviour change;
   money stays gated `POLICY_TBD` / `FEATURE_DISABLED`). The S11 migration is FROZEN (new
   migration only). **OPEN / CLOSED.**

## Step 0 — baseline (local disposable PostgreSQL 16.4, host checked LOCAL, fresh database from zero)

Build 0 warnings / 0 errors; `has-pending-model-changes`: no changes; 15 migrations (31 files in
`Persistence/Migrations` = 15 pairs + snapshot); 78 tables; 0 without RLS; 160 routes (part 4
measure); database tests 174/174; full suite 589/589. Baseline matches part 4.

## A — gap list truly frozen (commit "S11 part 5 A+C+D")

- `S11/PersistenceReadbackFrozenGaps.cs` (new): the exact 66 gap keys, generated from the registry
  rows that are gaps, and `Maximum = 66` (never increases).
- `S11/PersistenceReadbackRegistry.cs`: `KnownGapCount` removed; the frozen file is the one source.
- `S11/PersistenceReadbackMetaTests.cs`: now fails when (a) a served mutating route has no
  registry row (existing), (b) a route is registered as a gap that is not in the frozen baseline,
  (c) the frozen baseline is longer than `Maximum`, (d) the baseline holds a key that is no longer
  a registry gap, (e) a covered entry names no existing `[Fact]` carrying the Database trait
  (existing). To cover a route: set the registry test name AND delete the key from the frozen file
  in the same commit.
- **Mutation proof M31:** `PATCH api/v1/reviews/{id:guid}` set to a gap → meta-test **FAIL**
  ("found at least one item {PATCH api/v1/reviews/{id:guid}}"); restored → PASS.

## C — CI exact-count gate without namespaces

- `.github/workflows/api.yml`: the `database_classes` check (namespace string `*.Database.`) is
  removed. The gate now relies only on the `--filter "Category=Database"` run and the exact
  equality of total / executed / failed against `database-test-baseline.txt`. A moved test keeps
  its place; a test that loses the trait drops out of the run and the equality fails.
- `tests/SouqSmart.Tests/S11/DatabaseTestInventoryTests.cs` (new unit test, no Database trait):
  reads the same baseline file and counts the assembly's `[Fact]` methods whose class carries
  `[Trait("Category","Database")]`; it must equal the baseline integer. A lost trait or a new
  database test without a baseline update fails in the unit part of the suite, before CI.
- **Mutation proof M32:** Database trait removed from `CodOrderTests` → inventory test **FAIL**
  ("found 172, expected 176") and `--filter "Category=Database"` gave **172** (baseline 176 would
  fail the gate); restored → PASS. CI was NOT run.
- Local reproduction of the gate on the final tree: `--filter "Category=Database"` gives 176 =
  baseline 176 (run in the final gate).

## D — COD failure paths (real API on PostgreSQL)

- `CodOrderTests.Cod_order_cannot_be_delivered_twice_and_captures_payment_exactly_once`: a second
  `Delivered` by the vendor and a customer cancel after delivery are both refused (400/409); the
  payment stays Paid with the same timestamp, one Sale ledger row, one invoice, stock 4/0, vendor
  order Delivered, parent order Delivered.
- `CodOrderTests.Cod_order_cancel_is_refused_after_processing_and_there_is_no_delivery_failure_transition`:
  there is NO delivery-failed/refused state in `VendorOrderStatus` (checked by the test) — recorded
  as a gap; a customer cancel after `Processing` is refused; an unknown status string is 400; rows
  unchanged (order not cancelled, vendor order Processing, stock 4/0 with no Return transaction,
  payment Pending, no Sale row, no invoice).
- **Defect found and fixed (failing test first):** an unknown status string on
  `PATCH /api/v1/vendor/orders/{id}/status` answered **500 SERVER_ERROR** because the handler used
  `Enum.Parse`. `UpdateVendorOrderStatusHandler` now uses `Enum.TryParse` (rejects numeric
  strings too) and throws `VALIDATION_ERROR` (400). **Mutation proof M33:** restore `Enum.Parse` →
  the named test **FAIL** ("found 500"); restored → PASS.
- Baseline 174 → **176** (+2 COD tests).
