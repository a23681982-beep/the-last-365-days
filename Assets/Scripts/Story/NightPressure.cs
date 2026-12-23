using UnityEngine;

namespace TLD
{
    /// M4's day: one Story day of about six minutes, dawn to night, with the night attack
    /// and Rafiq heard rather than seen. Everything here is driven from a single clock so
    /// the phases in the GDD (dawn 8%, morning 24%, afternoon 24%, dusk 12%, evening 12%,
    /// night 16%, deep night 4%) actually happen inside the day rather than being scenery.
    public class DayClock : MonoBehaviour
    {
        public const float DaySeconds = 360f;   // 6 minutes, the M4 acceptance target

        public static float Time01 = 0f;        // 0 = dawn, 1 = end of deep night
        public static int Phase = 0;            // 0 dawn .. 6 deep night
        public static bool Night = false;

        float elapsed;
        float lostFor;

        public static void Build()
        {
            GameObject go = new GameObject("DayClock");
            DayClock clock = go.AddComponent<DayClock>();

            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] != "-tldPhase") continue;
                int phase = 0;
                if (!int.TryParse(args[i + 1], out phase)) break;
                float[] starts = { 0f, 0.08f, 0.32f, 0.56f, 0.68f, 0.80f, 0.96f };
                phase = Mathf.Clamp(phase, 0, 6);
                clock.elapsed = starts[phase] * DaySeconds + 1.0f;
                Pinned = true;
                Debug.Log("[TLD] Day clock pinned to phase " + phase + " (" + (clock.elapsed).ToString("F1") + "s).");
                break;
            }
        }

        /// Pin the clock to a phase, so a still can be taken of dawn, noon or night
        /// without waiting six real minutes for the day to reach it. -tldPhase 0..6.
        public static bool Pinned = false;

        /// When the 365-day cycle owns the time, this clock stops counting and follows it.
        public static bool ExternalTime = false;
        public static float ExternalTime01 = 0f;

        void Update()
        {
            if (ExternalTime)
            {
                Time01 = Mathf.Clamp01(ExternalTime01);
                Phase = PhaseFor(Time01);
                Night = Phase >= 5;
                Apply();
                return;
            }
            if (!Pinned) elapsed += Time.deltaTime;
            Time01 = Mathf.Clamp01(elapsed / DaySeconds);
            Phase = PhaseFor(Time01);
            Night = Phase >= 5;
            Apply();
        }

        public static int PhaseFor(float t)
        {
            float[] edges = { 0.08f, 0.32f, 0.56f, 0.68f, 0.80f, 0.96f, 1f };
            for (int i = 0; i < edges.Length; i++) if (t <= edges[i]) return i;
            return 6;
        }

        Light cameraKey;

        void Apply()
        {
            Light sun = RenderSettings.sun;
            if (sun != null)
            {
                // dawn low in the east, noon high, dusk low in the west, night below the horizon
                float yaw = Mathf.Lerp(104f, 250f, Time01);
                float pitch = Mathf.Sin(Time01 * Mathf.PI) * 62f + 4f;
                if (Night) pitch = -12f;
                sun.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
                sun.intensity = Mathf.Lerp(0.6f, 2.4f, Mathf.Sin(Time01 * Mathf.PI)) * (Night ? 0.06f : 1f);
                sun.color = Color.Lerp(new Color(1.0f, 0.62f, 0.38f, 1f), new Color(1.0f, 0.86f, 0.70f, 1f), Mathf.Sin(Time01 * Mathf.PI));
            }
            // The floor is 0.80, not 0.35: at dawn the buildings shadow the whole
            // carriageway, and with a low ambient the road read as a black void under a
            // bright sky. Real shadowed asphalt is mid grey with a blue cast.
            RenderSettings.ambientIntensity = Mathf.Lerp(0.80f, 1.45f, Mathf.Sin(Time01 * Mathf.PI)) * (Night ? 0.22f : 1f);
            RenderSettings.fogDensity = Night ? 0.010f : 0.0045f;

            // The sky has to go down with the sun. The HDRI is a daylight panorama, so at
            // night its exposure drops to almost nothing and the fog takes on a dark blue
            // so the street reads as night lit by windows and lamps.
            float nightness = Mathf.Clamp01((Time01 - 0.68f) / 0.16f);      // dusk -> night
            if (WorldBootstrap.SkyMaterial != null)
            {
                float e = Mathf.Lerp(WorldBootstrap.SkyBaseExposure, 0.035f, nightness);
                WorldBootstrap.SkyMaterial.SetFloat("_Exposure", e);
            }
            // Adam's camera key has to come down with the light too, or the people nearest
            // the camera stay white against a dark street.
            if (cameraKey == null)
            {
                GameObject keyGo = GameObject.Find("CameraKey");
                if (keyGo != null) cameraKey = keyGo.GetComponent<Light>();
            }
            if (cameraKey != null) cameraKey.intensity = Mathf.Lerp(1.1f, 0.30f, nightness);

            // Lamp pools at night: low, warm, and only as the sky goes down, so the road
            // catches a few circles of light instead of going black between shopfronts.
            for (int i = 0; i < WorldBootstrap.StreetLamps.Count; i++)
            {
                Light lamp = WorldBootstrap.StreetLamps[i];
                if (lamp == null) continue;
                float want = Mathf.Lerp(0.35f, 2.6f, nightness);
                // FIXES 6: a flickering lamp writes intensity every frame from its own base, so
                // the clock has to move that base or the lamp keeps its day brightness at night.
                LampFlicker flicker = lamp.GetComponent<LampFlicker>();
                if (flicker != null) flicker.baseIntensity = want;
                else lamp.intensity = want;
            }

            Color dayFog = new Color(0.63f, 0.69f, 0.77f, 1f);
            Color nightFog = new Color(0.045f, 0.055f, 0.085f, 1f);
            RenderSettings.fogColor = Color.Lerp(dayFog, nightFog, nightness);
        }
    }

    /// The night attack vignette from the GDD: short, systemic, readable, and threatening
    /// because it reacts to what the player does rather than walking past him.
    ///
    /// Rule: the Hollow is blind. It closes on Adam while he moves and stops dead when he
    /// stands still. Rafiq growls as it gets nearer, and barks once when it is close, which
    /// is the warning. Reaching Adam ends it without a death: it loses him and leaves.
    public class NightAttack : MonoBehaviour
    {
        public static bool Done = false;

        /// True while the Hollow is actually hunting, which is what the discovery stings
        /// check before they are allowed to play (GDD: never mid-danger).
        public static bool Active
        {
            get
            {
                NightAttack a = Object.FindObjectOfType<NightAttack>();
                return a != null && a.triggered && !a.resolved;
            }
        }

        GameObject stalker;
        Transform player;
        float tension;          // 0..1, drives sound and the vignette
        float lastPlayerPos;
        bool triggered;
        bool resolved;
        float elapsed;
        float lostFor;

        public static void Build()
        {
            GameObject go = new GameObject("NightAttack");
            go.AddComponent<NightAttack>();
        }

        void Update()
        {
            if (Done || resolved) return;
            if (!DayClock.Night) return;
            if (player == null)
            {
                GameObject adam = GameObject.Find("Adam");
                if (adam == null) return;
                player = adam.transform;
            }

            elapsed += Time.deltaTime;
            if (!triggered && DayClock.Time01 > 0.84f && elapsed > 2f)
            {
                triggered = true;
                SpawnStalker();
                RafiqAudio.Growl(0.6f);
                Debug.Log("[TLD] Night attack: the Hollow is in the street.");
            }
            if (!triggered || stalker == null) return;

            Vector3 pp = player.position;

            // The Hollow is blind and hunts by sound, so the only thing it knows about Adam
            // is how loud he is. Hiding feeds this number directly: cover muffles movement
            // and crouching muffles it further, so hiding takes you off its map instead of
            // setting a flag the Hollow ignores.
            float noise = Hiding.Noise;
            bool hidden = Hiding.Hidden;

            Vector3 sp = stalker.transform.position;
            float dist = Vector3.Distance(new Vector3(sp.x, 0f, sp.z), new Vector3(pp.x, 0f, pp.z));
            tension = Mathf.Clamp01(1f - dist / 22f);

            if (noise > 0.12f)
            {
                float speed = Mathf.Lerp(0.5f, 2.6f, noise) * (1f - dist / 40f);
                Vector3 dir = new Vector3(pp.x - sp.x, 0f, pp.z - sp.z).normalized;
                stalker.transform.position = sp + dir * Mathf.Max(0f, speed) * Time.deltaTime;
                if (dir.sqrMagnitude > 0.01f)
                    stalker.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                lostFor = 0f;
            }
            else
            {
                lostFor += Time.deltaTime;
                stalker.transform.Rotate(new Vector3(0f, 22f * Time.deltaTime, 0f));
                if (hidden && lostFor > 2.5f)
                {
                    resolved = true;
                    Done = true;
                    Debug.Log("[TLD] Night attack: he hid, and it lost him.");
                    RafiqAudio.Growl(0.3f);
                    StartCoroutine(Leave());
                    return;
                }
                if (lostFor > 9f)
                {
                    resolved = true;
                    Done = true;
                    StartCoroutine(Leave());
                    return;
                }
            }

            if (tension > 0.55f && noise > 0.1f && Random.value < Time.deltaTime * 0.7f) RafiqAudio.Growl(tension);
            if (dist < 6f && noise > 0.1f && !resolved) RafiqAudio.Bark();

            if (dist < 1.6f)
            {
                // it reaches him, and loses him: shake, one bark, it turns away
                RafiqAudio.Bark();
                CameraShake.Shake(0.5f, 0.35f);
                resolved = true;
                Done = true;
                Debug.Log("[TLD] Night attack resolved: it passed him.");
                StartCoroutine(Leave());
            }
            else if (elapsed > 60f)
            {
                resolved = true;
                Done = true;
                StartCoroutine(Leave());
            }
        }

        System.Collections.IEnumerator Leave()
        {
            float t = 0f;
            while (t < 2.5f && stalker != null)
            {
                t += Time.deltaTime;
                stalker.transform.position += new Vector3(-1.4f, 0f, 0f) * Time.deltaTime;
                yield return null;
            }
            if (stalker != null) Destroy(stalker);
        }

        /// Anything loud can call a Hollow to a place: a horn, a garage door, a starting
        /// engine. The vehicle systems call this rather than duplicating the logic.
        public void Hear(float metres)
        {
            if (resolved) return;
            if (stalker == null) return;
            if (player == null) return;
            float dist = Vector3.Distance(stalker.transform.position, player.position);
            if (dist > metres) return;
            lostFor = 0f;
            tension = Mathf.Clamp01(tension + 0.25f);
            RafiqAudio.Growl(0.8f);
        }

        void SpawnStalker()
        {
            GameObject prefab = Resources.Load<GameObject>("People/casual-man");
            Vector3 spawn = player.position + new Vector3(0f, 0f, 0f);
            spawn.x -= 18f;
            spawn.y = 0.05f;
            if (prefab != null)
            {
                stalker = Instantiate(prefab) as GameObject;
                // It was human and it turned: it is still dressed in what it was wearing.
                // So the clothing stays, darkened, rather than a bare creature in one colour.
                Renderer[] rs = stalker.GetComponentsInChildren<Renderer>();
                for (int i = 0; i < rs.Length; i++)
                {
                    if (rs[i] == null) continue;
                    Material[] src = rs[i].sharedMaterials;
                    Material[] mats = new Material[src.Length];
                    for (int k = 0; k < src.Length; k++)
                    {
                        if (src[k] == null) continue;
                        Material m = new Material(src[k]);
                        Color c = src[k].color;
                        // keep the hue of the garment, take the light out of it
                        m.color = new Color(c.r * 0.30f, c.g * 0.30f, c.b * 0.32f, 1f);
                        m.SetFloat("_Glossiness", 0.08f);
                        mats[k] = m;
                    }
                    rs[i].sharedMaterials = mats;
                }
                Animation anim = stalker.GetComponentInChildren<Animation>();
                if (anim != null) anim.Stop();
            }
            else
            {
                stalker = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                stalker.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);
            }
            stalker.name = "Hollow";
            stalker.transform.position = spawn;
            lastPlayerPos = player.position.x;
        }
    }

    /// Rafiq, heard and not seen. Bark and growl are synthesised at runtime, so there is no
    /// audio file to fetch and nothing to import.
    public static class RafiqAudio
    {
        static AudioSource source;
        static AudioClip bark;
        static AudioClip growl;
        static float nextBark;

        static void Ensure()
        {
            if (source != null) return;
            GameObject go = new GameObject("RafiqAudio");
            source = go.AddComponent<AudioSource>();
            source.spatialBlend = 0.65f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.maxDistance = 60f;
            source.volume = 0.9f;
            bark = MakeBark();
            growl = MakeGrowl();
        }

        public static void Bark()
        {
            Ensure();
            if (Time.time < nextBark) return;
            nextBark = Time.time + 1.2f;
            source.transform.position = ListenerAhead(6f);
            source.PlayOneShot(bark, 1f);
        }

        public static void Growl(float tension)
        {
            Ensure();
            source.transform.position = ListenerAhead(4f);
            source.PlayOneShot(growl, Mathf.Clamp01(0.25f + tension * 0.65f));
        }

        static Vector3 ListenerAhead(float metres)
        {
            Camera c = Camera.main;
            if (c == null) return new Vector3(-26f, 0.4f, 0f);
            return c.transform.position + c.transform.forward * metres;
        }

        static AudioClip MakeBark()
        {
            int rate = 22050;
            int n = (int)(rate * 0.34f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float env = Mathf.Exp(-t * 14f) * Mathf.Clamp01(t * 60f);
                float f = Mathf.Lerp(420f, 180f, t / 0.34f);
                float v = Mathf.Sin(2f * Mathf.PI * f * t) * 0.6f + Mathf.Sin(4f * Mathf.PI * f * t) * 0.25f;
                data[i] = v * env * 0.8f;
            }
            AudioClip clip = AudioClip.Create("RafiqBark", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip MakeGrowl()
        {
            int rate = 22050;
            int n = (int)(rate * 0.9f);
            float[] data = new float[n];
            float noise = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float env = Mathf.Clamp01(t * 6f) * Mathf.Clamp01((0.9f - t) * 4f);
                float f = 88f + Mathf.Sin(t * 24f) * 12f;
                noise = Mathf.Lerp(noise, Random.value * 2f - 1f, 0.35f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * f * t) * 0.5f + noise * 0.5f) * env * 0.5f;
            }
            AudioClip clip = AudioClip.Create("RafiqGrowl", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    /// A short camera shake, used by the attack when the Hollow reaches Adam.
    public class CameraShake : MonoBehaviour
    {
        static float amount;
        static float decay;

        public static void Shake(float strength, float seconds)
        {
            amount = strength;
            decay = seconds;
            Camera c = Camera.main;
            if (c != null && c.GetComponent<CameraShake>() == null) c.gameObject.AddComponent<CameraShake>();
        }

        void LateUpdate()
        {
            if (amount <= 0f) return;
            amount = Mathf.Max(0f, amount - Time.deltaTime / Mathf.Max(0.01f, decay));
            transform.localPosition += new Vector3(Random.Range(-amount, amount), Random.Range(-amount, amount), 0f) * 0.15f;
        }
    }
}
