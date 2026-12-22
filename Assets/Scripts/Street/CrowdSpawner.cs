using System.Collections.Generic;
using UnityEngine;

namespace TLD
{
    /// Two hundred people on the street, from twelve base bodies that differ in height,
    /// build, clothing shell and hair. Roles are weighted so the street is a place, not a
    /// procession: about two thirds move, the rest stand, talk, sit, wait or crouch.
    ///
    /// Cost is controlled by three bands, not by lowering the count: full skinned body with
    /// animation inside NearBand, a static low-poly body from NearBand to FarBand, nothing
    /// beyond. The band check is spread over frames, and nothing in the loop allocates.
    public class CrowdSpawner : MonoBehaviour
    {
        public const int Count = 200;
        public const float NearBand = 15f;
        public const float FarBand = 80f;

        // roles
        public const int Walker = 0;
        public const int Hurry = 1;
        public const int Talker = 2;
        public const int Phone = 3;
        public const int Seated = 4;
        public const int Bin = 5;
        public const int Waiting = 6;

        static readonly Color[] SkinTones =
        {
            new Color(0.96f, 0.80f, 0.68f, 1f),
            new Color(0.85f, 0.66f, 0.52f, 1f),
            new Color(0.72f, 0.53f, 0.40f, 1f),
            new Color(0.58f, 0.41f, 0.30f, 1f),
            new Color(0.44f, 0.31f, 0.23f, 1f),
            new Color(0.90f, 0.74f, 0.60f, 1f)
        };

        static readonly Color[] Clothing =
        {
            new Color(0.16f, 0.17f, 0.20f, 1f),
            new Color(0.28f, 0.30f, 0.34f, 1f),
            new Color(0.42f, 0.26f, 0.20f, 1f),
            new Color(0.55f, 0.50f, 0.42f, 1f),
            new Color(0.22f, 0.28f, 0.24f, 1f),
            new Color(0.34f, 0.22f, 0.28f, 1f),
            new Color(0.62f, 0.60f, 0.56f, 1f),
            new Color(0.20f, 0.24f, 0.32f, 1f),
            new Color(0.48f, 0.40f, 0.24f, 1f),
            new Color(0.70f, 0.68f, 0.64f, 1f)
        };

        static readonly Color[] HairTones =
        {
            new Color(0.09f, 0.07f, 0.06f, 1f),
            new Color(0.18f, 0.13f, 0.10f, 1f),
            new Color(0.33f, 0.22f, 0.14f, 1f),
            new Color(0.52f, 0.40f, 0.26f, 1f),
            new Color(0.68f, 0.62f, 0.55f, 1f),
            new Color(0.25f, 0.25f, 0.26f, 1f)
        };

        public static void Build()
        {
            GameObject[] near = Resources.LoadAll<GameObject>("Crowd");
            GameObject[] far = Resources.LoadAll<GameObject>("CrowdFar");
            if (near == null || near.Length == 0)
            {
                Debug.LogWarning("[TLD] No crowd bodies in Resources/Crowd; the street stays empty.");
                return;
            }

            Material[] skin = SkinPalette();
            Material[] cloth = ClothPalette();
            Material[] hairMat = Palette("Hair", HairTones, 0.55f);
            Material body = BodyMaterial();

            GameObject root = new GameObject("Crowd");
            CrowdManager mgr = root.AddComponent<CrowdManager>();
            mgr.Init(Count);

            // pre-pick the body for each instance, and only keep the clips of the bodies in use
            var clipsByBody = new Dictionary<int, AnimationClip[]>();

            for (int i = 0; i < Count; i++)
            {
                int bi = i % near.Length;
                GameObject nearPrefab = near[bi];
                if (nearPrefab == null) continue;
                GameObject farPrefab = (far != null && far.Length > bi) ? far[bi] : null;

                GameObject go = Instantiate(nearPrefab) as GameObject;
                if (go == null) continue;
                go.name = "Person" + i;
                go.transform.SetParent(root.transform, false);

                GameObject goFar = null;
                if (farPrefab != null)
                {
                    goFar = Instantiate(farPrefab) as GameObject;
                    if (goFar != null)
                    {
                        goFar.name = "PersonFar" + i;
                        goFar.transform.SetParent(root.transform, false);
                        goFar.SetActive(false);
                    }
                }

                Material skinM = skin[i % skin.Length];
                Material clothM = cloth[(i * 7 + 3) % cloth.Length];
                Material hairM = hairMat[(i * 5 + 1) % hairMat.Length];

                ApplyMaterials(go, body, skinM, clothM, hairM);
                if (goFar != null) ApplyMaterials(goFar, body, skinM, clothM, hairM);

                mgr.SetBody(i, go, goFar);
                Place(mgr, i, go, goFar, go.transform, nearPrefab.name, clipsByBody, bi);
            }

            Debug.Log("[TLD] Crowd: " + Count + " people from " + near.Length + " bodies. Near band " + NearBand + " m, far band " + FarBand + " m.");
        }

        // ------------------------------------------------------------------ placement
        static void Place(CrowdManager mgr, int i, GameObject go, GameObject goFar, Transform t,
                          string bodyName, Dictionary<int, AnimationClip[]> cache, int bodyIndex)
        {
            int role = PickRole();
            bool onRoad = false;
            float x, z;
            int dir = 1;

            // most of the street is in front of Adam, who starts at x = -26 facing +x
            bool nearField = Random.value < 0.72f;
            x = nearField ? Random.Range(-34f, 6f) : Random.Range(6f, 58f);

            switch (role)
            {
                case Walker:
                case Hurry:
                    onRoad = false;
                    z = (Random.value < 0.5f ? 7.35f : -7.35f) + Random.Range(-0.6f, 0.6f);
                    dir = Random.value < 0.5f ? 1 : -1;
                    break;
                case Talker:
                    z = (Random.value < 0.5f ? 7.1f : -7.1f) + Random.Range(-0.3f, 0.3f);
                    break;
                case Phone:
                    z = (Random.value < 0.5f ? 8.2f : -8.2f) + Random.Range(-0.4f, 0.4f);
                    break;
                case Seated:
                    z = (Random.value < 0.5f ? 8.55f : -8.55f);
                    break;
                case Bin:
                    z = (Random.value < 0.5f ? 6.2f : -6.2f) + Random.Range(-0.3f, 0.3f);
                    break;
                default: // waiting
                    z = (Random.value < 0.5f ? 8.0f : -8.0f) + Random.Range(-0.5f, 0.5f);
                    break;
            }
            if (role == Hurry && Random.value < 0.5f)
            {
                onRoad = true;
                z = Random.Range(-4.2f, 4.2f);
            }

            float y = onRoad ? 0.03f : (role == Seated ? 0.24f : 0.20f);
            float yaw = dir > 0 ? 90f : -90f;
            if (role == Talker) yaw = (Random.value < 0.5f ? 1f : -1f) * 90f;
            if (role == Seated) yaw = z > 0 ? 180f : 0f;
            if (role == Phone || role == Waiting || role == Bin) yaw = Random.Range(0f, 360f);

            t.position = new Vector3(x, y, z);
            t.rotation = Quaternion.Euler(0f, yaw, 0f);
            float scale = Random.Range(0.94f, 1.06f);
            t.localScale = new Vector3(scale, scale, scale);
            if (goFar != null)
            {
                goFar.transform.position = t.position;
                goFar.transform.rotation = t.rotation;
                goFar.transform.localScale = t.localScale;
            }

            Animation anim = go.GetComponentInChildren<Animation>();
            if (anim == null) anim = go.AddComponent<Animation>();

            string clipName = ClipFor(role);
            bool loop = role == Walker || role == Hurry;
            PlayClip(anim, clipName, loop, cache, bodyIndex, bodyName);

            mgr.Setup(i, role, x, z, dir, Random.Range(0.75f, 1.25f) * (role == Hurry ? 1.7f : 1f), onRoad);
        }

        static int PickRole()
        {
            float r = Random.value;
            if (r < 0.38f) return Walker;
            if (r < 0.50f) return Hurry;
            if (r < 0.62f) return Talker;
            if (r < 0.70f) return Phone;
            if (r < 0.78f) return Seated;
            if (r < 0.84f) return Bin;
            return Waiting;
        }

        static string ClipFor(int role)
        {
            switch (role)
            {
                case Talker: return "talk";
                case Phone: return "phone";
                case Seated: return "sit";
                case Bin: return "crouch";
                case Waiting: return "look";
                default: return "walk";
            }
        }

        static void PlayClip(Animation anim, string wanted, bool loop,
                             Dictionary<int, AnimationClip[]> cache, int bodyIndex, string bodyName)
        {
            if (anim == null) return;
            AnimationClip[] clips;
            if (!cache.TryGetValue(bodyIndex, out clips) || clips == null || clips.Length == 0)
            {
                // each body carries its own copy of the clips, so they are read once per body
                clips = Resources.LoadAll<AnimationClip>("Crowd/" + bodyName);
                cache[bodyIndex] = clips;
            }

            AnimationClip chosen = null;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null && clips[i].name.ToLowerInvariant().Contains(wanted)) { chosen = clips[i]; break; }
            }
            if (chosen == null && wanted != "walk")
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    if (clips[i] != null && clips[i].name.ToLowerInvariant().Contains("walk")) { chosen = clips[i]; break; }
                }
                loop = true;
            }
            if (chosen == null) return;

            anim.AddClip(chosen, chosen.name);
            anim.wrapMode = WrapMode.ClampForever;
            anim.Play(chosen.name);
            AnimationState st = anim[chosen.name];
            if (st != null)
            {
                if (loop)
                {
                    st.wrapMode = WrapMode.Loop;
                    st.time = Random.Range(0f, Mathf.Max(0.1f, chosen.length));
                }
                else
                {
                    st.wrapMode = WrapMode.ClampForever;
                    st.time = 0f;
                    st.speed = 0f;
                }
            }
        }

        // ------------------------------------------------------------------ materials
        static Material[] Palette(string name, Color[] colours, float gloss)
        {
            Material[] mats = new Material[colours.Length];
            Shader std = Shader.Find("Standard");
            for (int i = 0; i < colours.Length; i++)
            {
                Material m = new Material(std);
                m.name = name + i;
                m.color = colours[i];
                m.SetFloat("_Glossiness", gloss);
                m.SetFloat("_Metallic", 0f);
                mats[i] = m;
            }
            return mats;
        }

        /// Skin keeps the character's own texture, so there are brows, eyes and a hairline;
        /// the colour is only a warm multiplier on top of it.
        static Material[] SkinPalette()
        {
            Material[] mats = new Material[SkinTones.Length];
            Shader std = Shader.Find("Standard");
            Texture2D tex = Resources.Load<Texture2D>("Textures/adam_basecolor");
            for (int i = 0; i < SkinTones.Length; i++)
            {
                Material m = new Material(std);
                m.name = "Skin" + i;
                if (tex != null) m.mainTexture = tex;
                m.color = SkinTones[i];
                m.SetFloat("_Glossiness", 0.32f);
                m.SetFloat("_Metallic", 0f);
                mats[i] = m;
            }
            return mats;
        }

        static readonly string[] Fabrics =
        {
            "fabric_denim_fabric", "fabric_cotton_jersey", "fabric_poly_wool_herringbone", "fabric_rough_linen"
        };

        /// Real cloth: base colour and normal from a CC0 fabric, tinted per instance.
        static Material[] ClothPalette()
        {
            Shader std = Shader.Find("Standard");
            int n = Fabrics.Length * Clothing.Length;
            Material[] mats = new Material[n];
            for (int f = 0; f < Fabrics.Length; f++)
            {
                Texture2D diff = Resources.Load<Texture2D>("Textures/" + Fabrics[f] + "_diff");
                Texture2D nor = Resources.Load<Texture2D>("Textures/" + Fabrics[f] + "_nor");
                for (int c = 0; c < Clothing.Length; c++)
                {
                    Material m = new Material(std);
                    m.name = Fabrics[f] + "_" + c;
                    if (diff != null) { m.mainTexture = diff; m.mainTextureScale = new Vector2(2f, 2f); }
                    if (nor != null) { m.SetTexture("_BumpMap", nor); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 0.9f); }
                    m.color = Clothing[c];
                    m.SetFloat("_Glossiness", 0.12f);
                    m.SetFloat("_Metallic", 0f);
                    mats[f * Clothing.Length + c] = m;
                }
            }
            return mats;
        }

        static Material BodyMaterial()
        {
            Shader std = Shader.Find("Standard");
            Material m = new Material(std);
            m.name = "CrowdBody";
            Texture2D tex = Resources.Load<Texture2D>("Textures/adam_basecolor");
            if (tex != null) m.mainTexture = tex;
            m.SetFloat("_Glossiness", 0.18f);
            m.SetFloat("_Metallic", 0f);
            return m;
        }

        static void ApplyMaterials(GameObject go, Material body, Material skin, Material cloth, Material hair)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            for (int r = 0; r < rs.Length; r++)
            {
                if (rs[r] == null) continue;
                int n = rs[r].sharedMaterials.Length;
                Material[] mats = new Material[n];
                for (int k = 0; k < n; k++)
                {
                    // slot order comes from the export: body, skin, outer, hair
                    if (k == 0) mats[k] = body;
                    else if (k == 1) mats[k] = skin;
                    else if (k == 2) mats[k] = cloth;
                    else mats[k] = hair;
                }
                rs[r].sharedMaterials = mats;
            }
        }
    }

    /// Moves the crowd and swaps LOD bands. Everything it touches is cached in arrays:
    /// no GetComponent, no allocation, and the band check is spread across frames.
    public class CrowdManager : MonoBehaviour
    {
        int count;
        GameObject[] nearObj;
        GameObject[] farObj;
        float[] posX, posZ, speed;
        int[] dir, role;
        bool[] onRoad;
        float[] nextBandCheck;
        int bandCursor;
        const int BandChecksPerFrame = 12;
        const float MinX = -36f, MaxX = 60f;

        public void Init(int n)
        {
            count = n;
            nearObj = new GameObject[n];
            farObj = new GameObject[n];
            posX = new float[n]; posZ = new float[n]; speed = new float[n];
            dir = new int[n]; role = new int[n]; onRoad = new bool[n];
            nextBandCheck = new float[n];
        }

        public void SetBody(int i, GameObject near, GameObject far)
        {
            nearObj[i] = near;
            farObj[i] = far;
        }

        public void Setup(int i, int r, float x, float z, int d, float s, bool road)
        {
            role[i] = r; posX[i] = x; posZ[i] = z; dir[i] = d; speed[i] = s; onRoad[i] = road;
            nextBandCheck[i] = Time.time + Random.Range(0f, 1f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            RefreshCamera();
            for (int i = 0; i < count; i++)
            {
                if (nearObj[i] == null) continue;
                int r = role[i];
                if (r == CrowdSpawner.Walker || r == CrowdSpawner.Hurry)
                {
                    posX[i] += dir[i] * speed[i] * dt;
                    if (posX[i] > MaxX) { posX[i] = MaxX; dir[i] = -1; }
                    if (posX[i] < MinX) { posX[i] = MinX; dir[i] = 1; }
                    Transform t = nearObj[i].transform;
                    Vector3 p = t.position;
                    p.x = posX[i];
                    t.position = p;
                    if (farObj[i] != null && farObj[i].activeSelf)
                    {
                        Transform ft = farObj[i].transform;
                        Vector3 fp = ft.position;
                        fp.x = posX[i];
                        ft.position = fp;
                    }
                }
            }

            for (int k = 0; k < BandChecksPerFrame; k++)
            {
                bandCursor = (bandCursor + 1) % count;
                int i = bandCursor;
                if (nearObj[i] == null) continue;
                if (Time.time < nextBandCheck[i]) continue;
                nextBandCheck[i] = Time.time + 0.45f;

                float dx = posX[i] - CameraX();
                float dz = posZ[i] - CameraZ();
                float d2 = dx * dx + dz * dz;

                bool wantNear = d2 < CrowdSpawner.NearBand * CrowdSpawner.NearBand;
                bool wantFar = !wantNear && d2 < CrowdSpawner.FarBand * CrowdSpawner.FarBand;

                if (nearObj[i].activeSelf != wantNear) nearObj[i].SetActive(wantNear);
                if (farObj[i] != null && farObj[i].activeSelf != wantFar) farObj[i].SetActive(wantFar);
            }
        }

        Camera cam;
        float camX = -26f, camZ;

        void RefreshCamera()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            Vector3 p = cam.transform.position;
            camX = p.x;
            camZ = p.z;
        }

        float CameraX() { return camX; }
        float CameraZ() { return camZ; }
    }
}
