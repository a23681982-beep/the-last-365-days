using UnityEngine;

namespace TLD
{
    /// The things that move when nobody is walking: paper blowing down the street and
    /// a lamp that is not quite steady. Both are cheap - two dozen quads and one light.
    public class LifeSpawner : MonoBehaviour
    {
        /// Paper scraps are off by default. They drift through the player's eye line and read
        /// as an effect firing beside Adam, which is the defect he reported. The code stays so
        /// it can be switched back on deliberately, with the spawn band pushed away from him.
        public static bool WindPropsEnabled = false;

        public static void Build()
        {
            if (WindPropsEnabled) WindProps();
            LampFlicker();
        }

        // ------------------------------------------------------------------ paper
        static void WindProps()
        {
            GameObject root = new GameObject("WindProps");
            Shader std = Shader.Find("Standard");
            if (std == null) return;

            Material paper = new Material(std);
            paper.name = "Scrap";
            // Paper on a wet road is dull, not white. At 0.78 these 26 untextured quads
            // blew out under the sun and read as white cards floating over the carriageway.
            paper.color = new Color(0.40f, 0.39f, 0.36f, 1f);
            paper.SetFloat("_Glossiness", 0.08f);
            paper.SetFloat("_Metallic", 0f);

            for (int i = 0; i < 26; i++)
            {
                GameObject go = new GameObject("Scrap");
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3(Random.Range(-36f, 60f), Random.Range(0.02f, 0.14f), Random.Range(-5f, 5f));

                Mesh mesh = DoubleSidedQuad(Random.Range(0.16f, 0.28f), Random.Range(0.20f, 0.34f));
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = paper;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                Scrap s = go.AddComponent<Scrap>();
                s.Setup(Random.Range(1.1f, 2.8f), Random.Range(0.3f, 1.1f), Random.Range(0f, 6.28f));
            }
        }

        static Mesh DoubleSidedQuad(float w, float h)
        {
            Mesh m = new Mesh();
            m.name = "Scrap";
            float hw = w * 0.5f, hh = h * 0.5f;
            m.vertices = new Vector3[]
            {
                new Vector3(-hw, -hh, 0f), new Vector3(hw, -hh, 0f), new Vector3(-hw, hh, 0f), new Vector3(hw, hh, 0f),
                new Vector3(-hw, -hh, 0f), new Vector3(hw, -hh, 0f), new Vector3(-hw, hh, 0f), new Vector3(hw, hh, 0f)
            };
            m.uv = new Vector2[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f)
            };
            m.triangles = new int[]
            {
                0, 2, 1, 2, 3, 1,
                4, 5, 6, 6, 5, 7
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ lamp
        static void LampFlicker()
        {
            // the lamps are built by WorldBootstrap; find them by name rather than
            // asking it to hand them over
            Light[] all = Resources.FindObjectsOfTypeAll<Light>();
            int done = 0;
            for (int i = 0; i < all.Length && done < 2; i++)
            {
                if (all[i] == null) continue;
                if (all[i].gameObject == null) continue;
                if (all[i].gameObject.name != "StreetLight") continue;
                if (Random.value < 0.45f) continue;
                LampFlicker f = all[i].gameObject.AddComponent<LampFlicker>();
                f.baseIntensity = all[i].intensity;
                f.seed = Random.Range(0f, 10f);
                done++;
            }
        }
    }

    /// One scrap of paper, blown along the street. Respawns upwind when it leaves.
    public class Scrap : MonoBehaviour
    {
        float speed = 1.6f;
        float lift = 0.6f;
        float phase;
        float spin;
        float baseY;

        public void Setup(float s, float l, float p)
        {
            speed = s;
            lift = l;
            phase = p;
            spin = Random.Range(60f, 220f) * (Random.value < 0.5f ? 1f : -1f);
            baseY = transform.position.y;
        }

        void Update()
        {
            Vector3 p = transform.position;
            p.x += speed * Time.deltaTime;
            p.y = baseY + Mathf.Abs(Mathf.Sin((Time.time + phase) * 1.7f)) * lift * 0.5f;
            p.z += Mathf.Sin((Time.time + phase) * 0.9f) * 0.35f * Time.deltaTime;
            if (p.x > 62f)
            {
                p.x = -36f;
                p.z = Random.Range(-5f, 5f);
                baseY = Random.Range(0.05f, 0.6f);
                p.y = baseY;
            }
            transform.position = p;
            transform.Rotate(new Vector3(spin * Time.deltaTime * 0.4f, spin * Time.deltaTime * 0.2f, spin * Time.deltaTime));
        }
    }

    /// A street lamp with a bad connection. Small dips, occasionally deeper.
    public class LampFlicker : MonoBehaviour
    {
        public float baseIntensity = 3.2f;
        public float seed;
        Light lamp;
        float dip;

        void Start()
        {
            lamp = GetComponent<Light>();
        }

        void Update()
        {
            if (lamp == null) return;
            if (dip > 0f) dip -= Time.deltaTime;
            else if (Random.value < 0.004f) dip = Random.Range(0.04f, 0.14f);

            float wobble = 0.94f + 0.06f * Mathf.Sin((Time.time + seed) * 13f);
            float k = dip > 0f ? 0.45f : wobble;
            lamp.intensity = baseIntensity * k;
        }
    }
}
