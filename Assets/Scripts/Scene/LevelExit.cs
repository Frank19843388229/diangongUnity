using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 各实训关卡结束/退出时统一的「返回选关大厅」入口。
/// 目标场景为 Assets/Scenes/sence6/LevelSelect.unity（场景名 LevelSelect）。
/// </summary>
public static class LevelExit
{
    public const string LevelSelectScene = "LevelSelect";

    public static void ToLevelSelect()
    {
        Time.timeScale = 1f;
        if (SceneManager.GetActiveScene().name == LevelSelectScene) return;
        SceneManager.LoadScene(LevelSelectScene);
    }
}
