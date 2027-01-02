using System;
using System.Collections;
using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

namespace K31Shared
{
    public abstract partial class K31BaseLevel
    {
        // ------------------------------------------------------------ 通用：标示牌（白底红字 / 绿色“在此工作”）

        protected RectTransform SignPlate(Transform p, string name, K31SignKind kind, float x, float y, float w, float h, bool interactive = false)
        {
            var rt = At(p, name, x, y, w, h);
            var hit = ImageOf(rt, spRect, new Color(1f, 1f, 1f, 0.001f));
            hit.raycastTarget = interactive;
            Color ink = SignInk(kind);
            RoundBox(rt, "边框", 0f, 0f, w, h, ink, 6f);
            RoundBox(rt, "牌面", 4f, 4f, w - 8f, h - 8f, Color.white, 4f);
            // 小号牌（如挂在把手上的迷你标示牌）按高度自适应字号，避免 4 字/行撑出牌面
            int fs = Mathf.Clamp(Mathf.RoundToInt(h * 0.24f), 8, 26);
            var plateText = Label(rt, "牌字", SignLabel[(int)kind], 6f, 4f, w - 12f, h - 8f, fs, ink,
                TextAnchor.MiddleCenter, true, true);
            plateText.verticalOverflow = VerticalWrapMode.Truncate;
            return rt;
        }

        protected void AddSignHit(RectTransform rt)
        {
            // SignPlate 已经在根上放了可接收射线的透明 Image
        }

        // ============================================================ 阶段 1：完善操作票

        protected readonly RectTransform[] ticketBlankRects = new RectTransform[8];
        protected RectTransform ticketGuideRt;
        protected Text ticketTipText;

        protected static readonly int[] TicketRows = { 0, 1, 2, 3, 5, 8, 10, 11, 13, 17, 20, 22 };

        protected void BuildTicket()
        {
            // 票面
            var paper = PanelBox(stageLayer, "操作票", 40f, ContentY + 12f, 1170f, ContentH - 24f, Hex("#F6F9FC"));
            ImageOf(At(paper.transform, "票头", 0f, 0f, 1170f, 70f), spRect, Hex("#2B5FA8"));
            Label(paper.transform, "票名", "倒 闸 操 作 票", 24f, 4f, 480f, 62f, 32, Color.white, TextAnchor.MiddleLeft, true);
            Label(paper.transform, "票副", TicketSubtitle, 480f, 12f, 670f, 48f, 18, Hex("#DCE9F8"), TextAnchor.MiddleRight);
            ImageOf(At(paper.transform, "表头底", 0f, 70f, 1170f, 38f), spRect, Hex("#DCE8F5"));
            Label(paper.transform, "表头1", "序号", 14f, 70f, 56f, 38f, 18, Hex("#334A60"), TextAnchor.MiddleCenter, true);
            Label(paper.transform, "表头2", "操 作 项 目", 86f, 70f, 900f, 38f, 18, Hex("#334A60"), TextAnchor.MiddleLeft, true);
            Label(paper.transform, "表头3", "执行", 1080f, 70f, 70f, 38f, 18, Hex("#334A60"), TextAnchor.MiddleCenter, true);

            for (int i = 0; i < StepBlanks.Length && i < ticketBlankRects.Length; i++) ticketBlankRects[i] = null;
            ticketGuideRt = null;

            Color rowA = Hex("#FBFDFF"), rowB = Hex("#EDF3F9"), ink = Hex("#1C2C3B");
            float rowH = 50f;
            int[] rowsShown = TicketRowsShown;
            for (int r = 0; r < rowsShown.Length; r++)
            {
                int step = rowsShown[r];
                int blankIdx = Array.IndexOf(StepBlanks, step);
                bool isBlank = blankIdx >= 0;
                float y = 112f + r * rowH;
                var row = At(paper.transform, "行" + (r + 1), 6f, y, 1158f, rowH - 2f);
                var rowImg = ImageOf(row, spRect, isBlank ? Hex("#FFF4D6") : (r % 2 == 0 ? rowA : rowB));
                Label(row, "序号", (r + 1).ToString(), 4f, 0f, 52f, rowH - 2f, 19, Hex("#4B6075"), TextAnchor.MiddleCenter, true);
                if (!isBlank)
                {
                    Label(row, "内容", StepTexts[step], 72f, 0f, 950f, rowH - 2f, 20, ink, TextAnchor.MiddleLeft);
                }
                else
                {
                    int fill = ticketFilled[blankIdx];
                    bool active = ticketActiveBlank == blankIdx;
                    if (active)
                    {
                        RoundBox(row, "选中框", 66f, 3f, 964f, rowH - 8f, new Color(0.96f, 0.66f, 0.18f), 8f);
                    }
                    Text txt;
                    if (fill < 0)
                        txt = Label(row, "空位", "第 " + (blankIdx + 1) + " 空 · 点这里填", 76f, 0f, 940f, rowH - 2f, 19, Hex("#B4530A"), TextAnchor.MiddleLeft, true);
                    else
                        txt = Label(row, "空位", TicketPoolText(fill), 76f, 0f, 940f, rowH - 2f, 20, Hex("#14532D"), TextAnchor.MiddleLeft, true);
                    rowImg.raycastTarget = true;
                    int b = blankIdx;
                    HookButton(rowImg, () => OnClickTicketBlank(b));
                    ticketBlankRects[blankIdx] = row;
                }
                bool rowOk = isBlank ? ticketFilled[blankIdx] >= 0 : true;
                Label(row, "执行", rowOk ? "√" : "□", 1050f, 0f, 54f, rowH - 2f, 21,
                    rowOk ? Hex("#15803D") : Hex("#9AA9B8"), TextAnchor.MiddleCenter, true);
            }

            // 签字栏
            Label(paper.transform, "签字", "操作人：张工（签字）   监护人：李工   日期：2026-12-29", 14f, 716f, 900f, 36f, 17, Hex("#4B6075"));
            Label(paper.transform, "签字状态", (ticketSigned ? "操作人已签字 " : "操作人未签字 ") + (ticketChecked ? "· 监护人已确认" : "· 监护人未确认"),
                760f, 716f, 400f, 36f, 17, ticketChecked ? Hex("#15803D") : Hex("#8A5A00"), TextAnchor.MiddleRight, true);

            // 右侧规则
            var rules = PanelBox(stageLayer, "规则卡", 1246f, ContentY + 12f, 644f, 96f, Panel);
            Label(rules.transform, "规则标题", "操作票规则", 20f, 8f, 400f, 38f, 24, Ink, TextAnchor.MiddleLeft, true);
            Label(rules.transform, "规则正文",
                "2 人一组 · 填票 → 检查 → 签字 → 提交",
                20f, 48f, 604f, 44f, 20, Muted, TextAnchor.UpperLeft, false, true);

            // 备选操作（两列大卡片，手机上也看得清）
            var pool = PanelBox(stageLayer, "备选卡", 1246f, ContentY + 116f, 644f, 460f, PanelHi);
            Label(pool.transform, "备选标题", "备选操作 · 拖进空位",
                20f, 6f, 600f, 40f, 24, Ink, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < ticketPoolOrder.Count; i++)
            {
                int id = ticketPoolOrder[i];
                int col = i % 2, rowIdx = i / 2;
                float x = 16f + col * 304f, y = 52f + rowIdx * 80f;
                Color bg = Hex("#1B3350");
                bool used = false;
                for (int b = 0; b < ticketFilled.Length; b++) if (ticketFilled[b] == id) used = true;
                var chip = RoundBox(pool.transform, "备选" + id, x, y, 296f, 74f, used ? Hex("#16352A") : bg, 12f);
                chip.raycastTarget = true;
                Label(chip.transform, "文字", TicketPoolText(id), 6f, 3f, 284f, 68f, 19, used ? Hex("#6FD39B") : Ink, TextAnchor.MiddleCenter, true, true);
                if (!used)
                {
                    Draggable(chip,
                        onBegin: p => { chip.transform.localScale = Vector3.one * 0.92f; },
                        onDrag: p => { },
                        onClick: p => OnClickTicketChip(id),
                        onEnd: p =>
                        {
                            chip.transform.localScale = Vector3.one;
                            OnDropTicketChip(id, p);
                        });
                }
            }

            // 底部按钮：填满后只点一下「签字确认并提交」就完成
            string btnLabel;
            Action btnAction;
            int blankTotal = StepBlanks.Length;
            if (FilledBlankCount() < blankTotal) { btnLabel = "还差 " + (blankTotal - FilledBlankCount()) + " 个空"; btnAction = () => Toast("点右侧备选操作直接填入", ToastKind.Warn, 2f); }
            else { btnLabel = "签字确认并提交 →"; btnAction = SubmitTicketAll; }
            var btn = TextButton(stageLayer, "提交按钮", "K3201/ui_next", btnLabel, 1246f, ContentY + 592f, 644f, 74f, FilledBlankCount() < blankTotal ? Hex("#3B4E63") : Good, btnAction);
            if (FilledBlankCount() == blankTotal) ticketGuideRt = btn.rectTransform;

            ticketTipText = Label(stageLayer, "提示", "", 1246f, ContentY + 674f, 644f, 44f, 19, Muted, TextAnchor.MiddleCenter);

            SetTask("完善操作票：点右侧备选操作直接填入（也可拖进空位）");
            if (FilledBlankCount() < blankTotal)
            {
                int b = ticketActiveBlank >= 0 ? ticketActiveBlank : FirstUnfilledBlank();
                if (b >= 0 && ticketBlankRects[b] != null) { Vector2 gp = PageOf(ticketBlankRects[b]); GuideAt(gp.x, gp.y - 4f, 40f); }
                else GuideOff();
            }
            else if (ticketGuideRt != null) GuideTo(ticketGuideRt, 12f);
            else GuideOff();
        }

        protected int FirstUnfilledBlank()
        {
            for (int i = 0; i < StepBlanks.Length; i++) if (ticketFilled[i] < 0) return i;
            return -1;
        }

        protected void OnClickTicketBlank(int blank)
        {
            if (ticketFilled[blank] >= 0)
            {
                Toast("这个空已填", ToastKind.Info, 1.4f);
                return;
            }
            ticketActiveBlank = blank;
            Sfx(SfxKind.Tick, 0.5f);
            RefreshStage();
        }

        protected void OnClickTicketChip(int id)
        {
            int blank = ticketActiveBlank >= 0 && ticketFilled[ticketActiveBlank] < 0 ? ticketActiveBlank : FirstUnfilledBlank();
            if (blank < 0) { Toast("操作票已经填满，点「签字确认并提交」", ToastKind.Info); return; }
            TryFillTicket(blank, id);
        }

        protected void OnDropTicketChip(int id, Vector2 p)
        {
            for (int b = 0; b < ticketBlankRects.Length; b++)
            {
                if (ticketBlankRects[b] == null) continue;
                if (!PageRect(ticketBlankRects[b]).Contains(p)) continue;
                if (ticketFilled[b] >= 0) { Toast("这个空已填", ToastKind.Info, 1.4f); return; }
                ticketActiveBlank = b;
                TryFillTicket(b, id);
                return;
            }
            Toast("拖到票面黄色空位里", ToastKind.Info, 1.6f);
        }

        protected void TryFillTicket(int blank, int id)
        {
            int correct = BlankCorrectId(blank);
            if (id != correct)
            {
                if (!TicketPoolIsCorrect(id))
                    ScoreBad("“" + TicketPoolText(id) + "”不在本任务操作票里");
                else
                    ScoreBad("第 " + (blank + 1) + " 空应填“" + TicketPoolText(correct).Replace("。", "") + "”");
                Shake(ticketBlankRects[blank]);
                return;
            }
            ticketFilled[blank] = id;
            ScoreGood();
            Sfx(SfxKind.Clack, 0.7f);
            Pop(ticketBlankRects[blank], 0.16f);
            ticketActiveBlank = FirstUnfilledBlank();
            Toast("第 " + (blank + 1) + " 空 ✓", ToastKind.Good, 1.4f);
            RefreshStage();
        }

        protected void SubmitTicketAll()
        {
            if (FilledBlankCount() < StepBlanks.Length) return;
            if (ticketSigned && ticketChecked) return;
            ticketSigned = true;
            ticketChecked = true;
            ScoreGood();
            Sfx(SfxKind.Win, 0.5f);
            Toast("操作票已签字确认，提交 ✓", ToastKind.Good, 1.6f);
            NextStageLater(0.9f);
        }

        // ============================================================ 阶段 2：选择工器具和仪器仪表

        protected RectTransform toolsGuideRt, toolsDropRt;
        protected RectTransform[] toolCardRects;

        // 工器具卡片排版（K31-02 多一样兆欧表，卡片压矮一些）
        protected virtual float ToolGridTop { get { return 108f; } }
        protected virtual float ToolRowPitch { get { return 238f; } }
        protected virtual float ToolCardH { get { return 222f; } }
        protected virtual float ToolIconBoxY { get { return 8f; } }
        protected virtual float ToolIconBoxH { get { return 132f; } }
        protected virtual float ToolIconY { get { return 12f; } }
        protected virtual float ToolIconH { get { return 124f; } }
        protected virtual float ToolNameY { get { return 148f; } }
        protected virtual float ToolNameH { get { return 50f; } }
        protected virtual int ToolNameSize { get { return 19; } }
        protected virtual float ToolCheckY { get { return 8f; } }
        protected virtual float ToolCheckSize { get { return 34f; } }

        protected void BuildTools()
        {
            if (toolCardRects == null || toolCardRects.Length != ToolCards.Length) toolCardRects = new RectTransform[ToolCards.Length];
            Array.Clear(toolCardRects, 0, toolCardRects.Length);
            toolsGuideRt = null;

            PanelBox(stageLayer, "工器具架", 30f, ContentY + 12f, 1370f, ContentH - 24f, Panel);
            Label(stageLayer, "架标题", "选齐 " + ToolNeedCount + " 样工器具", 54f, ContentY + 22f, 1100f, 34f, 21, Ink, TextAnchor.MiddleLeft, true);
            

            for (int i = 0; i < ToolCards.Length; i++)
            {
                int col = i % 4, row = i / 4;
                float x = 54f + col * 328f, y = ContentY + ToolGridTop + row * ToolRowPitch;
                bool picked = toolPicked[i];
                bool decoy = ToolCards[i].kind == 2;
                var card = PanelBox(stageLayer, "工具_" + i, x, y, 310f, ToolCardH, picked ? Hex("#163A2E") : Hex("#1A2C42"));
                card.raycastTarget = true;
                RoundBox(card.transform, "底图", 52f, ToolIconBoxY, 206f, ToolIconBoxH, Hex("#E8EDF2"), 12f);
                var ic = Pic(card.transform, "图", ToolCards[i].sprite, 58f, ToolIconY, 194f, ToolIconH);
                if (decoy) ic.color = new Color(1f, 1f, 1f, 0.62f);
                Label(card.transform, "名", ToolCards[i].name, 4f, ToolNameY, 302f, ToolNameH, ToolNameSize, picked ? Good : decoy ? Dim : Ink, TextAnchor.MiddleCenter, true, true);
                Pic(card.transform, "勾选", "K3201/ui_check", 266f, ToolCheckY, ToolCheckSize, ToolCheckSize).color = picked ? Good : new Color(1f, 1f, 1f, 0f);
                int idx = i;
                Draggable(card,
                    onBegin: p => { card.transform.localScale = Vector3.one * 0.93f; },
                    onDrag: p => { card.transform.localScale = Vector3.one * 0.93f; },
                    onClick: p => OnClickTool(idx),
                    onEnd: p =>
                    {
                        card.transform.localScale = Vector3.one;
                        if (toolsDropRt != null && PageRect(toolsDropRt).Contains(p)) OnClickTool(idx);
                        else Toast("拖到右边清单里", ToastKind.Info, 1.4f);
                    });
                toolCardRects[i] = card.rectTransform;
                if (!picked && !decoy && ToolCards[i].kind == 0 && i == 0 && toolsGuideRt == null) toolsGuideRt = card.rectTransform;
            }

            // 右侧清单
            var list = PanelBox(stageLayer, "清单", 1420f, ContentY + 12f, 470f, ContentH - 24f, PanelHi);
            toolsDropRt = list.rectTransform;
            Label(list.transform, "清单标题", "工具清单 · 点或拖到这里", 18f, 12f, 400f, 34f, 21, Ink, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < RequiredToolNames.Length; i++)
            {
                bool got = ToolPickedByName(RequiredToolNames[i]);
                float y = 56f + i * 54f;
                CircleBox(list.transform, "点" + i, 34f, y + 20f, 28f, got ? Good : Hex("#2A3B4F"));
                Label(list.transform, "项" + i, RequiredToolNames[i], 62f, y, 380f, 40f, 19, got ? Good : Muted, TextAnchor.MiddleLeft, got);
            }

            // 底部按钮
            bool complete = toolPickedCount == ToolNeedCount;
            var btn = TextButton(stageLayer, "确认按钮", "K3201/ui_next", complete ? "齐全 · 下一步 →" : "已选 " + toolPickedCount + "/" + ToolNeedCount,
                1420f, ContentY + ContentH - 100f, 470f, 76f, complete ? Good : Hex("#3B4E63"), OnClickToolsDone);
            if (complete) toolsGuideRt = btn.rectTransform;

            SetTask("选出 " + ToolNeedCount + " 样工器具（不要选干扰项）");
            if (toolsGuideRt != null) GuideTo(toolsGuideRt, 12f); else GuideOff();
        }

        protected bool ToolPickedByName(string n)
        {
            for (int i = 0; i < ToolCards.Length; i++)
                if (ToolCards[i].name == n) return toolPicked[i];
            return false;
        }

        protected void OnClickTool(int idx)
        {
            if (ToolCards[idx].kind == 2)
            {
                ScoreBad("“" + ToolCards[idx].name.Replace("（不需要）", "") + "”用不上");
                Shake(toolCardRects[idx]);
                return;
            }
            if (toolPicked[idx]) return;
            toolPicked[idx] = true;
            toolPickedCount++;
            ScoreGood();
            Sfx(SfxKind.Pop, 0.7f);
            Burst(toolCardRects[idx]);
            Toast("+ " + ToolCards[idx].name, ToastKind.Good, 1.2f);
            RefreshStage();
        }

        protected void OnClickToolsDone()
        {
            if (toolPickedCount < ToolNeedCount)
            {
                var missing = new List<string>();
                for (int i = 0; i < ToolCards.Length; i++)
                    if (ToolCards[i].kind != 2 && !toolPicked[i]) missing.Add(ToolCards[i].name);
                Toast("还缺 " + missing.Count + " 样：" + string.Join("、", missing.ToArray()), ToastKind.Warn, 2.2f);
                return;
            }
            ScoreGood();
            Toast("工器具齐全 ✓", ToastKind.Good, 1.6f);
            NextStageLater(0.8f);
        }

        // ============================================================ 阶段 3：穿戴劳保用品（沿用 K33-01 穿衣服玩法）

        protected const float RigS = 0.77f;
        protected static readonly Vector2 RigOrigin = new Vector2(300f, 200f);
        protected static readonly string[] RigBackParts = { "legFar", "torso", "armFar", "head" };
        protected static readonly float[,] RigBackRects = { { 0f, 385f, 112f, 564f }, { 30f, 117f, 159f, 350f }, { 18f, 287f, 44f, 263f }, { 37f, 0f, 131f, 158f } };
        protected static readonly string[] RigFrontParts = { "legNear", "armNear" };
        protected static readonly float[,] RigFrontRects = { { 12f, 397f, 166f, 581f }, { 50f, 161f, 139f, 393f } };

        protected const float FitLo = 0.40f, FitHi = 0.66f;   // 帽箍「合适」区间
        protected const float HelmetCx = 104f, HelmetCy = 33f, KnobCx = 176f, KnobCy = 56f;

        protected RectTransform ppeBehindRt, ppeHelmetRt, ppeNeedleRt, ppeKnobRt, ppeGhostRt, ppeGaugeRt;
        protected Text ppeGaugeText;
        protected Image ppeKnobImg, ppeGhost;
        protected readonly Image[] ppeCheckDots = new Image[3];
        protected readonly Dictionary<string, RectTransform> ppeCards = new Dictionary<string, RectTransform>();
        protected static readonly string[] PpeItemNames = { "安全帽（帽箍合适）", "绝缘手套", "绝缘鞋" };

        protected static Vector2 RigPt(float x, float y) => new Vector2(RigOrigin.x + x * RigS, RigOrigin.y + y * RigS);

        protected virtual void BuildPpe()
        {
            ppeCards.Clear();
            ppeGhost = null;
            ppeGhostRt = null;
            ppeHelmetRt = null;
            ppeKnobRt = null;
            ppeGaugeRt = null;

            // 站台阴影
            var floor = AtC(stageLayer, "站台", RigOrigin.x + 100f * RigS, RigOrigin.y + 1014f * RigS, 250f, 36f);
            ImageOf(floor, SpriteFactory.Ellipse(64, 16, new Color(0f, 0f, 0f, 0.38f)), Color.white);

            // 人物（后层 → 身后的手套 → 前层 → 身前的手套/安全帽/鞋）
            var figBack = At(stageLayer, "人物后层", RigOrigin.x, RigOrigin.y, 229f * RigS, 1018f * RigS);
            for (int i = 0; i < RigBackParts.Length; i++)
                Pic(figBack, RigBackParts[i], "WorkshopVisual/" + RigBackParts[i], RigBackRects[i, 0] * RigS, RigBackRects[i, 1] * RigS, RigBackRects[i, 2] * RigS, RigBackRects[i, 3] * RigS);
            ppeBehindRt = At(stageLayer, "身后用品", RigOrigin.x, RigOrigin.y, 229f * RigS, 1018f * RigS);
            var figFront = At(stageLayer, "人物前层", RigOrigin.x, RigOrigin.y, 229f * RigS, 1018f * RigS);
            for (int i = 0; i < RigFrontParts.Length; i++)
                Pic(figFront, RigFrontParts[i], "WorkshopVisual/" + RigFrontParts[i], RigFrontRects[i, 0] * RigS, RigFrontRects[i, 1] * RigS, RigFrontRects[i, 2] * RigS, RigFrontRects[i, 3] * RigS);

            // 用品架
            PanelBox(stageLayer, "用品架", 640f, ContentY + 8f, PageW - 640f - 30f, ContentH - 16f, Panel);
            Label(stageLayer, "架标题", "劳保用品架 · 拖到人物身上", 668f, ContentY + 18f, 900f, 34f, 22, Ink, TextAnchor.MiddleLeft, true);

            PpeCard("helmet", "安全帽", "ClimbPole/helmet_electric", 668f, ContentY + 70f);
            PpeCard("glasses", "墨镜（不需要）", "K3201/tool_sunglasses", 988f, ContentY + 70f);
            PpeCard("gloves", "绝缘手套", "ClimbPole/insulated_gloves", 668f, ContentY + 300f);
            PpeCard("shoes", "绝缘鞋", "ClimbPole/insulated_shoes", 668f, ContentY + 530f);
            PpeCard("sport", "运动鞋（不绝缘）", "K3201/tool_sportshoes", 988f, ContentY + 530f);

            // 右侧：穿戴检查 + 帽箍松紧表
            PanelBox(stageLayer, "检查单", 1340f, ContentY + 70f, 540f, 226f, PanelHi);
            Label(stageLayer, "检查单标题", "穿戴检查", 1364f, ContentY + 84f, 300f, 32f, 22, Ink, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < 3; i++)
            {
                float y = ContentY + 130f + i * 52f;
                ppeCheckDots[i] = CircleBox(stageLayer, "检查" + i, 1388f, y + 18f, 30f, Hex("#2A3B4F"));
                Label(stageLayer, "检查项" + i, PpeItemNames[i], 1416f, y, 440f, 36f, 21, Muted, TextAnchor.MiddleLeft);
            }

            ppeGaugeRt = PanelBox(stageLayer, "松紧表", 1340f, ContentY + 322f, 540f, 190f, PanelHi).rectTransform;
            Label(ppeGaugeRt, "松紧标题", "帽箍松紧", 24f, 14f, 300f, 32f, 22, Ink, TextAnchor.MiddleLeft, true);
            RoundBox(ppeGaugeRt, "松段", 30f, 74f, 480f * FitLo, 22f, Hex("#B8463E"), 8f);
            RoundBox(ppeGaugeRt, "合适段", 30f + 480f * FitLo, 74f, 480f * (FitHi - FitLo), 22f, Good, 8f);
            RoundBox(ppeGaugeRt, "紧段", 30f + 480f * FitHi, 74f, 480f * (1f - FitHi), 22f, Hex("#B8463E"), 8f);
            Label(ppeGaugeRt, "松", "太松", 30f, 100f, 150f, 24f, 17, Muted);
            Label(ppeGaugeRt, "合适", "合适", 30f + 480f * (FitLo + FitHi) * 0.5f - 75f, 100f, 150f, 24f, 17, Good, TextAnchor.MiddleCenter, true);
            Label(ppeGaugeRt, "紧", "太紧", 30f + 480f - 150f, 100f, 150f, 24f, 17, Muted, TextAnchor.MiddleRight);
            ppeNeedleRt = AtC(ppeGaugeRt, "松紧指针", 30f, 85f, 34f, 40f);
            ImageOf(ppeNeedleRt, Load("K3201/ui_enter"), Color.white);
            ppeGaugeText = Label(ppeGaugeRt, "松紧提示", "先戴上安全帽", 20f, 136f, 500f, 30f, 19, Warn, TextAnchor.MiddleCenter, true);
            ppeGaugeRt.gameObject.SetActive(ppeHelmetOn);

            if (ppeHelmetOn)
            {
                SpawnHelmet();
                if (ppeGlovesOn) SpawnGloves();
                if (ppeShoesOn) SpawnShoes();
                ApplyPpeFit();
            }

            RefreshPpe();
        }

        protected void PpeCard(string id, string name, string sprite, float x, float y)
        {
            var card = PanelBox(stageLayer, "用品_" + id, x, y, 300f, 204f, Hex("#1A2C42"));
            card.raycastTarget = true;
            RoundBox(card.transform, "底图", 30f, 6f, 240f, 150f, Hex("#E8EDF2"), 12f);
            Pic(card.transform, "图", sprite, 30f, 6f, 240f, 150f);
            Label(card.transform, "名", name, 0f, 158f, 300f, 36f, 21, Ink, TextAnchor.MiddleCenter, true);
            var rt = card.rectTransform;
            ppeCards[id] = rt;
            string key = id;
            Draggable(card,
                onBegin: p =>
                {
                    ppeGhostRt = AtC(fxLayer, "拖拽", p.x, p.y, 240f, 180f);
                    ppeGhost = Pic(ppeGhostRt, "图", sprite, 0f, 0f, 240f, 180f);
                    rt.localScale = new Vector3(0.94f, 0.94f, 1f);
                },
                onDrag: p => { if (ppeGhostRt != null) ppeGhostRt.anchoredPosition = new Vector2(p.x, -p.y); },
                onEnd: p =>
                {
                    if (ppeGhostRt != null) { ppeGhostRt.gameObject.SetActive(false); Destroy(ppeGhostRt.gameObject); ppeGhostRt = null; ppeGhost = null; }
                    rt.localScale = Vector3.one;
                    PpeDrop(key, p);
                });
        }

        protected static bool InRect(Vector2 p, float x, float y, float w, float h)
        {
            return p.x >= x && p.x <= x + w && p.y >= y && p.y <= y + h;
        }

        protected static bool InRig(Vector2 p, float x, float y, float w, float h)
        {
            Vector2 o = RigPt(x, y);
            return InRect(p, o.x, o.y, w * RigS, h * RigS);
        }

        protected void PpeInfo(string msg) { Toast(msg, ToastKind.Info, 1.8f); }

        protected void PpeDrop(string id, Vector2 p)
        {
            switch (id)
            {
                case "helmet":
                    if (ppeHelmetOn) { PpeInfo("安全帽戴好了"); return; }
                    if (!InRig(p, 10f, -70f, 220f, 250f)) { PpeInfo("拖到人物头上"); return; }
                    ppeHelmetOn = true;
                    if (ppeCards.ContainsKey("helmet")) ppeCards["helmet"].gameObject.SetActive(false);
                    ppeFit = 0f;
                    SpawnHelmet();
                    if (ppeGaugeRt != null) ppeGaugeRt.gameObject.SetActive(true);
                    ApplyPpeFit();
                    Pop(ppeHelmetRt, 0.22f);
                    Burst(ppeHelmetRt);
                    ScoreGood();
                    Sfx(SfxKind.Pop, 0.9f);
                    Toast("安全帽戴上了 · 转后脑旋钮调帽箍", ToastKind.Good, 2f);
                    RefreshPpe();
                    break;
                case "gloves":
                    if (ppeGlovesOn) { PpeInfo("手套戴好了"); return; }
                    if (!InRig(p, 8f, 430f, 200f, 150f)) { PpeInfo("拖到人物手上"); return; }
                    ppeGlovesOn = true;
                    if (ppeCards.ContainsKey("gloves")) ppeCards["gloves"].gameObject.SetActive(false);
                    var near = SpawnGloves();
                    if (near != null) { Pop(near, 0.3f); Burst(near); }
                    ScoreGood();
                    Sfx(SfxKind.Pop, 0.8f);
                    Toast("绝缘手套 ✓", ToastKind.Good, 1.6f);
                    RefreshPpe();
                    break;
                case "shoes":
                    if (ppeShoesOn) { PpeInfo("绝缘鞋穿好了"); return; }
                    if (!InRig(p, -10f, 860f, 210f, 160f)) { PpeInfo("拖到人物脚上"); return; }
                    ppeShoesOn = true;
                    if (ppeCards.ContainsKey("shoes")) ppeCards["shoes"].gameObject.SetActive(false);
                    var boot = SpawnShoes();
                    if (boot != null) { Pop(boot, 0.3f); Burst(boot); }
                    ScoreGood();
                    Sfx(SfxKind.Pop, 0.8f);
                    Toast("绝缘鞋 ✓", ToastKind.Good, 1.6f);
                    RefreshPpe();
                    break;
                case "sport":
                    if (InRig(p, -10f, 860f, 210f, 160f))
                    {
                        ScoreBad("运动鞋不绝缘，要穿绝缘鞋");
                        if (ppeCards.ContainsKey("sport")) Shake(ppeCards["sport"]);
                    }
                    else PpeInfo("运动鞋用不上");
                    break;
                case "glasses":
                    if (InRig(p, 10f, -70f, 220f, 250f))
                    {
                        ScoreBad("墨镜不能代替安全帽");
                        if (ppeCards.ContainsKey("glasses")) Shake(ppeCards["glasses"]);
                    }
                    else PpeInfo("墨镜用不上");
                    break;
            }
        }

        protected void SpawnHelmet()
        {
            if (ppeHelmetRt != null) return;
            Vector2 c = RigPt(HelmetCx, HelmetCy);
            ppeHelmetRt = AtC(stageLayer, "安全帽", c.x, c.y, 156f * RigS, 127f * RigS);
            Pic(ppeHelmetRt, "图", "ClimbPole/helmet_electric", 0f, 0f, 156f * RigS, 127f * RigS);

            Vector2 k = RigPt(KnobCx, KnobCy);
            ppeKnobRt = AtC(stageLayer, "帽箍旋钮", k.x, k.y, 100f, 100f);
            var knobHit = ImageOf(ppeKnobRt, spCircle, new Color(1f, 1f, 1f, 0.001f));
            knobHit.raycastTarget = true;
            ppeKnobImg = CircleBox(ppeKnobRt, "钮", 50f, 50f, 44f, Orange);
            Line(ppeKnobImg.transform, "槽", 11f, 22f, 33f, 22f, 5f, Hex("#8A4A08"));
            K31Drag drag = null;
            drag = Draggable(knobHit,
                onDrag: q =>
                {
                    if (ppeFitOk) return;
                    float dy = drag.Last.y - q.y;
                    if (Mathf.Abs(dy) > 0.01f) ppeFit = Mathf.Clamp01(ppeFit + dy / 230f);
                    ApplyPpeFit();
                },
                onEnd: q => { if (!ppeFitOk) PpeFitRelease(); },
                onClick: q => PpeKnobTap());
        }

        protected RectTransform SpawnGloves()
        {
            PpeGlove(ppeBehindRt, 30f, 506f, 190f, new Color(0.78f, 0.78f, 0.78f, 1f));
            return PpeGlove(stageLayer, 93f, 505f, 204f, Color.white);
        }

        protected RectTransform SpawnShoes()
        {
            Pic(stageLayer, "绝缘鞋_后", "ClimbPole/insulated_boot_side", RigPt(-4f, 818f).x, RigPt(-4f, 818f).y, 144f * RigS, 145f * RigS).color = new Color(0.8f, 0.8f, 0.8f, 1f);
            return Pic(stageLayer, "绝缘鞋_前", "ClimbPole/insulated_boot_side", RigPt(10f, 822f).x, RigPt(10f, 822f).y, 170f * RigS, 171f * RigS).rectTransform;
        }

        protected RectTransform PpeGlove(Transform parent, float cx, float cy, float height, Color tint)
        {
            bool rig = parent == ppeBehindRt;
            float px = rig ? cx * RigS : RigPt(cx, cy).x;
            float py = rig ? cy * RigS : RigPt(cx, cy).y;
            float w = height * 0.4936f * RigS, h = height * RigS;
            var rt = AtC(parent, "绝缘手套", px, py, w, h);
            var img = Pic(rt, "图", "ClimbPole/insulated_glove_single", 0f, 0f, w, h);
            img.color = tint;
            rt.localEulerAngles = new Vector3(0f, 0f, 180f);
            return rt;
        }

        protected void ApplyPpeFit()
        {
            if (ppeHelmetRt == null) return;
            Vector2 c = RigPt(HelmetCx, HelmetCy + (1f - ppeFit) * 2.5f);
            ppeHelmetRt.anchoredPosition = new Vector2(c.x, -c.y);
            float s = 1.02f - 0.02f * ppeFit;
            ppeHelmetRt.localScale = new Vector3(s, s, 1f);
            if (ppeKnobRt != null)
            {
                Vector2 k = RigPt(KnobCx, KnobCy + (1f - ppeFit) * 2.5f);
                ppeKnobRt.anchoredPosition = new Vector2(k.x, -k.y);
                if (ppeKnobImg != null) ppeKnobImg.rectTransform.localEulerAngles = new Vector3(0f, 0f, -ppeFit * 540f);
            }
            if (ppeNeedleRt != null)
                ppeNeedleRt.anchoredPosition = new Vector2(30f + 480f * ppeFit, -85f);
            if (ppeGaugeText != null)
            {
                bool ok = ppeFit >= FitLo && ppeFit <= FitHi;
                ppeGaugeText.text = ppeFitOk ? "帽箍合适 ✓" : ok ? "停在这，松手确认" : ppeFit < FitLo ? "太松：往上转" : "太紧：往回转";
                ppeGaugeText.color = ppeFitOk || ok ? Good : Warn;
            }
        }

        protected void PpeFitRelease()
        {
            Sfx(SfxKind.Tick, 0.6f);
            if (ppeFit >= FitLo && ppeFit <= FitHi) PpeFitDone();
            else
            {
                ScoreBad(ppeFit < FitLo ? "太松：帽子一低头就掉" : "太紧：夹头");
                if (ppeKnobRt != null) GuideTo(ppeKnobRt, 6f);
            }
        }

        protected void PpeKnobTap()
        {
            if (ppeFitOk || ppeKnobRt == null) return;
            ppeFit = ppeFit < FitLo ? Mathf.Min(ppeFit + 0.12f, (FitLo + FitHi) * 0.5f) : Mathf.Max(ppeFit - 0.12f, (FitLo + FitHi) * 0.5f);
            Sfx(SfxKind.Tick, 0.8f, 1f + ppeFit * 0.3f);
            ApplyPpeFit();
            if (ppeFit >= FitLo && ppeFit <= FitHi) PpeFitDone();
        }

        protected void PpeFitDone()
        {
            ppeFitOk = true;
            ApplyPpeFit();
            ScoreGood();
            Sfx(SfxKind.Clack, 0.6f);
            if (ppeKnobRt != null)
            {
                Burst(ppeKnobRt);
                FloatText(PageOf(ppeKnobRt).x, PageOf(ppeKnobRt).y - 40f, "咔哒", Good);
            }
            Toast("帽箍合适 ✓", ToastKind.Good, 1.6f);
            RefreshPpe();
        }

        protected void RefreshPpe()
        {
            for (int i = 0; i < 3; i++)
            {
                bool done = i == 0 ? ppeFitOk : i == 1 ? ppeGlovesOn : ppeShoesOn;
                if (ppeCheckDots[i] != null) ppeCheckDots[i].color = done ? Good : Hex("#2A3B4F");
                var lbl = stageLayer.Find("检查项" + i);
                if (lbl != null)
                {
                    var t = lbl.GetComponent<Text>();
                    if (t != null)
                    {
                        t.color = done ? Ink : Muted;
                        t.text = (done ? "✓ " : "") + PpeItemNames[i];
                    }
                }
            }
            string task = null;
            Transform guide = null;
            if (!ppeHelmetOn) { task = "拖安全帽到头上"; guide = ppeCards["helmet"]; }
            else if (!ppeFitOk) { task = "转后脑旋钮调帽箍，指针进绿区"; guide = ppeKnobRt; }
            else if (!ppeGlovesOn) { task = "拖手套到手上"; guide = ppeCards["gloves"]; }
            else if (!ppeShoesOn) { task = "拖绝缘鞋到脚上"; guide = ppeCards["shoes"]; }
            if (task != null) { SetTask(task); if (guide != null) GuideTo(guide, 12f); else GuideOff(); return; }
            GuideOff();
            SetTask("劳保用品穿戴齐全 ✓");
            if (!ppeDone)
            {
                ppeDone = true;
                NextStageLater(1.1f);
            }
        }

    }
}
