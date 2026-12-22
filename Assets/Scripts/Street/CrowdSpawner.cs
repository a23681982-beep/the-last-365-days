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

            AnimationClip walk = null;
            AnimationClip[] clips = Resources.LoadAll<AnimationClip>("Models");
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null && clips[i].name.ToLowerInvariant().Contains("walk")) { walk = clips[i]; break; }
            }

            int count = 18;
            int spawned = 0;
            for (int i = 0; i < count; i++)
            {
                // Adam starts at x = -26, so most of the crowd has to be in the stretch
                // he can actually see at the start, not 60 m down the road.
                float x = (Random.value < 0.62f) ? Random.Range(-32f, 10f) : Random.Range(10f, 58f);
                bool left = (i % 2) == 0;
                float z = (left ? 7.35f : -7.35f) + Random.Range(-0.55f, 0.55f);
                int dir = (i % 4 < 2) ? 1 : -1;
                bool standing = (i % 5) == 3 || walk == null;

                spawned += Spawn(prefab, walk, x, z, dir, standing, i);
                // some of them walk in twos: a pair reads as people, a scatter reads as clones
                if (i % 4 == 0)
                {
                    spawned += Spawn(prefab, walk, x - dir * Random.Range(0.9f, 1.6f), z + Random.Range(-0.45f, 0.45f),
                                     dir, false, i + 3);
                }
            }
            Debug.Log("[TLD] Crowd spawned: " + spawned + " pedestrians, clip " + (walk == null ? "none" : walk.name));
        }

        static int Spawn(GameObject prefab, AnimationClip walk, float x, float z, int dir, bool standing, int variant)
        {
            GameObject go = Instantiate(prefab) as GameObject;
            go.name = "Pedestrian";
            go.transform.position = new Vector3(x, 0.20f, z);
            go.transform.rotation = Quaternion.Euler(0f, dir > 0 ? 90f : -90f, 0f);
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
            walker.Setup(dir, standing ? 0f : Random.Range(0.85f, 1.5f), anim, walk == null ? null : walk.name);
            return 1;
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

    /// Walks a pedestrian along the pavement and turns him round at the end of the block.
    public class CrowdWalker : MonoBehaviour
    {
        int dir = 1;
        float speed = 1f;
        Animation anim;
        string clip;
        const float MinX = -36f;
        const float MaxX = 62f;

        public void Setup(int direction, float walkSpeed, Animation animation, string clipName)
        {
            dir = direction;
            speed = walkSpeed;
            anim = animation;
            clip = clipName;
            if (speed <= 0f && anim != null && clip != null)
            {
                AnimationState st = anim[clip];
                if (st != null) { st.speed = 0f; st.time = Random.Range(0f, 1f); }
            }
        }

        void Update()
        {
            if (speed <= 0f) return;
            Vector3 p = transform.position;
            p.x += dir * speed * Time.deltaTime;
            if (p.x > MaxX) { p.x = MaxX; dir = -1; transform.rotation = Quaternion.Euler(0f, -90f, 0f); }
            if (p.x < MinX) { p.x = MinX; dir = 1; transform.rotation = Quaternion.Euler(0f, 90f, 0f); }
            transform.position = p;
            if (anim != null && clip != null)
            {
                AnimationState st = anim[clip];
                if (st != null) st.speed = speed / 1.4f;
            }
        }
    }
}
