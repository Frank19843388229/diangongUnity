using System;
using UnityEngine;
using UnityEngine.UI;
using K31Shared;

namespace K3106
{
    public partial class K3106SendPowerLevel
    {
        // ============================================================ 阶段 5：倒闸操作安全措施（送电前核对检修安全措施在位）

        readonly bool[] measureChecked = new bool[3];
        RectTransform[] measureHotRects;

        void RefreshMeasureChecked() { }

        protected override void BuildMeasures()
        {
            measureChecked[0] = measureCheckFence;
            measureChecked[1] = measureCheckSigns;
            measureChecked[2] = measureCheckGround;
            measureHotRects = new RectTransform[3];

            // 左：201 进线柜 / 201-41 计量柜 / 49PT 柜 + 柜前围栏
            var room = PanelBox(stageLayer, "现场", 40f, ContentY + 12f, 1230f, 566f, Hex("#DCE4EC"));
            ImageOf(At(room.transform, "地面", 0f, 386f, 1230f, 180f), spRect, Hex("#B7C3CE"));
            Line(room.transform, "地面线", 0f, 386f, 1230f, 386f, 3f, Hex("#97A6B4"));
            for (int i = 0; i < 22; i++)
                RoundBox(room.transform, "警示" + i, 30f + i * 54f, 398f, 30f, 8f, i % 2 == 0 ? Hex("#F2C230") : Hex("#28323C"), 2f);

            DrawCabinet(room.transform, "201", 44f, 26f, 360f, 350f, "201 进线柜", "KYN28-12 · P01", true);
            DrawCabinet(room.transform, "201-41", 420f, 26f, 360f, 350f, "201-41 计量柜", "KYN28-12 · 计量", true);
            DrawCabinet(room.transform, "49PT", 796f, 26f, 360f, 350f, "49PT 柜", "KYN28-12 · PT", true);

            var fenceZone = At(room.transform, "围栏区", 46f, 420f, 1138f, 126f);
            for (int i = 0; i < 5; i++)
            {
                var seg = Pic(fenceZone, "围栏" + i, "K3201/ui_fence", 16f + i * 222f, 12f, 210f, 100f);
                seg.preserveAspect = false;
            }
            SignPlate(fenceZone, "止步牌", K31SignKind.HighVoltage, 474f, -34f, 176f, 108f);
            var fenceHit = ImageOf(At(room.transform, "检查_围栏", 46f, 396f, 1138f, 160f), spRect, new Color(1f, 1f, 1f, 0.001f));
            fenceHit.raycastTarget = true;
            HookButton(fenceHit, () => OnClickMeasureSpot(0));
            measureHotRects[0] = fenceHit.rectTransform;
            if (measureChecked[0]) CheckMark(fenceHit.rectTransform, 500f, 54f);

            // 下方左：211 出线开关 / 211-7 接地刀闸标示牌
            var card211 = PanelBox(stageLayer, "标示牌核对", 40f, ContentY + 590f, 606f, 190f, Hex("#E3EBF2"));
            card211.raycastTarget = true;
            HookButton(card211, () => OnClickMeasureSpot(1));
            Label(card211.transform, "标题", "211 出线开关 / 211-7 接地刀闸标示牌", 14f, 6f, 560f, 28f, 17, Hex("#334A60"), TextAnchor.MiddleLeft, true);
            Pic(card211.transform, "断路", "K3101/dev_breaker", 26f, 44f, 120f, 110f);
            SignPlate(card211.transform, "禁止合闸牌", K31SignKind.NoClose, 168f, 46f, 136f, 98f);
            SignPlate(card211.transform, "已接地牌", K31SignKind.Grounded, 318f, 46f, 136f, 98f);
            Label(card211.transform, "名", "211 开关：禁止合闸牌　211-7：已接地牌", 168f, 146f, 430f, 34f, 15, Hex("#334A60"), TextAnchor.MiddleLeft, true);
            measureHotRects[1] = card211.rectTransform;
            if (measureChecked[1]) CheckMark(card211.rectTransform, 534f, 10f);

            // 下方右：1# 变压器低压侧 1# 接地线
            var cardT = PanelBox(stageLayer, "接地线核对", 656f, ContentY + 590f, 614f, 190f, Hex("#E3EBF2"));
            cardT.raycastTarget = true;
            HookButton(cardT, () => OnClickMeasureSpot(2));
            Label(cardT.transform, "标题", "1# 变压器低压侧 1# 接地线", 14f, 6f, 560f, 28f, 17, Hex("#334A60"), TextAnchor.MiddleLeft, true);
            Pic(cardT.transform, "变压器", "K3101/dev_transformer", 36f, 38f, 148f, 142f);
            Pic(cardT.transform, "接地线", "K3201/tool_groundwire", 210f, 52f, 150f, 112f);
            Label(cardT.transform, "名", "接地线已挂在低压侧端子上", 372f, 88f, 226f, 56f, 15, Hex("#334A60"), TextAnchor.MiddleLeft, true);
            measureHotRects[2] = cardT.rectTransform;
            if (measureChecked[2]) CheckMark(cardT.rectTransform, 542f, 10f);

            // 右侧：核对清单
            var side = PanelBox(stageLayer, "措施侧栏", 1292f, ContentY + 12f, 594f, ContentH - 24f, Panel);
            Label(side.transform, "侧标题", "安全措施检查", 18f, 10f, 400f, 34f, 21, Ink, TextAnchor.MiddleLeft, true);
            Label(side.transform, "侧副题", "送电前核对检修安全措施在位", 18f, 44f, 540f, 28f, 16, Muted, TextAnchor.MiddleLeft);
            string[] items = { "围栏及“止步，高压危险”牌", "211 开关 / 211-7 标示牌", "1# 变压器低压侧接地线" };
            for (int i = 0; i < 3; i++)
            {
                float y = 96f + i * 64f;
                var row = RoundBox(side.transform, "项" + i, 18f, y, 558f, 54f, measureChecked[i] ? Hex("#163A2E") : Hex("#1B3350"), 10f);
                CircleBox(row.transform, "点", 28f, 27f, 26f, measureChecked[i] ? Good : Hex("#2A3B4F"));
                Label(row.transform, "字", (i + 1) + ". " + items[i], 56f, 0f, 490f, 54f, 17, measureChecked[i] ? Good : Ink, TextAnchor.MiddleLeft, measureChecked[i], true);
            }
            Label(side.transform, "要点", "逐项核对：围栏、标示牌、接地线均已按检修要求装设。", 18f, 304f, 558f, 60f, 16, Muted, TextAnchor.UpperLeft, false, true);

            bool allDone = measureChecked[0] && measureChecked[1] && measureChecked[2];
            var btn = TextButton(side.transform, "下一步", "K3201/ui_next",
                allDone ? "完成 · 下一步 →" : "还差 " + ((measureChecked[0] ? 0 : 1) + (measureChecked[1] ? 0 : 1) + (measureChecked[2] ? 0 : 1)) + " 项",
                12f, 660f, 570f, 72f, allDone ? Good : Hex("#3B4E63"), () =>
                {
                    if (allDone) { ScoreGood(); NextStageLater(0.6f); }
                    else Toast("还没核对完", ToastKind.Warn, 1.6f);
                });

            SetTask(allDone ? "安全措施核对完成 ✓" : "点现场 3 处逐一核对安全措施");
            if (allDone)
            {
                GuideTo(btn.rectTransform, 12f);
            }
            else
            {
                GuideOff();
                for (int i = 0; i < 3; i++)
                    if (!measureChecked[i] && measureHotRects[i] != null) { GuideTo(measureHotRects[i], 10f); break; }
            }
        }

        void CheckMark(RectTransform target, float x, float y)
        {
            var bg = RoundBox(target, "核对勾底", x, y, 42f, 42f, Good, 21f);
            Pic(bg.transform, "勾", "K3201/ui_check", 8f, 8f, 26f, 26f).color = Color.white;
        }

        protected void OnClickMeasureSpot(int idx)
        {
            if (measureChecked[idx]) return;
            measureChecked[idx] = true;
            if (idx == 0) measureCheckFence = true;
            else if (idx == 1) measureCheckSigns = true;
            else measureCheckGround = true;
            ScoreGood();
            Sfx(SfxKind.Clack, 0.6f);
            string msg = idx == 0 ? "围栏及“止步、高压危险”牌在位 ✓"
                : idx == 1 ? "211 开关“禁止合闸”牌、211-7“已接地”牌在位 ✓"
                : "1# 变压器低压侧 1# 接地线在位 ✓";
            Toast(msg, ToastKind.Good, 1.8f);
            RefreshStage();
        }

        // ============================================================ 阶段 7：送电倒闸现场状态推进

        protected override void ApplyStepState(int step)
        {
            switch (step)
            {
                case 0: transGrounded = false; break;
                case 1: sign401Ground = false; break;
                case 2: sign401NoClose = false; break;
                case 3: break;
                case 4: sign211Switch = false; break;
                case 5: fenceSet = false; signFenceHung = false; break;
                case 6: sign211Ground = false; break;
                case 7: ctrlPowerOn = true; break;
                case 8: storePowerOn = true; break;
                case 9: ground211Closed = false; break;
                case 10: break;
                case 11: out211Test = false; break;
                case 12: break;
                case 13: out211Closed = true; lamp211Lit = true; break;
                case 14: break;
                case 15: in401Test = false; break;
                case 16: break;
                case 17: in401Closed = true; break;
                case 18: break;
                case 19: out411Closed = true; break;
                case 20: break;
                case 21: cap410Closed = true; break;
            }
        }

        protected override void BuildOperateTray(Transform scene)
        {
            bool[] removed =
            {
                !transGrounded, !sign401Ground, !sign401NoClose,
                !sign211Switch, !fenceSet, !sign211Ground
            };
            string[] names =
            {
                "1# 接地线", "401 已接地牌", "401 禁止合闸牌",
                "211 禁止合闸牌", "围栏/止步牌", "211-7 已接地牌"
            };

            var tray = RoundBox(scene, "拆除物品托盘", 10f, 662f, 1492f, 132f, Hex("#1B2C3E"), 12f);
            Label(tray.transform, "托盘标题", "待拆除的安全措施", 14f, 4f, 600f, 24f, 14, Hex("#A9BDD2"), TextAnchor.MiddleLeft, true);

            const float chipW = 232f, chipH = 100f, gap = 8f;
            for (int i = 0; i < 6; i++)
            {
                float x = 12f + i * (chipW + gap);
                bool done = removed[i];
                var chip = RoundBox(tray.transform, "拆除项" + i, x, 26f, chipW, chipH, done ? Hex("#16352A") : Hex("#22323F"), 10f);
                if (i == 0)
                {
                    Pic(chip.transform, "图", "K3201/tool_groundwire", 74f, 4f, 84f, 60f);
                }
                else if (i == 1 || i == 5)
                {
                    SignPlate(chip.transform, "牌", K31SignKind.Grounded, (chipW - 116f) * 0.5f, 4f, 116f, 60f);
                }
                else if (i == 2 || i == 3)
                {
                    SignPlate(chip.transform, "牌", K31SignKind.NoClose, (chipW - 116f) * 0.5f, 4f, 116f, 60f);
                }
                else
                {
                    Pic(chip.transform, "图", "K3201/ui_fence", 30f, 8f, 172f, 52f);
                }
                string text = done ? names[i] + " 已拆 ✓" : names[i];
                Label(chip.transform, "名", text, 4f, 68f, chipW - 8f, 28f, 13, done ? Hex("#6FD39B") : Ink, TextAnchor.MiddleCenter, true, true);
            }
        }

        // ============================================================ 阶段 6：模拟倒闸操作（送电反序预演）

        static readonly string[] SendSimNames =
        {
            "401 手车摇至工作位", "确认 401 在工作位", "合上 401 进线开关", "确认 401 已合上",
            "合上 411 各出线开关", "确认 411 已合上", "投入 410 电容器组", "看 211 带电显示灯亮"
        };

        protected override string[] SimNames { get { return SendSimNames; } }

        protected override void ResetSimState()
        {
            simStep = 0;
            simCapOff = simOut411Off = simIn401Off = simIn401Test = true;
        }

        protected override void InitSimAngles()
        {
            for (int i = 0; i < simBladeAngles.Length; i++) simBladeAngles[i] = SimBladeOpenDeg;
            simLeverAngle = SimLeverTestDeg;
        }

        protected override string SimExpectKey(int step)
        {
            switch (step)
            {
                case 0: return "401Cart";
                case 1: return "401Pos";
                case 2: return "401Sw";
                case 3: return "401Chk";
                case 4: return "411Sw";
                case 5: return "411Chk";
                case 6: return "410";
                case 7: return "211Disp";
                default: return "";
            }
        }

        protected override string SimTargetName(int step)
        {
            switch (step)
            {
                case 0: return "401手车";
                case 1: return "401位置";
                case 2: return "401开关";
                case 3: return "401检查";
                case 4: return "411开关";
                case 5: return "411检查";
                case 6: return "410开关";
                case 7: return "211显示器";
                default: return null;
            }
        }

        protected override void ApplySimStep(int step)
        {
            switch (step)
            {
                case 0: simIn401Test = false; break;
                case 2: simIn401Off = false; break;
                case 4: simOut411Off = false; break;
                case 6: simCapOff = false; break;
            }
        }
    }
}
