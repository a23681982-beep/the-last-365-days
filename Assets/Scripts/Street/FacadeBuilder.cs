using System.Collections.Generic;
using UnityEngine;

namespace TLD
{
    /// Rebuilds the street walls as buildings with depth, in front of the flat painted
    /// facades that came out of Street.fbx. Nothing here cuts the original mesh: the new
    /// front plane stands a few centimetres in front of it and hides it.
    ///
    /// Windows are real holes with a recess, a sill under them and a lintel above, so the
    /// low key light rakes across them instead of falling on a picture of a window.
    public class FacadeBuilder : MonoBehaviour
    {
        public class Building
        {
            public int side;            // +1 = the +z row, -1 = the -z row
            public float x0, x1;
            public float frontZ;        // the plane the wall sits on
            public float groundTop;     // top of the shopfront band
            public float height;
            public float setback;
            public float pierW;
        }

        public static readonly List<Building> Buildings = new List<Building>();

        const float WindowW = 1.15f;
        const float WindowH = 1.45f;
        const float WindowSill = 0.85f;   // above the floor line
        const float Recess = 0.14f;
        const float SillOut = 0.16f;
        const float CorniceOut = 0.18f;

        // four wall finishes, so no two neighbours are the same wall
        static readonly Color[] WallTints =
        {
            new Color(0.86f, 0.84f, 0.80f, 1f),
            new Color(0.92f, 0.82f, 0.74f, 1f),
            new Color(0.72f, 0.72f, 0.73f, 1f),
            new Color(1.00f, 0.97f, 0.92f, 1f)
        };

        // ------------------------------------------------------------------ meshes
        class MeshBuilder
        {
            public readonly List<Vector3> verts = new List<Vector3>();
            public readonly List<Vector3> norms = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<int> tris = new List<int>();

            /// Adds a quad. Winding is fixed up from the normal, so callers only have to
            /// know which way the face should point.
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, float uvScale)
            {
                Vector3 cross = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(cross, n) < 0f) { Vector3 t = b; b = d; d = t; }

                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                for (int k = 0; k < 4; k++) norms.Add(n);
                uvOf(a, n, uvScale); uvOf(b, n, uvScale); uvOf(c, n, uvScale); uvOf(d, n, uvScale);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }

            void uvOf(Vector3 p, Vector3 n, float s)
            {
                if (Mathf.Abs(n.y) > 0.7f) uvs.Add(new Vector2(p.x / s, p.z / s));
                else if (Mathf.Abs(n.z) > 0.7f) uvs.Add(new Vector2(p.x / s, p.y / s));
                else uvs.Add(new Vector2(p.z / s, p.y / s));
            }

            public void Box(Vector3 min, Vector3 max)
            {
                Vector3 p000 = new Vector3(min.x, min.y, min.z);
                Vector3 p100 = new Vector3(max.x, min.y, min.z);
                Vector3 p010 = new Vector3(min.x, max.y, min.z);
                Vector3 p110 = new Vector3(max.x, max.y, min.z);
                Vector3 p001 = new Vector3(min.x, min.y, max.z);
                Vector3 p101 = new Vector3(max.x, min.y, max.z);
                Vector3 p011 = new Vector3(min.x, max.y, max.z);
                Vector3 p111 = new Vector3(max.x, max.y, max.z);
                Quad(p000, p100, p110, p010, new Vector3(0, 0, -1), 2f);
                Quad(p001, p101, p111, p011, new Vector3(0, 0, 1), 2f);
                Quad(p000, p100, p101, p001, new Vector3(0, -1, 0), 2f);
                Quad(p010, p110, p111, p011, new Vector3(0, 1, 0), 2f);
                Quad(p000, p010, p011, p001, new Vector3(-1, 0, 0), 2f);
                Quad(p100, p110, p111, p101, new Vector3(1, 0, 0), 2f);
            }

            public void BoxCentered(float cx, float cy, float cz, float sx, float sy, float sz)
            {
                Box(new Vector3(cx - sx * 0.5f, cy - sy * 0.5f, cz - sz * 0.5f),
                    new Vector3(cx + sx * 0.5f, cy + sy * 0.5f, cz + sz * 0.5f));
            }

            public GameObject Build(string name, Material mat)
            {
                if (verts.Count == 0) return null;
                Mesh m = new Mesh();
                m.name = name;
                m.vertices = verts.ToArray();
                m.normals = norms.ToArray();
                m.uv = uvs.ToArray();
                m.triangles = tris.ToArray();
                m.RecalculateBounds();
                GameObject go = new GameObject(name);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = m;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                mr.receiveShadows = true;
                return go;
            }
        }

        // ------------------------------------------------------------------ build
        public static void Build()
        {
            Buildings.Clear();
            BuildSide(1);
            BuildSide(-1);
            Debug.Log("[TLD] Facades rebuilt: " + Buildings.Count + " buildings with recessed windows.");
        }

        static void BuildSide(int side)
        {
            float wallZ = side > 0 ? StreetContent.WallZPlus : StreetContent.WallZMinus;
            float xMin = StreetContent.WallXMin;
            float xMax = StreetContent.WallXMax;
            if (xMax - xMin < 6f) return;

            var wall = new MeshBuilder[WallTints.Length];
            for (int i = 0; i < wall.Length; i++) wall[i] = new MeshBuilder();
            var trim = new MeshBuilder();
            var glass = new MeshBuilder();
            var metal = new MeshBuilder();
            var glow = new MeshBuilder();

            Material mTrim = MaterialFor("Trim", new Color(0.92f, 0.90f, 0.86f, 1f), false);
            Material mGlass = MaterialFor("Glass", new Color(0.05f, 0.06f, 0.08f, 1f), false);
            Material mMetal = PBR.Make("Metal", PBR.Metal());
            if (mMetal == null) mMetal = MaterialFor("Metal", new Color(0.13f, 0.13f, 0.14f, 1f), false);

            float x = xMin;
            int guard = 0;
            while (x < xMax - 4f && guard++ < 40)
            {
                float w = Random.Range(7f, 14f);
                if (x + w > xMax) w = xMax - x;
                if (w < 5f) break;

                float setback = Random.Range(0f, 0.30f);
                float frontZ = wallZ - side * (0.10f + setback);
                float top = Mathf.Max(StreetContent.WallTopY + 0.8f, Random.Range(13f, 21f));

                Building b = new Building();
                b.side = side;
                b.x0 = x;
                b.x1 = x + w;
                b.frontZ = frontZ;
                b.setback = setback;
                b.height = top;
                b.groundTop = 4.2f;
                b.pierW = Random.Range(0.55f, 1.9f);
                Buildings.Add(b);

                BuildOne(b, wall[(Buildings.Count - 1) % wall.Length], trim, glass, metal, glow);
                x += w;
            }

            for (int i = 0; i < wall.Length; i++)
            {
                Material m = MaterialFor("Wall" + i, WallTints[i], i % 2 == 0);
                wall[i].Build("FacadeWall_" + side + "_" + i, m);
            }
            trim.Build("FacadeTrim_" + side, mTrim);
            glass.Build("FacadeGlass_" + side, mGlass);
            metal.Build("FacadeMetal_" + side, mMetal);

            Material mGlow = MaterialFor("ShopGlow", new Color(0.10f, 0.08f, 0.06f, 1f), false);
            mGlow.SetColor("_EmissionColor", new Color(1.0f, 0.72f, 0.40f, 1f) * 1.15f);
            mGlow.EnableKeyword("_EMISSION");
            mGlow.globalIlluminationFlags = UnityEngine.MaterialGlobalIlluminationFlags.None;
            glow.Build("FacadeGlow_" + side, mGlow);
        }

        static void BuildOne(Building b, MeshBuilder wall, MeshBuilder trim, MeshBuilder glass, MeshBuilder metal, MeshBuilder glow)
        {
            float z = b.frontZ;
            Vector3 n = new Vector3(0f, 0f, -b.side);          // faces the street
            float x0 = b.x0, x1 = b.x1;
            float groundTop = b.groundTop;
            float top = b.height;

            // ---------------------------------------------------------- shopfront
            float openL = x0 + b.pierW, openR = x1 - 0.55f;
            float openB = 0.22f, openT = 3.15f;

            // piers either side of the opening
            wall.Quad(P(x0, 0f, z), P(openL, 0f, z), P(openL, groundTop, z), P(x0, groundTop, z), n, 3f);
            wall.Quad(P(openR, 0f, z), P(x1, 0f, z), P(x1, groundTop, z), P(openR, groundTop, z), n, 3f);
            // band above the opening
            wall.Quad(P(openL, openT, z), P(openR, openT, z), P(openR, groundTop, z), P(openL, groundTop, z), n, 3f);
            // sill band under the glass
            wall.Quad(P(openL, 0f, z), P(openR, 0f, z), P(openR, openB, z), P(openL, openB, z), n, 3f);

            // the opening itself: reveal going back, glass at the back of it
            float back = z + b.side * 0.45f;
            Vector3 nz = new Vector3(0f, 0f, b.side);
            wall.Quad(P(openL, openB, z), P(openL, openT, z), P(openL, openT, back), P(openL, openB, back), new Vector3(b.side, 0f, 0f), 3f);
            wall.Quad(P(openR, openB, z), P(openR, openT, z), P(openR, openT, back), P(openR, openB, back), new Vector3(-b.side, 0f, 0f), 3f);
            wall.Quad(P(openL, openT, z), P(openR, openT, z), P(openR, openT, back), P(openL, openT, back), new Vector3(0f, -1f, 0f), 3f);
            wall.Quad(P(openL, openB, z), P(openR, openB, z), P(openR, openB, back), P(openL, openB, back), new Vector3(0f, 1f, 0f), 3f);
            glass.Quad(P(openL, openB, back), P(openR, openB, back), P(openR, openT, back), P(openL, openT, back), nz, 3f);
            // a lit interior a little behind the glass, so a shopfront is not a black hole
            if (Random.value < 0.78f)
            {
                float ib = openB + 0.25f, it = openT - 0.35f;
                glow.Quad(P(openL + 0.35f, ib, back + b.side * 0.30f), P(openR - 0.35f, ib, back + b.side * 0.30f),
                          P(openR - 0.35f, it, back + b.side * 0.30f), P(openL + 0.35f, it, back + b.side * 0.30f), nz, 2f);
            }
            // mullions across the glass
            for (int mi = 1; mi <= 3; mi++)
            {
                float mx = Mathf.Lerp(openL, openR, mi / 4f);
                metal.Box(new Vector3(mx - 0.04f, openB, z - b.side * 0.02f),
                          new Vector3(mx + 0.04f, openT, z + b.side * 0.06f));
            }
            metal.Box(new Vector3(openL, openT - 0.06f, z - b.side * 0.02f), new Vector3(openR, openT, z + b.side * 0.06f));

            // fascia above the shopfront, the band the bakery and street name decals sit on
            trim.Box(new Vector3(x0 + 0.1f, groundTop, z - b.side * 0.16f),
                     new Vector3(x1 - 0.1f, groundTop + 0.55f, z + b.side * 0.02f));
            // a step under the shopfront
            trim.Box(new Vector3(openL - 0.1f, 0f, z - b.side * 0.34f),
                     new Vector3(openR + 0.1f, 0.22f, z + b.side * 0.02f));

            // ---------------------------------------------------------- upper floors
            float y = groundTop + 0.55f;
            int floor = 0;
            while (y + 3.2f < top - 1.0f)
            {
                float fh = Random.Range(3.0f, 3.35f);
                float fy = y;
                float fy1 = y + fh;

                // bays
                int bays = Mathf.Max(2, Mathf.RoundToInt((x1 - x0) / 2.6f));
                float pitch = (x1 - x0) / bays;
                for (int i = 0; i < bays; i++)
                {
                    float bx0 = x0 + i * pitch;
                    float bx1 = bx0 + pitch;
                    float wx0 = bx0 + (pitch - WindowW) * 0.5f;
                    float wx1 = wx0 + WindowW;
                    float wy0 = fy + WindowSill;
                    float wy1 = wy0 + WindowH;

                    // wall around the hole
                    wall.Quad(P(bx0, fy, z), P(wx0, fy, z), P(wx0, fy1, z), P(bx0, fy1, z), n, 3f);
                    wall.Quad(P(wx1, fy, z), P(bx1, fy, z), P(bx1, fy1, z), P(wx1, fy1, z), n, 3f);
                    wall.Quad(P(wx0, fy, z), P(wx1, fy, z), P(wx1, wy0, z), P(wx0, wy0, z), n, 3f);
                    wall.Quad(P(wx0, wy1, z), P(wx1, wy1, z), P(wx1, fy1, z), P(wx0, fy1, z), n, 3f);

                    // recess: reveals on four sides, glass at the back
                    float wz = z + b.side * Recess;
                    wall.Quad(P(wx0, wy0, z), P(wx0, wy1, z), P(wx0, wy1, wz), P(wx0, wy0, wz), new Vector3(b.side, 0f, 0f), 3f);
                    wall.Quad(P(wx1, wy0, z), P(wx1, wy1, z), P(wx1, wy1, wz), P(wx1, wy0, wz), new Vector3(-b.side, 0f, 0f), 3f);
                    wall.Quad(P(wx0, wy1, z), P(wx1, wy1, z), P(wx1, wy1, wz), P(wx0, wy1, wz), new Vector3(0f, -1f, 0f), 3f);
                    wall.Quad(P(wx0, wy0, z), P(wx1, wy0, z), P(wx1, wy0, wz), P(wx0, wy0, wz), new Vector3(0f, 1f, 0f), 3f);
                    glass.Quad(P(wx0, wy0, wz), P(wx1, wy0, wz), P(wx1, wy1, wz), P(wx0, wy1, wz), nz, 2f);

                    // sill and lintel, the two things that make the recess read
                    trim.Box(new Vector3(wx0 - 0.09f, wy0 - 0.10f, z - b.side * SillOut),
                             new Vector3(wx1 + 0.09f, wy0, z + b.side * 0.02f));
                    trim.Box(new Vector3(wx0 - 0.07f, wy1, z - b.side * 0.11f),
                             new Vector3(wx1 + 0.07f, wy1 + 0.17f, z + b.side * 0.02f));

                    // a few windows have a light on behind them
                    if (Random.value < 0.26f)
                    {
                        glow.Quad(P(wx0 + 0.06f, wy0 + 0.06f, wz + b.side * 0.01f), P(wx1 - 0.06f, wy0 + 0.06f, wz + b.side * 0.01f),
                                  P(wx1 - 0.06f, wy1 - 0.06f, wz + b.side * 0.01f), P(wx0 + 0.06f, wy1 - 0.06f, wz + b.side * 0.01f), nz, 2f);
                    }

                    // a few windows open, a few with shutters
                    float roll = Random.value;
                    if (roll < 0.10f)
                    {
                        metal.Quad(P(wx0, wy0, wz), P(wx1, wy0, wz), P(wx1, wy0 + WindowH * 0.55f, wz), P(wx0, wy0 + WindowH * 0.55f, wz), nz, 2f);
                    }
                    else if (roll < 0.18f)
                    {
                        // shutter panel parked beside the window
                        metal.Box(new Vector3(wx1 + 0.06f, wy0 - 0.05f, z - b.side * 0.07f),
                                  new Vector3(wx1 + 0.06f + WindowW * 0.55f, wy1 + 0.05f, z - b.side * 0.02f));
                    }

                    // AC unit under some windows
                    if (Random.value < 0.12f && fy - 0.6f > groundTop + 0.6f)
                    {
                        metal.BoxCentered((wx0 + wx1) * 0.5f, wy0 - 0.45f, z - b.side * 0.22f, 0.72f, 0.5f, 0.42f);
                    }
                }

                // cornice band between floors
                trim.Box(new Vector3(x0, fy - 0.09f, z - b.side * CorniceOut),
                         new Vector3(x1, fy + 0.13f, z + b.side * 0.02f));

                // balcony on some upper floors
                if (floor > 0 && Random.value < 0.22f)
                {
                    float bcx = (x0 + x1) * 0.5f;
                    float bw = Mathf.Min(2.4f, (x1 - x0) - 1.2f);
                    float by = fy + 0.15f;
                    trim.BoxCentered(bcx, by, z - b.side * 0.55f, bw, 0.16f, 1.0f);
                    for (int r = 0; r < 3; r++)
                    {
                        float ry = by + 0.35f + r * 0.32f;
                        metal.BoxCentered(bcx, ry, z - b.side * 1.02f, bw, 0.05f, 0.05f);
                    }
                    metal.BoxCentered(bcx - bw * 0.5f + 0.05f, by + 0.55f, z - b.side * 1.02f, 0.06f, 1.1f, 0.06f);
                    metal.BoxCentered(bcx + bw * 0.5f - 0.05f, by + 0.55f, z - b.side * 1.02f, 0.06f, 1.1f, 0.06f);
                    // shadow shelf under the balcony, so the wall goes dark under it
                    wall.Quad(P(bcx - bw * 0.5f, by - 0.02f, z - b.side * 1.0f),
                              P(bcx + bw * 0.5f, by - 0.02f, z - b.side * 1.0f),
                              P(bcx + bw * 0.5f, by - 0.02f, z), P(bcx - bw * 0.5f, by - 0.02f, z), new Vector3(0f, -1f, 0f), 3f);
                }

                y = fy1;
                floor++;
            }

            // ---------------------------------------------------------- top
            // parapet, so the building has an edge instead of a cut
            wall.Quad(P(x0, y, z), P(x1, y, z), P(x1, top, z), P(x0, top, z), n, 3f);
            trim.Box(new Vector3(x0 - 0.06f, top, z - b.side * 0.22f),
                     new Vector3(x1 + 0.06f, top + 0.16f, z + b.side * 0.02f));
            trim.Box(new Vector3(x0 - 0.06f, top + 0.16f, z - b.side * 0.10f),
                     new Vector3(x1 + 0.06f, top + 0.85f, z + b.side * 0.02f));

            // ---------------------------------------------------------- pipes
            int pipes = Random.Range(1, 3);
            for (int i = 0; i < pipes; i++)
            {
                float px = Mathf.Lerp(x0 + 0.35f, x1 - 0.35f, Random.value);
                metal.Box(new Vector3(px - 0.06f, 0.2f, z - b.side * 0.14f),
                          new Vector3(px + 0.06f, top + 0.1f, z - b.side * 0.02f));
            }

            // quoins at the building edge, so two buildings do not blend into one wall
            for (float qy = groundTop + 0.8f; qy < top - 0.4f; qy += 0.75f)
            {
                trim.Box(new Vector3(x0 - 0.02f, qy, z - b.side * 0.09f),
                         new Vector3(x0 + 0.42f, qy + 0.34f, z + b.side * 0.02f));
            }
        }

        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, z); }

        static Material MaterialFor(string name, Color tint, bool useConcrete)
        {
            Shader std = Shader.Find("Standard");
            if (std == null) return null;
            Material m = new Material(std);
            m.name = name;
            m.color = tint;
            if (useConcrete)
            {
                Texture2D diff = Resources.Load<Texture2D>("Textures/concrete_diff");
                Texture2D nor = Resources.Load<Texture2D>("Textures/concrete_nor");
                if (diff != null) m.mainTexture = diff;
                if (nor != null) { m.SetTexture("_BumpMap", nor); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 0.8f); }
                m.SetFloat("_Glossiness", 0.22f);
                m.SetFloat("_Metallic", 0f);
            }
            else if (name.StartsWith("Wall"))
            {
                Texture2D diff = Resources.Load<Texture2D>("Textures/facade_plaster_diff");
                Texture2D nor = Resources.Load<Texture2D>("Textures/facade_plaster_nor");
                if (diff != null) m.mainTexture = diff;
                if (nor != null) { m.SetTexture("_BumpMap", nor); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 0.7f); }
                m.SetFloat("_Glossiness", 0.18f);
                m.SetFloat("_Metallic", 0f);
            }
            else if (name == "Glass")
            {
                m.SetFloat("_Glossiness", 0.88f);
                m.SetFloat("_Metallic", 0.35f);
            }
            else
            {
                m.SetFloat("_Glossiness", 0.28f);
                m.SetFloat("_Metallic", 0.05f);
            }
            return m;
        }
    }
}
