# Route A: Unity Build Automation, no GitHub account

Unity's own build service. It compiles the project on Unity's machines and hands back a
player. Nothing is installed here, and no third-party account is needed, because the source
control can be Unity Version Control (UVCS) - Unity's own.

## What it needs

1. **A Unity ID that can sign in.** This is the current blocker; the stored password is
   rejected at `login.unity.com`.
2. **A Unity Cloud organization and project.** Every account gets an organization; the project
   is created in the dashboard at `cloud.unity.com`.
3. **The project in a version control system.** Build Automation supports UVCS, Git, Azure,
   SVN and Perforce. UVCS is the one that needs no other account.
4. **The free DevOps plan enabled.** It is free; exceeding the tier blocks access rather than
   billing, so no card is required.

## What the free tier gives you

Since 1 March 2026:

| Resource | Free allowance |
| --- | --- |
| Build minutes | 200 Windows (Micro), 100 Linux (Micro), 100 Mac (Standard) per month |
| Storage | 25 GB, shared with Version Control |
| Concurrency | 2 builds at once |
| Windows Micro machine | 8 vCPU, 16 GB RAM, 512 GB disk |

A small Unity 6 project should build in roughly 10-20 minutes on that machine including
import, so the 200 Windows minutes cover roughly 8-12 builds a month. WebGL and Windows
standalone builds both draw on the Windows minutes.

## Steps once the password works

**1. Sign in and create the project**

Sign in at `cloud.unity.com` with the Unity ID. In the dashboard, create a project and enable
DevOps (free plan) when prompted.

**2. Create the repository in UVCS**

Development > Version Control > create a repository in the organization's cloud server. Note
the server spec, which looks like `<org>@cloud`.

**3. Push the project from this machine**

The UVCS CLI (`cm`) runs on Linux and never needs a browser if you feed the password through
stdin. It must never go on the command line, where it lands in shell history and process lists:

```bash
printf '%s\n' "$UNITY_PASSWORD" | cm account login \
  --user "$UNITY_EMAIL" --passwordfromstdin --machinereadable

cm configure --server=<org>@cloud --workingmode=UPWorkingMode
cm workspace create the-last-365-days
cd the-last-365-days            # the folder this repo was checked out into
cm add . --recursive
cm checkin -c "Unity project: CI build pipeline and boot scene"
cm push
```

`cm account login` also accepts `--nobrowser`, which prints a sign-in address and waits up to
ten minutes; that is the fallback if the password route is refused.

**4. Point Build Automation at the repo**

In the project's Build settings, Source control tab: select UVCS, authenticate with Unity ID,
pick the repository and branch, Save.

**5. Create a build target**

Target platform WebGL (fastest to verify, runs in a browser) or Windows (what a player
actually runs). Machine type Micro. Set the build method to
`TheLast365Days.EditorTools.BuildScript.BuildWebGL` if the dashboard asks for one; otherwise
leave it empty and Unity builds the scenes listed in the editor settings.

**6. Run it and read the result**

A green build with no player is not a build. Download the artifact and open it before telling
anyone it works.

## What is still unverified

- Whether this account's free plan shows Build Automation at all, and whether it asks for a
  card. The documentation says the free tier is included for every plan and that exceeding it
  blocks rather than bills; that has not been seen in this account's dashboard, because
  signing in is blocked.
- Real build times on the Micro machine for this project.
