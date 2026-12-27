using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ClimbPole2
{
    public partial class ClimbPoleMocapLevel
    {
        // ------------------------------------------------------------ 界面与交互锚点状态

        sealed class DropTarget
        {
            public string id;
            public int ja = -1, jb = -1;
            public float w = 0.5f;
            public bool useBase;
            public Vector2 basePos;
            public Vector2 offset;
            public float radius = 128f;
            public RectTransform rt;
            public Image ring;
            public float phase;
        }

        int stageEpoch;
        readonly List<DropTarget> targets = new List<DropTarget>();
        readonly Dictionary<string, RectTransform> cardRts = new Dictionary<string, RectTransform>();
        readonly Dictionary<string, RectTransform> clickableRts = new Dictionary<string, RectTransform>();
        readonly List<RectTransform> inspectBadgeRts = new List<RectTransform>();

        static readonly Vector2 BeltOff = new Vector2(0f, 92f);
        static readonly Vector2 WaistOff = new Vector2(0f, -36f);
        static readonly Vector2 FeetOff = new Vector2(0f, 0f);
        static readonly Vector2 HandOff = new Vector2(0f, 50f);
        static readonly Vector2 ToolBoxPos = new Vector2(1100f, 826f);

        // 动态视觉引用（每次重建时清空）
        RectTransform padRootL, padRootR;
        Image padBgL, padBgR, padRingL, padRingR;
        Text padLabelL, padLabelR, padSubL, padSubR;
        Text rhythmCountText, rhythmNowText, rhythmNowSub;
        readonly List<Image> rhythmSegs = new List<Image>();
        RectTransform heightTagRt;
        Text heightTagLabel;
        RectTransform impactFillRt;
        Image impactFillImg;
        Text impactPctText;
        RectTransform impactHoldRt;
        Image impactHoldImg;
        Text impactHoldLabel;
        RectTransform ropeLineRt;
        Image ropeLineImg;
        int ropeEndA = 23, ropeEndB = 24;
        float ropeEndW = 0.5f;
        float ropeThickness = 7f;
        bool ropeLineActive;

        // ------------------------------------------------------------ 流程切换

        IEnumerator DelayedAction(float seconds, int epoch, Action act)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            if (epoch == stageEpoch && act != null) act();
        }

        void RunAfter(float seconds, int epoch, Action act)
        {
            StartCoroutine(DelayedAction(seconds, epoch, act));
        }

        void GoStage(MocapStage s, bool celebrate = true)
        {
            stage = s;
            stageEpoch++;
            transitioning = false;
            ResetStageVars();
            switch (s)
            {
                case MocapStage.Pick:
                    picked.Clear();
                    SetClip(PickA, PickB, true);
                    SetTask("正确选择登杆用具：把安全带、安全绳、脚扣拖到骨架前的装备区", "拖拽 · 识别用具");
                    break;
                case MocapStage.Wear:
                    for (int i = 0; i < 3; i++) { wearAttached[i] = false; wearChecked[i] = false; }
                    wearInspect = false;
                    SetClip(WearA, WearB, true);
                    SetTask("把安全带、安全绳、脚扣拖到骨架对应部位穿戴到位", "拖拽吸附");
                    break;
                case MocapStage.Impact:
                    for (int i = 0; i < 3; i++) impactPassed[i] = false;
                    EnterImpactTest(0, false);
                    break;
                case MocapStage.Climb:
                    arrestHooked = false;
                    StopRhythm();
                    SetClip(ClimbPrepA, ClimbPrepB, true);
                    SetTask("把防坠器拖到电杆顶部的高处挂点，挂好防坠器再上杆", "拖拽吸附");
                    break;
                case MocapStage.Protect:
                    protectStep = 0;
                    SetClip(ProtectA, ProtectB, true);
                    SetTask("高挂低用：先把保护绳挂到电杆高处的挂点", "拖拽吸附");
                    break;
                case MocapStage.Finish:
                    finishKind = 0;
                    packed.Clear();
                    StopRhythm();
                    SetClip(DownA, DownB, true, false); // 定格，点一次脚扣才播放一步下移
                    BeginRhythm(DownCues, DownCues.Length);
                    SetTask("下杆要平稳：点哪只脚扣，骨架就抬哪只脚下移（左右交替 4 次）", "点击脚扣 · A/D 键");
                    break;
            }
            pageDirty = true;
            if (celebrate)
            {
                Confetti(false);
                PlaySfx(Snd.Win);
            }
        }

        void ResetStageVars()
        {
            StopRhythm();
            dragId = null;
            DestroyGhost();
            impactLoaded = false;
            impactHeld = false;
            impactHold = 0f;
            for (int i = 0; i < 3; i++) { impactPassed[i] = false; }
            protectStep = 0;
            finishKind = 0;
            arrestHooked = false;
        }

        public void ResetLevel(bool announce)
        {
            StopAllCoroutines();
            ClearConfetti();
            if (resultLayer != null) { ClearNow(resultLayer); resultLayer.gameObject.SetActive(false); }
            if (toastRt != null) toastRt.gameObject.SetActive(false);
            toastTimer = 0f;
            dragId = null;
            DestroyGhost();
            levelTime = 0f;
            mistakes = 0;
            Array.Clear(stageMistakes, 0, stageMistakes.Length);
            combo = 0;
            comboBest = 0;
            comboTimer = 0f;
            finished = false;
            stars = 0;
            rhythmDone = 0;
            packed.Clear();
            transitioning = false;
            pageDirty = true;
            GoStage(MocapStage.Pick, false);
            if (announce) Toast("已重新开始，按动捕节奏再练一遍", ToastKind.Info, 1.8f);
        }

        void EnterImpactTest(int idx, bool rebuild)
        {
            impactTest = Mathf.Clamp(idx, 0, 2);
            impactLoaded = false;
            impactHeld = false;
            impactHold = 0f;
            transitioning = false;
            string[] tasks =
            {
                "脚扣穿在脚上并踩在电杆上：把试验载荷拖到高亮的脚扣受力点，再按住「施加冲击」直到 100%",
                "把试验载荷拖到高亮的安全绳挂点上，再按住「施加冲击」直到 100%",
                "把试验载荷拖到高亮的围杆带上，再按住「施加冲击」直到 100%"
            };
            if (impactTest == 1)
            {
                // 安全绳：先自动播「拿绳走到电杆旁、挂绳、转身把绳拉直」的过渡段，播到挂好绳站好的姿势（158.80）定格；
                // 拖载荷后从定格帧起循环冲击段 158.80↔159.6（后退拉绳）
                SetClip(ImpactA[1], ImpactB[1], true, true);
                clipStopAt = RopeWalkB;
                SetTask("看骨架演示：拿安全绳走到电杆旁，把安全绳挂到杆上…", "动捕演示 · 走过去挂绳");
            }
            else if (impactTest == 2)
            {
                // 围杆带：先自动播「转身拿围杆带、走回电杆旁、把围杆带套到杆上」的过渡段，播完定格；
                // 拖载荷后跳到冲击段（179.4→182.2）循环
                SetClip(BeltWalkA, ImpactB[2], true, true);
                clipLoopStart = ImpactA[2];
                clipStopAt = BeltWalkB;
                clipGroundFeet = true; // 走回来那段人离镜头远，把脚贴到地面线上
                ApplyClipView();
                SetTask("看骨架演示：拿围杆带走到电杆旁，把围杆带套到电杆上…", "动捕演示 · 走过去套杆");
            }
            else
            {
                SetClip(ImpactA[impactTest], ImpactB[impactTest], true);
                SetTask(tasks[impactTest], "拖拽载荷 + 按住冲击");
            }
            if (rebuild) pageDirty = true;
        }

        // ------------------------------------------------------------ 阶段界面重建

        void ApplyWorldForStage()
        {
            // 冲击试验三项都在电杆旁进行（脚扣踩杆、安全绳挂杆、围杆带套杆），全程显示电杆
            bool showPole = stage == MocapStage.Climb || stage == MocapStage.Protect || (stage == MocapStage.Finish && finishKind == 0)
                || stage == MocapStage.Impact;
            if (poleLayer != null) poleLayer.gameObject.SetActive(showPole);
            if (mocapBadge != null) mocapBadge.gameObject.SetActive(!finished);
        }

        static void ClearNow(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var go = t.GetChild(i).gameObject;
                go.SetActive(false);
                UnityEngine.Object.Destroy(go);
            }
        }

        void ResetVisualRefs()
        {
            padRootL = padRootR = null;
            padBgL = padBgR = padRingL = padRingR = null;
            padLabelL = padLabelR = padSubL = padSubR = null;
            rhythmCountText = rhythmNowText = rhythmNowSub = null;
            rhythmSegs.Clear();
            heightTagRt = null;
            heightTagLabel = null;
            impactFillRt = null;
            impactFillImg = null;
            impactPctText = null;
            impactHoldRt = null;
            impactHoldImg = null;
            impactHoldLabel = null;
            ropeLineRt = null;
            ropeLineImg = null;
            ropeLineActive = false;
            ropeEndA = 23; ropeEndB = 24; ropeEndW = 0.5f; ropeThickness = 7f;
            inspectBadgeRts.Clear();
        }

        void RebuildStageUi()
        {
            ClearNow(markerLayer);
            ClearNow(dockLayer);
            follows.Clear();
            targets.Clear();
            cardRts.Clear();
            clickableRts.Clear();
            ResetVisualRefs();
            ApplyWorldForStage();
            switch (stage)
            {
                case MocapStage.Pick: BuildPickUi(); break;
                case MocapStage.Wear: BuildWearUi(); break;
                case MocapStage.Impact: BuildImpactUi(); break;
                case MocapStage.Climb: BuildClimbUi(); break;
                case MocapStage.Protect: BuildProtectUi(); break;
                case MocapStage.Finish: BuildFinishUi(); break;
            }
            RefreshChrome();
            RefreshCombo();
            UpdateFollows();
            UpdateStageVisuals(0f);
        }

        // ------------------------------------------------------------ 操作台与卡片

        void BuildDockHeader(string title, string sub, string count)
        {
            Box(dockLayer, "操作台", DockX, DockY, DockW, DockH, Hex("#0A1829F2"), 22, Hex("#2C5478"), 2f);
            Box(dockLayer, "操作台顶条", DockX + 26f, DockY + 2f, DockW - 52f, 4f, Accent, 2).color = new Color(0.35f, 0.68f, 1f, 0.6f);
            Label(dockLayer, "操作台标题", title, DockX + 24f, DockY + 16f, 260f, 34f, 24, Ink, TextAnchor.MiddleLeft, true);
            if (!string.IsNullOrEmpty(sub))
                Label(dockLayer, "操作台副标题", sub, DockX + 24f, DockY + 48f, DockW - 118f, 24f, 14, Muted, TextAnchor.MiddleLeft);
            if (!string.IsNullOrEmpty(count))
                Label(dockLayer, "计数", count, DockX + DockW - 116f, DockY + 16f, 92f, 34f, 21, AccentLight, TextAnchor.MiddleRight, true);
        }

        void DrawItemIcon(Transform parent, ItemDef item, float x, float y, float size)
        {
            if (item.weight)
            {
                var body = Box(parent, "weight", x + size * 0.22f, y + size * 0.34f, size * 0.56f, size * 0.40f, Orange, 9, Warn, 2f);
                Label(body.transform, "N", "N", 0f, 0f, size * 0.56f, size * 0.40f, Mathf.RoundToInt(size * 0.22f), Hex("#2A1503"), TextAnchor.MiddleCenter, true);
                Box(parent, "handle", x + size * 0.36f, y + size * 0.22f, size * 0.28f, size * 0.16f, Hex("#1A2B3E"), 6, Warn, 2f);
                return;
            }
            Sprite sp = Art(item.art);
            if (sp != null)
            {
                var img = AtImage(parent, "图标", x, y, size, size, sp, Color.white);
                img.preserveAspect = true;
            }
            else
            {
                var ph = Box(parent, "占位", x + size * 0.12f, y + size * 0.12f, size * 0.76f, size * 0.76f, Hex("#1C3A55"), 14, Hex("#3C6E99"), 1.5f);
                Label(ph.transform, "字", item.name.Substring(0, 1), 0f, 0f, size * 0.76f, size * 0.76f, Mathf.RoundToInt(size * 0.32f), Ink, TextAnchor.MiddleCenter, true);
            }
        }

        RectTransform AddGearCard(string id, float x, float y, float w, float h, bool done, string subOverride = null, string actionOverride = null)
        {
            ItemDef item = Item(id);
            var root = Box(dockLayer, "卡片_" + id, x, y, w, h, done ? Hex("#0D1B29") : CardFill, 16,
                done ? Hex("#1D3B52") : CardStroke, 1.6f);
            root.raycastTarget = !done;
            cardRts[id] = root.rectTransform;

            var inset = Box(root.transform, "图标底", 12f, 13f, 96f, 96f, Hex("#081422"), 12, Hex("#1E3D5A"), 1.5f);
            DrawItemIcon(inset.transform, item, 8f, 8f, 80f);

            Label(root.transform, "名称", item.name, 120f, 13f, 188f, 34f, 21, done ? Muted : Ink, TextAnchor.MiddleLeft, true);
            Label(root.transform, "说明", string.IsNullOrEmpty(subOverride) ? item.sub : subOverride,
                120f, 49f, 190f, 26f, 15, Muted, TextAnchor.MiddleLeft);
            Label(root.transform, "动作", done ? "已到位 ✓" : (string.IsNullOrEmpty(actionOverride) ? "按住拖到骨架上" : actionOverride), 120f, 80f, 190f, 26f, 14,
                done ? Good : AccentLight, TextAnchor.MiddleLeft, true);

            if (done)
            {
                var ck = Box(root.transform, "勾", 316f, 12f, 24f, 24f, Hex("#1C7A4E"), 12, Good, 1.5f);
                MidImage(ck.transform, "对勾", 0f, 0f, 15f, 15f, spCheck, Color.white);
                var cg = root.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0.62f;
                cg.blocksRaycasts = false;
            }
            else
            {
                var dot = Box(root.transform, "拖点", 320f, 16f, 18f, 18f, Hex("#1C4C73"), 9, Accent, 2f);
                dot.name = "可拖拽";
                var drag = root.gameObject.AddComponent<MocapDrag>();
                drag.page = page;
                string cid = id;
                drag.onBegin = p => OnCardDragBegin(cid, p);
                drag.onDrag = p => OnCardDragMove(cid, p);
                drag.onEnd = p => OnCardDragEnd(cid, p);
            }
            return root.rectTransform;
        }

        // ------------------------------------------------------------ 拖拽与落点

        void DestroyGhost()
        {
            if (dragGhost != null) { UnityEngine.Object.Destroy(dragGhost.gameObject); dragGhost = null; }
        }

        void OnCardDragBegin(string id, Vector2 p)
        {
            if (transitioning || finished) return;
            dragId = id;
            dragPos = p;
            CreateGhost(id, p);
            PlaySfx(Snd.Click);
        }

        void CreateGhost(string id, Vector2 p)
        {
            DestroyGhost();
            ItemDef item = Item(id);
            dragGhost = Centered(fxLayer, "拖拽物_" + id, p.x, p.y, 160f, 160f);
            var glow = MidImage(dragGhost, "光", 0f, 0f, 160f, 160f, spCircle, new Color(0.25f, 0.62f, 1f, 0.20f));
            glow.raycastTarget = false;
            if (item.weight)
            {
                var boxRt = Mid(dragGhost, "载荷底", 0f, 0f, 156f, 88f);
                var bi = boxRt.gameObject.AddComponent<Image>();
                bi.sprite = GetSlice(18, Hex("#F2994A"), Hex("#FFE7C2"), 3f);
                bi.type = Image.Type.Sliced;
                bi.raycastTarget = false;
                MidLabel(boxRt, "名", "试验载荷", 0f, 12f, 144f, 34f, 23, Color.white, true);
                MidLabel(boxRt, "副", "拖到高亮受力部位", 0f, -18f, 144f, 22f, 14, Hex("#3B1D06"), false);
            }
            else
            {
                MidImage(dragGhost, "图标", 0f, 0f, 132f, 132f, Art(item.art), Color.white);
                MidLabel(dragGhost, "名", item.name, 0f, -76f, 150f, 30f, 19, Ink, true);
            }
            dragGhost.SetAsLastSibling();
        }

        void OnCardDragMove(string id, Vector2 p)
        {
            if (id != dragId) return;
            dragPos = p;
            if (dragGhost != null)
            {
                dragGhost.anchoredPosition = new Vector2(p.x, -p.y);
                DropTarget near = FindTargetAt(p, 0.92f);
                float s = near != null ? 1.12f : 1f;
                dragGhost.localScale = new Vector3(s, s, 1f);
            }
        }

        void OnCardDragEnd(string id, Vector2 p)
        {
            if (id != dragId) return;
            dragId = null;
            DestroyGhost();
            HandleDrop(id, p);
        }

        DropTarget AddTarget(DropTarget t)
        {
            t.phase = targets.Count * 1.3f + 0.4f;
            targets.Add(t);
            return t;
        }

        DropTarget JointTarget(string id, int ja, int jb, float w, Vector2 offset, float radius = 128f)
        {
            return AddTarget(new DropTarget { id = id, ja = ja, jb = jb, w = w, offset = offset, radius = radius });
        }

        DropTarget BaseTarget(string id, Vector2 pagePos, float radius = 150f)
        {
            return AddTarget(new DropTarget { id = id, useBase = true, basePos = pagePos, radius = radius });
        }

        Vector2 TargetPos(DropTarget t)
        {
            Vector2 p = t.useBase ? t.basePos : JointPage(t.ja, t.jb, t.w);
            return p + t.offset;
        }

        DropTarget FindTargetAt(Vector2 p, float radiusScale = 1f)
        {
            DropTarget best = null;
            float bd = float.MaxValue;
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                float d = Vector2.Distance(TargetPos(t), p);
                if (d <= t.radius * radiusScale && d < bd) { bd = d; best = t; }
            }
            return best;
        }

        void AddTargetMarker(DropTarget t, string label, float ringSize = 128f, float labelDx = 0f, float labelDy = 0f,
            Sprite icon = null, float iconW = 0f, float iconH = 0f)
        {
            var root = Centered(markerLayer, "落点_" + t.id, 0f, 0f, ringSize, ringSize);
            if (t.useBase) AddFollowBase(root, t.basePos, t.offset + t.offset * 0f);
            else AddFollow(root, t.ja, t.jb, t.w, t.offset);
            if (t.useBase)
            {
                // 上面 AddFollowBase 已含 offset，但 basePos 不应再叠加一次 offset
                var f = follows[follows.Count - 1];
                f.basePos = t.basePos;
                f.offset = t.offset;
            }
            var ringGo = root.gameObject.AddComponent<Image>();
            ringGo.sprite = spRing;
            ringGo.color = new Color(0.37f, 0.84f, 1f, 0.88f);
            ringGo.raycastTarget = false;
            ringGo.preserveAspect = false;
            t.rt = root;
            t.ring = ringGo;

            var dot = MidImage(root, "圆心", 0f, 0f, 12f, 12f, spCircle, new Color(0.75f, 0.93f, 1f, 0.9f));
            dot.raycastTarget = false;
            if (icon != null)
                MidImage(root, "图标", 0f, 0f, iconW, iconH, icon, Color.white);

            if (!string.IsNullOrEmpty(label))
            {
                float lw = Mathf.Max(96f, label.Length * 18f + 34f);
                var lab = Mid(root, "标签", labelDx, labelDy, lw, 34f);
                var bg = lab.gameObject.AddComponent<Image>();
                bg.sprite = GetSlice(17, Hex("#081B2EEB"), Hex("#4B9CD8"), 1.6f);
                bg.type = Image.Type.Sliced;
                bg.raycastTarget = false;
                var txt = MidLabel(lab, "字", label, 0f, 0f, lw - 8f, 34f, 17, Ink, true);
                txt.raycastTarget = false;
            }
        }

        // ------------------------------------------------------------ 阶段 1：用具选配

        void BuildPickUi()
        {
            BuildDockHeader("选择登杆用具", "从器材架选出登杆要用的 3 件", picked.Count + " / 3");
            string[] order = { "belt", "rope", "clasp", "fence", "sign" };
            float startY = DockY + 86f;
            for (int i = 0; i < order.Length; i++)
                AddGearCard(order[i], DockX + 21f, startY + i * 132f, 350f, 122f, picked.Contains(order[i]), null, "按住拖到装备区");

            var t = BaseTarget("kit", new Vector2(TargetCx, TargetCy + 20f), 210f);
            AddTargetMarker(t, "拖到这里 · 装备区", 184f, 0f, -118f);
        }

        void HandlePickDrop(string id, Vector2 p)
        {
            DropTarget hit = FindTargetAt(p);
            if (id == "belt" || id == "rope" || id == "clasp")
            {
                if (hit == null)
                {
                    Toast("把用具拖到骨架前的装备区", ToastKind.Warn, 1.5f);
                    return;
                }
                if (picked.Add(id))
                {
                    PlayClip(); // 用具拖到人物身上，骨架才开始动
                    ScoreGood();
                    Toast(Item(id).name + " 已选用 ✓", ToastKind.Good, 1.1f);
                    pageDirty = true;
                    if (picked.Count >= 3 && !transitioning)
                    {
                        transitioning = true;
                        Toast("登杆用具选配完成 ✓ 安全带含围杆带、安全绳，下一步穿戴", ToastKind.Good, 2.1f);
                        Confetti(false);
                        int ep = stageEpoch;
                        RunAfter(1.15f, ep, () => GoStage(MocapStage.Wear, true));
                    }
                }
                else Toast("这件用具已经选过了", ToastKind.Info, 1.1f);
                return;
            }
            if (id == "fence" || id == "sign")
            {
                if (hit != null)
                {
                    ScoreBad();
                    string msg = id == "fence" ? "伸缩围栏用于现场围护，不是登杆用具" : "警示牌用于现场警示，不是登杆用具";
                    Toast(msg, ToastKind.Bad, 2.0f);
                }
                else Toast("把用具拖到骨架前的装备区", ToastKind.Warn, 1.4f);
            }
        }

        // ------------------------------------------------------------ 阶段 2：穿戴检查

        const int WearBelt = 0, WearRope = 1, WearClasp = 2;

        string WearTargetName(int i)
        {
            return i == WearBelt ? "肩胸部" : i == WearRope ? "腰部挂点" : "双脚";
        }

        int WearCountDone()
        {
            return (wearAttached[0] ? 1 : 0) + (wearAttached[1] ? 1 : 0) + (wearAttached[2] ? 1 : 0);
        }

        int WearCountChecked()
        {
            return (wearChecked[0] ? 1 : 0) + (wearChecked[1] ? 1 : 0) + (wearChecked[2] ? 1 : 0);
        }

        void BuildWearUi()
        {
            int shown = wearInspect ? WearCountChecked() : WearCountDone();
            BuildDockHeader("穿戴安全带与脚扣", wearInspect ? "点击骨架上的检查点逐项检查" : "把用具拖到骨架对应部位穿戴到位", shown + " / 3");
            string[] order = { "belt", "rope", "clasp" };
            string[] subs = { "拖到肩胸部", "拖到腰部挂点", "拖到双脚" };
            float startY = DockY + 86f;
            for (int i = 0; i < 3; i++)
                AddGearCard(order[i], DockX + 21f, startY + i * 132f, 350f, 122f, wearAttached[i], wearInspect ? Item(order[i]).sub : subs[i]);

            // 目标
            if (!wearInspect)
            {
                if (!wearAttached[WearBelt])
                {
                    var t = JointTarget("belt", 11, 12, 0.5f, BeltOff, 132f);
                    AddTargetMarker(t, "肩胸部", 128f, 0f, -86f);
                }
                if (!wearAttached[WearRope])
                {
                    var t = JointTarget("rope", 23, 24, 0.5f, WaistOff, 126f);
                    AddTargetMarker(t, "腰部挂点", 122f, 0f, -84f);
                }
                if (!wearAttached[WearClasp])
                {
                    var t = JointTarget("clasp", 27, 28, 0.5f, FeetOff, 136f);
                    AddTargetMarker(t, "双脚", 128f, 0f, -86f);
                }
            }

            // 已穿戴到骨架上的真实用具图
            if (wearAttached[WearBelt])
                AddGearVisual(11, 12, 0.5f, BeltOff, "safety_belt", 170f, 158f, true);
            if (wearAttached[WearRope])
                AddGearVisual(23, 24, 0.5f, WaistOff, "safety_rope", 92f, 116f, true);
            if (wearAttached[WearClasp])
                AddGearVisual(27, 28, 0.5f, FeetOff, "foot_clasp", 126f, 118f, true);

            // 检查点
            if (wearInspect)
            {
                Vector2[] offsets =
                {
                    BeltOff + new Vector2(102f, -8f),
                    WaistOff + new Vector2(96f, -8f),
                    FeetOff + new Vector2(102f, -10f)
                };
                int[,] pairs = { { 11, 12 }, { 23, 24 }, { 27, 28 } };
                string[] names = { "D形环", "腰带卡扣", "脚扣防滑齿" };
                for (int i = 0; i < 3; i++)
                {
                    bool ok = wearChecked[i];
                    var badge = Centered(markerLayer, "检查点" + i, 0f, 0f, 98f, 98f);
                    AddFollow(badge, pairs[i, 0], pairs[i, 1], 0.5f, offsets[i]);
                    var bg = badge.gameObject.AddComponent<Image>();
                    if (ok)
                    {
                        bg.sprite = GetSlice(49, Hex("#145234"), Hex("#4FD592"), 2.6f);
                        bg.raycastTarget = false;
                        MidImage(badge, "对勾", 0f, 8f, 40f, 40f, spCheck, Hex("#C9FFE2"));
                        MidLabel(badge, "已检", "已检", 0f, -27f, 80f, 24f, 15, Hex("#BDF3D3"), true);
                    }
                    else
                    {
                        bg.sprite = GetSlice(49, Hex("#1763A6"), Hex("#8FD4FF"), 2.8f);
                        bg.raycastTarget = true;
                        MidImage(badge, "放大镜", 0f, 10f, 38f, 38f, ResourceSprite("K3201/ui_magnifier"), Color.white);
                        MidLabel(badge, "检查", "检查", 0f, -24f, 76f, 24f, 16, Color.white, true);
                        int idx = i;
                        var tap = badge.gameObject.AddComponent<MocapTap>();
                        tap.onClick = () => OnInspectTap(idx);
                        clickableRts["inspect" + i] = badge;
                        inspectBadgeRts.Add(badge);
                    }
                    // 部位小标签（带底，放在检查点下方避免被骨架线遮挡）
                    var tagRoot = Mid(badge, "部位底", 0f, -66f, 122f, 26f);
                    var tagBg = tagRoot.gameObject.AddComponent<Image>();
                    tagBg.sprite = GetSlice(13, Hex("#081B2EE6"), Hex("#2E6594"), 1.4f);
                    tagBg.type = Image.Type.Sliced;
                    tagBg.raycastTarget = false;
                    MidLabel(tagRoot, "部位", names[i], 0f, 0f, 114f, 26f, 14, AccentLight, true);
                }
            }
        }

        void HandleWearDrop(string id, Vector2 p)
        {
            int idx = id == "belt" ? WearBelt : id == "rope" ? WearRope : id == "clasp" ? WearClasp : -1;
            if (idx < 0 || wearInspect) return;
            if (wearAttached[idx]) return;
            DropTarget hit = FindTargetAt(p);
            if (hit == null)
            {
                Toast("拖到骨架上高亮的对应部位（" + WearTargetName(idx) + "）", ToastKind.Warn, 1.6f);
                return;
            }
            if (hit.id != id)
            {
                ScoreBad();
                string msg = id == "belt" ? "安全带要穿戴在肩胸部并系紧" : id == "rope" ? "安全绳要挂到腰部挂点" : "脚扣要穿戴在双脚上";
                Toast(msg, ToastKind.Bad, 2.0f);
                return;
            }
            wearAttached[idx] = true;
            PlayClip(); // 用具拖到对应部位，骨架才开始动
            ScoreGood();
            Toast(Item(id).name + " 已穿戴到位 ✓", ToastKind.Good, 1.2f);
            if (wearAttached[0] && wearAttached[1] && wearAttached[2])
            {
                wearInspect = true;
                Toast("穿戴到位，逐项检查：点击骨架上的 3 处检查点", ToastKind.Info, 2.0f);
                SetTask("逐项检查：点击骨架上的 3 处检查点（D形环、腰带卡扣、脚扣防滑齿）", "点击检查点");
            }
            pageDirty = true;
        }

        void OnInspectTap(int i)
        {
            if (transitioning || !wearInspect || wearChecked[i]) return;
            wearChecked[i] = true;
            ScoreGood();
            PlaySfx(Snd.Click);
            string msg = i == 0 ? "D形环检查合格：无变形、无裂纹 ✓" : i == 1 ? "腰带卡扣检查合格：锁扣牢固 ✓" : "脚扣防滑齿检查合格：无严重磨损 ✓";
            Toast(msg, ToastKind.Good, 1.5f);
            pageDirty = true;
            if (wearChecked[0] && wearChecked[1] && wearChecked[2] && !transitioning)
            {
                transitioning = true;
                Toast("穿戴检查合格 ✓ 进入冲击试验", ToastKind.Good, 2.0f);
                Confetti(false);
                int ep = stageEpoch;
                RunAfter(1.3f, ep, () => GoStage(MocapStage.Impact, true));
            }
        }

        // ------------------------------------------------------------ 阶段 3：冲击试验

        static readonly string[] ImpactTestNames = { "脚扣", "安全绳", "围杆带" };
        static readonly string[] ImpactPassMsgs =
        {
            "脚扣冲击试验合格：无变形、防滑齿无裂纹 ✓",
            "安全绳冲击试验合格：绳体、卡扣无断裂 ✓",
            "围杆带冲击试验合格：织带、卡扣完好 ✓"
        };
        static readonly string[] ImpactSiteLabels = { "脚扣", "安全绳挂点", "围杆带" };

        DropTarget ImpactTarget()
        {
            if (impactTest == 0) return new DropTarget { id = "load", ja = 27, jb = 28, w = 0.5f, offset = FeetOff, radius = 150f };
            if (impactTest == 1) return new DropTarget { id = "load", ja = 11, jb = 12, w = 0.5f, offset = HandOff, radius = 138f };
            return new DropTarget { id = "load", ja = 23, jb = 24, w = 0.5f, offset = WaistOff, radius = 132f };
        }

        void BuildImpactUi()
        {
            int passedCount = (impactPassed[0] ? 1 : 0) + (impactPassed[1] ? 1 : 0) + (impactPassed[2] ? 1 : 0);
            BuildDockHeader(ImpactTestNames[impactTest] + "冲击试验", "合格才可登杆作业", passedCount + " / 3");

            // 三项试验状态胶囊
            for (int i = 0; i < 3; i++)
            {
                bool passed = impactPassed[i];
                bool cur = i == impactTest && !passed;
                var pill = WhiteBox(dockLayer, "试验胶囊" + i, DockX + 21f + i * 118f, DockY + 78f, 108f, 38f, 19);
                pill.color = passed ? Hex("#145234") : cur ? Hex("#1B5A8F") : Hex("#10253A");
                var outline = Box(dockLayer, "试验胶囊边" + i, DockX + 21f + i * 118f, DockY + 78f, 108f, 38f, new Color(0, 0, 0, 0), 19,
                    passed ? Good : cur ? AccentLight : Hex("#274760"), 1.5f);
                Label(outline.transform, "字", (passed ? "✓ " : "") + ImpactTestNames[i], 0f, 0f, 108f, 38f, 16,
                    passed ? Hex("#C6F6DC") : cur ? Ink : Muted, TextAnchor.MiddleCenter, true);
            }

            // 脚扣冲击试验：脚扣穿在双脚上（人踩在电杆上）
            if (impactTest == 0)
                AddGearVisual(27, 28, 0.5f, FeetOff, "foot_clasp", 126f, 118f, false);

            float contentY = DockY + 128f;
            bool passedNow = impactPassed[impactTest];
            bool impactWalking = impactTest >= 1 && clipStopAt >= 0f; // 安全绳 / 围杆带项正播「走到电杆旁套好」过渡段
            if (!passedNow && !impactLoaded)
            {
                AddGearCard("load", DockX + 21f, contentY, 350f, 122f, false, "拖到高亮受力部位");
                string tipText = impactTest == 0
                    ? "① 脚扣穿在脚上、踩在电杆上\n② 把试验载荷拖到高亮的脚扣受力点\n③ 按住下方「施加冲击」，直到冲击力达到 100%"
                    : impactTest == 1
                        ? "① 骨架拿安全绳走到电杆旁、挂好绳后转身拉直\n② 把试验载荷拖到高亮的挂点\n③ 按住下方「施加冲击」，直到冲击力达到 100%"
                        : "① 骨架走到电杆旁、把围杆带套到杆上\n② 把试验载荷拖到高亮的围杆带\n③ 按住下方「施加冲击」，直到冲击力达到 100%";
                float tipH = 156f;
                var tip = Box(dockLayer, "试验说明", DockX + 21f, contentY + 142f, 350f, tipH, Hex("#0E2237"), 16, Hex("#254866"), 1.5f);
                Label(tip.transform, "标题", "冲击试验方法", 18f, 12f, 300f, 28f, 17, AccentLight, TextAnchor.MiddleLeft, true);
                Label(tip.transform, "内容", tipText, 18f, 42f, 316f, tipH - 54f, 16, Muted, TextAnchor.UpperLeft);
            }
            else if (!passedNow && impactLoaded)
            {
                // 挂在骨架上的载荷标记
                var t = ImpactTarget();
                var badge = Centered(markerLayer, "载荷已挂", 0f, 0f, 160f, 70f);
                AddFollow(badge, t.ja, t.jb, t.w, t.offset + new Vector2(0f, 62f));
                var bg = badge.gameObject.AddComponent<Image>();
                bg.sprite = GetSlice(16, Hex("#F2994A"), Hex("#FFE7C2"), 2.6f);
                bg.type = Image.Type.Sliced;
                bg.raycastTarget = false;
                MidLabel(badge, "字", "试验载荷已挂设", 0f, 0f, 150f, 66f, 21, Hex("#2A1503"), true);

                // 力值仪表
                var gauge = Box(dockLayer, "力值仪表", DockX + 21f, contentY, 350f, 158f, Hex("#0E2237"), 16, Hex("#254866"), 1.5f);
                Label(gauge.transform, "力值名", "冲击力", 20f, 14f, 160f, 30f, 19, Muted, TextAnchor.MiddleLeft, true);
                impactPctText = Label(gauge.transform, "百分比", "0%", 170f, 10f, 160f, 36f, 26, AccentLight, TextAnchor.MiddleRight, true);
                var track = WhiteBox(gauge.transform, "轨道", 20f, 62f, 310f, 26f, 13);
                track.color = Hex("#061322");
                impactFillImg = WhiteBox(gauge.transform, "填充", 20f, 62f, 0f, 26f, 13);
                impactFillImg.color = Accent;
                impactFillRt = impactFillImg.rectTransform;
                Label(gauge.transform, "零点", "0%", 20f, 98f, 80f, 24f, 14, Dim, TextAnchor.MiddleLeft);
                Label(gauge.transform, "百点", "100%", 250f, 98f, 80f, 24f, 14, Dim, TextAnchor.MiddleRight);
                Label(gauge.transform, "说明", "按住不放，力值到 100% 自动判定", 20f, 122f, 310f, 24f, 14, Muted, TextAnchor.MiddleLeft);

                // 按住按钮
                var holdRoot = Box(dockLayer, "施加冲击按钮", DockX + 21f, contentY + 180f, 350f, 90f, Hex("#D9772A"), 20, Hex("#FFD08C"), 2.6f);
                holdRoot.raycastTarget = true;
                impactHoldImg = holdRoot;
                impactHoldRt = holdRoot.rectTransform;
                clickableRts["hold"] = holdRoot.rectTransform;
                var holdComp = holdRoot.gameObject.AddComponent<MocapHold>();
                holdComp.onDown = OnHoldDown;
                holdComp.onUp = OnHoldUp;
                impactHoldLabel = Label(holdRoot.transform, "字", "按住施加冲击", 0f, 8f, 350f, 46f, 27, Color.white, TextAnchor.MiddleCenter, true);
                Label(holdRoot.transform, "副", "按住不放 · 或空格键", 0f, 54f, 350f, 26f, 15, Hex("#FFE6C8"), TextAnchor.MiddleCenter);

                Label(dockLayer, "试验提示", "松手后力值会回落，请按住直到 100%", DockX + 21f, contentY + 282f, 350f, 26f, 14, Dim, TextAnchor.MiddleCenter);
            }
            else
            {
                // 合格等待切换
                var done = Box(dockLayer, "合格卡", DockX + 21f, contentY, 350f, 160f, Hex("#0E2A22"), 16, Good, 2f);
                var ck = Box(done.transform, "勾", 155f, 20f, 40f, 40f, Hex("#1C7A4E"), 20, Good, 1.5f);
                MidImage(ck.transform, "对勾", 0f, 0f, 24f, 24f, spCheck, Color.white);
                Label(done.transform, "标题", ImpactTestNames[impactTest] + "冲击试验合格", 0f, 68f, 350f, 34f, 23, Hex("#C9FFE2"), TextAnchor.MiddleCenter, true);
                Label(done.transform, "副", impactTest < 2 ? "准备下一项试验…" : "三项试验全部合格，准备登杆…", 0f, 104f, 350f, 28f, 17, Muted, TextAnchor.MiddleCenter);
            }

            // 目标（未挂载荷时；安全绳 / 围杆带项等走到电杆旁套好定格后才出现落点）
            if (!passedNow && !impactLoaded && !impactWalking)
            {
                var t = AddTarget(ImpactTarget());
                float ring = impactTest == 0 ? 142f : 128f;
                AddTargetMarker(t, ImpactSiteLabels[impactTest], ring, 0f, -(ring * 0.5f + 20f));
            }

            // 载荷已挂时也显示目标受力点小环
            if (!passedNow && impactLoaded)
            {
                var t = ImpactTarget();
                var ringRoot = Centered(markerLayer, "受力点", 0f, 0f, 120f, 120f);
                AddFollow(ringRoot, t.ja, t.jb, t.w, t.offset);
                var rim = ringRoot.gameObject.AddComponent<Image>();
                rim.sprite = spRing;
                rim.color = new Color(1f, 0.72f, 0.32f, 0.55f + 0.25f * Mathf.Sin(Time.unscaledTime * 8f));
                rim.raycastTarget = false;
            }
        }

        void HandleImpactDrop(string id, Vector2 p)
        {
            if (id != "load") return;
            if (impactPassed[impactTest] || impactLoaded) return;
            if (impactTest >= 1 && clipStopAt >= 0f)
            {
                Toast(impactTest == 1
                    ? "先看骨架拿安全绳走到电杆旁把绳挂好，再把试验载荷拖到挂点"
                    : "先看骨架拿围杆带走到电杆旁把围杆带套好，再把试验载荷拖到围杆带上", ToastKind.Info, 1.6f);
                return;
            }
            DropTarget hit = FindTargetAt(p);
            if (hit == null)
            {
                Toast("把试验载荷拖到骨架高亮的受力部位", ToastKind.Warn, 1.5f);
                return;
            }
            impactLoaded = true;
            if (impactTest == 1)
            {
                // 安全绳：过渡段定格在 158.80，载荷挂上后从这里起循环冲击段 158.80↔159.6（后退拉绳 = 施加冲击）
                clipEnd = RopePullB;
                clipLoopStart = RopeWalkB;
                clipYoyo = true;
            }
            else if (impactTest == 2)
            {
                // 围杆带：过渡段定格在 168.5，冲击段从 179.4 开始（同一取景，不重算画面）
                clipTime = ImpactA[2];
                clipLoopStart = ImpactA[2];
                clipGroundFeet = false;
                ApplyClipView();
            }
            PlayClip(); // 试验载荷挂到受力部位，骨架才开始动
            impactHeld = false;
            impactHold = 0f;
            ScoreGood();
            Toast("试验载荷已挂好，按住「施加冲击」直到 100%", ToastKind.Info, 1.8f);
            SetTask("按住「施加冲击」按钮不放，直到冲击力达到 100%", "按住不放 · 空格键");
            pageDirty = true;
        }

        public void OnHoldDown()
        {
            if (finished || transitioning) return;
            if (stage != MocapStage.Impact || impactPassed[impactTest]) return;
            if (!impactLoaded)
            {
                Toast(impactTest >= 1 && clipStopAt >= 0f
                    ? (impactTest == 1
                        ? "先看骨架拿安全绳走到电杆旁把绳挂好，再把试验载荷拖到挂点"
                        : "先看骨架拿围杆带走到电杆旁把围杆带套好，再把试验载荷拖到围杆带上")
                    : "先把试验载荷拖到高亮受力部位", ToastKind.Warn, 1.5f);
                return;
            }
            impactHeld = true;
        }

        public void OnHoldUp()
        {
            if (stage != MocapStage.Impact) { impactHeld = false; return; }
            bool was = impactHeld;
            impactHeld = false;
            if (was && impactLoaded && !impactPassed[impactTest] && !transitioning && impactHold > 0.15f && impactHold < 0.96f)
                Toast("松手了：要按住不放，直到冲击力达到 100%", ToastKind.Warn, 1.6f);
        }

        void TickImpact(float dt)
        {
            if (!impactLoaded || impactPassed[impactTest] || transitioning) return;
            bool down = impactHeld || SpaceHeld();
            if (down)
            {
                impactHold += dt / 1.15f;
                if (impactHold >= 1f)
                {
                    impactHold = 1f;
                    CompleteImpactTest();
                }
            }
            else
            {
                impactHold = Mathf.MoveTowards(impactHold, 0f, dt * 2.4f);
            }
        }

        void CompleteImpactTest()
        {
            if (transitioning) return;
            impactPassed[impactTest] = true;
            impactLoaded = false;
            impactHeld = false;
            impactHold = 0f;
            transitioning = true;
            ScoreGood();
            PlaySfx(Snd.Step);
            Toast(ImpactPassMsgs[impactTest], ToastKind.Good, 2.3f);
            SetTask("试验合格 ✓ 准备下一项…", "冲击试验合格才可登杆");
            pageDirty = true;
            if (impactTest >= 2)
            {
                Confetti(false);
                int ep = stageEpoch;
                RunAfter(1.45f, ep, () => GoStage(MocapStage.Climb, true));
            }
            else
            {
                int next = impactTest + 1;
                int ep = stageEpoch;
                RunAfter(1.35f, ep, () =>
                {
                    if (stage == MocapStage.Impact && impactTest == next - 1)
                        EnterImpactTest(next, true);
                });
            }
        }

        // ------------------------------------------------------------ 阶段 4：登杆作业

        void BuildClimbUi()
        {
            if (!arrestHooked)
            {
                BuildDockHeader("登杆准备", "先挂好防坠器，再系好围杆带上杆", "0 / 1");
                AddGearCard("arrester", DockX + 21f, DockY + 92f, 350f, 122f, false, "拖到杆顶高处挂点");
                var tip = Box(dockLayer, "登杆提示", DockX + 21f, DockY + 236f, 350f, 150f, Hex("#0E2237"), 16, Hex("#254866"), 1.5f);
                Label(tip.transform, "标题", "登杆作业顺序", 18f, 12f, 300f, 28f, 17, AccentLight, TextAnchor.MiddleLeft, true);
                Label(tip.transform, "内容", "① 防坠器挂在电杆顶部高点\n② 系好围杆带环抱电杆\n③ 左右脚交替踩脚扣，手脚协调上杆",
                    18f, 44f, 316f, 94f, 16, Muted, TextAnchor.UpperLeft);

                var t = BaseTarget("anchor", new Vector2(AnchorX, AnchorTopY), 156f);
                AddTargetMarker(t, "杆顶挂点", 148f, 104f, 0f);
                return;
            }

            SetTask("点脚扣让骨架抬脚上杆：点哪只脚扣，骨架就抬哪只脚（左右交替 6 次）", "点击脚扣 · A/D 键");
            BuildRhythmDock("登杆作业", "点一只脚扣，骨架就抬一次脚", ClimbCues.Length, ClimbCues.Length);
            BuildFootPads();
            AddAnchorGear("fall_arrester", "防坠器", 124f, 72f);
            CreateRopeLine(new Vector2(AnchorX, AnchorTopY), 23, 24, 0.5f, 6f, Hex("#FFD166"));
        }

        void HandleClimbDrop(string id, Vector2 p)
        {
            if (id != "arrester" || arrestHooked) return;
            DropTarget hit = FindTargetAt(p);
            if (hit == null)
            {
                Toast("把防坠器拖到电杆顶部高处的挂点", ToastKind.Warn, 1.6f);
                return;
            }
            arrestHooked = true;
            ScoreGood();
            Toast("防坠器挂设到位 ✓ 点脚扣让骨架抬脚，左右交替上杆", ToastKind.Good, 2.2f);
            Confetti(false);
            SetClip(ClimbRhythmA, ClimbRhythmB, true, false); // 定格，点一次脚扣才播放一步抬脚
            BeginRhythm(ClimbCues, ClimbCues.Length);
            SetTask("点脚扣让骨架抬脚上杆：点哪只脚扣，骨架就抬哪只脚（左右交替 6 次）", "点击脚扣 · A/D 键");
            pageDirty = true;
        }

        // ------------------------------------------------------------ 阶段 5：杆上保护

        void BuildProtectUi()
        {
            BuildDockHeader("杆上保护", "高挂低用：先挂保护绳，再拆旧安全绳", Mathf.Min(protectStep, 3) + " / 3");

            if (protectStep < 2)
            {
                string sub = protectStep == 0 ? "先挂到杆上高处挂点" : "挂钩挂到腰部 D 形环";
                AddGearCard("protectRope", DockX + 21f, DockY + 92f, 350f, 122f, false, sub);
            }

            // 杆上挂好后的保护绳图标
            if (protectStep >= 1)
            {
                var anchorGear = Centered(markerLayer, "保护绳挂点", 0f, 0f, 140f, 120f);
                AddFollowBase(anchorGear, new Vector2(AnchorX, AnchorTopY), new Vector2(0f, 34f));
                MidImage(anchorGear, "保护绳", 0f, 0f, 100f, 108f, Art("safety_rope"), Color.white);
                var glow = MidImage(anchorGear, "光环", 0f, 0f, 132f, 132f, spRing, new Color(0.26f, 0.86f, 0.62f, 0.55f));
                glow.transform.SetAsFirstSibling();
            }

            if (protectStep == 0)
            {
                var t = BaseTarget("anchor", new Vector2(AnchorX, AnchorTopY), 156f);
                AddTargetMarker(t, "杆上高点挂点", 148f, 104f, 0f);
            }
            else if (protectStep == 1)
            {
                var t = JointTarget("waist", 23, 24, 0.5f, WaistOff, 132f);
                AddTargetMarker(t, "腰部 D 形环", 126f, 0f, -84f);
                // 保护绳从杆上高挂点垂到挂钩位置
                CreateRopeLine(new Vector2(AnchorX, AnchorTopY), 15, 16, 0.5f, 5f, Hex("#FFD166"));
            }
            else if (protectStep == 2)
            {
                // 保护绳已高挂低用：连线从杆上挂点到腰部
                CreateRopeLine(new Vector2(AnchorX, AnchorTopY), 23, 24, 0.5f, 7f, Hex("#FFD166"));
                AddGearVisual(23, 24, 0.5f, WaistOff, "safety_rope", 86f, 108f, true);

                // 旧安全绳：点击拆除
                var old = Centered(markerLayer, "旧安全绳", 0f, 0f, 160f, 160f);
                AddFollow(old, 11, 12, 0.5f, new Vector2(112f, 6f));
                var bgImg = old.gameObject.AddComponent<Image>();
                bgImg.sprite = GetSlice(28, Hex("#3A1B1FEF"), Hex("#F06458"), 2.6f);
                bgImg.type = Image.Type.Sliced;
                bgImg.raycastTarget = true;
                MidImage(old, "绳", 0f, 8f, 86f, 104f, Art("safety_rope"), Color.white);
                MidLabel(old, "字", "点击拆除旧绳", 0f, -58f, 150f, 26f, 16, Hex("#FFD9D4"), true);
                var tap = old.gameObject.AddComponent<MocapTap>();
                tap.onClick = OnDetachOldRope;
                clickableRts["oldRope"] = old;
                inspectBadgeRts.Add(old);
            }
        }

        void HandleProtectDrop(string id, Vector2 p)
        {
            if (id != "protectRope") return;
            if (protectStep == 0)
            {
                DropTarget hit = FindTargetAt(p);
                if (hit != null && hit.id == "anchor")
                {
                    protectStep = 1;
                    PlayClip(); // 保护绳拖到杆上挂点，骨架才开始动
                    ScoreGood();
                    Toast("保护绳已挂到杆上高点 ✓ 再把挂钩挂到腰部 D 形环", ToastKind.Good, 2.1f);
                    SetTask("保护绳已高挂，把挂钩拖到骨架腰部高亮的 D 形环", "拖拽吸附");
                    pageDirty = true;
                }
                else if (Vector2.Distance(JointPage(23, 24, 0.5f) + WaistOff, p) < 140f)
                {
                    ScoreBad();
                    Toast("高挂低用：先挂杆上高点，再挂到腰部，顺序不能反", ToastKind.Bad, 2.1f);
                }
                else Toast("把保护绳拖到电杆高处高亮的挂点", ToastKind.Warn, 1.5f);
            }
            else if (protectStep == 1)
            {
                DropTarget hit = FindTargetAt(p);
                if (hit != null && hit.id == "waist")
                {
                    protectStep = 2;
                    ScoreGood();
                    Toast("保护绳挂钩已挂牢 ✓ 保护到位，再拆除旧安全绳", ToastKind.Good, 2.2f);
                    SetTask("保护绳已高挂低用 ✓ 点击骨架上的旧安全绳将其拆除（先挂后拆）", "点击拆除");
                    Confetti(false);
                    pageDirty = true;
                }
                else if (Vector2.Distance(new Vector2(AnchorX, AnchorTopY), p) < 130f)
                    Toast("保护绳已挂在杆上高点了，现在把挂钩挂到腰部 D 形环", ToastKind.Info, 1.7f);
                else Toast("把保护绳挂钩拖到骨架腰部高亮的 D 形环", ToastKind.Warn, 1.5f);
            }
        }

        void OnDetachOldRope()
        {
            if (stage != MocapStage.Protect || protectStep != 2 || transitioning || finished) return;
            protectStep = 3;
            transitioning = true;
            ScoreGood();
            PlaySfx(Snd.Click);
            Toast("旧安全绳已拆除 ✓ 先挂后拆、保护到位，准备下杆", ToastKind.Good, 2.2f);
            SetTask("保护到位，准备平稳下杆…", "下杆收工");
            Confetti(false);
            pageDirty = true;
            int ep = stageEpoch;
            RunAfter(1.25f, ep, () => GoStage(MocapStage.Finish, true));
        }

        // ------------------------------------------------------------ 阶段 6：下杆收工

        void BuildFinishUi()
        {
            if (finishKind == 0)
            {
                SetTask("下杆要平稳：点哪只脚扣，骨架就抬哪只脚下移（左右交替 4 次）", "点击脚扣 · A/D 键");
                BuildRhythmDock("平稳下杆", "点一只脚扣，骨架就下一次脚", DownCues.Length, DownCues.Length);
                BuildFootPads();
                CreateRopeLine(new Vector2(AnchorX, AnchorTopY), 23, 24, 0.5f, 6f, Hex("#FFD166"));
                return;
            }

            BuildDockHeader("整理收工", "清点用过的工器具并放入工具箱", packed.Count + " / 4");
            string[] order = { "packArrester", "packClasp", "packBelt", "packRope" };
            for (int i = 0; i < order.Length; i++)
                AddGearCard(order[i], DockX + 21f, DockY + 86f + i * 132f, 350f, 122f, packed.Contains(order[i]), null, "按住拖进工具箱");

            var t = BaseTarget("toolbox", ToolBoxPos, 160f);
            AddTargetMarker(t, "工具箱", 172f, 0f, -104f, ResourceSprite("K3201/equip_toolbox"), 116f, 104f);
        }

        void EnterPackPhase()
        {
            finishKind = 1;
            transitioning = false;
            StopRhythm();
            packed.Clear();
            SetClip(PackA, PackB, true);
            SetTask("把安全带、安全绳、脚扣、防坠器逐件拖进工具箱，清点归位", "拖拽入箱");
            pageDirty = true;
        }

        void HandleFinishDrop(string id, Vector2 p)
        {
            if (finishKind != 1 || transitioning) return;
            if (!id.StartsWith("pack")) return;
            DropTarget hit = FindTargetAt(p);
            if (hit == null || hit.id != "toolbox")
            {
                Toast("把工器具拖到工具箱上，清点归位", ToastKind.Warn, 1.5f);
                return;
            }
            if (packed.Add(id))
            {
                PlayClip(); // 第一件工具拖进工具箱，骨架才开始动
                ScoreGood();
                PlaySfx(Snd.Step);
                Toast(Item(id).name + " 已入箱 ✓", ToastKind.Good, 1.0f);
                pageDirty = true;
                if (packed.Count >= 4 && !transitioning)
                {
                    transitioning = true;
                    FinishLevel();
                }
            }
        }

        // ------------------------------------------------------------ 拖拽总入口

        void HandleDrop(string id, Vector2 p)
        {
            if (transitioning || finished) return;
            switch (stage)
            {
                case MocapStage.Pick: HandlePickDrop(id, p); break;
                case MocapStage.Wear: HandleWearDrop(id, p); break;
                case MocapStage.Impact: HandleImpactDrop(id, p); break;
                case MocapStage.Climb: HandleClimbDrop(id, p); break;
                case MocapStage.Protect: HandleProtectDrop(id, p); break;
                case MocapStage.Finish: HandleFinishDrop(id, p); break;
            }
        }

        // ------------------------------------------------------------ 节奏点、脚扣与连线

        void BuildRhythmDock(string title, string sub, int totalCues, int need)
        {
            BuildDockHeader(title, sub, null);
            rhythmCountText = Label(dockLayer, "进度计", rhythmDone + " / " + need, DockX + DockW - 118f, DockY + 16f, 94f, 34f, 21, AccentLight, TextAnchor.MiddleRight, true);
            // 进度分段
            float segW = (DockW - 44f - (need - 1) * 8f) / need;
            for (int i = 0; i < need; i++)
            {
                var seg = WhiteBox(dockLayer, "节拍段" + i, DockX + 22f + i * (segW + 8f), DockY + 86f, segW, 14f, 7);
                seg.color = Hex("#12283D");
                rhythmSegs.Add(seg);
            }
            // 当前节奏提示卡
            var nowCard = Box(dockLayer, "节奏提示", DockX + 21f, DockY + 122f, 350f, 146f, Hex("#0E2237"), 18, Hex("#2A5378"), 1.8f);
            Label(nowCard.transform, "小标", "当前节拍", 22f, 14f, 200f, 26f, 16, Muted, TextAnchor.MiddleLeft, true);
            rhythmNowText = Label(nowCard.transform, "大字", "点脚扣，骨架就抬脚", 20f, 42f, 310f, 48f, 31, AccentLight, TextAnchor.MiddleCenter, true);
            rhythmNowSub = Label(nowCard.transform, "副字", "点一下只播放一只脚的抬起→落稳", 20f, 98f, 310f, 28f, 17, Muted, TextAnchor.MiddleCenter);

            // 要点提示
            var tips = Box(dockLayer, "要点卡", DockX + 21f, DockY + 288f, 350f, 176f, Hex("#0B1D30"), 16, Hex("#22425F"), 1.5f);
            Label(tips.transform, "标题", "操作要点", 18f, 14f, 300f, 28f, 17, AccentLight, TextAnchor.MiddleLeft, true);
            string[] tipsText =
            {
                "· 点哪只脚扣，骨架就抬哪只脚",
                "· 等这只脚落稳，再点下一只脚扣",
                "· 禁止同一只脚连续用力或双脚同时离杆",
                "· 身体贴近电杆，保持三点接触"
            };
            for (int i = 0; i < tipsText.Length; i++)
                Label(tips.transform, "要点" + i, tipsText[i], 18f, 48f + i * 30f, 320f, 28f, 15, Muted, TextAnchor.MiddleLeft);

            var tip2 = Box(dockLayer, "杆上提示", DockX + 21f, DockY + 482f, 350f, 104f, Hex("#111F16"), 16, Hex("#2C6B4A"), 1.5f);
            Label(tip2.transform, "标题", "安全提示", 18f, 12f, 300f, 28f, 17, Hex("#8FE8BA"), TextAnchor.MiddleLeft, true);
            Label(tip2.transform, "内容", "也可用键盘 A / D 或 ← / → 对应左脚 / 右脚", 18f, 44f, 316f, 48f, 15, Muted, TextAnchor.UpperLeft);
        }

        void BuildFootPads()
        {
            padRootL = BuildFootPad(0, 27, out padBgL, out padRingL, out padLabelL, out padSubL);
            padRootR = BuildFootPad(1, 28, out padBgR, out padRingR, out padLabelR, out padSubR);
        }

        RectTransform BuildFootPad(int side, int joint, out Image bg, out Image ring, out Text label, out Text sub)
        {
            var root = Centered(markerLayer, side == 0 ? "左脚扣" : "右脚扣", 0f, 0f, 128f, 128f);
            // 两只脚扣各自向外侧让 30px，脚靠近时少叠一点；点击按离哪只中心更近判左右
            AddFollow(root, joint, -1, 0.5f, new Vector2(side == 0 ? -30f : 30f, 40f));
            bg = root.gameObject.AddComponent<Image>();
            bg.sprite = GetSlice(64, Color.white, Color.white, 0f);
            bg.type = Image.Type.Sliced;
            bg.color = Hex("#12304A");
            bg.raycastTarget = true;
            ring = MidImage(root, "环", 0f, 0f, 126f, 126f, spRing, new Color(0.37f, 0.84f, 1f, 0.6f));
            ring.preserveAspect = false;
            MidImage(root, "脚扣图", 0f, 10f, 52f, 48f, Art("foot_clasp"), new Color(1f, 1f, 1f, 0.92f));
            label = MidLabel(root, "字", side == 0 ? "左脚扣" : "右脚扣", 0f, -22f, 124f, 30f, 22, Ink, true);
            sub = MidLabel(root, "副字", "点击", 0f, -46f, 110f, 20f, 13, AccentLight, true);
            // 两只脚扣靠得近时上层会盖住另一只：点击统一按「离哪只脚扣中心更近」判左右
            var tap = root.gameObject.AddComponent<MocapTap>();
            tap.page = page;
            tap.onClickPos = OnFootPadClicked;
            clickableRts[side == 0 ? "padL" : "padR"] = root;
            return root;
        }

        void OnFootPadClicked(Vector2 p)
        {
            int side = 0;
            if (padRootL != null && padRootR != null)
            {
                Vector2 cl = new Vector2(padRootL.anchoredPosition.x, -padRootL.anchoredPosition.y);
                Vector2 cr = new Vector2(padRootR.anchoredPosition.x, -padRootR.anchoredPosition.y);
                side = Vector2.Distance(p, cl) <= Vector2.Distance(p, cr) ? 0 : 1;
            }
            TryRhythmTap(side);
        }

        void AddAnchorGear(string art, string label, float w, float h)
        {
            var root = Centered(markerLayer, "挂点用具", 0f, 0f, Mathf.Max(w, h), Mathf.Max(w, h));
            AddFollowBase(root, new Vector2(AnchorX, AnchorTopY), new Vector2(0f, 30f));
            var ring = MidImage(root, "环", 0f, 0f, Mathf.Max(w, h) + 10f, Mathf.Max(w, h) + 10f, spRing, new Color(0.26f, 0.86f, 0.62f, 0.55f));
            MidImage(root, "图", 0f, 0f, w, h, Art(art), Color.white);
            var lab = Mid(root, "标签", 0f, -(h * 0.5f + 16f), 110f, 28f);
            var bg = lab.gameObject.AddComponent<Image>();
            bg.sprite = GetSlice(14, Hex("#0B2B22E6"), Hex("#3EAD7C"), 1.5f);
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = false;
            MidLabel(lab, "字", label, 0f, 0f, 106f, 28f, 15, Hex("#BDF3D3"), true);
        }

        void CreateRopeLine(Vector2 fromBase, int endA, int endB, float endW, float thickness, Color color)
        {
            ropeEndA = endA;
            ropeEndB = endB;
            ropeEndW = endW;
            ropeThickness = thickness;
            ropeLineActive = true;
            var rt = UiNode(markerLayer, "安全绳连线");
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(fromBase.x, -fromBase.y);
            rt.sizeDelta = new Vector2(10f, thickness);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = spRect;
            img.color = color;
            img.raycastTarget = false;
            ropeLineRt = rt;
            ropeLineImg = img;
            // 先挂点起点：用 follows 体系不带它，直接每帧更新
            UpdateSingleLine(rt, img, fromBase, endA, endB, endW);
        }

        void UpdateRopeLine()
        {
            if (!ropeLineActive || ropeLineRt == null) return;
            UpdateSingleLine(ropeLineRt, ropeLineImg, new Vector2(AnchorX, AnchorTopY), ropeEndA, ropeEndB, ropeEndW);
        }

        void UpdateSingleLine(RectTransform rt, Image img, Vector2 a, int endA, int endB, float endW)
        {
            if (rt == null) return;
            Vector2 b;
            if (stage == MocapStage.Protect && protectStep == 1)
            {
                // 挂钩还没连到腰部：画到腰前 45% 处，像垂下的绳
                Vector2 waist = JointPage(23, 24, 0.5f) + WaistOff;
                b = Vector2.Lerp(a, waist, 0.55f) + new Vector2(40f, 30f);
            }
            else b = JointPage(endA, endB, endW) + (endA == 23 ? WaistOff : Vector2.zero);
            Vector2 d = new Vector2(b.x - a.x, -(b.y - a.y));
            rt.anchoredPosition = new Vector2(a.x, -a.y);
            rt.sizeDelta = new Vector2(Mathf.Max(2f, d.magnitude), ropeThickness);
            rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        void BuildHeightTag()
        {
            heightTagRt = Centered(markerLayer, "高度标", AnchorX + 128f, 0f, 114f, 36f);
            heightTagRt.anchorMin = heightTagRt.anchorMax = new Vector2(0f, 1f);
            heightTagRt.pivot = new Vector2(0.5f, 0.5f);
            var img = heightTagRt.gameObject.AddComponent<Image>();
            img.sprite = GetSlice(18, Hex("#0B2034E6"), Hex("#F2A13B"), 1.8f);
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            heightTagLabel = MidLabel(heightTagRt, "字", "上杆 0 / 6", 0f, 0f, 110f, 36f, 15, Warn, true);
        }

        // ------------------------------------------------------------ 动画与视觉刷新

        void TickStage(float dt)
        {
            if (finished) return;
            switch (stage)
            {
                case MocapStage.Impact:
                    TickImpact(dt);
                    break;
            }
        }

        void OnRhythmComplete()
        {
            if (stage == MocapStage.Climb)
            {
                transitioning = true;
                StopRhythm();
                ScoreGood();
                Toast("登杆到位 ✓ 进入杆上保护作业", ToastKind.Good, 2.0f);
                SetTask("登杆到位，准备杆上保护…", "杆上保护");
                Confetti(false);
                pageDirty = true;
                int ep = stageEpoch;
                RunAfter(1.25f, ep, () => GoStage(MocapStage.Protect, true));
            }
            else if (stage == MocapStage.Finish && finishKind == 0)
            {
                transitioning = true;
                StopRhythm();
                ScoreGood();
                Toast("平稳落地 ✓ 开始整理工器具", ToastKind.Good, 1.9f);
                SetTask("落地收工，准备整理工器具…", "整理收工");
                Confetti(false);
                pageDirty = true;
                int ep = stageEpoch;
                RunAfter(1.15f, ep, EnterPackPhase);
            }
        }

        void UpdateStageVisuals(float dt)
        {
            // 落点环呼吸/悬停高亮
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t.rt == null || t.ring == null) continue;
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.4f + t.phase);
                bool hover = dragId != null && Vector2.Distance(TargetPos(t), dragPos) < t.radius * 0.95f;
                if (hover)
                    t.ring.color = new Color(1f, 0.82f, 0.36f, 0.98f);
                else
                    t.ring.color = new Color(0.37f, 0.84f, 1f, 0.58f + 0.36f * pulse);
                float s = hover ? 1.08f : 1f + 0.045f * pulse;
                t.rt.localScale = new Vector3(s, s, 1f);
            }

            // 检查点/拆除点呼吸
            for (int i = 0; i < inspectBadgeRts.Count; i++)
            {
                var rt = inspectBadgeRts[i];
                if (rt == null) continue;
                float s = 1f + 0.055f * Mathf.Sin(Time.unscaledTime * 4.6f + i * 1.1f);
                rt.localScale = new Vector3(s, s, 1f);
            }

            UpdateRhythmVisuals();
            UpdateImpactVisuals();
            if (ropeLineActive) UpdateRopeLine();
        }

        void UpdateRhythmVisuals()
        {
            int side = (stage == MocapStage.Climb || (stage == MocapStage.Finish && finishKind == 0)) ? ActiveCueSide() : -1;
            bool active = rhythmActive && !finished;
            bool anyPad = padRootL != null || padRootR != null;
            if (anyPad)
            {
                UpdateFootPad(padRootL, padBgL, padRingL, padLabelL, padSubL, 0, side, active);
                UpdateFootPad(padRootR, padBgR, padRingR, padLabelR, padSubR, 1, side, active);
            }
            if (rhythmCountText != null)
                rhythmCountText.text = rhythmDone + " / " + rhythmNeed;
            if (rhythmSegs.Count > 0)
            {
                for (int i = 0; i < rhythmSegs.Count && i < rhythmNeed; i++)
                {
                    if (rhythmSegs[i] == null) continue;
                    if (i < rhythmDone) rhythmSegs[i].color = Good;
                    else if (active && i == rhythmDone) rhythmSegs[i].color = new Color(1f, 0.76f, 0.32f, 0.9f);
                    else rhythmSegs[i].color = Hex("#12283D");
                }
            }
            if (rhythmNowText != null)
            {
                bool doneAll = rhythmNeed > 0 && rhythmDone >= rhythmNeed;
                if (!active)
                {
                    rhythmNowText.text = doneAll ? "全部完成 ✓" : "准备…";
                    rhythmNowText.color = doneAll ? Good : AccentLight;
                    if (rhythmNowSub != null) rhythmNowSub.text = doneAll ? "动作规范，继续下一步" : "点脚扣，骨架就抬脚";
                }
                else if (side >= 0 && rhythmStepPlaying)
                {
                    string foot = side == 0 ? "左脚" : "右脚";
                    rhythmNowText.text = foot + "抬脚中…";
                    rhythmNowText.color = Good;
                    if (rhythmNowSub != null) rhythmNowSub.text = "等这只脚落稳，再点下一只";
                }
                else if (side >= 0)
                {
                    string foot = side == 0 ? "左脚" : "右脚";
                    rhythmNowText.text = "点" + foot + "扣！";
                    rhythmNowText.color = Warn;
                    if (rhythmNowSub != null) rhythmNowSub.text = "点一下，骨架就抬" + foot;
                }
                else
                {
                    rhythmNowText.text = "点脚扣，骨架就抬脚";
                    rhythmNowText.color = AccentLight;
                    if (rhythmNowSub != null) rhythmNowSub.text = "先看高亮提示点哪只脚扣";
                }
            }
            if (heightTagRt != null)
            {
                float prog = rhythmNeed > 0 ? Mathf.Clamp01(rhythmDone / (float)rhythmNeed) : 0f;
                float y = 872f - prog * 430f;
                heightTagRt.anchoredPosition = new Vector2(AnchorX + 128f, -y);
                if (heightTagLabel != null) heightTagLabel.text = "上杆 " + rhythmDone + " / " + rhythmNeed;
            }
        }

        void UpdateFootPad(RectTransform root, Image bg, Image ring, Text label, Text sub, int s, int activeSide, bool active)
        {
            if (root == null) return;
            bool isActive = active && activeSide == s;
            bool isIdle = active && activeSide >= 0 && activeSide != s;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f);
            if (isActive)
            {
                bg.color = Hex("#D9772A");
                ring.color = new Color(1f, 0.86f, 0.45f, 0.75f + 0.25f * pulse);
                label.color = Color.white;
                sub.color = Hex("#FFF0D6");
                float sc = 1.06f + 0.045f * pulse;
                root.localScale = new Vector3(sc, sc, 1f);
            }
            else
            {
                bg.color = isIdle ? Hex("#0D2236") : Hex("#12304A");
                ring.color = isIdle ? new Color(0.37f, 0.84f, 1f, 0.30f) : new Color(0.37f, 0.84f, 1f, 0.62f);
                label.color = isIdle ? Muted : Ink;
                sub.color = isIdle ? Dim : AccentLight;
                float sc = isIdle ? 0.92f : 0.97f;
                root.localScale = new Vector3(sc, sc, 1f);
            }
        }

        void UpdateImpactVisuals()
        {
            if (impactFillRt != null && impactPctText != null)
            {
                float v = Mathf.Clamp01(impactHold);
                impactFillRt.sizeDelta = new Vector2(Mathf.Max(0f, 310f * v), 26f);
                impactPctText.text = Mathf.RoundToInt(v * 100f) + "%";
                Color col = v < 0.55f ? Accent : v < 0.9f ? Warn : Good;
                if (impactFillImg != null) impactFillImg.color = col;
                impactPctText.color = col;
            }
            if (impactHoldRt != null)
            {
                bool down = impactHeld || SpaceHeld();
                float s = down ? 0.975f : 1f;
                impactHoldRt.localScale = new Vector3(s, s, 1f);
                if (impactHoldImg != null)
                    impactHoldImg.color = down ? new Color(1f, 0.9f, 0.8f, 1f) : Color.white;
            }
        }

        // ------------------------------------------------------------ 骨架上的用具视觉

        RectTransform AddGearVisual(int ja, int jb, float w, Vector2 offset, string art, float width, float height, bool greenRing)
        {
            var root = Centered(markerLayer, "穿戴_" + art + "_" + ja, 0f, 0f, Mathf.Max(width, height), Mathf.Max(width, height));
            AddFollow(root, ja, jb, w, offset);
            if (greenRing)
            {
                float rs = Mathf.Max(width, height) + 18f;
                MidImage(root, "环", 0f, 0f, rs, rs, spRing, new Color(0.26f, 0.86f, 0.62f, 0.42f));
            }
            MidImage(root, "图", 0f, 0f, width, height, Art(art), Color.white);
            return root;
        }
    }
}
