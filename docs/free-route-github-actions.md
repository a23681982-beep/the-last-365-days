# The free route: GitHub Actions with game-ci

Written 2026-12-22, while Unity Build Automation demands a paid DevOps subscription. Nothing here is created yet: a GitHub account in Ahmed's name needs his word first.

## What the evidence says about activation

From game.ci's own documentation, fetched 2026-12-22:

- `game.ci/docs/github/activation`, Personal license: "Activate the license locally: Use Unity Hub to create a `.ulf` license file linked to your Unity account", then store `UNITY_LICENSE`, `UNITY_EMAIL` and `UNITY_PASSWORD` as repository secrets. The page gives the `.ulf` paths per OS and tells you to click Add in Unity Hub > Preferences > Licenses to generate it.
- `game.ci/docs/github/builder`, Personal license: "Personal licenses require a one-time manual activation step. Make sure you acquire and activate your license file, and add it as a secret." Professional licenses need only email, password and serial.
- The builder page also warns that a `UNITY_PASSWORD` containing special characters has caused failures, and recommends a mixed-case alphanumeric password.

So the documented free route needs a `.ulf` file, and creating one needs Unity Hub on some machine. That is the honest answer to "can it run unattended": as documented, no.

## The open question that decides it

game-ci v6 tooling (unity-builder v6.0.1, game-ci/cli) is reported to activate with email and password alone, running Unity's licensing client with `--activate-all --include-personal` on the runner, without a `.ulf` and without `UNITY_LICENSE`. If that works with a Unity 6 account, the free route needs no Unity Hub at all.

What is unproven, and must be tested before promising it:
1. Whether Unity 6.3 accepts unattended Personal activation from a datacentre IP.
2. Whether the account's two-factor authentication forces an emailed code into the middle of every run. Ahmed's Unity account has used emailed codes all night, so this is likely unless 2FA is turned off for CI.
3. Whether the licensing client's session survives between runs or re-activates each time.

## What it would need from Ahmed, by route

- Documented route (`.ulf`): Unity Hub installed once on a machine we control, sign in, activate a Personal license, copy the file. After that, unattended forever. It is one-time but it does mean Unity Hub somewhere.
- Unattended route (email + password): his Unity email and password (already in the vault), plus a two-factor code per run if 2FA stays on. No installation.

## The pipeline, ready to drop in

`.github/workflows/unity-build.yml` already exists in the repo and targets game-ci with `UNITY_LICENSE`, `UNITY_EMAIL` and `UNITY_PASSWORD`. It needs:
- `projectPath` left empty (project is at the repo root).
- `unityVersion: auto` so it reads `ProjectSettings/ProjectVersion.txt` (6000.3.31f1).
- `targetPlatform: WebGL`, `buildMethod` left to auto-detect, which now finds `BuildScript.PerformBuild`.
- Public repository: standard GitHub-hosted runners are free, so no minutes are billed.

## Decision needed

Ahmed chooses: pay for Unity DevOps, or authorise a public GitHub repository in his name and accept one of the two activation routes above.
