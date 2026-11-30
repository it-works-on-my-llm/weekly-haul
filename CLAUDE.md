# CLAUDE.md: weekly-haul

Rules for working in this repository.

## Git identity
- Never run `git config --global` (no exceptions: not for name, email, or anything else).
- Commit identity comes from `includeIf` rules in `~/.gitconfig`; for this repo it resolves to
  `~/.gitconfig-github-vibe` (janus, GitHub noreply email).
- Before the first commit in any session, check it:
  `git config --show-origin user.email`
  It must show `~/.gitconfig-github-vibe` and the `...@users.noreply.github.com` address.
  If it shows anything else, or nothing, stop and ask; do not set an identity yourself.

## GitHub CLI
- Use `gh` only for github.com (this repo, account `it-works-on-my-llm`). Never point it at any
  other host.

## Workflow: GitHub Flow
1. One short-lived branch per change, off up-to-date `main`, named by type plus the issue number:
   `feat/<issue>-short-name`, `fix/<issue>-...`, `docs/<issue>-...`, `chore/<issue>-...`, `ci/<issue>-...`
2. Open a pull request with `gh pr create`.
3. PR titles use Conventional Commits (`feat: ...`, `fix: ...`, `docs: ...`, `chore: ...`, `ci: ...`),
   because the PR title becomes the squash commit message on `main`.
4. The owner reviews and squash-merges. Do not merge PRs yourself.

## Never
- Never push to `main` (it is protected by a ruleset; direct pushes are rejected anyway).
- Never force-push to `main`, delete `main`, or move/delete `v*` tags.
