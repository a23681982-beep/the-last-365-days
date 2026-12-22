using UnityEngine;

namespace TLD
{
    /// Scatters the small stuff a street collects: bags at the kerb, boxes and crates
    /// against the shopfronts. No colliders and no animation, so a couple of dozen
    /// copies cost almost nothing.
    public class DebrisSpawner : MonoBehaviour
    {
        static readonly string[] Prefabs = { "Models/Debris_Bag", "Models/Debris_Box", "Models/Debris_Crate" };

        public static void Build()
        {
            GameObject[] prefabs = new GameObject[Prefabs.Length];
            int found = 0;
            for (int i = 0; i < Prefabs.Length; i++)
            {
                prefabs[i] = Resources.Load<GameObject>(Prefabs[i]);
                if (prefabs[i] != null) found++;
            }
            if (found == 0)
            {
                Debug.LogWarning("[TLD] No debris models; the street stays bare.");
                return;
            }

            GameObject root = new GameObject("Debris");
            int placed = 0;
            // walk the block in short steps so the scatter is even, not clumped
            for (float x = -34f; x < 58f; x += 3.4f)
            {
                if (Random.value < 0.45f) continue;
                int side = Random.value < 0.5f ? 1 : -1;
                // bags sit at the kerb, boxes and crates sit back against the facades
                bool atKerb = Random.value < 0.62f;
                float z = side * (atKerb ? Random.Range(5.9f, 6.5f) : Random.Range(8.4f, 9.1f));

                GameObject prefab = prefabs[PickPrefab(found, atKerb)];
                if (prefab == null) continue;

                GameObject go = Instantiate(prefab) as GameObject;
                go.name = prefab.name;
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3(x + Random.Range(-1.2f, 1.2f), 0.18f, z);
                go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                float s = Random.Range(0.85f, 1.25f);
                go.transform.localScale = new Vector3(s, s * Random.Range(0.9f, 1.1f), s);

                Renderer[] rs = go.GetComponentsInChildren<Renderer>();
                for (int r = 0; r < rs.Length; r++)
                {
                    if (rs[r] != null) rs[r].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
                placed++;
            }
            Debug.Log("[TLD] Debris placed: " + placed + " pieces.");
        }

        static int PickPrefab(int found, bool atKerb)
        {
            // a bag at the kerb is the common case; boxes and crates belong by the walls
            if (atKerb) return 0;
            return Random.value < 0.5f ? 1 : 2;
        }
    }
}
