using System.Collections.Generic;
using UnityEngine;

namespace TLD
{
    /// Two hundred people on the street, from eight rigged library characters with real
    /// scanned faces and real cloth textures. Roles are weighted so the street is a place:
    /// about two thirds move, the rest stand, talk, sit, wait or crouch.
    ///
    /// Cost is controlled by three bands: the full skinned body inside NearBand, a single
    /// material static body from NearBand to FarBand, nothing beyond. The band check is
    /// spread over frames and nothing in the loop allocates.
    public class CrowdSpawner : MonoBehaviour
    {
        public const int Count = 64;

        /// Set by -tldCross so a still can be taken with people actually on the crossing.
        public static bool ForceCrossing = false;
        public const float NearBand = 15f;
        public const float FarBand = 80f;

        public const int Walker = 0;
        public const int Hurry = 1;
        public const int Talker = 2;
        public const int Phone = 3;
        public const int Seated = 4;
        public const int Bin = 5;
        public const int Waiting = 6;

        public static void Build()
        {
            GameObject[] near = Resources.LoadAll<GameObject>("People");
            GameObject[] far = Resources.LoadAll<GameObject>("PeopleFar");
            if (near == null || near.Length == 0)
            {
                Debug.LogWarning("[TLD] No people in Resources/People; the street stays empty.");
                return;
            }

            GameObject root = new GameObject("Crowd");
            CrowdManager mgr = root.AddComponent<CrowdManager>();
            mgr.Init(Count);

            var clipsByBody = new Dictionary<string, AnimationClip[]>();
            var variantCache = new Dictionary<string, Material[]>();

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

                ApplyVariant(go, i / near.Length, variantCache);

                mgr.SetBody(i, go, goFar);
                Place(mgr, i, go, goFar, go.transform, nearPrefab.name, clipsByBody);
            }

            Debug.Log("[TLD] Crowd: " + Count + " people from " + near.Length + " library bodies. Near " + NearBand + " m, far " + FarBand + " m.");
        }

        // Four clothing variants per body, so eight scanned people become thirty-two
        // looks. Skin, face and hair are left alone; only the cloth is shifted.
        static readonly Color[] TintVariants =
        {
            new Color(1f, 1f, 1f, 1f),
            new Color(0.72f, 0.78f, 0.95f, 1f),
            new Color(0.92f, 0.74f, 0.58f, 1f),
            new Color(0.62f, 0.64f, 0.66f, 1f)
        };

        static void ApplyVariant(GameObject go, int variant, Dictionary<string, Material[]> cache)
        {
            int v = variant % TintVariants.Length;
            if (v == 0) return;
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            Color tint = TintVariants[v];
            for (int r = 0; r < rs.Length; r++)
            {
                if (rs[r] == null) continue;
                Material[] src = rs[r].sharedMaterials;
                string key = rs[r].name + "#" + v;
                Material[] copy;
                if (!cache.TryGetValue(key, out copy))
                {
                    copy = new Material[src.Length];
                    for (int k = 0; k < src.Length; k++)
                    {
                        if (src[k] == null) continue;
                        string n = src[k].name.ToLowerInvariant();
                        if (n.Contains("skin") || n.Contains("face") || n.Contains("hair")) { copy[k] = src[k]; continue; }
                        Material m = new Material(src[k]);
                        m.name = src[k].name + "_v" + v;
                        m.color = new Color(src[k].color.r * tint.r, src[k].color.g * tint.g, src[k].color.b * tint.b, 1f);
                        copy[k] = m;
                    }
                    cache[key] = copy;
                }
                rs[r].sharedMaterials = copy;
            }
        }

        // ------------------------------------------------------------------ placement
        static void Place(CrowdManager mgr, int i, GameObject go, GameObject goFar, Transform t,
                          string bodyName, Dictionary<string, AnimationClip[]> cache)
        {
            int role = PickRole();

            // Pavement geometry, measured from the street rather than guessed: the kerb is
            // where the road ends, the wall is where the shopfronts are, and a pedestrian
            // belongs between them. Nobody walks in the roadway; the only place anyone is off
            // the pavement is the crossing, and that is handled in CrowdManager.
            float kerb = 5.46f * WorldBootstrap.StreetWidthScale;
            float wall = Mathf.Max(9.5f, StreetContent.WallZPlus);
            float paveIn = kerb + 1.05f;   // a body is 0.7 m across, so its centre clears the kerb by more than its radius
            float paveOut = wall - 0.9f;
            float paveMid = (paveIn + paveOut) * 0.5f;
            float side = Random.value < 0.5f ? 1f : -1f;

            float x = Random.value < 0.72f ? Random.Range(-34f, 6f) : Random.Range(6f, 58f);
            float z;
            switch (role)
            {
                case Walker:
                case Hurry:
                    z = side * (paveMid + Random.Range(-0.7f, 0.7f));
                    break;
                case Talker:
                    z = side * (paveMid + Random.Range(-0.4f, 0.4f));
                    break;
                case Phone:
                    z = side * (paveOut - Random.Range(0.2f, 0.6f));
                    break;
                case Seated:
                    z = side * (paveOut - 0.25f);
                    break;
                case Bin:
                    z = side * (paveIn + Random.Range(0.1f, 0.4f));
                    break;
                default:
                    z = side * (paveMid + Random.Range(-0.5f, 0.5f));
                    break;
            }

            int dir = Random.value < 0.5f ? 1 : -1;
            float y = 0.20f;
            float yaw = dir > 0 ? 90f : -90f;
            if (role == Talker) yaw = side * 90f;
            if (role == Seated) yaw = side > 0 ? 180f : 0f;
            if (role == Phone || role == Waiting || role == Bin) yaw = Random.Range(0f, 360f);

            t.position = new Vector3(x, y, z);
            t.rotation = Quaternion.Euler(0f, yaw, 0f);
            float s = Random.Range(0.97f, 1.03f);
            t.localScale = new Vector3(s, s, s);
            if (goFar != null)
            {
                goFar.transform.position = t.position;
                goFar.transform.rotation = t.rotation;
                goFar.transform.localScale = t.localScale;
            }

            Animation anim = go.GetComponentInChildren<Animation>();
            if (anim == null) anim = go.AddComponent<Animation>();

            string wanted = ClipFor(role);
            bool loop = role == Walker || role == Hurry;
            PlayClip(anim, wanted, loop, cache, bodyName);

            mgr.Setup(i, role, x, z, dir, Random.Range(0.75f, 1.25f) * (role == Hurry ? 1.7f : 1f), false);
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

        /// The library characters ship walk, idle and run only, so the standing roles hold
        /// the idle clip paused instead of a pose clip that does not exist yet.
        static string ClipFor(int role)
        {
            switch (role)
            {
                case Talker: return "idle";
                case Phone: return "idle";
                case Seated: return "idle";
                case Bin: return "idle";
                case Waiting: return "idle";
                default: return "walk";
            }
        }

        static void PlayClip(Animation anim, string wanted, bool loop,
                             Dictionary<string, AnimationClip[]> cache, string bodyName)
        {
            if (anim == null) return;
            AnimationClip[] clips;
            if (!cache.TryGetValue(bodyName, out clips) || clips == null || clips.Length == 0)
            {
                clips = Resources.LoadAll<AnimationClip>("People/" + bodyName);
                cache[bodyName] = clips;
            }
            if (clips == null) return;

            AnimationClip chosen = null;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null && clips[i].name.ToLowerInvariant().Contains(wanted)) { chosen = clips[i]; break; }
            }
            if (chosen == null)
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
    }

    /// Moves the crowd and swaps LOD bands. Arrays only: no GetComponent, no allocation,
    /// and the band check is spread across frames.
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

        // What the street can afford. A body inside the animation band is skinned every
        // frame and casts a shadow, and that is what a mid-range card cannot pay for two
        // hundred times over. Budget is the number of bodies allowed to be fully animated
        // at once; the rest keep their pose, which nobody can see from 30 m away.
        public const int Budget = 48;

        const float AnimBand = 30f;
        const float ShadowBand = 15f;
        Animation[] anims;
        Renderer[] nearRend;
        bool[] animOn;
        bool[] crossing;
        float[] crossTarget;
        float paveMid = 8.4f;
        int costCursor;
        int hotCount;
        int shadowCount;
        float nextCostReport = -1f;
        bool didFullPass;
        const float MinX = -36f, MaxX = 60f;

        public void Init(int n)
        {
            count = n;
            nearObj = new GameObject[n];
            farObj = new GameObject[n];
            posX = new float[n]; posZ = new float[n]; speed = new float[n];
            dir = new int[n]; role = new int[n]; onRoad = new bool[n];
            nextBandCheck = new float[n];
            anims = new Animation[n];
            nearRend = new Renderer[n];
            animOn = new bool[n];
            crossing = new bool[n];
            crossTarget = new float[n];
            paveMid = (5.46f * WorldBootstrap.StreetWidthScale + 0.7f +
                       Mathf.Max(9.5f, StreetContent.WallZPlus) - 0.9f) * 0.5f;
            // every body starts animated and casting, so the counters start full and the
            // pass counts down from there; starting at zero made the log read negative
            hotCount = n;
            shadowCount = n;
        }

        public void SetBody(int i, GameObject near, GameObject far)
        {
            nearObj[i] = near;
            farObj[i] = far;
            if (near != null)
            {
                anims[i] = near.GetComponentInChildren<Animation>();
                nearRend[i] = near.GetComponentInChildren<Renderer>();
                animOn[i] = true;
            }
        }

        public void Setup(int i, int r, float x, float z, int d, float s, bool road)
        {
            role[i] = r; posX[i] = x; posZ[i] = z; dir[i] = d; speed[i] = s; onRoad[i] = road;
            nextBandCheck[i] = Time.time + Random.Range(0f, 1f);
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

        /// The budget pass: distance bands for animation and shadows, and a hard cap on how
        /// many bodies may be animated at once. Spread over frames like the band check, and
        /// allocation free.
        void CostPass()
        {
            if (cam == null || anims == null) return;
            Vector3 eye = cam.transform.position;
            Vector3 fwd = cam.transform.forward;

            // The first pass covers the whole crowd at once so the numbers are in the log
            // on frame one; after that it is spread over frames.
            int iterations = didFullPass ? BandChecksPerFrame : count;
            for (int n = 0; n < iterations; n++)
            {
                int i = costCursor;
                costCursor = (costCursor + 1) % count;
                GameObject go = nearObj[i];
                if (go == null) continue;

                Vector3 to = go.transform.position - eye;
                float d = to.magnitude;
                bool inFront = Vector3.Dot(fwd, to) > 0f;

                bool want = d < AnimBand && inFront;
                // A hard cap, not a one-way switch: when the crowd is over budget the pass
                // also takes animation away as it comes round, so the street settles at the
                // number the card can pay for instead of climbing past it.
                // The first pass only applies the bands; the cap acts on later passes, when
                // the count reflects bodies actually inside the band rather than all 200.
                if (didFullPass)
                {
                    if (want && hotCount >= Budget && !animOn[i]) want = false;
                    else if (want && animOn[i] && hotCount > Budget) want = false;
                }
                if (want != animOn[i])
                {
                    animOn[i] = want;
                    hotCount += want ? 1 : -1;
                    if (anims[i] != null) anims[i].enabled = want;
                }

                // Walk clip is authored at about 1.45 m/s; scale it to the body's real speed so
                // the feet stay planted instead of sliding.
                if (anims[i] != null && anims[i].enabled && !animOn[i] == false)
                {
                    float rate = Mathf.Clamp(speed[i] / 1.45f, 0.55f, 1.8f);
                    foreach (AnimationState st in anims[i])
                    {
                        if (st == null) continue;
                        if (st.speed > 0.01f) st.speed = rate;
                    }
                }

                if (nearRend[i] != null)
                {
                    bool cast = d < ShadowBand;
                    UnityEngine.Rendering.ShadowCastingMode mode = cast
                        ? UnityEngine.Rendering.ShadowCastingMode.On
                        : UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (nearRend[i].shadowCastingMode != mode)
                    {
                        nearRend[i].shadowCastingMode = mode;
                        shadowCount += cast ? 1 : -1;
                    }
                }
            }

            didFullPass = true;
            if (Time.time > nextCostReport)
            {
                nextCostReport = Time.time + 20f;
                Debug.Log("[TLD] crowd budget: " + hotCount + " animated, " + shadowCount +
                          " casting shadows, budget " + Budget + " (of " + count + " bodies)");
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            RefreshCamera();
            CostPass();

            for (int i = 0; i < count; i++)
            {
                if (nearObj[i] == null) continue;
                int r = role[i];
                if (r == CrowdSpawner.Walker || r == CrowdSpawner.Hurry)
                {
                    // At the crossing, and only there, a walker turns off the pavement and
                    // crosses. Everyone else keeps to the pavement for the whole street.
                    float reach = CrowdSpawner.ForceCrossing ? 14f : 1.4f;
                    float chance = CrowdSpawner.ForceCrossing ? 0.35f : 0.06f;
                    if (!crossing[i] && Mathf.Abs(posX[i] - WorldBootstrap.CrossingX) < reach &&
                        Random.value < chance)
                    {
                        crossing[i] = true;
                        crossTarget[i] = posZ[i] > 0f ? -paveMid : paveMid;
                    }

                    if (crossing[i])
                    {
                        float step = speed[i] * dt;
                        float togo = crossTarget[i] - posZ[i];
                        if (Mathf.Abs(togo) <= step)
                        {
                            posZ[i] = crossTarget[i];
                            crossing[i] = false;
                        }
                        else
                        {
                            posZ[i] += Mathf.Sign(togo) * step;
                        }
                    }
                    else
                    {
                        posX[i] += dir[i] * speed[i] * dt;
                        if (posX[i] > MaxX) { posX[i] = MaxX; dir[i] = -1; }
                        if (posX[i] < MinX) { posX[i] = MinX; dir[i] = 1; }
                    }

                    Vector3 p = nearObj[i].transform.position;
                    p.x = posX[i];
                    p.z = posZ[i];
                    p.y = crossing[i] ? 0.06f : 0.20f;
                    nearObj[i].transform.position = p;

                    // Face the way they are actually going, and turn into it rather than
                    // snapping: a body that flips 180 degrees in one frame is the fault he
                    // sees as people turning on the spot.
                    float wantYaw = crossing[i]
                        ? (crossTarget[i] > posZ[i] ? 0f : 180f)
                        : (dir[i] > 0 ? 90f : -90f);
                    Quaternion wantRot = Quaternion.Euler(0f, wantYaw, 0f);
                    nearObj[i].transform.rotation = Quaternion.Slerp(nearObj[i].transform.rotation, wantRot,
                                                                     Mathf.Clamp01(6f * dt));
                    if (crossing[i])
                    {
                        nearObj[i].transform.rotation =
                            Quaternion.Euler(0f, crossTarget[i] > posZ[i] ? 0f : 180f, 0f);
                    }
                    if (farObj[i] != null && farObj[i].activeSelf)
                    {
                        Vector3 fp = farObj[i].transform.position;
                        fp.x = posX[i];
                        fp.z = posZ[i];
                        fp.y = p.y;
                        farObj[i].transform.position = fp;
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

                float dx = posX[i] - camX;
                float dz = posZ[i] - camZ;
                float d2 = dx * dx + dz * dz;

                // Hysteresis, and never swap a body that is in view: popping in and out inside
                // the frame is worse than carrying a body a few metres further than needed.
                bool wasNear = nearObj[i].activeSelf;
                float nearIn = CrowdSpawner.NearBand;
                float nearOut = CrowdSpawner.NearBand + 6f;
                bool wantNear = wasNear ? d2 < nearOut * nearOut : d2 < nearIn * nearIn;
                bool wantFar = !wantNear && d2 < CrowdSpawner.FarBand * CrowdSpawner.FarBand;

                Vector3 toBody = new Vector3(posX[i] - camX, 0f, posZ[i] - camZ);
                bool inView = cam != null && Vector3.Dot(cam.transform.forward, toBody.normalized) > 0.2f;
                if (inView && nearObj[i].activeSelf != wantNear) wantNear = nearObj[i].activeSelf;

                if (nearObj[i].activeSelf != wantNear) nearObj[i].SetActive(wantNear);
                if (farObj[i] != null && farObj[i].activeSelf != wantFar) farObj[i].SetActive(wantFar);
            }
        }
    }
}
