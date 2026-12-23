using UnityEngine;

namespace TLD
{
    /// The core loop every attack set piece A01-A19 needs, built from the interaction column
    /// in GDD section 8: hold still, barricade, defend, stealth, watch, traverse, choice,
    /// survive, release/kill. Each set piece is a sequence of these beats with a fail cost.
    ///
    /// The contract this gives the set pieces:
    ///   - an encounter is a list of beats, not a script
    ///   - every beat has one interaction, a duration, a pass condition and a fail cost
    ///   - every encounter is skippable with auto-resolve, and none produces a game over
    ///   - failure costs are paid in HP, supplies, route, or a flag, never in a restart
    public class Encounter : MonoBehaviour
    {
        public enum Mode { HoldStill, Barricade, Defend, Stealth, Watch, Traverse, Choice, Survive, Release }

        public class Beat
        {
            public Mode mode;
            public float seconds;
            public string prompt;
            public float failCostHP;
            public string failFlag;
        }

        public static bool Running = false;
        public static string Prompt = "";
        public static float BeatProgress = 0f;
        public static float BeatTime = 0f;

        Beat[] beats;
        int index;
        float timer;
        float holdGood;
        float skipHold;
        bool failed;
        bool resolved;

        public static Encounter Current;

        /// Auto-resolve: the GDD requires every set piece to be skippable this way. It ends
        /// the encounter with no fail costs, so skipping never loses progress.
        public static void AutoResolve()
        {
            if (Current == null) return;
            Running = false;
            Debug.Log("[TLD] Encounter auto-resolved.");
            Destroy(Current.gameObject);
            Current = null;
        }

        public static Encounter Play(Beat[] sequence)
        {
            GameObject go = new GameObject("Encounter");
            Encounter e = go.AddComponent<Encounter>();
            e.beats = sequence;
            e.index = 0;
            Running = true;
            Current = e;
            return e;
        }

        void Update()
        {
            // Auto-resolve has to be reachable in play, not just a method: hold X to skip.
            if (Running && Input.GetKey(KeyCode.X))
            {
                skipHold += Time.deltaTime;
                if (skipHold > 0.8f) { AutoResolve(); return; }
            }
            else skipHold = 0f;

            if (!Running || resolved || beats == null) return;
            Beat b = beats[index];
            timer += Time.deltaTime;
            BeatProgress = Mathf.Clamp01(timer / Mathf.Max(0.01f, b.seconds));
            Prompt = b.prompt;
            BeatTime = b.seconds - timer;

            bool passed = Check(b, timer);

            if (passed)
            {
                index++;
                timer = 0f;
                holdGood = 0f;
                BeatProgress = 0f;
                if (index >= beats.Length)
                {
                    resolved = true;
                    Running = false;
                    Debug.Log("[TLD] Encounter resolved: " + (failed ? "with costs paid." : "clean."));
                    if (Current == this) Current = null;
                    Destroy(gameObject);
                }
            }
        }

        bool Check(Beat b, float t)
        {
            switch (b.mode)
            {
                case Mode.Watch:
                    return t >= b.seconds;

                case Mode.HoldStill:
                    // the Hollow hears movement: any real movement this beat costs you
                    if (PlayerMoved()) Fail(b);
                    return t >= b.seconds;

                case Mode.Stealth:
                    // movement is allowed, but noise above the threshold fails the beat
                    if (Hiding.Noise > 0.35f) Fail(b);
                    return t >= b.seconds;

                case Mode.Barricade:
                case Mode.Defend:
                    // hold the key down: progress builds only while held
                    if (Input.GetKey(KeyCode.E) || Input.GetMouseButton(0)) holdGood += Time.deltaTime;
                    return holdGood >= b.seconds;

                case Mode.Traverse:
                    return t >= b.seconds;

                case Mode.Choice:
                    if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Alpha2)) return true;
                    return t >= b.seconds;

                case Mode.Survive:
                    if (Hiding.Noise > 0.6f) Fail(b);
                    return t >= b.seconds;

                case Mode.Release:
                    if (Input.GetKeyDown(KeyCode.E)) return true;
                    return t >= b.seconds;
            }
            return t >= b.seconds;
        }

        void Fail(Beat b)
        {
            if (failed) return;
            failed = true;
            if (b.failCostHP > 0f) Damage.Apply(b.failCostHP, "encounter");
            if (!string.IsNullOrEmpty(b.failFlag)) Flags.Set(b.failFlag);
            Debug.Log("[TLD] Beat failed: " + b.mode + ", cost paid, encounter continues.");
            // a failed beat never restarts the encounter: the GDD says no game over
            index++;
            timer = 0f;
            holdGood = 0f;
            if (index >= beats.Length)
            {
                resolved = true;
                Running = false;
                if (Current == this) Current = null;
                Destroy(gameObject);
            }
        }

        bool PlayerMoved()
        {
            GameObject adam = GameObject.Find("Adam");
            if (adam == null) return false;
            return Hiding.Noise > 0.25f;
        }

        void OnGUI()
        {
            if (!Running) return;
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = 17;
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = new Color(0.95f, 0.93f, 0.88f, 1f);

            Rect bar = new Rect(Screen.width * 0.3f, Screen.height - 96f, Screen.width * 0.4f, 8f);
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color(0.85f, 0.55f, 0.35f, 0.95f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * BeatProgress, bar.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(Screen.width * 0.2f, Screen.height - 130f, Screen.width * 0.6f, 30f), Prompt, style);

            GUIStyle hint = new GUIStyle(GUI.skin.label);
            hint.fontSize = 12;
            hint.alignment = TextAnchor.MiddleCenter;
            hint.normal.textColor = new Color(0.75f, 0.74f, 0.70f, 0.85f);
            GUI.Label(new Rect(Screen.width * 0.2f, Screen.height - 108f, Screen.width * 0.6f, 20f), "hold X to skip", hint);
        }
    }

    /// Health, kept deliberately small: M4 needs HP as a fail cost, not a health system.
    public class Damage : MonoBehaviour
    {
        public static float HP = 100f;
        public static float Max = 100f;

        public static void Apply(float amount, string source)
        {
            HP = Mathf.Max(0f, HP - amount);
            Debug.Log("[TLD] Damage " + amount + " from " + source + ", HP now " + HP);
        }

        public static void Reset()
        {
            HP = Max;
        }
    }

    /// Story flags, so a failed beat can leave a mark without stopping the day.
    public static class Flags
    {
        static readonly System.Collections.Generic.Dictionary<string, bool> Values =
            new System.Collections.Generic.Dictionary<string, bool>();

        public static void Set(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            Values[key] = true;
        }

        public static bool Has(string key)
        {
            bool v;
            return Values.TryGetValue(key, out v) && v;
        }
    }
}
