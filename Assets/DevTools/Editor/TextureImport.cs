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
                ti.maxTextureSize = 2048;   // 2K photo scans on the ground and walls you walk past
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                if (name.EndsWith("_n"))
                    ti.textureType = TextureImporterType.NormalMap;
                else if (name.EndsWith("_g") || name.EndsWith("_h"))
                    ti.sRGBTexture = false;
                if (name == "Dirt" || name == "Streaks")
                    ti.wrapModeV = TextureWrapMode.Clamp;   // the grubby strip: tiles along, fades across
                if (name == "Leaves" || name == "Frond" || name == "ChainLink" || name == "Graffiti" || name == "Grime")
                {
                    // alpha-cutout cards: keep the alpha, and keep thin leaves and wire from vanishing in the distance
                    ti.alphaSource = TextureImporterAlphaSource.FromInput;
                    ti.alphaIsTransparency = true;
                    ti.mipMapsPreserveCoverage = true;
                    ti.alphaTestReferenceValue = 0.5f;
                    ti.anisoLevel = 4;
                    if (name != "ChainLink")
                        ti.wrapMode = TextureWrapMode.Clamp;
                }
            }
            else if (p.Contains("/Resources/Signs/"))
            {
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.anisoLevel = 4;
                ti.maxTextureSize = 2048;
            }
            else if (p.Contains("/Resources/Sky/CloudDome"))
            {
                // the baked cloud dome tiles both ways and carries data in its channels: it must not get the panorama rules below
                // (no mips, clamped V, compressed). Ticket 206 showed every cloud smeared into streaks because V was clamped.
                ti.sRGBTexture = false;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 4;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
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
