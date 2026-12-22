using UnityEngine;

namespace TLD
{
    /// The approved street paintings sit behind the real corridor as the
    /// environment. One for the intact street, one for the destroyed street.
    public class Backdrop : MonoBehaviour
    {
        public static GameObject intact;
        public static GameObject destroyed;

        public static void Build()
        {
            intact = Make("Backdrops/street_intact", 41.0f, "Backdrop_Intact");
            destroyed = Make("Backdrops/street_destroyed", 41.2f, "Backdrop_Destroyed");
            if (destroyed != null) destroyed.SetActive(false);

            GameObject host = new GameObject("BackdropSwitch");
            host.AddComponent<BackdropSwitch>();
        }

        static GameObject Make(string resource, float x, string name)
        {
            Texture2D tex = Resources.Load<Texture2D>(resource);
            if (tex == null)
            {
                Debug.LogWarning("[TLD] Backdrop missing: " + resource);
                return null;
            }

            float height = 56f;
            float width = height * 16f / 9f;
            float horizonFromTop = 0.516f;
            float top = 1.70f + horizonFromTop * height;

            GameObject go = new GameObject(name);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            MeshRenderer mr = go.AddComponent<MeshRenderer>();

            Mesh m = new Mesh();
            m.name = name;
            float halfW = width * 0.5f;
            Vector3[] v = new Vector3[4];
            v[0] = new Vector3(x, top - height, -halfW);
            v[1] = new Vector3(x, top - height, halfW);
            v[2] = new Vector3(x, top, halfW);
            v[3] = new Vector3(x, top, -halfW);
            m.vertices = v;
            // v=0 on the bottom edge, v=1 on the top edge, which is Unity's convention.
            // (The Blender mock rendered the painting upside down, but that was the mock
            // building its quad in Unity's axis order inside Blender - not this mapping.)
            m.uv = new Vector2[] { new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            m.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            mf.sharedMesh = m;

            // Built-in shaders such as Unlit/Texture are stripped from a player build when
            // nothing references them, so Shader.Find returns null there. Fall back through
            // the shaders that survive stripping, and never let a missing shader abort the
            // whole world build.
            Shader unlit = Shader.Find("Unlit/Texture");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            if (unlit == null) unlit = Shader.Find("Standard");
            if (unlit == null)
            {
                Debug.LogWarning("[TLD] No usable shader for backdrop " + name + "; skipping it.");
                return go;
            }

            Material mat = new Material(unlit);
            mat.mainTexture = tex;
            mat.color = Color.white;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.isStatic = true;
            return go;
        }
    }

    public class BackdropSwitch : MonoBehaviour
    {
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.B))
            {
                bool intactOn = Backdrop.intact != null && Backdrop.intact.activeSelf;
                if (Backdrop.intact != null) Backdrop.intact.SetActive(!intactOn);
                if (Backdrop.destroyed != null) Backdrop.destroyed.SetActive(intactOn);
                Debug.Log("[TLD] Backdrop switched to " + (intactOn ? "destroyed" : "intact"));
            }
        }
    }
}
