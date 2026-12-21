using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// 打包 Windows 64 位可执行文件（Mono 后端，免安装绿色版目录）。
/// 关卡选择页作为启动场景，其余实训关卡全部随包；含本地 LLM 问答(Qwen2.5-0.5B 随包)。
/// 命令行：Unity.exe -batchmode -quit -projectPath E:\diangongUnity -executeMethod BuildGameWindows.Run -logFile Build\windows_build.log
/// </summary>
public static class BuildGameWindows
{
    const string OutputDir = "Build/Windows";
    const string Output = OutputDir + "/DianGong.exe";
    const string SummaryPath = "Build/windows_build_summary.txt";
    const string EntryScene = "Assets/Scenes/sence6/LevelSelect.unity";

    [MenuItem("工具/打包 Windows 可执行文件")]
    static void RunFromMenu()
    {
        string summary = Run();
        Debug.Log(summary);
        EditorUtility.DisplayDialog("打包完成", summary, "好");
    }

    public static string Run()
    {
        var sb = new System.Text.StringBuilder();
        try
        {
            // 工程里激活的是 Android Build Profile（且勾了覆盖全局场景清单），
            // 不先取消激活，Windows 构建会套用 Android 的配置/场景列表。
            DeactivateBuildProfile();

            bool switched = EditorUserBuildSettings.SwitchActiveBuildTarget(
                BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            sb.AppendLine("switchTarget=" + switched);

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.productName = "电工实操仿真实训";

            // 关卡选择页放第一位当启动场景，其余按 Build Settings 顺序全部打进包里。
            var scenes = new List<string>(
                EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path));
            if (scenes.Remove(EntryScene)) scenes.Insert(0, EntryScene);
            sb.AppendLine("scenes(" + scenes.Count + ")=" + string.Join(",", scenes));
            if (scenes.Count == 0) return Finish(sb.AppendLine("NO_SCENE").ToString());

            Directory.CreateDirectory(OutputDir);
            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            var sum = report.summary;
            sb.AppendLine($"result={sum.result} sizeMB={sum.totalSize / 1024 / 1024} errors={sum.totalErrors} warnings={sum.totalWarnings}");
            sb.AppendLine("output=" + Path.GetFullPath(Output));
            if (File.Exists(Output)) sb.AppendLine("exeMB=" + new FileInfo(Output).Length / 1024 / 1024);
        }
        catch (Exception ex)
        {
            sb.AppendLine("EXCEPTION " + ex.GetType().FullName + ": " + ex.Message);
            sb.AppendLine(ex.StackTrace);
        }
        return Finish(sb.ToString());
    }

    /// <summary>通过反射清空当前激活的 Build Profile（该属性在不同小版本里可写性不同）。</summary>
    static void DeactivateBuildProfile()
    {
        try
        {
            Type t = Type.GetType("UnityEditor.EditorUserBuildSettings, UnityEditor.CoreModule")
                     ?? Type.GetType("UnityEditor.EditorUserBuildSettings, UnityEditor");
            var p = t?.GetProperty("activeBuildProfile", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (p != null && p.CanWrite && p.GetValue(null, null) != null)
                p.SetValue(null, null, null);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("DeactivateBuildProfile skipped: " + ex.Message);
        }
    }

    /// <summary>把结果同时写进文件，方便命令行打包后直接读取。</summary>
    static string Finish(string summary)
    {
        try
        {
            Directory.CreateDirectory("Build");
            File.WriteAllText(SummaryPath, summary);
        }
        catch (Exception)
        {
            // 摘要写不出来不影响打包结果本身
        }
        return summary;
    }
}
