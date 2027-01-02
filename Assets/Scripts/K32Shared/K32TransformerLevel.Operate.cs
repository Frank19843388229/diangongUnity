using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using K31Shared;

namespace K32Shared
{
    public abstract partial class K32TransformerLevel
    {
        // ============================================================ 阶段 7：现场倒闸操作（按子类操作票逐步点目标）

        RectTransform OpDevice(Transform p, string key, string title, string sub, float x, float y, float w, float h, Color subCol, string art = null)
        {
            var img = RoundBox(p, "设备_" + key, x, y, w, h, Hex("#22323F"), 8f);
            img.raycastTarget = true;
            if (!string.IsNullOrEmpty(art))
            {
                Pic(img.transform, "图", art, 8f, 8f, 62f, h - 16f);
                Label(img.transform, "标题", title, 74f, 6f, w - 80f, h * 0.46f, 14, Color.white, TextAnchor.MiddleLeft, true, true);
                Label(img.transform, "状态", sub, 74f, h * 0.5f, w - 80f, h * 0.42f, 13, subCol, TextAnchor.MiddleLeft, true, true);
            }
            else
            {
                Label(img.transform, "标题", title, 4f, 6f, w - 8f, h * 0.46f, 15, Color.white, TextAnchor.MiddleCenter, true, true);
                Label(img.transform, "状态", sub, 4f, h * 0.5f, w - 8f, h * 0.42f, 14, subCol, TextAnchor.MiddleCenter, true, true);
            }
            string k = key;
            HookButton(img, () => OnK32OperateClick(k));
            RegisterTarget(key, img.rectTransform);
            return img.rectTransform;
        }

        RectTransform OpSign(Transform p, string key, K31SignKind kind, float x, float y, float w, float h)
        {
            var rt = SignPlate(p, "牌_" + key, kind, x, y, w, h, true);
            var img = rt.GetComponent<Image>();
            HookButton(img, () => OnK32OperateClick(key));
            RegisterTarget(key, rt);
            return rt;
        }

        /// <summary>按视频外观绘制 0.4kV 低压综合配电箱：一个箱体、三扇门（左计量门 / 中 401-2·411 门 / 右 410 门）。</summary>
        RectTransform DrawLvBox(Transform p, float x, float y, float w, float h, out RectTransform[] doors)
        {
            var rt = At(p, "低压综合配电箱", x, y, w, h);
            RoundBox(rt, "箱体", 0f, 0f, w, h, Hex("#BFC8D0"), 8f);
            RoundBox(rt, "箱面", 4f, 4f, w - 8f, h - 8f, Hex("#E6EAEE"), 6f);
            float dw = (w - 32f) / 3f;
            doors = new RectTransform[3];
            for (int i = 0; i < 3; i++)
            {
                float dx = 8f + i * (dw + 8f);
                var d = RoundBox(rt, "门" + i, dx, 8f, dw, h - 16f, Hex("#DCE2E8"), 4f);
                RoundBox(d.transform, "门把手", dw - 18f, (h - 16f) * 0.5f - 22f, 8f, 44f, Hex("#8A97A4"), 3f);
                doors[i] = d.rectTransform;
            }
            return rt;
        }

        /// <summary>箱门上的一个可点击器件按钮（标题 + 状态两行居中）。</summary>
        RectTransform OpSwitchBtn(Transform p, string key, string title, string sub, float x, float y, float w, float h, Color subCol)
        {
            var img = RoundBox(p, "器件_" + key, x, y, w, h, Hex("#22323F"), 8f);
            img.raycastTarget = true;
            Label(img.transform, "标题", title, 4f, 4f, w - 8f, h * 0.44f, 13, Color.white, TextAnchor.MiddleCenter, true, true);
            Label(img.transform, "状态", sub, 4f, h * 0.46f, w - 8f, h * 0.44f, 12, subCol, TextAnchor.MiddleCenter, true, true);
            string k = key;
            HookButton(img, () => OnK32OperateClick(k));
            RegisterTarget(key, img.rectTransform);
            return img.rectTransform;
        }

        /// <summary>箱门上的状态检查条（可点击）。</summary>
        RectTransform OpCheckChip(Transform p, string key, string text, float x, float y, float w, float h, Color bg, Color ink)
        {
            var img = RoundBox(p, "检查_" + key, x, y, w, h, bg, 8f);
            img.raycastTarget = true;
            Label(img.transform, "文字", text, 4f, 0f, w - 8f, h, 13, ink, TextAnchor.MiddleCenter, true, true);
            string k = key;
            HookButton(img, () => OnK32OperateClick(k));
            RegisterTarget(key, img.rectTransform);
            return img.rectTransform;
        }

        RectTransform DrawFuseOp(Transform p, string key, string phase, float x, float y, bool closed, bool highlight)
        {
            var card = RoundBox(p, "熔断器_" + key, x, y, 86f, 150f, highlight ? Hex("#2C4966") : Hex("#22323F"), 10f);
            card.raycastTarget = true;
            string k = key;
            HookButton(card, () => OnK32OperateClick(k));
            Label(card.transform, "相名", phase + " 相", 0f, 2f, 86f, 24f, 15, Color.white, TextAnchor.MiddleCenter, true);
            CircleBox(card.transform, "上触头", 43f, 44f, 16f, Hex("#D5E3F2"));
            CircleBox(card.transform, "下铰链", 43f, 110f, 18f, Hex("#D5E3F2"));
            if (closed) Line(card.transform, "熔丝管", 43f, 110f, 43f, 44f, 10f, Hex("#E04A3A"));
            else Line(card.transform, "熔丝管", 43f, 110f, 70f, 62f, 10f, Hex("#F2C230"));
            Label(card.transform, "状态", closed ? "合" : "分", 0f, 126f, 86f, 22f, 14, closed ? Hex("#FF8A70") : Hex("#6FD39B"), TextAnchor.MiddleCenter, true);
            RegisterTarget(key, card.rectTransform);
            return card.rectTransform;
        }

        protected override void BuildOperate()
        {
            equipTargets.Clear();
            operateBtnRt = null;
            operateGuideRt = null;
            string[] stepTexts = StepTexts;
            int stepTotal = stepTexts.Length;
            bool done = opStep >= stepTotal;
            bool allFuse = fuseClosedA && fuseClosedB && fuseClosedC;
            bool noFuse = !fuseClosedA && !fuseClosedB && !fuseClosedC;

            // ---------- 左：操作票 + 监护复诵
            var side = PanelBox(stageLayer, "操作票面板", 24f, ContentY + 12f, 344f, ContentH - 24f, Panel);
            Label(side.transform, "标题", "倒闸操作票", 18f, 10f, 300f, 34f, 21, Ink, TextAnchor.MiddleLeft, true);
            Label(side.transform, "进度", done ? stepTotal + "/" + stepTotal + " ✓" : (opStep + 1) + "/" + stepTotal, 18f, 46f, 300f, 30f, 18, done ? Good : Warn, TextAnchor.MiddleLeft, true);

            string[] phaseNames = { "唱票", "复诵", "确认", "执行" };
            for (int i = 0; i < 4; i++)
            {
                bool isDone = done || (i == 0) || (i == 1 && opPhase >= 2) || (i == 2 && opPhase >= 3);
                bool isCur = !done && i == 3;
                float y = 86f + i * 58f;
                var row = RoundBox(side.transform, "环节" + i, 18f, y, 308f, 52f, isCur ? Accent : isDone ? Hex("#1E5A3C") : Hex("#1B3350"), 10f);
                CircleBox(row.transform, "点", 28f, 26f, 26f, isCur ? Color.white : isDone ? Good : Hex("#33475C"));
                Label(row.transform, "名字", phaseNames[i], 52f, 0f, 240f, 52f, 17, isCur ? Color.white : isDone ? Ink : Muted, TextAnchor.MiddleLeft, isCur || isDone);
            }

            var bubble = PanelBox(side.transform, "台词卡", 18f, 326f, 308f, 250f, PanelHi);
            string bubbleText = done ? "全部完成 ✓" : "监护人唱票：\n“" + stepTexts[opStep] + "”";
            Label(bubble.transform, "台词", bubbleText, 14f, 8f, 280f, 234f, 18, Ink, TextAnchor.MiddleLeft, false, true);

            if (done)
            {
                operateBtnRt = TextButton(side.transform, "下一步按钮", "K3201/ui_next", OperateDoneNextLabel,
                    18f, 592f, 308f, 76f, Good, OnClickOperatePhase).rectTransform;
            }
            else
            {
                Label(side.transform, "要点", OperateTips, 18f, 592f, 308f, 152f, 15, Muted, TextAnchor.UpperLeft, false, true);
            }

            // ---------- 右：现场设备（按视频：柱上变压器 + 三联门低压综合配电箱 401-2 / 411 / 410）
            var scene = PanelBox(stageLayer, "现场设备", 376f, ContentY + 12f, 1512f, ContentH - 24f, Hex("#DCE4EC"));
            ImageOf(At(scene.transform, "地面", 0f, 700f, 1512f, 88f), spRect, Hex("#B7C3CE"));
            Line(scene.transform, "地面线", 0f, 700f, 1512f, 700f, 3f, Hex("#93A2B1"));
            for (int i = 0; i < 28; i++)
                RoundBox(scene.transform, "警示" + i, 12f + i * 54f, 716f, 30f, 7f, i % 2 == 0 ? Hex("#F2C230") : Hex("#28323C"), 2f);
            Label(scene.transform, "场景名", "现场设备 · 10kV 柱上 2# 变压器台区", 12f, 4f, 700f, 26f, 15, Hex("#334A60"), TextAnchor.MiddleLeft, true);

            // 当前阶段横幅（停电倒闸操作 / 处理故障 / 送电倒闸操作）
            if (!done)
            {
                string banner = OperatePhaseBanner(opStep);
                Color bcol = banner.Contains("停电") ? Hex("#B45309") : banner.Contains("故障") ? Hex("#B83227") : Hex("#15803D");
                var badge = RoundBox(scene.transform, "阶段横幅", 176f, 32f, 236f, 44f, bcol, 10f);
                Label(badge.transform, "字", banner, 0f, 0f, 236f, 44f, 18, Color.white, TextAnchor.MiddleCenter, true);
            }

            // 风向牌
            var wind = RoundBox(scene.transform, "风向牌", 16f, 30f, 140f, 56f, Hex("#1B3350"), 10f);
            Label(wind.transform, "风向", "风向 →\n上风侧在左", 0f, 0f, 140f, 56f, 14, Color.white, TextAnchor.MiddleCenter, true, true);

            // 电杆标示牌（仅接地场景）
            if (HasGroundingScene)
            {
                Label(scene.transform, "电杆牌名", "电杆标示牌", 24f, 96f, 220f, 22f, 13, Hex("#334A60"), TextAnchor.MiddleLeft, true);
                if (poleSignGround) OpSign(scene.transform, "PoleSignGround", K31SignKind.Grounded, 24f, 122f, 92f, 64f);
                if (poleSignNoClose) OpSign(scene.transform, "PoleSignNoClose", K31SignKind.NoClose, 122f, 122f, 92f, 64f);
                if (!poleSignGround && !poleSignNoClose)
                    Label(scene.transform, "牌已取", "标示牌已取下 ✓", 24f, 138f, 220f, 30f, 15, Hex("#15803D"), TextAnchor.MiddleLeft, true);
            }

            // 上风侧站位
            var upwind = RoundBox(scene.transform, "上风侧站位", 20f, 222f, 190f, 94f, opAtUpwind ? Hex("#163A2E") : Hex("#22323F"), 10f);
            upwind.raycastTarget = true;
            Label(upwind.transform, "标题", "上风侧站位", 4f, 8f, 182f, 32f, 17, Color.white, TextAnchor.MiddleCenter, true);
            Label(upwind.transform, "状态", opAtUpwind ? "已站稳 ✓" : "操作前站到这里", 4f, 44f, 182f, 40f, 14, opAtUpwind ? Hex("#6FD39B") : Hex("#FFD98A"), TextAnchor.MiddleCenter, true, true);
            HookButton(upwind, () => OnK32OperateClick("Upwind"));
            RegisterTarget("Upwind", upwind.rectTransform);

            // 架构（两侧立柱 + 横担）
            Line(scene.transform, "左立柱", 420f, 120f, 420f, 700f, 14f, Hex("#7B8794"));
            Line(scene.transform, "右立柱", 1110f, 120f, 1110f, 700f, 14f, Hex("#7B8794"));
            Line(scene.transform, "横担", 400f, 134f, 1130f, 134f, 12f, Hex("#4A5A6A"));

            // 靠左电杆的梯子 + 沿梯爬上爬下的电工（拆 2# 接地线时在杆顶）
            if (UsesClimber) BuildClimber(scene.transform);

            // 高压侧跌落式熔断器
            Label(scene.transform, "熔断器名", "高压侧跌落式熔断器", 560f, 22f, 430f, 22f, 14, Hex("#1E2D3C"), TextAnchor.MiddleCenter, true);
            bool fuseStep = !done && IsFuseOpStep(opStep);
            bool fuseClose = fuseStep && FuseOpIsClose(opStep);
            string needFuse = fuseStep && opAtUpwind ? NextFuseNeed(fuseClose) : "";
            DrawFuseOp(scene.transform, "FuseA", "A", 580f, 46f, fuseClosedA, needFuse == "FuseA");
            DrawFuseOp(scene.transform, "FuseB", "B", 700f, 46f, fuseClosedB, needFuse == "FuseB");
            DrawFuseOp(scene.transform, "FuseC", "C", 820f, 46f, fuseClosedC, needFuse == "FuseC");

            // 2# 接地线（接地场景）或 故障熔管（故障处理场景）
            if (HasGroundingScene)
                OpDevice(scene.transform, "WireFuse", "2# 接地线", wireFuseRemoved ? "已拆除 ✓" : "验电接地环 已挂接",
                    1000f, 44f, 180f, 96f, wireFuseRemoved ? Good : Warn, "K3201/tool_groundwire");
            else if (HasFuseTube)
                OpDevice(scene.transform, "FuseTube", "跌落式熔断器熔管", fuseTubeFixed ? "新熔管已装回 ✓" : "熔管熔断 · 待处理",
                    990f, 44f, 180f, 96f, fuseTubeFixed ? Good : Warn);

            // 跌落式熔断器位置检查
            bool fuseChecked = fuseCheckOpen || fuseCheckClosed;
            OpCheckChip(scene.transform, "FuseCheck", FuseCheckLabel(allFuse, noFuse), 960f, 148f, 260f, 44f,
                fuseChecked ? Hex("#163A2E") : Hex("#22323F"),
                fuseChecked ? Good : (allFuse || noFuse) ? Hex("#FFD98A") : Hex("#D5E3F2"));

            // 1# 接地线（接地场景）：放在左电杆与变压器之间，给梯子让出左侧通道
            if (HasGroundingScene)
                OpDevice(scene.transform, "Wire401", "1# 接地线", wire401Removed ? "已拆除 ✓" : "变压器侧 已挂接",
                    440f, 250f, 172f, 88f, wire401Removed ? Good : Warn, "K3201/tool_groundwire");

            // 柱上变压器（可点击检查运行状态）
            var trans = At(scene.transform, "变压器区", 620f, 196f, 300f, 172f);
            Pic(trans, "图", "K3101/dev_transformer", 20f, 0f, 260f, 172f);
            var transHit = ImageOf(trans, spRect, new Color(1f, 1f, 1f, 0.001f));
            transHit.raycastTarget = true;
            HookButton(transHit, () => OnK32OperateClick("TransCheck"));
            RegisterTarget("TransCheck", trans);
            Label(scene.transform, "变压器名", "10kV 柱上 2# 变压器", 930f, 214f, 230f, 26f, 14, Hex("#1E2D3C"), TextAnchor.MiddleLeft, true);
            Label(scene.transform, "变压器状态", transNormalChecked ? "运行正常 ✓" : allFuse ? "已送电，待检查" : "检修状态（未送电）",
                930f, 240f, 230f, 24f, 13, transNormalChecked ? Hex("#15803D") : allFuse ? Hex("#B45309") : Hex("#54687C"), TextAnchor.MiddleLeft, true);

            // 0.4kV 低压综合配电箱（视频：一个箱体、三扇门 401-2 / 411 / 410）
            RectTransform[] doors;
            DrawLvBox(scene.transform, 430f, 390f, 680f, 300f, out doors);
            Label(scene.transform, "箱名", "0.4kV 低压综合配电箱", 430f, 364f, 190f, 24f, 12, Hex("#334A60"), TextAnchor.MiddleLeft, true);
            var doorL = doors[0];
            var doorM = doors[1];
            var doorR = doors[2];

            // 左门：低压侧三相电压表（可点击检查）
            var volt = RoundBox(doorL, "低压侧三相电压", 10f, 28f, 196f, 154f, Hex("#22323F"), 8f);
            volt.raycastTarget = true;
            Label(volt.transform, "标题", "低压侧三相电压", 4f, 4f, 188f, 26f, 14, Color.white, TextAnchor.MiddleCenter, true);
            string[] phs = { "A", "B", "C" };
            Color[] phCol = { WireL1, WireL2, WireL3 };
            for (int i = 0; i < 3; i++)
            {
                float y = 34f + i * 28f;
                CircleBox(volt.transform, "相点" + i, 24f, y + 8f, 14f, allFuse ? phCol[i] : Hex("#4A5A6A"));
                Label(volt.transform, "相名" + i, phs[i] + " 相", 44f, y, 60f, 24f, 13, Color.white, TextAnchor.MiddleLeft, true);
                Label(volt.transform, "相值" + i, allFuse ? "380V" : "0V", 104f, y, 80f, 24f, 13, allFuse ? Hex("#6FD39B") : Hex("#9FB2C4"), TextAnchor.MiddleRight, true);
            }
            Label(volt.transform, "结论", lvVoltageChecked ? "三相电压正常 ✓" : allFuse ? "待检查确认" : "未送电",
                4f, 122f, 188f, 24f, 13, lvVoltageChecked ? Hex("#6FD39B") : allFuse ? Hex("#FFD98A") : Hex("#9FB2C4"), TextAnchor.MiddleCenter, true);
            HookButton(volt, () => OnK32OperateClick("LvVoltageCheck"));
            RegisterTarget("LvVoltageCheck", volt.rectTransform);
            Pic(doorL, "警示", "K3201/ui_warn", 92f, 214f, 32f, 30f);
            Label(doorL, "警示字", "有电危险", 0f, 244f, 216f, 20f, 12, Hex("#B83227"), TextAnchor.MiddleCenter, true);

            // 中门：401-2 进线刀闸（上）+ 411 出线开关（下），操作把手上挂标示牌
            var tag401 = RoundBox(doorM, "标401", 12f, 6f, 192f, 26f, Hex("#22323F"), 6f);
            Label(tag401.transform, "字", "401-2", 0f, 0f, 192f, 26f, 16, Color.white, TextAnchor.MiddleCenter, true);
            OpCheckChip(doorM, "In401Check", In401CheckLabel(), 12f, 36f, 192f, 38f, In401CheckBg(), In401CheckInk());
            OpSwitchBtn(doorM, "In401Handle", "401-2\n进线刀闸", in401Closed ? "合闸" : "分闸",
                12f, 80f, 102f, 80f, in401Closed ? Hex("#FF8A70") : Good);
            if (sign401Ground) OpSign(doorM, "Sign401Ground", K31SignKind.Grounded, 122f, 80f, 82f, 44f);
            if (sign401NoClose) OpSign(doorM, "Sign401NoClose", K31SignKind.NoClose, 122f, 128f, 82f, 44f);
            Line(doorM, "分隔线", 12f, 178f, 204f, 178f, 2f, Hex("#B8C4D0"));
            var tag411 = RoundBox(doorM, "标411", 12f, 184f, 192f, 22f, Hex("#22323F"), 6f);
            Label(tag411.transform, "字", "411", 0f, 0f, 192f, 22f, 14, Color.white, TextAnchor.MiddleCenter, true);
            OpCheckChip(doorM, "Out411Check", Out411CheckLabel(), 12f, 210f, 92f, 64f, Out411CheckBg(), Out411CheckInk());
            OpSwitchBtn(doorM, "Out411Switch", "411\n出线开关", out411Closed ? "合闸" : "分闸",
                112f, 210f, 92f, 64f, out411Closed ? Hex("#FF8A70") : Good);

            // 右门：410 电容器组
            var tag410 = RoundBox(doorR, "标410", 12f, 6f, 192f, 26f, Hex("#22323F"), 6f);
            Label(tag410.transform, "字", "410", 0f, 0f, 192f, 26f, 16, Color.white, TextAnchor.MiddleCenter, true);
            OpDevice(doorR, "Cap410Switch", "410\n电容器组", cap410Closed ? "投入运行" : "退出",
                12f, 40f, 192f, 116f, cap410Closed ? Hex("#FF8A70") : Good, "K3201/equip_capacitor");
            Pic(doorR, "运行灯", cap410Closed ? "K3201/equip_lamp_red" : "K3201/equip_lamp_green", 86f, 162f, 36f, 36f);
            Label(doorR, "说明", "电容器组\n411 送电后投入", 12f, 202f, 192f, 40f, 12, Hex("#54687C"), TextAnchor.MiddleCenter, true, true);
            Pic(doorR, "警示", "K3201/ui_warn", 92f, 248f, 28f, 26f);

            // 工作区域围栏 + 标示牌（最后一步拆除）
            if (fenceSet)
            {
                for (int i = 0; i < 7; i++)
                    Pic(scene.transform, "围栏" + i, "K3201/ui_fence", 6f + i * 216f, 700f, 212f, 82f).preserveAspect = false;
                if (signFenceHung) OpSign(scene.transform, "FenceSign", K31SignKind.HighVoltage, 146f, 606f, 140f, 88f);
                Label(scene.transform, "围栏注", "工作区域围栏", 20f, 620f, 120f, 24f, 12, Hex("#1E2D3C"), TextAnchor.MiddleLeft, true);
            }
            else if (fenceRemoved)
            {
                Label(scene.transform, "围栏已拆", "围栏及“止步，高压危险”牌已拆除 ✓", 40f, 620f, 500f, 32f, 17, Hex("#15803D"), TextAnchor.MiddleLeft, true);
            }
            if (workHereSet) OpSign(scene.transform, "WorkSign", K31SignKind.WorkHere, 1180f, 606f, 136f, 88f);

            // ---------- 引导与任务
            if (done)
            {
                SetTask(stepTotal + " 步完成 ✓");
                GuideTo(operateBtnRt, 12f);
            }
            else
            {
                string targetKey = StepTargets[opStep];
                RectTransform target = null;
                string act;
                if (IsFuseOpStep(opStep))
                {
                    if (!opAtUpwind)
                    {
                        equipTargets.TryGetValue("Upwind", out target);
                        act = "先点「上风侧站位」";
                    }
                    else
                    {
                        string nextFuse = NextFuseNeed(FuseOpIsClose(opStep));
                        equipTargets.TryGetValue(nextFuse, out target);
                        act = FuseOpIsClose(opStep) ? "点高亮熔断器（先两边相、后中间相）" : "点高亮熔断器（先中间相、后两边相）";
                    }
                }
                else
                {
                    equipTargets.TryGetValue(targetKey, out target);
                    act = StepActionText(opStep);
                }
                SetTask("第 " + (opStep + 1) + "/" + stepTotal + " · " + stepTexts[opStep] + " → " + act);
                operateGuideRt = target;
                if (target != null) GuideTo(target, 12f); else GuideOff();
            }
        }

        string StepActionText(int step)
        {
            string t = StepTexts[step];
            if (t.StartsWith("检查")) return "点高亮处检查读数";
            if (t.StartsWith("取下") || t.StartsWith("拆除") || t.Contains("拆除")) return "点高亮处拆除/取下";
            if (t.Contains("装回")) return "点高亮处处理故障 · 装回熔管";
            return "点高亮设备操作";
        }

        string FuseCheckLabel(bool allFuse, bool noFuse)
        {
            if (fuseCheckClosed) return "熔断器位置：确已合上 ✓";
            if (fuseCheckOpen) return "熔断器位置：确已拉开 ✓";
            if (allFuse) return "熔断器位置：已合上，待检查";
            if (noFuse) return "熔断器位置：已拉开，待检查";
            return "熔断器位置：分闸位置";
        }

        string In401CheckLabel()
        {
            bool ok = in401Closed ? in401CheckClosed : (in401CheckOpen || !HasFuseTube);
            string mark = ok ? " ✓" : (in401Closed && !HasFuseTube) ? " ✗" : "";
            return "401-2 状态：" + (in401Closed ? "合闸位置" : "分闸位置") + mark;
        }

        Color In401CheckBg() { return in401Closed && !in401CheckClosed && !HasFuseTube ? Hex("#4A2A1E") : Hex("#163A2E"); }

        Color In401CheckInk()
        {
            bool ok = in401Closed ? in401CheckClosed : (in401CheckOpen || !HasFuseTube);
            return ok || !in401Closed ? Good : Hex("#FFD98A");
        }

        string Out411CheckLabel()
        {
            bool ok = out411Closed ? out411CheckClosed : (out411CheckOpen || !HasFuseTube);
            string mark = ok ? " ✓" : (out411Closed && !HasFuseTube) ? " ✗" : "";
            return "411 状态\n" + (out411Closed ? "合闸位置" : "分闸位置") + mark;
        }

        Color Out411CheckBg() { return out411Closed && !out411CheckClosed && !HasFuseTube ? Hex("#4A2A1E") : Hex("#163A2E"); }

        Color Out411CheckInk()
        {
            bool ok = out411Closed ? out411CheckClosed : (out411CheckOpen || !HasFuseTube);
            return ok || !out411Closed ? Good : Hex("#FFD98A");
        }

        void ShakeTarget(string key)
        {
            RectTransform rt;
            if (equipTargets.TryGetValue(key, out rt) && rt != null) Shake(rt);
        }

        /// <summary>熔断器下一步该操作哪一相：合闸先两边相（A、C）后中间相（B）；分闸先中间相（B）后两边相（A、C）。</summary>
        string NextFuseNeed(bool closing)
        {
            if (closing)
            {
                if (!fuseClosedA) return "FuseA";
                if (!fuseClosedC) return "FuseC";
                if (!fuseClosedB) return "FuseB";
            }
            else
            {
                if (fuseClosedB) return "FuseB";
                if (fuseClosedA) return "FuseA";
                if (fuseClosedC) return "FuseC";
            }
            return "";
        }

        void OnK32OperateClick(string key)
        {
            if (opStep >= StepTexts.Length) return;

            // 杆上作业步骤：电工还没沿梯子爬到杆顶时先不判定，免得玩家在爬梯途中白点
            if (UsesClimber && ClimberNeedsTop(opStep) && climbT < 0.999f)
            {
                if (climbT <= 0.001f) climbT = 0.001f;   // 让 TickClimber 立刻开始爬
                Toast("电工正在沿梯子往上爬，到杆顶后再操作", ToastKind.Warn, 1.6f);
                return;
            }

            if (IsFuseOpStep(opStep))
            {
                HandleFuseStep(key, FuseOpIsClose(opStep));
                return;
            }

            string expect = StepTargets[opStep];
            if (key != expect)
            {
                ShakeTarget(key);
                ScoreBad("点错了：第 " + (opStep + 1) + " 步「" + StepTexts[opStep].Replace("。", "") + "」");
                return;
            }
            ExecuteOperateStep();
        }

        void HandleFuseStep(string key, bool closing)
        {
            if (key == "Upwind")
            {
                if (!opAtUpwind)
                {
                    opAtUpwind = true;
                    ScoreGood();
                    Sfx(SfxKind.Clack, 0.6f);
                    Pop(equipTargets["Upwind"], 0.2f);
                    Toast("已站到上风侧 ✓", ToastKind.Good, 1.6f);
                    RefreshStage();
                    StartCoroutine(PopAfterRebuild("Upwind"));
                }
                else Toast("已站在上风侧", ToastKind.Info, 1.2f);
                return;
            }
            if (key != "FuseA" && key != "FuseB" && key != "FuseC")
            {
                ShakeTarget(key);
                ScoreBad("点错了：第 " + (opStep + 1) + " 步 " + (closing ? "合上" : "拉开") + " 10kV 柱上 2# 变压器高压侧跌落式熔断器");
                return;
            }
            if (!opAtUpwind)
            {
                ShakeTarget(key);
                ScoreBad("操作跌落式熔断器前应先站到上风侧");
                return;
            }
            string need = NextFuseNeed(closing);
            if (need.Length == 0) return;
            if (key != need)
            {
                ShakeTarget(key);
                ScoreBad(closing ? "合闸顺序：先合两边相（A、C），后合中间相（B）" : "分闸顺序：先拉中间相（B），后拉两边相（A、C）");
                return;
            }
            if (key == "FuseA") fuseClosedA = closing;
            else if (key == "FuseC") fuseClosedC = closing;
            else fuseClosedB = closing;
            ScoreGood();
            Sfx(SfxKind.Clack, 0.72f);
            bool allDone = closing ? (fuseClosedA && fuseClosedB && fuseClosedC) : (!fuseClosedA && !fuseClosedB && !fuseClosedC);
            if (allDone)
            {
                ApplyStepState(opStep);
                Toast("第 " + (opStep + 1) + " 步 ✓ " + StepDoneHints[opStep], ToastKind.Good, 1.8f);
                opStep++;
                opPhase = 3;
                RefreshStage();
                StartCoroutine(PopAfterRebuild(key));
            }
            else
            {
                Toast((closing ? "已合上 " : "已拉开 ") + key.Substring(4) + " 相 ✓", ToastKind.Good, 1.4f);
                RefreshStage();
                StartCoroutine(PopAfterRebuild(key));
            }
        }

        void ExecuteOperateStep()
        {
            string popKey = StepTargets[opStep];
            int stepIdx = opStep;
            ApplyStepState(stepIdx);
            ScoreGood();
            string t = StepTexts[stepIdx];
            Sfx(t.StartsWith("取下") || t.Contains("拆除") || t.Contains("装回") ? SfxKind.Pop : SfxKind.Clack, 0.7f);
            Toast("第 " + (stepIdx + 1) + " 步 ✓ " + StepDoneHints[stepIdx] + StepExtraNote(stepIdx), ToastKind.Good, 2.0f);
            opStep++;
            opPhase = 3;
            if (opStep >= StepTexts.Length)
            {
                Sfx(SfxKind.Win, 0.5f);
                Toast(StepTexts.Length + " 步全部完成 ✓", ToastKind.Good, 2f);
            }
            RefreshStage();
            StartCoroutine(PopAfterRebuild(popKey));
        }

        // ============================================================ 阶段 8：整理场地 + 结算（K32 共用）

        protected override void BuildFinish()
        {
            finishBoxRt = finishGuideRt = null;
            Array.Clear(finishRects, 0, finishRects.Length);
            bool allPacked = finishDoneCount >= FinishList.Length;

            // 左：收拾工器具
            var scene = PanelBox(stageLayer, "整理现场", 40f, ContentY + 12f, 920f, ContentH - 24f, Hex("#DCE4EC"));
            ImageOf(At(scene.transform, "地面", 0f, 470f, 920f, 320f), spRect, Hex("#B7C3CE"));
            Label(scene.transform, "场景名", "把工器具收回工具箱，收好围栏和标示牌", 16f, 6f, 800f, 30f, 17, Hex("#334A60"), TextAnchor.MiddleLeft, true);

            // 工具箱
            var boxImg = PanelBox(scene.transform, "工具箱", 540f, 130f, 340f, 330f, Hex("#8A5A2B"));
            RoundBox(boxImg.transform, "箱盖", 0f, 0f, 340f, 64f, Hex("#A66B33"), 12f);
            Label(boxImg.transform, "箱名", "工 具 箱", 0f, 8f, 340f, 50f, 26, Color.white, TextAnchor.MiddleCenter, true);
            Label(boxImg.transform, "箱状", allPacked ? "齐了 ✓" : "拖进箱子\n" + finishDoneCount + "/" + FinishList.Length, 20f, 90f, 300f, 120f, 22, allPacked ? Hex("#C8F7DC") : Hex("#FFE8C4"), TextAnchor.MiddleCenter, true, true);
            finishBoxRt = boxImg.rectTransform;

            // 五样工器具
            for (int i = 0; i < FinishList.Length; i++)
            {
                if (finishDone[i]) continue;
                float x = 38f + (i % 2) * 206f, y = 92f + (i / 2) * 194f;
                var chip = RoundBox(scene.transform, "待收工器具" + i, x, y, 190f, 176f, Hex("#1B2C3E"), 12f);
                chip.raycastTarget = true;
                RoundBox(chip.transform, "底图", 18f, 8f, 154f, 108f, Hex("#E8EDF2"), 12f);
                Pic(chip.transform, "图", FinishIconKeys[i], 24f, 12f, 142f, 100f);
                Label(chip.transform, "名", FinishList[i], 4f, 122f, 182f, 46f, 17, Ink, TextAnchor.MiddleCenter, true, true);
                finishRects[i] = chip.rectTransform;
                int idx = i;
                Draggable(chip,
                    onBegin: p => { BeginGhost(FinishIconKeys[idx], p, 130f, 98f); chip.transform.localScale = Vector3.one * 0.94f; },
                    onDrag: MoveGhost,
                    onEnd: p =>
                    {
                        EndGhost();
                        chip.transform.localScale = Vector3.one;
                        if (finishBoxRt != null && PageRect(finishBoxRt).Contains(p))
                        {
                            finishDone[idx] = true;
                            finishDoneCount++;
                            ScoreGood();
                            Sfx(SfxKind.Pop, 0.8f);
                            Toast(FinishList[idx] + " 已收回", ToastKind.Good, 1.2f);
                            RefreshStage();
                        }
                        else Toast("拖进工具箱", ToastKind.Info, 1.4f);
                    });
            }

            // 右：清点清单 / 结算
            var side = PanelBox(stageLayer, "清点与结算", 990f, ContentY + 12f, 892f, ContentH - 24f, Panel);
            if (!finishResultShown)
            {
                Label(side.transform, "清点标题", "清点工器具", 24f, 12f, 600f, 36f, 24, Ink, TextAnchor.MiddleLeft, true);
                Label(side.transform, "清点副题", "工器具、围栏、标示牌全部清点归位后列队收工", 24f, 50f, 840f, 28f, 16, Muted, TextAnchor.MiddleLeft);
                for (int i = 0; i < FinishList.Length; i++)
                {
                    float y = 92f + i * 62f;
                    var row = RoundBox(side.transform, "清点" + i, 24f, y, 840f, 54f, finishDone[i] ? Hex("#163A2E") : Hex("#1B3350"), 10f);
                    CircleBox(row.transform, "点", 30f, 27f, 28f, finishDone[i] ? Good : Hex("#33475C"));
                    Label(row.transform, "文字", FinishList[i], 60f, 0f, 700f, 54f, 19, finishDone[i] ? Good : Ink, TextAnchor.MiddleLeft, finishDone[i], true);
                }
                Label(side.transform, "要点", "清点齐全 → 列队讲评 → 收工", 24f, 424f, 840f, 40f, 17, Muted, TextAnchor.MiddleLeft);
                var btn = TextButton(side.transform, "结束按钮", "K3201/ui_next",
                    allPacked ? "列队收工 · 完成 →" : "先收回 " + FinishList.Length + " 样工器具（" + finishDoneCount + "/" + FinishList.Length + "）",
                    120f, 560f, 650f, 80f, allPacked ? Good : Hex("#3B4E63"), () =>
                    {
                        if (!allPacked) { Toast("先收齐工器具", ToastKind.Warn, 1.6f); return; }
                        finishResultShown = true;
                        finished = true;
                        ScoreGood();
                        Sfx(SfxKind.Win, 0.6f);
                        Confetti(true);
                        RefreshStage();
                    });
                if (allPacked) finishGuideRt = btn.rectTransform;

                SetTask(allPacked ? "清点齐备 ✓ 列队收工" : "把 " + FinishList.Length + " 样工器具拖回工具箱（" + finishDoneCount + "/" + FinishList.Length + "）");
                if (!allPacked)
                {
                    for (int i = 0; i < FinishList.Length; i++)
                        if (!finishDone[i] && finishRects[i] != null) { GuideTo(finishRects[i], 12f); break; }
                }
                else if (finishGuideRt != null) GuideTo(finishGuideRt, 12f);
                else GuideOff();
            }
            else
            {
                Label(side.transform, "结算标题", "流程完成", 24f, 14f, 600f, 40f, 28, Ink, TextAnchor.MiddleLeft, true);
                Label(side.transform, "结算副题", LevelTitle, 24f, 54f, 800f, 30f, 18, Muted, TextAnchor.MiddleLeft);

                var doneCard = PanelBox(side.transform, "完成卡", 24f, 100f, 840f, 180f, PanelHi);
                Label(doneCard.transform, "完成", "完成 ✓", 30f, 22f, 300f, 90f, 56, Good, TextAnchor.MiddleLeft, true);
                Label(doneCard.transform, "说明", StageChipCount + " 个阶段全部走完", 340f, 36f, 470f, 44f, 24, Ink, TextAnchor.MiddleLeft, true);
                Label(doneCard.transform, "条", FinishFlowSummary, 340f, 88f, 480f, 60f, 15, Muted, TextAnchor.UpperLeft, false, true);

                var tRow = RoundBox(side.transform, "统计", 24f, 300f, 840f, 50f, Hex("#182B40"), 8f);
                Label(tRow.transform, "名", "用时", 20f, 0f, 300f, 50f, 19, Muted, TextAnchor.MiddleLeft);
                Label(tRow.transform, "值", levelTime.ToString("0.0") + " 秒", 360f, 0f, 460f, 50f, 19, Ink, TextAnchor.MiddleRight, true);

                var retry = TextButton(side.transform, "再玩一次", "K3201/ui_restart", "再玩一次", 24f, 560f, 400f, 80f, Accent, () => ResetLevel(true));
                var exit = TextButton(side.transform, "返回选关", "K3201/ui_exit", "返回选关大厅", 440f, 560f, 424f, 80f, Good, () => LevelExit.ToLevelSelect());
                SetTask("全部流程完成 ✓");
                GuideOff();
            }
        }
    }
}
