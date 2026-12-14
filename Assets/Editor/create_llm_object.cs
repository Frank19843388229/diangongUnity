using System;
using LLMUnity;
using SafetyAI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 编辑模式工具:在当前场景安装"安全问答系统"
/// (根节点 SafetyQARig + 子对象 LLM + LLMCharacter + LocalChat,模型指向 StreamingAssets 的 Qwen2.5-0.5B)。
/// 幂等:已存在则跳过,安装后自动保存场景。
/// </summary>
public static class CreateLLMObjectEditor
{
    const string RootName = "安全问答系统";
    const string LlmName = "LocalLLM(Qwen2.5-0.5B)";
    const string Prompt =
        "你是电工安全培训考核的安全员助手。只回答电工安全操作、防护用品、考核流程相关问题，" +
        "回答口语化、简短，每次不超过三句话，不用列表和 Markdown。";

    [MenuItem("Tools/本地大模型/安装安全问答到当前场景", false, 10)]
    public static void InstallForCurrentScene()
    {
        Debug.Log("[SafetyQARig] " + Install());
    }

    /// <summary>由 RunCommand 动态脚本调用 Run() 执行。</summary>
    public static string Run() => Install(save: true);

    public static string Install(bool save = true)
    {
        var sb = new System.Text.StringBuilder();
        if (Application.isPlaying) return "ERROR: 请先退出 Play 模式";

        var rig = UnityEngine.Object.FindAnyObjectByType<SafetyQARig>();
        if (rig == null)
        {
            var root = new GameObject(RootName);
            rig = root.AddComponent<SafetyQARig>();
            Undo.RegisterCreatedObjectUndo(root, "创建安全问答系统");
            sb.AppendLine("已创建根节点: " + RootName);
        }
        else
        {
            sb.AppendLine("复用已有节点: " + rig.name);
        }

        // 按场景取专用知识库；没有专门知识库的场景留空 = 通用安全知识库
        string kb = SafetyQARig.KnowledgeBaseForScene(rig.gameObject.scene.name);
        var soRig = new SerializedObject(rig);
        var kbProp = soRig.FindProperty("knowledgeBase");
        if (kbProp != null)
        {
            kbProp.stringValue = kb;
            soRig.ApplyModifiedPropertiesWithoutUndo();
        }
        if (!string.IsNullOrEmpty(kb))
        {
            sb.AppendLine($"知识库: {kb}（{SafetyKnowledgeBase.Get(kb).entries.Count} 条）");
        }

        // 标志大挑战场景底部有"下一题"按钮，入口按钮改为底部居中，避免遮挡
        if (rig.gameObject.scene.name == "Scene3")
        {
            var anchorProp = soRig.FindProperty("toggleAnchor");
            var offsetProp = soRig.FindProperty("toggleOffset");
            var sizeProp = soRig.FindProperty("toggleSize");
            if (anchorProp != null) anchorProp.vector2Value = new Vector2(0.5f, 0f);
            if (offsetProp != null) offsetProp.vector2Value = new Vector2(0f, 120f);
            if (sizeProp != null) sizeProp.vector2Value = new Vector2(170f, 52f);
            soRig.ApplyModifiedPropertiesWithoutUndo();
            sb.AppendLine("入口按钮: 底部居中（避开答题按钮）");
        }

        if (rig.GetComponentInChildren<LLM>(true) != null)
        {
            sb.AppendLine("LLM 对象已存在,跳过");
        }
        else
        {
            var go = new GameObject(LlmName);
            go.transform.SetParent(rig.transform, false);

            var llm = go.AddComponent<LLM>();
            var character = go.AddComponent<LLMCharacter>();
            go.AddComponent<LocalChat>();

            // 编辑模式直接写序列化字段(与 LocalChat.Awake 运行时赋值一致)
            llm.model = LocalChat.DefaultModelFile;
            llm.contextSize = 2048;
            character.llm = llm;
            character.systemPrompt = Prompt;
            character.numPredict = 128;
            character.temperature = 0.3f;

            EditorUtility.SetDirty(llm);
            EditorUtility.SetDirty(character);
            sb.AppendLine("已创建并配置: " + LlmName);
        }

        EditorSceneManager.MarkSceneDirty(rig.gameObject.scene);
        if (save) EditorSceneManager.SaveOpenScenes();
        sb.AppendLine("场景已保存: " + rig.gameObject.scene.name);
        return sb.ToString();
    }
}
