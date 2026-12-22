using UnityEngine;

namespace TLD
{
    /// Puts the decal pack on the street: torn posters, flyers, graffiti, peeling plaster,
    /// water stains, shop fascia signs and street name plates on the wall band, potholes,
    /// manholes and painted arrows on the ground.
    /// Built-in pipeline has no decal projector, so each decal is a quad sitting a few
    /// millimetres off a flat surface with an alpha-cutout Standard material. That is
    /// only safe on flat surfaces, so nothing here is placed on curved geometry.
    public class DecalSpawner : MonoBehaviour
    {
        const float PavementTop = 0.18f;
        const float RoadTop = 0.0f;

        public static void Build()
        {
            Texture2D[] texs = Resources.LoadAll<Texture2D>("Decals");
            if (texs == null || texs.Length == 0)
            {
                Debug.LogWarning("[TLD] No decals in Resources/Decals; the walls stay bare.");
                return;
            }

            GameObject root = new GameObject("Decals");
            int placed = 0;
            placed += WallPass(root, texs);
            placed += GroundPass(root, texs);
            Debug.Log("[TLD] Decals placed: " + placed + " from " + texs.Length + " textures.");
        }

        // ------------------------------------------------------------------ walls
        static int WallPass(GameObject root, Texture2D[] texs)
        {
            int placed = 0;
            // 1 cm in front of the plinth face, which is itself 2 cm proud of the wall
            float zPlus = StreetContent.WallZPlus - 0.03f;
            float zMinus = StreetContent.WallZMinus + 0.03f;
            float xMin = StreetContent.WallXMin + 0.5f;
            float xMax = StreetContent.WallXMax - 0.5f;
            float[] heights = { 0.95f, 1.15f, 1.30f, 1.45f };
            for (int side = -1; side <= 1; side += 2)
            {
                for (float x = xMin; x < xMax; x += 2.0f)
                {
                    if (Random.value > 0.70f) continue;
                    float z = side > 0 ? zPlus : zMinus;

                    string cat = PickWallCategory();
                    float w, h;
                    SizeFor(cat, out w, out h);
                    float y = heights[Random.Range(0, heights.Length)];
                    if (cat == "Wall_GraffitiThrowup" || cat == "Wall_PlasterPeelBrickM") y = Random.Range(0.75f, 1.15f);
                    if (cat == "Wall_SignFasciaBakery" || cat == "Wall_SignStreetName") y = 1.95f;

                    Texture2D tex = Pick(texs, cat);
                    if (tex == null) continue;
                    Material mat = DecalMaterial(tex, texs);
                    if (mat == null) continue;

                    float rot = side > 0 ? 0f : 180f;
                    Create(root, tex.name, mat, new Vector3(x + Random.Range(-0.7f, 0.7f), y, z),
                           Quaternion.Euler(0f, rot, 0f), w, h, false);
                    placed++;
                }
            }
            return placed;
        }

        static string PickWallCategory()
        {
            float r = Random.value;
            if (r < 0.24f) return "Wall_PosterTorn";
            if (r < 0.42f) return "Wall_FlyerTearTabs";
            if (r < 0.58f) return "Wall_GraffitiThrowup";
            if (r < 0.70f) return "Wall_PlasterPeelBrickM";
            if (r < 0.82f) return "Wall_WaterStain";
            if (r < 0.92f) return "Wall_SignFasciaBakery";
            return "Wall_SignStreetName";
        }

        static void SizeFor(string cat, out float w, out float h)
        {
            switch (cat)
            {
                case "Wall_PosterTorn": w = 0.95f; h = 1.25f; break;
                case "Wall_FlyerTearTabs": w = 0.48f; h = 0.62f; break;
                case "Wall_GraffitiThrowup": w = 2.40f; h = 1.10f; break;
                case "Wall_PlasterPeelBrickM": w = 2.10f; h = 0.95f; break;
                case "Wall_WaterStain": w = 1.70f; h = 1.80f; break;
                case "Wall_SignFasciaBakery": w = 2.40f; h = 0.52f; break;
                case "Wall_SignStreetName": w = 1.10f; h = 0.33f; break;
                default: w = 1f; h = 1f; break;
            }
        }

        // ------------------------------------------------------------------ ground
        static int GroundPass(GameObject root, Texture2D[] texs)
        {
            int placed = 0;
            for (float x = -36f; x < 60f; x += 2.6f)
            {
                if (Random.value > 0.55f) continue;
                float r = Random.value;
                string cat;
                float w, h, y;
                if (r < 0.40f) { cat = "Asphalt_Pothole"; w = 1.25f; h = 1.25f; y = RoadTop + 0.006f; }
                else if (r < 0.78f) { cat = "Utility_ManholeRound"; w = 0.85f; h = 0.85f; y = RoadTop + 0.006f; }
                else { cat = "RoadMarking_ArrowStraight"; w = 0.45f; h = 1.90f; y = RoadTop + 0.006f; }

                Texture2D tex = Pick(texs, cat);
                if (tex == null) continue;
                Material mat = DecalMaterial(tex, texs);
                if (mat == null) continue;

                float z = Random.Range(-4.6f, 4.6f);
                if (cat == "RoadMarking_ArrowStraight") z = (Random.value < 0.5f ? 1f : -1f) * Random.Range(2.2f, 3.4f);
                Create(root, tex.name, mat, new Vector3(x, y, z), Quaternion.Euler(90f, 0f, 0f), w, h, true);
                placed++;
            }
            return placed;
        }

        // ------------------------------------------------------------------ helpers
        static Texture2D Pick(Texture2D[] texs, string cat)
        {
            Texture2D hit = null;
            int n = 0;
            for (int i = 0; i < texs.Length; i++)
            {
                Texture2D t = texs[i];
                if (t == null) continue;
                if (t.name.EndsWith("_n")) continue;
                if (!t.name.StartsWith(cat)) continue;
                n++;
                // reservoir sampling: one pass, no list allocation
                if (Random.Range(0, n) == 0) hit = t;
            }
            return hit;
        }

        static Material DecalMaterial(Texture2D tex, Texture2D[] texs)
        {
            Shader std = Shader.Find("Standard");
            if (std == null) return null;
            Material m = new Material(std);
            m.name = "Decal_" + tex.name;
            m.color = new Color(1f, 1f, 1f, 1f);
            m.mainTexture = tex;
            // alpha cutout: no sorting problems against the wall, no transparency cost
            m.SetFloat("_Mode", 1f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            m.SetInt("_ZWrite", 1);
            m.EnableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 2450;
            m.SetFloat("_Cutoff", 0.45f);
            m.SetFloat("_Glossiness", 0.22f);
            m.SetFloat("_Metallic", 0f);

            Texture2D nor = FindNormal(texs, tex.name);
            if (nor != null)
            {
                m.SetTexture("_BumpMap", nor);
                m.EnableKeyword("_NORMALMAP");
                m.SetFloat("_BumpScale", 1f);
            }
            return m;
        }

        static Texture2D FindNormal(Texture2D[] texs, string baseName)
        {
            for (int i = 0; i < texs.Length; i++)
            {
                if (texs[i] != null && texs[i].name == baseName + "_n") return texs[i];
            }
            return null;
        }

        static void Create(GameObject root, string name, Material mat, Vector3 pos, Quaternion rot,
                           float w, float h, bool ground)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.position = pos;
            go.transform.rotation = rot;

            Mesh mesh = new Mesh();
            mesh.name = name;
            float hw = w * 0.5f, hh = h * 0.5f;
            mesh.vertices = new Vector3[]
            {
                new Vector3(-hw, -hh, 0f), new Vector3(hw, -hh, 0f),
                new Vector3(-hw, hh, 0f), new Vector3(hw, hh, 0f)
            };
            mesh.uv = new Vector2[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 1f), new Vector2(1f, 1f)
            };
            mesh.triangles = new int[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }
    }
}
