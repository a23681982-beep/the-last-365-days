using System.Collections.Generic;
using UnityEngine;

namespace TLD
{
    /// Hiding, built on the GDD's rule that the Hollow are blind and hunt by sound.
    ///
    /// So hiding is not a magic volume that makes you invisible: cover blocks the one sense
    /// that matters by muffling what you do inside it. Standing in cover is quiet. Moving in
    /// cover is quieter than moving in the open but not silent. Moving in the open is loud.
    /// Crouching is what makes you actually hidden, and it has to be held.
    ///
    /// The player is told what state he is in: a corner marker that fills while crouched in
    /// cover, the camera drops, and the edges of the screen close in.
    public class Hiding : MonoBehaviour
    {
        public static bool InCover = false;
        public static bool Crouched = false;
        public static bool Hidden = false;
        public static float Noise = 0f;          // 0..1, what the Hollow can hear
        public static float HideProgress = 0f;   // 0..1, time spent crouched in cover

        static readonly List<CoverVolume> Volumes = new List<CoverVolume>();

        Transform player;
        float playerSpeed;
        Vector3 lastPos;
        float camBaseHeight = -1f;
        float camOffset;

        public static void Build()
        {
            GameObject go = new GameObject("Hiding");
            go.AddComponent<Hiding>();
            BuildCoverOnStreet();
        }

        /// Cover on the street: behind the parked cars, in the home's doorway, behind the
        /// kerb bins. Each volume is a box the player has to be inside to count as covered.
        static void BuildCoverOnStreet()
        {
            AddCover("CoverCarsL", new Vector3(-12f, 1.0f, 4.6f), new Vector3(6f, 2f, 1.8f));
            AddCover("CoverCarsR", new Vector3(4f, 1.0f, -4.6f), new Vector3(5f, 2f, 1.8f));
            AddCover("CoverDoorway", new Vector3(-20f, 1.2f, 8.9f), new Vector3(2.2f, 2.4f, 1.4f));
            AddCover("CoverKerb", new Vector3(18f, 1.0f, 6.6f), new Vector3(3f, 2f, 1.2f));
            AddCover("CoverAlcove", new Vector3(-30f, 1.2f, -8.7f), new Vector3(2.4f, 2.4f, 1.6f));
        }

        public static void AddCover(string name, Vector3 centre, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.position = centre;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            bc.isTrigger = true;
            CoverVolume v = go.AddComponent<CoverVolume>();
            Volumes.Add(v);
        }

        void Update()
        {
            if (player == null)
            {
                GameObject adam = GameObject.Find("Adam");
                if (adam == null) return;
                player = adam.transform;
            }

            Vector3 p = player.position;
            playerSpeed = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(lastPos.x, 0f, lastPos.z)) / Mathf.Max(0.0001f, Time.deltaTime);
            lastPos = p;

            InCover = AnyVolumeContains(p);
            Crouched = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
            Hidden = InCover && Crouched;

            // noise: your own footsteps. cover muffles them, crouching muffles them more
            float baseNoise = Mathf.Clamp01(playerSpeed / 4.5f);
            if (Crouched) baseNoise *= 0.25f;
            if (InCover) baseNoise *= 0.45f;
            Noise = Mathf.Lerp(Noise, baseNoise, Time.deltaTime * 6f);

            HideProgress = Hidden ? Mathf.Clamp01(HideProgress + Time.deltaTime * 1.6f)
                                  : Mathf.Clamp01(HideProgress - Time.deltaTime * 2.5f);

            // feedback: the camera drops when crouched
            Camera cam = Camera.main;
            if (cam != null)
            {
                if (camBaseHeight < 0f) camBaseHeight = cam.transform.localPosition.y;
                float want = Crouched ? -0.55f : 0f;
                camOffset = Mathf.Lerp(camOffset, want, Time.deltaTime * 7f);
                Vector3 lp = cam.transform.localPosition;
                lp.y = camBaseHeight + camOffset;
                cam.transform.localPosition = lp;
            }
        }

        static bool AnyVolumeContains(Vector3 p)
        {
            for (int i = 0; i < Volumes.Count; i++)
            {
                if (Volumes[i] == null) continue;
                if (Volumes[i].Contains(p)) return true;
            }
            return false;
        }

        void OnGUI()
        {
            // the corner marker: it fills while you are hidden, so hiding reads as an action
            float size = 46f;
            Rect box = new Rect(Screen.width - size - 26f, Screen.height - size - 26f, size, size);
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);

            float fill = HideProgress;
            Rect inner = new Rect(box.x + 4f, box.y + box.height - 4f - (box.height - 8f) * fill,
                                  box.width - 8f, (box.height - 8f) * fill);
            GUI.color = Hidden ? new Color(0.55f, 0.85f, 0.65f, 0.9f) : new Color(0.85f, 0.75f, 0.45f, 0.75f);
            GUI.DrawTexture(inner, Texture2D.whiteTexture);

            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = 13;
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = new Color(0.92f, 0.92f, 0.88f, 1f);
            GUI.color = Color.white;
            GUI.Label(new Rect(box.x - 90f, box.y + 6f, 84f, 30f), Hidden ? "HIDDEN" : (InCover ? "IN COVER" : ""), style);
        }
    }

    /// One cover volume. Kept as a component so a level can add its own by dropping one in.
    public class CoverVolume : MonoBehaviour
    {
        BoxCollider box;

        void Awake()
        {
            box = GetComponent<BoxCollider>();
        }

        public bool Contains(Vector3 worldPoint)
        {
            if (box == null) box = GetComponent<BoxCollider>();
            if (box == null) return false;
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            Vector3 half = box.size * 0.5f;
            Vector3 c = box.center;
            return Mathf.Abs(local.x - c.x) <= half.x
                && Mathf.Abs(local.y - c.y) <= half.y
                && Mathf.Abs(local.z - c.z) <= half.z;
        }
    }
}
