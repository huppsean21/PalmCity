using UnityEditor;
using UnityEngine;

namespace PalmCity.DevTools
{
    /// <summary>
    /// Import settings for the downloaded people models (Assets/Resources/People):
    /// simple "legacy" animation clips that code can play by name, and crisp colour-palette textures.
    /// </summary>
    [InitializeOnLoad]
    public class PeopleImport : AssetPostprocessor
    {
        // models that were imported before this script existed are imported again with the right settings
        static PeopleImport()
        {
            EditorApplication.delayCall += Fix;
            EditorApplication.update += FixOnce;
        }

        static bool s_done;
        static void FixOnce()
        {
            if (s_done || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            s_done = true;
            EditorApplication.update -= FixOnce;
            Fix();
        }

        static void Fix()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Resources/People" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer != null && importer.animationType != ModelImporterAnimationType.Legacy)
                {
                    importer.animationType = ModelImporterAnimationType.Legacy;
                    importer.SaveAndReimport();
                }
            }
        }

        void OnPreprocessModel()
        {
            if (!assetPath.Contains("Resources/People/"))
                return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("Resources/People/"))
                return;
            var importer = (TextureImporter)assetImporter;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
        }
    }
}
