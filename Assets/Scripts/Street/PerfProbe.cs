using System.Text;
using UnityEngine;

namespace TLD
{
    /// Frame-time distribution and renderer counts by distance band, printed once the
    /// scene has settled. A single average frame time hides the spikes that actually
    /// make a build feel bad, so this reports the median, the 95th percentile and the
    /// worst frame, and says how many renderers are in each band around the camera.
    public class PerfProbe : MonoBehaviour
    {
        public int warmupFrames = 1;
        public int sampleFrames = 3;

        float[] samples = new float[512];
        int count;
        bool warm;
        bool reported;

        float smoothFps = 0f;
        bool showHud = true;
        bool showDay = true;

        static string DayPhaseName()
        {
            switch (DayClock.Phase)
            {
                case 0: return "dawn";
                case 1: return "morning";
                case 2: return "afternoon";
                case 3: return "dusk";
                case 4: return "evening";
                case 5: return "night";
                default: return "deep night";
            }
        }

        void OnGUI()
        {
            if (!showHud) return;
            float fps = smoothFps;
            GUI.color = Color.white;
            GUI.Label(new Rect(10f, 8f, 260f, 26f), Mathf.Max(1f, fps).ToString("F0") + " fps");
            if (showDay)
            {
                float secs = DayClock.Time01 * DayClock.DaySeconds;
                GUI.Label(new Rect(10f, 30f, 320f, 26f),
                          "day " + Mathf.Floor(secs / 60f).ToString("F0") + ":" +
                          (secs % 60f).ToString("00") + " / " + DayClock.DaySeconds.ToString("F0") + "s   " +
                          DayPhaseName());
            }
        }

        void Update()
        {
            float inst = Time.unscaledDeltaTime > 0f ? 1f / Time.unscaledDeltaTime : 0f;
            smoothFps = smoothFps <= 0f ? inst : Mathf.Lerp(smoothFps, inst, 0.1f);
            if (reported) return;
            if (!warm)
            {
                if (Time.frameCount < warmupFrames) return;
                warm = true;
            }
            if (count < samples.Length) samples[count++] = Time.unscaledDeltaTime * 1000f;
            // Every frame is precious on a software renderer, so print each one.
            Debug.Log("[TLD] frame " + Time.frameCount + " took " +
                      (Time.unscaledDeltaTime * 1000f).ToString("F0") + " ms, realtime " +
                      Time.realtimeSinceStartup.ToString("F1") + " s");
            // The software renderer can take a second per frame, so a frame count alone
            // would never be reached inside a capture window. Whichever comes first.
            if (count < sampleFrames && Time.realtimeSinceStartup < 45f) return;
            reported = true;
            Report();
        }

        /// What the scene actually costs the GPU: triangles, draw calls (one per submesh,
        /// plus one more pass for every shadow caster under the sun), unique materials, and
        /// whether the picture is being drawn at the size of the window or upscaled.
        void ReportCost(Renderer[] rends)
        {
            long tris = 0;
            long skinnedTris = 0;
            int submeshes = 0;
            int casterSubmeshes = 0;
            int skinned = 0;
            int visible = 0;
            var materials = new System.Collections.Generic.HashSet<Material>();
            var meshTris = new System.Collections.Generic.Dictionary<int, int>();
            var meshSubs = new System.Collections.Generic.Dictionary<int, int>();

            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                visible++;

                Mesh mesh = null;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null) mesh = mf.sharedMesh;
                SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
                if (smr != null) mesh = smr.sharedMesh;
                if (mesh == null) continue;

                int id = mesh.GetInstanceID();
                int t;
                if (!meshTris.TryGetValue(id, out t))
                {
                    t = mesh.triangles.Length / 3;
                    meshTris[id] = t;
                }
                int subs;
                if (!meshSubs.TryGetValue(id, out subs))
                {
                    subs = Mathf.Max(1, mesh.subMeshCount);
                    meshSubs[id] = subs;
                }

                tris += t;
                submeshes += subs;
                if (smr != null) { skinned++; skinnedTris += t; }
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) casterSubmeshes += subs;

                Material[] mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++) if (mats[m] != null) materials.Add(mats[m]);
            }

            Camera cam = Camera.main;
            string screen = Screen.width + "x" + Screen.height;
            string camRect = cam != null ? cam.pixelWidth + "x" + cam.pixelHeight : "no camera";

            Debug.Log("[TLD] cost: visible renderers " + visible +
                      " | triangles " + tris +
                      " | skinned renderers " + skinned + " (" + skinnedTris + " tris)" +
                      " | draw calls est " + submeshes + " main + " + casterSubmeshes + " shadow" +
                      " | unique materials " + materials.Count);
            Debug.Log("[TLD] screen " + screen + " | camera " + camRect +
                      " | upscale " + (cam != null && (cam.pixelWidth < Screen.width || cam.pixelHeight < Screen.height)
                                          ? "YES" : "no"));
        }

        void Report()
        {
            float[] sorted = new float[count];
            System.Array.Copy(samples, sorted, count);
            System.Array.Sort(sorted);
            float min = sorted[0];
            float median = sorted[count / 2];
            float p95 = sorted[Mathf.Min(count - 1, Mathf.RoundToInt(count * 0.95f))];
            float max = sorted[count - 1];
            float mean = 0f;
            for (int i = 0; i < count; i++) mean += sorted[i];
            mean /= count;

            Debug.Log("[TLD] frame time ms: n=" + count +
                      " min " + min.ToString("F1") +
                      " median " + median.ToString("F1") +
                      " mean " + mean.ToString("F1") +
                      " p95 " + p95.ToString("F1") +
                      " max " + max.ToString("F1"));

            // A simple histogram, so the shape is visible and not just the summary.
            float[] edges = new float[] { 8f, 16f, 33f, 50f, 100f, 200f, 100000f };
            StringBuilder sb = new StringBuilder("[TLD] frame time histogram:");
            int at = 0;
            for (int e = 0; e < edges.Length; e++)
            {
                int inBucket = 0;
                while (at < count && sorted[at] <= edges[e]) { at++; inBucket++; }
                sb.Append(" <= ").Append(edges[e].ToString("F0")).Append("ms:").Append(inBucket);
            }
            Debug.Log(sb.ToString());

            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            Renderer[] rends = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            int b0 = 0, b1 = 0, b2 = 0, b3 = 0, casters = 0;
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
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) verts += mf.sharedMesh.vertexCount;
            }
            ReportCost(rends);
            Debug.Log("[TLD] renderers: total " + rends.Length +
                      " | 0-15m " + b0 + " | 15-40m " + b1 + " | 40-90m " + b2 + " | 90m+ " + b3 +
                      " | shadow casters " + casters + " | mesh vertices " + verts);
        }
    }
}
