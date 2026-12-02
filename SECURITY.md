# Security policy

## Reporting a problem

Please don't report security problems in public issues or discussions. Use the private reporting form instead: **[Report a vulnerability](https://github.com/it-works-on-my-llm/weekly-haul/security/advisories/new)**.

Tell me what's affected, how to reproduce it and what an attacker could do with it. Weekly Haul is a one-person spare-time project, so I aim to reply within a week and will keep you posted until it's fixed.

## Supported versions

There are no releases yet. Once there are, security fixes go into the latest release, and the app updates itself.

## What counts

These are in scope:

- The app, its installer or its updater running code it shouldn't, or installing something other than an official release
- A crafted data file (a GCD dump, a Marvel Database dump, a reading list or a shelf profile) doing more harm than a failed import: running code, reading or writing files outside the app's folders, or crashing the app in a way you can trigger on purpose
- Your Comic Vine key or Metron token being logged, saved in plain text or sent anywhere except its own service
- The build or CI being able to leak secrets or publish a tampered release

These aren't security problems:

- Wrong release dates or labels: please open a "data-import problem" issue instead
- Problems in the Grand Comics Database, the Marvel Database, Comic Vine or Metron themselves: please report those to them
- Attacks that need someone to already control your computer

## After you report

I'll confirm the problem, fix it and publish a GitHub security advisory with the release that contains the fix. You'll be credited in the advisory, unless you'd rather not be.
