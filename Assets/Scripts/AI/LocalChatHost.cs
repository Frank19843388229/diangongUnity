using UnityEngine;

/// <summary>
/// 本地大模型实例的全程唯一宿主。
/// 启动加载界面（选关大厅）在设备配置够用时先加载模型、发一条预热消息等输出完成，
/// 之后进入关卡时 SafetyQARig / HazardGraderRig 直接复用这一个常驻实例，
/// 避免重复加载 400MB 模型或两个 LLM 抢同一个端口。
/// </summary>
public static class LocalChatHost
{
    static LocalChat instance;

    // 项目关闭了 Reload Domain，静态状态要在每次进入 Play 时手动复位
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
    }

    /// <summary>当前场景里已存在的本地模型实例（不主动创建）。</summary>
    public static LocalChat Instance
    {
        get
        {
            if (instance != null) return instance;
            instance = Object.FindAnyObjectByType<LocalChat>();
            return instance;
        }
    }

    /// <summary>
    /// 登记模型实例：全局只保留一个。已有别的实例时返回 false，
    /// 供 LocalChat.Awake 把场景里预置的重复模型对象停用销毁。
    /// </summary>
    public static bool Claim(LocalChat chat)
    {
        if (chat == null) return false;
        if (instance != null) return instance == chat;
        LocalChat existing = Object.FindAnyObjectByType<LocalChat>();
        if (existing != null && existing != chat) return false;
        instance = chat;
        return true;
    }

    /// <summary>注销登记（模型对象销毁/停用时调用）。</summary>
    public static void Release(LocalChat chat)
    {
        if (chat != null && instance == chat) instance = null;
    }

    /// <summary>
    /// 取得常驻模型对象（没有就创建并标记 DontDestroyOnLoad）。
    /// 硬件不满足或不可用判定已失败时返回 null。
    /// </summary>
    public static LocalChat Ensure()
    {
        if (!LLMAvailability.Available) return null;

        LocalChat chat = Instance;
        if (chat != null)
        {
            Object.DontDestroyOnLoad(chat.transform.root.gameObject);
            return chat;
        }

        // 先建为未激活状态，配置好再激活：LocalChat(-1000) 先于 LLM(0) 执行，模型路径来得及写入
        var go = new GameObject("本地大模型(Qwen2.5-0.5B)");
        go.SetActive(false);
        chat = go.AddComponent<LocalChat>();
        instance = chat; // 激活前登记，Awake 里 Claim 才能认出自己
        go.SetActive(true);
        Object.DontDestroyOnLoad(go);
        return chat;
    }

    /// <summary>启动预热失败时销毁模型对象，释放内存。</summary>
    public static void Discard(LocalChat chat)
    {
        if (chat == null) return;
        if (instance == chat) instance = null;
        chat.gameObject.SetActive(false);
        Object.Destroy(chat.gameObject);
    }
}
