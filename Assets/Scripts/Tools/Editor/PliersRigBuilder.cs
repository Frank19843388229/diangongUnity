using System.IO;
using Diangong.Tools;
using UnityEditor;
using UnityEngine;

namespace Diangong.Tools.Editor
{
    /// <summary>
    /// 把“尖嘴钳/零件”目录下的两张全画布 PNG 绑定成同一个转轴的 2D Rig。
    /// 所有图片保持 1993×2048，轴心统一为 alignment.json 对应的归一化坐标。
    /// </summary>
    public static class PliersRigBuilder
    {
        const string ArtDir = "Assets/Art/Items/尖嘴钳";
        const string PartDir = ArtDir + "/零件";
        const string ArmAPath = PartDir + "/尖嘴钳_A_上手柄下钳口.png";
        const string ArmBPath = PartDir + "/尖嘴钳_B_下手柄上钳口.png";
        const string PrefabPath = ArtDir + "/尖嘴钳_Rig.prefab";

        // 导出画布 1993×2048，轴心来自 alignment.json；y 已按 Unity 从底部计算。
        static readonly Vector2 Pivot = new Vector2(0.316629f, 0.497196f);

        [MenuItem("Tools/电工仿真/尖嘴钳/生成尖嘴钳动画 Rig")]
        public static void Build()
        {
            ConfigureSprite(ArmAPath);
            ConfigureSprite(ArmBPath);
            AssetDatabase.Refresh();

            Sprite spriteA = AssetDatabase.LoadAssetAtPath<Sprite>(ArmAPath);
            Sprite spriteB = AssetDatabase.LoadAssetAtPath<Sprite>(ArmBPath);

            if (spriteA == null || spriteB == null)
            {
                EditorUtility.DisplayDialog(
                    "尖嘴钳 Rig 生成失败",
                    "找不到钳身 A/B 贴图，请检查：\n" + ArmAPath + "\n" + ArmBPath,
                    "确定");
                return;
            }

            GameObject root = new GameObject("尖嘴钳_Rig");
            PliersRig2D rig = root.AddComponent<PliersRig2D>();
            rig.maxOpenAngle = 12f;
            rig.signA = 1f;
            rig.signB = -1f;

            // 两个零件都自带完整转轴圆盘；B 在下、A 在上。
            rig.armB = CreatePart(root.transform, "钳身B_下手柄上钳口", spriteB, 10);
            rig.armA = CreatePart(root.transform, "钳身A_上手柄下钳口", spriteA, 11);

            rig.SetOpenImmediate(0f);

            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath) ?? ArtDir);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab != null)
            {
                EditorGUIUtility.PingObject(prefab);
                Selection.activeObject = prefab;
            }

            Debug.Log("[尖嘴钳] 动画 Rig 已生成：" + PrefabPath);
        }

        static Transform CreatePart(Transform parent, string name, Sprite sprite, int sortingOrder)
        {
            GameObject go = new GameObject(name, typeof(SpriteRenderer));
            Transform t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;

            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            sr.maskInteraction = SpriteMaskInteraction.None;
            return t;
        }

        static void ConfigureSprite(string path)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                return;

            bool changed = false;

            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                changed = true;
            }

            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }

            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                changed = true;
            }

            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                changed = true;
            }

            // 9 = Custom；两张图必须使用同一个轴心。（alignment 只在 TextureImporterSettings 里暴露）
            var importerSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(importerSettings);
            if (importerSettings.spriteAlignment != (int)SpriteAlignment.Custom || importerSettings.spritePivot != Pivot)
            {
                importerSettings.spriteAlignment = (int)SpriteAlignment.Custom;
                importerSettings.spritePivot = Pivot;
                importer.SetTextureSettings(importerSettings);
                changed = true;
            }

            if (changed)
                importer.SaveAndReimport();
        }
    }
}
