<<<<<<< HEAD
=======
using System.Collections.Generic;
>>>>>>> 3a0ceeb
using UnityEngine;

namespace TLD
{
<<<<<<< HEAD
    /// Puts people on the pavements so the street is not one man on an empty road.
    /// The crowd mesh is a decimated copy of the character (9k triangles) carrying the
    /// same walk clip, so a dozen of them cost less than one Adam.
    public class CrowdSpawner : MonoBehaviour
    {
        public static void Build()
        {
            GameObject prefab = Resources.Load<GameObject>("Models/Crowd");
            if (prefab == null)
            {
                Debug.LogWarning("[TLD] Crowd.fbx missing; the street stays empty.");
                return;
            }

            // take the walk take that came in with the crowd FBX itself; the folder-wide
            // search is only a fallback, and it is how an empty take went unnoticed once
            AnimationClip walk = FindWalk(Resources.LoadAll<AnimationClip>("Models/Crowd"));
            if (walk == null) walk = FindWalk(Resources.LoadAll<AnimationClip>("Models"));

            int spawned = 0;
            // Adam starts at x = -26 facing +x. Nothing past x = 0 is legible from where
            // he spawns, so the crowd goes where he is looking, not evenly down the street.
            float walkSpeed = Random.Range(0.85f, 1.35f);

            // 1. pairs walking toward the camera, 4 to 24 m in front of him
            for (int i = 0; i < 4; i++)
            {
                float x = -22f + i * 5.2f + Random.Range(-1.4f, 1.4f);
                float z = ((i % 2) == 0 ? 7.2f : -7.2f) + Random.Range(-0.4f, 0.4f);
                int variant = i * 2;
                if (Spawn(prefab, walk, new Vector3(x, 0.20f, z), -90f, false, variant) != null) spawned++;
                // partner half a step behind, same direction
                if (Spawn(prefab, walk, new Vector3(x + Random.Range(1.0f, 1.7f), 0.20f, z + Random.Range(-0.5f, 0.5f)),
                         -90f, false, variant + 3) != null) spawned++;
            }

            // 2. a few walking away from him, so not everyone is coming at the camera
            for (int i = 0; i < 3; i++)
            {
                float x = -18f + i * 6.5f + Random.Range(-1.5f, 1.5f);
                float z = ((i % 2) == 0 ? -7.3f : 7.3f) + Random.Range(-0.4f, 0.4f);
                if (Spawn(prefab, walk, new Vector3(x, 0.20f, z), 90f, false, i + 1) != null) spawned++;
            }

            // 3. two standing, so the pavement is not a conveyor belt
            for (int i = 0; i < 2; i++)
            {
                float x = -14f + i * 7f + Random.Range(-1f, 1f);
                float z = (i == 0 ? 8.3f : -8.3f);
                if (Spawn(prefab, walk, new Vector3(x, 0.20f, z), i == 0 ? 200f : 20f, true, i + 4) != null) spawned++;
            }

            // 4. the crossing: people on the road itself, right where he can see them
            if (walk != null)
            {
                float crossX = -12f;
                for (int i = 0; i < 5; i++)
                {
                    int dir = (i % 2 == 0) ? 1 : -1;
                    float z = dir > 0 ? -5.4f - i * 0.9f : 5.4f + i * 0.9f;
                    GameObject go = Spawn(prefab, walk, new Vector3(crossX + Random.Range(-0.6f, 0.6f), 0.03f, z),
                                          dir > 0 ? 0f : 180f, false, i + 9);
                    if (go == null) continue;
                    CrowdWalker w = go.GetComponent<CrowdWalker>();
                    if (w != null) w.SetupCross(dir, walkSpeed * Random.Range(0.85f, 1.15f), go.GetComponentInChildren<Animation>(), walk.name);
                    spawned++;
                }
            }

            // 5. a handful far down the street so it does not stop at 24 m
            for (int i = 0; i < 6; i++)
            {
                float x = 12f + i * 7.5f + Random.Range(-2f, 2f);
                float z = ((i % 2) == 0 ? 7.4f : -7.4f) + Random.Range(-0.5f, 0.5f);
                int dir = (i % 3 == 0) ? -1 : 1;
                if (Spawn(prefab, walk, new Vector3(x, 0.20f, z), dir > 0 ? 90f : -90f, false, i + 5) != null) spawned++;
            }

            Debug.Log("[TLD] Crowd spawned: " + spawned + " pedestrians, clip " + (walk == null ? "none" : walk.name));
        }

        static AnimationClip FindWalk(AnimationClip[] clips)
        {
            if (clips == null) return null;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null && clips[i].name.ToLowerInvariant().Contains("walk")) return clips[i];
            }
            return null;
        }

        static GameObject Spawn(GameObject prefab, AnimationClip walk, Vector3 pos, float yaw, bool standing, int variant)
        {
            GameObject go = Instantiate(prefab) as GameObject;
            if (go == null) return null;
            go.name = "Pedestrian";
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * Random.Range(0.94f, 1.05f);

            Material body = MakeCrowdMaterial(TintFor(variant));
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            for (int r = 0; r < rs.Length; r++)
            {
                if (rs[r] == null) continue;
                Material[] mats = new Material[rs[r].sharedMaterials.Length];
                for (int k = 0; k < mats.Length; k++) mats[k] = body;
                rs[r].sharedMaterials = mats;
=======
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
        public const float NearBand = 30f;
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

            Material[] skin = Palette("Skin", SkinTones, 0.35f);
            Material[] cloth = Palette("Cloth", Clothing, 0.22f);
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
>>>>>>> 3a0ceeb
            }

            Animation anim = go.GetComponentInChildren<Animation>();
            if (anim == null) anim = go.AddComponent<Animation>();
<<<<<<< HEAD
            if (walk != null)
            {
                anim.AddClip(walk, walk.name);
                anim.wrapMode = WrapMode.Loop;
                anim.Play(walk.name);
                AnimationState st = anim[walk.name];
                if (st != null) st.time = Random.Range(0f, 0.9f);
            }

            CrowdWalker walker = go.AddComponent<CrowdWalker>();
            walker.Setup(yaw > 0f ? 1 : -1, standing ? 0f : Random.Range(0.85f, 1.5f), anim, walk == null ? null : walk.name);
            return go;
        }

        static Color TintFor(int i)
        {
            switch (i % 6)
            {
                case 0: return new Color(0.82f, 0.84f, 0.90f, 1f);
                case 1: return new Color(0.95f, 0.88f, 0.80f, 1f);
                case 2: return new Color(0.70f, 0.74f, 0.80f, 1f);
                case 3: return new Color(0.88f, 0.80f, 0.72f, 1f);
                case 4: return new Color(0.62f, 0.66f, 0.74f, 1f);
                default: return new Color(0.90f, 0.90f, 0.92f, 1f);
            }
        }

        static Material MakeCrowdMaterial(Color tint)
        {
            Shader std = Shader.Find("Standard");
            Material m = new Material(std);
            m.name = "CrowdSkin";
            m.color = tint;
            Texture2D skin = Resources.Load<Texture2D>("Textures/adam_basecolor");
            if (skin != null) m.mainTexture = skin;
=======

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

        static Material BodyMaterial()
        {
            Shader std = Shader.Find("Standard");
            Material m = new Material(std);
            m.name = "CrowdBody";
            Texture2D tex = Resources.Load<Texture2D>("Textures/adam_basecolor");
            if (tex != null) m.mainTexture = tex;
>>>>>>> 3a0ceeb
            m.SetFloat("_Glossiness", 0.18f);
            m.SetFloat("_Metallic", 0f);
            return m;
        }
<<<<<<< HEAD
    }

    /// Walks a pedestrian along the pavement, or across the road, and turns him round
    /// at the end. With no walk clip he stands instead of sliding.
    public class CrowdWalker : MonoBehaviour
    {
        int dir = 1;
        float speed = 1f;
        Animation anim;
        string clip;
        bool crossing;
        const float MinX = -36f;
        const float MaxX = 62f;
        const float MaxZ = 5.4f;

        public void Setup(int direction, float walkSpeed, Animation animation, string clipName)
        {
            dir = direction;
            speed = walkSpeed;
            anim = animation;
            clip = clipName;
            crossing = false;
            if (speed <= 0f && anim != null && clip != null)
            {
                AnimationState st = anim[clip];
                if (st != null) { st.speed = 0f; st.time = Random.Range(0f, 1f); }
            }
        }

        public void SetupCross(int direction, float walkSpeed, Animation animation, string clipName)
        {
            Setup(direction, walkSpeed, animation, clipName);
            crossing = true;
=======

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
>>>>>>> 3a0ceeb
        }

        void Update()
        {
<<<<<<< HEAD
            if (speed <= 0f) return;
            Vector3 p = transform.position;
            if (crossing)
            {
                p.z += dir * speed * Time.deltaTime;
                if (p.z > MaxZ) { p.z = MaxZ; dir = -1; transform.rotation = Quaternion.Euler(0f, 180f, 0f); }
                if (p.z < -MaxZ) { p.z = -MaxZ; dir = 1; transform.rotation = Quaternion.Euler(0f, 0f, 0f); }
            }
            else
            {
                p.x += dir * speed * Time.deltaTime;
                if (p.x > MaxX) { p.x = MaxX; dir = -1; transform.rotation = Quaternion.Euler(0f, -90f, 0f); }
                if (p.x < MinX) { p.x = MinX; dir = 1; transform.rotation = Quaternion.Euler(0f, 90f, 0f); }
            }
            transform.position = p;
            if (anim != null && clip != null)
            {
                AnimationState st = anim[clip];
                if (st != null) st.speed = speed / 1.4f;
            }
        }
=======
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
>>>>>>> 3a0ceeb
    }
}
