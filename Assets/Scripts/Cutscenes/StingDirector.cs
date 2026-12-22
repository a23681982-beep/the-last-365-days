using UnityEngine;
using TheLast365Days.Cutscenes;

namespace TLD
{
    /// The D and R stings from GDD section 10, played in the world instead of being left as
    /// data. A discovery sting pushes the camera slowly onto the proof object and stamps the
    /// journal; a reward sting holds the item in a turntable with a warm glint and one line
    /// of effect. Both are T3: no dialogue, skippable, and the state they set survives a skip,
    /// which is the same rule CutscenePlayer follows for the big scenes.
    public class StingDirector : MonoBehaviour
    {
        public static StingDirector Instance;

        public static bool Playing { get { return Instance != null && Instance.playing; } }
        public static string LastPlayed { get { return Instance == null ? "" : Instance.lastPlayed; } }

        const float DiscoverySeconds = 5.0f;   // GDD D stings: 4-10 s
        const float RewardSeconds = 3.8f;      // GDD R stings: 3-6 s

        bool playing;
        bool skipped;
        bool discovery;
        float duration = DiscoverySeconds;
        float elapsed;
        string lastPlayed = "";

        string caption = "";
        string journalLine = "";
        string itemName = "";
        string effectLine = "";
        CutsceneDef def;

        Transform cam;
        PlayerRig rig;
        Transform proof;
        Vector3 camFrom;
        Quaternion rotFrom;
        Vector3 camTo;
        Quaternion rotTo;
        float orbitFrom;
        float orbitTo;

        public static void Build()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("StingDirector");
            Instance = go.AddComponent<StingDirector>();
        }

        /// A discovery sting. The camera pushes onto proofObject; the caption and the journal
        /// line come from the authored scene when it has them.
        public static bool PlayDiscovery(string sceneId, Transform proofObject, string fallbackCaption)
        {
            if (Instance == null || Instance.playing) return false;
            return Instance.Begin(sceneId, proofObject, true, fallbackCaption, "");
        }

        /// A reward sting: the item turns in front of the camera with one line about what it does.
        public static bool PlayReward(string sceneId, Transform item, string fallbackName, string effect)
        {
            if (Instance == null || Instance.playing) return false;
            return Instance.Begin(sceneId, item, false, fallbackName, effect);
        }

        bool Begin(string sceneId, Transform target, bool isDiscovery, string captionFallback, string effect)
        {
            def = CutsceneLibrary.Get(sceneId);
            discovery = isDiscovery;
            proof = target;
            skipped = false;
            elapsed = 0f;
            lastPlayed = sceneId;

            caption = captionFallback;
            journalLine = "";
            itemName = isDiscovery ? "" : captionFallback;
            effectLine = effect;
            if (def != null)
            {
                duration = def.runtimeSeconds > 0.5f ? def.runtimeSeconds : (isDiscovery ? DiscoverySeconds : RewardSeconds);
                if (!string.IsNullOrEmpty(def.journalLine)) journalLine = def.journalLine;
                // the first title step is the caption the player reads
                for (int i = 0; i < def.steps.Count; i++)
                {
                    if (def.steps[i].kind != CutsceneStepKind.Title) continue;
                    if (string.IsNullOrEmpty(def.steps[i].text)) continue;
                    caption = def.steps[i].text;
                    if (!isDiscovery) itemName = caption;
                    break;
                }
            }
            else
            {
                duration = isDiscovery ? DiscoverySeconds : RewardSeconds;
            }

            duration = Mathf.Clamp(duration, isDiscovery ? 4f : 3f, isDiscovery ? 10f : 6f);

            cam = Camera.main != null ? Camera.main.transform : null;
            rig = FindPlayerRig();
            if (rig != null) rig.enabled = false;
            if (cam != null)
            {
                camFrom = cam.position;
                rotFrom = cam.rotation;
                if (proof != null)
                {
                    Vector3 forward = proof.forward;
                    if (forward.sqrMagnitude < 0.01f) forward = Vector3.back;
                    Vector3 eye = proof.position + forward * (isDiscovery ? 0.62f : 0.40f) + Vector3.up * 0.02f;
                    camTo = eye;
                    rotTo = Quaternion.LookRotation((proof.position - eye).normalized, Vector3.up);
                }
                else
                {
                    camTo = camFrom;
                    rotTo = rotFrom;
                }
            }
            orbitFrom = 0f;
            orbitTo = isDiscovery ? 0f : 14f;

            playing = true;
            return true;
        }

        static PlayerRig FindPlayerRig()
        {
            GameObject adam = GameObject.Find("Adam");
            if (adam != null)
            {
                PlayerRig rig = adam.GetComponent<PlayerRig>();
                if (rig != null) return rig;
            }
            return Object.FindObjectOfType<PlayerRig>();
        }

        void Update()
        {
            if (!playing) return;
            elapsed += Time.deltaTime;

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape) ||
                Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Return))
            {
                skipped = true;
            }

            if (skipped || elapsed >= duration)
            {
                End();
                return;
            }

            DriveCamera(Mathf.Clamp01(elapsed / duration));
        }

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        void DriveCamera(float t)
        {
            if (cam == null) return;
            float weight;
            if (discovery)
            {
                weight = Smooth(t / 0.42f) * (1f - Smooth((t - 0.70f) / 0.30f));
            }
            else
            {
                weight = Smooth(t / 0.12f) * (1f - Smooth((t - 0.86f) / 0.14f));
            }

            Vector3 wantPos = camTo;
            Quaternion wantRot = rotTo;
            if (!discovery && proof != null)
            {
                // the turntable: a slow arc in front of the item, not a still
                float angle = Mathf.Lerp(orbitFrom, orbitTo, Smooth(t));
                Vector3 offset = rotTo * Vector3.back * 0.40f;
                offset = Quaternion.Euler(0f, angle, 0f) * offset;
                wantPos = proof.position + offset + Vector3.up * 0.02f;
                wantRot = Quaternion.LookRotation((proof.position - wantPos).normalized, Vector3.up);
            }

            cam.position = Vector3.Lerp(camFrom, wantPos, weight);
            cam.rotation = Quaternion.Slerp(rotFrom, wantRot, weight);
        }

        void End()
        {
            playing = false;
            if (cam != null)
            {
                cam.position = camFrom;
                cam.rotation = rotFrom;
            }
            if (rig != null) rig.enabled = true;

            // State is applied even on a skip, which is GDD 5.1 rule 2.
            if (def != null)
            {
                for (int i = 0; i < def.setsFlags.Length; i++) GameFlags.Set(def.setsFlags[i]);
                for (int i = 0; i < def.awardsItems.Length; i++) Inventory.Add(def.awardsItems[i]);
                if (!string.IsNullOrEmpty(def.journalLine)) Journal.Add(def.journalLine);
            }
            if (!string.IsNullOrEmpty(journalLine) && (def == null || string.IsNullOrEmpty(def.journalLine)))
            {
                Journal.Add(journalLine);
            }

            Debug.Log("[TLD] sting " + lastPlayed + (skipped ? " skipped" : " played") +
                      " (" + duration.ToString("F1") + "s, " +
                      (discovery ? "discovery" : "reward") + ")");
        }

        // ------------------------------------------------------------------ drawing

        GUIStyle captionStyle;
        GUIStyle stampStyle;
        GUIStyle itemStyle;
        GUIStyle effectStyle;
        GUIStyle hintStyle;
        Texture2D white;

        void EnsureStyles()
        {
            if (captionStyle != null) return;
            if (white == null)
            {
                white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                white.SetPixel(0, 0, Color.white);
                white.Apply();
            }

            int baseSize = Mathf.Max(11, Mathf.RoundToInt(Screen.height * 0.026f));
            captionStyle = new GUIStyle(GUI.skin.label);
            captionStyle.wordWrap = true;
            captionStyle.fontSize = baseSize;
            captionStyle.normal.textColor = new Color(0.95f, 0.93f, 0.88f, 1f);
            captionStyle.alignment = TextAnchor.UpperLeft;

            stampStyle = new GUIStyle(GUI.skin.label);
            stampStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(baseSize * 0.62f));
            stampStyle.normal.textColor = new Color(0.86f, 0.78f, 0.62f, 1f);
            stampStyle.alignment = TextAnchor.UpperLeft;

            itemStyle = new GUIStyle(GUI.skin.label);
            itemStyle.fontSize = Mathf.RoundToInt(baseSize * 1.35f);
            itemStyle.normal.textColor = new Color(0.98f, 0.95f, 0.88f, 1f);
            itemStyle.alignment = TextAnchor.MiddleCenter;

            effectStyle = new GUIStyle(GUI.skin.label);
            effectStyle.fontSize = Mathf.RoundToInt(baseSize * 0.82f);
            effectStyle.normal.textColor = new Color(0.90f, 0.86f, 0.76f, 1f);
            effectStyle.alignment = TextAnchor.MiddleCenter;

            hintStyle = new GUIStyle(GUI.skin.label);
            hintStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(baseSize * 0.55f));
            hintStyle.normal.textColor = new Color(0.9f, 0.9f, 0.9f, 0.55f);
            hintStyle.alignment = TextAnchor.LowerRight;
        }

        void OnGUI()
        {
            if (!playing) return;
            EnsureStyles();

            float t = Mathf.Clamp01(elapsed / duration);
            float bars = Smooth(t / 0.10f) * (1f - Smooth((t - 0.90f) / 0.10f));
            float barH = Screen.height * 0.055f * bars;
            DrawRect(new Rect(0f, 0f, Screen.width, barH), new Color(0f, 0f, 0f, 0.92f));
            DrawRect(new Rect(0f, Screen.height - barH, Screen.width, barH), new Color(0f, 0f, 0f, 0.92f));

            if (discovery)
            {
                float a = Smooth((t - 0.10f) / 0.18f) * (1f - Smooth((t - 0.82f) / 0.14f));
                float x = Screen.width * 0.06f;
                float w = Screen.width * 0.46f;
                float y = Screen.height * 0.68f;

                DrawRect(new Rect(x, y - 14f, w * 0.28f, 1.5f), new Color(0.85f, 0.72f, 0.48f, 0.85f * a));
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, a);
                GUI.Label(new Rect(x, y - 32f, w, 22f), "J O U R N A L", stampStyle);
                if (!string.IsNullOrEmpty(caption))
                {
                    DrawShadowed(new Rect(x, y, w, Screen.height * 0.22f), caption, captionStyle, a);
                }
                GUI.color = old;
            }
            else
            {
                float a = Smooth((t - 0.06f) / 0.14f) * (1f - Smooth((t - 0.86f) / 0.12f));
                // the glint: a warm pool behind the item that swells once as it is named
                float glint = Mathf.Sin(Mathf.Clamp01(t / 0.55f) * Mathf.PI) * 0.16f;
                float gw = Screen.width * 0.42f;
                float gh = Screen.height * 0.30f;
                DrawRect(new Rect((Screen.width - gw) * 0.5f, (Screen.height - gh) * 0.5f, gw, gh),
                         new Color(1f, 0.82f, 0.52f, glint * a));

                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, a);
                float nameY = Screen.height * 0.52f;
                DrawShadowed(new Rect(0f, nameY, Screen.width, 40f), itemName, itemStyle, a);
                if (!string.IsNullOrEmpty(effectLine))
                {
                    DrawShadowed(new Rect(Screen.width * 0.2f, nameY + Screen.height * 0.05f, Screen.width * 0.6f, 40f),
                                 effectLine, effectStyle, a);
                }
                GUI.color = old;
            }

            if (elapsed < 2.2f)
            {
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((2.2f - elapsed) / 0.6f));
                GUI.Label(new Rect(0f, Screen.height - Screen.height * 0.10f, Screen.width - Screen.width * 0.04f, 20f),
                          "SPACE to skip", hintStyle);
                GUI.color = old;
            }
        }

        void DrawShadowed(Rect rect, string text, GUIStyle style, float alpha)
        {
            Color old = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.85f * alpha);
            Rect shadow = new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height);
            GUI.Label(shadow, text, style);
            style.normal.textColor = new Color(old.r, old.g, old.b, alpha);
            GUI.Label(rect, text, style);
            style.normal.textColor = old;
        }

        void DrawRect(Rect rect, Color colour)
        {
            Color old = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(rect, white);
            GUI.color = old;
        }
    }
}
