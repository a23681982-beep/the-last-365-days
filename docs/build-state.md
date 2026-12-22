# Build state (living note, updated as the setup proceeds)

Last updated: 22 Dec 2026, 02:55 EET.

## Unity account

- Email: a23681982@gmail.com. Password reset completed 22 Dec 02:48 and stored in the vault
  ("Unity login"). Sign-in requires an emailed verification code on a new device; codes were
  accepted at 02:54.
- Unity ID display name in the dashboard: a23681982mx3ihbkv.

## Unity Cloud

- Organization id: 20067694146167
- Project: "The Last 365 Days"
- Project id: ab3fb61b-0eef-46fa-98be-aecc66559d6c
- Dashboard URL: https://cloud.unity.com/organizations/20067694146167/projects/ab3fb61b-0eef-46fa-98be-aecc66559d6c/products

## Where the setup stopped

Project created; nothing connected to it yet. Next steps, in order:

1. Enable the free DevOps plan for the organization (Build Automation lives under Development).
2. Create a Unity Version Control (UVCS) repository in the organization's cloud.
3. Push this project to it with the `cm` CLI (commands in `docs/unity-build-automation.md`).
4. Connect Build Automation to the UVCS repo, target WebGL, machine type Micro.
5. Run the build and read the artifact before claiming anything works.

## Open risk

A new device demanded an emailed code. If Unity's licensing client does the same on a GitHub
runner, unattended game-ci builds are not possible on this Personal account and the options are
a Pro serial or Unity Build Automation only (which needs no editor licence on our side).
Unknown until the first activation attempt.
