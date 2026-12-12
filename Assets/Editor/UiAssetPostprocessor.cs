using UnityEditor;
using UnityEngine;

namespace TacticalArena.EditorTools
{
    /// <summary>Import rules for Assets/Resources/UI: keep exact pixel sizes and crisp edges.</summary>
    public class UiAssetPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/UI/")) return;
            TextureImporter ti = (TextureImporter)assetImporter;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.alphaIsTransparency = true;
            // Weapon icons are shown at very different sizes, photos at about 1:1.
            ti.mipmapEnabled = assetPath.Contains("Weapon_");
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
