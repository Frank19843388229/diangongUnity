using System.IO;
using LLMUnity;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 本地大模型的编辑器辅助：一键生成对话对象、检查运行环境。
/// </summary>
public static class LocalChatSetup
{
    const string PrefabFolder = "Assets/Prefabs/AI";
    const string PrefabPath = PrefabFolder + "/LocalChat.prefab";

    [MenuItem("Tools/本地大模型/创建对话对象", false, 1)]
    public static void CreateChatObject()
    {
        string modelFullPath = Path.Combine(Application.streamingAssetsPath, LocalChat.DefaultModelFile);
        if (!File.Exists(modelFullPath))
        {
            EditorUtility.DisplayDialog("缺少模型文件",
                $"没有找到：\n{modelFullPath}\n\n请先把 GGUF 放进 StreamingAssets。", "知道了");
            return;
        }

        var go = new GameObject("LocalChat");
        var llm = go.AddComponent<LLM>();
        var character = go.AddComponent<LLMCharacter>();
        var chat = go.AddComponent<LocalChat>();

        // 直接写序列化字段等价于在 Inspector 里配置
        llm.model = LocalChat.DefaultModelFile;
        llm.contextSize = 4096;
        character.llm = llm;

        Undo.RegisterCreatedObjectUndo(go, "创建 LocalChat");

        Directory.CreateDirectory(PrefabFolder);
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        AssetDatabase.Refresh();
        Selection.activeGameObject = prefab != null ? AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) : go;

        Debug.Log($"[LocalChat] 已创建场景对象，并保存预制体：{PrefabPath}\n" +
                  "用法：chat.Ask(\"你的问题\", 流式回调)");
    }

    [MenuItem("Tools/本地大模型/检查运行环境", false, 2)]
    public static void CheckEnvironment()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Unity: {Application.unityVersion}");
        sb.AppendLine($"平台: {Application.platform}");

        string model = Path.Combine(Application.streamingAssetsPath, LocalChat.DefaultModelFile);
        sb.AppendLine(File.Exists(model)
            ? $"模型: OK  {LocalChat.DefaultModelFile} ({new FileInfo(model).Length / 1024 / 1024} MB)"
            : $"模型: 缺失  {model}");

        string lib = Path.Combine(Application.streamingAssetsPath,
            $"LlamaLib-{LLMUnitySetup.LlamaLibVersion}", UndreamAI.LlamaLib.LlamaLib.GetPlatform(), "native");
        sb.AppendLine(Directory.Exists(lib)
            ? $"LlamaLib: OK  {lib}"
            : $"LlamaLib: 缺失，等待编辑器自动下载（约 1.7 GB）\n  {lib}");

        Debug.Log("[LocalChat] 环境检查\n" + sb);
        EditorUtility.DisplayDialog("本地大模型环境", sb.ToString(), "好");
    }
}
