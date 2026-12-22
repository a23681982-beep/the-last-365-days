using UnityEngine;

namespace TLD
{
    /// Colour grade, bloom, vignette and grain, drawn by a shader that lives in
    /// this project. If the shader cannot compile on this GPU the component
    /// switches itself off and the camera renders normally instead of magenta.
    [ExecuteInEditMode]
    [RequireComponent(typeof(Camera))]
    public class PostFX : MonoBehaviour
    {
        public float exposure = 1.06f;
        public float contrast = 1.06f;
        public float saturation = 1.04f;
        public float bloomIntensity = 0.85f;
        public float bloomThreshold = 0.72f;
        public float vignette = 0.42f;
        public float grain = 0.035f;
        public Color shadowTint = new Color(0.86f, 0.94f, 1.08f, 1f);
        public Color highlightTint = new Color(1.08f, 1.00f, 0.90f, 1f);

        Material mat;
        bool usable = false;
        bool checkedShader = false;

        void OnEnable()
        {
            checkedShader = false;
        }

        void CheckShader()
        {
            checkedShader = true;
            Shader s = Shader.Find("Hidden/TLD/PostFX");
            if (s == null)
            {
                usable = false;
                Debug.LogWarning("[TLD] PostFX shader not found. Camera renders ungraded.");
                return;
            }
            if (!s.isSupported)
            {
                usable = false;
                Debug.LogWarning("[TLD] PostFX shader not supported on this GPU. Camera renders ungraded.");
                return;
            }
            mat = new Material(s);
            mat.hideFlags = HideFlags.HideAndDontSave;
            usable = true;
            Debug.Log("[TLD] PostFX active.");
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (!checkedShader) CheckShader();
            if (!usable || mat == null)
            {
                Graphics.Blit(src, dst);
                return;
            }

            int w = Mathf.Max(1, src.width / 4);
            int h = Mathf.Max(1, src.height / 4);
            RenderTexture small = RenderTexture.GetTemporary(w, h, 0, src.format);
            RenderTexture blur = RenderTexture.GetTemporary(w, h, 0, src.format);

            mat.SetFloat("_Threshold", bloomThreshold);
            Graphics.Blit(src, small, mat, 0);

            mat.SetVector("_BlurDir", new Vector4(1.4f / w, 0f, 0f, 0f));
            Graphics.Blit(small, blur, mat, 1);
            mat.SetVector("_BlurDir", new Vector4(0f, 1.4f / h, 0f, 0f));
            Graphics.Blit(blur, small, mat, 1);

            mat.SetTexture("_BloomTex", small);
            mat.SetFloat("_Exposure", exposure);
            mat.SetFloat("_Contrast", contrast);
            mat.SetFloat("_Saturation", saturation);
            mat.SetFloat("_BloomIntensity", bloomIntensity);
            mat.SetFloat("_Vignette", vignette);
            mat.SetFloat("_Grain", grain);
            mat.SetColor("_ShadowTint", shadowTint);
            mat.SetColor("_HighlightTint", highlightTint);
            Graphics.Blit(src, dst, mat, 2);

            RenderTexture.ReleaseTemporary(small);
            RenderTexture.ReleaseTemporary(blur);
        }
    }
}
