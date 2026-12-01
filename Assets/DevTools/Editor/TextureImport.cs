using UnityEditor;
using UnityEngine;

namespace PalmCity.DevTools
{
    /// <summary>
    /// Import settings for the photographed surface textures, signs and sky: normal maps marked as normal maps,
    /// gloss and glow maps kept linear, everything capped in size so the game stays light.
    /// </summary>
    public class TextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            var ti = (TextureImporter)assetImporter;
            if (p.Contains("/Resources/Textures/"))
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(p);
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.anisoLevel = 8;
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                if (name.EndsWith("_n"))
                    ti.textureType = TextureImporterType.NormalMap;
                else if (name.EndsWith("_g"))
                    ti.sRGBTexture = false;
            }
            else if (p.Contains("/Resources/Signs/"))
            {
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.anisoLevel = 4;
                ti.maxTextureSize = 2048;
            }
            else if (p.Contains("/Resources/Sky/"))
            {
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.wrapModeV = TextureWrapMode.Clamp;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
            }
        }
    }
}
