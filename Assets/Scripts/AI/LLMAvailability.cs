using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 运行时判断当前设备能不能跑本地大模型（Qwen2.5-0.5B）。
///
/// 分两步：
/// 1. 硬件快速筛查（SystemInfo）：内存、CPU 核心数、32/64 位；显存偏低只提示并回退 CPU，不直接否决。
/// 2. 加载尝试作为最终判定：LocalChat 真正加载/预热模型后，成功调用 MarkReady()，
///    加载失败或推理探测异常调用 MarkLoadFailed()，之后 Available 保持为 false，避免反复尝试。
///
/// 启动加载界面调用 Evaluate() 展示结果，其余 AI 界面通过 Available / Reason 读取结论。
/// </summary>
public static class LLMAvailability
{
    /// <summary>系统内存最低要求（MB）。Q4/Q2 量化下 0.5B 模型实际占用约 0.5–1.5GB。</summary>
    public const int MinMemoryMB = 1536;
    /// <summary>iOS 内存管理更严格，≤ 2GB 的设备直接保守判定为不适合。</summary>
    public const int MinIOSMemoryMB = 2048;
    /// <summary>显存低于此值仅提示，会回退 CPU 推理（不否决）。</summary>
    public const int MinVramMB = 512;
    /// <summary>最低 CPU 核心数，过低时纯 CPU 推理解答会非常慢。</summary>
    public const int MinCpuCores = 2;

    static bool evaluated;
    static bool available;
    static bool hardwarePassed;
    static string reason = "";

    // 加载/推理阶段的最终判定：一旦失败，本次运行不再把设备判为可用
    static bool runtimeChecked;
    static bool runtimeFailed;
    static string runtimeReason = "";

    /// <summary>是否已经判断过</summary>
    public static bool Evaluated => evaluated;

    /// <summary>硬件初筛是否通过</summary>
    public static bool HardwarePassed => hardwarePassed;

    /// <summary>是否已经完成加载/推理阶段的最终判定</summary>
    public static bool RuntimeChecked => runtimeChecked;

    /// <summary>是否为手机端且硬件筛查未通过（手机配置不支持本地大模型，直接走知识库降级）。</summary>
    public static bool PhoneConfigUnsupported
    {
        get
        {
            if (!evaluated) Evaluate();
            return Application.isMobilePlatform && !hardwarePassed;
        }
    }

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

    /// <summary>推荐上下文长度（token）：iOS 内存更紧，压到 1024，其余 2048。</summary>
    public static int RecommendedContextSize =>
        Application.platform == RuntimePlatform.IPhonePlayer ? 1024 : 2048;

    // 项目关闭了 Reload Domain，静态状态要在每次进入 Play 时手动复位
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        evaluated = false;
        available = false;
        hardwarePassed = false;
        reason = "";
        runtimeChecked = false;
        runtimeFailed = false;
        runtimeReason = "";
    }

    /// <summary>
    /// 按设备性能做快速硬件筛查（并检查电脑端模型文件），返回当前结论。
    /// 已发生过加载/推理失败时，不会因为再次调用而恢复为可用。
    /// </summary>
    public static bool Evaluate()
    {
        evaluated = true;

        int memoryMB = SystemInfo.systemMemorySize;
        int vramMB = SystemInfo.graphicsMemorySize;
        int cores = SystemInfo.processorCount;
        bool is64Bit = IntPtr.Size == 8;
        bool isIOS = Application.platform == RuntimePlatform.IPhonePlayer;

        string failReason = "";
        if (Application.platform == RuntimePlatform.Android && !is64Bit)
        {
            failReason = "设备不支持 64 位本地模型";
        }
        else if (isIOS && memoryMB > 0 && memoryMB <= MinIOSMemoryMB)
        {
            failReason = $"设备内存不足（{memoryMB / 1024f:0.0}GB，iOS 需大于 {MinIOSMemoryMB / 1024}GB）";
        }
        else if (memoryMB > 0 && memoryMB < MinMemoryMB)
        {
            failReason = $"设备内存不足（{memoryMB / 1024f:0.0}GB，需要 {MinMemoryMB / 1024f:0.0}GB 以上）";
        }
        else if (cores > 0 && cores < MinCpuCores)
        {
            failReason = $"CPU 核心不足（{cores} 核，需要 {MinCpuCores} 核以上）";
        }

        if (failReason.Length == 0 && vramMB > 0 && vramMB < MinVramMB)
        {
            // 显存不足不拒绝，加载时强制走 CPU 推理即可
            Debug.LogWarning($"[LLMAvailability] 显存偏低（{vramMB}MB），将回退到 CPU 推理");
        }

        if (failReason.Length == 0 && !isIOS && !Application.isMobilePlatform)
        {
            // 电脑 / 编辑器性能足够，再看模型文件在不在
            string modelPath = Path.Combine(Application.streamingAssetsPath, LocalChat.DefaultModelFile);
            if (!File.Exists(modelPath)) failReason = "缺少本地模型文件";
        }

        hardwarePassed = failReason.Length == 0;

        if (!hardwarePassed)
        {
            available = false;
            reason = failReason;
        }
        else if (runtimeFailed)
        {
            // 之前已经尝试过加载/推理并失败：保留最终结论
            available = false;
            reason = runtimeReason;
        }
        else
        {
            available = true;
            reason = "";
        }

        Debug.Log($"[LLMAvailability] {(available ? "本地 AI 可用（待加载验证）" : "不可以用AI")}" +
                  $"{(string.IsNullOrEmpty(reason) ? "" : "：" + reason)}" +
                  $"（内存 {memoryMB}MB / 显存 {vramMB}MB / CPU {cores} 核 / {(is64Bit ? "64 位" : "32 位")}）");
        return available;
    }

    /// <summary>加载并轻量推理探测成功：最终判定为可用。</summary>
    public static void MarkReady()
    {
        evaluated = true;
        runtimeChecked = true;
        runtimeFailed = false;
        runtimeReason = "";
        if (hardwarePassed)
        {
            available = true;
            reason = "";
        }
    }

    /// <summary>加载失败或推理探测失败：最终判定为不可用，并记录原因。</summary>
    public static void MarkLoadFailed(string why)
    {
        evaluated = true;
        runtimeChecked = true;
        runtimeFailed = true;
        runtimeReason = string.IsNullOrEmpty(why) ? "模型加载或推理失败" : why;
        available = false;
        reason = runtimeReason;
        Debug.LogWarning($"[LLMAvailability] 加载尝试失败，当前设备不可用：{runtimeReason}");
    }
}
