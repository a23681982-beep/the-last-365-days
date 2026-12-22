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
