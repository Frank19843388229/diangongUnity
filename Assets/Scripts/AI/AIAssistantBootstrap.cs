using LLMUnity;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// 给每个实训关卡自动安装 AI 助手。
///
/// 设计要点：
/// - 实训关卡都会创建助手，清单见 LevelScenes：
///   sence / sence6 / sence6_1 / BandageDemo / ClimbPole2 / PowerBox / K3103 / K3104 / K3105 / K3201Maintenance。
/// - 助手是常驻单例（SafetyQARig + LLM 都是 DontDestroyOnLoad），切关时复用同一份模型，
///   不会每关重复加载 400MB 的 GGUF；切关只切换知识库和按钮位置。
/// - 离开实训关卡（菜单 / 关卡选择）时隐藏入口，避免从上一关遗留一个悬浮按钮。
/// - 场景里已经有 SafetyQARig 的旧关卡（Scene2 / Scene3）保持原有助手，不隐藏、不重复创建。
/// </summary>
public static class AIAssistantBootstrap
{
    static readonly string[] LevelScenes =
    {
        "sence",        // 登杆实训（室内准备 / 室外作业）
        "sence6",       // 触电急救（低压 / 高压）
        "sence6_1",     // 灭火器实操
        "BandageDemo",  // 绷带包扎
        "ClimbPole2",   // 登杆作业
        "PowerBox",     // 配电箱断路器安装
        "K3103",        // K31-03 电动机连续运转（带点动）
        "K3104",        // K31-04 仪表互感器运行控制电路
        "K3105",        // K31-05 三相异步电动机正反转运行控制电路
        "K3201Maintenance", // K32-01 低压配电柜运行维护
        "K3101",        // K31-01 高压出线柜电缆室照明线路故障排除（9 步全流程）
        "K3102",        // K31-02 1#变压器低压绕组对地绝缘测试（9 步全流程）
        "K3106",        // K31-06 10kV 高压开关柜送电倒闸操作（8 步全流程）
        "K3202",        // K32-02 10kV 柱上 2# 变压器跌落式熔断器故障处理（8 步全流程）
        "K3203",        // K32-03 10kV 柱上 2# 变压器倒闸操作（8 步全流程）
        "K3301",        // K33-01 施工现场临时用电搭设（8 步全流程）
        "Sence4",       // 现场隐患排查（低压 11 条）
        "HighVoltageHazard", // 高压现场隐患排查（6 条）
        "SinglePhaseWiring", // 单相照明接线（26 根导线）
    };

    // 场景自带助手的旧关卡：切关后把常驻助手切回这些场景的知识库和按钮位置
    static readonly string[] LegacyAssistantScenes =
    {
        "Scene2",
        "Scene3",
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Ensure();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure();

    static void Ensure()
    {
        var scene = SceneManager.GetActiveScene();
        string sceneName = scene.name;
        var rig = SafetyQARig.Instance;

        if (IsLevelScene(sceneName))
        {
            EnsureEventSystem();

            if (rig == null)
            {
                CreateAssistant(sceneName);
                return;
            }

            // 常驻助手（可能是上一个关卡留下的，也可能是场景自带的）切换本关配置
            rig.SetSceneProfile(sceneName);
            return;
        }

        if (IsLegacyAssistantScene(sceneName))
        {
            // 旧关卡场景里有自己的助手；若已有常驻助手，则让它套用本场景配置。
            // 首次直接打开这些场景时，场景自带的助手保持 Inspector 里的原配置。
            if (rig != null) rig.SetSceneProfile(sceneName);
            return;
        }

        // 菜单 / 关卡选择等非实训场景：隐藏助手入口。
        // 场景自带的助手只存在于 Scene2 / Scene3 / 起始场景，前两者已在上面的分支处理，
        // 起始场景里的是被禁用的旧对象，不会成为 Instance。
        if (rig != null) rig.SetAssistantVisible(false);
    }

    static bool IsLevelScene(string sceneName)
    {
        for (int i = 0; i < LevelScenes.Length; i++)
            if (LevelScenes[i] == sceneName) return true;
        return false;
    }

    static bool IsLegacyAssistantScene(string sceneName)
    {
        for (int i = 0; i < LegacyAssistantScenes.Length; i++)
            if (LegacyAssistantScenes[i] == sceneName) return true;
        return false;
    }

    static void CreateAssistant(string sceneName)
    {
        // 先创建为未激活状态，等所有组件和字段都配置好再一次性激活，
        // 这样 LocalChat(-1000) 会先于 LLM(0) 执行，模型路径来得及写入。
        var root = new GameObject("AI助手");
        root.SetActive(false);

        // 设备不可以用AI时不创建 LLM/LocalChat，只保留助手外壳用来显示「不可以用AI」；
        // 启动加载界面已预热过常驻模型时直接复用，由 SafetyQARig.BuildLLM 接管
        if (LLMAvailability.Available && LocalChatHost.Instance == null)
        {
            var llmGo = new GameObject("LocalLLM(Qwen2.5-0.5B)");
            llmGo.transform.SetParent(root.transform, false);

            var llm = llmGo.AddComponent<LLM>();
            var character = llmGo.AddComponent<LLMCharacter>();
            llmGo.AddComponent<LocalChat>();

            llm.model = LocalChat.DefaultModelFile;
            llm.contextSize = LLMAvailability.RecommendedContextSize;
            llm.numGPULayers = 0; // 纯 CPU 推理：不依赖显存，避免低显存设备 GPU 分配失败
            llm.dontDestroyOnLoad = true;
            character.llm = llm;
        }

        var rig = root.AddComponent<SafetyQARig>();
        rig.ApplySceneProfile(sceneName);

        root.SetActive(true);
    }

    static void EnsureEventSystem()
    {
        var es = Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include);
        if (es == null)
        {
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var module = go.GetComponent<InputSystemUIInputModule>();
            if (module != null) module.AssignDefaultActions();
            return;
        }

        if (es.GetComponent<BaseInputModule>() == null)
        {
            var module = es.gameObject.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }
        else if (es.GetComponent<BaseInputModule>() is InputSystemUIInputModule input && input.actionsAsset == null)
        {
            input.AssignDefaultActions();
        }
    }
}
