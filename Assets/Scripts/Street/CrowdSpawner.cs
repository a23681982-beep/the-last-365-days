using UnityEngine;

namespace TLD
{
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
            }

            Animation anim = go.GetComponentInChildren<Animation>();
            if (anim == null) anim = go.AddComponent<Animation>();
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
            m.SetFloat("_Glossiness", 0.18f);
            m.SetFloat("_Metallic", 0f);
            return m;
        }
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
        }

        void Update()
        {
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
    }
}
