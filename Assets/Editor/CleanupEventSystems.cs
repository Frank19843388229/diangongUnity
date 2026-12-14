using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 场景里经常被各个 UI 引导脚本重复创建 EventSystem，导致
/// “There are N event systems in the scene” 每帧刷警告、Editor.log 涨到 GB 级。
/// 这里提供一键清理：保留 1 个可用的，其余删掉。
/// </summary>
public static class CleanupEventSystems
{
    [MenuItem("Tools/清理重复 EventSystem")]
    public static void Cleanup()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[清理 EventSystem] 请先退出播放模式再执行。");
            return;
        }

        EventSystem[] all = UnityEngine.Object.FindObjectsByType<EventSystem>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        if (all.Length <= 1)
        {
            Debug.Log("[清理 EventSystem] 当前场景只有 " + all.Length + " 个，无需处理。");
            return;
        }

        // 优先保留：处于启用状态、且带输入模块的那个。
        EventSystem keeper = null;
        for (int i = 0; i < all.Length; i++)
        {
            EventSystem es = all[i];
            if (es == null || !es.gameObject.activeInHierarchy) continue;
            if (es.GetComponent<BaseInputModule>() == null) continue;
            keeper = es;
            break;
        }
        if (keeper == null) keeper = all[0];

        // 保留的那个如果缺输入模块就补上，否则 UI 收不到点击。
        if (keeper.GetComponent<BaseInputModule>() == null)
        {
#if ENABLE_INPUT_SYSTEM
            var module = keeper.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            module.AssignDefaultActions();
#else
            keeper.gameObject.AddComponent<StandaloneInputModule>();
#endif
        }

        int removed = 0;
        for (int i = 0; i < all.Length; i++)
        {
            EventSystem es = all[i];
            if (es == null || es == keeper) continue;

            GameObject go = es.gameObject;
            if (CanRemoveWholeObject(go))
            {
                Undo.DestroyObjectImmediate(go);
            }
            else
            {
                // 这个对象上还挂着别的东西，只摘掉 EventSystem 相关组件。
                BaseInputModule[] modules = go.GetComponents<BaseInputModule>();
                for (int m = 0; m < modules.Length; m++) Undo.DestroyObjectImmediate(modules[m]);
                Undo.DestroyObjectImmediate(es);
            }
            removed++;
        }

        UnityEngine.SceneManagement.Scene scene = keeper.gameObject.scene;
        if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log("[清理 EventSystem] 删掉 " + removed + " 个，保留 1 个（" + keeper.name +
                  "）。场景已标记为已修改，记得 Ctrl+S 保存。");
    }

    /// <summary>对象上除了 EventSystem / 输入模块 / Transform 之外没有别的东西时才整个删掉。</summary>
    static bool CanRemoveWholeObject(GameObject go)
    {
        if (go.transform.childCount > 0) return false;

        Component[] components = go.GetComponents<Component>();
        for (int i = 0; i < components.Length; i++)
        {
            Component c = components[i];
            if (c == null) continue;
            if (c is EventSystem) continue;
            if (c is BaseInputModule) continue;
            if (c is Transform) continue;
            return false;
        }
        return true;
    }

    [MenuItem("Tools/统计场景 EventSystem 数量")]
    public static void Count()
    {
        EventSystem[] all = UnityEngine.Object.FindObjectsByType<EventSystem>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        Debug.Log("[统计 EventSystem] 当前场景共 " + all.Length + " 个。");
    }
}
