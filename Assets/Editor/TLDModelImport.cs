using UnityEditor;
using UnityEngine;

namespace TheLast365Days.EditorTools
{
    /// The street and the character are loaded from Resources at runtime and need
    /// readable meshes: the street's MeshCollider cannot be built otherwise, and
    /// collision silently disappears in the player. This runs on every import,
    /// including a fresh batch-mode import on CI.
    public class TLDModelImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            string path = assetPath.ToLowerInvariant().Replace('\\', '/');
            if (!path.Contains("/resources/models/")) return;

            ModelImporter importer = assetImporter as ModelImporter;
            if (importer == null) return;

            if (!importer.isReadable)
            {
                importer.isReadable = true;
                Debug.Log("[TLD] Enabled Read/Write on " + assetPath);
            }
        }
    }
}
