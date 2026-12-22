using System.Collections;
using UnityEngine;

namespace TLD
{
    /// Builds the whole street scene at runtime from assets in Resources.
    /// Nothing in the scene file needs to be set up by hand, so the project
    /// opens and runs even if the scene is empty.
    public class WorldBootstrap : MonoBehaviour
    {
        public static bool Built = false;

        /// The colour where the street meets the sky. The sky shader, the built-in fog
        /// and the post-effect distance fog all use this exact value: if they disagree
        /// the horizon reads as a band and the whole atmospheric effect dies.
        public static readonly Color HorizonColor = new Color(0.46f, 0.38f, 0.35f, 1f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Built) return;
            GameObject host = new GameObject("TLD_World");
            host.AddComponent<WorldBootstrap>();
        }

        void Awake()
        {
            if (Built)
            {
                Destroy(gameObject);
                return;
            }
            Built = true;
            Build();
        }

        // ------------------------------------------------------------------
        void Build()
        {
            ConfigureQuality();
            BuildSun();
            BuildSky();
            BuildStreet();
            // Backdrop.Build();  // off until the street reads on its own
            BuildRoadAndKerbs();
            BuildRoadMarkings();
            // The distant blocks read as a flat grey band through the gap between the two
            // rows; the painted backdrop does the same job and does not band.
            // BuildDistantSkyline();
            BuildStreetLights();
            // CrowdSpawner, DebrisSpawner and the decals are owned by StreetContent now,
            // which waits for the street and measures the facade line before placing them.
            GameObject adam = BuildAdam();
            gameObject.AddComponent<ScreenshotProbe>();
            ProbeRoad();
            BuildCamera(adam);
            BuildPostFX();
            GameObject contentHost = new GameObject("TLD_StreetContent");
            contentHost.AddComponent<StreetContent>().BuildNow();
        }

        void ConfigureQuality()
        {
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowDistance = 90f;
            QualitySettings.shadowCascades = 2;
            QualitySettings.antiAliasing = 4;
            Application.targetFrameRate = 60;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // ------------------------------------------------------------------
        void BuildSky()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            // Neutral, slightly cool ambient. The warm bounce that used to live here tinted
            // every shadow orange, which is what made the whole game read as a filter.
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.62f, 0.72f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.48f, 0.52f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.24f, 0.26f, 1f);
            RenderSettings.ambientIntensity = 1.05f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0045f;
            RenderSettings.fogColor = new Color(0.63f, 0.67f, 0.72f, 1f);

            // A neutral sky gradient built at runtime: blue overhead, pale grey at the
            // horizon, no colour cast. The painted dusk HDRI is not used any more.
            Texture2D skyTex = new Texture2D(4, 256, TextureFormat.RGBA32, false);
            skyTex.name = "SkyNeutral";
            skyTex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 256; y++)
            {
                float t = y / 255f;
                Color row = Color.Lerp(new Color(0.66f, 0.69f, 0.72f, 1f),
                                       new Color(0.34f, 0.47f, 0.64f, 1f),
                                       Mathf.Pow(t, 0.75f));
                for (int x = 0; x < 4; x++) skyTex.SetPixel(x, y, row);
            }
            skyTex.Apply();
            Shader skyShader = Shader.Find("TLD/SkyDusk");
            if (skyTex != null && skyShader != null && skyShader.isSupported)
            {
                Material sky = new Material(skyShader);
                sky.SetTexture("_MainTex", skyTex);
                sky.SetFloat("_Exposure", 1.0f);
                sky.SetColor("_Tint", new Color(1f, 1f, 1f, 1f));
                sky.SetColor("_HorizonColor", HorizonColor);
                if (RenderSettings.sun != null)
                {
                    Vector3 toSun = -RenderSettings.sun.transform.forward;
                    sky.SetVector("_SunDir", new Vector4(toSun.x, toSun.y, toSun.z, 0f));
                    sky.SetColor("_SunColor", new Color(1.0f, 0.98f, 0.95f, 1f));
                    sky.SetFloat("_SunPower", 9f);
                    sky.SetFloat("_SunSize", 0.9994f);
                }
                RenderSettings.skybox = sky;
                // The HDRI is a dusk painting: its own ambient is warm, and using it as
                // ambient light tints every surface orange. Keep it as the visible sky,
                // but light the scene with a cool blue-grey sky/ground gradient so the
                // shadows go blue against the warm key.
                DynamicGI.UpdateEnvironment();
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                // The shaded side of the street is lit by bounce, not by sky, so the
                // equator term is warmer and a touch stronger than the sky term. Without
                // it the near-left facades collapse to silhouette.
                RenderSettings.ambientSkyColor = new Color(0.56f, 0.62f, 0.72f, 1f);
                RenderSettings.ambientEquatorColor = new Color(0.46f, 0.48f, 0.52f, 1f);
                RenderSettings.ambientGroundColor = new Color(0.24f, 0.24f, 0.26f, 1f);
                RenderSettings.ambientIntensity = 1.05f;
                Debug.Log("[TLD] Sky: HDRI skybox active, ambient cool Trilight.");
            }
            else
            {
                RenderSettings.skybox = null;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.18f, 0.22f, 0.32f, 1f);
                RenderSettings.ambientEquatorColor = new Color(0.12f, 0.13f, 0.16f, 1f);
                RenderSettings.ambientGroundColor = new Color(0.05f, 0.05f, 0.06f, 1f);
                Debug.LogWarning("[TLD] Sky shader unavailable, using flat ambient.");
            }
        }

        void BuildSun()
        {
            GameObject sunGo = new GameObject("Sun");
            // low golden key: the sun sits just above the rooftops so edges catch a rim
            // and the street reads as silhouette against the sky
            sunGo.transform.rotation = Quaternion.Euler(18f, 104f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.99f, 0.97f, 1f);
            sun.intensity = 1.05f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.4f;
            RenderSettings.sun = sun;

            GameObject fillGo = new GameObject("FillLight");
            fillGo.transform.rotation = Quaternion.Euler(18f, -76f, 0f);
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.70f, 0.76f, 0.88f, 1f);
            fill.intensity = 0.80f;
            fill.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------
        void BuildStreet()
        {
            GameObject prefab = Resources.Load<GameObject>("Models/Street");
            if (prefab == null)
            {
                Debug.LogError("[TLD] Street model missing from Resources/Models.");
                return;
            }
            GameObject street = Instantiate(prefab) as GameObject;
            street.name = "Street";

            // Street.fbx does not arrive upright, and which axis its width lands on has
            // already changed once. So do not assume: measure it, stand it up if its width
            // is on Y, then put its lowest point on y=0, its length centred on x=0 and its
            // width centred on z=0. Whatever the exporter did, the street lands on the
            // ground with the road running down the middle.
            Renderer[] rends = street.GetComponentsInChildren<Renderer>();
            Bounds b = MeasureBounds(rends);
            if (b.size.y > b.size.z)
            {
                street.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                b = MeasureBounds(rends);
            }
            Vector3 shift = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            street.transform.position = street.transform.position + shift;
            street.isStatic = true;
            Bounds placed = MeasureBounds(rends);
            Debug.Log("[TLD] Street placed. centre " + placed.center + " size " + placed.size);

            // One-shot census of the model's submeshes: the street is a single mesh with
            // one submesh per material, so the pale car shapes can only be identified by
            // the material they use, not by a node name.
            Renderer[] parts = street.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < parts.Length; r++)
            {
                Material[] subs = parts[r].sharedMaterials;
                Debug.Log("[TLD] renderer " + parts[r].name + " has " + subs.Length + " submeshes");
                for (int m = 0; m < subs.Length; m++)
                {
                    Material sm = subs[m];
                    Debug.Log("[TLD]   submesh " + m + " mat " + (sm == null ? "none" : sm.name) +
                              " tex " + (sm == null || sm.mainTexture == null ? "no" : "yes"));
                }
            }

            MeshCollider mc = street.AddComponent<MeshCollider>();
            MeshFilter mf = (rends.Length > 0 && rends[0] != null) ? rends[0].GetComponent<MeshFilter>() : null;
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable)
            {
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
            }
            else
            {
                Destroy(mc);
                Debug.LogWarning("[TLD] Street mesh is not readable; the road slab carries the floor.");
            }
            ApplyStreetMaterials(rends);
            Debug.Log("[TLD] Street materials with a texture: " + countTextured);
        }

        static Bounds MeasureBounds(Renderer[] rends)
        {
            bool first = true;
            Bounds total = new Bounds(Vector3.zero, Vector3.zero);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (first) { total = rends[i].bounds; first = false; }
                else total.Encapsulate(rends[i].bounds);
            }
            return total;
        }

        int countTextured = 0;

        /// A material that writes nothing and leaves the framebuffer untouched. The
        /// original street mesh carries flat painted facades; FacadeBuilder now builds real
        /// ones in front of them, and leaving both visible reads as scaffolding over a
        /// building. This hides the painted walls without touching the lamps, bins or cars
        /// that share the same mesh.
        static Material InvisibleMaterial()
        {
            Shader std = Shader.Find("Standard");
            if (std == null) return null;
            Material m = new Material(std);
            m.name = "HiddenPaintedWall";
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_ZWrite", 0);
            m.SetInt("_Mode", 3);
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHABLEND_ON");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 2500;
            m.color = new Color(0f, 0f, 0f, 0f);
            return m;
        }

        void ApplyStreetMaterials(Renderer[] rends)
        {
            Shader std = Shader.Find("Standard");
            if (std == null) return;
            Material hiddenWall = InvisibleMaterial();

            Texture2D concreteD = Resources.Load<Texture2D>("Textures/concrete_diff");
            Texture2D concreteN = Resources.Load<Texture2D>("Textures/concrete_nor");
            Texture2D plasterD = Resources.Load<Texture2D>("Textures/facade_plaster_diff");
            Texture2D plasterN = Resources.Load<Texture2D>("Textures/facade_plaster_nor");
            Texture2D trimD = Resources.Load<Texture2D>("Textures/facade_trim_diff");
            Texture2D trimN = Resources.Load<Texture2D>("Textures/facade_trim_nor");

            int withTex = 0;
            countTextured = 0;
            for (int i = 0; i < rends.Length; i++)
            {
                Material[] mats = rends[i].sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (src == null) continue;
                    if (src.mainTexture != null) withTex++;
                    string n = src.name.ToLowerInvariant();

                    if (n.Contains("shopglow") || n.Contains("winglow"))
                    {
                        Material glow = new Material(std);
                        glow.name = src.name;
                        // These are the lit-window quads. They sit proud of the glass, so a
                        // strong emission turns them into white cards stuck on the wall.
                        // Keep them amber and barely emissive so they read as light behind
                        // a window rather than a panel in front of one.
                        Color c = n.Contains("shopglow")
                            ? new Color(1.00f, 0.58f, 0.24f, 1f)
                            : new Color(1.00f, 0.68f, 0.34f, 1f);
                        glow.color = c * 0.18f;
                        glow.EnableKeyword("_EMISSION");
                        glow.SetColor("_EmissionColor", c * 0.30f);
                        glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                        glow.SetFloat("_Glossiness", 0.1f);
                        mats[m] = glow;
                        continue;
                    }

                    if (n.Contains("covered_car"))
                    {
                        // The two parked cars arrive as untinted shapes, which read as
                        // pale blobs. They are covered cars, so give them a tarpaulin:
                        // dark, matte, with just enough sheen to catch the sky.
                        Material tarp = new Material(std);
                        tarp.name = src.name;
                        tarp.color = new Color(0.13f, 0.14f, 0.16f, 1f);
                        tarp.SetFloat("_Glossiness", 0.22f);
                        tarp.SetFloat("_Metallic", 0.05f);
                        mats[m] = tarp;
                        continue;
                    }

                    Material dst = new Material(std);
                    dst.name = src.name;

                    // The street FBX carries one material per facade tint, so the two
                    // sides of the street are not the same colour. Match by name.
                    Color tint = new Color(0.90f, 0.89f, 0.87f, 1f);
                    if (n.Contains("facade_pale")) tint = new Color(0.84f, 0.85f, 0.88f, 1f);
                    else if (n.Contains("facade_brick")) tint = new Color(0.86f, 0.80f, 0.75f, 1f);
                    else if (n.Contains("facade_dark")) tint = new Color(0.58f, 0.59f, 0.62f, 1f);
                    else if (n.Contains("trim_stone")) tint = new Color(0.88f, 0.89f, 0.92f, 1f);
                    else if (n.Contains("trim_dark")) tint = new Color(0.52f, 0.53f, 0.58f, 1f);

                    bool isWall = n.Contains("facade") || n.Contains("plaster");
                    bool isTrim = n.Contains("trim") || n.Contains("objects");
                    if (isWall)
                    {
                        Texture2D wallD = concreteD != null ? concreteD : plasterD;
                        Texture2D wallN = concreteD != null ? concreteN : plasterN;
                        dst.color = tint;
                        if (wallD != null)
                        {
                            dst.mainTexture = wallD;
                            dst.mainTextureScale = new Vector2(6f, 9f);
                        }
                        if (wallN != null) { dst.SetTexture("_BumpMap", wallN); dst.EnableKeyword("_NORMALMAP"); }
                        dst.SetFloat("_Glossiness", 0.08f);
                        dst.SetFloat("_Metallic", 0f);
                    }
                    else if (isTrim && trimD != null)
                    {
                        dst.color = tint;
                        dst.mainTexture = trimD;
                        dst.mainTextureScale = new Vector2(4f, 3f);
                        if (trimN != null) { dst.SetTexture("_BumpMap", trimN); dst.EnableKeyword("_NORMALMAP"); }
                        dst.SetFloat("_Glossiness", 0.32f);
                        dst.SetFloat("_Metallic", 0.12f);
                    }
                    else
                    {
                        dst.color = tint;
                        if (src.mainTexture != null) dst.mainTexture = src.mainTexture;
                        dst.SetFloat("_Glossiness", 0.25f);
                    }
                    if (dst.mainTexture != null) countTextured++;
                    // The painted wall skins are replaced by real geometry from
                    // FacadeBuilder; hide them so the two do not stack.
                    if (hiddenWall != null &&
                        (n.Contains("facade") || n.Contains("plaster") || n.Contains("trim")))
                    {
                        mats[m] = hiddenWall;
                        continue;
                    }
                    mats[m] = dst;
                }
                rends[i].sharedMaterials = mats;
            }
        }

        // ------------------------------------------------------------------
        void BuildRoadAndKerbs()
        {
            Shader std = Shader.Find("Standard");
            Texture2D asphaltD = Resources.Load<Texture2D>("Textures/asphalt_diff");
            Texture2D asphaltN = Resources.Load<Texture2D>("Textures/asphalt_nor");
            Texture2D concreteD = Resources.Load<Texture2D>("Textures/concrete_diff");
            Texture2D concreteN = Resources.Load<Texture2D>("Textures/concrete_nor");

            Material road = new Material(std);
            road.name = "Road";
            road.color = new Color(0.22f, 0.22f, 0.23f, 1f);
            if (asphaltD != null) road.mainTexture = asphaltD;
            if (asphaltN != null) { road.SetTexture("_BumpMap", asphaltN); road.EnableKeyword("_NORMALMAP"); }
            road.SetFloat("_Glossiness", 0.78f);
            road.SetFloat("_Metallic", 0.05f);
            if (asphaltD != null) road.mainTextureScale = new Vector2(10f, 46f);

            Material walk = new Material(std);
            walk.name = "Pavement";
            walk.color = new Color(0.24f, 0.24f, 0.25f, 1f);
            if (concreteD != null) walk.mainTexture = concreteD;
            if (concreteN != null) { walk.SetTexture("_BumpMap", concreteN); walk.EnableKeyword("_NORMALMAP"); }
            walk.SetFloat("_Glossiness", 0.45f);
            if (concreteD != null) walk.mainTextureScale = new Vector2(6f, 40f);

            // road slab
            MakeSlab("RoadSurface", new Vector3(16f, -0.02f, 0f), new Vector3(110f, 0.04f, 11f), road);
            // pavements
            MakeSlab("PavementL", new Vector3(16f, 0.09f, 7.5f), new Vector3(110f, 0.18f, 4f), walk);
            MakeSlab("PavementR", new Vector3(16f, 0.09f, -7.5f), new Vector3(110f, 0.18f, 4f), walk);
            // Kerb stones: a lighter concrete than either the asphalt or the pavement, so
            // the road has a visible edge instead of ending in a shadow line.
            Material kerb = new Material(std);
            kerb.name = "KerbStone";
            kerb.color = new Color(0.56f, 0.55f, 0.53f, 1f);
            if (concreteD != null) kerb.mainTexture = concreteD;
            if (concreteN != null) { kerb.SetTexture("_BumpMap", concreteN); kerb.EnableKeyword("_NORMALMAP"); }
            kerb.SetFloat("_Glossiness", 0.30f);
            if (concreteD != null) kerb.mainTextureScale = new Vector2(8f, 1f);
            MakeSlab("KerbL", new Vector3(16f, 0.10f, 5.46f), new Vector3(110f, 0.20f, 0.22f), kerb);
            MakeSlab("KerbR", new Vector3(16f, 0.10f, -5.46f), new Vector3(110f, 0.20f, 0.22f), kerb);
        }

        // ------------------------------------------------------------------
        // Road markings and kerbside detail. Everything here is geometry laid a few
        // millimetres over the asphalt: a street with a bare surface reads as a corridor,
        // and the paint is what gives the eye a scale to measure the street against.
        // ------------------------------------------------------------------
        // A low block of city beyond both ends of the street. Without it the far end of
        // the road is a flat band of haze with nothing behind it. It has to sit far
        // enough out and close enough in tone to the fog to read as distance rather
        // than as a wall closing the street off.
        void BuildDistantSkyline()
        {
            Shader std = Shader.Find("Standard");
            Material far = new Material(std);
            far.name = "DistantBlock";
            far.color = new Color(0.33f, 0.33f, 0.37f, 1f);
            far.SetFloat("_Glossiness", 0.04f);
            far.SetFloat("_Metallic", 0f);

            GameObject root = new GameObject("DistantSkyline");
            int n = 24;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / (float)(n - 1);
                float z = Mathf.Lerp(-90f, 90f, t);
                float h = 8f + 16f * Mathf.Abs(Mathf.Sin(i * 1.7f));
                float w = 12f + 10f * Mathf.Abs(Mathf.Cos(i * 2.3f));
                float x = 78f + 22f * Mathf.Abs(Mathf.Sin(i * 0.9f));
                if (i % 2 == 0) x = -x;

                GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = "FarBlock";
                b.transform.position = new Vector3(x, h * 0.5f, z);
                b.transform.localScale = new Vector3(w, h, w);
                Collider c = b.GetComponent<Collider>();
                if (c != null) Destroy(c);
                Renderer r = b.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = far;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                b.transform.SetParent(root.transform, true);
                b.isStatic = true;
            }
            Debug.Log("[TLD] Distant skyline: " + n + " blocks.");
        }

        void BuildRoadMarkings()
        {
            Shader std = Shader.Find("Standard");

            // Aged paint is off-white, not white, and it does not hold a shine.
            Material paint = new Material(std);
            paint.name = "RoadPaint";
            paint.color = new Color(0.72f, 0.71f, 0.66f, 1f);
            paint.SetFloat("_Glossiness", 0.12f);
            paint.SetFloat("_Metallic", 0f);

            Material patch = new Material(std);
            patch.name = "AsphaltPatch";
            // A patch has to carry the same asphalt grain as the road. An untextured
            // slab, however dark its colour, reads as a panel lying on the surface.
            Texture2D patchD = Resources.Load<Texture2D>("Textures/asphalt_diff");
            Texture2D patchN = Resources.Load<Texture2D>("Textures/asphalt_nor");
            patch.color = new Color(0.19f, 0.19f, 0.20f, 1f);
            if (patchD != null) { patch.mainTexture = patchD; patch.mainTextureScale = new Vector2(2.4f, 9f); }
            if (patchN != null) { patch.SetTexture("_BumpMap", patchN); patch.EnableKeyword("_NORMALMAP"); }
            patch.SetFloat("_Glossiness", 0.55f);
            patch.SetFloat("_Metallic", 0.04f);

            Material metal = new Material(std);
            metal.name = "DrainMetal";
            metal.color = new Color(0.17f, 0.17f, 0.18f, 1f);
            metal.SetFloat("_Glossiness", 0.34f);
            metal.SetFloat("_Metallic", 0.35f);

            // Centre line: dashes with a gap where the paint has worn away, and the odd
            // short dash, so it reads as a line that has been driven over for years.
            int i = 0;
            float x = -37f;
            while (x < 37f)
            {
                bool worn = (i % 9 == 4) || (i % 13 == 7);
                if (!worn)
                {
                    float len = (i % 5 == 2) ? 1.9f : 2.7f;
                    MakeSlab("LaneDash", new Vector3(x, 0.006f, 0f), new Vector3(len, 0.012f, 0.14f), paint);
                }
                x += 5.4f;
                i++;
            }

            // Edge lines, set in from the kerb, also broken in places.
            for (int s = 0; s < 2; s++)
            {
                float z = (s == 0) ? 4.85f : -4.85f;
                float ex = -36f;
                int j = 0;
                while (ex < 36f)
                {
                    if (j % 11 != 6)
                    {
                        MakeSlab("EdgeLine", new Vector3(ex, 0.006f, z), new Vector3(9.4f, 0.012f, 0.11f), paint);
                    }
                    ex += 10.5f;
                    j++;
                }
            }

            // Zebra crossing in the middle distance: eleven bars, each with a little
            // scuffing where the wheels run.
            for (int k = 0; k < 11; k++)
            {
                float z = -5f + k * 1.0f;
                float len = (k == 3 || k == 7) ? 2.5f : 2.9f;
                MakeSlab("Zebra", new Vector3(-11f, 0.006f, z), new Vector3(len, 0.012f, 0.52f), paint);
            }
            // Stop line on the approach side of the crossing.
            MakeSlab("StopLine", new Vector3(-7.6f, 0.006f, -2.6f), new Vector3(0.28f, 0.012f, 5.2f), paint);

            // Manhole cover, slightly proud of the surface.
            GameObject mh = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            mh.name = "Manhole";
            mh.transform.position = new Vector3(5.5f, 0.004f, -2.1f);
            mh.transform.localScale = new Vector3(0.72f, 0.006f, 0.72f);
            Collider mhc = mh.GetComponent<Collider>();
            if (mhc != null) Destroy(mhc);
            Renderer mhr = mh.GetComponent<Renderer>();
            if (mhr != null) mhr.sharedMaterial = metal;
            mh.isStatic = true;

            // Patched repairs: the darker rectangles where the asphalt was cut and filled.
            MakeSlab("PatchA", new Vector3(2f, 0.004f, 2.4f), new Vector3(3.1f, 0.008f, 1.7f), patch);
            MakeSlab("PatchB", new Vector3(-23f, 0.004f, -3.2f), new Vector3(2.6f, 0.008f, 1.3f), patch);
            MakeSlab("PatchC", new Vector3(18f, 0.004f, -1.4f), new Vector3(2.2f, 0.008f, 1.8f), patch);

            // Gullies along the kerb line.
            float[] drainX = new float[] { -30f, -6f, 16f, 34f };
            for (int d = 0; d < drainX.Length; d++)
            {
                for (int s = 0; s < 2; s++)
                {
                    float z = (s == 0) ? 5.05f : -5.05f;
                    MakeSlab("Gully", new Vector3(drainX[d], 0.006f, z), new Vector3(0.72f, 0.012f, 0.34f), metal);
                }
            }
        }

        void MakeSlab(string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = size;
            // The road and the pavements are the floor the character stands on, so their
            // collider is created explicitly and never depends on the street mesh being
            // readable or on the primitive shipping one.
            bool isFloor = (name == "RoadSurface") || name.StartsWith("Pavement");
            Collider c = go.GetComponent<Collider>();
            if (isFloor)
            {
                if (c == null) go.AddComponent<BoxCollider>();
            }
            else if (c != null)
            {
                Destroy(c);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
            go.isStatic = true;
        }

        // ------------------------------------------------------------------
        void BuildStreetLights()
        {
            float[] lampX = new float[] { -29f, -5f, 19f, 43f };
            for (int i = 0; i < lampX.Length; i++)
            {
                for (int s = 0; s < 2; s++)
                {
                    float z = (s == 0) ? 6.4f : -6.4f;
                    GameObject go = new GameObject("StreetLight");
                    go.transform.position = new Vector3(lampX[i], 4.1f, z);
                    Light l = go.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.range = 16f;
                    l.intensity = 1.7f;
                    l.color = new Color(1.0f, 0.97f, 0.94f, 1f);
                    l.shadows = LightShadows.Soft;
                    l.shadowStrength = 0.7f;
                }
            }
            // warm spill from the shopfronts
            float[] shopX = new float[] { -34f, -18f, -8f, 4f, 14f, 26f, 36f };
            for (int i = 0; i < shopX.Length; i++)
            {
                for (int s = 0; s < 2; s++)
                {
                    float z = (s == 0) ? 8.6f : -8.6f;
                    GameObject go = new GameObject("ShopGlow");
                    go.transform.position = new Vector3(shopX[i], 2.2f, z);
                    Light l = go.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.range = 9f;
                    l.intensity = 1.6f;
                    l.color = new Color(1.0f, 0.90f, 0.80f, 1f);
                    l.shadows = LightShadows.None;
                }
            }
        }

        // ------------------------------------------------------------------
        GameObject BuildAdam()
        {
            GameObject prefab = Resources.Load<GameObject>("Models/Adam");
            GameObject adam;
            if (prefab != null)
            {
                adam = Instantiate(prefab) as GameObject;
                adam.name = "Adam";
            }
            else
            {
                Debug.LogError("[TLD] Adam model missing from Resources/Models.");
                adam = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                adam.name = "Adam_Placeholder";
                Collider pc = adam.GetComponent<Collider>();
                if (pc != null) Destroy(pc);
            }
            adam.transform.position = new Vector3(-26f, 0.2f, 0f);
            adam.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            DressAdam(adam);

            BuildAdamLights(adam);

            CharacterController cc = adam.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.32f;
            cc.center = new Vector3(0f, 0.88f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.35f;
            cc.skinWidth = 0.03f;

            DressCharacter(adam);

            PlayerRig rig = adam.AddComponent<PlayerRig>();
            rig.Setup(adam.transform);
            return adam;
        }

        void DressCharacter(GameObject adam)
        {
            Shader std = Shader.Find("Standard");
            if (std == null) std = Shader.Find("Sprites/Default");

            Color upper = new Color(0.20f, 0.20f, 0.22f, 1f);   // jacket
            Color lower = new Color(0.09f, 0.09f, 0.10f, 1f);   // trousers
            Color skin  = new Color(0.34f, 0.26f, 0.21f, 1f);   // head and hands

            Renderer[] rends = adam.GetComponentsInChildren<Renderer>(true);
            Debug.Log("[TLD] Character renderers: " + rends.Length);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                Mesh mesh = smr != null ? smr.sharedMesh : (mf != null ? mf.sharedMesh : null);
                if (mesh == null)
                {
                    Debug.LogWarning("[TLD] Character renderer " + i + " has no mesh");
                    continue;
                }

                Material jacket = new Material(std); jacket.name = "Adam_Jacket"; jacket.color = upper;
                Material trousers = new Material(std); trousers.name = "Adam_Trousers"; trousers.color = lower;
                Material skinMat = new Material(std); skinMat.name = "Adam_Skin"; skinMat.color = skin;
                if (jacket.HasProperty("_Glossiness")) { jacket.SetFloat("_Glossiness", 0.10f); trousers.SetFloat("_Glossiness", 0.08f); skinMat.SetFloat("_Glossiness", 0.25f); }

                // Split the single-slot mesh by height: below the hip line is trousers,
                // the top band is head and hands, everything between is the jacket.
                try
                {
                    Vector3[] verts = mesh.vertices;
                    float minY = float.MaxValue, maxY = float.MinValue;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        if (verts[v].y < minY) minY = verts[v].y;
                        if (verts[v].y > maxY) maxY = verts[v].y;
                    }
                    float hipLine = Mathf.Lerp(minY, maxY, 0.52f);
                    float headLine = Mathf.Lerp(minY, maxY, 0.88f);

                    int[] tris = mesh.triangles;
                    var lowerIdx = new System.Collections.Generic.List<int>();
                    var midIdx = new System.Collections.Generic.List<int>();
                    var headIdx = new System.Collections.Generic.List<int>();
                    for (int t = 0; t < tris.Length; t += 3)
                    {
                        float y = (verts[tris[t]].y + verts[tris[t + 1]].y + verts[tris[t + 2]].y) / 3f;
                        if (y < hipLine) { lowerIdx.Add(tris[t]); lowerIdx.Add(tris[t + 1]); lowerIdx.Add(tris[t + 2]); }
                        else if (y > headLine) { headIdx.Add(tris[t]); headIdx.Add(tris[t + 1]); headIdx.Add(tris[t + 2]); }
                        else { midIdx.Add(tris[t]); midIdx.Add(tris[t + 1]); midIdx.Add(tris[t + 2]); }
                    }

                    mesh.subMeshCount = 3;
                    mesh.SetTriangles(lowerIdx, 0);
                    mesh.SetTriangles(midIdx, 1);
                    mesh.SetTriangles(headIdx, 2);
                    r.sharedMaterials = new Material[] { trousers, jacket, skinMat };
                    Debug.Log("[TLD] Character split: trousers " + (lowerIdx.Count / 3) + " tris, jacket " +
                              (midIdx.Count / 3) + " tris, head/hands " + (headIdx.Count / 3) + " tris");
                }
                catch (System.Exception e)
                {
                    r.sharedMaterials = new Material[] { new Material(std) { color = upper } };
                    Debug.LogWarning("[TLD] Character split failed (" + e.Message + "), using one tone.");
                }
            }
        }

        void ProbeRoad()
        {
            for (int px = -3; px <= 3; px++)
            {
                string row = "";
                for (int pz = -3; pz <= 3; pz++)
                {
                    Vector3 origin = new Vector3(px * 11f, 40f, pz * 6f);
                    RaycastHit hit;
                    if (Physics.Raycast(origin, Vector3.down, out hit, 80f))
                        row += "(" + origin.x.ToString("0") + "," + origin.z.ToString("0") + ")->y" + hit.point.y.ToString("0.0") + " ";
                    else
                        row += "(" + origin.x.ToString("0") + "," + origin.z.ToString("0") + ")->none ";
                }
                Debug.Log("[TLD] Road probe " + row);
            }
        }

        /// The character's material comes out of the FBX as a grey default when the embedded
        /// texture is not picked up, which reads as a mannequin with no face and no hair.
        /// Assign the scanned skin map explicitly so the head reads as a person.
        void DressAdam(GameObject adam)
        {
            Shader std = Shader.Find("Standard");
            Texture2D skin = Resources.Load<Texture2D>("Textures/adam_basecolor");
            Texture2D skinN = Resources.Load<Texture2D>("Textures/adam_normal");
            if (std == null) return;
            if (skin == null)
            {
                Debug.LogWarning("[TLD] adam_basecolor missing; the character will render grey.");
                return;
            }
            Material m = new Material(std);
            m.name = "AdamSkin";
            m.color = Color.white;
            m.mainTexture = skin;
            if (skinN != null) { m.SetTexture("_BumpMap", skinN); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Glossiness", 0.22f);
            m.SetFloat("_Metallic", 0f);

            Renderer[] rs = adam.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null) continue;
                Material[] mats = new Material[rs[i].sharedMaterials.Length];
                for (int k = 0; k < mats.Length; k++) mats[k] = m;
                rs[i].sharedMaterials = mats;
            }

            // A material can be assigned and still be wrong, so report what the renderer
            // actually holds at play time rather than trusting the import.
            for (int i = 0; i < rs.Length; i++)
            {
                Material[] live = rs[i].sharedMaterials;
                for (int k = 0; k < live.Length; k++)
                {
                    Material lm = live[k];
                    if (lm == null) { Debug.LogWarning("[TLD] adam material null on " + rs[i].name); continue; }
                    Texture2D tx = lm.mainTexture as Texture2D;
                    Debug.Log("[TLD] adam mat " + lm.name + " on " + rs[i].name +
                              " tex " + (tx == null ? "NONE" : tx.name + " " + tx.width + "x" + tx.height) +
                              " colour " + lm.color);
                }
            }
        }

        /// A third-person character is backlit by definition: the camera sits behind him
        /// and the sun is in front, so without his own lights he is a silhouette for the
        /// whole game. Two short-range lights ride with him - a soft fill on the camera
        /// side and a cool rim from in front - kept tight so the street keeps its grade.
        void BuildAdamLights(GameObject adam)
        {
            GameObject fillGo = new GameObject("AdamFill");
            fillGo.transform.SetParent(adam.transform, false);
            fillGo.transform.localPosition = new Vector3(0f, 2.1f, -2.0f);
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.range = 5.0f;
            fill.intensity = 3.2f;
            fill.color = new Color(1.0f, 0.99f, 0.97f, 1f);
            fill.shadows = LightShadows.None;

            GameObject rimGo = new GameObject("AdamRim");
            rimGo.transform.SetParent(adam.transform, false);
            rimGo.transform.localPosition = new Vector3(0f, 2.35f, 2.1f);
            Light rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Point;
            rim.range = 4.6f;
            rim.intensity = 3.8f;
            rim.color = new Color(0.82f, 0.88f, 1.0f, 1f);
            rim.shadows = LightShadows.None;

            Debug.Log("[TLD] Adam light rig: fill + rim attached.");
        }

        void BuildCamera(GameObject adam)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.06f, 0.08f, 0.13f, 1f);
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 400f;
            cam.allowHDR = true;

            PlayerRig rig = adam.GetComponent<PlayerRig>();
            if (rig != null) rig.AttachCamera(cam);

            // A front portrait, for judging the character's face and hair. Off unless the
            // player is started with -tldPortrait, so the normal build is untouched.
            string[] args = System.Environment.GetCommandLineArgs();
            bool portrait = false;
            for (int i = 0; i < args.Length; i++) if (args[i] == "-tldPortrait") portrait = true;
            if (portrait)
            {
                if (rig != null) rig.enabled = false;
                Vector3 fwd = adam.transform.forward;
                Vector3 head = adam.transform.position + Vector3.up * 1.62f;
                cam.transform.position = head + fwd * 1.9f + Vector3.up * 0.06f;
                cam.transform.LookAt(head);
                cam.fieldOfView = 34f;
                Debug.Log("[TLD] Portrait camera: head at " + head + " camera at " + cam.transform.position);
            }
        }

        void BuildPostFX()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            PostFX fx = cam.gameObject.GetComponent<PostFX>();
            if (fx == null) fx = cam.gameObject.AddComponent<PostFX>();
            fx.exposure = 0.62f;
            fx.contrast = 1.17f;
            fx.saturation = 1.04f;
            fx.bloomIntensity = 0.34f;
            fx.bloomThreshold = 0.86f;
            fx.vignette = 0.42f;
            fx.grain = 0.045f;
            fx.fogStart = 9f;
            fx.fogEnd = 140f;
            fx.fogNearColor = new Color(0.10f, 0.115f, 0.15f, 1f);
            fx.fogFarColor = new Color(0.44f, 0.44f, 0.50f, 1f);
            fx.enabled = true;
        }
    }
}
