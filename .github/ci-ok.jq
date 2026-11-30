# Rules for the "CI OK" gate job in .github/workflows/ci.yml.
#
# Why: GitHub-hosted macOS arm64 runners sometimes never pick a job up, and
# GitHub cancels it after about 15 minutes. On pull requests that alone
# shouldn't block a merge. A macOS job that actually ran and then failed or
# timed out always blocks. On pushes to main, nightly (schedule) and manual
# runs, macOS must pass, so macOS problems still surface within a day.
#
# Input:    JSON from GET /repos/{repo}/actions/runs/{id}/attempts/{n}/jobs
# Argument: $event, the event name (GITHUB_EVENT_NAME)
# Output:   true if the run may pass, false otherwise (use with jq -e)
#
# A job counts as "never assigned a runner" when it was cancelled with no
# runner (runner_id 0 or missing) and ran no steps.

[.jobs[] | select(.name != "CI OK")] as $jobs
| ($jobs | length) > 0
  and ($jobs | all(
    .conclusion == "success"
    or ( $event == "pull_request"
         and (.name | endswith("(macOS)"))
         and .conclusion == "cancelled"
         and ((.runner_id // 0) == 0)
         and (((.steps // []) | length) == 0) )))
