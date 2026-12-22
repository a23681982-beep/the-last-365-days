using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TLD
{
    /// Opens the street scene the first time the project is opened, and puts
    /// the character FBX on the Legacy animation path so the walk clip can be
    /// played by a plain Animation component with no Animator setup.
    [InitializeOnLoad]
    public class TLDEditorSetup
    {
        const string ScenePath = "Assets/Scenes/Street.unity";

        const string AdamPath = "Assets/Resources/Models/Adam.fbx";

        static TLDEditorSetup()
        {
            EditorApplication.delayCall += OpenSceneIfNeeded;
            EditorApplication.delayCall += FixAdamImport;
        }

        /// The character must import as Legacy so a plain Animation component can play the
        /// walk clip. OnPreprocessModel only runs on first import, so if the FBX was imported
        /// before this script existed the setting never applies. This checks the real importer
        /// state and reimports once if it is wrong.
        static void FixAdamImport()
        {
            if (Application.isBatchMode) return;
            ModelImporter importer = AssetImporter.GetAtPath(AdamPath) as ModelImporter;
            if (importer == null) return;
            if (importer.animationType != ModelImporterAnimationType.Legacy || !importer.importAnimation)
            {
                importer.animationType = ModelImporterAnimationType.Legacy;
                importer.importAnimation = true;
                importer.SaveAndReimport();
                Debug.Log("[TLD] Adam.fbx reimported with Legacy animation.");
            }
        }

        static void OpenSceneIfNeeded()
        {
            // Never touch scenes in a headless build: the build script owns that.
            if (Application.isBatchMode) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            UnityEngine.SceneManagement.Scene active = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && active.rootCount == 0)
            {
                if (System.IO.File.Exists(ScenePath))
                {
                    EditorSceneManager.OpenScene(ScenePath);
                    Debug.Log("[TLD] Opened " + ScenePath);
                }
            }
        }
    }

    /// Import settings for the photoscanned material pack and the HDRI. Without this a
    /// normal map arrives as an sRGB colour texture and the surface bumps come out wrong,
    /// and an HDRI arrives gamma-decoded.
    public class TLDTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            if (p.EndsWith(".hdr"))
            {
                TextureImporter hdr = (TextureImporter)assetImporter;
                hdr.textureType = TextureImporterType.Default;
                hdr.sRGBTexture = false;
                hdr.maxTextureSize = 512;
                hdr.wrapMode = TextureWrapMode.Repeat;
                return;
            }
            if (p.Contains("/Resources/Home/"))
            {
                TextureImporter home = (TextureImporter)assetImporter;
                home.maxTextureSize = 512;
                return;
            }
            if (!p.Contains("/Resources/Textures/PBR/")) return;

            TextureImporter ti = (TextureImporter)assetImporter;
            ti.maxTextureSize = 512;
            ti.anisoLevel = 4;
            if (p.EndsWith("_normal.jpg") || p.EndsWith("_normal.png"))
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.sRGBTexture = false;
            }
            else
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
            }
        }
    }

    public class TLDModelImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            string p = assetPath.Replace('\\', '/');
            if (p.EndsWith("Resources/Models/Adam.fbx") || p.Contains("/Resources/Crowd/") || p.Contains("/Resources/People/"))
            {
                ModelImporter mi = (ModelImporter)assetImporter;
                mi.animationType = ModelImporterAnimationType.Legacy;
                mi.importAnimation = true;
                mi.importBlendShapes = false;
                mi.importCameras = false;
                mi.importLights = false;
                mi.importVisibility = false;
            }
            else if (p.Contains("/Resources/CrowdFar/") || p.Contains("/Resources/PeopleFar/"))
            {
                ModelImporter mi = (ModelImporter)assetImporter;
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.importBlendShapes = false;
                mi.importCameras = false;
                mi.importLights = false;
            }
            else if (p.Contains("Resources/Models/Debris_"))
            {
                ModelImporter mi = (ModelImporter)assetImporter;
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.importBlendShapes = false;
                mi.importCameras = false;
                mi.importLights = false;
            }
            else if (p.EndsWith("Resources/Models/Street.fbx"))
            {
                ModelImporter mi = (ModelImporter)assetImporter;
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.importBlendShapes = false;
                mi.importCameras = false;
                mi.importLights = false;
                mi.generateSecondaryUV = false;
            }
        }

        void OnPreprocessTexture()
        {
            TextureImporter ti = assetImporter as TextureImporter;
            if (ti == null) return;
            string p = assetPath.Replace('\\', '/');
            if (p.Contains("/Resources/Textures/") && (p.EndsWith("_nor.jpg") || p.EndsWith("_nor.png")))
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.maxTextureSize = 512;
            }
            else if (p.EndsWith("concrete_mask.png"))
            {
                // metallic in R, smoothness in A: data, not colour
                ti.sRGBTexture = false;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.maxTextureSize = 512;
            }
            else if (p.Contains("/Resources/Decals/"))
            {
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 512;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                if (p.EndsWith("_n.png"))
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.sRGBTexture = false;
                }
                else
                {
                    ti.alphaSource = TextureImporterAlphaSource.FromInput;
                    ti.alphaIsTransparency = true;
                }
            }
            else if (p.EndsWith("adam_normal.png"))
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.maxTextureSize = 512;
            }
            else if (p.EndsWith("adam_basecolor.png"))
            {
                ti.maxTextureSize = 512;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            else if (p.Contains("/Resources/Backdrops/"))
            {
                ti.maxTextureSize = 512;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.mipmapEnabled = false;
            }
        }
    }
}
