# Phase 6 — S2 readiness audit (before S3)

Status: **AUDIT COMPLETE** · Date: 2026-12-09 · Branch: `backend-implemenation` · Audited commit: `f317e03` (parent `fdd4a14`) · No code change, no new migration, no route.

Purpose: check that S2 is ready to build on, and remove two documentation/configuration inconsistencies that would mislead the S3 agent. S3 was **not** started.

---

## 1. Audit findings (read-only, before any change)

| Check | Result |
|---|---|
| Branch / HEAD | `backend-implemenation` · `f317e03` · parent `fdd4a14` (`fix(backend): complete s1 security readiness`) |
| Working tree at audit start | clean (no modified, no untracked files) |
| S2 commit | `f317e03` "feat(backend): implement slice s2 companies and vendor onboarding", 59 files, local only, not pushed |
| Phase 6 / S2 handoff | `docs/handoff/phase-6-s2-implementation.md` present, 11 sections, marked COMPLETE; index row 6 in `docs/handoff/README.md` |
| Phase 3 ADRs | 15 ADRs in `docs/backend/architecture/03-architecture-decisions.md`; ADR-12 (object storage + `pg_trgm`) is the only storage record |
| OD-25 wording | `open-decisions.md` and ADR-12 both say **"the storage vendor is a deployment configuration, not part of the architecture"** — closed 2026-12-08 |
| Phase 4 slices / dependency graph | S3 = `CatalogCore`, 8 tables, 10 routes, "after S1; parallel with S2"; dependency table lists `ProductMedia.FileId → FileAsset` as S1-provided |
| S2 contracts / traceability | `contracts/{companies,admin,files}.md` carry implemented notes; `02-traceability.md` §7 records S2 as 15 routes / 7 tables, total 38 routes |
| CI workflow | `.github/workflows/api.yml` runs a `postgres:17-alpine` service, database step, unit step; gate hard-coded `test "${total:-0}" -ge 15` while the suite has **22** |
| `FileAsset` / storage abstraction | `IFileStorage` (port, `IsConfigured`), `UnconfiguredFileStorage` registered in `DependencyInjection`, `IFileAssetStore` for metadata; `file_assets` table created by the **S1** migration `InitialIdentityAndPlatform` |
| Privacy | `FileAssetDto.visibility` is a constant `"Private"`; no route returns a permanent URL; no `UseStaticFiles`, no bucket configuration anywhere in the API |
| Fail-closed behaviour | every signed-URL step checks `IsConfigured` **before** inserting a row and throws `STORAGE_NOT_CONFIGURED`, mapped to `503` in `GlobalExceptionHandlingMiddleware` |

Two inconsistencies were found and are fixed below: the stale CI threshold, and three documents that still described the storage vendor as an open decision (`TBD(OD-25)`).

## 2. Objective and acceptance criteria

| Criterion | State |
|---|---|
| Audit the repository and report exact findings before changes | **met** (§1) |
| Determine the OD-25 distinction instead of guessing | **met** (§3) |
| No superseding ADR when the architecture did not change | **met** — ADR-12 unchanged in substance; an implementation-status table was added |
| FileAsset stays private; no public access path | **met** — verified in code and DTO (§1) |
| Upload routes fail closed safely | **met** — `503` before any write, proven by `FileAssetTests` |
| S3 dependencies documented; FileAsset usable without a provider | **met** (§5) |
| CI threshold fixed; derive the count from one source | **met** (§4) |
| CI fails when database tests are skipped, or when PostgreSQL is unavailable | **met** — four failing cases exercised locally (§4) |
| No Testcontainers added, existing steps preserved | **met** |
| S3 not started | **met** |

## 3. OD-25 — the answer, and why no ADR is superseded

The original decision wording (ADR-12, decision log 2026-12-08) closes the **architecture** and explicitly leaves the **vendor** to deployment:

> Private object storage behind `IFileStorage`, `FileAsset` metadata, signed upload/read URLs (≤5 min), scan state, no public documents. **The storage vendor is a deployment configuration, not an architectural choice** — no SDK type escapes the adapter.

So the case is **option 1 of the three**: the decision is closed, and the concrete provider is intentionally deployment-configurable. It is **not** a deferred decision, and **not** an S2 deviation.

| Layer | State |
|---|---|
| Storage architecture | **Closed** (ADR-12). Private, signed URLs, ownership re-checked, scan state |
| Storage provider selection | **Not selected, not an open decision.** No business rule depends on it |
| Deployment configuration | **Absent.** No endpoint, bucket or credential; `UnconfiguredFileStorage` is registered |
| Upload implementation | **Routes complete, storage step unavailable.** Validate → `503 STORAGE_NOT_CONFIGURED`, nothing written |
| Search half of ADR-12 (`pg_trgm`) | Not started; belongs to the S3 `CatalogCore` migration |

No superseding ADR was created, because nothing in the decision changed. What changed is documentation clarity:

- ADR-12 gained an **Implementation status after S2** table with the four layers above.
- `03-integrations-and-reliability.md` no longer labels the vendor `TBD(OD-25)`; it says "not selected — deployment configuration per ADR-12".
- `contracts/files.md` states that storage is private, that the provider is deployment configuration, and what a deployment must supply.
- `05-decision-resolution.md` PA-55…PA-57 row no longer implies an open decision.

A commercial provider is **not** selected: no project requirement asks for one.

## 4. CI database gate (changed)

`.github/workflows/api.yml`, `build-test` job — steps 1–5 and 9–10 are unchanged:

1. **New step "PostgreSQL is reachable"** before the suite: retries `pg_isready` (or a `/dev/tcp` probe when the client is absent) 10 times, then fails the job. A missing or stopped service can no longer look like a suite problem.
2. **Database step unchanged** (`--filter "Category=Database"`, TRX report).
3. **Replaced gate "Fail when the database suite did not execute as expected"**:
   - reads the expected count from **one documented source**: `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt` (currently `22` = S1 15 + S2 7), so the CI file no longer holds a number;
   - rejects an empty or non-numeric baseline;
   - fails when the TRX report is missing;
   - fails when `total` < expected (a silently deleted database test);
   - fails when `executed` < expected (skipped tests);
   - fails when `failed` > 0;
   - fails when any test in the report does not come from a `*.Database.*` class, which proves the `Database` category selected the whole suite. A TRX report does not carry traits, so the class namespace is the evidence; database tests live next to their `PostgresFixture`.

**Verified locally** (portable PostgreSQL 16.4 on `127.0.0.1:55432`, no hosted database):

| Check | Command | Result |
|---|---|---|
| Database suite | `dotnet test SouqSmart.slnx -c Release --filter "Category=Database" --logger "trx;LogFileName=database.trx"` with `SOUQSMART_TEST_DATABASE` | **22 passed, 0 failed, 0 skipped** |
| Gate on the real report | extracted `run:` block, `bash -e` | exit **0**, `baseline=22 total=22 executed=22 passed=22 failed=0 database-classes=22` |
| Gate, everything skipped (`executed="0"`) | same script, mutated report | exit **1**, "the rest were skipped" |
| Gate, three tests deleted (`total="19"`) | same script, mutated report | exit **1**, "Expected at least 22 …" |
| Gate, one failure (`failed="1"`) | same script, mutated report | exit **1**, "1 database tests failed" |
| Gate, report missing | same script | exit **1**, "the database suite did not run" |
| Readiness step, service up / down / no `pg_isready` | extracted block, port swapped | **0 / 1 / 0** |
| Workflow YAML | parsed with a YAML parser | valid, 10 steps, same order; parsed `run` blocks byte-equal to the scripts that were executed |

The mutated reports are hand-edited copies of the real TRX; they prove the gate **fails** in those cases, not that a real run produced them. **No GitHub Actions run exists** — CI is configured and locally exercised, not proven on a runner.

## 5. What S3 (and later slices) may assume

- `file_assets` exists (S1 migration `InitialIdentityAndPlatform`). S3 does not create it and must not alter it.
- `IFileAssetStore` (metadata) is usable without any provider: `ProductMedia.FileId` needs the row, not the object.
- `IFileStorage` (signed URLs) is **not** usable until a deployment supplies an adapter. Any S3 route that would return an image URL must check `IsConfigured` and fail closed the same way (ADR-12 status table).
- No S3 route needs to change when a provider arrives: one adapter registration replaces `UnconfiguredFileStorage`.
- S3 depends on S2 for exactly one route: `GET /companies/:id/products` needs an approved `Company` row.
- S3 adds the `pg_trgm` indexes; that is the second half of ADR-12, not an extension of S2.

## 6. Files changed by this audit

| Action | Path | Why |
|---|---|---|
| MODIFY | `.github/workflows/api.yml` | readiness step + baseline-derived gate; other steps untouched |
| CREATE | `apps/api/tests/SouqSmart.Tests/database-test-baseline.txt` | the single documented source of the expected database-test count |
| MODIFY | `docs/backend/architecture/03-architecture-decisions.md` | ADR-12 implementation-status table (four layers, no superseding ADR) |
| MODIFY | `docs/backend/architecture/03-integrations-and-reliability.md` | `TBD(OD-25)` → deployment configuration |
| MODIFY | `docs/backend/contracts/files.md` | privacy statement, deployment-configuration wording, fail-closed detail |
| MODIFY | `docs/backend/05-decision-resolution.md` | PA-55…PA-57 row no longer implies an open decision |
| MODIFY | `docs/handoff/phase-6-s2-implementation.md` | CI follow-up marked resolved, with a pointer here |
| MODIFY | `docs/handoff/README.md` | index row for this audit |
| CREATE | `docs/handoff/phase-6-s2-readiness-audit.md` | this document |

No file under `apps/api/src`, `apps/api/tests/**/*.cs`, `apps/web`, `packages` or the migrations changed.

## 7. Constraints for the next agent

- Never read `apps/api/.env`; never print a connection string or credential.
- Do not push, merge or touch frontend apps. Do not rewrite the S1/S2 migrations.
- A slice that changes the number of database tests updates `database-test-baseline.txt` in the same commit.
- Database tests stay in a `*.Database.*` namespace; the CI gate depends on it.
- Do not configure a storage provider, and do not reopen OD-25, without an explicit project requirement.

## 8. Explicitly not done

- No S3 work: no `CatalogCore` migration, no catalog entity, route or test.
- No storage provider, adapter, credential or configuration key was added.
- S2 business rules, routes, permissions and tests are untouched.
- The remaining S2 gaps are unchanged: per-route rate-limit quotas, PA-12/PA-13/PA-21, three-part company address, `productCount = 0`, `file_assets` scan state.
- CI was not run on GitHub; nothing is claimed about a runner result.

## 9. Next phase — S3 first actions (only after approval)

1. Read `docs/backend/04-implementation-slices.md` §S3 and `§6` row, then `contracts/catalog.md`.
2. Plan the 8 tables, 10 routes, `CatalogCore` migration, `pg_trgm` indexes (ADR-12 second half) and acceptance rows.
3. Update `database-test-baseline.txt` with the new database tests in the same commit.

## 10. Acceptance checklist

- [x] Branch, HEAD, parent and working tree reported from the repository
- [x] OD-25 wording read in the original ADR and decision log
- [x] Storage architecture, provider selection, deployment configuration and upload implementation separated
- [x] No superseding ADR, and the reason recorded
- [x] Privacy and fail-closed behaviour verified in code
- [x] S3 `FileAsset` dependencies written down
- [x] CI count derived from one documented source
- [x] Gate fails on a missing report, skipped tests, fewer tests, a failure, and a non-database test class
- [x] Readiness step fails when PostgreSQL is unreachable
- [x] Existing build and test steps preserved; no Testcontainers
- [x] S3 not started
