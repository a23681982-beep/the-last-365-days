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
            // Backdrops are off: the HDRI sky and the fog already carry the horizon, and the
            // painted quads were standing between the camera and the street. They come back
            // when the street reads on its own and they can be placed at the world edge.
            // Backdrop.Build();
            BuildRoadAndKerbs();
            BuildStreetLights();
            GameObject adam = BuildAdam();
            BuildCamera(adam);
            BuildPostFX();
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
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0045f;
            RenderSettings.fogColor = HorizonColor;

            Texture2D skyTex = Resources.Load<Texture2D>("Sky/dusk");
            Shader skyShader = Shader.Find("TLD/SkyDusk");
            if (skyTex != null && skyShader != null && skyShader.isSupported)
            {
                Material sky = new Material(skyShader);
                sky.SetTexture("_MainTex", skyTex);
                sky.SetFloat("_Exposure", 1.25f);
                sky.SetColor("_Tint", new Color(1f, 1f, 1f, 1f));
                sky.SetColor("_HorizonColor", HorizonColor);
                if (RenderSettings.sun != null)
                {
                    Vector3 toSun = -RenderSettings.sun.transform.forward;
                    sky.SetVector("_SunDir", new Vector4(toSun.x, toSun.y, toSun.z, 0f));
                    sky.SetColor("_SunColor", new Color(1.0f, 0.60f, 0.30f, 1f));
                    sky.SetFloat("_SunPower", 7f);
                    sky.SetFloat("_SunSize", 0.9994f);
                }
                RenderSettings.skybox = sky;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1.15f;
                DynamicGI.UpdateEnvironment();
                Debug.Log("[TLD] Sky: HDRI skybox active.");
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
            sunGo.transform.rotation = Quaternion.Euler(6f, 104f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.70f, 0.45f, 1f);
            sun.intensity = 2.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.4f;
            RenderSettings.sun = sun;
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

            // Street.fbx arrives lying on its side: the exporter left the corridor's
            // length on X but its width on Y and its height on Z, and the joined mesh
            // carries a baked offset from the object origin it was joined into.
            // These two lines are measured, not guessed: with them the corridor runs
            // along X from -39.6 to +39.6, the road surface sits at y=0 and the street
            // is centred on z=0.
            street.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            street.transform.position = new Vector3(32.05f, 4.51f, 16.5f);
            street.isStatic = true;

            Renderer[] rends = street.GetComponentsInChildren<Renderer>();
            MeshCollider mc = street.AddComponent<MeshCollider>();
            MeshFilter mf = (rends.Length > 0 && rends[0] != null) ? rends[0].GetComponent<MeshFilter>() : null;
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable)
            {
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
            }
            else
            {
                // The importer may mark the mesh non-readable, in which case a
                // MeshCollider cannot be built from it. The road slab carries its own
                // collider, so the player still stands on something.
                Destroy(mc);
                Debug.LogWarning("[TLD] Street mesh is not readable; relying on the road collider for the ground.");
            }
            ApplyStreetMaterials(rends);

            Renderer[] all = street.GetComponentsInChildren<Renderer>(true);
            Bounds b = new Bounds(street.transform.position, Vector3.zero);
            int tris = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (i == 0) b = all[i].bounds;
                else b.Encapsulate(all[i].bounds);
                MeshFilter f = all[i].GetComponent<MeshFilter>();
                if (f != null && f.sharedMesh != null) tris += f.sharedMesh.triangles.Length / 3;
            }
            Debug.Log("[TLD] Street placed at " + street.transform.position + " renderers " + all.Length +
                      " triangles " + tris + " bounds centre " + b.center + " size " + b.size);
            // Probe the model to find where the walkable road actually is, rather than
            // guessing a spawn point inside a 79 x 19 x 47 m box of geometry.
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

            for (int i = 0; i < all.Length; i++)
            {
                MeshFilter f = all[i].GetComponent<MeshFilter>();
                int verts = f != null && f.sharedMesh != null ? f.sharedMesh.vertexCount : -1;
                string matNames = "";
                Material[] ms = all[i].sharedMaterials;
                for (int k = 0; k < ms.Length; k++) matNames += (ms[k] != null ? ms[k].name + "/" + (ms[k].shader != null ? ms[k].shader.name : "noshader") : "null") + " ";
                Debug.Log("[TLD] Street renderer " + i + " '" + all[i].name + "' verts " + verts +
                          " bounds " + all[i].bounds.size + " mats " + matNames);
            }
        }

        /// Assigns a real material to every renderer on the character. The FBX's imported
        /// materials do not survive into a player build reliably, and an unresolved material
        /// renders as flat white under the bloom, which is what the first frame showed.
        void DressCharacter(GameObject adam)
        {
            Shader std = Shader.Find("Standard");
            if (std == null) std = Shader.Find("Sprites/Default");
            Renderer[] rends = adam.GetComponentsInChildren<Renderer>(true);
            Debug.Log("[TLD] Character renderers: " + rends.Length + " shader " + (std != null ? std.name : "NONE"));
            for (int i = 0; i < rends.Length; i++)
            {
                Material[] mats = rends[i].sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    string srcShader = src != null && src.shader != null ? src.shader.name : "null";
                    Texture tex = src != null ? src.mainTexture : null;
                    Color c = new Color(0.52f, 0.44f, 0.38f, 1f);
                    if (src != null && src.HasProperty("_Color"))
                    {
                        Color sc = src.color;
                        if (sc.maxColorComponent < 0.95f) c = sc;
                    }
                    Material dst = new Material(std != null ? std : Shader.Find("Sprites/Default"));
                    dst.name = src != null ? src.name : "Adam_" + i + "_" + m;
                    if (tex != null) dst.mainTexture = tex;
                    if (dst.HasProperty("_Color")) dst.SetColor("_Color", c);
                    if (dst.HasProperty("_Glossiness")) dst.SetFloat("_Glossiness", 0.15f);
                    mats[m] = dst;
                    Debug.Log("[TLD] Char mat " + i + "." + m + " from shader " + srcShader +
                              " tex " + (tex != null ? tex.name : "none"));
                }
                rends[i].sharedMaterials = mats;
            }
        }

        void ApplyStreetMaterials(Renderer[] rends)
        {
            Shader std = Shader.Find("Standard");
            if (std == null) return;

            Texture2D plasterD = Resources.Load<Texture2D>("Textures/facade_plaster_diff");
            Texture2D plasterN = Resources.Load<Texture2D>("Textures/facade_plaster_nor");
            Texture2D trimD = Resources.Load<Texture2D>("Textures/facade_trim_diff");
            Texture2D trimN = Resources.Load<Texture2D>("Textures/facade_trim_nor");

            for (int i = 0; i < rends.Length; i++)
            {
                Material[] mats = rends[i].sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (src == null) continue;
                    string n = src.name.ToLowerInvariant();

                    if (n.Contains("shopglow") || n.Contains("winglow"))
                    {
                        Material glow = new Material(std);
                        glow.name = src.name;
                        Color c = n.Contains("shopglow")
                            ? new Color(1.00f, 0.63f, 0.32f, 1f)
                            : new Color(1.00f, 0.74f, 0.45f, 1f);
                        glow.color = c * 0.35f;
                        glow.EnableKeyword("_EMISSION");
                        glow.SetColor("_EmissionColor", c * 2.2f);
                        glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                        glow.SetFloat("_Glossiness", 0.1f);
                        mats[m] = glow;
                        continue;
                    }

                    Material dst = new Material(std);
                    dst.name = src.name;

                    // The street FBX carries one material per facade tint, so the two
                    // sides of the street are not the same colour. Match by name.
                    Color tint = new Color(0.95f, 0.93f, 0.90f, 1f);
                    if (n.Contains("facade_pale")) tint = new Color(0.86f, 0.88f, 0.92f, 1f);
                    else if (n.Contains("facade_brick")) tint = new Color(1.00f, 0.88f, 0.79f, 1f);
                    else if (n.Contains("facade_dark")) tint = new Color(0.62f, 0.64f, 0.70f, 1f);
                    else if (n.Contains("trim_stone")) tint = new Color(0.88f, 0.89f, 0.92f, 1f);
                    else if (n.Contains("trim_dark")) tint = new Color(0.52f, 0.53f, 0.58f, 1f);

                    bool isWall = n.Contains("facade") || n.Contains("plaster");
                    bool isTrim = n.Contains("trim") || n.Contains("objects");
                    if (isWall && plasterD != null)
                    {
                        dst.color = tint;
                        dst.mainTexture = plasterD;
                        if (plasterN != null) { dst.SetTexture("_BumpMap", plasterN); dst.EnableKeyword("_NORMALMAP"); }
                        dst.SetFloat("_Glossiness", 0.16f);
                    }
                    else if (isTrim && trimD != null)
                    {
                        dst.color = tint;
                        dst.mainTexture = trimD;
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
            road.color = new Color(0.16f, 0.16f, 0.17f, 1f);
            if (asphaltD != null) road.mainTexture = asphaltD;
            if (asphaltN != null) { road.SetTexture("_BumpMap", asphaltN); road.EnableKeyword("_NORMALMAP"); }
            road.SetFloat("_Glossiness", 0.78f);
            road.SetFloat("_Metallic", 0.05f);
            if (asphaltD != null) road.mainTextureScale = new Vector2(10f, 46f);

            Material walk = new Material(std);
            walk.name = "Pavement";
            walk.color = new Color(0.42f, 0.42f, 0.43f, 1f);
            if (concreteD != null) walk.mainTexture = concreteD;
            if (concreteN != null) { walk.SetTexture("_BumpMap", concreteN); walk.EnableKeyword("_NORMALMAP"); }
            walk.SetFloat("_Glossiness", 0.45f);
            if (concreteD != null) walk.mainTextureScale = new Vector2(6f, 40f);

            // road slab
            MakeSlab("RoadSurface", new Vector3(0f, -0.02f, 0f), new Vector3(78f, 0.04f, 11f), road);
            // pavements
            MakeSlab("PavementL", new Vector3(0f, 0.09f, 7.5f), new Vector3(78f, 0.18f, 4f), walk);
            MakeSlab("PavementR", new Vector3(0f, 0.09f, -7.5f), new Vector3(78f, 0.18f, 4f), walk);
            // kerb faces
            MakeSlab("KerbL", new Vector3(0f, 0.09f, 5.5f), new Vector3(78f, 0.18f, 0.12f), walk);
            MakeSlab("KerbR", new Vector3(0f, 0.09f, -5.5f), new Vector3(78f, 0.18f, 0.12f), walk);
        }

        void MakeSlab(string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = size;
            // The road and the pavements keep their box collider: they are the floor
            // the character actually stands on, and they do not depend on the street
            // mesh being readable.
            Collider c = go.GetComponent<Collider>();
            if (c != null && name != "RoadSurface" && !name.StartsWith("Pavement"))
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
                    l.intensity = 3.2f;
                    l.color = new Color(1.0f, 0.72f, 0.42f, 1f);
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
                    l.color = new Color(1.0f, 0.66f, 0.36f, 1f);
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
            adam.transform.position = new Vector3(-26f, 0.2f, 16.5f);
            adam.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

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
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 400f;
            cam.allowHDR = true;

            PlayerRig rig = adam.GetComponent<PlayerRig>();
            if (rig != null) rig.AttachCamera(cam);
            Debug.Log("[TLD] Camera at " + cam.transform.position + " rotation " + cam.transform.eulerAngles +
                      " fov " + cam.fieldOfView + " skybox " + (cam.clearFlags == CameraClearFlags.Skybox));
        }

        void BuildPostFX()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            PostFX fx = cam.gameObject.GetComponent<PostFX>();
            if (fx == null) fx = cam.gameObject.AddComponent<PostFX>();
            fx.exposure = 0.82f;
            fx.contrast = 1.22f;
            fx.saturation = 0.94f;
            fx.bloomIntensity = 0.45f;
            fx.bloomThreshold = 0.88f;
            fx.vignette = 0.55f;
            fx.grain = 0.045f;
            fx.fogStart = 7f;
            fx.fogEnd = 155f;
            fx.fogNearColor = new Color(0.10f, 0.115f, 0.15f, 1f);
            fx.fogFarColor = HorizonColor;
            fx.enabled = true;
        }
    }
}
