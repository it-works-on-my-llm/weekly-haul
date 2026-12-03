#!/usr/bin/env bash
# Tests for the CI OK rules in .github/ci-ok.jq.
#
# Each case builds a jobs payload shaped like the GitHub API response
# (GET /repos/{repo}/actions/runs/{id}/attempts/{n}/jobs), runs
# jq -e -f .github/ci-ok.jq on it for one event, and checks pass or fail.
#
# Run from the repository root: bash .github/ci-ok-tests.sh
set -euo pipefail

rules="$(dirname "$0")/ci-ok.jq"
failures=0
total=0

# job NAME STATE prints one job object.
# STATE: ok (success), failed (ran and failed), timed_out (ran and timed
# out), ran_cancelled (got a runner, ran steps, then was cancelled),
# unassigned (cancelled, runner_id 0, no steps), running (CI OK itself).
job() {
  local name=$1 state=$2
  case "$state" in
    ok)            jq -n --arg n "$name" '{name: $n, conclusion: "success",   runner_id: 101, steps: [{name: "Run"}]}' ;;
    failed)        jq -n --arg n "$name" '{name: $n, conclusion: "failure",   runner_id: 102, steps: [{name: "Run"}]}' ;;
    timed_out)     jq -n --arg n "$name" '{name: $n, conclusion: "timed_out", runner_id: 103, steps: [{name: "Run"}]}' ;;
    ran_cancelled) jq -n --arg n "$name" '{name: $n, conclusion: "cancelled", runner_id: 104, steps: [{name: "Run"}]}' ;;
    unassigned)    jq -n --arg n "$name" '{name: $n, conclusion: "cancelled", runner_id: 0,   steps: []}' ;;
    running)       jq -n --arg n "$name" '{name: $n, conclusion: null,        runner_id: 105, steps: [{name: "Run"}]}' ;;
    *) echo "unknown state: $state" >&2; exit 2 ;;
  esac
}

# run_jobs prints a full payload. Arguments are the states of the macOS
# jobs and of Build and test (Linux):
#   BT_ARM BT_INTEL AOT_ARM AOT_INTEL [LINUX]
# Every other job succeeds. CI OK is included as still running.
run_jobs() {
  local bt_arm=$1 bt_intel=$2 aot_arm=$3 aot_intel=$4 linux=${5:-ok}
  {
    job "Build and test (Linux)" "$linux"
    job "Build and test (Windows)" ok
    job "Build and test (macOS)" "$bt_arm"
    job "Build and test (macOS Intel)" "$bt_intel"
    job "Format" ok
    job "Native AOT (Linux)" ok
    job "Native AOT (Windows)" ok
    job "Native AOT (macOS)" "$aot_arm"
    job "Native AOT (macOS Intel)" "$aot_intel"
    job "CI OK" running
  } | jq -s '{total_count: length, jobs: .}'
}

# check LABEL EVENT EXPECTED(pass|fail) PAYLOAD
check() {
  local label=$1 event=$2 expected=$3 payload=$4 actual
  total=$((total + 1))
  if jq -e --arg event "$event" -f "$rules" <<<"$payload" >/dev/null; then
    actual=pass
  else
    actual=fail
  fi
  if [ "$actual" = "$expected" ]; then
    printf 'ok    %-58s %-12s %s\n' "$label" "$event" "$actual"
  else
    printf 'FAIL  %-58s %-12s expected %s, got %s\n' "$label" "$event" "$expected" "$actual"
    failures=$((failures + 1))
  fi
}

# both LABEL PR_EXPECTED PUSH_EXPECTED PAYLOAD
both() {
  check "$1" pull_request "$2" "$4"
  check "$1" push "$3" "$4"
}

both "1. all success" pass pass \
  "$(run_jobs ok ok ok ok)"
both "2. Apple Silicon unassigned, Intel success" pass pass \
  "$(run_jobs unassigned ok unassigned ok)"
both "3. Intel unassigned, Apple Silicon success" pass pass \
  "$(run_jobs ok unassigned ok unassigned)"
both "4. both macOS unassigned" pass fail \
  "$(run_jobs unassigned unassigned unassigned unassigned)"
check "4. both macOS unassigned" schedule fail \
  "$(run_jobs unassigned unassigned unassigned unassigned)"
both "5. Apple Silicon ran and failed, Intel success" fail fail \
  "$(run_jobs failed ok ok ok)"
both "6. Intel ran and failed, Apple Silicon success" fail fail \
  "$(run_jobs ok ok ok failed)"
both "7. a Linux job failed" fail fail \
  "$(run_jobs ok ok ok ok failed)"
both "8. no jobs at all" fail fail \
  '{"total_count": 0, "jobs": []}'
both "9. Apple Silicon timed out, Intel success" fail fail \
  "$(run_jobs ok ok timed_out ok)"
both "10. Intel got a runner then was cancelled" fail fail \
  "$(run_jobs ok ran_cancelled ok ok)"
both "11. build and test has macOS, Native AOT has none" pass fail \
  "$(run_jobs ok unassigned unassigned unassigned)"
both "12. each job type succeeds on a different flavour" pass pass \
  "$(run_jobs ok unassigned unassigned ok)"

no_macos=$(
  {
    job "Build and test (Linux)" ok
    job "Build and test (Windows)" ok
    job "Format" ok
    job "Native AOT (Linux)" ok
    job "Native AOT (Windows)" ok
    job "CI OK" running
  } | jq -s '{total_count: length, jobs: .}'
)
both "13. no macOS jobs at all" pass fail "$no_macos"
check "13. no macOS jobs at all" schedule fail "$no_macos"

echo "$((total - failures))/$total checks passed"
[ "$failures" -eq 0 ]
