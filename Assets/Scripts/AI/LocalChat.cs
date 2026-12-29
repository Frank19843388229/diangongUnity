using System;
using System.IO;
using System.Threading.Tasks;
using LLMUnity;
using UnityEngine;

/// <summary>
/// 本地大模型对话组件。
/// 加载 StreamingAssets 下的 Qwen2.5-0.5B-Instruct(q4_k_m 微调版)，依赖 LLM for Unity (ai.undream.llm)。
/// 同一 GameObject 上需要 LLM + LLMCharacter；可用菜单 Tools/本地大模型/创建对话对象 一键生成。
/// </summary>
[DefaultExecutionOrder(-1000)]
[RequireComponent(typeof(LLM))]
[RequireComponent(typeof(LLMCharacter))]
public class LocalChat : MonoBehaviour
{
    public const string DefaultModelFile = "Models/Qwen2.5-0.5B-Instruct-GGUF/qwen2.5-0.5b-instruct-q4_k_m-ft.gguf";

    [Header("模型")]
    [Tooltip("相对 StreamingAssets 的 GGUF 路径")]
    [SerializeField] private string modelFile = DefaultModelFile;
    [Tooltip("上下文长度（token）。0 = 用模型默认值")]
    [SerializeField] private int contextSize = 4096;

    [Header("角色")]
    [TextArea(4, 10)]
    [SerializeField] private string systemPrompt =
        "你是一名电工安全培训助手。回答简短、口语化，每次不超过三句话，不要使用列表或 Markdown，不要道歉，也不要重复句子。";
    [Tooltip("单次回答的最大 token 数")]
    [SerializeField] private int maxReplyTokens = 160;
    [Range(0f, 2f)]
    [SerializeField] private float temperature = 0.3f;

    [Header("启动")]
    [Tooltip("进入 Play 后自动等待模型加载完成")]
    [SerializeField] private bool warmupOnStart = true;

    /// <summary>底层对话组件（历史记录、systemPrompt 等都在这里）</summary>
    public LLMCharacter Character { get; private set; }

    /// <summary>模型服务是否已就绪</summary>
    public bool IsReady { get; private set; }

    /// <summary>流式增量文本</summary>
    public event Action<string> OnToken;
    /// <summary>加载结束：(成功?, 信息)</summary>
    public event Action<bool, string> OnReady;

    LLM _llm;
    Task<bool> probeTask;

    /// <summary>模型文件绝对路径</summary>
    public string ModelFullPath => Path.Combine(Application.streamingAssetsPath, modelFile);

    void Awake()
    {
        _llm = GetComponent<LLM>();
        Character = GetComponent<LLMCharacter>();

        // 设备不可以用AI：直接停用整个模型对象，避免白白加载几百 MB 的模型
        if (!LLMAvailability.Available)
        {
            Debug.Log($"[LocalChat] 不可以用AI（{LLMAvailability.Reason}），跳过模型加载");
            if (_llm != null) _llm.enabled = false; // LLM.Awake 会检查 enabled，确保不启动本地服务
            gameObject.SetActive(false);
            return;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        // LLMUnity 的安卓解压(AndroidExtractFileOnce)不创建中间目录,
        // 模型子目录缺失时会抛 DirectoryNotFoundException 导致加载失败,这里预先建好
        try
        {
            string dir = Path.Combine(Application.persistentDataPath,
                Path.GetDirectoryName(modelFile)?.Replace('\\', '/') ?? "");
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[LocalChat] 创建模型目录失败: {e.Message}");
        }
#endif

        // Awake 顺序由 DefaultExecutionOrder 保证在 LLM.Awake 之前，这里赋值才会被真正使用
        if (!string.IsNullOrEmpty(modelFile)) _llm.model = modelFile;
        int effectiveContext = contextSize > 0 ? contextSize : LLMAvailability.RecommendedContextSize;
        // 上下文压低到推荐值：0.5B 问答不需要 4K 上下文，减少移动端峰值内存
        effectiveContext = Mathf.Min(effectiveContext, LLMAvailability.RecommendedContextSize);
        if (effectiveContext > 0) _llm.contextSize = effectiveContext;
        // iOS 显存管理不确定；低显存设备回退 CPU 推理，避免 GPU 分配失败拖垮进程
        if (Application.platform == RuntimePlatform.IPhonePlayer ||
            (SystemInfo.graphicsMemorySize > 0 && SystemInfo.graphicsMemorySize < LLMAvailability.MinVramMB))
            _llm.numGPULayers = 0;

        if (Character != null)
        {
            if (!string.IsNullOrEmpty(systemPrompt)) Character.systemPrompt = systemPrompt;
            Character.numPredict = maxReplyTokens;
            Character.temperature = temperature;
        }
    }

    async void Start()
    {
        if (warmupOnStart) await WaitReady();
    }

    /// <summary>等待模型服务就绪，默认最多等 120 秒。</summary>
    public async Task<bool> WaitReady(float timeoutSeconds = 120f)
    {
        if (!LLMAvailability.Available)
        {
            OnReady?.Invoke(false, "不可以用AI");
            return false;
        }
        if (IsReady) return true;

        if (!Application.isMobilePlatform && !File.Exists(ModelFullPath))
        {
            string msg = $"找不到模型文件：{ModelFullPath}";
            Debug.LogError($"[LocalChat] {msg}");
            LLMAvailability.MarkLoadFailed("缺少本地模型文件");
            OnReady?.Invoke(false, msg);
            return false;
        }

        float waited = 0f;
        while (!_llm.started && !_llm.failed && waited < timeoutSeconds)
        {
            await Task.Delay(100);
            waited += 0.1f;
        }

        if (_llm.failed)
        {
            const string msg = "模型加载失败，请查看 Console 中 LlamaLib 的输出";
            Debug.LogError($"[LocalChat] {msg}");
            LLMAvailability.MarkLoadFailed("模型加载失败");
            OnReady?.Invoke(false, msg);
            return false;
        }
        if (!_llm.started)
        {
            string msg = $"模型 {timeoutSeconds:0} 秒内未就绪（低配机首次加载会更慢）";
            Debug.LogWarning($"[LocalChat] {msg}");
            LLMAvailability.MarkLoadFailed("模型加载超时");
            OnReady?.Invoke(false, msg);
            return false;
        }

        // 加载成功后做一次轻量预热探测（只处理 system prompt、不生成 token），
        // 确认推理阶段不会崩溃/内存不足；多个调用方共用同一次探测。
        if (probeTask == null) probeTask = ProbeInference();
        if (!await probeTask) return false;
        if (LLMAvailability.Available && _llm.failed)
        {
            const string msg = "模型加载后异常退出";
            Debug.LogError($"[LocalChat] {msg}");
            LLMAvailability.MarkLoadFailed(msg);
            OnReady?.Invoke(false, msg);
            return false;
        }

        if (!IsReady)
        {
            IsReady = true;
            Debug.Log($"[LocalChat] 模型就绪：{modelFile}");
            OnReady?.Invoke(true, "就绪");
        }
        return true;
    }

    /// <summary>加载成功后的轻量推理探测：模型能正常处理一次 prompt 才最终判定设备可用。</summary>
    async Task<bool> ProbeInference()
    {
        try
        {
            if (Character != null)
            {
                // LLM.started 后 LLMCharacter 还在异步建立本地连接，等它初始化完再预热
                float waitCaller = 0f;
                while (Character.llmAgent == null && !_llm.failed && waitCaller < 10f)
                {
                    await Task.Delay(50);
                    waitCaller += 0.05f;
                }
                if (Character.llmAgent == null) throw new InvalidOperationException("对话组件初始化超时");
                await Character.Warmup();
            }
            LLMAvailability.MarkReady();
            return true;
        }
        catch (Exception e)
        {
            string msg = "模型推理探测失败：" + e.Message;
            Debug.LogWarning($"[LocalChat] {msg}");
            LLMAvailability.MarkLoadFailed(msg);
            OnReady?.Invoke(false, msg);
            return false;
        }
    }

    /// <summary>
    /// 提一个问题并等待完整回答。
    /// </summary>
    /// <param name="question">用户输入</param>
    /// <param name="onToken">可选的流式回调，逐段拿到文本</param>
    public async Task<string> Ask(string question, Action<string> onToken = null)
    {
        if (Character == null)
        {
            Debug.LogError("[LocalChat] LLMCharacter 缺失");
            return null;
        }
        if (string.IsNullOrWhiteSpace(question)) return null;

        if (!IsReady && !await WaitReady()) return null;

        try
        {
            string answer = await Character.Chat(question, token =>
            {
                OnToken?.Invoke(token);
                onToken?.Invoke(token);
            });
            return answer;
        }
        catch (Exception e)
        {
            Debug.LogError($"[LocalChat] 推理异常：{e.Message}");
            return null;
        }
    }

    /// <summary>中断当前生成。</summary>
    public void Cancel() => Character?.CancelRequests();

    /// <summary>当前对话历史条数（用于中断后回滚）。</summary>
    public int HistoryCount => Character == null ? 0 : Character.chat.Count;

    /// <summary>把历史回滚到指定条数，丢弃被中断的异常回答，避免污染后续上下文。</summary>
    public void TrimHistory(int count)
    {
        if (Character == null) return;
        var history = Character.chat;
        if (history == null || history.Count <= count) return;
        history.RemoveRange(count, history.Count - count);
        Character.chat = history;
    }

    /// <summary>清空对话历史（systemPrompt 保留）。模型还没就绪时历史为空，直接跳过。</summary>
    public async Task ClearHistory()
    {
        if (Character == null || !IsReady) return;
        await Character.ClearHistory();
    }
}
