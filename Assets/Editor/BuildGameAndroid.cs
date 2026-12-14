using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// 打包 Android APK：关卡选择页作为启动场景，其余实训关卡全部随包。
/// 含本地 LLM 问答(Qwen2.5-0.5B 随包)。
/// 命令行：Unity.exe -batchmode -quit -projectPath E:\diangongUnity -executeMethod BuildGameAndroid.Run -logFile Build\build.log
/// </summary>
public static class BuildGameAndroid
{
    const string Output = "Build/DianGong.apk";
    const string SummaryPath = "Build/build_summary.txt";
    const string EntryScene = "Assets/Scenes/sence6/LevelSelect.unity";

    [MenuItem("工具/打包 Android APK")]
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
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.applicationIdentifier = "com.diangongunity.sence";
            PlayerSettings.productName = "电工实操仿真实训";

            // 关卡选择页放第一位当启动场景，其余按 Build Settings 顺序全部打进包里。
            var scenes = new List<string>(
                EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path));
            if (scenes.Remove(EntryScene)) scenes.Insert(0, EntryScene);
            sb.AppendLine("scenes(" + scenes.Count + ")=" + string.Join(",", scenes));
            if (scenes.Count == 0) return Finish(sb.AppendLine("NO_SCENE").ToString());

            Directory.CreateDirectory("Build");
            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = Output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            var sum = report.summary;
            sb.AppendLine($"result={sum.result} sizeMB={sum.totalSize / 1024 / 1024} errors={sum.totalErrors}");
            sb.AppendLine("output=" + Path.GetFullPath(Output));
            if (File.Exists(Output)) sb.AppendLine("apkMB=" + new FileInfo(Output).Length / 1024 / 1024);
        }
        catch (Exception ex)
        {
            sb.AppendLine("EXCEPTION " + ex.GetType().FullName + ": " + ex.Message);
            sb.AppendLine(ex.StackTrace);
        }
        return Finish(sb.ToString());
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
