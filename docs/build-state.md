# Build state (living note)

Last updated: 22 Dec 2026, 03:09 EET.

## Unity account

- Email: a23681982@gmail.com. Password reset 22 Dec 02:48, stored in the vault ("Unity login").
- Sign-in needs an emailed code on a new device; two codes were used successfully.
- Dashboard display name: a23681982mx3ihbkv.

## Unity Cloud

- Organization id: 20067694146167
- Project: "The Last 365 Days", id ab3fb61b-0eef-46fa-98be-aecc66559d6c
- Unity Version Control: server location North Europe (Sweden), permanent for the org.
  Repository `the-last-365-days`. Changeset 1 pushed 03:07 (462 files).
- Build Automation: source control set to Unity Version Control, "Default" server URL, saved.
  The form exposes an SSH key for Build Automation to reach the repo; no repository selector
  was visible on that page.

## Where it stopped

Build Automation is connected to UVCS but no build target exists yet, so no build has run.

## Next steps

1. Build Automation > Configurations > New: pick target platform WebGL, machine type Micro,
   branch `/main`, and the Unity version from the project (6000.3.31f1). Check whether the
   target asks for the repository or uses the org default.
2. If the repo needs the SSH key that the source control page shows, add it to the UVCS
   repository permissions before building.
3. Run the build, then download the artifact and confirm it contains index.html plus a
   wasm/data payload. Do not report a build as working until the artifact has been opened.

## Local tooling (our side)

- UVCS CLI installed at `/workspace/uvcs/root/opt/plasticscm5/client/cm` (extracted deb).
- Auth: OAuth device flow; token stored in `~/.plastic4/tokens.conf` for
  `20067694146167@cloud` as a23681982@gmail.com. `cm configure --workingmode=SSOWorkingMode
  --server=20067694146167@cloud --username=<email> --token=<token>` re-applies it if it lapses.
- Workspace at `/workspace/uvcs-ws/The Last 365 Days/the-last-365-days@20067694146167@unity`.

## Build 1 result (2026-12-22 03:18 EET)

Build #1 on Default WebGL failed. Not a licence, credential, machine or compile problem: the C# compiled clean. The log says

    ERROR: There were no scenes configured to build! Please add a scene to the build using the Build Settings window of the Unity Editor.

The repo had no `.unity` scene and no `ProjectSettings/EditorBuildSettings.asset`, and Build Automation ran without a build method, so it fell back to a default build with an empty scene list and produced no WebGL output.

Fix committed locally (not yet pushed to UVCS):

- `Assets/Editor/BuildScript.cs` gains `PerformBuild()`, the static entry point Build Automation auto-detects, choosing the target from `-buildTarget` and defaulting to WebGL.
- The build aborts with a clear error if no scene exists, instead of producing an empty player.
- `EnsureScene()` already generates `Assets/Scenes/Main.unity` from `BootScene.Build()` and registers it in `EditorBuildSettings` when the editor script runs.

Blocker: the UVCS command-line client lost its saved login and its device-code flow needs a browser approval while the CLI waits, which this runtime cannot hold open across calls. The push needs a fresh UVCS token (or a re-run of `cm configure` with one).

## Next milestone after a green build: rendering

Requested by Ahmed at 03:29: lighting, shaders, effects, colours and shadows so the sets look realistic. Plan, in order:

1. Move the project to URP. WebGL cannot run HDRP.
2. Per-set lighting rig: key light with real shadow casting, fill light, and a warm practical where the set has a lamp.
3. Post-processing on the camera: bloom, a light colour grade, and ambient occlusion if the WebGL budget allows.
4. Environment FBX assets will arrive with no meaningful material values. They need setting by hand or by a script that reads a material list.

None of this starts until the WebGL build is green and its artifact opens in a browser.

## First rendered frame (2026-12-22 05:20 EET)

A Linux standalone was built from this tree, run headless under Xvfb, and screenshotted. It renders, with no exceptions, but the composition is wrong:

- Sky: correct. The HDRI skybox loads and the log confirms "[TLD] Sky: HDRI skybox active."
- Character: renders as a blown-out white silhouette with a bloom halo. Its material assignment is not landing on the rigged FBX.
- Backdrop: one backdrop quad fills most of the frame at x=41. It is only visible because the street itself is not rendering, so it is not necessarily misplaced.
- Ground and street: not visible at all.

Fixed on the way, both of which caused the earlier black frame:

1. `Assets/Shaders` was not in `Resources`, so `Shader.Find("TLD/SkyDusk")` and `Shader.Find("Hidden/TLD/PostFX")` returned null in the player. Both shaders are now also under `Assets/Resources/Shaders`.
2. `Backdrop.Make` built a material from `Shader.Find("Unlit/Texture")`, which is stripped from players, and the null shader threw in `WorldBootstrap.Awake`, aborting the whole world build. It now falls back through `Sprites/Default` and `Standard`, and logs a warning instead of throwing.

Next: find why the street instance and the character material do not survive into the player. Start with `WorldBootstrap`'s `Resources.Load<GameObject>("Models/Street")` path and the material assignment in `PlayerRig`.

## CI: what the runner actually says (2026-12-22)

The Actions tab had been failing on every push; nobody had read it. Twenty-six runs,
all red. Run 27 is the informative one, because it got past the static checks and
reached licensing. In order, the runner reported:

1. `The license file's machine binding doesn't match this machine - falling back to
   activating with the Unity account (UNITY_EMAIL/UNITY_PASSWORD) instead.`
2. `Unity rejected the account credentials, or wants a second factor.`

So the licence file activates, but a Unity Personal `.ulf` is bound to the machine it
was activated on, and a GitHub runner is a different machine every time. The account
route is then refused by Unity itself.

What that means:

- The `.ulf` route cannot work from a hosted runner. It is not a configuration
  mistake to be fixed; the binding is the product.
- The account route is refused, and the message covers two causes that look the same
  from outside: a wrong password, or two-factor on the account. Until that is
  separated, retrying it is a waste of a run.
- Unity's own build service (Unity DevOps / Build Automation) is the route designed
  for a runner with no Unity installed. It is a paid tier, and the user has not
  approved it. Do not touch that cart without a yes.

`tools/verify_project.py` previously failed any workflow that mentioned
`UNITY_LICENSE`, on the belief that the file route was broken on Unity 6. The runner
disproves that: the file activates and is then rejected for its binding. The rule now
requires a licence source instead of forbidding one.
