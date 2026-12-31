using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using K31WiringShared;

namespace K3104Wiring
{
    /// <summary>
    /// T 字形绞合连接（节点 A / 节点 B 分支并线的接头制作）：
    /// 剥线 → 支线铜芯与干线铜芯十字相交（根部留 3~5mm）→ 顺时针缠绕 6~8 圈 → 钢丝钳剪去余线 → 钳平末端。
    /// 两个接头都做好后才允许接节点 A / 节点 B 的导线，才能通过「检查接线」。
    /// </summary>
    public partial class K3104WiringLevel
    {
        const float TjMainY = 40f;
        const float TjMainHalf = 330f;
        const float TjStripHalf = 110f;
        const float TjBranchRestX = -425f;
        const float TjBranchBottomY = -145f;
        const float TjBranchRootY = 12f;   // 支线绝缘口：十字相交后距干线中心 28px（根部留 3~5mm）
        const float TjBranchTipY = 140f;
        const int TjTurnsMin = 6;
        const int TjTurnsMax = 8;
        const float TjLoopFirstX = 8f;
        const float TjLoopStep = 12f;
        const float TjCopperW = 22f;

        static readonly string[] TjChipTexts = { "① 剥线", "② 十字相交", "③ 缠绕", "④ 剪余线", "⑤ 钳平" };
        static readonly Color TjInsColor = Hex("#1B1F26");

        bool tjJointADone, tjJointBDone;
        bool tjOpen;
        int tjIndex;                // 0 节点 A / 1 节点 B（当前制作）
        int tjTool;                 // 0 无 / 1 剥线钳 / 2 钢丝钳
        bool tjMainStripped, tjBranchStripped, tjCrossed, tjTrimmed, tjFlattened;
        bool tjDragging, tjWinding;
        float tjBranchX = TjBranchRestX;
        float tjDragStartX, tjDragStartPos;
        float tjLastAngle;
        float tjWindingTotal;       // 顺时针累计角度（度）
        float tjAutoNextTimer, tjAutoCloseTimer;

        // 动画
        float tjOpenAnim, tjMainStripAnim, tjBranchStripAnim, tjSnipAnim, tjDoneShine, tjPulse;
        Vector2 tjFlashPos, tjTailPos;

        readonly List<Image> tjEntryBgs = new List<Image>();
        readonly List<Text> tjEntryTexts = new List<Text>();

        RectTransform tjOverlay, tjCard, tjStage;
        Image tjDim;
        CanvasGroup tjCardGroup;
        Text tjTitleText, tjHintText, tjTurnsText;
        Image tjMainInsL, tjMainInsR, tjMainCopper;
        Image tjMainHalo, tjBranchHalo, tjTailHalo;
        RectTransform tjBranchNode;
        Image tjBranchIns, tjBranchCopper;
        readonly Image[] tjLoops = new Image[TjTurnsMax];
        Image tjTail, tjFlash;
        Image tjTool1Bg, tjTool2Bg;
        Text tjTool1Text, tjTool2Text;
        readonly Image[] tjChipBgs = new Image[5];
        readonly Text[] tjChipTexts = new Text[5];

        protected override bool TJAllDone { get { return tjJointADone && tjJointBDone; } }
        protected override bool TjOpen { get { return tjOpen; } }
        int TJTurns { get { return Mathf.Clamp(Mathf.FloorToInt((tjWindingTotal + 0.2f) / 360f), 0, TjTurnsMax); } }

        // =====================================================================
        //  入口 / 关闭 / 重置
        // =====================================================================
        protected override void OpenTJoint()
        {
            if (success) return;
            bool firstBuild = tjOverlay == null;
            if (firstBuild) BuildTJointOverlay();
            if (!tjOverlay.gameObject.activeSelf)
            {
                tjOverlay.gameObject.SetActive(true);
                tjOverlay.SetAsLastSibling();
                CloseAllDrawers();
                wireStart = null;
                hovered = null;
                HidePreview();
                SetWireStart(null);
                RefreshAllTerms();
                tjOpen = true;
                tjOpenAnim = 0f;
                tjAutoNextTimer = 0f;
                tjAutoCloseTimer = 0f;
                if (tjCard != null) tjCard.localScale = Vector3.one * 0.92f;
                if (tjCardGroup != null) tjCardGroup.alpha = 0f;
                if (tjDim != null)
                {
                    var dc = tjDim.color;
                    dc.a = 0f;
                    tjDim.color = dc;
                }
                if (firstBuild) StartTJJoint(0);
                else if (tjFlattened && tjJointADone && !tjJointBDone) StartTJJoint(1);
                UpdateTJTitle();
                UpdateTJVisuals();
            }
            UpdateTJEntryButtons();
        }

        void CloseTJoint()
        {
            if (!tjOpen) return;
            tjOpen = false;
            tjDragging = false;
            tjWinding = false;
            tjAutoNextTimer = 0f;
            tjAutoCloseTimer = 0f;
            if (tjOverlay != null) tjOverlay.gameObject.SetActive(false);
            if (!success)
                ShowStatus(TJAllDone
                    ? "T 形接头已完成（节点 A、节点 B）· 继续接线"
                    : "已返回接线 · 可随时再点「制作T形接头」继续制作", InfoBg, 3.2f);
            UpdateTaskHint();
            UpdateTJEntryButtons();
        }

        protected override void ResetTJoint()
        {
            tjJointADone = tjJointBDone = false;
            tjIndex = 0;
            tjTool = 0;
            tjOpen = false;
            tjDragging = false;
            tjWinding = false;
            tjAutoNextTimer = tjAutoCloseTimer = 0f;
            ResetTJStage();
            if (tjOverlay != null) tjOverlay.gameObject.SetActive(false);
            UpdateTJEntryButtons();
        }

        void ResetTJStage()
        {
            tjMainStripped = tjBranchStripped = tjCrossed = tjTrimmed = tjFlattened = false;
            tjTool = 0;
            tjDragging = false;
            tjWinding = false;
            tjBranchX = TjBranchRestX;
            tjDragStartX = tjDragStartPos = 0f;
            tjLastAngle = 0f;
            tjWindingTotal = 0f;
            tjMainStripAnim = tjBranchStripAnim = tjSnipAnim = tjDoneShine = 0f;
            tjAutoNextTimer = tjAutoCloseTimer = 0f;
            if (tjStage != null) UpdateTJVisuals();
            UpdateTJEntryButtons();
        }

        void StartTJJoint(int index)
        {
            tjIndex = index;
            ResetTJStage();
            UpdateTJTitle();
            UpdateTJVisuals();
        }

        void UpdateTJTitle()
        {
            if (tjTitleText != null)
                tjTitleText.text = tjIndex == 0 ? "制作 T 形接头 · 节点 A" : "制作 T 形接头 · 节点 B";
        }

        protected override void UpdateTJEntryButtons()
        {
            string label = TJAllDone ? "T形接头已完成" : (tjJointADone ? "制作T形接头 (1/2)" : "制作T形接头");
            for (int i = 0; i < tjEntryBgs.Count; i++)
            {
                if (tjEntryBgs[i] == null) continue;
                tjEntryBgs[i].color = TJAllDone ? Hex("#ECFDF3") : Hex("#E8F0FE");
            }
            for (int i = 0; i < tjEntryTexts.Count; i++)
            {
                if (tjEntryTexts[i] == null) continue;
                tjEntryTexts[i].text = label;
                tjEntryTexts[i].color = TJAllDone ? SuccessGreen : Hex("#2563EB");
            }
        }

        // =====================================================================
        //  节点 A / 节点 B 的并线校验（接头没做好之前不许接这几根线）
        // =====================================================================
        bool TJInNodeA(Term t)
        {
            if (t == null) return false;
            return t.id == "SB2_11" || t.id == "SB1_13" || t.id == "KM_13NO";
        }

        bool TJInNodeB(Term t)
        {
            if (t == null) return false;
            return t.id == "SB1_14" || t.id == "KM_14NO" || t.id == "KM_A2T" || t.id == "KM_A2B";
        }

        protected override string TJWireBlockedStatus(Term a, Term b)
        {
            if ((TJInNodeA(a) || TJInNodeA(b)) && !tjJointADone)
                return "节点 A 的 T 形接头还没做：先点「制作T形接头」做好接头，再接这几根导线";
            if ((TJInNodeB(a) || TJInNodeB(b)) && !tjJointBDone)
                return "节点 B 的 T 形接头还没做：先点「制作T形接头」做好接头，再接这几根导线";
            return null;
        }

        protected override string TJIncompleteStatus
        {
            get { return "还没制作 T 形接头：先点「制作T形接头」完成剥线、十字相交、缠绕 6~8 圈、剪余线并钳平"; }
        }

        protected override void RegisterTJEntryButton(RectTransform btn)
        {
            tjEntryBgs.Add(btn.GetComponent<Image>());
            tjEntryTexts.Add(btn.Find("文字").GetComponent<Text>());
        }

        // =====================================================================
        //  界面搭建
        // =====================================================================
        void BuildTJointOverlay()
        {
            var center = new Vector2(0.5f, 0.5f);
            var tl = new Vector2(0f, 1f);
            var tr = new Vector2(1f, 1f);
            var bl = new Vector2(0f, 0f);

            tjOverlay = MakeNode(canvas.transform, "T形接头层", center, center, Vector2.zero, new Vector2(1920f, 1080f));
            tjOverlay.anchorMin = Vector2.zero;
            tjOverlay.anchorMax = Vector2.one;
            tjOverlay.offsetMin = Vector2.zero;
            tjOverlay.offsetMax = Vector2.zero;
            tjDim = tjOverlay.gameObject.AddComponent<Image>();
            tjDim.color = new Color(0.04f, 0.07f, 0.11f, 0.55f);
            tjDim.raycastTarget = true;

            tjCard = MakeCard(tjOverlay, "T形接头卡", center, center, Vector2.zero, new Vector2(1000f, 640f), new Color(1f, 1f, 1f, 0.99f));
            tjCardGroup = tjCard.gameObject.AddComponent<CanvasGroup>();
            tjCardGroup.alpha = 1f;

            tjTitleText = MakeLabel(tjCard, "标题", "制作 T 形接头 · 节点 A", 29, DarkText, TextAnchor.MiddleLeft, true,
                tl, tl, new Vector2(26f, -14f), new Vector2(560f, 40f));
            MakeLabel(tjCard, "副标题", "单股铜芯分支连接（黑色控制线）：剥线 → 十字相交（根部留 3~5mm）→ 顺时针缠绕 6~8 圈 → 剪余线 → 钳平", 16, Hex("#667085"), TextAnchor.MiddleLeft, false,
                tl, tl, new Vector2(26f, -54f), new Vector2(900f, 24f));
            MakeButtonSized(tjCard, "返回接线按钮", "返回接线", tr, tr, new Vector2(-22f, -16f), new Vector2(146f, 44f), Hex("#EEF2F7"), Hex("#334155"), CloseTJoint, 20);

            for (int i = 0; i < TjChipTexts.Length; i++)
            {
                var chipRt = MakeNode(tjCard, "接头步骤" + i, tl, tl, new Vector2(26f + i * 160f, -90f), new Vector2(150f, 36f));
                var chipImg = chipRt.gameObject.AddComponent<Image>();
                chipImg.sprite = uiPillSprite;
                chipImg.type = Image.Type.Sliced;
                chipImg.color = Hex("#F2F5F9");
                chipImg.raycastTarget = false;
                tjChipBgs[i] = chipImg;
                tjChipTexts[i] = MakeLabel(chipRt, "文字", TjChipTexts[i], 16, Hex("#667085"), TextAnchor.MiddleCenter, false,
                    center, center, Vector2.zero, new Vector2(150f, 36f));
            }

            tjStage = MakeNode(tjCard, "接头工作台", center, center, new Vector2(0f, 2f), new Vector2(940f, 340f));
            var stageBg = tjStage.gameObject.AddComponent<Image>();
            stageBg.sprite = uiRowSprite;
            stageBg.type = Image.Type.Sliced;
            stageBg.color = Hex("#F6F8FB");
            stageBg.raycastTarget = false;

            // 干线（黑色控制线）：左右两段绝缘皮（中间重叠 20px 避免圆角露缝）+ 剥开的中段铜芯
            float insOverlap = 20f;
            tjMainInsL = MakeImage(tjStage, "干线绝缘左", center, center, new Vector2(-(TjMainHalf - insOverlap) * 0.5f, TjMainY), new Vector2(TjMainHalf + insOverlap, 34f), TjInsColor, true);
            tjMainInsR = MakeImage(tjStage, "干线绝缘右", center, center, new Vector2((TjMainHalf - insOverlap) * 0.5f, TjMainY), new Vector2(TjMainHalf + insOverlap, 34f), TjInsColor, true);
            tjMainCopper = MakeImage(tjStage, "干线铜芯", center, center, new Vector2(0f, TjMainY), new Vector2(TjStripHalf * 2f, 24f), Hex("#D48A3C"), true);
            tjMainCopper.gameObject.SetActive(false);

            // 支线（黑色控制线）：初始竖放在左侧，剥开端头后拖到干线上十字相交
            tjBranchNode = MakeNode(tjStage, "支线", center, center, new Vector2(TjBranchRestX, 0f), Vector2.zero);
            tjBranchIns = MakeImage(tjBranchNode, "支线绝缘", center, center, new Vector2(0f, 2.5f), new Vector2(30f, 295f), TjInsColor, true);
            tjBranchCopper = MakeImage(tjBranchNode, "支线铜芯", center, center, new Vector2(0f, (TjBranchRootY + TjBranchTipY) * 0.5f), new Vector2(TjCopperW, TjBranchTipY - TjBranchRootY), Hex("#D48A3C"), true);
            tjBranchCopper.gameObject.SetActive(false);

            // 缠绕在干线上的铜芯圈（每圈一根斜放圆角条）
            for (int i = 0; i < tjLoops.Length; i++)
            {
                var loop = MakeImage(tjStage, "缠绕圈" + i, center, center,
                    new Vector2(TjLoopFirstX + i * TjLoopStep, TjMainY), new Vector2(13f, 46f),
                    (i & 1) == 0 ? Hex("#EAB06A") : Hex("#D48A3C"), true);
                loop.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -22f);
                loop.gameObject.SetActive(false);
                tjLoops[i] = loop;
            }

            // 缠绕末端的余线头
            tjTail = MakeImage(tjStage, "余线头", center, center, new Vector2(0f, TjMainY), new Vector2(46f, 12f), Hex("#EAB06A"), true);
            tjTail.gameObject.SetActive(false);

            tjFlash = MakeImage(tjStage, "操作闪光", center, center, new Vector2(0f, 0f), new Vector2(60f, 60f), new Color(1f, 0.86f, 0.35f, 0f));
            tjFlash.sprite = uiDotSprite;
            tjFlash.type = Image.Type.Simple;
            tjFlash.gameObject.SetActive(false);

            tjMainHalo = MakeTJHalo("干线剥线提示", 80f);
            tjBranchHalo = MakeTJHalo("支线剥线提示", 80f);
            tjTailHalo = MakeTJHalo("剪线提示", 96f);

            tjTurnsText = MakeLabel(tjStage, "缠绕圈数", "", 18, Hex("#2563EB"), TextAnchor.MiddleLeft, true,
                tl, tl, new Vector2(18f, -12f), new Vector2(340f, 28f));

            // 底部工具按钮：「剥线钳」「钢丝钳」
            var b1 = MakeButtonSized(tjCard, "剥线钳按钮", "剥线钳", bl, bl, new Vector2(26f, 20f), new Vector2(172f, 52f), Hex("#F2F5F9"), Hex("#1F2A37"), () => ToggleTJTool(1), 21);
            tjTool1Bg = b1.GetComponent<Image>();
            tjTool1Text = b1.Find("文字").GetComponent<Text>();
            var b2 = MakeButtonSized(tjCard, "钢丝钳按钮", "钢丝钳", bl, bl, new Vector2(212f, 20f), new Vector2(172f, 52f), Hex("#F2F5F9"), Hex("#1F2A37"), () => ToggleTJTool(2), 21);
            tjTool2Bg = b2.GetComponent<Image>();
            tjTool2Text = b2.Find("文字").GetComponent<Text>();

            tjHintText = MakeLabel(tjCard, "当前提示", "", 18, Hex("#1F2A37"), TextAnchor.MiddleLeft, true,
                bl, bl, new Vector2(404f, 16f), new Vector2(572f, 62f));

            tjOverlay.gameObject.SetActive(false);
            UpdateTJEntryButtons();
        }

        Image MakeTJHalo(string name, float size)
        {
            var img = MakeImage(tjStage, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), new Color(0.15f, 0.38f, 0.92f, 0.95f));
            img.sprite = ringSprite;
            img.type = Image.Type.Simple;
            return img;
        }

        // =====================================================================
        //  输入
        // =====================================================================
        bool TryTJStageLocal(Vector2 sp, out Vector2 lp)
        {
            lp = Vector2.zero;
            if (tjStage == null) return false;
            if (!RectTransformUtility.RectangleContainsScreenPoint(tjStage, sp, null)) return false;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(tjStage, sp, null, out lp);
        }

        protected override void HandleTJointPointer(Vector2 sp)
        {
            Vector2 lp;
            if (!TryTJStageLocal(sp, out lp)) return;

            if (PointerCompat.PressedThisFrame)
            {
                if (tjFlattened)
                {
                    UpdateTJVisuals();
                    return;
                }
                if (tjTool == 1) { TryTJStripAt(lp); return; }
                if (tjTool == 2) { TryTJSnipAt(lp); return; }

                if (!(tjMainStripped && tjBranchStripped))
                {
                    UpdateTJVisuals();
                    return;
                }
                if (!tjCrossed)
                {
                    if (Mathf.Abs(lp.x - tjBranchX) <= 80f && lp.y >= TjBranchBottomY - 15f && lp.y <= TjBranchTipY + 15f)
                        BeginTJDrag(lp.x);
                    UpdateTJVisuals();
                    return;
                }
                if (!tjTrimmed && TJTurns < TjTurnsMax)
                {
                    float r = Vector2.Distance(lp, new Vector2(0f, TjMainY));
                    if (r >= 24f && r <= 340f)
                    {
                        tjWinding = true;
                        tjLastAngle = Mathf.Atan2(lp.y - TjMainY, lp.x);
                        StartTaskTimer();
                    }
                }
                UpdateTJVisuals();
                return;
            }

            if (PointerCompat.Held)
            {
                if (tjDragging)
                {
                    tjBranchX = Mathf.Clamp(tjDragStartPos + (lp.x - tjDragStartX), TjBranchRestX, 16f);
                    UpdateTJVisuals();
                    return;
                }
                if (tjWinding)
                {
                    TJUpdateWinding(lp);
                    UpdateTJVisuals();
                }
                return;
            }

            if (PointerCompat.ReleasedThisFrame)
            {
                if (tjDragging)
                {
                    tjDragging = false;
                    if (Mathf.Abs(tjBranchX) <= 55f)
                    {
                        tjBranchX = 0f;
                        tjCrossed = true;
                        tjTool = 0;
                    }
                    else
                    {
                        tjBranchX = TjBranchRestX;
                    }
                    UpdateTJVisuals();
                    return;
                }
                if (tjWinding)
                {
                    tjWinding = false;
                    UpdateTJVisuals();
                    return;
                }
            }
        }

        void BeginTJDrag(float pointerX)
        {
            tjDragging = true;
            tjDragStartX = pointerX;
            tjDragStartPos = tjBranchX;
            tjTool = 0;
            StartTaskTimer();
            UpdateTJVisuals();
        }

        // 按住支线顺时针绕干线转圈：按指针相对交叉点的角度增量累计，逆时针不计
        void TJUpdateWinding(Vector2 lp)
        {
            float dy = lp.y - TjMainY;
            float r = Mathf.Sqrt(lp.x * lp.x + dy * dy);
            float ang = Mathf.Atan2(dy, lp.x);
            float delta = Mathf.DeltaAngle(tjLastAngle * Mathf.Rad2Deg, ang * Mathf.Rad2Deg);
            tjLastAngle = ang;
            if (r >= 24f && r <= 360f && delta < -0.05f)
            {
                // Unity 平面里逆时针为正：顺时针绕圈的 delta 为负
                tjWindingTotal = Mathf.Min(tjWindingTotal + (-delta), TjTurnsMax * 360f);
                if (tjWindingTotal >= TjTurnsMax * 360f)
                {
                    tjWindingTotal = TjTurnsMax * 360f;
                    tjWinding = false;
                }
            }
        }

        void ToggleTJTool(int tool)
        {
            if (tjFlattened)
            {
                UpdateTJVisuals();
                return;
            }
            tjTool = tjTool == tool ? 0 : tool;
            StartTaskTimer();
            UpdateTJVisuals();
        }

        void TryTJStripAt(Vector2 lp)
        {
            if (!tjMainStripped && Mathf.Abs(lp.x) <= 90f && Mathf.Abs(lp.y - TjMainY) <= 78f)
            {
                tjMainStripped = true;
                tjMainStripAnim = 0.0001f;
                tjFlashPos = new Vector2(0f, TjMainY);
                tjSnipAnim = 0.0001f;
                StartTaskTimer();
                AfterTJStrip();
                return;
            }
            if (!tjBranchStripped && Mathf.Abs(lp.x - tjBranchX) <= 80f && lp.y >= -30f && lp.y <= TjBranchTipY + 30f)
            {
                tjBranchStripped = true;
                tjBranchStripAnim = 0.0001f;
                tjFlashPos = new Vector2(tjBranchX, 76f);
                tjSnipAnim = 0.0001f;
                StartTaskTimer();
                AfterTJStrip();
                return;
            }
            UpdateTJVisuals();
        }

        void AfterTJStrip()
        {
            if (tjMainStripped && tjBranchStripped) tjTool = 0;
            UpdateTJVisuals();
        }

        void TryTJSnipAt(Vector2 lp)
        {
            if (!tjCrossed || TJTurns < TjTurnsMin)
            {
                UpdateTJVisuals();
                return;
            }
            if (!tjTrimmed)
            {
                if (Vector2.Distance(lp, tjTailPos) <= 90f)
                {
                    tjTrimmed = true;
                    tjFlashPos = tjTailPos;
                    tjSnipAnim = 0.0001f;
                    StartTaskTimer();
                }
                UpdateTJVisuals();
                return;
            }
            if (!tjFlattened)
            {
                if (Vector2.Distance(lp, tjTailPos) <= 90f)
                {
                    tjFlattened = true;
                    tjDoneShine = 0f;
                    tjFlashPos = tjTailPos;
                    tjSnipAnim = 0.0001f;
                    CompleteTJJoint();
                }
                UpdateTJVisuals();
            }
        }

        void CompleteTJJoint()
        {
            if (tjIndex == 0)
            {
                tjJointADone = true;
                if (!tjJointBDone) tjAutoNextTimer = 1.3f;
            }
            else
            {
                tjJointBDone = true;
            }
            if (TJAllDone) tjAutoCloseTimer = 2.4f;
            UpdateTJEntryButtons();
            UpdateTaskHint();
            UpdateTJVisuals();
            ShowStatus(TJAllDone
                ? "T 形接头制作完成：节点 A、节点 B 两个接头都做好了"
                : "节点 A 的 T 形接头制作完成 · 接着制作节点 B", SuccessGreen, 3.2f);
        }

        // =====================================================================
        //  动画与画面刷新
        // =====================================================================
        protected override void UpdateTJointAnim(float dt)
        {
            if (!tjOpen || tjOverlay == null) return;
            tjOpenAnim = Mathf.Min(1f, tjOpenAnim + dt * 6f);
            float oe = 1f - Mathf.Pow(1f - Mathf.Clamp01(tjOpenAnim), 3f);
            if (tjCard != null) tjCard.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, oe);
            if (tjCardGroup != null) tjCardGroup.alpha = oe;
            if (tjDim != null)
            {
                var dc = tjDim.color;
                dc.a = Mathf.Lerp(0f, 0.55f, oe);
                tjDim.color = dc;
            }

            tjPulse += dt;
            if (tjMainStripped && tjMainStripAnim < 1f) tjMainStripAnim = Mathf.Min(1f, tjMainStripAnim + dt * 5f);
            if (tjBranchStripped && tjBranchStripAnim < 1f) tjBranchStripAnim = Mathf.Min(1f, tjBranchStripAnim + dt * 5f);
            if (tjSnipAnim > 0f && tjSnipAnim < 1f) tjSnipAnim = Mathf.Min(1f, tjSnipAnim + dt * 4.5f);
            if (tjFlattened && tjDoneShine < 1f) tjDoneShine = Mathf.Min(1f, tjDoneShine + dt * 2.2f);

            if (tjAutoNextTimer > 0f)
            {
                tjAutoNextTimer -= dt;
                if (tjAutoNextTimer <= 0f)
                {
                    tjAutoNextTimer = 0f;
                    if (tjJointADone && !tjJointBDone) StartTJJoint(1);
                }
            }
            if (tjAutoCloseTimer > 0f)
            {
                tjAutoCloseTimer -= dt;
                if (tjAutoCloseTimer <= 0f)
                {
                    tjAutoCloseTimer = 0f;
                    CloseTJoint();
                    if (!tjOpen) return;
                }
            }
            UpdateTJVisuals();
        }

        void UpdateTJVisuals()
        {
            if (tjStage == null) return;

            // 干线剥皮动画：左右绝缘缩短，中段铜芯露出（未剥时两段中间重叠 20px，剥开后露出 |x|≤TjStripHalf 铜芯）
            float ma = tjMainStripped ? Mathf.Clamp01(tjMainStripAnim) : 0f;
            float mEase = ma * ma * (3f - 2f * ma);
            float mw = Mathf.Lerp(TjMainHalf + 20f, TjMainHalf - TjStripHalf, mEase);
            float mcx = Mathf.Lerp((TjMainHalf - 20f) * 0.5f, (TjMainHalf + TjStripHalf) * 0.5f, mEase);
            tjMainInsL.rectTransform.sizeDelta = new Vector2(mw, 34f);
            tjMainInsL.rectTransform.anchoredPosition = new Vector2(-mcx, TjMainY);
            tjMainInsR.rectTransform.sizeDelta = new Vector2(mw, 34f);
            tjMainInsR.rectTransform.anchoredPosition = new Vector2(mcx, TjMainY);
            bool showMainCopper = ma > 0.01f;
            if (tjMainCopper.gameObject.activeSelf != showMainCopper) tjMainCopper.gameObject.SetActive(showMainCopper);
            if (showMainCopper)
            {
                tjMainCopper.rectTransform.sizeDelta = new Vector2(TjStripHalf * 2f * mEase, 24f);
                tjMainCopper.rectTransform.anchoredPosition = new Vector2(0f, TjMainY);
            }

            // 支线：初始竖放在左侧，剥开后再露出铜芯；缠绕时露出干线以上的铜芯随圈数缩进去（缠到干线上变成缠绕圈）
            float turnsRaw = Mathf.Clamp((tjWindingTotal + 0.2f) / 360f, 0f, TjTurnsMax);
            float ba = tjBranchStripped ? Mathf.Clamp01(tjBranchStripAnim) : 0f;
            float bEase = ba * ba * (3f - 2f * ba);
            tjBranchNode.anchoredPosition = new Vector2(tjBranchX, 0f);
            float insTop = Mathf.Lerp(TjBranchTipY + 10f, TjBranchRootY, bEase);
            float insH = insTop - TjBranchBottomY;
            tjBranchIns.rectTransform.sizeDelta = new Vector2(30f, insH);
            tjBranchIns.rectTransform.anchoredPosition = new Vector2(0f, TjBranchBottomY + insH * 0.5f);
            bool showBranchCopper = ba > 0.01f;
            if (tjBranchCopper.gameObject.activeSelf != showBranchCopper) tjBranchCopper.gameObject.SetActive(showBranchCopper);
            if (showBranchCopper)
            {
                float wrapFade = Mathf.Clamp01(turnsRaw / 1.5f);
                float cTop = Mathf.Lerp(TjBranchTipY, TjMainY + 18f, wrapFade);
                float ch = (cTop - TjBranchRootY) * Mathf.Clamp01(ba * 1.15f);
                tjBranchCopper.rectTransform.sizeDelta = new Vector2(TjCopperW, Mathf.Max(1f, ch));
                tjBranchCopper.rectTransform.anchoredPosition = new Vector2(0f, TjBranchRootY + ch * 0.5f);
            }

            // 缠绕圈：每缠满一圈出现一圈，正在绕的那一圈随进度长大
            int full = Mathf.FloorToInt(turnsRaw);
            float frac = turnsRaw - full;
            for (int i = 0; i < tjLoops.Length; i++)
            {
                bool show = i < full || (i == full && frac > 0.08f && i < TjTurnsMax);
                if (tjLoops[i].gameObject.activeSelf != show) tjLoops[i].gameObject.SetActive(show);
                if (!show) continue;
                float sc = (i == full) ? Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(frac)) : 1f;
                tjLoops[i].rectTransform.localScale = new Vector3(sc, 1f, 1f);
            }

            // 余线头：缠绕末端伸出；剪余线后变短；钳平后贴平
            float tailX = TjLoopFirstX + Mathf.Max(1f, turnsRaw) * TjLoopStep + 14f;
            bool showTail = turnsRaw > 0.3f;
            if (tjTail.gameObject.activeSelf != showTail) tjTail.gameObject.SetActive(showTail);
            if (showTail)
            {
                if (!tjTrimmed)
                {
                    tjTailPos = new Vector2(tailX + 6f, TjMainY + 16f);
                    tjTail.rectTransform.sizeDelta = new Vector2(46f, 12f);
                    tjTail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 38f);
                    tjTail.rectTransform.anchoredPosition = tjTailPos;
                    tjTail.color = Hex("#EAB06A");
                }
                else if (!tjFlattened)
                {
                    tjTailPos = new Vector2(tailX - 4f, TjMainY + 9f);
                    tjTail.rectTransform.sizeDelta = new Vector2(16f, 10f);
                    tjTail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 18f);
                    tjTail.rectTransform.anchoredPosition = tjTailPos;
                    tjTail.color = Hex("#D48A3C");
                }
                else
                {
                    tjTailPos = new Vector2(tailX - 8f, TjMainY + 7f);
                    float fe = Mathf.Clamp01(tjDoneShine);
                    tjTail.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(16f, 12f, fe), 8f);
                    tjTail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 0f);
                    tjTail.rectTransform.anchoredPosition = tjTailPos;
                    tjTail.color = Hex("#D48A3C");
                }
            }

            // 剥线 / 剪线闪光
            bool showFlash = tjSnipAnim > 0f && tjSnipAnim < 1f;
            if (tjFlash.gameObject.activeSelf != showFlash) tjFlash.gameObject.SetActive(showFlash);
            if (showFlash)
            {
                float fa = Mathf.Sin(Mathf.Clamp01(tjSnipAnim) * Mathf.PI);
                var fc = tjFlash.color;
                fc.a = fa * 0.85f;
                tjFlash.color = fc;
                float fs = Mathf.Lerp(46f, 96f, tjSnipAnim);
                tjFlash.rectTransform.sizeDelta = new Vector2(fs, fs);
                tjFlash.rectTransform.anchoredPosition = tjFlashPos;
            }

            // 操作提示圈
            float pulse = 1f + 0.06f * Mathf.Sin(tjPulse * 4.2f);
            float palpha = 0.72f + 0.22f * Mathf.Sin(tjPulse * 4.2f);
            bool showMainH = !tjMainStripped || tjMainStripAnim < 0.99f;
            bool showBranchH = (!tjBranchStripped || tjBranchStripAnim < 0.99f) || (tjMainStripped && tjBranchStripped && !tjCrossed);
            bool showTailH = tjCrossed && turnsRaw > 0.3f && tjTool == 2 && TJTurns >= TjTurnsMin && !tjFlattened;
            if (showMainH && tjMainStripped) showMainH = tjMainStripAnim < 0.99f;
            if (tjMainHalo.gameObject.activeSelf != showMainH) tjMainHalo.gameObject.SetActive(showMainH);
            if (tjBranchHalo.gameObject.activeSelf != showBranchH) tjBranchHalo.gameObject.SetActive(showBranchH);
            if (tjTailHalo.gameObject.activeSelf != showTailH) tjTailHalo.gameObject.SetActive(showTailH);
            if (showMainH)
            {
                tjMainHalo.rectTransform.anchoredPosition = new Vector2(0f, TjMainY);
                tjMainHalo.rectTransform.localScale = Vector3.one * pulse;
                tjMainHalo.color = new Color(0.15f, 0.38f, 0.92f, palpha);
            }
            if (showBranchH)
            {
                tjBranchHalo.rectTransform.anchoredPosition = new Vector2(tjBranchX, 76f);
                tjBranchHalo.rectTransform.localScale = Vector3.one * pulse;
                tjBranchHalo.color = new Color(0.15f, 0.38f, 0.92f, palpha);
            }
            if (showTailH)
            {
                tjTailHalo.rectTransform.anchoredPosition = tjTailPos;
                tjTailHalo.rectTransform.localScale = Vector3.one * pulse;
                tjTailHalo.color = new Color(0.15f, 0.38f, 0.92f, palpha);
            }

            UpdateTJTurnsText();
            UpdateTJChips();
            UpdateTJTools();
            UpdateTJHint();
        }

        void UpdateTJTurnsText()
        {
            if (tjTurnsText == null) return;
            string s;
            if (!tjMainStripped && !tjBranchStripped) s = "黑色控制线：干线 + 支线";
            else if (!tjCrossed) s = "支线与干线十字相交 · 根部留 3~5mm";
            else if (tjTrimmed) s = "缠绕完成 · 余线已剪除";
            else s = "已缠绕 " + TJTurns + " 圈（合格 " + TjTurnsMin + "~" + TjTurnsMax + " 圈）";
            if (tjTurnsText.text != s) tjTurnsText.text = s;
        }

        void UpdateTJChips()
        {
            bool[] done =
            {
                tjMainStripped && tjBranchStripped,
                tjCrossed,
                TJTurns >= TjTurnsMin,
                tjTrimmed,
                tjFlattened
            };
            int active = -1;
            for (int i = 0; i < done.Length; i++)
            {
                if (!done[i]) { active = i; break; }
            }
            for (int i = 0; i < done.Length; i++)
            {
                if (tjChipBgs[i] == null) continue;
                bool on = done[i], cur = i == active && !tjFlattened;
                tjChipBgs[i].color = on ? Hex("#ECFDF3") : (cur ? Hex("#E8F0FE") : Hex("#F2F5F9"));
                tjChipTexts[i].color = on ? SuccessGreen : (cur ? AccentBlue : Hex("#667085"));
                tjChipTexts[i].fontStyle = cur ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        void UpdateTJTools()
        {
            if (tjTool1Bg != null)
            {
                tjTool1Bg.color = tjTool == 1 ? Hex("#2563EB") : Hex("#F2F5F9");
                tjTool1Text.color = tjTool == 1 ? Color.white : Hex("#1F2A37");
            }
            if (tjTool2Bg != null)
            {
                tjTool2Bg.color = tjTool == 2 ? Hex("#2563EB") : Hex("#F2F5F9");
                tjTool2Text.color = tjTool == 2 ? Color.white : Hex("#1F2A37");
            }
        }

        void UpdateTJHint()
        {
            if (tjHintText == null) return;
            string s;
            int turns = TJTurns;
            if (tjFlattened)
            {
                if (TJAllDone) s = "节点 A、节点 B 两个 T 形接头都已完成 · 点「返回接线」继续接线";
                else if (tjIndex == 0) s = "节点 A 的 T 形接头完成 · 即将开始节点 B…";
                else s = "节点 B 的 T 形接头完成";
            }
            else if (tjTool == 1)
            {
                if (!tjMainStripped && !tjBranchStripped) s = "剥线钳已拿起 · 点击干线中段和支线端头的蓝圈，剥开绝缘皮";
                else if (!tjMainStripped) s = "干线还没剥：点干线中段的蓝圈";
                else if (!tjBranchStripped) s = "支线端头还没剥：点支线端头的蓝圈";
                else s = "绝缘皮已剥好 · 按住支线铜芯拖到干线上十字相交";
            }
            else if (tjTool == 2)
            {
                if (!tjCrossed || turns < TjTurnsMin) s = "还没缠够圈数：先剥线、十字相交，再按住支线顺时针缠绕 6~8 圈";
                else if (!tjTrimmed) s = "钢丝钳已拿起 · 点击缠绕末端伸出的多余线头，把余线剪掉";
                else if (!tjFlattened) s = "余线已剪去 · 再用钢丝钳点一下切口，把末端钳平";
                else s = "已钳平";
            }
            else
            {
                if (!tjMainStripped || !tjBranchStripped) s = "先点下方「剥线钳」，给干线和支线剥开绝缘皮";
                else if (!tjCrossed) s = "按住支线铜芯，拖到干线裸露铜芯上十字相交（根部留 3~5mm）";
                else if (turns < TjTurnsMin) s = "按住并顺时针绕干线转圈缠绕（已缠 " + turns + " 圈，合格 6~8 圈）";
                else if (!tjTrimmed) s = "缠够 " + turns + " 圈了 · 点下方「钢丝钳」剪去多余芯线（也可继续缠到 8 圈）";
                else if (!tjFlattened) s = "点下方「钢丝钳」，再点一下切口把末端钳平";
                else s = "";
            }
            if (tjHintText.text != s) tjHintText.text = s;
        }
    }
}
