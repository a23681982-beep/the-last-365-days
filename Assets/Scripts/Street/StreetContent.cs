using System.Collections;
using UnityEngine;

namespace TLD
{
    /// Everything the street content needs to add on top of WorldBootstrap, without
    /// editing WorldBootstrap: the CI agent owns that file, so this one waits until the
    /// street exists, then measures it and builds its own pieces.
    ///
    /// It also exposes the concrete material factory so the road and pavement block in
    /// WorldBootstrap can use it instead of loading its own textures.
    public class StreetContent : MonoBehaviour
    {
        public static float WallZPlus = 9.5f;
        public static float WallZMinus = -9.5f;
        public static float WallXMin = -38f;
        public static float WallXMax = 38f;
        public static float WallTopY = 18f;
        public static bool Built = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Built) return;
            GameObject host = new GameObject("TLD_StreetContent");
            host.AddComponent<StreetContent>();
        }

        void Start()
        {
            StartCoroutine(BuildWhenReady());
        }

        IEnumerator BuildWhenReady()
        {
            // WorldBootstrap may run its own AfterSceneLoad callback after ours, so wait
            // for the street rather than assuming the order.
            float waited = 0f;
            while (waited < 8f && GameObject.Find("Street") == null)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            // One frame, not two: under the software renderer a frame can take half a
            // minute, and two of them pushed the whole content pass past any capture we
            // could take. The road and pavement slabs are created in the same bootstrap
            // frame as the street, so one frame is enough to see them.
            yield return null;

            BuildNow();
        }

        /// The coroutine above waits for frames, and under the software renderer a frame can
        /// take half a minute, which pushed the whole content pass past any capture. The
        /// bootstrap already knows the street exists when it finishes, so it calls this
        /// instead and the content is built in the same frame.
        public void BuildNow()
        {
            if (Built) return;
            Built = true;
            MeasureFacadeLine();
            // The road, pavements and kerbs now carry photoscanned materials of their own.
            // The old pass replaced their maps with one concrete set, which is exactly the
            // "everything is the same grey" look we are leaving behind.
            // UpgradeSurfaceMaterials();
            FacadeBuilder.Build();
            DecalSpawner.Build();
            CrowdSpawner.Build();
            Traffic.Build();
            DebrisSpawner.Build();
            LifeSpawner.Build();

            // M4 story content: the home Adam can walk into, the Resident, the day clock and
            // the night attack. All in my own files, none of it touches WorldBootstrap.
            HomeInterior.Build();
            Hiding.Build();
            NeighborTrigger.Build();
            StingDirector.Build();
            HomeStory.Build();
            Resident.Build();
            RafiqDog.Build();
            DayClock.Build();
            DayCycleBridge.Build();
            NightAttack.Build();

            Debug.Log("[TLD] Street content built.");
        }

        // ------------------------------------------------------------------ materials
        /// His Concrete_069 set: base colour, normal, and the ORMH repacked so R is
        /// metallic and A is smoothness, which is what the built-in Standard shader reads.
        /// Public so the road/pavement block in WorldBootstrap can call it directly.
        public static Material ConcreteMaterial(string name, Color tint)
        {
            Shader std = Shader.Find("Standard");
            if (std == null) return null;
            Texture2D diff = Resources.Load<Texture2D>("Textures/concrete_diff");
            Texture2D nor = Resources.Load<Texture2D>("Textures/concrete_nor");
            Texture2D mask = Resources.Load<Texture2D>("Textures/concrete_mask");

            Material m = new Material(std);
            m.name = name;
            m.color = tint;
            if (diff != null) m.mainTexture = diff;
            if (nor != null) { m.SetTexture("_BumpMap", nor); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); }
            if (mask != null)
            {
                m.SetTexture("_MetallicGlossMap", mask);
                m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetFloat("_GlossMapScale", 1f);
                m.SetFloat("_Glossiness", 1f);
            }
            else
            {
                m.SetFloat("_Glossiness", 0.35f);
                m.SetFloat("_Metallic", 0.02f);
            }
            return m;
        }

        /// Adds the concrete maps to the materials WorldBootstrap already put on the road,
        /// pavements and kerbs. It keeps the material's own colour and only replaces the
        /// surface maps, so a grade tint set elsewhere survives. It deliberately leaves
        /// alone any material that carries its own markings texture.
        static void UpgradeSurfaceMaterials()
        {
            string[] names = { "RoadSurface", "PavementL", "PavementR", "KerbL", "KerbR" };
            for (int i = 0; i < names.Length; i++)
            {
                GameObject go = GameObject.Find(names[i]);
                if (go == null) continue;
                Renderer r = go.GetComponent<Renderer>();
                if (r == null || r.sharedMaterial == null) continue;
                Material m = r.sharedMaterial;

                // The carriageway keeps the dark asphalt WorldBootstrap gave it: his set is
                // a concrete texture, and tiled over a road it reads as a paved plaza.
                if (names[i] == "RoadSurface") continue;

                Texture cur = m.mainTexture;
                if (cur != null)
                {
                    string tn = cur.name.ToLowerInvariant();
                    bool plain = tn.Contains("asphalt") || tn.Contains("concrete") || tn.Contains("pavement");
                    if (!plain)
                    {
                        Debug.Log("[TLD] " + names[i] + " keeps its own texture (" + cur.name + ").");
                        continue;
                    }
                }

                Texture2D diff = Resources.Load<Texture2D>("Textures/concrete_diff");
                Texture2D nor = Resources.Load<Texture2D>("Textures/concrete_nor");
                Texture2D mask = Resources.Load<Texture2D>("Textures/concrete_mask");
                if (diff == null) continue;

                m.mainTexture = diff;
                if (nor != null) { m.SetTexture("_BumpMap", nor); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); }
                if (mask != null)
                {
                    m.SetTexture("_MetallicGlossMap", mask);
                    m.EnableKeyword("_METALLICGLOSSMAP");
                    m.SetFloat("_GlossMapScale", 1f);
                }

                // The road is the one surface that must not read as paving slabs: at 3 m
                // the concrete's joints turn the carriageway into a tiled plaza. A much
                // larger tile and a darker tint keep it reading as a continuous surface.
                Vector3 size = go.transform.localScale;
                if (names[i].StartsWith("Kerb"))
                {
                    m.mainTextureScale = new Vector2(Mathf.Max(1f, size.x / 1.2f), 1f);
                }
                else if (names[i] == "RoadSurface")
                {
                    m.mainTextureScale = new Vector2(Mathf.Max(1f, size.x / 14f), Mathf.Max(1f, size.z / 14f));
                    m.color = m.color * 0.55f;
                }
                else
                {
                    m.mainTextureScale = new Vector2(Mathf.Max(1f, size.x / 3f), Mathf.Max(1f, size.z / 3f));
                }
                // The normal map tiles on its own _BumpMap_ST, which defaults to 1:1, so
                // without this the surface detail ignores the base tiling and stamps one
                // huge grid of joints across the whole slab.
                m.SetTextureScale("_BumpMap", m.mainTextureScale);
            }
        }

        // ------------------------------------------------------------------ measurement
        static void MeasureFacadeLine()
        {
            GameObject street = GameObject.Find("Street");
            if (street == null)
            {
                Debug.LogWarning("[TLD] No Street object to measure; using the fallback facade line.");
                return;
            }
            Renderer[] rends = street.GetComponentsInChildren<Renderer>();
            const float Bin = 0.1f;
            var plus = new System.Collections.Generic.Dictionary<int, int>();
            var minus = new System.Collections.Generic.Dictionary<int, int>();
            float minX = float.MaxValue, maxX = float.MinValue;
            bool any = false;

            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                MeshFilter mf = rends[i].GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                Vector3[] vs = mf.sharedMesh.vertices;
                if (vs == null) continue;
                Transform t = rends[i].transform;
                for (int v = 0; v < vs.Length; v++)
                {
                    Vector3 wp = t.TransformPoint(vs[v]);
                    int k = Mathf.RoundToInt(wp.z / Bin);
                    if (wp.z > 7f) { int c; plus.TryGetValue(k, out c); plus[k] = c + 1; }
                    else if (wp.z < -7f) { int c; minus.TryGetValue(k, out c); minus[k] = c + 1; }
                    else continue;
                    if (wp.x < minX) minX = wp.x;
                    if (wp.x > maxX) maxX = wp.x;
                    any = true;
                }
            }
            if (!any) return;

            int bestK = 0, bestC = -1;
            foreach (var kv in plus) if (kv.Value > bestC) { bestC = kv.Value; bestK = kv.Key; }
            if (bestC > 0) WallZPlus = bestK * Bin;
            bestK = 0; bestC = -1;
            foreach (var kv in minus) if (kv.Value > bestC) { bestC = kv.Value; bestK = kv.Key; }
            if (bestC > 0) WallZMinus = bestK * Bin;

            WallXMin = minX + 1f;
            WallXMax = maxX - 1f;

            float topY = 0f;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                Bounds rb = rends[i].bounds;
                if (rb.max.y > topY) topY = rb.max.y;
            }
            if (topY > 2f) WallTopY = topY;
            Debug.Log("[TLD] Facade line measured: z " + WallZPlus + " / " + WallZMinus + ", x " + WallXMin + " to " + WallXMax);
        }

        // ------------------------------------------------------------------ plinth
        void BuildPlinth()
        {
            float len = WallXMax - WallXMin;
            if (len < 4f) return;
            Material band = ConcreteMaterial("WallBand", new Color(0.92f, 0.92f, 0.93f, 1f));
            if (band == null) return;
            band.mainTextureScale = new Vector2(len / 3f, 2.6f / 3f);

            float midX = (WallXMin + WallXMax) * 0.5f;
            Slab("WallBandL", new Vector3(midX, 1.48f, WallZPlus - 0.07f), new Vector3(len, 2.6f, 0.10f), band);
            Slab("WallBandR", new Vector3(midX, 1.48f, WallZMinus + 0.07f), new Vector3(len, 2.6f, 0.10f), band);
        }

        static void Slab(string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = size;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
            go.isStatic = true;
        }
    }
}
