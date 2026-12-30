using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace K3102
{
    /// <summary>关卡阶段，顺序即视频里的考核流程。</summary>
    public enum K31Stage { Ticket = 0, Tools, Ppe, Rules, Measures, Simulate, Operate, Fault, Finish, Count }

    /// <summary>
    /// K31-02 1# 变压器低压绕组对地绝缘测试（10/0.4kV 变配电系统成套开关柜）。
    /// 依据泽众培训实操视频 BV1jLxs68ET7：完善操作票 → 选择工器具和仪器仪表 → 互检安全防护用品 →
    /// 倒闸操作执行监护复诵制度（唱票→复诵→确认→执行）→ 倒闸操作安全措施（围栏 / 标示牌 / 摆放工器具）→
    /// 模拟倒闸操作（10/0.4kV 变配电模拟屏）→ 倒闸操作（现场 25 步操作票）→
    /// 绝缘测试（1# 变压器低压绕组对地绝缘测试，兆欧表交互沿用 Scene2 实现）→ 整理场地。
    /// 不计时、不判分、不终止：错误操作只给原因提示。
    /// </summary>
    public partial class K3102WindingLevel : MonoBehaviour
    {
        public const string TargetSceneName = "K3102";
        const string ResDir = "K3102";

        static readonly string[] StageNames =
        {
            "操作票", "工器具", "互检", "复诵", "安全措施", "模拟倒闸", "倒闸操作", "绝缘测试", "整理场地"
        };

        static readonly string[] StageFullNames =
        {
            "完善操作票", "选择工器具和仪器仪表", "互检安全防护用品", "倒闸操作执行监护复诵制度",
            "倒闸操作安全措施", "模拟倒闸操作", "倒闸操作", "1# 变压器低压绕组对地绝缘测试", "整理场地"
        };

        static readonly string[] StageIcons =
        {
            "K3201/ui_sheet", "K3201/tool_wrench", "K3201/tool_helmet", "K3201/ui_screen",
            "K3201/ui_fence", "K3201/ui_sheet_switch", "K3201/ui_breaker", "K3201/tool_megger", "K3201/ui_box"
        };

        // ------------------------------------------------------------ 运行状态

        K31Stage stage = K31Stage.Ticket;
        bool built, pageDirty, finished;
        float levelTime;
        string taskText = "";

        public K31Stage Stage { get { return stage; } }
        public float LevelTime { get { return levelTime; } }
        public bool Finished { get { return finished; } }

        // ------------------------------------------------------------ 启动与生命周期

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoadedBootstrap;
            SceneManager.sceneLoaded += OnSceneLoadedBootstrap;
            EnsureLevel();
        }

        static void OnSceneLoadedBootstrap(Scene scene, LoadSceneMode mode)
        {
            EnsureLevel();
        }

        static bool IsLevelScene(string sceneName)
        {
            return string.Equals(sceneName, TargetSceneName, StringComparison.OrdinalIgnoreCase);
        }

        static void EnsureLevel()
        {
            var active = SceneManager.GetActiveScene();
            if (!IsLevelScene(active.name)) return;
            if (FindAnyObjectByType<K3102WindingLevel>() != null) return;
            var go = new GameObject("K3102WindingLevel");
            go.AddComponent<K3102WindingLevel>();
        }

        void Start()
        {
            if (!built) Build();
        }

        void Build()
        {
            built = true;
            SetupCameraAndEventSystem();
            BuildUiRoot();
            GoStage(K31Stage.Ticket, false);
        }

        void SetupCameraAndEventSystem()
        {
            var cam = Camera.main;
            if (cam == null) cam = FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera));
                camGo.tag = "MainCamera";
                cam = camGo.GetComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5f;
                camGo.transform.position = new Vector3(0f, 0f, -10f);
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BgBot;

            var es = FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                var esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es = esGo.GetComponent<EventSystem>();
            }
            var inputMod = es.GetComponent<InputSystemUIInputModule>();
            if (inputMod == null) inputMod = es.gameObject.AddComponent<InputSystemUIInputModule>();
            if (!inputMod.enabled) inputMod.enabled = true;
            inputMod.AssignDefaultActions();
        }

        void Update()
        {
            if (!built) return;
            float dt = Time.unscaledDeltaTime;
            if (!finished) levelTime += dt;
            TickStage(dt);
        }

        void LateUpdate()
        {
            if (!built) return;
            if (pageDirty)
            {
                pageDirty = false;
                RebuildStage();
            }
            UpdateGuide();
        }

        // ------------------------------------------------------------ 阶段流转

        public void GoStage(K31Stage s, bool celebrate = true)
        {
            stage = s;
            stageEpoch++;
            taskText = "";
            CloseModal();
            GuideOff();
            EnterStageData(s);
            pageDirty = true;
            if (celebrate)
            {
                Sfx(SfxKind.Win, 0.55f);
                Confetti(false);
            }
        }

        public void NextStage()
        {
            if (stage + 1 < K31Stage.Count) GoStage(stage + 1);
        }

        int stageEpoch;

        /// <summary>延时自动进入下一阶段；期间重玩或被别的逻辑切了阶段，这次跳关就作废。</summary>
        void NextStageLater(float seconds)
        {
            int e = stageEpoch;
            StartCoroutine(Delayed(seconds, () => { if (e == stageEpoch) NextStage(); }));
        }

        IEnumerator Delayed(float seconds, Action onDone)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            if (onDone != null) onDone();
        }

        public void RefreshStage()
        {
            pageDirty = true;
        }

        void RebuildStage()
        {
            Clear(stageLayer);
            ClearTransientFx();
            switch (stage)
            {
                case K31Stage.Ticket: BuildTicket(); break;
                case K31Stage.Tools: BuildTools(); break;
                case K31Stage.Ppe: BuildPpe(); break;
                case K31Stage.Rules: BuildRules(); break;
                case K31Stage.Measures: BuildMeasures(); break;
                case K31Stage.Simulate: BuildSimulate(); break;
                case K31Stage.Operate: BuildOperate(); break;
                case K31Stage.Fault: BuildTest(); break;
                case K31Stage.Finish: BuildFinish(); break;
            }
            RefreshChrome();
        }

        void TickStage(float dt)
        {
            switch (stage)
            {
                case K31Stage.Measures: TickMeasures(dt); break;
                case K31Stage.Simulate: TickSimulate(dt); break;
                case K31Stage.Operate: TickOperate(dt); break;
                case K31Stage.Fault: TickTest(dt); break;
                case K31Stage.Finish: TickFinish(dt); break;
            }
        }

        public void ResetLevel(bool announce)
        {
            levelTime = 0f;
            finished = false;
            StopAllCoroutines();
            toastSeq++;
            if (toastRt != null) toastRt.gameObject.SetActive(false);
            if (toastGroup != null) toastGroup.alpha = 0f;
            ResetBoardState();
            GoStage(K31Stage.Ticket, false);
            if (announce) Toast("已重新开始", ToastKind.Info);
        }

        // ------------------------------------------------------------ 反馈：任务提示

        public void SetTask(string text)
        {
            taskText = text ?? "";
            RefreshBanner();
        }

        /// <summary>正确操作：播放正确音效（不判分）。</summary>
        void ScoreGood()
        {
            Sfx(SfxKind.Good, 0.75f);
        }

        /// <summary>错误操作：播放错误音效并提示原因（不判分、不终止）。</summary>
        void ScoreBad(string reason)
        {
            Sfx(SfxKind.Bad, 0.7f);
            if (!string.IsNullOrEmpty(reason)) Toast(reason, ToastKind.Bad, 3.2f);
        }

        // ------------------------------------------------------------ 调试 / 自动化测试钩子

        public string DebugState()
        {
            return "stage=" + stage + " time=" + levelTime.ToString("0.0") + DebugStageState();
        }

#if UNITY_EDITOR
        static readonly List<RaycastResult> testHits = new List<RaycastResult>();

        static PointerEventData TestPointer(float x, float y)
        {
            var es = EventSystem.current;
            return new PointerEventData(es) { position = new Vector2(x, Screen.height - y), button = PointerEventData.InputButton.Left };
        }

        static GameObject TestRaycast(PointerEventData e)
        {
            testHits.Clear();
            EventSystem.current.RaycastAll(e, testHits);
            return testHits.Count > 0 ? testHits[0].gameObject : null;
        }

        /// <summary>测试钩子：点击页面坐标 (x, y)，返回命中的物体名。</summary>
        public string TestClick(float x, float y)
        {
            if (modalOpen) return "modal open";
            var e = TestPointer(x, y);
            var go = TestRaycast(e);
            if (go == null) return "no hit";
            ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.pointerClickHandler);
            return "click " + go.name;
        }

        /// <summary>测试钩子：从页面坐标 (x1, y1) 拖到 (x2, y2)。</summary>
        public string TestDrag(float x1, float y1, float x2, float y2, int steps)
        {
            var e = TestPointer(x1, y1);
            var go = TestRaycast(e);
            if (go == null) return "no hit";
            ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.beginDragHandler);
            for (int i = 1; i <= steps; i++)
            {
                e.position = new Vector2(Mathf.Lerp(x1, x2, i / (float)steps), Screen.height - Mathf.Lerp(y1, y2, i / (float)steps));
                ExecuteEvents.Execute(go, e, ExecuteEvents.dragHandler);
            }
            e.position = new Vector2(x2, Screen.height - y2);
            ExecuteEvents.Execute(go, e, ExecuteEvents.endDragHandler);
            ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.pointerUpHandler);
            return "drag " + go.name;
        }
#endif
    }
}
