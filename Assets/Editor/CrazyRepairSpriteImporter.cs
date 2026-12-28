using UnityEditor;
using UnityEngine;

namespace CrazyRepair.Editor
{
    /// <summary>
    /// Ensures all PNG assets in Assets/Art/ are imported as uncompressed 2D/UI Sprites,
    /// with 9-slice borders preserved on resizable glossy mode card backgrounds.
    /// </summary>
    public class CrazyRepairSpriteImporter : AssetPostprocessor
    {
        private const string ArtPrefix = "Assets/Art/";
        private const string ModeCardPrefix = "Assets/Art/UI/Mode_Card_";
        private const string NavDockPath = "Assets/Art/UI/Nav_Dock_Bg_HD.png";
        private const string NavTabPrefix = "Assets/Art/UI/Nav_Tab_";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtPrefix))
                return;

            TextureImporter importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            if (assetPath.StartsWith(ModeCardPrefix))
            {
                // 1242x518 2x-retina glossy 3D cards: keep corner radii & bottom lip crisp across aspect ratios
                importer.spriteBorder = new Vector4(120f, 120f, 120f, 110f);
            }
            else if (assetPath == NavDockPath)
            {
                importer.spriteBorder = new Vector4(84f, 80f, 84f, 80f);
            }
            else if (assetPath.StartsWith(NavTabPrefix))
            {
                importer.spriteBorder = new Vector4(92f, 92f, 92f, 92f);
            }
        }
    }
}
