# Contributing to Weekly Haul

Thanks for your interest! Weekly Haul is a small, early-stage fan project with one maintainer, so this guide keeps things simple.

## Where things stand

- **Ideas, questions and feedback** are welcome now in [Discussions](https://github.com/it-works-on-my-llm/weekly-haul/discussions).
- **Bug reports** are welcome as issues.
- **Code contributions** will open once the project has a license (MIT or Apache-2.0, still being decided). Until then it isn't clear what contributed code could be used for, so please hold off on pull requests with code.

## Ground rules

- **Be kind.** Everyone taking part is expected to follow the [Code of Conduct](CODE_OF_CONDUCT.md).
- **No comic data in the repo.** Never commit GCD or Marvel Database data, database files, cover images, publisher logos or trade dress. The app only ships software; users bring their own data. Tests that need data build a small sample at runtime in a temp folder.
- **No telemetry.** No analytics, crash reporting or other outbound calls, in the app or in the build.
- **Unofficial project.** "DC" and "Marvel" appear only to describe what the data covers, never in names, icons or branding.

## Reporting a problem

- **A bug:** open an issue with what you did, what you expected and what happened, plus your OS and app version.
- **A wrong date, or a book with the wrong label:** open a "data-import problem" issue with the book, your GCD dump date and what looks wrong. Labels come from a rules file, so these are usually easy to fix.
- **A security problem:** please don't open a public issue. Use [private vulnerability reporting](https://github.com/it-works-on-my-llm/weekly-haul/security/advisories/new) instead.

## Building from source

You need the exact .NET SDK version pinned in `global.json` (currently **10.0.115**). The build refuses other versions on purpose, because the NuGet lock files record SDK-specific packages. If your package manager doesn't have that version yet, install it alongside your system SDK with Microsoft's [install script](https://learn.microsoft.com/dotnet/core/tools/dotnet-install-script) and put it first on your `PATH`.

For Native AOT builds you also need:

- **Linux:** `clang` and the zlib development files
- **macOS:** Xcode command line tools
- **Windows:** Visual Studio Build Tools with the "Desktop development with C++" workload

We recommend switching off .NET and Avalonia build telemetry in your shell:

```sh
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export AVALONIA_TELEMETRY_OPTOUT=1
```

Then:

```sh
dotnet build PullList.slnx          # build (warnings are errors)
dotnet test PullList.slnx           # run the tests
dotnet format PullList.slnx         # fix formatting
dotnet run --project src/PullList.App
```

## How changes are made (once code contributions open)

1. **Start with an issue** for any new feature or change in behavior, and wait for a thumbs-up before writing code. Small bug fixes and typos can go straight to a pull request.
2. **Fork the repo** and create a branch named like `fix/57-sqlite-lock` or `feat/42-weekly-diff-view` (type, issue number, short description).
3. **Keep it small:** one concern per pull request, ideally under about 400 changed lines. Bigger work is split into a series of PRs.
4. **Add tests** for new behavior. Don't delete, skip or weaken existing tests without explaining why in the PR.
5. **Title the PR as a [Conventional Commit](https://www.conventionalcommits.org)**, for example `fix(import): keep variants with no price`. The title becomes the commit message on `main`, and a check enforces it:
   - **Type:** `feat`, `fix`, `docs`, `chore`, `ci`, `refactor`, `test`, `perf`, `build` or `revert`
   - **Scope (optional):** `core`, `data`, `import`, `covers`, `app`, `publishers`, `ci`, `deps`, `docs` or `repo`
   - Lowercase after the colon, no period at the end, 72 characters at most. Add `!` after the type or scope for a breaking change.
6. **Describe the change:** what and why, `Closes #N`, every change in behavior, and how you tested it.
7. **Packages:** adding a NuGet package needs a reason in the PR (name, exact ID, why). If you change packages, run `dotnet restore` and commit the updated `packages.lock.json` files; don't edit them by hand. If the package ships with the app, add it to [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
8. **CI must pass.** The required check is **CI OK**, which sums up the build, tests, formatting and Native AOT checks on Windows, macOS and Linux. CI on pull requests from forks starts after a maintainer approves it.

The maintainer reviews every pull request and squash-merges it.

## Using AI tools

AI-assisted contributions are welcome for accepted issues, on two conditions:

- **Say so** in the pull request description.
- **You must be able to explain every line.** If you can't explain what a change does and why, it isn't ready for review.

## Learning more

- The [wiki](https://github.com/it-works-on-my-llm/weekly-haul/wiki) explains where the data comes from, how release dates are worked out and how shelf profiles work.
- The [README](README.md) covers what the app does.
- [SUPPORT.md](SUPPORT.md) lists where to get help.
