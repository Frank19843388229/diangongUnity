using System;
using UnityEditor;
using UnityEngine;

namespace UnityImageDealWith.Editor
{
    /// <summary>
    /// 将 UnitySprites / DeviceSprites 目录中的图片自动按 2D 精灵导入。
    /// 放置位置：Assets 下任意名为 Editor 的文件夹。
    /// </summary>
    public sealed class DeviceSpriteImportPolicy : AssetPostprocessor
    {
        private const float PixelsPerUnit = 100f;
        private const int MaxTextureSize = 2048;

        private void OnPreprocessTexture()
        {
            if (!IsDeviceSpritePath(assetPath))
            {
                return;
            }

            if (assetImporter is TextureImporter textureImporter)
            {
                ConfigureSpriteImporter(textureImporter);
            }
        }

        [MenuItem("Tools/器件精灵/重新导入 UnitySprites")]
        public static void ReimportAllDeviceSprites()
        {
            int processedCount = 0;

            string[] guids = AssetDatabase.FindAssets("t:Texture2D");
            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!IsDeviceSpritePath(assetPath))
                {
                    continue;
                }

                if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter textureImporter))
                {
                    continue;
                }

                ConfigureSpriteImporter(textureImporter);
                textureImporter.SaveAndReimport();
                processedCount++;
            }

            AssetDatabase.Refresh();
            Debug.Log($"[器件精灵] 已重新导入 {processedCount} 张精灵图。");
        }

        private static bool IsDeviceSpritePath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return false;
            }

            string normalizedPath = assetPath.Replace('\\', '/');
            return normalizedPath.IndexOf("/UnitySprites/", StringComparison.OrdinalIgnoreCase) >= 0
                   || normalizedPath.IndexOf("/DeviceSprites/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void ConfigureSpriteImporter(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;

            // alignment / spriteMeshType / nPOTScale 只在 TextureImporterSettings 里暴露
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.npotScale = TextureImporterNPOTScale.None;
            importer.SetTextureSettings(settings);

            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;

            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.anisoLevel = 1;

            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.crunchedCompression = false;
            importer.compressionQuality = 100;
            importer.maxTextureSize = MaxTextureSize;
            importer.isReadable = false;

            importer.spriteBorder = Vector4.zero;
        }
    }
}
