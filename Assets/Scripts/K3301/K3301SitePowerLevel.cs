using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace K3301
{
    /// <summary>关卡阶段，顺序即视频里的施工流程。</summary>
    public enum K33Stage { Ppe = 0, Tools, Inspect, Cable, Wire, Test, Power, Finish, Count }

    /// <summary>
    /// K33-01 施工现场临时用电搭设（小游戏合集版）。
    /// 依据泽众培训实操视频 BV1SMJC6sE7r：穿戴劳保 → 备齐工器具 → 开箱检查（箱门接地线 / 元件紧固 / 漏保试验）→
    /// 电缆选型敷设 → TN-S 三级配电接线（螺丝刀规范）→ 万用表 / 兆欧表检测并口述汇报 → 申请送电 / 试跳 / 停电 → 拆线收工。
    /// 无分数、无倒计时、无终止判定：错误操作只给提示反馈，每个阶段是一种不同的小游戏。
    /// 接线交互遵循 WIRING_SCREWDRIVER_STANDARD.md（拧松出橙圈 → 接线 → 复紧后校验）。
    /// </summary>
    public partial class K3301SitePowerLevel : MonoBehaviour
    {
        public const string TargetSceneName = "K3301";
        const string ResDir = "K3301";

        static readonly string[] StageNames =
        {
            "穿戴劳保", "备齐工具", "开箱检查", "敷设电缆", "配电箱接线", "线路检测", "送电试运", "停电收工"
        };

        static readonly string[] StageIcons =
        {
            "K3201/tool_helmet", "K3201/tool_wrench", "K3201/ui_door", "K3201/ui_bus",
            "K3201/ui_breaker", "K3201/tool_multimeter", "K3201/ui_bolt", "K3201/ui_trash"
        };

        // ------------------------------------------------------------ 运行状态

        K33Stage stage = K33Stage.Ppe;
        bool built, pageDirty, finished;
        float levelTime;
        int mistakes;
        readonly int[] stageMistakes = new int[(int)K33Stage.Count];
        int combo, comboBest;
        string taskText = "";

        public K33Stage Stage { get { return stage; } }
        public int Mistakes { get { return mistakes; } }
        public int Combo { get { return combo; } }
        public int ComboBest { get { return comboBest; } }
        public float LevelTime { get { return levelTime; } }
        public bool Finished { get { return finished; } }
        public int StageMistakeCount(K33Stage s) { return stageMistakes[(int)s]; }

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
            return string.Equals(sceneName, TargetSceneName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(sceneName, "k3301", StringComparison.OrdinalIgnoreCase);
        }

        static void EnsureLevel()
        {
            var active = SceneManager.GetActiveScene();
            if (!IsLevelScene(active.name)) return;
            if (FindAnyObjectByType<K3301SitePowerLevel>() != null) return;
            var go = new GameObject("K3301SitePowerLevel");
            go.AddComponent<K3301SitePowerLevel>();
        }

        void Start()
        {
            if (!built) Build();
        }

        void Build()
        {
            built = true;
            SetupCameraAndEventSystem();
            DefineBoard();
            BuildUiRoot();
            GoStage(K33Stage.Ppe, false);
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
            TickCombo(dt);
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

        /// <summary>进入指定阶段（会清掉本阶段之前的所有界面与交互状态）。</summary>
        public void GoStage(K33Stage s, bool celebrate = true)
        {
            stage = s;
            stageEpoch++;
            taskText = "";
            CloseModal();
            GuideOff();
            switch (s)
            {
                case K33Stage.Ppe: EnterPpe(); break;
                case K33Stage.Tools: EnterTools(); break;
                case K33Stage.Inspect: EnterInspect(); break;
                case K33Stage.Cable: EnterCable(); break;
                case K33Stage.Wire: EnterWire(); break;
                case K33Stage.Test: EnterTest(); break;
                case K33Stage.Power: EnterPower(); break;
                case K33Stage.Finish: EnterFinish(); break;
            }
            pageDirty = true;
            if (celebrate)
            {
                Sfx(SfxKind.Win, 0.55f);
                Confetti(false);
            }
        }

        public void NextStage()
        {
            if (stage + 1 < K33Stage.Count) GoStage(stage + 1);
        }

        int stageEpoch;     // 每进入一次阶段 +1

        /// <summary>延时自动进入下一阶段；期间重玩或被别的逻辑切了阶段，这次跳关就作废。</summary>
        void NextStageLater(float seconds)
        {
            int e = stageEpoch;
            StartCoroutine(Delayed(seconds, () => { if (e == stageEpoch) NextStage(); }));
        }

        /// <summary>把当前阶段界面标记为待重建（下一帧 LateUpdate 重建）。</summary>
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
                case K33Stage.Ppe: BuildPpe(); break;
                case K33Stage.Tools: BuildTools(); break;
                case K33Stage.Inspect: BuildInspect(); break;
                case K33Stage.Cable: BuildCable(); break;
                case K33Stage.Wire: BuildWire(); break;
                case K33Stage.Test: BuildTest(); break;
                case K33Stage.Power: BuildPower(); break;
                case K33Stage.Finish: BuildFinish(); break;
            }
            RefreshChrome();
        }

        void TickStage(float dt)
        {
            switch (stage)
            {
                case K33Stage.Tools: TickTools(dt); break;
                case K33Stage.Inspect: TickInspect(dt); break;
                case K33Stage.Cable: TickCable(dt); break;
                case K33Stage.Wire: TickWire(dt); break;
                case K33Stage.Test: TickTest(dt); break;
                case K33Stage.Power: TickPower(dt); break;
                case K33Stage.Finish: TickFinish(dt); break;
            }
        }

        public void ResetLevel(bool announce)
        {
            mistakes = 0;
            Array.Clear(stageMistakes, 0, stageMistakes.Length);
            combo = 0;
            comboBest = 0;
            levelTime = 0f;
            finished = false;
            // 旧阶段遗留的延时回调（自动进入下一阶段等）不能带进新一轮
            StopAllCoroutines();
            toastSeq++;
            if (toastRt != null) toastRt.gameObject.SetActive(false);
            if (toastGroup != null) toastGroup.alpha = 0f;
            SetMotorRunning(false);
            ResetSiteState();
            GoStage(K33Stage.Ppe, false);
            if (announce) Toast("已重新开始", ToastKind.Info);
        }

        // ------------------------------------------------------------ 反馈：连击、失误、任务提示

        /// <summary>更新顶栏下方的任务提示。</summary>
        public void SetTask(string text)
        {
            taskText = text ?? "";
            RefreshBanner();
        }

        /// <summary>正确操作：连击 +1，音调随连击升高。</summary>
        void ScoreGood()
        {
            combo++;
            if (combo > comboBest) comboBest = combo;
            Sfx(SfxKind.Good, 0.75f, 1f + Mathf.Min(combo, 14) * 0.045f);
            if (combo >= 3 && comboHintRt != null)
            {
                comboHintText.text = "连击 ×" + combo;
                comboHintRt.gameObject.SetActive(true);
                comboPop = 1f;
            }
        }

        /// <summary>错误操作：连击清零，记一次失误并提示原因（不扣分、不终止）。</summary>
        void ScoreBad(string reason)
        {
            combo = 0;
            if (comboHintRt != null) comboHintRt.gameObject.SetActive(false);
            if (!finished)
            {
                mistakes++;
                stageMistakes[(int)stage]++;
            }
            Sfx(SfxKind.Bad, 0.7f);
            if (!string.IsNullOrEmpty(reason)) Toast(reason, ToastKind.Bad, 3.2f);
        }

        // ------------------------------------------------------------ 调试 / 自动化测试钩子

        public string DebugState()
        {
            return "stage=" + stage + " mistakes=" + mistakes + " combo=" + combo + " time=" + levelTime.ToString("0.0") + DebugStageState();
        }

#if UNITY_EDITOR
        // 编辑器内自动化测试：走真实的射线检测与事件分发，不依赖模拟输入设备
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
