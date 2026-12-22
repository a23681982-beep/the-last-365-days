using UnityEngine;

namespace TLD
{
    /// Real photoscanned materials, CC0, from ambientCG (2K colour + normal maps).
    ///
    /// Every surface in this street used to be one hand-painted texture tinted four ways,
    /// which is why it read as a computer image no matter how the light was tuned. These
    /// are photographed surfaces: asphalt, concrete paving, brick, painted plaster, stone
    /// and a painted metal, each with its own colour and normal map.
    ///
    /// Roughness and AO stay as per-material scalars: the Standard shader wants metal and
    /// smoothness packed into one texture, and a runtime-assigned texture would arrive with
    /// the wrong colour space unless an importer setting changed it. Scalar gloss is close
    /// enough here and cannot break.
    public static class PBR
    {
        public struct Surface
        {
            public string set;
            public Color tint;
            public float glossiness;
            public float metallic;
            public Vector2 tiling;
            public float bumpScale;

            public Surface(string set, Color tint, float glossiness, float metallic, Vector2 tiling, float bumpScale)
            {
                this.set = set;
                this.tint = tint;
                this.glossiness = glossiness;
                this.metallic = metallic;
                this.tiling = tiling;
                this.bumpScale = bumpScale;
            }
        }

        public static Surface Asphalt()
        {
            // Wet-looking asphalt: fairly broad, dull sheen, no metal.
            return new Surface("asphalt", new Color(0.62f, 0.62f, 0.64f, 1f), 0.18f, 0f, new Vector2(6f, 24f), 1f);
        }

        public static Surface Concrete()
        {
            return new Surface("concrete", new Color(0.82f, 0.82f, 0.84f, 1f), 0.22f, 0f, new Vector2(4f, 24f), 1f);
        }

        public static Surface Kerb()
        {
            return new Surface("concrete", new Color(1.10f, 1.08f, 1.04f, 1f), 0.24f, 0f, new Vector2(40f, 1f), 1f);
        }

        public static Surface Metal()
        {
            return new Surface("metal", new Color(0.85f, 0.85f, 0.86f, 1f), 0.42f, 0.75f, new Vector2(2f, 2f), 1f);
        }

        /// One of the three facade wall materials, by index, so a row is brick, plaster and
        /// stone in turn instead of the same wall four times.
        public static Surface Facade(int index)
        {
            switch (((index % 3) + 3) % 3)
            {
                case 0:
                    return new Surface("brick", new Color(1f, 1f, 1f, 1f), 0.20f, 0f, new Vector2(1.2f, 1.2f), 1f);
                case 1:
                    return new Surface("plaster", new Color(1f, 1f, 1f, 1f), 0.26f, 0f, new Vector2(1.6f, 1.6f), 1f);
                default:
                    return new Surface("stone", new Color(1f, 1f, 1f, 1f), 0.24f, 0f, new Vector2(1.0f, 1.0f), 1f);
            }
        }

        public static Material Make(string name, Surface s)
        {
            Shader std = Shader.Find("Standard");
            if (std == null) return null;
            Material m = new Material(std);
            m.name = name;
            m.color = s.tint;

            Texture2D colour = Resources.Load<Texture2D>("Textures/PBR/" + s.set + "_color");
            Texture2D normal = Resources.Load<Texture2D>("Textures/PBR/" + s.set + "_normal");
            if (colour != null)
            {
                m.mainTexture = colour;
                m.mainTextureScale = s.tiling;
            }
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.EnableKeyword("_NORMALMAP");
                m.SetFloat("_BumpScale", s.bumpScale);
                m.SetTextureScale("_BumpMap", s.tiling);
            }
            m.SetFloat("_Glossiness", s.glossiness);
            m.SetFloat("_Metallic", s.metallic);
            if (colour == null)
            {
                Debug.LogWarning("[TLD] PBR set missing: " + s.set);
            }
            return m;
        }
    }
}
