# If the game-ci personal licensing path fails

Symptom: the build job dies during activation, before the project is imported, with
`0 entitlement groups and 0 free entitlements` or `com.unity.editor.headless was not found`.
That means the credentials reached Unity but no Personal seat was assigned to the machine.

Step 1 - check the cheap things first:

- `UNITY_EMAIL` is the account email, not a username.
- `UNITY_PASSWORD` contains only letters and digits and does not start with `@`.
- The account can sign in at `unity.com` in a browser.
- `UNITY_LICENSE` is **not** set. If it is, the CLI takes the file route and fails on
  Unity 6 with `Code 400 TimeStamp validation failed`.

Step 2 - run the licensing client directly in the same image, as a workflow step placed
before the build action, with `skipActivation: true` on the build action:

```yaml
      - name: Activate Unity Personal
        run: |
          docker run --rm \
            -e UNITY_EMAIL -e UNITY_PASSWORD \
            ${{ env.UNITY_IMAGE }} \
            bash -lc '/opt/unity/Editor/Data/Resources/Licensing/Client/Unity.Licensing.Client \
              --activate-all --include-personal \
              --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD"'
        env:
          UNITY_EMAIL: ${{ secrets.UNITY_EMAIL }}
          UNITY_PASSWORD: ${{ secrets.UNITY_PASSWORD }}
```

The client can report success without assigning a seat, so check the output for the
entitlement line rather than trusting the exit code. A container is a fresh machine every
run, so this has to happen on every run, not once.

Step 3 - if Personal activation is refused outright for headless use on this account, the
remaining options are:

- **Unity Build Automation** (Unity's own cloud): free tier since 1 March 2026 is
  200 Windows (Micro), 100 Linux (Micro) and 100 Mac minutes per month, 25 GB storage,
  2 concurrent builds. Unity handles the editor and the licence, so nothing to activate.
  Slower machines, and the project has to be connected in the Unity Dashboard.
- **A Unity Pro seat** (210 USD/month): serial-key activation, no seat gymnastics. Only
  worth it if the free routes are exhausted.
