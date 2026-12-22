# The Last 365 Days

A third-person survival story for mobile, built in Unity 6.3 LTS and compiled in the cloud.
Nobody on this side installs Unity: a build service compiles the project and hands back a
player we can open, run and check before anyone else sees it.

The game itself lives in `Assets/` (prologue P01-P12). Everything else here is the machinery
that proves it compiles and runs.

## What is in this repo right now

- `Assets/_Boot/` - a temporary smoke test: a scene generated from code with a marker that
  spins if the frame loop is alive, and a HUD that prints the Unity version and uptime.
  It exists to prove the pipeline end to end and nothing else. **Delete it when the real
  prologue scene lands.**
- `Assets/Editor/BuildScript.cs` - the build entry points. Generates the scene if it is
  missing, sets player settings, builds, writes `build-report.json`, exits non-zero on any
  failure so CI fails loudly instead of reporting green with no player.
- `tools/verify_project.py` - ten-second static checks that run before any Unity minutes are
  spent: manifest, build method, editor-only code in runtime scripts, version pins.
- `tools/check_build.py` - refuses to pass unless Unity reported `Succeeded` with zero errors
  and a real player payload exists.
- `.github/workflows/` - the GitHub route (see below).
- `docs/` - the two build routes, and what to do when activation is refused.

## Two routes to a compiled build

Both compile the same project. Neither needs Unity installed here.

**Route A - Unity Build Automation (no GitHub account at all).** Unity's own build service.
The project lives in Unity Version Control, which is Unity's own source control, so no third
party account is involved. Free tier: 200 Windows + 100 Linux + 100 Mac micro minutes a month,
25 GB storage, 2 concurrent builds, Windows Micro machine is 8 vCPU / 16 GB. Steps, costs and
the exact commands: `docs/unity-build-automation.md`.

**Route B - GitHub Actions + game-ci.** Free and unlimited on a public repo, 2,000 minutes a
month on a private one. Already wired up in `.github/workflows/unity-build.yml`: static verify
-> WebGL build -> hard build check -> publish a playable URL. Licence route and its traps:
`docs/fallback-activation.md`.

**Both routes need one thing we do not currently have: a Unity ID password that works.**
The stored password is rejected by Unity's sign-in (tested 22 Dec, twice). Build Automation
needs it to sign in and connect the repo; game-ci needs it to activate a Personal licence.
One password reset fixes both.

## Pinned versions

| Thing | Pin | Why |
| --- | --- | --- |
| Unity | `6000.3.31f1` (Unity 6.3 LTS) | LTS supported until Dec 2027, which matches a two-year project |
| Editor image (route B) | `unityci/editor:ubuntu-6000.3.31f1-webgl-4.0.0` | Pinned so a new image generation cannot change a build silently |
| Builder action | `game-ci/unity-builder@v6.0.1` | v6 delegates licensing to the game-ci CLI, which has the working Personal path |

## Adding the game code

Drop the prologue into `Assets/`. Two rules, both enforced by `tools/verify_project.py`:

1. Runtime scripts (anything outside an `Editor` folder) must not reference `UnityEditor`.
2. The build entry point in `BuildScript.cs` must build the real scene; point `ScenePath` at it
   and delete the `Assets/_Boot` fallback.

Then run `python3 tools/verify_project.py` before pushing. It catches the cheap mistakes in
seconds instead of twenty minutes into a build.
