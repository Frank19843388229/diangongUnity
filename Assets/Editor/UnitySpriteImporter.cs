using UnityEditor;
using UnityEngine;

public static class UnitySpriteImporter
{
    [MenuItem("Assets/UnityImageDealWith/配置为 Sprite")]
    [MenuItem("Tools/UnityImageDealWith/将选中图片配置为 Sprite")]
    public static void ConfigureSelectedSprites()
    {
        Texture2D[] textures = Selection.GetFiltered<Texture2D>(SelectionMode.Assets);

        if (textures.Length == 0)
        {
            EditorUtility.DisplayDialog(
                "配置 Sprite",
                "请先在 Project 窗口选中一张或多张图片。",
                "确定");
            return;
        }

        int count = 0;

        foreach (Texture2D texture in textures)
        {
            string path = AssetDatabase.GetAssetPath(texture);

            if (ConfigureSprite(path))
            {
                count++;
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[UnitySpriteImporter] 已完成 {count} 张图片的 Sprite 导入配置。");
    }

    private static bool ConfigureSprite(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;

        if (importer == null)
        {
            Debug.LogWarning($"[UnitySpriteImporter] 无法获取 TextureImporter：{path}");
            return false;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;

        // alignment / pivot / spriteMeshType 只在 TextureImporterSettings 里暴露
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        settings.spritePivot = new Vector2(0.5f, 0.5f);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);

        importer.SaveAndReimport();
        return true;
    }
}
