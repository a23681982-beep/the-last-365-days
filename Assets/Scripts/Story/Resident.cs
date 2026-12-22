using UnityEngine;

namespace TLD
{
    /// The Resident: one person in M4 who is not crowd dressing. He stands by the door of
    /// the house Adam can enter, turns to face him when he comes close, says one line, and
    /// reacts to the answer by stepping back and letting him pass.
    ///
    /// One line, one reaction, placed by hand. This is deliberately not part of the 200.
    public class Resident : MonoBehaviour
    {
        public static Resident Instance;

        Transform player;
        Transform body;
        bool hasSpoken;
        bool reacted;
        float lineTimer;
        float reactTimer;

        const string Line = "You shouldn't be out here after dark. The street goes quiet, and then it doesn't.";
        const string After = "Go on then. Door's open. Lock it behind you.";

        public static void Build()
        {
            GameObject prefab = Resources.Load<GameObject>("People/business-man");
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab) as GameObject;
                go.name = "Resident";
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.name = "Resident";
            }
            // on the pavement outside the home, facing the street
            go.transform.position = new Vector3(-21.4f, 0.20f, 7.0f);
            go.transform.rotation = Quaternion.Euler(0f, 150f, 0f);
            go.transform.localScale = Vector3.one;

            Animation anim = go.GetComponentInChildren<Animation>();
            if (anim != null)
            {
                AnimationClip[] clips = Resources.LoadAll<AnimationClip>("People/business-man");
                for (int i = 0; i < clips.Length; i++)
                {
                    if (clips[i] != null && clips[i].name.ToLowerInvariant().Contains("idle"))
                    {
                        anim.AddClip(clips[i], clips[i].name);
                        anim.wrapMode = WrapMode.Loop;
                        anim.Play(clips[i].name);
                        break;
                    }
                }
            }

            // The exporter kept one material's texture link and dropped the other seven;
            // all eight slots sample the same 256px atlas, so put the atlas back on every
            // slot and the shirt, suit, tie and skin come back with it.
            int repaired = 0;
            Renderer[] rds = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rds.Length; i++) repaired += CharacterSkin.Repair(rds[i], "People/business-man.fbm");
            Debug.Log("[TLD] Resident textures repaired on " + repaired + " slots.");

            Resident r = go.AddComponent<Resident>();
            r.body = go.transform;
            Instance = r;
        }

        void Update()
        {
            if (player == null)
            {
                GameObject adam = GameObject.Find("Adam");
                if (adam != null) player = adam.transform;
            }
            if (player == null) return;

            Vector3 toPlayer = player.position - body.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            // he turns to face Adam as he gets near, and stays turned
            if (dist < 9f)
            {
                Quaternion want = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                body.rotation = Quaternion.Slerp(body.rotation, want, Time.deltaTime * 2.2f);
            }

            if (!hasSpoken && dist < 3.2f)
            {
                hasSpoken = true;
                lineTimer = 6.5f;
            }
            if (hasSpoken && !reacted && lineTimer <= 0f)
            {
                reacted = true;
                reactTimer = 5f;
                // the reaction: he steps back out of the doorway and lets Adam through
                body.position += body.right * 0.9f;
            }

            if (lineTimer > 0f) lineTimer -= Time.deltaTime;
            if (reactTimer > 0f) reactTimer -= Time.deltaTime;
        }

        void OnGUI()
        {
            string text = null;
            if (lineTimer > 0f) text = Line;
            else if (reactTimer > 0f) text = After;
            if (text == null) return;

            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = 18;
            style.wordWrap = true;
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = new Color(0.95f, 0.94f, 0.90f, 1f);

            float w = Screen.width * 0.6f;
            Rect box = new Rect((Screen.width - w) * 0.5f, Screen.height - 130f, w, 70f);
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(box.x + 12f, box.y + 10f, box.width - 24f, box.height - 20f), "RESIDENT:  " + text, style);
        }
    }
}
