using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ClimbPole2
{
    /// <summary>
    /// 登杆作业场景只挂这一个组件：运行时创建全屏动捕舞台与界面。
    /// 同时注册 RuntimeInitializeOnLoad / sceneLoaded，保证从选关页 LoadScene 进入也一定可用。
    /// </summary>
    [DisallowMultipleComponent]
    public class ClimbPoleBootstrap : MonoBehaviour
    {
        public Camera targetCamera;
        public const string SceneName = "ClimbPole2";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void HookBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureLevel();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureLevel();
        }

        void Awake()
        {
            SetupCamera();
            EnsureLevel();
        }

        void SetupCamera()
        {
            Application.targetFrameRate = 60;
            var cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                go.tag = "MainCamera";
                cam = go.GetComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.transform.rotation = Quaternion.identity;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.025f, 0.05f, 0.08f, 1f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 60f;
            if (cam.GetComponent<AudioListener>() == null && UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null)
                cam.gameObject.AddComponent<AudioListener>();
        }

        static bool IsLevelScene(string sceneName)
        {
            return string.Equals(sceneName, SceneName, StringComparison.OrdinalIgnoreCase);
        }

        static void EnsureLevel()
        {
            var active = SceneManager.GetActiveScene();
            if (!IsLevelScene(active.name)) return;
            if (UnityEngine.Object.FindAnyObjectByType<ClimbPoleMocapLevel>() != null) return;
            var go = new GameObject("ClimbPoleMocapLevel");
            go.AddComponent<ClimbPoleMocapLevel>();
        }
    }
}
