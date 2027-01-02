using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using K31Shared;

namespace K32Shared
{
    public abstract partial class K32TransformerLevel
    {
        // ============================================================ 阶段 3：互检安全防护用品（两人互检）

        static readonly string[] PpeShortNames = { "安全帽带", "长发", "工作服", "绝缘手套", "绝缘靴", "护目镜" };
        protected readonly RectTransform[] ppeHotRects = new RectTransform[6];

        protected override void BuildPpe()
        {
            Array.Clear(ppeHotRects, 0, ppeHotRects.Length);

            // 左：户外互检现场
            var scene = PanelBox(stageLayer, "互检现场", 40f, ContentY + 12f, 1240f, ContentH - 24f, Hex("#DCE4EC"));
            ImageOf(At(scene.transform, "地面", 0f, 620f, 1240f, 168f), spRect, Hex("#B7C3CE"));
            Line(scene.transform, "地面线", 0f, 620f, 1240f, 620f, 3f, Hex("#93A2B1"));
            Label(scene.transform, "场景名", "互检现场 · 监护人与操作人两人互检", 14f, 6f, 700f, 28f, 16, Hex("#334A60"), TextAnchor.MiddleLeft, true);

            DrawWorkerFigure(scene.transform, "监护人", 250f, 86f, 0.60f, true);
            Label(scene.transform, "监护人名牌", "监护人 · 李工（互检人）", 110f, 716f, 320f, 32f, 19, Hex("#1E2D3C"), TextAnchor.MiddleCenter, true);

            DrawWorkerFigure(scene.transform, "操作人", 600f, 86f, 0.62f, false);
            Label(scene.transform, "操作人名牌", "操作人 · 张工（被检人）", 520f, 730f, 300f, 32f, 19, Hex("#1E2D3C"), TextAnchor.MiddleCenter, true);

            // 墙上提示牌
            var poster = PanelBox(scene.transform, "提示牌", 1000f, 70f, 212f, 270f, Hex("#F4F8FB"));
            Label(poster.transform, "牌题", "两 人 互 检", 0f, 14f, 212f, 34f, 22, Hex("#1E4E8C"), TextAnchor.MiddleCenter, true);
            Label(poster.transform, "牌文", "安全帽 · 长发\n工作服 · 手套\n绝缘靴 · 护目镜\n\n缺一不可\n互检不合格不得作业", 14f, 58f, 184f, 196f, 16, Hex("#334A60"), TextAnchor.UpperCenter, false, true);

            // 操作人身上的 6 个互检点（号码牌 + 指引线，均可点击）
            float[] bx = { 790f, 800f, 800f, 800f, 800f, 530f };
            float[] by = { 120f, 220f, 330f, 450f, 610f, 135f };
            float[] tx = { 700f, 720f, 700f, 740f, 700f, 662f };
            float[] ty = { 120f, 175f, 300f, 430f, 665f, 130f };
            for (int i = 0; i < 6; i++)
            {
                Line(scene.transform, "指引线" + i, bx[i], by[i], tx[i], ty[i], 3f, Hex("#4B6075"));
                var dot = CircleBox(scene.transform, "互检点" + i, bx[i], by[i], 52f, ppeChecks[i] ? Good : Accent);
                dot.raycastTarget = true;
                Label(dot.transform, "序号", (i + 1).ToString(), 0f, 0f, 52f, 52f, 24, Color.white, TextAnchor.MiddleCenter, true);
                int idx = i;
                HookButton(dot, () => OnClickPpeSpot(idx));
                ppeHotRects[i] = dot.rectTransform;
                if (i == 5)
                    Label(scene.transform, "点标签" + i, PpeShortNames[i], bx[i] - 168f, by[i] - 16f, 148f, 32f, 17, Hex("#1E2D3C"), TextAnchor.MiddleRight, true);
                else
                    Label(scene.transform, "点标签" + i, PpeShortNames[i], bx[i] + 32f, by[i] - 16f, 130f, 32f, 17, Hex("#1E2D3C"), TextAnchor.MiddleLeft, true);
            }

            // 右：互检清单
            var side = PanelBox(stageLayer, "互检清单", 1300f, ContentY + 12f, 580f, ContentH - 24f, Panel);
            Label(side.transform, "标题", "互检清单", 20f, 12f, 300f, 36f, 24, Ink, TextAnchor.MiddleLeft, true);
            Label(side.transform, "进度", "已互检 " + ppeCheckCount + "/6", 340f, 14f, 220f, 32f, 19, ppeCheckCount >= 6 ? Good : Warn, TextAnchor.MiddleRight, true);
            Label(side.transform, "副题", "逐项检查操作人张工的防护用品", 20f, 50f, 540f, 28f, 16, Muted, TextAnchor.MiddleLeft);
            for (int i = 0; i < 6; i++)
            {
                float y = 88f + i * 88f;
                var row = RoundBox(side.transform, "互检项" + i, 16f, y, 548f, 78f, ppeChecks[i] ? Hex("#163A2E") : Hex("#1B3350"), 10f);
                row.raycastTarget = true;
                CircleBox(row.transform, "序号底", 34f, 39f, 36f, ppeChecks[i] ? Good : Accent);
                Label(row.transform, "序号", (i + 1).ToString(), 16f, 21f, 36f, 36f, 20, Color.white, TextAnchor.MiddleCenter, true);
                Label(row.transform, "项名", PpeItemNames[i], 64f, 6f, 470f, 32f, 19, ppeChecks[i] ? Good : Ink, TextAnchor.MiddleLeft, true);
                Label(row.transform, "说明", PpeItemNotes[i], 64f, 38f, 470f, 30f, 14, ppeChecks[i] ? Hex("#A7E3C0") : Muted, TextAnchor.MiddleLeft);
                int idx = i;
                HookButton(row, () => OnClickPpeSpot(idx));
            }
            Label(side.transform, "注意", "注意：互检发现缺绝缘手套、绝缘靴或防护眼镜，不得进入现场作业。", 20f, 644f, 540f, 60f, 16, Warn, TextAnchor.UpperLeft, false, true);

            int next = FirstUninspectedPpe();
            if (next < 0)
            {
                SetTask("互检合格 ✓ 安全防护用品穿戴齐全");
                GuideOff();
            }
            else
            {
                SetTask("两人互检：点高亮项检查「" + PpeItemNames[next] + "」");
                GuideTo(ppeHotRects[next], 10f);
            }
        }

        int FirstUninspectedPpe()
        {
            for (int i = 0; i < ppeChecks.Length; i++) if (!ppeChecks[i]) return i;
            return -1;
        }

        void OnClickPpeSpot(int idx)
        {
            if (ppeChecks[idx])
            {
                Toast("「" + PpeItemNames[idx] + "」已互检 ✓", ToastKind.Info, 1.4f);
                return;
            }
            ppeChecks[idx] = true;
            ppeCheckCount++;
            ScoreGood();
            Sfx(SfxKind.Pop, 0.75f);
            if (ppeHotRects[idx] != null) Pop(ppeHotRects[idx], 0.24f);
            if (ppeCheckCount >= PpeItemNames.Length)
            {
                ppeDone = true;
                Sfx(SfxKind.Win, 0.5f);
                Toast("互检合格 ✓ 安全防护用品穿戴齐全，可以进入现场", ToastKind.Good, 2.4f);
                NextStageLater(1.2f);
            }
            else
            {
                Toast("互检 ✓ " + PpeItemNames[idx] + "：" + PpeItemNotes[idx], ToastKind.Good, 2.2f);
            }
            RefreshStage();
        }

        // ============================================================ 阶段 5：倒闸操作安全措施（伸压缩围栏 + 两块标示牌）

        protected override void BuildMeasures()
        {
            measureFenceZone = null;
            measureSignTarget = null;
            measureWorkSignTarget = null;
            measureGuideRt = null;
            Array.Clear(measureSpots, 0, measureSpots.Length);
            Array.Clear(measureTrayRects, 0, measureTrayRects.Length);

            // 左：10kV 柱上 2# 变压器台区 + 0.4kV 低压综合配电箱 + 围栏区
            var room = PanelBox(stageLayer, "现场", 40f, ContentY + 12f, 1230f, ContentH - 24f, Hex("#DCE4EC"));
            ImageOf(At(room.transform, "地面", 0f, 566f, 1230f, 222f), spRect, Hex("#B7C3CE"));
            Line(room.transform, "地面线", 0f, 566f, 1230f, 566f, 3f, Hex("#97A6B4"));
            for (int i = 0; i < 22; i++)
                RoundBox(room.transform, "警示" + i, 30f + i * 54f, 578f, 30f, 8f, i % 2 == 0 ? Hex("#F2C230") : Hex("#28323C"), 2f);
            Label(room.transform, "场景名", "10kV 柱上 2# 变压器台区", 14f, 4f, 500f, 26f, 15, Hex("#334A60"), TextAnchor.MiddleLeft, true);

            // 电杆 + 横担 + 跌落式熔断器 + 柱上变压器
            Pic(room.transform, "电杆", "ClimbPole/pole_cement", 140f, 14f, 112f, 352f);
            Line(room.transform, "横担", 70f, 92f, 360f, 92f, 10f, Hex("#4A5A6A"));
            Pic(room.transform, "跌落式熔断器A", "ClimbPole/fall_arrester", 58f, 30f, 96f, 58f);
            Pic(room.transform, "跌落式熔断器B", "ClimbPole/fall_arrester", 272f, 30f, 96f, 58f);
            Pic(room.transform, "变压器", "K3101/dev_transformer", 170f, 146f, 200f, 184f);
            Label(room.transform, "台区名", "10kV 柱上 2# 变压器", 126f, 328f, 260f, 26f, 15, Hex("#1E2D3C"), TextAnchor.MiddleCenter, true);

            // 0.4kV 低压综合配电箱（视频：一个箱体三扇门 401-2 / 411 / 410）
            RectTransform[] lvDoors;
            DrawLvBox(room.transform, 720f, 120f, 460f, 260f, out lvDoors);
            Label(room.transform, "箱名", "0.4kV 低压综合配电箱", 720f, 88f, 460f, 26f, 15, Hex("#334A60"), TextAnchor.MiddleLeft, true);
            var meter = RoundBox(lvDoors[0], "计量表", 30f, 44f, 88f, 96f, Hex("#22323F"), 6f);
            Label(meter.transform, "字", "低压\n计量", 0f, 0f, 88f, 96f, 14, Color.white, TextAnchor.MiddleCenter, true, true);
            var tag401 = RoundBox(lvDoors[1], "标401", 14f, 14f, 120f, 28f, Hex("#22323F"), 6f);
            Label(tag401.transform, "字", "401-2", 0f, 0f, 120f, 28f, 16, Color.white, TextAnchor.MiddleCenter, true);
            Pic(lvDoors[1], "图", "K3101/dev_breaker", 46f, 56f, 50f, 50f);
            var tag411 = RoundBox(lvDoors[1], "标411", 14f, 164f, 120f, 26f, Hex("#22323F"), 6f);
            Label(tag411.transform, "字", "411", 0f, 0f, 120f, 26f, 15, Color.white, TextAnchor.MiddleCenter, true);
            var tag410 = RoundBox(lvDoors[2], "标410", 14f, 14f, 120f, 28f, Hex("#22323F"), 6f);
            Label(tag410.transform, "字", "410", 0f, 0f, 120f, 28f, 16, Color.white, TextAnchor.MiddleCenter, true);
            Pic(lvDoors[2], "图", "K3201/equip_capacitor", 46f, 56f, 50f, 50f);
            float dw = (460f - 32f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                Pic(lvDoors[i], "警示", "K3201/ui_warn", dw * 0.5f - 14f, 204f, 28f, 26f);
                Label(lvDoors[i], "警示字", "有电危险", 0f, 230f, dw, 18f, 11, Hex("#B83227"), TextAnchor.MiddleCenter, true);
            }

            // 围栏目标区（工作区域）+ “在此工作”牌出入口
            measureFenceZone = At(room.transform, "围栏区", 46f, 624f, 1000f, 126f);
            if (!measureFencePlaced)
            {
                var zone = RoundBox(measureFenceZone, "区框", 0f, 0f, 1000f, 126f, new Color(0.96f, 0.66f, 0.18f, 0.22f), 12f);
                Label(measureFenceZone, "区提示", "把伸缩围栏拖到这里（围住柱上变压器工作区域）", 0f, 0f, 1000f, 126f, 20, Hex("#8A4A08"), TextAnchor.MiddleCenter, true);
            }
            else
            {
                for (int i = 0; i < 5; i++)
                {
                    var seg = Pic(measureFenceZone, "围栏" + i, "K3201/ui_fence", 16f + i * 196f, 12f, 186f, 100f);
                    seg.preserveAspect = false;
                }
                measureSignTarget = measureFenceZone;
                if (signFenceHung)
                    SignPlate(measureFenceZone, "止步牌", K31SignKind.HighVoltage, 120f, -32f, 176f, 108f);
                else
                    Label(measureFenceZone, "挂牌提示", "把“止步，高压危险”牌挂到围栏上", 280f, -32f, 540f, 40f, 17, Hex("#8A4A08"), TextAnchor.MiddleCenter, true);
            }

            // “在此工作”牌目标区（围栏出入口处）
            if (measureFencePlaced)
            {
                measureWorkSignTarget = At(room.transform, "在此工作目标", 1054f, 624f, 180f, 126f);
                if (!measureWorkSignPlaced)
                {
                    RoundBox(measureWorkSignTarget, "框", 0f, 0f, 180f, 126f, new Color(0.13f, 0.65f, 0.35f, 0.18f), 12f);
                    Label(measureWorkSignTarget, "提示", "围栏出入口\n挂“在此工作”牌", 0f, 0f, 180f, 126f, 16, Hex("#15803D"), TextAnchor.MiddleCenter, true, true);
                }
                else
                {
                    SignPlate(measureWorkSignTarget, "在此工作牌", K31SignKind.WorkHere, 10f, 12f, 160f, 102f);
                }
            }

            // 右侧：安全措施清单 + 待装设物品
            var side = PanelBox(stageLayer, "措施侧栏", 1292f, ContentY + 12f, 594f, ContentH - 24f, Panel);
            Label(side.transform, "侧标题", "安全措施", 18f, 10f, 400f, 34f, 21, Ink, TextAnchor.MiddleLeft, true);
            string[] items = { "装设伸缩围栏（围住工作区域）", "挂“止步，高压危险”标示牌", "围栏出入口挂“在此工作”牌" };
            bool[] doneFlags = { measureFencePlaced, signFenceHung, measureWorkSignPlaced };
            for (int i = 0; i < 3; i++)
            {
                float y = 48f + i * 50f;
                CircleBox(side.transform, "点" + i, 30f, y + 17f, 28f, doneFlags[i] ? Good : Hex("#2A3B4F"));
                Label(side.transform, "项" + i, items[i], 54f, y - 4f, 530f, 42f, 16, doneFlags[i] ? Good : Muted, TextAnchor.MiddleLeft, true, true);
            }

            var tray = PanelBox(side.transform, "物品栏", 12f, 208f, 570f, 440f, PanelHi);
            Label(tray.transform, "栏标题", "待装设物品 · 拖到左边对应位置", 14f, 8f, 540f, 30f, 18, Ink, TextAnchor.MiddleLeft, true);

            // 伸缩围栏
            if (!measureFencePlaced)
            {
                var fenceChip = RoundBox(tray.transform, "围栏芯片", 14f, 46f, 260f, 146f, Hex("#1A2C42"), 12f);
                fenceChip.raycastTarget = true;
                Pic(fenceChip.transform, "图", "K3201/ui_fence", 22f, 12f, 216f, 86f);
                Label(fenceChip.transform, "名", "伸缩围栏", 0f, 102f, 260f, 34f, 18, Ink, TextAnchor.MiddleCenter, true);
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
                            fenceSet = true;
                            ScoreGood();
                            Sfx(SfxKind.Clack, 0.7f);
                            Toast("伸缩围栏已装设 ✓", ToastKind.Good, 1.4f);
                            RefreshStage();
                        }
                        else Toast("拖到电杆工作区的橙色区域", ToastKind.Info, 1.6f);
                    });
            }

            // 止步，高压危险
            if (!signFenceHung)
            {
                var sign = RoundBox(tray.transform, "止步牌芯片", 288f, 46f, 268f, 146f, Hex("#1A2C42"), 12f);
                sign.raycastTarget = true;
                SignPlate(sign.transform, "牌", K31SignKind.HighVoltage, 74f, 12f, 120f, 82f);
                Label(sign.transform, "名", "止步，高压危险", 0f, 102f, 268f, 34f, 18, Ink, TextAnchor.MiddleCenter, true);
                measureTrayRects[1] = sign.rectTransform;
                var chip = sign;
                Draggable(sign,
                    onBegin: p => { BeginGhost("K3201/sign_noinside", p, 160f, 100f); chip.transform.localScale = Vector3.one * 0.94f; },
                    onDrag: MoveGhost,
                    onEnd: p =>
                    {
                        EndGhost();
                        chip.transform.localScale = Vector3.one;
                        if (!measureFencePlaced) { Toast("先装设伸缩围栏", ToastKind.Warn, 1.6f); return; }
                        var zone = PageRect(measureSignTarget);
                        if (measureSignTarget != null && zone.Contains(p))
                        {
                            signFenceHung = true;
                            measureSignPlaced = true;
                            ScoreGood();
                            Sfx(SfxKind.Pop, 0.8f);
                            Toast("“止步，高压危险”牌 ✓", ToastKind.Good, 1.4f);
                            RefreshStage();
                        }
                        else Toast("把牌拖到围栏上", ToastKind.Info, 1.6f);
                    });
            }

            // 在此工作
            if (!measureWorkSignPlaced)
            {
                var work = RoundBox(tray.transform, "在此工作芯片", 14f, 214f, 268f, 146f, Hex("#1A2C42"), 12f);
                work.raycastTarget = true;
                SignPlate(work.transform, "牌", K31SignKind.WorkHere, 74f, 12f, 120f, 82f);
                Label(work.transform, "名", "在此工作", 0f, 102f, 268f, 34f, 18, Ink, TextAnchor.MiddleCenter, true);
                measureTrayRects[2] = work.rectTransform;
                var chip = work;
                Draggable(work,
                    onBegin: p => { BeginGhost("K3201/sign_noinside", p, 160f, 100f); chip.transform.localScale = Vector3.one * 0.94f; },
                    onDrag: MoveGhost,
                    onEnd: p =>
                    {
                        EndGhost();
                        chip.transform.localScale = Vector3.one;
                        if (!measureFencePlaced) { Toast("先装设伸缩围栏", ToastKind.Warn, 1.6f); return; }
                        if (!measureSignPlaced) { Toast("先挂“止步，高压危险”牌", ToastKind.Warn, 1.6f); return; }
                        if (measureWorkSignTarget != null && PageRect(measureWorkSignTarget).Contains(p))
                        {
                            measureWorkSignPlaced = true;
                            ScoreGood();
                            Sfx(SfxKind.Pop, 0.8f);
                            Toast("“在此工作”牌 ✓", ToastKind.Good, 1.4f);
                            RefreshStage();
                        }
                        else Toast("拖到围栏出入口绿色区域", ToastKind.Info, 1.6f);
                    });
            }

            bool allDone = measureFencePlaced && signFenceHung && measureWorkSignPlaced;
            int remain = (measureFencePlaced ? 0 : 1) + (signFenceHung ? 0 : 1) + (measureWorkSignPlaced ? 0 : 1);
            var btn = TextButton(side.transform, "下一步", "K3201/ui_next", allDone ? "完成 · 下一步 →" : "还差 " + remain + " 项",
                12f, 660f, 570f, 72f, allDone ? Good : Hex("#3B4E63"), () =>
                {
                    if (allDone) { ScoreGood(); NextStageLater(0.6f); }
                    else Toast("还没完成", ToastKind.Warn, 1.6f);
                });
            if (allDone) measureGuideRt = btn.rectTransform;

            SetTask(allDone ? "安全措施设置完成 ✓" : "装伸缩围栏 → 挂“止步，高压危险” → 挂“在此工作”");
            if (!measureFencePlaced && measureTrayRects[0] != null) GuideTo(measureTrayRects[0], 12f);
            else if (!signFenceHung && measureTrayRects[1] != null) GuideTo(measureTrayRects[1], 12f);
            else if (!measureWorkSignPlaced && measureTrayRects[2] != null) GuideTo(measureTrayRects[2], 12f);
            else if (measureGuideRt != null) GuideTo(measureGuideRt, 12f);
            else GuideOff();
        }

        // ============================================================ 阶段 6：模拟倒闸操作（10kV 柱上 2# 变压器模拟屏）

        protected readonly Dictionary<string, RectTransform> simRects = new Dictionary<string, RectTransform>();

        protected override void ResetSimState()
        {
            simStep = 0;
            simFuseA = simFuseB = simFuseC = InitialFuseClosed;
            simCapOn = InitialCap410On;
            simOut411Closed = InitialOut411Closed;
            simIn401Closed = InitialIn401Closed;
            simTubeFixed = simFuseChecked = simIn401Checked = simOut411Checked = simTransChecked = false;
            simFenceRemoved = false;
            simWire401Removed = simSign401Ground = simSign401NoClose = false;
            simWireFuseRemoved = simPoleSignGround = simPoleSignNoClose = false;
        }

        /// <summary>模拟屏卡片；toggle=true 时点击按当前状态发 “+（合）/ -（分）” 意图，其余直接发 key。</summary>
        RectTransform SimTile(Transform p, string key, string title, string sub, float x, float y, float w, float h, Color subCol,
            string art = null, bool clickable = true, bool toggle = false)
        {
            var card = RoundBox(p, "模拟_" + key, x, y, w, h, Hex("#22323F"), 10f);
            card.raycastTarget = clickable;
            bool hasArt = !string.IsNullOrEmpty(art);
            Label(card.transform, "标题", title, 4f, 6f, w - 8f, 30f, 15, Color.white, TextAnchor.MiddleCenter, true, true);
            if (hasArt)
                Pic(card.transform, "图", art, (w - 90f) * 0.5f, 34f, 90f, Mathf.Max(40f, h - 102f));
            Label(card.transform, "状态", sub, 4f, h - 44f, w - 8f, 40f, 14, subCol, TextAnchor.MiddleCenter, true, true);
            if (clickable)
            {
                string k = key;
                bool tg = toggle;
                HookButton(card, () => OnSimClick(tg ? SimToggleKey(k) : k));
            }
            simRects[key] = card.rectTransform;
            return card.rectTransform;
        }

        static string SimBaseKey(string expectKey)
        {
            if (expectKey.EndsWith("+") || expectKey.EndsWith("-")) return expectKey.Substring(0, expectKey.Length - 1);
            return expectKey;
        }

        /// <summary>点击有状态器件（熔断器/刀闸/开关/电容器）时按它当前状态给出操作意图：合→“-”（分），分→“+”（合）。</summary>
        string SimToggleKey(string key)
        {
            bool on;
            switch (key)
            {
                case "FuseA": on = simFuseA; break;
                case "FuseB": on = simFuseB; break;
                case "FuseC": on = simFuseC; break;
                case "In401": on = simIn401Closed; break;
                case "Out411": on = simOut411Closed; break;
                case "Cap410": on = simCapOn; break;
                default: return key;
            }
            return key + (on ? "-" : "+");
        }

        protected override void BuildSimulate()
        {
            simRects.Clear();
            bool gnd = HasGroundingScene;
            bool tube = HasFuseTube;
            var board = PanelBox(stageLayer, "模拟屏", 60f, ContentY + 12f, 1800f, ContentH - 24f, Hex("#EEF3F8"));
            ImageOf(At(board.transform, "屏头", 0f, 0f, 1800f, 62f), spRect, Hex("#2B4A6F"));
            Label(board.transform, "屏名", "10kV 柱上 2# 变压器倒闸模拟屏", 24f, 4f, 800f, 56f, 26, Color.white, TextAnchor.MiddleLeft, true);
            Label(board.transform, "屏副", "倒闸操作预演 · 按顺序点击", 900f, 12f, 870f, 40f, 17, Hex("#D5E3F2"), TextAnchor.MiddleRight);

            bool allFuse = simFuseA && simFuseB && simFuseC;

            // 10kV 电源
            var src = RoundBox(board.transform, "模拟电源", 30f, 236f, 140f, 100f, Hex("#2F4E73"), 12f);
            Label(src.transform, "名", "10kV 线路\n电源侧", 0f, 0f, 140f, 100f, 18, Color.white, TextAnchor.MiddleCenter, true, true);
            Line(board.transform, "连线1", 170f, 286f, 205f, 286f, 6f, Hex("#B83227"));
            Line(board.transform, "连线2", 530f, 220f, 562f, 220f, 6f, Hex("#B83227"));
            Line(board.transform, "连线3", 890f, 250f, 925f, 250f, 6f, Hex("#B83227"));

            Label(board.transform, "台区标题", SimBayTitle, 210f, 76f, 700f, 26f, 15, Hex("#334A60"), TextAnchor.MiddleLeft, true);

            // 高压侧跌落式熔断器
            var fusePanel = PanelBox(board.transform, "熔断器组", 200f, 106f, 330f, 258f, Hex("#DCE8F3"));
            Label(fusePanel.transform, "组名", "高压侧跌落式熔断器", 14f, 8f, 300f, 30f, 18, Hex("#1E2D3C"), TextAnchor.MiddleLeft, true);
            float fh = tube ? 114f : 132f;
            SimTile(fusePanel.transform, "FuseA", "A 相", simFuseA ? "合" : "分", 16f, 48f, 92f, fh, simFuseA ? Hex("#B83227") : Hex("#1E6B3E"), null, true, true);
            SimTile(fusePanel.transform, "FuseC", "C 相", simFuseC ? "合" : "分", 119f, 48f, 92f, fh, simFuseC ? Hex("#B83227") : Hex("#1E6B3E"), null, true, true);
            SimTile(fusePanel.transform, "FuseB", "B 相", simFuseB ? "合" : "分", 222f, 48f, 92f, fh, simFuseB ? Hex("#B83227") : Hex("#1E6B3E"), null, true, true);
            if (tube)
                SimTile(fusePanel.transform, "ChkFuse", "熔断器位置检查", simFuseChecked ? (allFuse ? "确已合上 ✓" : "确已拉开 ✓") : "待检查",
                    16f, 168f, 298f, 84f, simFuseChecked ? Good : Muted);
            else
                Label(fusePanel.transform, "顺序提示", SimFuseHint, 10f, 196f, 310f, 48f, 15, Hex("#8A4A08"), TextAnchor.MiddleCenter, true, true);

            // 2# 接地线 / 电杆标示牌（接地场景）或 故障熔管（故障处理场景）
            if (gnd)
            {
                SimTile(board.transform, "WireFuse", "2# 接地线", simWireFuseRemoved ? "已拆除 ✓" : "验电接地环上",
                    215f, 388f, 155f, 104f, simWireFuseRemoved ? Good : Warn);
                SimTile(board.transform, "PoleSignGround", "电杆 已接地牌", simPoleSignGround ? "已取下 ✓" : "在位上",
                    380f, 380f, 155f, 76f, simPoleSignGround ? Good : Warn);
                SimTile(board.transform, "PoleSignNoClose", "电杆 禁止合闸牌", simPoleSignNoClose ? "已取下 ✓" : "在位上",
                    380f, 468f, 155f, 92f, simPoleSignNoClose ? Good : Warn);
            }
            if (tube)
            {
                string tubeSub = simTubeFixed ? "新熔管已装回 ✓" : allFuse ? "在位上（运行）" : "熔管熔断 · 待处理";
                SimTile(board.transform, "Tube", "跌落式熔断器熔管", tubeSub,
                    215f, 388f, 320f, 104f, simTubeFixed ? Good : allFuse ? Muted : Warn);
            }

            // 柱上变压器 + 低压侧三相电压
            SimTile(board.transform, "TransCheck", "10kV 柱上 2# 变压器",
                simTransChecked ? "运行正常 ✓" : allFuse ? "已送电，待检查" : "高压侧未送电",
                560f, 110f, 330f, 250f, simTransChecked ? Good : allFuse ? Warn : Muted, "K3101/dev_transformer");
            SimTile(board.transform, "LvVolt", "低压侧三相电压",
                allFuse ? (simTransChecked ? "A 380V · B 380V · C 380V ✓" : "A 380V · B 380V · C 380V") : "A 0V · B 0V · C 0V",
                560f, 380f, 330f, 120f, allFuse ? Good : Muted, null, false);

            // 401-2 进线刀闸 + 1# 接地线 + 标示牌
            var panel401 = PanelBox(board.transform, "401-2组", 925f, 106f, 415f, 290f, Hex("#DCE8F3"));
            Label(panel401.transform, "组名", "401-2 进线刀闸（低压综合配电箱内）", 14f, 8f, 390f, 30f, 16, Hex("#1E2D3C"), TextAnchor.MiddleLeft, true);
            SimTile(panel401.transform, "In401", "401-2 进线刀闸", simIn401Closed ? "合闸" : "分闸", 20f, 52f, 180f, 130f, simIn401Closed ? Hex("#B83227") : Good, null, true, true);
            SimTile(panel401.transform, "ChkIn401", "401-2 状态检查",
                (simIn401Closed ? "合闸位置" : "分闸位置") + (simIn401Checked ? " ✓" : ""),
                215f, 52f, 180f, 130f, simIn401Checked ? Good : (simIn401Closed ? Muted : Good));
            if (gnd)
            {
                SimTile(board.transform, "Wire401", "1# 接地线", simWire401Removed ? "已拆除 ✓" : "变压器侧挂接", 930f, 412f, 175f, 100f, simWire401Removed ? Good : Warn);
                SimTile(board.transform, "Sign401G", "401-2 已接地牌", simSign401Ground ? "已取下 ✓" : "在把手上", 1120f, 412f, 185f, 78f, simSign401Ground ? Good : Warn);
                SimTile(board.transform, "Sign401N", "401-2 禁止合闸牌", simSign401NoClose ? "已取下 ✓" : "在把手上", 1120f, 502f, 185f, 92f, simSign401NoClose ? Good : Warn);
            }
            else
            {
                Label(board.transform, "低压侧说明", "低压综合配电箱：401-2 → 411 → 410", 930f, 414f, 415f, 28f, 14, Hex("#334A60"), TextAnchor.MiddleLeft, true);
            }

            // 411 / 410 / 围栏
            Label(board.transform, "低压标题", "0.4kV 低压配电部分", 1370f, 78f, 405f, 26f, 15, Hex("#334A60"), TextAnchor.MiddleLeft, true);
            SimTile(board.transform, "Out411", "411 出线开关", simOut411Closed ? "合闸" : "分闸", 1370f, 112f, 195f, tube ? 104f : 140f, simOut411Closed ? Hex("#B83227") : Good, null, true, true);
            SimTile(board.transform, "Cap410", "410 电容器组", simCapOn ? "投入运行" : "退出", 1580f, 112f, 195f, tube ? 104f : 140f, simCapOn ? Hex("#B83227") : Good, null, true, true);
            if (tube)
                SimTile(board.transform, "ChkOut411", "411 状态检查",
                    (simOut411Closed ? "合闸位置" : "分闸位置") + (simOut411Checked ? " ✓" : ""),
                    1370f, 222f, 405f, 84f, simOut411Checked ? Good : (simOut411Closed ? Muted : Good));
            SimTile(board.transform, "Fence", "工作区域围栏 / 标示牌", simFenceRemoved ? "围栏、标示牌已拆除 ✓" : "围栏、标示牌在设",
                1370f, tube ? 312f : 300f, 405f, tube ? 130f : 140f, simFenceRemoved ? Good : Warn);

            // 底部操作条
            var strip = PanelBox(board.transform, "操作条", 20f, 600f, 1760f, 160f, Hex("#1B3350"));
            bool done = simStep >= SimSteps.Length;
            Label(strip.transform, "步数", done ? "模拟倒闸操作完成 ✓" : (simStep + 1) + " / " + SimSteps.Length, 20f, 8f, 700f, 36f, 20, done ? Hex("#6FD39B") : Hex("#FFC44E"), TextAnchor.MiddleLeft, true);
            Label(strip.transform, "当前", done ? "模拟完成 ✓" : SimSteps[Mathf.Min(simStep, SimSteps.Length - 1)], 20f, 46f, 1500f, 50f, 26, Color.white, TextAnchor.MiddleLeft, true);
            if (done)
            {
                var go = TextButton(strip.transform, "下一步", "K3201/ui_next", "下一步 →", 1380f, 72f, 340f, 64f, Good, () => { ScoreGood(); NextStageLater(0.5f); });
                simGuideRt = go.rectTransform;
            }
            else
            {
                Label(strip.transform, "节奏", SimCaption, 20f, 100f, 1500f, 34f, 17, Hex("#A9BDD2"));
                RectTransform target;
                if (simRects.TryGetValue(SimBaseKey(SimExpect[simStep]), out target)) simGuideRt = target; else simGuideRt = null;
            }

            SetTask(done ? "模拟完成 ✓" : "模拟屏：" + SimSteps[Mathf.Min(simStep, SimSteps.Length - 1)]);
            if (simGuideRt != null) GuideTo(simGuideRt, 12f); else GuideOff();
        }

        void OnSimClick(string key)
        {
            if (simStep >= SimSteps.Length) return;
            if (key != SimExpect[simStep])
            {
                RectTransform bad;
                if (simRects.TryGetValue(SimBaseKey(key), out bad) && bad != null) Shake(bad);
                ScoreBad("顺序不对：当前应「" + SimSteps[simStep] + "」");
                return;
            }
            ApplySim(key);
            simStep++;
            ScoreGood();
            Sfx(SfxKind.Clack, 0.65f);
            if (simStep >= SimSteps.Length)
            {
                Sfx(SfxKind.Win, 0.5f);
                Toast("模拟倒闸完成 ✓", ToastKind.Good, 1.8f);
            }
            RefreshStage();
        }

        void ApplySim(string key)
        {
            switch (key)
            {
                case "Wire401": simWire401Removed = true; break;
                case "Sign401G": simSign401Ground = true; break;
                case "Sign401N": simSign401NoClose = true; break;
                case "WireFuse": simWireFuseRemoved = true; break;
                case "PoleSignGround": simPoleSignGround = true; break;
                case "PoleSignNoClose": simPoleSignNoClose = true; break;
                case "ChkIn401": simIn401Checked = true; break;
                case "ChkOut411": simOut411Checked = true; break;
                case "ChkFuse": simFuseChecked = true; break;
                case "TransCheck": simTransChecked = true; break;
                case "Tube": simTubeFixed = true; break;
                case "Fence": simFenceRemoved = true; break;
                case "FuseA+": simFuseA = true; simFuseChecked = false; break;
                case "FuseA-": simFuseA = false; simFuseChecked = false; break;
                case "FuseB+": simFuseB = true; simFuseChecked = false; break;
                case "FuseB-": simFuseB = false; simFuseChecked = false; break;
                case "FuseC+": simFuseC = true; simFuseChecked = false; break;
                case "FuseC-": simFuseC = false; simFuseChecked = false; break;
                case "In401+": simIn401Closed = true; simIn401Checked = false; break;
                case "In401-": simIn401Closed = false; simIn401Checked = false; break;
                case "Out411+": simOut411Closed = true; simOut411Checked = false; break;
                case "Out411-": simOut411Closed = false; simOut411Checked = false; break;
                case "Cap410+": simCapOn = true; break;
                case "Cap410-": simCapOn = false; break;
            }
        }

        protected override void TickSimulate(float dt) { }
    }
}
