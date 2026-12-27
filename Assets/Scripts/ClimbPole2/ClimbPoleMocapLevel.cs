using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ClimbPole2
{
    /// <summary>登杆作业流程（媒体3真人动捕驱动）：选具 → 穿戴检查 → 冲击试验 → 登杆 → 杆上保护 → 下杆收工。</summary>
    public enum MocapStage { Pick = 0, Wear, Impact, Climb, Protect, Finish, Count }

    /// <summary>
    /// 登杆作业实操关卡（重写版）：整关主画面是 media3.mp4 的 33 点真人动捕骨架舞台，
    /// 每一步都直接作用在骨架上——把真实工器具拖到骨架对应关节、按骨架受力/抬脚节奏操作、
    /// 沿杆上挂点完成高挂低用。没有弹出式示范、没有独立侧栏说明卡。
    /// </summary>
    public partial class ClimbPoleMocapLevel : MonoBehaviour
    {
        public const string TargetSceneName = "ClimbPole2";

        static readonly string[] StageNames =
        {
            "用具选配", "穿戴检查", "冲击试验", "登杆作业", "杆上保护", "下杆收工"
        };

        static readonly string[] StageChipNames =
        {
            "用具选配", "穿戴检查", "冲击试验", "登杆作业", "杆上保护", "下杆收工"
        };

        struct ItemDef
        {
            public string id, name, sub, art;
            public bool weight;
            public ItemDef(string id, string name, string sub, string art, bool weight = false)
            {
                this.id = id; this.name = name; this.sub = sub; this.art = art; this.weight = weight;
            }
        }

        static readonly ItemDef[] ItemList =
        {
            new ItemDef("belt", "安全带", "含围杆带、安全绳", "safety_belt"),
            new ItemDef("rope", "安全绳", "登杆保护用", "safety_rope"),
            new ItemDef("clasp", "脚扣", "登杆承力用具", "foot_clasp"),
            new ItemDef("fence", "伸缩围栏", "现场围护用品", "fence_telescopic"),
            new ItemDef("sign", "警示牌", "现场警示用品", "sign_no_close_warning"),
            new ItemDef("arrester", "防坠器", "杆上防坠落", "fall_arrester"),
            new ItemDef("load", "试验载荷", "拖到高亮受力部位", "", true),
            new ItemDef("protectRope", "保护绳", "高挂低用", "safety_rope"),
            new ItemDef("packArrester", "防坠器", "清点入箱", "fall_arrester"),
            new ItemDef("packClasp", "脚扣", "清点入箱", "foot_clasp"),
            new ItemDef("packBelt", "安全带", "清点入箱", "safety_belt"),
            new ItemDef("packRope", "安全绳", "清点入箱", "safety_rope"),
        };

        static ItemDef Item(string id)
        {
            for (int i = 0; i < ItemList.Length; i++)
                if (ItemList[i].id == id) return ItemList[i];
            return new ItemDef(id, id, "", "", false);
        }

        struct RhythmCue
        {
            public float t;   // 源视频里该脚抬到最高的时刻（参考）
            public int side;  // 0 = 左脚，1 = 右脚
            public float a, b; // 点中后播放的动捕区间：这只脚从抬起到落稳
            public RhythmCue(float t, int side, float a, float b) { this.t = t; this.side = side; this.a = a; this.b = b; }
        }

        // 节奏点直接取自 media3 动捕：抬脚极值时刻；每点中一次，只播放对应那一脚的「抬起→落稳」区间，播完定格等下一次点击。
        static readonly RhythmCue[] ClimbCues =
        {
            new RhythmCue(201.76f, 1, 200.90f, 202.90f), // 右脚
            new RhythmCue(204.10f, 0, 202.90f, 205.50f), // 左脚
            new RhythmCue(206.14f, 1, 205.50f, 207.10f), // 右脚
            new RhythmCue(207.77f, 0, 207.10f, 208.35f), // 左脚
            new RhythmCue(208.94f, 1, 208.35f, 209.65f), // 右脚
            new RhythmCue(210.20f, 0, 209.65f, 210.80f), // 左脚
        };

        static readonly RhythmCue[] DownCues =
        {
            new RhythmCue(243.96f, 1, 243.90f, 244.70f), // 右脚
            new RhythmCue(244.90f, 0, 244.70f, 246.30f), // 左脚
            new RhythmCue(246.35f, 1, 246.30f, 247.70f), // 右脚
            new RhythmCue(248.80f, 0, 247.70f, 249.80f), // 左脚
        };

        // 动捕片段取景范围（源视频秒数，均在有效检出区间内，且只取姿态干净的段落；
        // 选段依据与清洗流程见 CLIMBPOLE_LEVEL_DESIGN.md 第 4 节）
        const float PickA = 169.3f, PickB = 170.9f;
        const float WearA = 69.2f, WearB = 72.8f;
        const float ClimbPrepA = 197.6f, ClimbPrepB = 212.7f;
        const float ClimbRhythmA = 200.9f, ClimbRhythmB = 210.8f;
        const float ProtectA = 222.0f, ProtectB = 229.8f;
        const float DownA = 243.9f, DownB = 249.8f;
        const float PackA = 84.2f, PackB = 89.2f;

        // 安全绳冲击试验：实拍里先拿绳走到电杆旁、把绳挂到杆上、再转身背对电杆把绳拉直（154.25→158.80 过渡段），
        // 进入本项自动播一遍后定格在 158.80（挂好绳、拉直站好的姿势 = 点击「施加冲击」之前看到的那一帧）；
        // 拖载荷后循环冲击段 158.80↔159.6（人往后退、把绳拉直 = 施加冲击，来回播放；159.7 起左手点失效所以截到 159.6），
        // 合格后直接切围杆带（取景仍按 154.25–158.80 不重算）
        const float RopeWalkA = 154.25f, RopeWalkB = 158.80f, RopePullB = 159.6f;
        // 围杆带冲击试验：实拍里在架子旁转身拿围杆带、走回电杆旁、把围杆带套到杆上（162.5→168.5 过渡段），
        // 进入本项自动播一遍后定格在 168.5，拖载荷后跳到冲击段 179.4→182.2 循环。
        // 162.5~166.5 人在远处走回来，取景时开了「脚贴地」把最低的脚踩到地面线（见 clipGroundFeet）
        const float BeltWalkA = 162.5f, BeltWalkB = 168.5f;
        static readonly float[] ImpactA = { 141.95f, RopeWalkA, 179.4f };
        static readonly float[] ImpactB = { 143.85f, RopeWalkB, 182.2f };

        // ------------------------------------------------------------ 运行状态

        MocapStage stage = MocapStage.Pick;
        bool built, pageDirty, finished, transitioning;
        float levelTime;
        int mistakes;
        readonly int[] stageMistakes = new int[(int)MocapStage.Count];
        int combo, comboBest;
        float comboTimer;
        int stars;

        public MocapStage Stage { get { return stage; } }
        public bool Finished { get { return finished; } }
        public int Mistakes { get { return mistakes; } }
        public int Combo { get { return combo; } }
        public int ComboBest { get { return comboBest; } }
        public float LevelTime { get { return levelTime; } }
        public int Stars { get { return stars; } }
        public string CurrentTask { get { return taskTextValue; } }
        public bool Transitioning { get { return transitioning; } }
        public int StageMistakeCount(MocapStage s) { return stageMistakes[(int)s]; }

        // 动捕播放
        float clipStart, clipEnd, clipTime, clipLoopStart;
        bool clipLoop = true;
        bool clipYoyo; // 循环段来回播放（clipLoopStart ↔ clipEnd 往复，用于安全绳冲击段 158.80↔159.6）
        float clipDir = 1f;
        bool clipPlaying; // false = 骨架定格在片段首帧，等玩家把物品拖到人物身上（对应部位）后才开始播放
        float clipStopAt = -1f; // ≥0：播到该时刻自动定格（安全绳 / 围杆带「走到电杆旁套好」过渡段）
        float clipSpeed = 1f;
        float clipViewLeft, clipViewTop, clipViewW = 1100f, clipViewH = 620f;
        bool clipGroundFeet; // 过渡段脚贴地：实拍里人从远处走来，按原取景脚会悬在地面线以上，这里把最低的脚踩到地面线（y=900）
        bool rhythmActive;
        RhythmCue[] rhythmCues;
        int rhythmNeed, rhythmDone;
        bool rhythmStepPlaying;      // 正在播放某一次点击触发的「抬脚→落脚」动作
        float rhythmStepStopAt = -1f; // 这一步播到的源视频时刻（播到这里就定格）

        // 各阶段状态
        readonly HashSet<string> picked = new HashSet<string>();
        readonly bool[] wearAttached = new bool[3];
        readonly bool[] wearChecked = new bool[3];
        bool wearInspect;

        int impactTest;
        bool impactLoaded, impactHeld;
        float impactHold;
        readonly bool[] impactPassed = new bool[3];

        bool arrestHooked;

        int protectStep;

        int finishKind; // 0 = 下杆，1 = 整理收工
        readonly HashSet<string> packed = new HashSet<string>();

        // ------------------------------------------------------------ 生命周期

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
            if (FindAnyObjectByType<ClimbPoleMocapLevel>() != null) return;
            var go = new GameObject("ClimbPoleMocapLevel");
            go.AddComponent<ClimbPoleMocapLevel>();
        }

        void Start()
        {
            if (!built) Build();
        }

        void Build()
        {
            built = true;
            SetupEventSystem();
            // 先把动捕数据读出来，保证第一帧就有骨架
            var mocap = MocapData.Instance;
            if (mocap == null) Debug.LogWarning("[ClimbPole2] 动捕数据未加载");
            BuildUiRoot();
            GoStage(MocapStage.Pick, false);
        }

        void SetupEventSystem()
        {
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

            if (pageDirty)
            {
                pageDirty = false;
                RebuildStageUi();
            }

            if (!finished)
            {
                AdvanceClip(dt);
                TickKeyboard();
            }
            TickStage(dt);
            UpdateStageVisuals(dt);
            UpdateToast(dt);
            UpdateConfetti(dt);
            UpdateFollows();
            UpdateLiveChrome();
        }

        void UpdateLiveChrome()
        {
            if (timerText != null) timerText.text = "用时 " + FormatTime(levelTime);
        }

        void TickCombo(float dt)
        {
            if (combo > 0)
            {
                comboTimer -= dt;
                if (comboTimer <= 0f)
                {
                    combo = 0;
                    RefreshCombo();
                }
            }
        }

        void RefreshCombo()
        {
            if (comboText == null) return;
            comboText.text = "连击 ×" + combo;
            comboText.color = combo > 0 ? Warn : Dim;
        }

        void ScoreGood()
        {
            combo++;
            if (combo > comboBest) comboBest = combo;
            comboTimer = 4f;
            RefreshCombo();
            PlaySfx(Snd.Good);
        }

        void ScoreBad()
        {
            mistakes++;
            stageMistakes[(int)stage]++;
            combo = 0;
            comboTimer = 0f;
            RefreshCombo();
            PlaySfx(Snd.Bad);
        }

        // ------------------------------------------------------------ 动捕片段与取景

        void SetClip(float a, float b, bool loop, bool autoplay = false)
        {
            clipStart = a;
            clipEnd = b;
            clipLoop = loop;
            clipYoyo = false;
            clipDir = 1f;
            clipTime = a;
            clipLoopStart = a;
            clipStopAt = -1f;
            clipSpeed = 1f;
            clipPlaying = autoplay;
            clipGroundFeet = false;
            if (skel != null)
            {
                // 取景：按该时间段内动捕骨架的分位包围盒，把人物稳定放在舞台中央偏左
                float x0, x1, y0, y1;
                if (MocapData.Instance != null && MocapData.Instance.Bounds(a, b, out x0, out x1, out y0, out y1))
                {
                    float h = Mathf.Max(40f, y1 - y0);
                    float scale = TargetFigH / h;
                    clipViewH = PageH / scale;
                    clipViewW = PageW / scale;
                    float cx = (x0 + x1) * 0.5f;
                    float cy = (y0 + y1) * 0.5f;
                    clipViewLeft = cx - (TargetCx / PageW) * clipViewW;
                    clipViewTop = cy - (TargetCy / PageH) * clipViewH;
                }
                ApplyClipView();
            }
        }

        /// <summary>把当前 clipTime 画到骨架上；clipGroundFeet 时把最低的脚（脚跟/脚尖 29~32）贴到地面线 y=900。</summary>
        void ApplyClipView()
        {
            if (skel == null) return;
            float top = clipViewTop;
            if (clipGroundFeet && MocapData.Instance != null)
            {
                float scale = PageW / clipViewW;
                float bottom = -1f;
                for (int j = 29; j <= 32; j++)
                {
                    float x, y, vis;
                    if (!MocapData.Instance.PointAt(clipTime, j, out x, out y, out vis)) continue;
                    float py = (y - top) * scale;
                    if (py > bottom) bottom = py;
                }
                if (bottom > 0f) top += (bottom - 900f) / scale;
            }
            skel.SetView(clipViewLeft, top, clipViewW, clipViewH);
            skel.SetTime(clipTime);
        }

        /// <summary>开始播放当前动捕片段（拖拽落点正确时调用；已播放则无副作用）。</summary>
        void PlayClip()
        {
            clipPlaying = true;
        }

        void AdvanceClip(float dt)
        {
            if (!clipPlaying) return;
            if (clipEnd <= clipStart) return;
            clipTime += dt * clipSpeed * ((clipLoop && clipYoyo) ? clipDir : 1f);
            if (clipStopAt >= 0f)
            {
                // 过渡段：播到指定时刻就定格（不走循环），等玩家操作
                if (clipTime >= clipStopAt)
                {
                    clipTime = clipStopAt;
                    clipPlaying = false;
                    clipStopAt = -1f;
                    ApplyClipView();
                    OnClipStopped();
                    return;
                }
            }
            else if (rhythmStepStopAt >= 0f)
            {
                // 节奏步进：播到该步的落脚时刻就定格，等下一次点击
                if (clipTime >= rhythmStepStopAt)
                {
                    clipTime = rhythmStepStopAt;
                    clipPlaying = false;
                    rhythmStepStopAt = -1f;
                    rhythmStepPlaying = false;
                    ApplyClipView();
                    OnRhythmStepDone();
                    return;
                }
            }
            else if (clipLoop)
            {
                float span = clipEnd - clipLoopStart;
                if (span > 0.01f)
                {
                    if (clipYoyo)
                    {
                        while (clipTime > clipEnd || clipTime < clipLoopStart)
                        {
                            if (clipTime > clipEnd) { clipTime = clipEnd - (clipTime - clipEnd); clipDir = -1f; }
                            else { clipTime = clipLoopStart + (clipLoopStart - clipTime); clipDir = 1f; }
                        }
                    }
                    else if (clipTime > clipEnd)
                        clipTime = clipLoopStart + Mathf.Repeat(clipTime - clipLoopStart, span);
                }
            }
            else
            {
                if (clipTime > clipEnd) clipTime = clipEnd;
            }
            ApplyClipView();
        }

        /// <summary>过渡段播完定格：安全绳 / 围杆带项「拿器具走到电杆旁套好」播完后，切到拖载荷做冲击的任务提示。</summary>
        void OnClipStopped()
        {
            if (stage != MocapStage.Impact || impactLoaded || impactPassed[impactTest]) return;
            if (impactTest == 1)
                SetTask("把试验载荷拖到高亮的安全绳挂点上，再按住「施加冲击」直到 100%", "拖拽载荷 + 按住冲击");
            else if (impactTest == 2)
                SetTask("把试验载荷拖到高亮的围杆带上，再按住「施加冲击」直到 100%", "拖拽载荷 + 按住冲击");
            else return;
            pageDirty = true;
        }

        float ClipProgress01()
        {
            if (clipEnd <= clipStart) return 0f;
            return Mathf.Clamp01((clipTime - clipStart) / (clipEnd - clipStart));
        }

        // ------------------------------------------------------------ 节奏玩法（登杆 / 下杆）

        void BeginRhythm(RhythmCue[] cues, int need)
        {
            rhythmCues = cues;
            rhythmNeed = need;
            rhythmDone = 0;
            rhythmActive = true;
            rhythmStepPlaying = false;
            rhythmStepStopAt = -1f;
        }

        void StopRhythm()
        {
            rhythmActive = false;
            rhythmCues = null;
            rhythmNeed = 0;
            rhythmStepPlaying = false;
            rhythmStepStopAt = -1f;
        }

        /// <summary>下一步该点的节拍序号（= 已完成步数；全部完成返回 -1）。</summary>
        int ActiveCueIndex()
        {
            if (!rhythmActive || rhythmCues == null || rhythmDone >= rhythmNeed) return -1;
            return rhythmDone;
        }

        /// <summary>当前应高亮 / 正在做的那只脚：步进播放中保持本步的脚，播完切到下一只。</summary>
        int ActiveCueSide()
        {
            if (!rhythmActive || rhythmCues == null) return -1;
            if (rhythmStepPlaying && rhythmDone > 0) return rhythmCues[rhythmDone - 1].side;
            if (rhythmDone >= rhythmNeed) return -1;
            return rhythmCues[rhythmDone].side;
        }

        void TryRhythmTap(int side)
        {
            if (!rhythmActive || transitioning || finished) return;
            if (rhythmStepPlaying)
            {
                Toast("等骨架把这只脚踩实，再点下一只脚扣", ToastKind.Info, 1.0f);
                return;
            }
            int idx = ActiveCueIndex();
            if (idx < 0) return;
            if (rhythmCues[idx].side != side)
            {
                string wrong = rhythmCues[idx].side == 0 ? "左脚" : "右脚";
                Toast("点错了：现在该抬" + wrong + "，点对应的脚扣", ToastKind.Bad, 1.8f);
                ScoreBad();
                return;
            }
            rhythmDone++;
            ScoreGood();
            PlaySfx(Snd.Step);
            Toast(side == 0 ? "左脚踩实 ✓" : "右脚踩实 ✓", ToastKind.Good, 0.9f);
            // 每次点击只播放这一步（这一只脚抬起→落稳）的动捕，播完定格等下一次点击
            RhythmCue cue = rhythmCues[idx];
            clipTime = cue.a;
            clipPlaying = true;
            rhythmStepPlaying = true;
            rhythmStepStopAt = cue.b;
            if (skel != null) skel.SetTime(clipTime);
        }

        /// <summary>一步「抬脚→落脚」播完：还有下一步就定格等点击，全部做完进入结算流程。</summary>
        void OnRhythmStepDone()
        {
            if (!rhythmActive) return;
            if (rhythmDone >= rhythmNeed)
            {
                rhythmActive = false;
                OnRhythmComplete();
            }
        }

        static bool SpaceHeld()
        {
            var kb = Keyboard.current;
            return kb != null && kb.spaceKey.isPressed;
        }

        void TickKeyboard()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (stage == MocapStage.Impact && !transitioning && impactLoaded && !impactPassed[impactTest])
            {
                if (kb.spaceKey.wasPressedThisFrame) OnHoldDown();
                if (kb.spaceKey.wasReleasedThisFrame) OnHoldUp();
            }
            if (rhythmActive)
            {
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) TryRhythmTap(0);
                if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) TryRhythmTap(1);
            }
        }

        // ------------------------------------------------------------ 结算 / 重置入口

        void FinishLevel()
        {
            if (finished) return;
            finished = true;
            stars = mistakes == 0 ? 3 : mistakes <= 3 ? 2 : 1;
            StopRhythm();
            transitioning = false;
            PlaySfx(Snd.Win);
            Confetti(true);
            Toast("清点归位完成，登杆作业全部完成 ✓", ToastKind.Good, 2.2f);
            int ep = stageEpoch;
            RunAfter(0.55f, ep, ShowResultCard);
        }

        void BackToSelectInternal()
        {
            SceneManager.LoadScene("LevelSelect");
        }

        // ------------------------------------------------------------ 调试辅助

        public string DebugState()
        {
            var sb = new StringBuilder();
            sb.Append("stage=").Append(stage).Append(" (").Append((int)stage).Append(")");
            sb.Append(" task=").Append(taskTextValue);
            sb.Append(" mistakes=").Append(mistakes).Append(" combo=").Append(combo);
            sb.Append(" finished=").Append(finished).Append(" transitioning=").Append(transitioning);
            sb.Append(" clip=").Append(clipTime.ToString("F2")).Append("[").Append(clipStart.ToString("F1")).Append("-").Append(clipEnd.ToString("F1")).Append("]");
            sb.Append(" playing=").Append(clipPlaying);
            sb.Append(" picked=").Append(string.Join(",", picked));
            sb.Append(" wearInspect=").Append(wearInspect).Append(" attached=").Append(wearAttached[0]).Append(wearAttached[1]).Append(wearAttached[2]);
            sb.Append(" wearChecked=").Append(wearChecked[0]).Append(wearChecked[1]).Append(wearChecked[2]);
            sb.Append(" impactTest=").Append(impactTest).Append(" loaded=").Append(impactLoaded).Append(" hold=").Append(impactHold.ToString("F2"));
            sb.Append(" passed=").Append(impactPassed[0]).Append(impactPassed[1]).Append(impactPassed[2]);
            sb.Append(" arrest=").Append(arrestHooked).Append(" rhythm=").Append(rhythmActive).Append(" ").Append(rhythmDone).Append("/").Append(rhythmNeed).Append(" cue=").Append(ActiveCueIndex()).Append(" step=").Append(rhythmStepPlaying);
            sb.Append(" protectStep=").Append(protectStep).Append(" finishKind=").Append(finishKind).Append(" packed=").Append(packed.Count);
            return sb.ToString();
        }

        public string DebugJump(string target)
        {
            finished = false;
            string t = (target ?? "").Trim().ToLowerInvariant();
            MocapStage s;
            switch (t)
            {
                case "pick": case "0": s = MocapStage.Pick; break;
                case "wear": case "1": s = MocapStage.Wear; break;
                case "impact": case "2": s = MocapStage.Impact; break;
                case "climb": case "3": s = MocapStage.Climb; break;
                case "protect": case "4": s = MocapStage.Protect; break;
                case "finish": case "5": s = MocapStage.Finish; break;
                default: return "unknown target: " + target;
            }
            StopAllCoroutines();
            transitioning = false;
            resultLayer.gameObject.SetActive(false);
            ClearConfetti();
            GoStage(s, false);
            pageDirty = true;
            RebuildStageUi();
            pageDirty = false;
            UpdateStageVisuals(0f);
            UpdateFollows();
            return DebugState();
        }

        public string DebugTargets()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                Vector2 p = TargetPos(t);
                if (sb.Length > 0) sb.Append(";");
                sb.Append(t.id).Append(":").Append(Mathf.RoundToInt(p.x)).Append(",").Append(Mathf.RoundToInt(p.y));
            }
            return sb.ToString();
        }

        public string DebugCards()
        {
            var sb = new StringBuilder();
            foreach (var kv in cardRts)
            {
                if (kv.Value == null) continue;
                Vector2 p = PageCenterOf(kv.Value);
                if (sb.Length > 0) sb.Append(";");
                sb.Append(kv.Key).Append(":").Append(Mathf.RoundToInt(p.x)).Append(",").Append(Mathf.RoundToInt(p.y));
            }
            return sb.ToString();
        }

        public string DebugClicks()
        {
            var sb = new StringBuilder();
            foreach (var kv in clickableRts)
            {
                if (kv.Value == null) continue;
                Vector2 p = PageCenterOf(kv.Value);
                if (sb.Length > 0) sb.Append(";");
                sb.Append(kv.Key).Append(":").Append(Mathf.RoundToInt(p.x)).Append(",").Append(Mathf.RoundToInt(p.y));
            }
            return sb.ToString();
        }

        public string DebugClickables()
        {
            return DebugClicks();
        }

        static Vector2 PageCenterOf(RectTransform rt)
        {
            Vector2 ap = rt.anchoredPosition;
            Vector2 size = rt.sizeDelta;
            Vector2 pivot = rt.pivot;
            return new Vector2(ap.x + (0.5f - pivot.x) * size.x, -ap.y + (pivot.y - 0.5f) * size.y);
        }
    }
}
