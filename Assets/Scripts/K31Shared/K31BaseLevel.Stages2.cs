using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace K31Shared
{
    public abstract partial class K31BaseLevel
    {
        // ------------------------------------------------------------ 通用：设备柜体与拖拽虚影

        protected RectTransform dragGhostRt;
        protected Image dragGhostImg;

        protected RectTransform BeginGhost(string spriteKey, Vector2 p, float w, float h)
        {
            if (dragGhostRt != null) { dragGhostRt.gameObject.SetActive(false); Destroy(dragGhostRt.gameObject); }
            dragGhostRt = AtC(fxLayer, "拖拽虚影", p.x, p.y, w, h);
            dragGhostImg = Pic(dragGhostRt, "图", spriteKey, 0f, 0f, w, h);
            dragGhostImg.raycastTarget = false;
            return dragGhostRt;
        }

        protected void MoveGhost(Vector2 p)
        {
            if (dragGhostRt != null) dragGhostRt.anchoredPosition = new Vector2(p.x, -p.y);
        }

        protected void EndGhost()
        {
            if (dragGhostRt != null) { dragGhostRt.gameObject.SetActive(false); Destroy(dragGhostRt.gameObject); dragGhostRt = null; dragGhostImg = null; }
        }

        /// <summary>浅灰色高压开关柜（KYN28-12 / GCS 柜面风格）。</summary>
        protected RectTransform DrawCabinet(Transform p, string name, float x, float y, float w, float h, string title, string code, bool warnMark = false)
        {
            var rt = At(p, "柜_" + name, x, y, w, h);
            RoundBox(rt, "柜体", 0f, 0f, w, h, Hex("#D4DDE6"), 6f);
            RoundBox(rt, "柜门", 5f, 5f, w - 10f, h - 10f, Hex("#F0F4F8"), 4f);
            RoundBox(rt, "铭牌", 5f, 5f, w - 10f, 34f, Hex("#2B3A4A"), 3f);
            Label(rt, "铭牌名", title, 8f, 5f, w - 16f, 34f, title.Length > 6 ? 15 : 18, Color.white, TextAnchor.MiddleCenter, true);
            if (!string.IsNullOrEmpty(code))
                Label(rt, "柜号", code, 8f, 30f, w - 16f, 22f, 13, Hex("#54687C"), TextAnchor.MiddleCenter, true);
            // 上下门缝装饰
            Line(rt, "门缝", 10f, h * 0.56f, w - 10f, h * 0.56f, 2f, Hex("#B8C4D0"));
            if (warnMark)
            {
                var tri = AtC(rt, "警示", w * 0.5f, h - 46f, 44f, 40f);
                Pic(tri, "图", "K3201/ui_warn", 0f, 0f, 44f, 40f);
            }
            return rt;
        }

        /// <summary>柜面上的一个可操作器件（开关 / 指示灯 / 把手等）。</summary>
        protected Image DeviceBtn(Transform cabinet, string name, string text, float x, float y, float w, float h, Color bg, Color ink, Action onClick, int fontSize = 15)
        {
            var img = RoundBox(cabinet, name, x, y, w, h, bg, 8f);
            img.raycastTarget = true;
            Label(img.transform, "文字", text, 4f, 0f, w - 8f, h, fontSize, ink, TextAnchor.MiddleCenter, true, true);
            if (onClick != null) HookButton(img, onClick);
            return img;
        }

        // ============================================================ 阶段 5：倒闸操作安全措施

        protected RectTransform measureFenceZone, measureSignTarget, measureTableRect;
        protected RectTransform measureGuideRt;
        protected readonly RectTransform[] measureSpots = new RectTransform[5];
        protected readonly RectTransform[] measureTrayRects = new RectTransform[7];

        protected void BuildMeasures()
        {
            measureFenceZone = null;
            measureSignTarget = null;
            measureGuideRt = null;
            Array.Clear(measureSpots, 0, measureSpots.Length);
            Array.Clear(measureTrayRects, 0, measureTrayRects.Length);

            // 左：201 进线柜 / 201-41 计量柜 / 49PT 柜 + 柜前围栏区
            var room = PanelBox(stageLayer, "现场", 40f, ContentY + 12f, 1230f, 566f, Hex("#DCE4EC"));
            ImageOf(At(room.transform, "地面", 0f, 386f, 1230f, 180f), spRect, Hex("#B7C3CE"));
            Line(room.transform, "地面线", 0f, 386f, 1230f, 386f, 3f, Hex("#97A6B4"));
            // 警示线
            for (int i = 0; i < 22; i++)
                RoundBox(room.transform, "警示" + i, 30f + i * 54f, 398f, 30f, 8f, i % 2 == 0 ? Hex("#F2C230") : Hex("#28323C"), 2f);

            DrawCabinet(room.transform, "201", 44f, 26f, 360f, 350f, "201 进线柜", "KYN28-12 · P01", true);
            DrawCabinet(room.transform, "201-41", 420f, 26f, 360f, 350f, "201-41 计量柜", "KYN28-12 · 计量", true);
            DrawCabinet(room.transform, "49PT", 796f, 26f, 360f, 350f, "49PT 柜", "KYN28-12 · PT", true);

            // 围栏目标区
            measureFenceZone = At(room.transform, "围栏区", 46f, 420f, 1138f, 126f);
            if (!measureFencePlaced)
            {
                var zone = RoundBox(measureFenceZone, "区框", 0f, 0f, 1138f, 126f, new Color(0.96f, 0.66f, 0.18f, 0.22f), 12f);
                Label(measureFenceZone, "区提示", "把围栏拖到这里", 0f, 0f, 1138f, 126f, 20, Hex("#8A4A08"), TextAnchor.MiddleCenter, true);
            }
            else
            {
                for (int i = 0; i < 5; i++)
                {
                    var seg = Pic(measureFenceZone, "围栏" + i, "K3201/ui_fence", 16f + i * 222f, 12f, 210f, 100f);
                    seg.preserveAspect = false;
                }
                measureSignTarget = measureFenceZone;
                if (signFenceHung)
                {
                    SignPlate(measureFenceZone, "止步牌", K31SignKind.HighVoltage, 474f, -34f, 176f, 108f);
                }
                else
                {
                    Label(measureFenceZone, "挂牌提示", "把标示牌挂到围栏上", 300f, -30f, 540f, 40f, 17, Hex("#8A4A08"), TextAnchor.MiddleCenter, true);
                }
            }

            // 下方：工器具摆放台（5 个指定位置）
            measureTableRect = At(stageLayer, "摆放台", 40f, ContentY + 590f, 1230f, 190f);
            RoundBox(measureTableRect, "台面", 0f, 0f, 1230f, 190f, Hex("#E3EBF2"), 12f);
            Label(measureTableRect, "台标题", "5 样工器具 · 拖到对应位置", 14f, 6f, 700f, 28f, 17, Hex("#334A60"), TextAnchor.MiddleLeft, true);
            for (int i = 0; i < 5; i++)
            {
                float x = 14f + i * 240f;
                var spot = At(measureTableRect, "位置" + i, x, 42f, 232f, 136f);
                bool placed = measureToolsPlaced[i];
                RoundBox(spot, "框", 0f, 0f, 232f, 136f, placed ? Hex("#D8F3E4") : Hex("#F5F8FB"), 10f);
                if (placed)
                {
                    Pic(spot, "图", MeasureToolSprites[i], 64f, 8f, 104f, 86f);
                    Label(spot, "名", MeasureToolNames[i], 0f, 92f, 232f, 36f, 16, Hex("#14532D"), TextAnchor.MiddleCenter, true);
                }
                else
                {
                    var ghost = Pic(spot, "影子", MeasureToolSprites[i], 64f, 8f, 104f, 86f);
                    ghost.color = new Color(1f, 1f, 1f, 0.22f);
                    Label(spot, "位号", "位置 " + (i + 1), 0f, 92f, 232f, 36f, 16, Hex("#7C8FA3"), TextAnchor.MiddleCenter, true);
                }
                measureSpots[i] = spot;
            }

            // 右侧：安全措施清单 + 待装设物品
            var side = PanelBox(stageLayer, "措施侧栏", 1292f, ContentY + 12f, 594f, ContentH - 24f, Panel);
            Label(side.transform, "侧标题", "安全措施", 18f, 10f, 400f, 34f, 21, Ink, TextAnchor.MiddleLeft, true);
            string[] items = { "装设围栏", "挂“止步，高压危险”", "摆放 5 样工器具" };
            bool[] doneFlags = { measureFencePlaced, signFenceHung, MeasureToolPlacedCount() == 5 };
            for (int i = 0; i < 3; i++)
            {
                float y = 48f + i * 48f;
                CircleBox(side.transform, "点" + i, 30f, y + 17f, 28f, doneFlags[i] ? Good : Hex("#2A3B4F"));
                Label(side.transform, "项" + i, items[i], 54f, y - 4f, 530f, 42f, 16, doneFlags[i] ? Good : Muted, TextAnchor.MiddleLeft, true);
            }

            // 待装设物品
            var tray = PanelBox(side.transform, "物品栏", 12f, 200f, 570f, 448f, PanelHi);
            Label(tray.transform, "栏标题", "待装设物品 · 拖到左边", 14f, 8f, 540f, 30f, 18, Ink, TextAnchor.MiddleLeft, true);

            // 伸缩围栏
            if (!measureFencePlaced)
            {
                var fenceChip = RoundBox(tray.transform, "围栏芯片", 14f, 46f, 250f, 140f, Hex("#1A2C42"), 12f);
                fenceChip.raycastTarget = true;
                Pic(fenceChip.transform, "图", "K3201/ui_fence", 18f, 10f, 214f, 88f);
                Label(fenceChip.transform, "名", "伸缩围栏", 0f, 100f, 250f, 34f, 18, Ink, TextAnchor.MiddleCenter, true);
                measureTrayRects[0] = fenceChip.rectTransform;
                var chip = fenceChip;
                Draggable(fenceChip,
                    onBegin: p => { BeginGhost("K3201/ui_fence", p, 210f, 96f); chip.transform.localScale = Vector3.one * 0.94f; },
                    onDrag: MoveGhost,
                    onEnd: p =>
                    {
                        EndGhost();
                        chip.transform.localScale = Vector3.one;
                        var zone = measureFenceZone != null ? PageRect(measureFenceZone) : new Rect();
                        if (measureFenceZone != null && zone.Contains(p))
                        {
                            measureFencePlaced = true;
                            ScoreGood();
                            Sfx(SfxKind.Clack, 0.7f);
                            Toast("围栏 ✓", ToastKind.Good, 1.4f);
                            RefreshStage();
                        }
                        else Toast("拖到柜前高亮区", ToastKind.Info, 1.6f);
                    });
            }

            // 止步高压危险牌
            if (!signFenceHung)
            {
                var sign = RoundBox(tray.transform, "止步牌芯片", 286f, 46f, 268f, 140f, Hex("#1A2C42"), 12f);
                sign.raycastTarget = true;
                var plate = SignPlate(sign.transform, "牌", K31SignKind.HighVoltage, 66f, 12f, 136f, 84f);
                Label(sign.transform, "名", "止步，高压危险", 0f, 100f, 268f, 34f, 18, Ink, TextAnchor.MiddleCenter, true);
                measureTrayRects[1] = sign.rectTransform;
                var chip = sign;
                Draggable(sign,
                    onBegin: p => { BeginGhost("K3201/sign_noinside", p, 160f, 100f); chip.transform.localScale = Vector3.one * 0.94f; },
                    onDrag: MoveGhost,
                    onEnd: p =>
                    {
                        EndGhost();
                        chip.transform.localScale = Vector3.one;
                        if (!measureFencePlaced) { Toast("先装围栏", ToastKind.Warn, 1.6f); return; }
                        var zone = PageRect(measureSignTarget);
                        if (zone.Contains(p))
                        {
                            signFenceHung = true;
                            measureSignPlaced = true;
                            ScoreGood();
                            Sfx(SfxKind.Pop, 0.8f);
                            Toast("标示牌 ✓", ToastKind.Good, 1.4f);
                            RefreshStage();
                        }
                        else Toast("拖到围栏上", ToastKind.Info, 1.6f);
                    });
            }

            // 5 样工器具
            for (int i = 0; i < 5; i++)
            {
                if (measureToolsPlaced[i]) continue;
                int row = i / 3, col = i % 3;
                float x = 14f + col * 184f, y = 200f + row * 122f;
                var chip = RoundBox(tray.transform, "工具芯片" + i, x, y, 172f, 112f, Hex("#1A2C42"), 12f);
                chip.raycastTarget = true;
                Pic(chip.transform, "图", MeasureToolSprites[i], 44f, 4f, 84f, 66f);
                Label(chip.transform, "名", MeasureToolNames[i], 4f, 70f, 164f, 38f, 15, Ink, TextAnchor.MiddleCenter, true, true);
                measureTrayRects[2 + i] = chip.rectTransform;
                int idx = i;
                Draggable(chip,
                    onBegin: p => { BeginGhost(MeasureToolSprites[idx], p, 110f, 86f); chip.transform.localScale = Vector3.one * 0.94f; },
                    onDrag: MoveGhost,
                    onEnd: p =>
                    {
                        EndGhost();
                        chip.transform.localScale = Vector3.one;
                        for (int s = 0; s < 5; s++)
                        {
                            if (measureToolsPlaced[s]) continue;
                            if (!PageRect(measureSpots[s]).Contains(p)) continue;
                            if (s == idx)
                            {
                                measureToolsPlaced[idx] = true;
                                ScoreGood();
                                Sfx(SfxKind.Pop, 0.8f);
                                Toast(MeasureToolNames[idx] + " ✓", ToastKind.Good, 1.2f);
                                RefreshStage();
                            }
                            else
                            {
                                ScoreBad(MeasureToolNames[idx] + " 放错位置");
                                Shake(measureSpots[s]);
                            }
                            return;
                        }
                    });
            }

            // 下一步按钮
            bool allDone = measureFencePlaced && signFenceHung && MeasureToolPlacedCount() == 5;
            var btn = TextButton(side.transform, "下一步", "K3201/ui_next", allDone ? "完成 · 下一步 →" : "还差 " + (3 - ((doneFlags[0] ? 1 : 0) + (doneFlags[1] ? 1 : 0) + (MeasureToolPlacedCount() == 5 ? 1 : 0))) + " 项",
                12f, 660f, 570f, 72f, allDone ? Good : Hex("#3B4E63"), () =>
                {
                    if (allDone) { ScoreGood(); NextStageLater(0.6f); }
                    else Toast("还没完成", ToastKind.Warn, 1.6f);
                });
            if (allDone) measureGuideRt = btn.rectTransform;

            // 引导
            SetTask("装围栏 → 挂牌 → 摆工器具");
            if (!measureFencePlaced && measureTrayRects[0] != null) GuideTo(measureTrayRects[0], 12f);
            else if (!signFenceHung && measureTrayRects[1] != null) GuideTo(measureTrayRects[1], 12f);
            else if (MeasureToolPlacedCount() < 5) { for (int i = 0; i < 5; i++) if (!measureToolsPlaced[i] && measureTrayRects[2 + i] != null) { GuideTo(measureTrayRects[2 + i], 12f); break; } }
            else if (measureGuideRt != null) GuideTo(measureGuideRt, 12f);
            else GuideOff();
        }

        protected Rect PageRect(RectTransform rt)
        {
            if (rt == null) return new Rect(-1, -1, 0, 0);
            Vector2 c = PageOf(rt);
            return new Rect(c.x - rt.rect.width * 0.5f, c.y - rt.rect.height * 0.5f, rt.rect.width, rt.rect.height);
        }

        protected void TickMeasures(float dt) { }

        // ============================================================ 阶段 6：模拟倒闸操作（10/0.4kV 变配电模拟屏）

        protected RectTransform simGuideRt;

        protected static readonly string[] SimStepNames =
        {
            "退出 410 电容", "拉开 411", "确认 411 已拉开", "拉开 401",
            "确认 401 已拉开", "401 手车摇至试验", "确认 401 试验位", "看 211 带电显示灯亮"
        };

        protected void BuildSimulate()
        {
            // 模拟屏外框（仿视频里的白色模拟屏）
            var board = PanelBox(stageLayer, "模拟屏", 60f, ContentY + 12f, 1800f, ContentH - 24f, Hex("#EEF3F8"));
            ImageOf(At(board.transform, "屏头", 0f, 0f, 1800f, 62f), spRect, Hex("#2B4A6F"));
            Label(board.transform, "屏名", "10/0.4kV 变配电模拟屏", 24f, 4f, 560f, 56f, 26, Color.white, TextAnchor.MiddleLeft, true);
            Label(board.transform, "屏副", "按顺序预演", 640f, 12f, 1130f, 40f, 17, Hex("#D5E3F2"), TextAnchor.MiddleRight);

            // 母线与电源
            Line(board.transform, "母线", 150f, 200f, 1680f, 200f, 9f, Hex("#B83227"));
            Label(board.transform, "电源名", "10kV 电源", 120f, 150f, 200f, 34f, 19, Hex("#1E2D3C"), TextAnchor.MiddleCenter, true);
            Line(board.transform, "进线竖线", 220f, 200f, 220f, 316f, 6f, Hex("#B83227"));
            Label(board.transform, "受电", "受电", 130f, 320f, 180f, 30f, 16, Hex("#4B6075"), TextAnchor.MiddleCenter, true);

            // ---- 410 电容器组
            Line(board.transform, "410竖线", 420f, 200f, 420f, 316f, 6f, Hex("#B83227"));
            DeviceBtn(board.transform, "410开关", "QF\n410", 365f, 316f, 110f, 84f, simCapOff ? Hex("#2F8F5B") : Hex("#F2C230"), Hex("#1E2D3C"), () => OnClickSim("410"), 21);
            Label(board.transform, "410名", "410 电容器组", 340f, 406f, 160f, 30f, 18, Hex("#1E2D3C"), TextAnchor.MiddleCenter, true);
            Label(board.transform, "410态", simCapOff ? "已退出（分）" : "运行（合）", 340f, 438f, 160f, 28f, 15, simCapOff ? Hex("#1E6B3E") : Hex("#B45309"), TextAnchor.MiddleCenter, true);
            CircleBox(board.transform, "410灯", 420f, 482f, 22f, simCapOff ? Hex("#3FA66B") : Hex("#E04A3A"));

            // ---- 411 出线
            Line(board.transform, "411竖线", 780f, 200f, 780f, 316f, 6f, Hex("#B83227"));
            DeviceBtn(board.transform, "411开关", "QF\n411", 725f, 316f, 110f, 84f, simOut411Off ? Hex("#2F8F5B") : Hex("#F2C230"), Hex("#1E2D3C"), () => OnClickSim("411Sw"), 21);
            Label(board.transform, "411名", "411 出线开关", 700f, 406f, 160f, 30f, 18, Hex("#1E2D3C"), TextAnchor.MiddleCenter, true);
            Label(board.transform, "411态", simOut411Off ? "已拉开（分）" : "合闸", 700f, 438f, 160f, 28f, 15, simOut411Off ? Hex("#1E6B3E") : Hex("#B45309"), TextAnchor.MiddleCenter, true);
            DeviceBtn(board.transform, "411检查", "检查\n确已拉开", 716f, 474f, 128f, 56f, Hex("#DCE8F3"), Hex("#1E2D3C"), () => OnClickSim("411Chk"), 15);

            // ---- 401 进线
            Line(board.transform, "401竖线", 1180f, 200f, 1180f, 316f, 6f, Hex("#B83227"));
            DeviceBtn(board.transform, "401开关", "QF\n401", 1125f, 316f, 110f, 84f, simIn401Off ? Hex("#2F8F5B") : Hex("#F2C230"), Hex("#1E2D3C"), () => OnClickSim("401Sw"), 21);
            Label(board.transform, "401名", "401 进线开关", 1095f, 406f, 170f, 30f, 18, Hex("#1E2D3C"), TextAnchor.MiddleCenter, true);
            Label(board.transform, "401态", simIn401Off ? "已拉开（分）" : "合闸", 1095f, 438f, 170f, 28f, 15, simIn401Off ? Hex("#1E6B3E") : Hex("#B45309"), TextAnchor.MiddleCenter, true);
            DeviceBtn(board.transform, "401检查", "检查\n确已拉开", 1096f, 474f, 120f, 54f, Hex("#DCE8F3"), Hex("#1E2D3C"), () => OnClickSim("401Chk"), 14);
            DeviceBtn(board.transform, "401手车", simIn401Test ? "手车\n试验位置" : "手车\n工作位置", 1256f, 380f, 130f, 104f, simIn401Test ? Hex("#2F8F5B") : Hex("#7FB3E0"), simIn401Test ? Color.white : Hex("#12314F"), () => OnClickSim("401Cart"), 16);
            DeviceBtn(board.transform, "401位置", "检查\n试验位置", 1256f, 496f, 130f, 54f, Hex("#DCE8F3"), Hex("#1E2D3C"), () => OnClickSim("401Pos"), 14);

            // ---- 211 出线 / 带电显示器
            Line(board.transform, "211竖线", 1600f, 200f, 1600f, 316f, 6f, Hex("#B83227"));
            var disp = RoundBox(board.transform, "211显示器", 1526f, 316f, 152f, 96f, Hex("#1E2D3C"), 8f);
            disp.raycastTarget = true;
            HookButton(disp, () => OnClickSim("211Disp"));
            Label(disp.transform, "显示名", "211 带电显示器", 0f, 4f, 152f, 26f, 14, Hex("#D5E3F2"), TextAnchor.MiddleCenter, true);
            for (int i = 0; i < 3; i++)
            {
                CircleBox(disp.transform, "灯" + i, 32f + i * 44f, 54f, 26f, Hex("#3FA66B"));
                Label(disp.transform, "相" + i, "ABC".Substring(i, 1), 32f + i * 44f - 12f, 70f, 24f, 20f, 12, Color.white, TextAnchor.MiddleCenter, true);
            }
            Label(board.transform, "211名", "211 出线（1# 变压器）", 1480f, 418f, 240f, 30f, 18, Hex("#1E2D3C"), TextAnchor.MiddleCenter, true);
            Label(board.transform, "211态", "三相灯亮 → 有电", 1480f, 450f, 240f, 28f, 15, Hex("#1E6B3E"), TextAnchor.MiddleCenter, true);

            // 底部操作提示条
            var strip = PanelBox(board.transform, "操作条", 20f, 584f, 1760f, 140f, Hex("#1B3350"));
            bool done = simStep >= SimStepNames.Length;
            Label(strip.transform, "步数", done ? "模拟倒闸操作完成 ✓" : (simStep + 1) + " / " + SimStepNames.Length, 20f, 8f, 700f, 34f, 20, done ? Hex("#6FD39B") : Hex("#FFC44E"), TextAnchor.MiddleLeft, true);
            Label(strip.transform, "当前", done ? "模拟完成 ✓" : SimStepNames[simStep], 20f, 44f, 1720f, 46f, 26, Color.white, TextAnchor.MiddleLeft, true);
            if (done)
            {
                var go = TextButton(strip.transform, "下一步", "K3201/ui_next", "下一步 →", 1380f, 66f, 340f, 62f, Good, () => { ScoreGood(); NextStageLater(0.5f); });
                simGuideRt = go.rectTransform;
            }
            else
            {
                Label(strip.transform, "节奏", "唱票 → 复诵 → 确认 → 执行", 20f, 94f, 1000f, 32f, 17, Hex("#A9BDD2"));
                simGuideRt = SimTargetRect(simStep);
            }

            SetTask(done ? "模拟完成 ✓" : "模拟屏：" + SimStepNames[Mathf.Min(simStep, SimStepNames.Length - 1)]);
            if (simGuideRt != null) GuideTo(simGuideRt, 12f); else GuideOff();
        }

        protected RectTransform SimTargetRect(int step)
        {
            string key;
            switch (step)
            {
                case 0: key = "410开关"; break;
                case 1: key = "411开关"; break;
                case 2: key = "411检查"; break;
                case 3: key = "401开关"; break;
                case 4: key = "401检查"; break;
                case 5: key = "401手车"; break;
                case 6: key = "401位置"; break;
                case 7: key = "211显示器"; break;
                default: return null;
            }
            var t = stageLayer.Find(key);
            if (t != null) return t as RectTransform;
            return stageLayer.Find("模拟屏/" + key) as RectTransform;
        }

        protected void OnClickSim(string key)
        {
            if (simStep >= SimStepNames.Length) return;
            string expect;
            switch (simStep)
            {
                case 0: expect = "410"; break;
                case 1: expect = "411Sw"; break;
                case 2: expect = "411Chk"; break;
                case 3: expect = "401Sw"; break;
                case 4: expect = "401Chk"; break;
                case 5: expect = "401Cart"; break;
                case 6: expect = "401Pos"; break;
                case 7: expect = "211Disp"; break;
                default: expect = ""; break;
            }
            if (key != expect)
            {
                ScoreBad("点错了：应" + SimStepNames[simStep]);
                return;
            }
            switch (simStep)
            {
                case 0: simCapOff = true; break;
                case 1: simOut411Off = true; break;
                case 3: simIn401Off = true; break;
                case 5: simIn401Test = true; break;
            }
            simStep++;
            ScoreGood();
            Sfx(SfxKind.Clack, 0.65f);
            if (simStep >= SimStepNames.Length) { Sfx(SfxKind.Win, 0.5f); Toast("模拟完成 ✓", ToastKind.Good, 1.6f); }
            RefreshStage();
        }

        protected void TickSimulate(float dt) { }
    }
}
