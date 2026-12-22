using UnityEngine;

namespace TLD
{
    /// The character library splits each body into several material slots - skin, hair,
    /// shirt, suit, shoes - but all of those slots sample one 256px atlas. The FBX
    /// conversion keeps the UVs and keeps one slot's texture link and drops the rest, so a
    /// business man arrives with a textured face and an untextured white shirt, and reads
    /// as a glowing mannequin at night.
    ///
    /// The repair is not to invent colours: it is to put the atlas back on every slot, so
    /// each slot samples the region its UVs already point at.
    public static class CharacterSkin
    {
        public static int Repair(Renderer r, string resourceFolder)
        {
            if (r == null) return 0;
            Material[] mats = r.sharedMaterials;
            if (mats == null || mats.Length == 0) return 0;

            // Prefer a texture that is already on one of the slots: that is the atlas.
            Texture atlas = null;
            for (int k = 0; k < mats.Length; k++)
            {
                if (mats[k] != null && mats[k].mainTexture != null)
                {
                    atlas = mats[k].mainTexture;
                    break;
                }
            }
            if (atlas == null && !string.IsNullOrEmpty(resourceFolder))
            {
                Texture2D[] all = Resources.LoadAll<Texture2D>(resourceFolder);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] == null) continue;
                    string n = all[i].name.ToLowerInvariant();
                    if (n.EndsWith("_n") || n.Contains("normal") || n.Contains("_spec") || n.Contains("_rough")) continue;
                    atlas = all[i];
                    break;
                }
            }
            if (atlas == null) return 0;

            // Name-based colours as well as the atlas: the atlas is mostly white where the
            // clothing regions sit, so a slot that samples one of those renders white no
            // matter which texture is on it. The material name says what the surface is.
            int fixedSlots = 0;
            for (int k = 0; k < mats.Length; k++)
            {
                Material m = mats[k];
                if (m == null) continue;
                bool needsTexture = m.mainTexture == null;
                bool unlit = m.shader == null || !m.shader.name.StartsWith("Standard");
                if (!needsTexture && !unlit) continue;

                Material n2 = m;
                if (unlit)
                {
                    Shader std = Shader.Find("Standard");
                    if (std == null) continue;
                    n2 = new Material(std);
                    n2.name = m.name + "_std";
                    n2.SetFloat("_Glossiness", 0.22f);
                    n2.SetFloat("_Metallic", 0f);
                }
                n2.mainTexture = atlas;
                n2.color = ColourFor(m.name);
                n2.DisableKeyword("_EMISSION");
                mats[k] = n2;
                fixedSlots++;
            }
            if (fixedSlots > 0) r.sharedMaterials = mats;
            return fixedSlots;
        }

        /// A material name in this library says what the surface is. Colours sit in the
        /// street's range, not at white: a white shirt on a night street is the brightest
        /// thing in frame and reads as a mistake.
        static Color ColourFor(string materialName)
        {
            string n = materialName.ToLowerInvariant();
            if (n.Contains("skin") || n.Contains("body") || n.Contains("hand")) return new Color(0.62f, 0.47f, 0.37f, 1f);
            if (n.Contains("face") || n.Contains("head")) return new Color(0.66f, 0.50f, 0.40f, 1f);
            if (n.Contains("hair") || n.Contains("beard")) return new Color(0.14f, 0.11f, 0.09f, 1f);
            if (n.Contains("shirt") || n.Contains("tee") || n.Contains("top")) return new Color(0.52f, 0.52f, 0.50f, 1f);
            if (n.Contains("suit") || n.Contains("jacket") || n.Contains("coat")) return new Color(0.16f, 0.16f, 0.18f, 1f);
            if (n.Contains("tie")) return new Color(0.28f, 0.07f, 0.10f, 1f);
            if (n.Contains("trouser") || n.Contains("jean") || n.Contains("pant")) return new Color(0.18f, 0.19f, 0.23f, 1f);
            if (n.Contains("leather") || n.Contains("shoe") || n.Contains("boot")) return new Color(0.09f, 0.09f, 0.10f, 1f);
            if (n.Contains("sole")) return new Color(0.06f, 0.06f, 0.07f, 1f);
            return new Color(0.42f, 0.41f, 0.40f, 1f);
        }
    }
}
