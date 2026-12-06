using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// 自动强制 Assets/Resources/UIKit/ 与主菜单主视觉贴图遵循 docs/art-direction.md 第 5 节导入规范：
    /// Sprite (2D and UI)、Bilinear 过滤、关闭 Mipmap、Clamp 环绕、FullRect、开启透明通道优化。
    /// </summary>
    public sealed class UiKitTextureImportPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return;
            }

            string normalized = assetPath.Replace('\\', '/');
            bool isUiKit = normalized.StartsWith("Assets/Resources/UIKit/", System.StringComparison.OrdinalIgnoreCase)
                || normalized.StartsWith("Assets/DeferredAssets/UIKit/", System.StringComparison.OrdinalIgnoreCase);
            bool isMainMenuKeyArt = normalized.Equals("Assets/Resources/Sprites/UI/MainMenu_KeyArt.png", System.StringComparison.OrdinalIgnoreCase);
            if (!isUiKit && !isMainMenuKeyArt)
            {
                return;
            }

            var importer = assetImporter as TextureImporter;
            if (importer == null)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.maxTextureSize = 2048;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spritePixelsPerUnit = 100f;
            importer.SetTextureSettings(settings);
        }
    }
}
