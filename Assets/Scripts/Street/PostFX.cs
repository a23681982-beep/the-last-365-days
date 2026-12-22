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
        // Exposure is stated in EV, the way a camera states it. The tonemapper in the
        // shader is ACES-fitted and normalised so that 13 EV of daylight lands sunlit
        // concrete just under white; exposureCalibration absorbs the difference between
        // this scene's sun intensity and real-world luminance.
        public float exposureEV = 13f;
        public float exposureCalibration = 1.55f;
        public float exposure = 1f;
        public float contrast = 1.06f;
        public float saturation = 1.04f;
        public float bloomIntensity = 0.85f;
        public float bloomThreshold = 0.72f;
        public float vignette = 0.42f;
        public float grain = 0.035f;
        public Color shadowTint = new Color(0.94f, 0.97f, 1.05f, 1f);
        public Color highlightTint = new Color(1.04f, 1.00f, 0.97f, 1f);

        // Distance atmosphere. The colour is the sky's, so geometry dissolves into
        // the horizon instead of stopping at a wall of fog.
        public float fogStart = 6f;
        public float fogEnd = 150f;
        public Color fogNearColor = new Color(0.115f, 0.130f, 0.165f, 1f);
        public Color fogFarColor = new Color(0.42f, 0.36f, 0.34f, 1f);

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
            Camera cam = GetComponent<Camera>();
            if (cam != null) cam.depthTextureMode = cam.depthTextureMode | DepthTextureMode.Depth;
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
            mat.SetFloat("_Exposure", exposure * exposureCalibration * Mathf.Pow(2f, exposureEV - 13f));
            mat.SetFloat("_Contrast", contrast);
            mat.SetFloat("_Saturation", saturation);
            mat.SetFloat("_BloomIntensity", bloomIntensity);
            mat.SetFloat("_Vignette", vignette);
            mat.SetFloat("_Grain", grain);
            mat.SetColor("_ShadowTint", shadowTint);
            mat.SetColor("_HighlightTint", highlightTint);
            mat.SetVector("_FogNear", new Vector4(fogNearColor.r, fogNearColor.g, fogNearColor.b, 1f));
            mat.SetVector("_FogFar", new Vector4(fogFarColor.r, fogFarColor.g, fogFarColor.b, Mathf.Max(fogStart + 1f, fogEnd)));
            mat.SetFloat("_FogStart", fogStart);
            Graphics.Blit(src, dst, mat, 2);

            RenderTexture.ReleaseTemporary(small);
            RenderTexture.ReleaseTemporary(blur);
        }
    }
}
