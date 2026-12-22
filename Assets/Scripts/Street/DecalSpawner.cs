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

            // Anything that is not on a wall plane (z near the facade line) and not flat on
            // the ground is a decal in the wrong place, and reads as a quad floating in air.
            for (int i = 0; i < root.transform.childCount; i++)
            {
                Transform t = root.transform.GetChild(i);
                float z = Mathf.Abs(t.position.z);
                bool onWall = z > 8.5f;
                bool onGround = Mathf.Abs(t.rotation.eulerAngles.x - 90f) < 5f;
                if (!onWall && !onGround)
                {
                    Debug.LogWarning("[TLD] misplaced decal " + t.name + " at " + t.position.ToString("F2") +
                                     " rot " + t.rotation.eulerAngles.ToString("F1"));
                }
            }
        }

        // ------------------------------------------------------------------ walls
        static int WallPass(GameObject root, Texture2D[] texs)
        {
            int placed = 0;
            var buildings = FacadeBuilder.Buildings;
            for (int b = 0; b < buildings.Count; b++)
            {
                FacadeBuilder.Building bd = buildings[b];
                float inward = -bd.side;                 // from the wall toward the street
                float w = bd.x1 - bd.x0;

                if (w > 3.2f && Random.value < 0.85f)
                {
                    string cat = Random.value < 0.5f ? "Wall_SignFasciaBakery" : "Wall_SignStreetName";
                    Texture2D t = Pick(texs, cat);
                    if (t != null)
                    {
                        Material m = DecalMaterial(t, texs);
                        if (m != null)
                        {
                            float dw = Mathf.Min(cat == "Wall_SignFasciaBakery" ? 2.4f : 1.1f, w - 1.4f);
                            float dh = cat == "Wall_SignFasciaBakery" ? 0.52f : 0.33f;
                            float cx = (bd.x0 + bd.x1) * 0.5f;
                            Create(root, t.name, m, new Vector3(cx, bd.groundTop + 0.27f, bd.frontZ + inward * 0.17f),
                                   Quaternion.Euler(0f, bd.side > 0 ? 0f : 180f, 0f), dw, dh, false);
                            placed++;
                        }
                    }
                }

                if (bd.pierW > 1.05f && Random.value < 0.8f)
                {
                    string cat = Random.value < 0.5f ? "Wall_GraffitiThrowup" : "Wall_PosterTorn";
                    Texture2D t = Pick(texs, cat);
                    if (t != null)
                    {
                        Material m = DecalMaterial(t, texs);
                        if (m != null)
                        {
                            float maxW = bd.pierW - 0.25f;
                            float dw, dh;
                            if (cat == "Wall_GraffitiThrowup") { dw = Mathf.Min(2.4f, maxW); dh = dw * 1.10f / 2.40f; }
                            else { dw = Mathf.Min(0.95f, maxW); dh = dw * 1.25f / 0.95f; }
                            float cx = bd.x0 + bd.pierW * 0.5f;
                            float cy = Mathf.Min(1.05f + dh * 0.5f, bd.groundTop - 0.35f);
                            Create(root, t.name, m, new Vector3(cx, cy, bd.frontZ + inward * 0.03f),
                                   Quaternion.Euler(0f, bd.side > 0 ? 0f : 180f, 0f), dw, dh, false);
                            placed++;
                        }
                    }
                }

                int extras = Random.Range(0, 3);
                for (int k = 0; k < extras; k++)
                {
                    float roll = Random.value;
                    string cat = roll < 0.45f ? "Wall_FlyerTearTabs" : (roll < 0.75f ? "Wall_WaterStain" : "Wall_PlasterPeelBrickM");
                    Texture2D t = Pick(texs, cat);
                    if (t == null) continue;
                    Material m = DecalMaterial(t, texs);
                    if (m == null) continue;
                    float dw = cat == "Wall_FlyerTearTabs" ? 0.48f : (cat == "Wall_WaterStain" ? 1.1f : 1.2f);
                    float dh = cat == "Wall_FlyerTearTabs" ? 0.62f : (cat == "Wall_WaterStain" ? 1.15f : 0.55f);
                    float cx = Mathf.Lerp(bd.x0 + 1f, bd.x1 - 1f, Random.value);
                    Create(root, t.name, m, new Vector3(cx, bd.groundTop + 1.15f, bd.frontZ + inward * 0.02f),
                           Quaternion.Euler(0f, bd.side > 0 ? 0f : 180f, 0f), dw, dh, false);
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
                // Potholes and manholes are masks with white fill: left white they read as
                // pale rectangles lying on the road, which is exactly what he kept seeing.
                // Only the painted arrow is meant to be light.
                mat.color = cat == "RoadMarking_ArrowStraight"
                    ? new Color(0.62f, 0.61f, 0.58f, 1f)
                    : new Color(0.30f, 0.30f, 0.32f, 1f);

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
                // The pack is named Decal_<Category>_NN, so the category is not at the
                // start of the name. Matching on StartsWith(cat) found nothing and the
                // whole pack placed zero decals.
                string bare = t.name.StartsWith("Decal_") ? t.name.Substring(6) : t.name;
                if (!bare.StartsWith(cat)) continue;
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
