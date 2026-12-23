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
            DayVerify.Run();
            ConfigureQuality();
            BuildSun();
            BuildSky();
            BuildStreet();
            // Backdrop.Build();  // off until the street reads on its own
            BuildRoadAndKerbs();
            BuildRoadMarkings();
            BuildCrossing();
            // The distant blocks read as a flat grey band through the gap between the two
            // rows; the painted backdrop does the same job and does not band.
            // BuildDistantSkyline();
            BuildStreetLights();
            // CrowdSpawner, DebrisSpawner and the decals are owned by StreetContent now,
            // which waits for the street and measures the facade line before placing them.
            GameObject adam = BuildAdam();
            AuditAdam(adam);
            // FIXES 1: the probe takes two shots and calls Application.Quit, which killed the
            // game at 101 s - so the night attack at 302 s never once happened in play.
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tldShots") >= 0)
                gameObject.AddComponent<ScreenshotProbe>();
            ProbeRoad();
            BuildCamera(adam);
            BuildPostFX();
            GameObject contentHost = new GameObject("TLD_StreetContent");
            contentHost.AddComponent<StreetContent>().BuildNow();
            ProbeRoadSurface();
            KillStrayEmission();
            NormalizeCrowdMaterials();
            AuditCharacters();
            LogRendererBands();
            ProbeNewBody();
            SpawnTestCar();
            string[] carArgs = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < carArgs.Length; i++)
            {
                if (carArgs[i] != "-tldEnterCar") continue;
                if (adam != null) StartCoroutine(VehicleDemo(adam));
                break;
            }
            gameObject.AddComponent<PerfProbe>();
        }

        void ConfigureQuality()
        {
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowDistance = 90f;
            QualitySettings.shadowCascades = 2;
            QualitySettings.antiAliasing = 4;
            // FIXES 10: more than twenty point lights against the default four pixel lights
            // means most of the street's lamps are per-vertex and flicker as the camera moves.
            // Eight is what this scene can carry without a forward+ renderer.
            QualitySettings.pixelLightCount = 8;
            Application.targetFrameRate = 60;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // ------------------------------------------------------------------
        /// The live sky material and its daylight exposure, so the day clock can take the
        /// sky down to night. Without this the sun sets and the sky stays at noon, which is
        /// why the night frame read as dusk.
        public static Material SkyMaterial;
        public static float SkyBaseExposure = 0.55f;

        void BuildSky()
        {
            // A photographed sky. The HDRI is an equirectangular panorama; the sun light
            // is placed from the same direction as the sun in the panorama, so the shadows
            // and the sky agree. Ambient is sampled from the sky, not from a flat colour.
            Texture2D hdri = Resources.Load<Texture2D>("Sky/daylight");
            Shader hdriShader = Resources.Load<Shader>("Shaders/HDRIsky");
            Shader atmosShader = Resources.Load<Shader>("Shaders/AtmosphericSky");

            Material sky = null;
            bool photographic = false;
            SkyMaterial = null;
            if (hdri != null && hdriShader != null && hdriShader.isSupported)
            {
                sky = new Material(hdriShader);
                sky.SetTexture("_MainTex", hdri);
                sky.SetFloat("_Exposure", 0.55f);
                sky.SetFloat("_Rotation", 0.27f);
                photographic = true;
            }
            else if (atmosShader != null && atmosShader.isSupported)
            {
                sky = new Material(atmosShader);
                sky.SetColor("_SkyTint", new Color(0.52f, 0.60f, 0.78f, 1f));
                sky.SetColor("_GroundColor", new Color(0.24f, 0.23f, 0.22f, 1f));
                sky.SetFloat("_Exposure", 0.72f);
                sky.SetFloat("_SunSize", 0.0012f);
                if (RenderSettings.sun != null)
                {
                    Vector3 toSun = -RenderSettings.sun.transform.forward;
                    sky.SetVector("_SunDir", new Vector4(toSun.x, toSun.y, toSun.z, 0f));
                }
            }

            bool skyOk = false;
            if (sky != null)
            {
                RenderSettings.skybox = sky;
                SkyMaterial = sky;
                SkyBaseExposure = photographic ? 0.55f : 0.72f;
                RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1.15f;
                DynamicGI.UpdateEnvironment();

                // Prove the ambient came out of the sky rather than trusting the call.
                Vector3[] dirs = new Vector3[3];
                dirs[0] = Vector3.up;
                dirs[1] = new Vector3(0.6f, 0.25f, 0.8f).normalized;
                dirs[2] = Vector3.down;
                Color[] cols = new Color[3];
                RenderSettings.ambientProbe.Evaluate(dirs, cols);
                float lum = (cols[0].grayscale + cols[1].grayscale + cols[2].grayscale) / 3f;
                if (lum > 0.02f)
                {
                    skyOk = true;
                    Debug.Log("[TLD] Sky: " + (photographic ? "HDRI panorama" : "atmospheric shader") +
                              ", ambient sampled from it. probe " +
                              cols[0].grayscale.ToString("F3") + "/" + cols[1].grayscale.ToString("F3") +
                              "/" + cols[2].grayscale.ToString("F3"));
                }
                else
                {
                    Debug.LogWarning("[TLD] Sky: ambient probe came back black (" + lum.ToString("F3") + "), using gradient ambient.");
                }
            }

            if (!skyOk)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.58f, 0.66f, 0.80f, 1f);
                RenderSettings.ambientEquatorColor = new Color(0.50f, 0.52f, 0.56f, 1f);
                RenderSettings.ambientGroundColor = new Color(0.26f, 0.25f, 0.24f, 1f);
                RenderSettings.ambientIntensity = 1.15f;
                Debug.LogWarning("[TLD] Sky: no skybox, gradient ambient.");
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0032f;
            RenderSettings.fogColor = new Color(0.63f, 0.69f, 0.77f, 1f);
        }

        void BuildSun()
        {
            GameObject sunGo = new GameObject("Sun");
            // The panorama's own sun sits at 58.7 degrees elevation; it is rotated round
            // to -132 so the light comes across the street and both rows catch direct
            // light. The skybox is rotated by the same amount, so they still agree.
            sunGo.transform.rotation = Quaternion.Euler(52f, -132f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.95f, 0.88f, 1f);
            sun.intensity = 2.0f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1.0f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            RenderSettings.sun = sun;

            // Sky fill from the opposite side, weak and cool: the shaded row keeps its
            // form without a second key light flattening the whole street.
            GameObject fillGo = new GameObject("SkyFill");
            fillGo.transform.rotation = Quaternion.Euler(30f, 19f, 0f);
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.95f, 0.95f, 0.93f, 1f);
            fill.intensity = 0.30f;
            fill.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------
        /// How much wider the street is than the imported model. One number, used by the
        /// street mesh, the road slab, the pavements, the kerbs and the crossing.
        public const float StreetWidthScale = 1.18f;

        /// Where pedestrians cross. One defined place, as he asked.
        public const float CrossingX = -8f;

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
            // The street reads narrow: two rows of buildings 19 m apart with an 11 m road
            // between them. The model is one mesh, so the sides cannot be moved apart on
            // their own; the width axis is scaled instead, which pushes both rows out and
            // deepens each building by the same small factor, which is not visible from the
            // street. Road, pavements and kerbs use the same factor below.
            street.transform.localScale = new Vector3(1f, 1f, StreetWidthScale);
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

            // Photoscanned surfaces instead of one hand-painted texture tinted four ways.
            Material road = PBR.Make("Road", PBR.Asphalt());
            Material walk = PBR.Make("Pavement", PBR.Concrete());

            // road slab
            MakeSlab("RoadSurface", new Vector3(16f, -0.02f, 0f),
                     new Vector3(110f, 0.04f, 11f * StreetWidthScale), road);
            // pavements
            MakeSlab("PavementL", new Vector3(16f, 0.09f, 7.5f * StreetWidthScale),
                     new Vector3(110f, 0.18f, 4f * StreetWidthScale), walk);
            MakeSlab("PavementR", new Vector3(16f, 0.09f, -7.5f * StreetWidthScale),
                     new Vector3(110f, 0.18f, 4f * StreetWidthScale), walk);
            // Kerb stones: a lighter concrete than either the asphalt or the pavement, so
            // the road has a visible edge instead of ending in a shadow line.
            Material kerb = PBR.Make("KerbStone", PBR.Kerb());
            MakeSlab("KerbL", new Vector3(16f, 0.10f, 5.46f * StreetWidthScale), new Vector3(110f, 0.20f, 0.22f), kerb);
            MakeSlab("KerbR", new Vector3(16f, 0.10f, -5.46f * StreetWidthScale), new Vector3(110f, 0.20f, 0.22f), kerb);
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

        /// A zebra crossing at one fixed place, with the paint worn: the bars run with the
        /// road, and pedestrians walk across them. This is the only place in the street where
        /// someone is allowed off the pavement.
        void BuildCrossing()
        {
            Material paint = PBR.Make("CrossingPaint", PBR.Kerb());
            paint.color = new Color(0.72f, 0.71f, 0.66f, 1f);
            float half = 5.5f * StreetWidthScale;
            int bars = 9;
            for (int i = 0; i < bars; i++)
            {
                float z = -half + (i + 0.5f) * (2f * half / bars);
                MakeSlab("CrossingBar" + i, new Vector3(CrossingX, 0.012f, z),
                         new Vector3(3.2f, 0.01f, 0.55f), paint);
            }
            // stop line on each approach, so the crossing reads as part of the road
            MakeSlab("CrossingStopL", new Vector3(CrossingX - 3.4f, 0.012f, half * 0.5f),
                     new Vector3(0.25f, 0.01f, half), paint);
            MakeSlab("CrossingStopR", new Vector3(CrossingX + 3.4f, 0.012f, -half * 0.5f),
                     new Vector3(0.25f, 0.01f, half), paint);
            Debug.Log("[TLD] Crossing built at x " + CrossingX + ", " + bars + " bars, road half width " + half);
        }

        void BuildRoadMarkings()
        {
            Shader std = Shader.Find("Standard");

            // Aged paint is off-white, not white, and it does not hold a shine.
            Material paint = new Material(std);
            paint.name = "RoadPaint";
            paint.color = new Color(0.58f, 0.57f, 0.53f, 1f);
            paint.SetFloat("_Glossiness", 0.12f);
            paint.SetFloat("_Metallic", 0f);

            Material patch = new Material(std);
            patch.name = "AsphaltPatch";
            // A patch has to carry the same asphalt grain as the road. An untextured
            // slab, however dark its colour, reads as a panel lying on the surface.
            Texture2D patchD = Resources.Load<Texture2D>("Textures/asphalt_diff");
            Texture2D patchN = Resources.Load<Texture2D>("Textures/asphalt_nor");
            patch.color = new Color(0.42f, 0.42f, 0.43f, 1f);
            if (patchD != null) { patch.mainTexture = patchD; patch.mainTextureScale = new Vector2(2.4f, 9f); }
            if (patchN != null) { patch.SetTexture("_BumpMap", patchN); patch.EnableKeyword("_NORMALMAP"); }
            patch.SetFloat("_Glossiness", 0.22f);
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
        /// The lamp lights, so the day clock can bring them up at night and leave the
        /// street with pools of light instead of a black void between the shopfronts.
        public static readonly System.Collections.Generic.List<Light> StreetLamps =
            new System.Collections.Generic.List<Light>();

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
                    StreetLamps.Add(l);
                    l.range = 16f;
                    l.intensity = 0.45f;
                    l.color = new Color(1.0f, 0.96f, 0.92f, 1f);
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
                    l.intensity = 0.55f;
                    l.color = new Color(1.0f, 0.93f, 0.86f, 1f);
                    l.shadows = LightShadows.None;
                }
            }
        }

        // ------------------------------------------------------------------
        /// Adam is the figure the player looks at for the whole game, so his slots are dumped
        /// rather than assumed: every renderer, every material, the shader, the texture and
        /// the UV range of the mesh the texture is meant to land on.
        void AuditAdam(GameObject adam)
        {
            if (adam == null) return;
            Renderer[] rs = adam.GetComponentsInChildren<Renderer>(true);
            Debug.Log("[TLD] Adam audit: " + rs.Length + " renderers");
            for (int i = 0; i < rs.Length; i++)
            {
                Renderer r = rs[i];
                Mesh mesh = null;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null) mesh = mf.sharedMesh;
                SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
                if (smr != null) mesh = smr.sharedMesh;

                string meshInfo = "no mesh";
                if (mesh != null)
                {
                    Vector2[] uv = mesh.uv;
                    string uvRange = "NO UVs";
                    if (uv != null && uv.Length > 0)
                    {
                        float minU = 1f, maxU = 0f, minV = 1f, maxV = 0f;
                        for (int k = 0; k < uv.Length; k++)
                        {
                            if (uv[k].x < minU) minU = uv[k].x;
                            if (uv[k].x > maxU) maxU = uv[k].x;
                            if (uv[k].y < minV) minV = uv[k].y;
                            if (uv[k].y > maxV) maxV = uv[k].y;
                        }
                        uvRange = "uv " + minU.ToString("F2") + ".." + maxU.ToString("F2") + " / " +
                                  minV.ToString("F2") + ".." + maxV.ToString("F2");
                    }
                    meshInfo = mesh.vertexCount + " verts, " + mesh.subMeshCount + " submeshes, " + uvRange;
                }

                Material[] mats = r.sharedMaterials;
                Debug.Log("[TLD] Adam renderer " + r.name + " (" + r.GetType().Name + "): " + meshInfo +
                          ", " + mats.Length + " material slots");
                for (int k = 0; k < mats.Length; k++)
                {
                    Material m = mats[k];
                    if (m == null) { Debug.Log("[TLD]   slot " + k + ": NULL"); continue; }
                    string tex = "no texture";
                    if (m.mainTexture != null) tex = m.mainTexture.name + " " + m.mainTexture.width + "x" + m.mainTexture.height;
                    string shader = m.shader == null ? "no shader" : m.shader.name;
                    Debug.Log("[TLD]   slot " + k + ": " + m.name + " shader " + shader + " tex " + tex +
                              " colour " + m.color.ToString("F2") + " keywords " + string.Join(",", m.shaderKeywords));
                }
            }
        }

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

                // The atlas, not flat colour. Adam ships with one 2048 map holding his skin,
                // denim and boots, and his UVs cover it, so the three height bands each keep
                // the map and only tint it. Flat colours here are what made him a pale
                // mannequin: the frame showed a white figure where the player should be.
                Texture2D adamAtlas = Resources.Load<Texture2D>("Textures/adam_basecolor");
                Texture2D adamNormal = Resources.Load<Texture2D>("Textures/adam_normal");

                Material jacket = new Material(std); jacket.name = "Adam_Jacket"; jacket.color = upper;
                Material trousers = new Material(std); trousers.name = "Adam_Trousers"; trousers.color = lower;
                Material skinMat = new Material(std); skinMat.name = "Adam_Skin"; skinMat.color = skin;
                if (adamAtlas != null)
                {
                    jacket.mainTexture = adamAtlas; jacket.color = new Color(0.92f, 0.92f, 0.95f, 1f);
                    trousers.mainTexture = adamAtlas; trousers.color = new Color(0.88f, 0.88f, 0.90f, 1f);
                    skinMat.mainTexture = adamAtlas; skinMat.color = Color.white;
                    if (adamNormal != null)
                    {
                        jacket.SetTexture("_BumpMap", adamNormal); jacket.EnableKeyword("_NORMALMAP");
                        trousers.SetTexture("_BumpMap", adamNormal); trousers.EnableKeyword("_NORMALMAP");
                        skinMat.SetTexture("_BumpMap", adamNormal); skinMat.EnableKeyword("_NORMALMAP");
                    }
                }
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

        /// One realistic CC0 body from the glTF library, stood in the street and dumped slot by
        /// slot, so we know whether a replacement crowd is possible before touching the eight
        /// library bodies. Reports the rig, the clips, every material and every texture.
        void ProbeNewBody()
        {
            GameObject prefab = Resources.Load<GameObject>("PeopleNew/sam_run");
            if (prefab == null)
            {
                Debug.LogWarning("[TLD] probe: PeopleNew/sam_run did not load as a prefab.");
                return;
            }

            GameObject body = Instantiate(prefab) as GameObject;
            body.name = "SamProbe";
            body.transform.position = new Vector3(-24f, 0.2f, 6.2f);
            body.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            SkinnedMeshRenderer[] smrs = body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Renderer[] rends = body.GetComponentsInChildren<Renderer>(true);
            Debug.Log("[TLD] probe Sam: " + rends.Length + " renderers, " + smrs.Length + " skinned");

            int slots = 0;
            for (int i = 0; i < rends.Length; i++)
            {
                Material[] mats = rends[i].sharedMaterials;
                for (int k = 0; k < mats.Length; k++)
                {
                    slots++;
                    Material m = mats[k];
                    if (m == null) { Debug.Log("[TLD]   sam slot NULL"); continue; }
                    string tex = m.mainTexture == null ? "NO TEXTURE"
                        : m.mainTexture.name + " " + m.mainTexture.width + "x" + m.mainTexture.height;
                    Debug.Log("[TLD]   sam slot " + slots + ": " + m.name + " shader " +
                              (m.shader == null ? "none" : m.shader.name) + " tex " + tex);
                }
            }

            if (smrs.Length > 0 && smrs[0].bones != null)
            {
                Transform[] bones = smrs[0].bones;
                Debug.Log("[TLD] probe Sam rig: " + bones.Length + " bones");
                string names = "";
                for (int i = 0; i < bones.Length && i < 60; i++) names += bones[i].name + " ";
                Debug.Log("[TLD] probe Sam bones: " + names);
            }

            Animation anim = body.GetComponentInChildren<Animation>();
            if (anim != null)
            {
                string clips = "";
                foreach (AnimationState st in anim) clips += st.name + " (" + st.length.ToString("F2") + "s) ";
                Debug.Log("[TLD] probe Sam clips: " + clips);
                AnimationState run = anim["run"];
                if (run != null) { run.wrapMode = WrapMode.Loop; anim.Play("run"); }
            }
            else
            {
                Animator an = body.GetComponentInChildren<Animator>();
                Debug.Log("[TLD] probe Sam: no Animation component; Animator " + (an == null ? "none" : "present"));
            }
        }

        /// A cube with the vehicle systems attached, so the car HUD and the enter/drive loop can
        /// be seen on the street before a real car mesh exists. It is a probe, not a car.
        void SpawnTestCar()
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "TestCar";
            cube.transform.position = new Vector3(-24f, 0.55f, 3.2f);
            cube.transform.localScale = new Vector3(1.9f, 1.1f, 4.3f);
            Renderer r = cube.GetComponent<Renderer>();
            if (r != null)
            {
                Material m = new Material(Shader.Find("Standard"));
                m.color = new Color(0.22f, 0.24f, 0.28f, 1f);
                m.SetFloat("_Metallic", 0.82f);
                m.SetFloat("_Glossiness", 0.92f);
                r.sharedMaterial = m;
            }
            try
            {
                VehicleState.Spawn(cube, 76);
                Debug.Log("[TLD] test car spawned with the vehicle systems attached");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[TLD] test car could not attach vehicle systems: " + e.Message);
            }
        }

        /// Walks Adam to the test car and runs the vehicle enter sequence through the real
        /// VehicleEnter coroutines, so the HUD and the driving state can be seen in a capture.
        System.Collections.IEnumerator VehicleDemo(GameObject adam)
        {
            yield return new WaitForSeconds(3f);
            GameObject car = GameObject.Find("TestCar");
            if (car == null) { Debug.Log("[TLD] vehicle demo: no TestCar"); yield break; }
            VehicleEnter ve = car.GetComponent<VehicleEnter>();
            if (ve == null) { Debug.Log("[TLD] vehicle demo: no VehicleEnter on TestCar"); yield break; }

            Vector3 beside = car.transform.position + car.transform.right * 1.6f + Vector3.up * 0.2f;
            adam.transform.position = beside;
            adam.transform.rotation = Quaternion.LookRotation(-car.transform.right, Vector3.up);
            yield return new WaitForSeconds(1.2f);
            yield return StartCoroutine(ve.DemoDrive(adam));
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
        /// Adam used to carry two private point lights - a fill at intensity 5 and a rim at
        /// intensity 6, both parented to his body. That is what he was complaining about: the
        /// player was the only thing on the street lit by its own rig, so he read as glowing
        /// with a halo while the crowd sat in the scene's light. He is lit by the street now,
        /// like everyone else. The camera key below stays, much weaker, only so his face is
        /// not black when the sun is behind him.
        void BuildAdamLights(GameObject adam)
        {
            Debug.Log("[TLD] Adam light rig: removed. He is lit by the scene only.");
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

            // A key light riding on the camera. Adam is the one thing the camera always
            // points at, and a rig bolted to his body cannot promise he is lit from the
            // side the camera sees. This one can, at any sun angle and in any shadow.
            GameObject keyGo = new GameObject("CameraKey");
            keyGo.transform.SetParent(cam.transform, false);
            keyGo.transform.localPosition = new Vector3(0.25f, 0.1f, 0.1f);
            Light key = keyGo.AddComponent<Light>();
            key.type = LightType.Spot;
            // Narrow and short. At 70 degrees and 7 m it was lighting the whole crowd in
            // front of the camera, which at night turned the nearest people into white
            // silhouettes brighter than the street. This reaches Adam and little else.
            key.spotAngle = 30f;
            key.innerSpotAngle = 14f;
            key.range = 4.5f;
            key.intensity = 0.45f;
            key.color = new Color(1.0f, 0.98f, 0.95f, 1f);
            key.shadows = LightShadows.None;
            key.renderMode = LightRenderMode.ForcePixel;

            // A front portrait, for judging the character's face and hair. Off unless the
            // player is started with -tldPortrait, so the normal build is untouched.
            string[] args = System.Environment.GetCommandLineArgs();
            bool portrait = false;
            bool inside = false;
            bool photos = false;
            bool cross = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-tldPortrait") portrait = true;
                if (args[i] == "-tldInside") inside = true;
                if (args[i] == "-tldPhotos") photos = true;
                if (args[i] == "-tldCross") { cross = true; CrowdSpawner.ForceCrossing = true; }
            }
            if (inside)
            {
                if (rig != null) rig.enabled = false;
                // Inside the home, looking at the room from the doorway.
                // Stand just inside the door and look diagonally into the room, not at the
                // window - looking down +Z put the camera straight at the window, which is
                // why the interior still showed sky.
                Vector3 eye = new Vector3(-22.4f, 1.60f, StreetContent.WallZPlus + 1.1f);
                cam.transform.position = eye;
                cam.transform.LookAt(new Vector3(-18.6f, 1.05f, StreetContent.WallZPlus + 3.6f));
                cam.fieldOfView = 62f;
                Debug.Log("[TLD] Interior camera at " + eye);
            }
            if (cross)
            {
                if (rig != null) rig.enabled = false;
                // Stand on the pavement short of the crossing and look along it, so the bars
                // and the people using them are in one frame.
                // On the pavement at the crossing, looking down the bars across the road.
                Vector3 eye = new Vector3(CrossingX - 5.5f, 2.75f, 4.6f);
                cam.transform.position = eye;
                cam.transform.LookAt(new Vector3(CrossingX + 0.5f, 0.0f, -1.6f));
                cam.fieldOfView = 55f;
                Debug.Log("[TLD] Crossing camera at " + eye);
            }
            if (photos)
            {
                if (rig != null) rig.enabled = false;
                // Stand in the room and face the photo wall, for judging the Home Story props.
                Vector3 target = new Vector3(-22.58f, 1.50f, StreetContent.WallZPlus + 2.39f);
                Vector3 eye = new Vector3(-21.00f, 1.58f, StreetContent.WallZPlus + 2.39f);
                cam.transform.position = eye;
                cam.transform.LookAt(target);
                cam.fieldOfView = 55f;
                Debug.Log("[TLD] Photo wall camera at " + eye);
            }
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
            cam.allowMSAA = true;

            PostFX fx = cam.gameObject.GetComponent<PostFX>();
            if (fx == null) fx = cam.gameObject.AddComponent<PostFX>();
            // Physical exposure in EV, ACES in the shader. 13 EV is the daylight calibration
            // the tonemapper is normalised around; exposureCalibration absorbs the fact
            // that the sun here is intensity 3.6 rather than 100,000 lux.
            fx.exposureEV = 13f;
            fx.exposureCalibration = 0.56f;
            fx.contrast = 1.12f;
            fx.saturation = 1.05f;
            fx.bloomIntensity = 0.30f;
            fx.bloomThreshold = 0.92f;
            fx.vignette = 0.26f;
            fx.grain = 0.018f;
            fx.shadowTint = new Color(0.94f, 0.97f, 1.05f, 1f);
            fx.highlightTint = new Color(1.04f, 1.00f, 0.97f, 1f);
            fx.fogStart = 12f;
            fx.fogEnd = 160f;
            fx.fogNearColor = new Color(0.40f, 0.45f, 0.52f, 1f);
            fx.fogFarColor = new Color(0.66f, 0.71f, 0.78f, 1f);
            fx.enabled = true;
        }

        // ------------------------------------------------------------------
        /// Census of everything lying on the carriageway: a stray quad floating over the
        /// road is impossible to identify from a screenshot, so name the objects and their
        /// heights instead of guessing.
        void ProbeRoadSurface()
        {
            Renderer[] all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            int n = 0;
            for (int i = 0; i < all.Length && n < 60; i++)
            {
                Renderer r = all[i];
                if (r == null) continue;
                Bounds b = r.bounds;
                if (Mathf.Abs(b.center.z) > 6.0f) continue;
                if (b.center.y > 1.2f) continue;
                if (b.size.y > 1.0f) continue;
                Material m = r.sharedMaterial;
                Debug.Log("[TLD] road-surface object: " + r.name +
                          " pos " + r.transform.position.ToString("F2") +
                          " size " + b.size.ToString("F2") +
                          " mat " + (m == null ? "none" : m.name) +
                          " tex " + (m == null || m.mainTexture == null ? "none" : m.mainTexture.name));
                n++;
            }
            Debug.Log("[TLD] road-surface census: " + n + " objects at or below 1.2 m over the carriageway.");
        }


        // ------------------------------------------------------------------
        /// Renderer counts by distance band, logged the moment the street is built. The
        /// software renderer in the capture box cannot produce a frame-time distribution,
        /// but the counts are the number the gameplay pass actually needs to see.
        void LogRendererBands()
        {
            Camera cam = Camera.main;
            Vector3 eye = cam != null ? cam.transform.position : Vector3.zero;
            Renderer[] rends = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            int b0 = 0, b1 = 0, b2 = 0, b3 = 0, casters = 0, skinned = 0;
            long verts = 0;
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(eye, r.bounds.center);
                if (d <= 15f) b0++;
                else if (d <= 40f) b1++;
                else if (d <= 90f) b2++;
                else b3++;
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) casters++;
                if (r is SkinnedMeshRenderer) skinned++;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) verts += mf.sharedMesh.vertexCount;
            }
            Debug.Log("[TLD] renderers: total " + rends.Length +
                      " | 0-15m " + b0 + " | 15-40m " + b1 + " | 40-90m " + b2 + " | 90m+ " + b3 +
                      " | skinned " + skinned + " | shadow casters " + casters +
                      " | mesh vertices " + verts);
        }


        // ------------------------------------------------------------------
        /// A crowd instance was rendering brighter than anything else in the frame. Nothing
        /// in the crowd sets emission, so this looks for whatever does and turns it off,
        /// naming it in the log so the cause is known rather than guessed at.
        void KillStrayEmission()
        {
            Renderer[] all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            int killed = 0;
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++)
                {
                    Material m = mats[k];
                    if (m == null) continue;
                    bool emissive = m.IsKeywordEnabled("_EMISSION");
                    if (!emissive) continue;
                    string n = r.name.ToLowerInvariant();
                    string mn = m.name.ToLowerInvariant();
                    if (mn.Contains("shopglow") || mn.Contains("winglow")) continue;   // the lit shop windows
                    Debug.LogWarning("[TLD] stray emission on " + r.name + " material " + m.name +
                                     " colour " + m.GetColor("_EmissionColor"));
                    m.DisableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Color.black);
                    m.globalIlluminationFlags = UnityEngine.MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                    killed++;
                }
            }
            Debug.Log("[TLD] stray emission cleared on " + killed + " material slots.");
        }


        // ------------------------------------------------------------------
        /// The crowd bodies come from a character library, and their materials arrive with
        /// whatever the exporter left on them - some carry emission, some come in on an
        /// unlit shader, and both render as white figures standing in a night street. This
        /// puts every crowd material on Standard with the same texture and colour, and no
        /// emission, so a person is lit by the street like everything else.
        /// A muted street palette by material name. Nothing bright: a white or saturated shirt
        /// is the loudest thing on a grey street and reads as a mistake, which is what the
        /// library's own greys were doing in reverse.
        static bool CrowdClothColour(string materialName, out Color colour)
        {
            string n = materialName.ToLowerInvariant();
            colour = Color.white;
            if (n.Contains("face")) return false;              // scanned face, keep it
            if (n.Contains("hair") || n.Contains("skin")) return false;
            if (n.Contains("hivis") || n.Contains("hat_yellow")) { colour = new Color(0.72f, 0.58f, 0.10f, 1f); return true; }
            if (n.Contains("hat")) { colour = new Color(0.16f, 0.16f, 0.18f, 1f); return true; }
            if (n.Contains("denim") || n.Contains("jean")) { colour = new Color(0.20f, 0.24f, 0.34f, 1f); return true; }
            if (n.Contains("cargo") || n.Contains("trouser") || n.Contains("pant")) { colour = new Color(0.26f, 0.24f, 0.21f, 1f); return true; }
            if (n.Contains("sole")) { colour = new Color(0.10f, 0.10f, 0.11f, 1f); return true; }
            if (n.Contains("sneaker") || n.Contains("shoe") || n.Contains("leather") || n.Contains("boot"))
            { colour = new Color(0.14f, 0.13f, 0.13f, 1f); return true; }
            if (n.Contains("tee") || n.Contains("shirt") || n.Contains("top") || n.Contains("jacket") || n.Contains("coat"))
            {
                // a small rotation of muted cloth colours, picked by the name so a body keeps
                // the same shirt every time it is spawned
                int h = 0;
                for (int i = 0; i < materialName.Length; i++) h = (h * 31 + materialName[i]) & 0x7fffffff;
                Color[] cloth =
                {
                    new Color(0.30f, 0.33f, 0.40f, 1f),
                    new Color(0.42f, 0.28f, 0.24f, 1f),
                    new Color(0.24f, 0.30f, 0.26f, 1f),
                    new Color(0.36f, 0.34f, 0.30f, 1f),
                    new Color(0.22f, 0.24f, 0.28f, 1f)
                };
                colour = cloth[h % cloth.Length];
                return true;
            }
            if (n.Contains("strap") || n.Contains("steel")) { colour = new Color(0.18f, 0.18f, 0.20f, 1f); return true; }
            return false;
        }

        void NormalizeCrowdMaterials()
        {
            Shader std = Shader.Find("Standard");
            if (std == null) return;
            int fixedCount = 0;
            int instanced = 0;
            Renderer[] all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                // By component, not by name: the root is a CrowdManager and the name check
                // never matched, which is why the crowd was never actually normalised.
                if (r.GetComponentInParent<CrowdManager>() == null) continue;
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int k = 0; k < mats.Length; k++)
                {
                    Material m = mats[k];
                    if (m == null) continue;
                    // Instancing is the only way the same body drawn twenty times costs one
                    // batch instead of nine: the crowd shares 144 materials across 202 bodies,
                    // and every one of those material slots was its own draw call.
                    if (!m.enableInstancing)
                    {
                        m.enableInstancing = true;
                        instanced++;
                    }
                    bool unlit = m.shader == null || !m.shader.name.StartsWith("Standard");
                    bool emissive = m.IsKeywordEnabled("_EMISSION");
                    if (!unlit && !emissive) continue;
                    Material n = new Material(std);
                    n.name = m.name + "_std";
                    n.mainTexture = m.mainTexture;
                    n.color = m.color;
                    n.SetFloat("_Glossiness", 0.25f);
                    n.SetFloat("_Metallic", 0f);
                    n.DisableKeyword("_EMISSION");
                    n.enableInstancing = true;
                    instanced++;
                    mats[k] = n;
                    changed = true;
                    fixedCount++;
                    Debug.Log("[TLD] crowd material normalised: " + m.name + " was on " +
                              (m.shader == null ? "no shader" : m.shader.name));
                }
                if (changed) r.sharedMaterials = mats;
            }
            Debug.Log("[TLD] crowd materials set to instanced: " + instanced);

            // The library bodies arrive with most slots carrying a colour and no texture, and
            // those colours sit in a narrow grey band, which is why the crowd reads as pale
            // mannequins. Give the cloth a real street palette by slot name. Faces keep their
            // scanned texture and are not touched.
            int recoloured = 0;
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r.GetComponentInParent<CrowdManager>() == null) continue;
                if (r.GetComponentInParent<Resident>() != null) continue;
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int k = 0; k < mats.Length; k++)
                {
                    Material m = mats[k];
                    if (m == null) continue;
                    Color c;
                    if (!CrowdClothColour(m.name, out c)) continue;
                    m.color = c;
                    changed = true;
                    recoloured++;
                }
                if (changed) r.sharedMaterials = mats;
            }
            Debug.Log("[TLD] crowd cloth recoloured on " + recoloured + " slots");

            // Hair and skin are the two that decide whether a crowd reads as people, so they
            // get their own pass rather than falling through the cloth palette.
            int hairSkin = 0;
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r.GetComponentInParent<CrowdManager>() == null) continue;
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int k = 0; k < mats.Length; k++)
                {
                    Material m = mats[k];
                    if (m == null) continue;
                    string n = m.name.ToLowerInvariant();
                    if (n.Contains("hair"))
                    {
                        m.color = new Color(0.10f, 0.08f, 0.07f, 1f);
                        changed = true; hairSkin++;
                    }
                    else if (n.Contains("skin") && m.mainTexture == null)
                    {
                        m.color = new Color(0.55f, 0.40f, 0.31f, 1f);
                        changed = true; hairSkin++;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
            Debug.Log("[TLD] crowd hair and skin set on " + hairSkin + " slots");
            // The far-LOD bodies are single-material meshes converted from the library
            // characters, and their texture does not survive that conversion: they render
            // as pure white, which at night reads as glowing people in the street. Give
            // them a mid grey so they read as silhouettes at distance, and say so.
            int farFixed = 0;
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r is SkinnedMeshRenderer) continue;
                // By component, not by name: the root is a CrowdManager and the name check
                // never matched, which is why the crowd was never actually normalised.
                if (r.GetComponentInParent<CrowdManager>() == null) continue;
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int k = 0; k < mats.Length; k++)
                {
                    Material m = mats[k];
                    if (m == null) continue;
                    bool noTexture = m.mainTexture == null;
                    bool white = m.color.r > 0.85f && m.color.g > 0.85f && m.color.b > 0.85f;
                    // Blunt on purpose: a crowd body that renders white at night is worse
                    // than one that renders as a grey silhouette, so any crowd mesh that is
                    // not a skinned near-band character gets a mid grey.
                    if (true)
                    {
                        Debug.Log("[TLD] far crowd body " + r.name + ": material " + m.name +
                                  " shader " + (m.shader == null ? "none" : m.shader.name) +
                                  " texture " + (m.mainTexture == null ? "NONE" : m.mainTexture.name));
                        m.color = noTexture
                            ? new Color(0.34f, 0.33f, 0.32f, 1f)
                            : new Color(Mathf.Min(1f, m.color.r * 0.55f), Mathf.Min(1f, m.color.g * 0.55f), Mathf.Min(1f, m.color.b * 0.55f), 1f);
                        changed = true;
                        farFixed++;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
            Debug.Log("[TLD] far crowd bodies adjusted: " + farFixed + " slots.");

            Debug.Log("[TLD] crowd materials normalised: " + fixedCount + " slots across " + all.Length + " renderers scanned.");
        }


        // ------------------------------------------------------------------
        /// Dumps every character renderer - the crowd and the Resident - with its material,
        /// shader, texture and colour, and forces anything that would render as an untextured
        /// white body to a mid grey. Written after three passes of guessing which character
        /// was the white one; this names them instead.
        void AuditCharacters()
        {
            Renderer[] all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            int white = 0, seen = 0, repaired = 0;
            // Tried restoring each body's atlas on every slot. It made the crowd paler,
            // not more correct: the slots do not all sample the same atlas region, so the
            // repair painted skin texture over clothing. The grey fallback below stays.
            Debug.Log("[TLD] crowd atlas repair skipped (it painted skin over clothing).");
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null) continue;
                bool isResident = r.name.ToLowerInvariant().Contains("resident") ||
                                  (r.transform.root != null && r.transform.root.name.ToLowerInvariant().Contains("resident"));
                bool isCrowd = r.GetComponentInParent<CrowdManager>() != null;
                if (!isResident && !isCrowd) continue;

                Material[] mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++)
                {
                    Material m = mats[k];
                    if (m == null) continue;
                    seen++;
                    Texture tex = m.mainTexture;
                    Debug.Log("[TLD] character " + (isResident ? "RESIDENT " : "crowd ") + r.name +
                              " [" + (r is SkinnedMeshRenderer ? "skinned" : "mesh") + "] mat " + m.name +
                              " shader " + (m.shader == null ? "none" : m.shader.name) +
                              " tex " + (tex == null ? "NONE" : tex.name) +
                              " colour " + m.color.ToString("F2"));

                    bool noTexture = tex == null;
                    bool nearWhite = m.color.r > 0.8f && m.color.g > 0.8f && m.color.b > 0.8f;
                    if (noTexture && nearWhite)
                    {
                        m.color = new Color(0.34f, 0.33f, 0.32f, 1f);
                        white++;
                    }
                }
            }
            Debug.Log("[TLD] character audit: " + seen + " material slots across the crowd and the Resident, " +
                      white + " forced to grey.");
        }

    }
}
