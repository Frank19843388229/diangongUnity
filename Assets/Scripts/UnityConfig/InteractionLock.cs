using UnityEngine;

/// <summary>
/// 全局点击锁：工人序列（走向门、过门转场、冲击试验）运行期间计数 >0，
/// 底栏道具据此不响应新的点击/拖拽，避免动画过程中误拿误穿。
/// 序列方成对调用 Lock/Unlock；进入播放时清零。
/// </summary>
public static class InteractionLock
{
    private static int count;

    public static bool Locked => count > 0;

    public static void Lock() { count++; }

    public static void Unlock() { count = Mathf.Max(0, count - 1); }

    /// <summary>强制清零：进入关卡等「全新开始」时机调用，防止任何未配对的 Lock 卡死全局交互</summary>
    public static void Clear() { count = 0; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { count = 0; }
}