using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 单相电度表接线关卡（SinglePhaseWiring）器件重新排版工具。
/// 把 13 个器件铺开到整个 16:9 画布的左右两侧，避开左上说明卡与右侧参考图/接线面板。
/// 打开工程后会自动在当前打开的 SinglePhaseWiring 场景里执行一次并保存，之后不再自动执行；
/// 需要再次应用时用菜单「工具/单相接线/重排元件（铺满左右）」。
/// </summary>
[InitializeOnLoad]
public static class SinglePhaseWiringLayout
{
    const string ScenePath = "Assets/Scenes/SinglePhaseWiring/SinglePhaseWiring.unity";

    static string PrefKey
    {
        get
        {
            string p = Application.dataPath.Replace('\\', '_').Replace('/', '_').Replace(':', '_');
            return "SPW_WideLayout_v1_" + p;
        }
    }

    // 目标坐标（世界单位，原点在画面中心，16:9 可见范围约 x∈[-8.89,8.89] y∈[-5,5]）
    static readonly Dictionary<string, Vector2> Targets = new Dictionary<string, Vector2>
    {
        // 上排：电度表（左） / 镇流器（中上） / 日光灯管（右）
        { "electric_meter_0", new Vector2(-2.25f, 2.98f) },
        { "ballast_0", new Vector2(0.75f, 3.62f) },
        { "日光灯灯具_0", new Vector2(3.05f, 2.22f) },
        // 中排：断路器 QF1（最左） / 漏电保护器 QF2 / 断路器 QF3 / 接线端子排 / 灯泡（最右）
        { "mcb_sh202_c63_2p_0", new Vector2(-7.15f, -0.78f) },
        { "漏电保护器_AI正面_透明_0", new Vector2(-4.25f, -0.78f) },
        { "mcb_sh202_c63_2p_0 (1)", new Vector2(-1.35f, -0.78f) },
        { "接线端子排_0", new Vector2(1.9f, -0.72f) },
        { "bulb_0", new Vector2(7.45f, -2.5f) },
        // 下排：地排（最左） / 五孔插座 / 开关 S1 / S2 / S3
        { "接线端子排_0 (1)", new Vector2(-7.05f, -3.8f) },
        { "插座面板_抠图_0", new Vector2(-4.25f, -3.8f) },
        { "switch_front_0", new Vector2(-1.35f, -3.8f) },
        { "switch_front_0 (1)", new Vector2(1.55f, -3.8f) },
        { "switch_front_0 (2)", new Vector2(4.45f, -3.8f) },
    };

    static SinglePhaseWiringLayout()
    {
        EditorApplication.delayCall += AutoApplyOnce;
    }

    static void AutoApplyOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            // 工程关闭了 Enter Play Mode 的 Reload Domain，退出播放后不会自动重跑 InitializeOnLoad，这里主动挂一次回调
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            return;
        }
        if (EditorPrefs.GetBool(PrefKey, false)) return;

        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) return;

        Apply(scene);
        EditorPrefs.SetBool(PrefKey, true);
    }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.delayCall += AutoApplyOnce;
    }

    [MenuItem("工具/单相接线/重排元件（铺满左右）")]
    static void ApplyFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("重排元件", "请先退出播放模式再重排。", "确定");
            return;
        }
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        int moved = Apply(scene);
        EditorPrefs.SetBool(PrefKey, true);
        Debug.Log("[SinglePhaseWiringLayout] 重排完成，移动 " + moved + " 个器件");
    }

    static int Apply(Scene scene)
    {
        if (!scene.isLoaded) return 0;

        int moved = 0;
        var roots = scene.GetRootGameObjects();
        foreach (var go in roots)
        {
            Vector2 target;
            if (!Targets.TryGetValue(go.name, out target)) continue;

            var tr = go.transform;
            var pos = tr.position;
            if (Mathf.Abs(pos.x - target.x) < 0.0005f && Mathf.Abs(pos.y - target.y) < 0.0005f) continue;

            Undo.RecordObject(tr, "重排单相接线元件");
            tr.position = new Vector3(target.x, target.y, pos.z);
            EditorUtility.SetDirty(tr);
            moved++;
        }

        if (moved > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[SinglePhaseWiringLayout] 已重排并保存 SinglePhaseWiring 场景，移动 " + moved + " 个器件");
        }
        return moved;
    }
}
