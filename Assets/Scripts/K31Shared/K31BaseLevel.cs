using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace K31Shared
{
    /// <summary>关卡阶段，顺序即视频里的考核流程。</summary>
    public enum K31Stage { Ticket = 0, Tools, Ppe, Rules, Measures, Simulate, Operate, Fault, Finish, Count }

    /// <summary>
    /// K31-01 / K31-02 共用关卡基类（两关仅第 8 阶段与少量数据不同）：
    /// 完善操作票 → 选择工器具和仪器仪表 → 互检安全防护用品 → 倒闸操作执行监护复诵制度（唱票→复诵→确认→执行）→
    /// 倒闸操作安全措施（围栏 / 标示牌 / 摆放工器具）→ 模拟倒闸操作（10/0.4kV 变配电模拟屏）→
    /// 倒闸操作（现场 25 步操作票）→ 第 8 阶段（由子类实现）→ 整理场地。
    /// 不计时、不判分、不终止：错误操作只给原因提示。
    /// </summary>
    public abstract partial class K31BaseLevel : MonoBehaviour
    {
        // ------------------------------------------------------------ 运行状态

        protected K31Stage stage = K31Stage.Ticket;
        protected bool built, pageDirty, finished;
        protected float levelTime;
        protected string taskText = "";

        public K31Stage Stage { get { return stage; } }
        public float LevelTime { get { return levelTime; } }
        public bool Finished { get { return finished; } }

        // ------------------------------------------------------------ 关卡差异（由子类实现）

        protected abstract string LevelTitle { get; }
        protected virtual int TitleFontSize { get { return 23; } }
        protected abstract string TicketSubtitle { get; }
        protected abstract string[] StageShortNames { get; }
        protected abstract string[] StageIconKeys { get; }
        protected abstract ToolDef[] ToolCards { get; }
        protected abstract int ToolNeedCount { get; }
        protected abstract string[] RequiredToolNames { get; }
        protected abstract string OperateDoneNextLabel { get; }
        protected abstract string FinishFlowSummary { get; }
        protected virtual string HeaderSubtitle { get { return "高压实操 · 10/0.4kV 变配电室"; } }
        /// <summary>是否有第 8 个中间阶段（故障排除 / 绝缘测试等）；K31-06 送电倒闸只有 8 个阶段，没有该阶段。</summary>
        protected virtual bool HasStage8 { get { return true; } }
        protected virtual void BuildStage8() { }
        protected virtual void TickStage8(float dt) { }
        protected virtual void EnterStage8() { }
        protected virtual string DebugStage8() { return ""; }

        // ------------------------------------------------------------ 生命周期

        protected void Start()
        {
            if (!built) Build();
        }

        protected void Build()
        {
            built = true;
            SetupCameraAndEventSystem();
            BuildUiRoot();
            GoStage(K31Stage.Ticket, false);
        }

        protected void SetupCameraAndEventSystem()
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

        protected void Update()
        {
            if (!built) return;
            float dt = Time.unscaledDeltaTime;
            if (!finished) levelTime += dt;
            TickStage(dt);
        }

        protected void LateUpdate()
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
            if (s == K31Stage.Fault && !HasStage8) s = K31Stage.Finish;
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
            if (stage + 1 >= K31Stage.Count) return;
            var next = (K31Stage)((int)stage + 1);
            if (next == K31Stage.Fault && !HasStage8) next = K31Stage.Finish;
            GoStage(next);
        }

        /// <summary>顶部阶段条上的标签数（无第 8 阶段时少一个）。</summary>
        protected int StageChipCount { get { return HasStage8 ? (int)K31Stage.Count : (int)K31Stage.Count - 1; } }

        /// <summary>阶段 → 阶段条下标（无第 8 阶段时 Finish 落在最后一个标签上）。</summary>
        protected int ChipIndexOf(K31Stage s)
        {
            if (!HasStage8 && s == K31Stage.Finish) return StageChipCount - 1;
            int i = (int)s;
            return Mathf.Clamp(i, 0, StageChipCount - 1);
        }

        protected K31Stage StageOfChip(int i)
        {
            if (!HasStage8 && i == StageChipCount - 1) return K31Stage.Finish;
            return (K31Stage)i;
        }

        protected int stageEpoch;

        /// <summary>延时自动进入下一阶段；期间重玩或被别的逻辑切了阶段，这次跳关就作废。</summary>
        protected void NextStageLater(float seconds)
        {
            int e = stageEpoch;
            StartCoroutine(Delayed(seconds, () => { if (e == stageEpoch) NextStage(); }));
        }

        protected IEnumerator Delayed(float seconds, Action onDone)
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

        protected void RebuildStage()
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
                case K31Stage.Fault: if (HasStage8) BuildStage8(); break;
                case K31Stage.Finish: BuildFinish(); break;
            }
            RefreshChrome();
        }

        protected void TickStage(float dt)
        {
            switch (stage)
            {
                case K31Stage.Measures: TickMeasures(dt); break;
                case K31Stage.Simulate: TickSimulate(dt); break;
                case K31Stage.Operate: TickOperate(dt); break;
                case K31Stage.Fault: if (HasStage8) TickStage8(dt); break;
                case K31Stage.Finish: TickFinish(dt); break;
            }
        }

        public void ResetLevel(bool announce)
        {
            levelTime = 0f;
            finished = false;
            ClearConfetti();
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
        protected void ScoreGood()
        {
            Sfx(SfxKind.Good, 0.75f);
        }

        /// <summary>错误操作：播放错误音效并提示原因（不判分、不终止）。</summary>
        protected void ScoreBad(string reason)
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
        protected static readonly List<RaycastResult> testHits = new List<RaycastResult>();

        protected static PointerEventData TestPointer(float x, float y)
        {
            var es = EventSystem.current;
            return new PointerEventData(es) { position = new Vector2(x, Screen.height - y), button = PointerEventData.InputButton.Left };
        }

        protected static GameObject TestRaycast(PointerEventData e)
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
