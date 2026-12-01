using UnityEditor;

namespace PalmCity.DevTools
{
    /// <summary>Import settings for the Blender shopfronts in Assets/Resources/Shopfronts: readable meshes (the game splits
    /// them per material so the city merge can batch them), embedded textures and materials, no rig, cameras or lights.</summary>
    public class ShopfrontImport : AssetPostprocessor
    {
        const string Root = "Assets/Resources/Shopfronts/";

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root))
                return;
            var importer = (ModelImporter)assetImporter;
            importer.isReadable = true;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.useFileScale = true;
            importer.globalScale = 1f;
        }
    }
}
