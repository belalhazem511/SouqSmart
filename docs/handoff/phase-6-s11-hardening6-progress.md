# Phase 6 — S11 hardening PART 6 progress (time-boundary and atomicity audit)

Branch: `backend-implementation`. Start HEAD: `3eb7478` (S11 part 5 end, S11 COMPLETE per owner
decision 3). No push, no merge, no history rewrite (the owner pushes).

Scope of part 6: Step 1 move the soak tool to `tools/soak`; Step 2 TOTP atomicity on real
PostgreSQL; Step 3 time-boundary audit of every one-time or expiring mechanism with tests and
mutation proofs; Step 4 re-soak only if product code changed; then finish docs, the S12 prompt
and a pull request from `backend-implementation` into `main` (not merged).

## Step 0 — resume baseline on `3eb7478` (local disposable PostgreSQL 16.4, host checked LOCAL)

- HEAD `3eb7478`, branch `backend-implementation`, `git status` clean except the untracked
  `Souq-Smart-S5-Continuation-Handoff.md` (left untouched).
- Build `dotnet build SouqSmart.slnx -c Release`: **0 warnings, 0 errors**.
- Full suite `dotnet test tests/SouqSmart.Tests -c Release --no-build`: **617/617**.
- `--filter "Category=Database"`: **201/201** = `database-test-baseline.txt` (201).
- Migrations: 31 files in `Persistence/Migrations` = 15 pairs + snapshot (15 migrations).
- 160 routes, 78 tables, `has-pending-model-changes` clean: recorded at part 4/5 on unchanged
  schema code; re-measured in Step 3/4 where the full check runs.

## Step 1 — soak tool moved out of the API folder (commit "chore(tools): move the soak runner to tools/soak")

- `git mv apps/api/soak/soak-s11.sh tools/soak/soak-s11.sh` (normal move commit, no history
  rewrite). `apps/api/soak` no longer exists and no soak file is tracked under `apps/api`.
- Script now derives the API folder from its own location
  (`REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"`, `API_DIR="$REPO_ROOT/apps/api"`),
  so it is not tied to one absolute path.
- Secret check: `grep -niE "password|secret|Host=|postgres://|DATABASE_URL|supabase|@domain"` on
  the script gives one match — the `sed` expression that READS the host name out of the process
  environment variable `SOUQSMART_TEST_DATABASE` to decide LOCAL or REMOTE. The script holds no
  connection string, host, project ref or password and reads the database connection only from
  the process environment.
- Remote refusal: `SOUQSMART_TEST_DATABASE=...remote... bash tools/soak/soak-s11.sh db 1` →
  prints `DB HOST REMOTE - STOP`, exit 2, no test runs.
- `bash -n tools/soak/soak-s11.sh` syntax ok.
- No csproj or solution file references the tool (`grep soak --include=*.csproj --include=*.slnx
  --include=*.props` = no matches). The single Dockerfile is `apps/api/Dockerfile` with build
  context `apps/api`, so `tools/` is outside every Docker build context; `apps/api/.dockerignore`
  now also lists `soak` as a defensive exclusion. The API publish output cannot contain the
  tool because it is not referenced by any project.
- Docs updated to the new path: `phase-6-s11-hardening5-progress.md`,
  `phase-6-s11-implementation.md`, `README.md`; no `apps/api/soak` remains in `docs/handoff`.
- Docs/tooling commit only (no C# change): no build run for this commit.
