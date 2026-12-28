#!/usr/bin/env bash
# S11 part 5 soak runner. Local disposable PostgreSQL only.
# Lives in tools/soak (outside every API project and publish output).
#
# Usage: tools/soak/soak-s11.sh <phase> [total-runs]
#   phase = db      : the S11 database tests (SouqSmart.Tests.S11.Database) in a loop (default 100 runs)
#   phase = full    : the full test suite in a row (default 5 runs)
#   phase = single  : one full suite run with DOTNET_PROCESSOR_COUNT=1 (default 1 run)
#   phase = boundary: the part 6 time-boundary and TOTP atomicity tests in a loop (default 100 runs)
#
# Requires SOUQSMART_TEST_DATABASE in the process environment. The script never holds a
# connection string itself. It checks the host, prints LOCAL or REMOTE, and stops on REMOTE.
#
# After EVERY run it appends one line to the progress file (SOAK_PROGRESS, default
# /d/tmp/s11-soak-progress.txt): phase, run number, start and end time (UTC), exit code,
# total / passed / failed counts, the failing test names and, from the trx file, the duration
# of each failing test. A re-run resumes at the next run number, so an interrupted session
# continues from the recorded count. A failing run stops the loop (no retry, no skip) and its
# test output, trx and the tail of the PostgreSQL log stay in SOAK_LOGDIR (default /d/tmp/soak).
set -u

PHASE="${1:?usage: soak-s11.sh db|full|single|boundary [total-runs]}"
case "$PHASE" in
  db)       DEFAULT_TOTAL=100 ;;
  full)     DEFAULT_TOTAL=5 ;;
  single)   DEFAULT_TOTAL=1 ;;
  boundary) DEFAULT_TOTAL=100 ;;
  *) echo "unknown phase: $PHASE"; exit 2 ;;
esac
TOTAL="${2:-$DEFAULT_TOTAL}"

PROGRESS="${SOAK_PROGRESS:-/d/tmp/s11-soak-progress.txt}"
LOGDIR="${SOAK_LOGDIR:-/d/tmp/soak}"
PGLOG="${SOAK_PGLOG:-/d/tmp/pg16work/pgrun.log}"
REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
API_DIR="$REPO_ROOT/apps/api"
DB_FILTER="FullyQualifiedName~SouqSmart.Tests.S11.Database"
BOUNDARY_FILTER="FullyQualifiedName~SouqSmart.Tests.S11.Database.TimeBoundaryAuditTests|FullyQualifiedName~SouqSmart.Tests.S11.Database.TwoFactorAtomicityTests"

CS="${SOUQSMART_TEST_DATABASE:-}"
if [ -z "$CS" ]; then echo "SOUQSMART_TEST_DATABASE is not set"; exit 2; fi
HOSTV=$(printf '%s' "$CS" | sed -n 's/.*Host=\([^;]*\).*/\1/p')
case "$HOSTV" in
  127.0.0.1|localhost|::1) echo "DB HOST LOCAL" ;;
  *) echo "DB HOST REMOTE - STOP"; exit 2 ;;
esac

mkdir -p "$LOGDIR" "$(dirname "$PROGRESS")"
touch "$PROGRESS"

last=$(grep "^phase=${PHASE} " "$PROGRESS" 2>/dev/null | sed -n 's/.*run=\([0-9]*\).*/\1/p' | sort -n | tail -n 1)
start=$(( ${last:-0} + 1 ))
if [ "$start" -gt "$TOTAL" ]; then echo "phase=$PHASE already has $last of $TOTAL recorded runs"; exit 0; fi

echo "phase=$PHASE runs=$start..$TOTAL progress=$PROGRESS"
cd "$API_DIR" || exit 2

for run in $(seq "$start" "$TOTAL"); do
  started=$(date -u +"%Y-%m-%dT%H:%M:%SZ")
  log="$LOGDIR/${PHASE}-run${run}.log"
  trx="$LOGDIR/${PHASE}-run${run}.trx"
  rm -f "$trx"

  if [ "$PHASE" = "db" ] || [ "$PHASE" = "boundary" ]; then
    [ "$PHASE" = "boundary" ] && FILTER="$BOUNDARY_FILTER" || FILTER="$DB_FILTER"
    dotnet test tests/SouqSmart.Tests -c Release --no-build --nologo \
      --filter "$FILTER" \
      --logger "trx;LogFileName=${PHASE}-run${run}.trx" --results-directory "$LOGDIR" \
      > "$log" 2>&1
    code=$?
  elif [ "$PHASE" = "single" ]; then
    DOTNET_PROCESSOR_COUNT=1 dotnet test tests/SouqSmart.Tests -c Release --no-build --nologo \
      --logger "trx;LogFileName=${PHASE}-run${run}.trx" --results-directory "$LOGDIR" \
      > "$log" 2>&1
    code=$?
  else
    dotnet test tests/SouqSmart.Tests -c Release --no-build --nologo \
      --logger "trx;LogFileName=${PHASE}-run${run}.trx" --results-directory "$LOGDIR" \
      > "$log" 2>&1
    code=$?
  fi

  ended=$(date -u +"%Y-%m-%dT%H:%M:%SZ")
  summary=$(grep -E "^(Passed|Failed)!" "$log" | tail -n 1)
  total=$(printf '%s' "$summary" | sed -n 's/.*Total: *\([0-9]*\).*/\1/p')
  passed=$(printf '%s' "$summary" | sed -n 's/.*Passed: *\([0-9]*\).*/\1/p')
  failed=$(printf '%s' "$summary" | sed -n 's/.*Failed: *\([0-9]*\).*/\1/p')

  failures=""
  durations=""
  if [ -f "$trx" ]; then
    failures=$(perl -0777 -ne 'while (/<UnitTestResult\b[^>]*>/g) { my $t=$&; next unless $t =~ /outcome="Failed"/; my ($n)=$t=~/testName="([^"]*)"/; print "$n; "; }' "$trx")
    durations=$(perl -0777 -ne 'while (/<UnitTestResult\b[^>]*>/g) { my $t=$&; next unless $t =~ /outcome="Failed"/; my ($n)=$t=~/testName="([^"]*)"/; my ($d)=$t=~/duration="([^"]*)"/; print "$n=$d; "; }' "$trx")
  fi

  line="phase=${PHASE} run=${run} exit=${code} total=${total:-?} passed=${passed:-?} failed=${failed:-?} start=${started} end=${ended} failing=[${failures}] failing_durations=[${durations}] trx=${trx} log=${log}"
  printf '%s\n' "$line" >> "$PROGRESS"
  echo "$line"

  if [ "$code" -ne 0 ]; then
    if [ -f "$PGLOG" ]; then tail -n 500 "$PGLOG" > "$LOGDIR/pg-${PHASE}-run${run}.log" 2>/dev/null || true; fi
    echo "RUN FAILED at phase=$PHASE run=$run exit=$code; stopped without retry"
    tail -n 60 "$log"
    exit 1
  fi
done

echo "phase=$PHASE complete: runs $start..$TOTAL recorded in $PROGRESS"
