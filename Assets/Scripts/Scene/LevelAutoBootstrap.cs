using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 所有关卡的场景自动挂载统一入口：
/// 直接播放本场景走 AfterSceneLoad；从选关页 LoadScene 进来时只会触发 sceneLoaded，
/// 所以两条路都挂上，保证无论怎么进入都会创建关卡对象。各关卡只保留一行 Hook 调用。
/// </summary>
public static class LevelAutoBootstrap
{
    static readonly List<Action> ensures = new List<Action>();
    static bool hooked;

    public static void Hook(Action ensure)
    {
        if (!ensures.Contains(ensure)) ensures.Add(ensure);
        if (!hooked)
        {
            hooked = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        RunAll();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RunAll();
    }

    static void RunAll()
    {
        for (int i = 0; i < ensures.Count; i++) ensures[i]();
    }

    /// <summary>场景名是否匹配（忽略大小写，可附带别名）。</summary>
    public static bool SceneIs(string sceneName, string target, params string[] aliases)
    {
        if (string.Equals(sceneName, target, StringComparison.OrdinalIgnoreCase)) return true;
        if (aliases != null)
            for (int i = 0; i < aliases.Length; i++)
                if (string.Equals(sceneName, aliases[i], StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>当前激活场景匹配时，若场景中还没有关卡组件就创建一个挂上。</summary>
    public static void Ensure<T>(string target, string objectName, params string[] aliases) where T : MonoBehaviour
    {
        var active = SceneManager.GetActiveScene();
        if (!SceneIs(active.name, target, aliases)) return;
        if (UnityEngine.Object.FindAnyObjectByType<T>() != null) return;
        var go = new GameObject(objectName);
        go.AddComponent<T>();
    }
}
