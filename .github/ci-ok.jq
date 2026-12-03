# Rules for the "CI OK" gate job in .github/workflows/ci.yml.
#
# Why: GitHub-hosted macOS runners sometimes never pick a job up, and GitHub
# cancels it after about 15 minutes. Apple Silicon runners are often
# unavailable, so every macOS job also runs on Intel as a fallback.
#
# The rules:
# - Every job that isn't macOS must succeed.
# - A macOS job ("(macOS)" or "(macOS Intel)") that actually ran and then
#   failed, timed out or was cancelled always blocks.
# - A macOS job that never got a runner is tolerated.
# - On pull requests that is all. On pushes to main, nightly (schedule) and
#   manual runs, each job type (the name before " (", such as
#   "Build and test" or "Native AOT") also needs at least one macOS job
#   that succeeded, Apple Silicon or Intel, so macOS problems still surface
#   within a day.
# - Outside pull requests, a run with no macOS jobs at all fails.
# - A run with no jobs fails.
#
# Input:    JSON from GET /repos/{repo}/actions/runs/{id}/attempts/{n}/jobs
# Argument: $event, the event name (GITHUB_EVENT_NAME)
# Output:   true if the run may pass, false otherwise (use with jq -e)
#
# A job counts as "never assigned a runner" when it was cancelled with no
# runner (runner_id 0 or missing) and ran no steps.

def is_macos: .name | (endswith("(macOS)") or endswith("(macOS Intel)"));
def never_assigned:
  .conclusion == "cancelled"
  and ((.runner_id // 0) == 0)
  and (((.steps // []) | length) == 0);
def job_type: .name | split(" (")[0];

[.jobs[] | select(.name != "CI OK")] as $jobs
| [$jobs[] | select(is_macos)] as $macos
| ($jobs | length) > 0
  and ([$jobs[] | select(is_macos | not)] | all(.conclusion == "success"))
  and ($macos | all(.conclusion == "success" or never_assigned))
  and ( $event == "pull_request"
        or ( ($macos | length) > 0
             and ($macos | group_by(job_type) | all(any(.conclusion == "success"))) ) )
