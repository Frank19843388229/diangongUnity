using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 判断本机能不能用本地大模型（LM）。
/// 手机端按设备性能（64 位 / 内存 / CPU 核心数）判断；电脑端按模型文件是否存在判断。
/// 启动加载界面调用 Evaluate() 展示结果，其余 AI 界面通过 Available / Reason 读取结论。
/// </summary>
public static class LLMAvailability
{
    /// <summary>安卓设备最低内存要求（MB）</summary>
    public const int MinAndroidMemoryMB = 4096;
    /// <summary>安卓设备最低 CPU 核心数</summary>
    public const int MinAndroidCpuCores = 4;

    static bool evaluated;
    static bool available;
    static string reason = "";

    /// <summary>是否已经判断过</summary>
    public static bool Evaluated => evaluated;

    /// <summary>本地大模型能不能用（未判断过时自动判断一次）</summary>
    public static bool Available
    {
        get
        {
            if (!evaluated) Evaluate();
            return available;
        }
    }

    /// <summary>不可用时的原因；可用时为空字符串</summary>
    public static string Reason
    {
        get
        {
            if (!evaluated) Evaluate();
            return reason;
        }
    }

    // 项目关闭了 Reload Domain，静态状态要在每次进入 Play 时手动复位
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        evaluated = false;
        available = false;
        reason = "";
    }

    /// <summary>按设备性能判断本地大模型能不能用，并返回结果。</summary>
    public static bool Evaluate()
    {
        evaluated = true;
        if (Application.platform == RuntimePlatform.Android)
        {
            int memoryMB = SystemInfo.systemMemorySize;
            int cores = SystemInfo.processorCount;
            if (IntPtr.Size != 8)
            {
                available = false;
                reason = "设备不支持 64 位本地模型";
            }
            else if (memoryMB < MinAndroidMemoryMB)
            {
                available = false;
                reason = $"手机内存不足（{memoryMB / 1024f:0.0}GB，需要 {MinAndroidMemoryMB / 1024}GB 以上）";
            }
            else if (cores < MinAndroidCpuCores)
            {
                available = false;
                reason = $"手机 CPU 核心不足（{cores} 核，需要 {MinAndroidCpuCores} 核以上）";
            }
            else
            {
                available = true;
                reason = "";
            }
        }
        else
        {
            // 电脑 / 编辑器性能足够，只看模型文件在不在
            string modelPath = Path.Combine(Application.streamingAssetsPath, LocalChat.DefaultModelFile);
            available = File.Exists(modelPath);
            reason = available ? "" : "缺少本地模型文件";
        }

        Debug.Log($"[LLMAvailability] {(available ? "本地 AI 可用" : "不可以用AI")}{(string.IsNullOrEmpty(reason) ? "" : "：" + reason)}" +
                  $"（内存 {SystemInfo.systemMemorySize}MB / CPU {SystemInfo.processorCount} 核 / {(IntPtr.Size == 8 ? "64 位" : "32 位")}）");
        return available;
    }
}
