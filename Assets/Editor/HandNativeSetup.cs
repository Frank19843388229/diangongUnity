// ---------------------------------------------------------------------------
// HandNativeSetup.cs
// 作用：把手部 12 张分层 PNG 配成「Sprite + 自定义枢轴」，并生成可直接拖入场景的
//       Hand_Rig 预制体（纯 Transform 枢轴层级 + SpriteRenderer，不依赖 Spine / 2D Animation 蒙皮）。
// 位置：Assets/Editor/HandNativeSetup.cs（Editor 专用，不影响运行时程序集）
// 说明：
//   - 首次编译后会自动执行一次；已就绪时自动跳过，可反复安全重跑；
//   - 也可通过菜单 Tools > 电工仿真 > 手部素材 手动执行。
// ---------------------------------------------------------------------------

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Diangong.Hands
{
    /// <summary>单个零件的静态几何数据（全部来自 parts_meta.json，图像坐标系 y 向下）。</summary>
    public class PartDef
    {
        public string name;     // 零件名 / Sprite 名 / 节点名
        public string parent;   // 父零件，null 表示根
        public float pivotX;    // 枢轴在整图中的 x（像素）
        public float pivotY;    // 枢轴在整图中的 y（像素，向下为正）
        public float cropX, cropY, cropW, cropH; // 裁切框（整图坐标）
        public int z;           // 绘制层级
    }

    public static class HandNativeSetup
    {
        public const string ImageDir = "Assets/Art/Characters/Hand/Spine/images";
        public const string PrefabPath = "Assets/Art/Characters/Hand/Hand_Rig.prefab";
        public const float PixelsPerUnit = 100f;
        public const float SourceHeightPx = 1881f; // 整图高度，用于换算缩放

        /// <summary>12 件几何表，顺序即为根到叶的创建顺序。</summary>
        public static readonly PartDef[] Parts =
        {
            P("arm",      null,      750, 1700,  432, 1445,  642,  436,  0),
            P("palm",     "arm",     700, 1470,    9,  670, 1195, 1211,  1),
            P("thumb_p",  "palm",    300, 1000,  103,  848,  280,  243,  2),
            P("index_p",  "palm",    475,  700,  374,  478,  229,  258,  3),
            P("middle_p", "palm",    705,  700,  599,  418,  214,  318,  4),
            P("ring_p",   "palm",    915,  700,  809,  498,  220,  238,  5),
            P("pinky_p",  "palm",   1110,  760, 1025,  638,  185,  198,  6),
            P("thumb_d",  "thumb_p", 180,  860,    9,  668,  300,  203,  7),
            P("index_d",  "index_p", 470,  490,  366,  112,  207,  387,  8),
            P("middle_d", "middle_p",707,  430,  609,    0,  197,  439,  9),
            P("ring_d",   "ring_p",  920,  510,  828,  107,  201,  412, 10),
            P("pinky_d",  "pinky_p",1115,  650, 1025,  201,  220,  458, 11),
        };

        static PartDef P(string n, string parent, float px, float py,
                         float cx, float cy, float cw, float ch, int z)
        {
            return new PartDef
            {
                name = n, parent = parent,
                pivotX = px, pivotY = py,
                cropX = cx, cropY = cy, cropW = cw, cropH = ch,
                z = z
            };
        }

        /// <summary>枢轴在其自身 Sprite 内的归一化坐标（原点左下）。</summary>
        public static Vector2 PivotNormalized(PartDef d)
        {
            float nx = (d.pivotX - d.cropX) / d.cropW;
            float ny = ((d.cropY + d.cropH) - d.pivotY) / d.cropH;
            return new Vector2(nx, ny);
        }

        /// <summary>子件相对父件的局部位移（Unity 单位，y 向上）。</summary>
        public static Vector2 LocalOffset(PartDef child, PartDef parent)
        {
            if (parent == null) return Vector2.zero;
            float dx = (child.pivotX - parent.pivotX) / PixelsPerUnit;
            float dy = (parent.pivotY - child.pivotY) / PixelsPerUnit;
            return new Vector2(dx, dy);
        }

        [MenuItem("Tools/电工仿真/手部素材/① 应用 Sprite 导入设置", false, 10)]
        public static void MenuApplyImport() 
        {
            int changed = ApplyImportSettings(true);
            Debug.Log("[HandNative] 导入设置完成，修改 " + changed + " 张");
        }

        [MenuItem("Tools/电工仿真/手部素材/② 重新生成 Hand_Rig 预制体", false, 20)]
        public static void MenuRebuildPrefab()
        {
            BuildPrefab(true);
            Debug.Log("[HandNative] 预制体已重建：" + PrefabPath);
        }

        [MenuItem("Tools/电工仿真/手部素材/③ 全部重做（导入 + 预制体）", false, 30)]
        public static void MenuRebuildAll()
        {
            ApplyImportSettings(true);
            BuildPrefab(true);
            Debug.Log("[HandNative] 全部重做完成");
        }

        /// <summary>首次加载自动执行：设置不对才改，预制体不存在才建。</summary>
        [InitializeOnLoadMethod]
        static void AutoSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                ApplyImportSettings(false);
                // 贴图可能刚重导入，推迟一帧再读 Sprite，避免取到空引用
                EditorApplication.delayCall += () =>
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                    BuildPrefab(false);
                };
            };
        }

        /// <summary>把 12 张图统一设为 Sprite(Single) + 自定义枢轴 + 无压缩。返回实际修改数量。</summary>
        public static int ApplyImportSettings(bool forceReimport)
        {
            int changed = 0;
            foreach (PartDef d in Parts)
            {
                string path = ImageDir + "/" + d.name + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    Debug.LogWarning("[HandNative] 缺少贴图：" + path);
                    continue;
                }

                Vector2 pivot = PivotNormalized(d);

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);

                bool dirty = importer.textureType != TextureImporterType.Sprite
                             || importer.spriteImportMode != SpriteImportMode.Single
                             || !Mathf.Approximately(importer.spritePixelsPerUnit, PixelsPerUnit)
                             || importer.mipmapEnabled
                             || !importer.alphaIsTransparency
                             || importer.textureCompression != TextureImporterCompression.Uncompressed
                             || importer.maxTextureSize != 2048
                             || settings.spriteAlignment != (int)SpriteAlignment.Custom
                             || Vector2.Distance(settings.spritePivot, pivot) > 1e-4f
                             || settings.spriteMeshType != SpriteMeshType.FullRect;

                if (!dirty && !forceReimport) continue;

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = PixelsPerUnit;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 2048;
                importer.isReadable = false;

                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = pivot;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);

                importer.SaveAndReimport();
                changed++;
            }
            return changed;
        }

        /// <summary>生成 Hand_Rig 预制体。onlyIfMissing=true 时已存在就跳过。</summary>
        public static GameObject BuildPrefab(bool overwrite)
        {
            if (!overwrite && File.Exists(PrefabPath)) return null;

            // 贴图必须先导入成 Sprite，否则拿不到 Sprite 资源
            var sprites = new Dictionary<string, Sprite>();
            foreach (PartDef d in Parts)
            {
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(ImageDir + "/" + d.name + ".png");
                if (sp == null)
                {
                    Debug.LogWarning("[HandNative] 贴图尚未导入为 Sprite，跳过预制体生成：" + d.name);
                    return null;
                }
                sprites[d.name] = sp;
            }

            var root = new GameObject("Hand_Rig");
            var rootScale = 0.45f / (SourceHeightPx / PixelsPerUnit); // 让整手高约 0.45 世界单位
            root.transform.localScale = new Vector3(rootScale, rootScale, 1f);

            var map = new Dictionary<string, Transform>();
            var defs = new Dictionary<string, PartDef>();
            foreach (PartDef d in Parts) defs[d.name] = d;

            foreach (PartDef d in Parts)
            {
                var go = new GameObject(d.name);
                Transform parentT = d.parent == null ? root.transform : map[d.parent];
                go.transform.SetParent(parentT, false);

                Vector2 off = LocalOffset(d, d.parent == null ? null : defs[d.parent]);
                go.transform.localPosition = new Vector3(off.x, off.y, 0f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprites[d.name];
                sr.sortingOrder = d.z;
                sr.color = Color.white;

                map[d.name] = go.transform;
            }

            var player = root.AddComponent<HandPosePlayer>();
            player.pixelsPerUnit = PixelsPerUnit;

            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);

            Debug.Log("[HandNative] 已生成预制体：" + PrefabPath);
            return saved;
        }
    }
}
