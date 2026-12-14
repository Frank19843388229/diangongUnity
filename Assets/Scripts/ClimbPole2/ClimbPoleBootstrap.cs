using UnityEngine;

namespace ClimbPole2
{
    /// <summary>场景里只需要挂这一个组件，舞台 / 角色 / UI 全部在运行时生成。</summary>
    [DisallowMultipleComponent]
    public class ClimbPoleBootstrap : MonoBehaviour
    {
        public Camera targetCamera;

        /// <summary>true = 视频互动版（真人实操视频 + 对话框选项）；false = 旧版 sprite 舞台。</summary>
        public bool videoMode = true;

        void Awake()
        {
            Application.targetFrameRate = 60;

            var cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
            }

            cam.orthographic = true;
            cam.orthographicSize = 2.45f;
            cam.transform.position = new Vector3(0f, 1.75f, -10f);
            cam.transform.rotation = Quaternion.identity;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.03f, 0.045f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 60f;

            if (videoMode)
            {
                var vg = gameObject.AddComponent<VgGame>();
                vg.Init(cam);
            }
            else
            {
                var game = gameObject.AddComponent<ClimbPoleGame>();
                game.Init(cam);
            }
        }
    }
}
