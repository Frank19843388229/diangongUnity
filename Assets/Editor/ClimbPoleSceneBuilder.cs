using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ClimbPole2.EditorTools
{
    /// <summary>登杆作业场景的创建 / 打开 / 加入构建列表。</summary>
    public static class ClimbPole2SceneBuilder
    {
        const string ScenePath = "Assets/Scenes/ClimbPole2.unity";

        [MenuItem("Tools/登杆作业/创建（或重建）场景", false, 10)]
        public static void CreateScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                bool overwrite = EditorUtility.DisplayDialog("登杆作业",
                    ScenePath + " 已存在，是否覆盖？", "覆盖", "取消");
                if (!overwrite) return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 2.45f;
            cam.transform.position = new Vector3(0f, 1.75f, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.03f, 0.045f);
            camGo.AddComponent<AudioListener>();

            var root = new GameObject("ClimbPole2");
            root.AddComponent<ClimbPoleBootstrap>();

            System.IO.Directory.CreateDirectory(Application.dataPath + "/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            AssetDatabase.Refresh();
            Debug.Log("[ClimbPole2] 场景已保存: " + ScenePath);
        }

        [MenuItem("Tools/登杆作业/运行场景", false, 11)]
        public static void OpenScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                CreateScene();
                return;
            }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        [MenuItem("Tools/登杆作业/加入 Build Settings", false, 12)]
        public static void AddToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path != ScenePath) continue;
                scenes[i] = new EditorBuildSettingsScene(ScenePath, true);
                EditorBuildSettings.scenes = scenes.ToArray();
                Debug.Log("[ClimbPole2] 已在 Build Settings 中启用: " + ScenePath);
                return;
            }
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[ClimbPole2] 已加入 Build Settings: " + ScenePath);
        }
    }
}
