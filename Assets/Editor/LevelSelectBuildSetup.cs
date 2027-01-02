using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 把关卡选择页用到的全部实训场景补进 Build Settings。
/// 编辑器加载（脚本重新编译）时自动执行一次，幂等：已有的场景不重复添加、不改动顺序。
/// </summary>
public static class LevelSelectBuildSetup
{
    /// <summary>关卡选择页列出的场景（含关卡选择页自身），顺序即 Build Settings 追加顺序。</summary>
    static readonly string[] ScenePaths =
    {
        "Assets/Scenes/sence6/LevelSelect.unity",
        "Assets/Scenes/Scene1/ClimbPole2.unity",
        "Assets/Scenes/Scene2/Scene2.unity",
        "Assets/Scenes/Scene3/Scene3.unity",
        "Assets/Scenes/Sence4/Sence4.unity",
        "Assets/Scenes/HighVoltageHazard/HighVoltageHazard.unity",
        "Assets/Scenes/sence6/sence6.unity",
        "Assets/Scenes/sence6/sence6_1.unity",
        "Assets/Scenes/sence6/BandageDemo.unity",
        "Assets/Scenes/PowerBox/PowerBox.unity",
        "Assets/Scenes/SinglePhaseWiring/SinglePhaseWiring.unity",
        "Assets/Scenes/K3103/K3103.unity",
        "Assets/Scenes/K3104/K3104.unity",
        "Assets/Scenes/K3105/K3105.unity",
        "Assets/Scenes/K3101/K3101.unity",
        "Assets/Scenes/K3102/K3102.unity",
        "Assets/Scenes/K3106/K3106.unity",
        "Assets/Scenes/K3202/K3202.unity",
        "Assets/Scenes/K3203/K3203.unity",
        "Assets/Scenes/K3201Maintenance/K3201Maintenance.unity",
        "Assets/Scenes/K3301/K3301.unity",
    };

    [InitializeOnLoadMethod]
    static void AutoSync()
    {
        EditorApplication.delayCall += () => Apply(false);
    }

    [MenuItem("工具/关卡/同步全部关卡到 Build Settings")]
    static void ApplyFromMenu()
    {
        Apply(true);
    }

    static void Apply(bool verbose)
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        var added = new List<string>();

        foreach (var path in ScenePaths)
        {
            if (!File.Exists(path))
            {
                Debug.LogWarning("[关卡] 场景不存在，已跳过：" + path);
                continue;
            }
            if (scenes.Exists(s => s.path == path)) continue;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            added.Add(path);
        }

        if (added.Count == 0)
        {
            if (verbose) Debug.Log("[关卡] Build Settings 已包含全部关卡场景（共 " + scenes.Count + " 个）。");
            return;
        }

        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log("[关卡] 已补充 " + added.Count + " 个关卡场景到 Build Settings：" + string.Join("、", added));
    }
}
