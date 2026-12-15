# Code signing policy

**Status:** Juba is applying to the [SignPath Foundation](https://signpath.org/) open-source program.
Until the application is approved, Windows releases are **not signed**.

Once approved, Windows releases will use: Free code signing provided by
[SignPath.io](https://signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

## What gets signed

- `Juba-Setup-<version>.exe` (installer) and the files built into it: `Juba.exe` and the printer
  helper `JubaPrint.exe`.
- Only files built by GitHub Actions on GitHub-hosted runners, from the source in this public
  repository, by the workflow `.github/workflows/app.yml` when a version is published (`v*` tag).
- Third-party files bundled with the app (Electron, fonts, jsPDF, PDF.js; see
  `THIRD_PARTY_NOTICES.md`) are not presented as Juba's own code.

## Team roles

| Role | Person |
|---|---|
| Author and committer | [Markus · Lyons Store (@econom1st)](https://github.com/econom1st) |
| Reviewer | [Markus · Lyons Store (@econom1st)](https://github.com/econom1st) |
| Approver (every signing request) | [Markus · Lyons Store (@econom1st)](https://github.com/econom1st) |

Every team member uses multi-factor authentication on GitHub and on SignPath. Every signing request is
approved by hand.

## Privacy

Juba keeps photos, customer names and jobs on the user's computer and sends no data anywhere. Its only
network connection is the update check on GitHub, which can be turned off. See
[`PRIVACY.md`](PRIVACY.md).
