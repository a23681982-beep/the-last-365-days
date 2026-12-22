# Runbook

## The one blocker

The Unity ID password we hold is rejected at `login.unity.com` (tested 22 Dec 2026, twice,
with the identifier `a23681982@gmail.com` accepted). Nothing else can proceed until that is
fixed, because every route needs a signed-in Unity ID.

Fix: a password reset. The reset email goes to his Gmail, so it needs one forwarded message
from him. Once the link is in hand, set the new password straight into the vault with letters
and digits only, so a command-line licence activation cannot choke on a character.

## Then pick a route

- **No GitHub account:** `docs/unity-build-automation.md` (UVCS + Build Automation, free tier).
- **GitHub available:** `.github/workflows/unity-build.yml` is ready; licence details in
  `docs/fallback-activation.md`.

## Before any push

```bash
python3 tools/verify_project.py
```

Ten seconds, no Unity. It catches a broken manifest, a build method that does not exist,
editor-only code in runtime scripts, and version pins that disagree with the workflow.

## Reading a build result

`tools/check_build.py` is what decides whether a run is real. It passes only when
`build-report.json` says `Succeeded` with zero errors, `BUILD_OK.txt` exists, `index.html`
exists and `Build/` holds a wasm or data payload.

## Expected timings

| Route | First build | Warm |
| --- | --- | --- |
| GitHub WebGL (route B) | 15-20 min | 5-10 min |
| Build Automation WebGL (route A) | 10-20 min | 5-10 min |

Both are inside the free allowance.
