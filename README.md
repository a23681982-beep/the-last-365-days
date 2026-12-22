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

## The cutscene data layer (GDD 5)

Cutscenes are data, not code. A scene is a plain text file in `Assets/Resources/Cutscenes/`,
written in the format below, and the same file is checked in CI without Unity.

```
id: P01
tier: T1
title: P01_BreakingNews
trigger: day -4
runtime: 150
skippable: true
handoff: P02
sets: prologue_started, heard_the_rule
journal: Do not shout. Do not run. Turn off your radios.

fade 1.2 black
say ziad: Good evening. Authorities in the Alder Basin confirm tonight what many of you have already seen.
wait 1.0
camera control_room_glass
sound chair_squeak
choice Open the door?
  option Go -> went_outside
  option Stay -> stayed_inside
title THE LAST 365 DAYS
```

Steps: `say <speaker>: <text>`, `wait <s>`, `fade <s> <black|clear>`, `cut`, `camera <rig>`,
`sound <id>`, `flag <name>`, `item <id>`, `journal <text>`, `title <text>`,
`choice <prompt>` with indented `option <label> -> <flag>` lines.

The code behind it:

- `CutsceneDef` - the ScriptableObject matching GDD 5.2 field for field, plus the authored steps.
- `CutsceneParser` - reads the format, reports errors with line numbers, checks the id scheme and
  that the tier matches the id (P is always T1, D and R are T3, and so on).
- `CutscenePlayer` - plays a definition. Skipping is always allowed on a skippable scene and
  never loses state: flags, items and journal lines still apply (GDD 5.1 rule 2). Drawing is
  plain IMGUI so it compiles and runs with no Timeline, no Cinemachine and no font assets; the
  T1 production layer replaces the drawing, not the data or the state rules.
- `CutsceneLibrary` - loads every file in `Resources/Cutscenes` and keys them by id.
- `tools/verify_cutscenes.py` - validates the same grammar outside Unity, in the ten-second job.

One deliberate limit: the player currently draws subtitles and fades, and treats `camera` and
`sound` steps as cues for the real cinematic layer. It is a working spine, not a finished
cutscene renderer.

## Generated stings (D and R)

The 214 discovery and 188 reward stings are not hand-written. `tools/generate_stings.py` reads
the day plan's beats column and emits one T3 scene per sting: a push-in, a caption, a flag, and
for rewards the item named after "Reward:" in the beat. It never overwrites a hand-authored file
(the generated ones carry a marker comment), and its output goes through the same parser and the
same verify step as everything else.

Captions that read like a note to the team rather than prose for a player are listed in
`docs/sting-review.md` with the reason. That is a review queue, not a blocker: fix the caption in
the generated file (delete the marker line to protect it) or fix the beat in the day plan and
regenerate.

## The day plan (GDD Appendix B)

`Assets/Resources/Calendar/day_plan.txt` is all 365 days transcribed from Appendix B, one line
each: `day|date|type|minutes|threat|cutscenes|beats`. `DayPlan.Parse` reads it at runtime and
`DayPlanLibrary` loads it from Resources.

`tools/verify_day_plan.py` checks the file against the totals the GDD itself publishes in
Appendix C: 365 days, 1,620 minutes, C 88 / H 34 / R 149 / S 94, minutes by type 264 / 170 /
596 / 590, every chapter's minutes, day length inside its type's range, and the three rules from
3.6. If an edit to a day breaks the campaign maths, the ten-second job says so.

## Calendar and save (GDD 3)

- `DayTypeTable` - the five day types with their real length, clock scale and beat quota, in
  data so nothing hard-codes "a Calm day is 3 minutes".
- `CampaignCalendar` - the 12 chapters and their day ranges, the seven phase shares, and the
  GDD 3.6 rules as real validation: no two Hardship days in a row, a Calm day within three days
  after every Hardship day, at least 10 percent Calm days in every chapter after the first.
- `SaveState` / `SaveSystem` - one JSON slot per save, plain serialisable data, written to
  `Application.persistentDataPath`.

## Adding the game code

Drop the prologue into `Assets/`. Two rules, both enforced by `tools/verify_project.py`:

1. Runtime scripts (anything outside an `Editor` folder) must not reference `UnityEditor`.
2. The build entry point in `BuildScript.cs` must build the real scene; point `ScenePath` at it
   and delete the `Assets/_Boot` fallback.

Then run `python3 tools/verify_project.py` before pushing. It catches the cheap mistakes in
seconds instead of twenty minutes into a build.

## The playable street (second scene, merged 22 Dec)

`Assets/Scenes/Street.unity` is a playable street: a third-person character on a real road
with a camera behind him, WASD to move, Shift to run, mouse to look, B to switch the street
between intact and destroyed. It is built at runtime by `Assets/Scripts/Street/` from assets
in `Assets/Resources/`, so the scene file itself holds one object and nothing to wire by hand.
`Assets/Editor/BuildScript.cs` builds this scene when it is present and falls back to the
generated smoke scene when it is not.

Namespaces are `TLD.*` and do not touch `TheLast365Days.*`. The two scenes are independent:
one is the cutscene/smoke pipeline, the other is the street.

The street assets were authored on Unity 6000.0 and the project is pinned at 6000.3.31f1.
Nothing in the street code is version specific - it uses the built-in render pipeline, the
legacy Input Manager and legacy animation, and no packages beyond the built-in modules
(`com.unity.modules.animation` was added for the walk clip).

### What is proven, and what is not

Proven: the four runtime scripts (`WorldBootstrap`, `PlayerRig`, `PostFX`, `Backdrop`) compile
against a hand-written Unity API stub with the real C# 9 compiler, zero errors; the scene
references its builder script by GUID and that GUID is in the shipped `.meta`; every
`Resources` path in code matches a file in the repo.

Not proven, because nothing here has run in Unity: that the FBX imports with its walk clip
intact, that the character stands on the ground rather than falling through it, that the two
shaders compile on a real GPU, and that the painted backdrop's horizon meets the 3D road
without showing a seam. The failure modes are made survivable rather than invisible - the
post effect checks `Shader.isSupported` and falls back to a plain passthrough, the sky falls
back to flat ambient, the builder spawns placeholders if a model is missing - but the first
person to see this run is whoever opens the first green build.

### Assets and licences

All CC0, commercial use, no attribution required:

- `Assets/Resources/Models/Street.fbx` - 78 m corridor, 262k triangles, built from Poly Haven
  `modular_urban_apartments_facade` plus `street_lamp_01`, `fire_hydrant`, `metal_trash_can`,
  `covered_car`, `concrete_road_barrier`.
- `Assets/Resources/Sky/dusk.hdr` - Poly Haven `evening_road_01`.
- `Assets/Resources/Textures/` - Poly Haven `asphalt_02`, `concrete_pavement_02`, and the
  facade plaster/trim maps.
- `Assets/Resources/Models/Adam.fbx` - Grab3D "Man in t-shirt", rigged, clips `walk` and `run`.
  He is a stand-in: the real Adam needs his own clothes and idle/turn animations.
- `Assets/Resources/Backdrops/` - the two approved street paintings.

### Atmosphere pass (05:05, 22 Dec)

The look is atmosphere first: a low golden key light, distance fog whose colour is the sky's,
cool shadows and warm highlights, bloom on the emissives, vignette and grain. The fog and grade
live in `Assets/Shaders/PostFX.shader` and read the camera depth texture, so geometry dissolves
into the horizon colour instead of ending at a grey wall. The sky shader adds a warm glow around
the sun's direction so the sky has a light source in it. None of this simplifies the geometry -
the street keeps its 262k triangles; the style is in the light and the colour.

Atmosphere iteration 2 (05:10): the sun is down to 6 degrees and brighter, the sky behind it
is lifted, and the shadows are cooler, so the roofline silhouettes against the sky instead of
being lit flatly. Known open item from the Blender check: the lit-window quads sit 6 cm in
front of the glass rather than behind it, so in a still frame they read as panels stuck on the
wall. That is a street-FBX rebuild, not a shader change, and it waits until the first build
proves the pipeline.
