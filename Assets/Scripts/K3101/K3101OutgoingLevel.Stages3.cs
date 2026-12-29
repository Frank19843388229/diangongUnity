using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace K3101
{
    public partial class K3101OutgoingLevel
    {
        // ============================================================ 阶段 7：倒闸操作（现场 25 步）

        readonly Dictionary<string, RectTransform> equipTargets = new Dictionary<string, RectTransform>();
        RectTransform operateBtnRt;
        RectTransform operateGuideRt;

        void RegisterTarget(string key, RectTransform rt, string alias = null)
        {
            equipTargets[key] = rt;
            if (!string.IsNullOrEmpty(alias)) equipTargets[alias] = rt;
        }

        RectTransform EquipDevice(Transform p, string key, string title, string sub, float x, float y, float w, float h, Color subCol, string alias = null)
        {
            var img = RoundBox(p, "设备_" + key, x, y, w, h, Hex("#22323F"), 8f);
            img.raycastTarget = true;
            int ts = title.Length > 6 ? 15 : 17;
            Label(img.transform, "标题", title, 4f, h * 0.08f, w - 8f, h * 0.44f, ts, Color.white, TextAnchor.MiddleCenter, true, true);
            Label(img.transform, "状态", sub, 4f, h * 0.5f, w - 8f, h * 0.46f, 14, subCol, TextAnchor.MiddleCenter, true, true);
            if (key != "201Static" && key != "201Decor") HookButton(img, () => OnOperateClick(key));
            RegisterTarget(key, img.rectTransform, alias);
            return img.rectTransform;
        }

        void AttachMiniSign(RectTransform target, K31SignKind kind, int slot)
        {
            if (target == null) return;
            float ax = target.anchoredPosition.x, ay = -target.anchoredPosition.y;
            float w = target.sizeDelta.x;
            SignPlate(target.parent, "已挂_" + kind + "_" + slot, kind, ax + w - 50f - slot * 48f, ay - 4f, 46f, 32f);
        }

        void BuildOperate()
        {
            equipTargets.Clear();
            operateBtnRt = null;
            operateGuideRt = null;
            bool done = opStep >= TicketStepText.Length;

            // ---------- 左：操作票 + 监护复诵
            var side = PanelBox(stageLayer, "操作票面板", 24f, ContentY + 12f, 344f, ContentH - 24f, Panel);
            Label(side.transform, "标题", "倒闸操作票", 18f, 10f, 300f, 34f, 21, Ink, TextAnchor.MiddleLeft, true);
            Label(side.transform, "进度", done ? "25/25 ✓" : (opStep + 1) + "/25", 18f, 46f, 300f, 30f, 18, done ? Good : Warn, TextAnchor.MiddleLeft, true);

            string[] phaseNames = { "唱票", "复诵", "确认", "执行" };
            for (int i = 0; i < 4; i++)
            {
                bool isDone = done || (i == 0) || (i == 1 && opPhase >= 2) || (i == 2 && opPhase >= 3);
                bool isCur = !done && ((i == 1 && opPhase == 1) || (i == 2 && opPhase == 2) || (i == 3 && opPhase == 3));
                float y = 86f + i * 60f;
                var row = RoundBox(side.transform, "环节" + i, 18f, y, 308f, 54f, isCur ? Accent : isDone ? Hex("#1E5A3C") : Hex("#1B3350"), 10f);
                CircleBox(row.transform, "点", 28f, 27f, 26f, isCur ? Color.white : isDone ? Good : Hex("#33475C"));
                Label(row.transform, "名字", phaseNames[i], 52f, 0f, 240f, 54f, 17, isCur ? Color.white : isDone ? Ink : Muted, TextAnchor.MiddleLeft, isCur || isDone);
            }

            // 台词卡
            var bubble = PanelBox(side.transform, "台词卡", 18f, 338f, 308f, 190f, PanelHi);
            string bubbleText;
            if (done) bubbleText = "全部完成 ✓";
            else if (opPhase == 1) bubbleText = "监护人唱票：\n“" + TicketStepText[opStep] + "”\n\n点按钮复诵并确认";
            else if (opPhase == 2) bubbleText = "操作人复诵：\n“" + TicketStepText[opStep] + "”";
            else
            {
                int need = TicketSignNeeded[opStep];
                bubbleText = "对，可以执行。\n\n" + (need >= 0 ? "把“" + SignLabel[need].Replace("\n", "") + "”拖到设备上" : opStep == 22 ? "把「1# 接地线」拖到 1# 变压器低压侧" : "点击右侧设备执行");
            }
            Label(bubble.transform, "台词", bubbleText, 14f, 8f, 280f, 174f, 16, opPhase == 3 || done ? Ink : Hex("#FFD98A"), TextAnchor.UpperLeft, false, true);

            // 主按钮
            string btnLabel;
            if (done) btnLabel = "完成 · 故障排除 →";
            else if (opPhase == 1) btnLabel = "① 复诵并确认";
            else if (opPhase == 2) btnLabel = "② 确认";
            else btnLabel = "② 执行";
            Color btnCol = done ? Good : opPhase == 3 ? Hex("#3B4E63") : Accent;
            operateBtnRt = TextButton(side.transform, "复诵按钮", "K3201/ui_next", btnLabel, 18f, 560f, 308f, 76f, btnCol, OnClickOperatePhase).rectTransform;

            

            // ---------- 右：现场设备
            var scene = PanelBox(stageLayer, "现场设备", 376f, ContentY + 12f, 1512f, ContentH - 24f, Hex("#DCE4EC"));
            ImageOf(At(scene.transform, "地面", 0f, 640f, 1512f, 160f), spRect, Hex("#B7C3CE"));
            Line(scene.transform, "地面线", 0f, 640f, 1512f, 640f, 3f, Hex("#93A2B1"));
            for (int i = 0; i < 28; i++)
                RoundBox(scene.transform, "警示" + i, 12f + i * 54f, 650f, 30f, 7f, i % 2 == 0 ? Hex("#F2C230") : Hex("#28323C"), 2f);
            Label(scene.transform, "场景名", "10/0.4kV 变配电室 · 现场设备（KYN28-12 / GCS 成套开关柜）", 12f, 4f, 700f, 28f, 15, Hex("#334A60"), TextAnchor.MiddleLeft, true);

            // 1) 201 进线柜 / 201-41 计量柜 / 49PT 柜
            var cab201 = DrawCabinet(scene.transform, "201", 8f, 40f, 172f, 600f, "201 进线柜", "KYN28-12 · P01", true);
            EquipDevice(cab201, "201Static", "201 进线开关", "运行", 20f, 96f, 132f, 84f, Hex("#B45309")); // 静态装饰（不可点）
            var cab20141 = DrawCabinet(scene.transform, "201-41", 186f, 40f, 134f, 600f, "201-41 计量柜", "KYN28-12", true);
            RoundBox(cab20141, "表1", 18f, 96f, 98f, 76f, Hex("#22323F"), 8f);
            Label(cab20141.transform, "表1字", "电流表", 18f, 96f, 98f, 76f, 15, Color.white, TextAnchor.MiddleCenter, true);
            RoundBox(cab20141, "表2", 18f, 190f, 98f, 76f, Hex("#22323F"), 8f);
            Label(cab20141.transform, "表2字", "电能表", 18f, 190f, 98f, 76f, 15, Color.white, TextAnchor.MiddleCenter, true);
            var cabPT = DrawCabinet(scene.transform, "49PT", 326f, 40f, 118f, 600f, "49PT 柜", "KYN28-12", true);
            RoundBox(cabPT, "pt", 14f, 100f, 90f, 90f, Hex("#22323F"), 8f);
            Label(cabPT.transform, "pt字", "电压互感器", 10f, 100f, 98f, 90f, 14, Color.white, TextAnchor.MiddleCenter, true, true);

            // 围栏（第 20 步的安全措施结果）
            if (fenceSet)
            {
                for (int i = 0; i < 2; i++)
                    Pic(scene.transform, "围栏" + i, "K3201/ui_fence", 14f + i * 224f, 498f, 216f, 96f).preserveAspect = false;
                if (signFenceHung) SignPlate(scene.transform, "止步牌", K31SignKind.HighVoltage, 182f, 452f, 126f, 76f);
            }
            else
            {
                var zone = RoundBox(scene.transform, "围栏空位", 10f, 494f, 442f, 112f, new Color(0.96f, 0.66f, 0.18f, 0.22f), 10f);
                Label(zone.transform, "字", "201 / 201-41 / 49PT 柜前 围栏区（第 20 步装设）", 4f, 40f, 434f, 32f, 14, Hex("#8A4A08"), TextAnchor.MiddleCenter, true);
            }
            {
                var fenceHit = ImageOf(At(scene.transform, "目标_Fence", 8f, 448f, 448f, 160f), spRect, new Color(1f, 1f, 1f, 0.001f));
                fenceHit.raycastTarget = true;
                HookButton(fenceHit, () => OnOperateClick("Fence"));
                RegisterTarget("Fence", fenceHit.rectTransform);
            }

            // 2) 1# 变压器
            var cabT = DrawCabinet(scene.transform, "1#变压器", 450f, 40f, 168f, 600f, "1# 变压器", "10/0.4kV");
            RoundBox(cabT, "器身", 20f, 76f, 128f, 150f, Hex("#9AA7B4"), 8f);
            for (int i = 0; i < 6; i++) Line(cabT, "散热" + i, 34f + i * 20f, 92f, 34f + i * 20f, 210f, 4f, Hex("#7A8896"));
            Label(cabT.transform, "器名字", "1# 变压器", 20f, 216f, 128f, 26f, 15, Hex("#1E2D3C"), TextAnchor.MiddleCenter, true);
            RoundBox(cabT, "低压区", 14f, 248f, 140f, 168f, Hex("#E4ECF3"), 8f);
            Label(cabT.transform, "低压字", "低压侧 0.4kV", 14f, 252f, 140f, 26f, 14, Hex("#334A60"), TextAnchor.MiddleCenter, true);
            CircleBox(cabT, "A", 40f, 316f, 26f, Hex("#F2C01A"));
            CircleBox(cabT, "B", 84f, 316f, 26f, Hex("#22A64B"));
            CircleBox(cabT, "C", 128f, 316f, 26f, Hex("#E03A2F"));
            Label(cabT.transform, "相字", "A   B   C", 20f, 336f, 128f, 24f, 14, Hex("#334A60"), TextAnchor.MiddleCenter, true);
            var tv = RoundBox(cabT, "设备_TransVerify", 14f, 392f, 140f, 62f, Hex("#22323F"), 8f);
            tv.raycastTarget = true;
            Label(tv.transform, "标题", "低压侧验电", 4f, 4f, 132f, 30f, 15, Color.white, TextAnchor.MiddleCenter, true);
            Label(tv.transform, "状态", transVerified ? "验明无电 0V ✓" : "用低压验电器", 4f, 32f, 132f, 26f, 13, transVerified ? Good : Warn, TextAnchor.MiddleCenter, true);
            HookButton(tv, () => OnOperateClick("TransVerify"));
            RegisterTarget("TransVerify", tv.rectTransform);
            var tg = RoundBox(cabT, "设备_TransGround", 14f, 462f, 140f, 68f, transGrounded ? Hex("#163A2E") : Hex("#22323F"), 8f);
            tg.raycastTarget = true;
            Label(tg.transform, "标题", "1# 接地线", 4f, 4f, 132f, 32f, 15, Color.white, TextAnchor.MiddleCenter, true);
            Label(tg.transform, "状态", transGrounded ? "已挂接 ✓" : "拖到这里", 4f, 36f, 132f, 28f, 13, transGrounded ? Good : Warn, TextAnchor.MiddleCenter, true);
            HookButton(tg, () => OnOperateClick("TransGround"));
            RegisterTarget("TransGround", tg.rectTransform);
            if (transGrounded)
            {
                Line(cabT, "接地线", 128f, 332f, 154f, 462f, 5f, Hex("#F2C01A"));
                Line(cabT, "接地线2", 154f, 462f, 154f, 600f, 5f, Hex("#1E9E54"));
            }

            // 3) 401 进线柜
            var cab401 = DrawCabinet(scene.transform, "401", 624f, 40f, 210f, 600f, "401 进线柜", "KYN28-12 · 进线", true);
            EquipDevice(cab401, "401Switch", "401 进线开关", in401Closed ? "合闸（运行）" : "已拉开（分闸）",
                24f, 74f, 162f, 92f, in401Closed ? Hex("#FF8A70") : Good, "401Handle");
            Label(cab401.transform, "把手字", "操作把手", 24f, 168f, 162f, 22f, 13, Hex("#54687C"), TextAnchor.MiddleCenter, true);
            EquipDevice(cab401, "401Handcart", "401 进线开关手车", in401Test ? "已摇至试验位置 ✓" : "工作位置",
                24f, 200f, 162f, 92f, in401Test ? Good : Hex("#9FD3FF"));
            Label(cab401.transform, "手车操作", "摇柄", 24f, 294f, 162f, 22f, 13, Hex("#54687C"), TextAnchor.MiddleCenter, true);
            EquipDevice(cab401, "401PosCheck", "手车位置指示", in401Test ? "在试验位置 ✓" : "在工作位置",
                24f, 324f, 162f, 68f, in401Test ? Good : Warn);
            EquipDevice(cab401, "401Check", "开关状态检查", in401Closed ? "合闸位置" : "确已拉开 ✓",
                24f, 406f, 162f, 68f, in401Closed ? Warn : Good);
            if (sign401Ground) AttachMiniSign(equipTargets["401Switch"], K31SignKind.Grounded, 0);
            if (sign401NoClose) AttachMiniSign(equipTargets["401Switch"], K31SignKind.NoClose, sign401Ground ? 1 : 0);

            // 4) 410 电容器柜
            var cab410 = DrawCabinet(scene.transform, "410", 840f, 40f, 172f, 600f, "410 电容器柜", "KYN28-12 · 电容", true);
            EquipDevice(cab410, "410Switch", "410 电容器组", cap410Closed ? "运行（合）" : "已退出（分）",
                18f, 96f, 136f, 112f, cap410Closed ? Hex("#FF8A70") : Good);
            CircleBox(cab410, "运行灯", 86f, 244f, 28f, cap410Closed ? Hex("#E04A3A") : Hex("#3FA66B"));
            Label(cab410.transform, "灯字", cap410Closed ? "运行" : "已退出", 18f, 264f, 136f, 26f, 14, Hex("#334A60"), TextAnchor.MiddleCenter, true);
            RoundBox(cab410, "电容组", 18f, 320f, 136f, 90f, Hex("#E4ECF3"), 8f);
            Label(cab410.transform, "电容字", "电容器组\n放电线圈", 18f, 320f, 136f, 90f, 14, Hex("#334A60"), TextAnchor.MiddleCenter, true);

            // 5) 411 出线柜
            var cab411 = DrawCabinet(scene.transform, "411", 1018f, 40f, 172f, 600f, "411 出线柜", "KYN28-12 · 出线", true);
            EquipDevice(cab411, "411Switch", "411 出线开关", out411Closed ? "合闸（运行）" : "已拉开（分）",
                18f, 96f, 136f, 104f, out411Closed ? Hex("#FF8A70") : Good);
            EquipDevice(cab411, "411Check", "状态指示", out411Closed ? "合闸位置" : "确已拉开 ✓",
                18f, 214f, 136f, 78f, out411Closed ? Warn : Good);
            Label(cab411.transform, "出线字", "411 各出线回路", 18f, 316f, 136f, 30f, 14, Hex("#334A60"), TextAnchor.MiddleCenter, true);

            // 6) 211 出线柜
            var cab211 = DrawCabinet(scene.transform, "211", 1196f, 40f, 308f, 600f, "211 出线柜", "KYN28-12 · 出线（1# 变压器）", true);
            EquipDevice(cab211, "211Switch", "211 出线开关", out211Closed ? "合闸（运行）" : "已拉开（分）",
                18f, 74f, 136f, 88f, out211Closed ? Hex("#FF8A70") : Good, "211Handle");
            EquipDevice(cab211, "211Check", "状态指示", out211Closed ? "合闸位置" : "确已拉开 ✓",
                162f, 74f, 128f, 88f, out211Closed ? Warn : Good);
            // 带电显示器
            var disp = RoundBox(cab211, "设备_211Display", 18f, 172f, 136f, 88f, Hex("#22323F"), 8f);
            disp.raycastTarget = true;
            Label(disp.transform, "标题", "211 带电显示器", 4f, 2f, 128f, 26f, 14, Color.white, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < 3; i++)
            {
                CircleBox(disp.transform, "灯" + i, 40f + i * 28f, 52f, 20f, lamp211Lit ? Hex("#3FA66B") : Hex("#3A4652"));
                Label(disp.transform, "相" + i, "ABC".Substring(i, 1), 40f + i * 28f - 9f, 66f, 18f, 18f, 11, Color.white, TextAnchor.MiddleCenter, true);
            }
            HookButton(disp, () => OnOperateClick("211Display"));
            RegisterTarget("211Display", disp.rectTransform);
            EquipDevice(cab211, "211Handcart", "211 出线开关手车", out211Test ? "已摇至试验位置 ✓" : "工作位置",
                162f, 172f, 128f, 88f, out211Test ? Good : Hex("#9FD3FF"));
            EquipDevice(cab211, "211Store", "211 储能电源", storePowerOn ? "投入（合）" : "已拉开（分）",
                18f, 270f, 136f, 76f, storePowerOn ? Warn : Good);
            EquipDevice(cab211, "211PosCheck", "手车位置指示", out211Test ? "在试验位置 ✓" : "在工作位置",
                162f, 270f, 128f, 76f, out211Test ? Good : Warn);
            EquipDevice(cab211, "211Ctrl", "211 控制电源", ctrlPowerOn ? "投入（合）" : "已拉开（分）",
                18f, 356f, 136f, 76f, ctrlPowerOn ? Warn : Good);
            EquipDevice(cab211, "211GroundSwitch", "211-7 接地刀闸", ground211Closed ? "确已合上 ✓" : "已拉开（分）",
                162f, 356f, 128f, 76f, ground211Closed ? Good : Hex("#9FD3FF"), "211GroundLever");
            EquipDevice(cab211, "211GroundCheck", "接地刀闸检查", ground211Closed ? "确已合上 ✓" : "未合上",
                162f, 442f, 128f, 52f, ground211Closed ? Good : Warn);
            EquipDevice(cab211, "211CableDoor", "211 电缆室门", signCableDoor ? "已挂“在此工作”牌" : "门把手 · 挂“在此工作”",
                18f, 508f, 272f, 74f, signCableDoor ? Good : Hex("#9FD3FF"));
            if (sign211Switch) AttachMiniSign(equipTargets["211Switch"], K31SignKind.NoClose, 0);
            if (sign211Ground) AttachMiniSign(equipTargets["211GroundSwitch"], K31SignKind.Grounded, 0);

            // ---------- 下方：标示牌 / 接地线托盘（仅在第 7 阶段显示）
            BuildOperateTray(scene.transform);

            // ---------- 引导与任务
            if (done)
            {
                SetTask("25 步完成 ✓");
                GuideTo(operateBtnRt, 12f);
            }
            else if (opPhase == 1 || opPhase == 2)
            {
                SetTask("第 " + (opStep + 1) + " 步 · " + (opPhase == 1 ? "点「复诵并确认」" : "点「确认」"));
                GuideTo(operateBtnRt, 12f);
            }
            else
            {
                int need = TicketSignNeeded[opStep];
                string targetKey = TicketTarget[opStep];
                RectTransform target = null;
                equipTargets.TryGetValue(targetKey, out target);
                string act = need >= 0 ? "拖" + SignLabel[need].Replace("\n", "") + "牌"
                    : opStep == 22 ? "拖 1# 接地线"
                    : "点 " + targetKey.Replace("Switch", "开关").Replace("Check", "状态指示");
                SetTask("第 " + (opStep + 1) + "/25 · " + TicketStepText[opStep] + " → " + act);
                operateGuideRt = target;
                if (target != null) GuideTo(target, 12f); else GuideOff();
            }
        }

        void BuildOperateTray(Transform scene)
        {
            // 计数：剩余标示牌 / 接地线
            int ncHung = (sign211Switch ? 1 : 0) + (sign401NoClose ? 1 : 0);
            int gHung = (sign211Ground ? 1 : 0) + (sign401Ground ? 1 : 0);
            int whHung = signCableDoor ? 1 : 0;
            int ncLeft = 2 - ncHung, gLeft = 2 - gHung, whLeft = 1 - whHung;

            var tray = RoundBox(scene, "标示牌托盘", 10f, 662f, 1492f, 132f, Hex("#1B2C3E"), 12f);
            Label(tray.transform, "托盘标题", "标示牌 / 接地线", 14f, 4f, 600f, 24f, 14, Hex("#A9BDD2"), TextAnchor.MiddleLeft, true);

            int slot = 0;
            float chipX = 12f, chipY = 26f, chipW = 178f, chipH = 100f, gap = 8f;
            for (int i = 0; i < ncLeft; i++) PlaceSignChip(tray.transform, K31SignKind.NoClose, slot++, chipX + slot * 0f, 0f, chipW, chipH, gap, chipY);
            for (int i = 0; i < gLeft; i++) PlaceSignChip(tray.transform, K31SignKind.Grounded, slot++, chipX, 0f, chipW, chipH, gap, chipY);
            for (int i = 0; i < whLeft; i++) PlaceSignChip(tray.transform, K31SignKind.WorkHere, slot++, chipX, 0f, chipW, chipH, gap, chipY);

            // 接地线
            if (!transGrounded)
            {
                float x = chipX + slot * (chipW + gap);
                var chip = RoundBox(tray.transform, "接地线芯片", x, chipY, chipW, chipH, Hex("#22323F"), 10f);
                chip.raycastTarget = true;
                Pic(chip.transform, "图", "K3201/tool_groundwire", 46f, 4f, 86f, 64f);
                Label(chip.transform, "名", "1# 接地线", 4f, 68f, chipW - 8f, 28f, 15, Ink, TextAnchor.MiddleCenter, true);
                Draggable(chip,
                    onBegin: p => { BeginGhost("K3201/tool_groundwire", p, 108f, 80f); chip.transform.localScale = Vector3.one * 0.94f; },
                    onDrag: MoveGhost,
                    onEnd: p =>
                    {
                        EndGhost();
                        chip.transform.localScale = Vector3.one;
                        OnDropGroundWire(p);
                    });
                slot++;
            }
        }

        void PlaceSignChip(Transform tray, K31SignKind kind, int slot, float _x, float _y, float w, float h, float gap, float y)
        {
            float x = 12f + slot * (w + gap);
            var chip = RoundBox(tray, "牌芯片_" + kind + "_" + slot, x, y, w, h, Hex("#22323F"), 10f);
            chip.raycastTarget = true;
            SignPlate(chip.transform, "牌", kind, (w - 116f) * 0.5f, 4f, 116f, 62f);
            Label(chip.transform, "名", SignLabel[(int)kind].Replace("\n", " "), 4f, 68f, w - 8f, 28f, 14, Ink, TextAnchor.MiddleCenter, true);
            Draggable(chip,
                onBegin: p => { BeginGhost("K3201/sign_noclose", p, 122f, 76f); chip.transform.localScale = Vector3.one * 0.94f; },
                onDrag: MoveGhost,
                onEnd: p =>
                {
                    EndGhost();
                    chip.transform.localScale = Vector3.one;
                    OnDropSign(kind, p);
                });
        }

        void OnClickOperatePhase()
        {
            if (opStep >= TicketStepText.Length)
            {
                ScoreGood();
                NextStageLater(0.4f);
                return;
            }
            if (opPhase == 1)
            {
                opPhase = 3;
                Sfx(SfxKind.Clack, 0.6f);
                ScoreGood();
                Toast("复诵确认 ✓ 对，可以执行", ToastKind.Good, 1.4f);
                RefreshStage();
            }
            else if (opPhase == 2)
            {
                opPhase = 3;
                Sfx(SfxKind.Clack, 0.6f);
                Toast("对，可以执行", ToastKind.Good, 1.4f);
                RefreshStage();
            }
            else
            {
                int need = TicketSignNeeded[opStep];
                Toast(need >= 0 ? "拖对应标示牌到设备上"
                    : opStep == 22 ? "拖 1# 接地线到变压器" : "点击右侧对应设备执行", ToastKind.Info, 2f);
            }
        }

        void OnOperateClick(string key)
        {
            if (opStep >= TicketStepText.Length) return;
            if (opPhase != 3)
            {
                Toast("先完成复诵和确认", ToastKind.Warn, 1.6f);
                return;
            }
            string expect = TicketTarget[opStep];
            bool aliasOk = key == expect;
            if (!aliasOk) aliasOk = key == "Fence" && expect == "Fence";
            if (!aliasOk)
            {
                ScoreBad("点错了：第 " + (opStep + 1) + " 步「" + TicketStepText[opStep].Replace("。", "") + "」");
                return;
            }
            int need = TicketSignNeeded[opStep];
            if (need >= 0)
            {
                Toast("把牌拖到对应把手上", ToastKind.Info, 1.8f);
                return;
            }
            if (opStep == 22)
            {
                Toast("把接地线拖到变压器", ToastKind.Info, 1.8f);
                return;
            }
            ExecuteOperateStep();
        }

        void OnDropSign(K31SignKind kind, Vector2 p)
        {
            if (opStep >= TicketStepText.Length) return;
            if (opPhase != 3) { Toast("先复诵和确认", ToastKind.Warn, 1.6f); return; }
            int need = TicketSignNeeded[opStep];
            if (need < 0) { ScoreBad("这一步不用挂牌"); return; }
            RectTransform target;
            if (!equipTargets.TryGetValue(TicketTarget[opStep], out target) || target == null) return;
            if (!PageRect(target).Contains(p)) { Toast("拖到指定把手上", ToastKind.Info, 1.8f); return; }
            if ((int)kind != need)
            {
                ScoreBad("应挂“" + SignLabel[need].Replace("\n", "") + "”");
                return;
            }
            ExecuteOperateStep();
        }

        void OnDropGroundWire(Vector2 p)
        {
            if (opStep >= TicketStepText.Length) return;
            if (opPhase != 3) { Toast("先复诵和确认", ToastKind.Warn, 1.6f); return; }
            if (opStep != 22) { ScoreBad("这一步不用挂接地线"); return; }
            RectTransform target;
            if (!equipTargets.TryGetValue("TransGround", out target) || target == null) return;
            if (!PageRect(target).Contains(p)) { Toast("拖到变压器低压侧", ToastKind.Info, 1.8f); return; }
            ExecuteOperateStep();
        }

        void ExecuteOperateStep()
        {
            switch (opStep)
            {
                case 0: cap410Closed = false; break;
                case 1: out411Closed = false; break;
                case 3: in401Closed = false; break;
                case 5: in401Test = true; break;
                case 8: out211Closed = false; lamp211Lit = false; break;
                case 11: out211Test = true; break;
                case 13: ground211Closed = true; break;
                case 15: storePowerOn = false; break;
                case 16: ctrlPowerOn = false; break;
                case 17: sign211Switch = true; break;
                case 18: sign211Ground = true; break;
                case 19: fenceSet = true; signFenceHung = true; break;
                case 20: signCableDoor = true; break;
                case 21: transVerified = true; break;
                case 22: transGrounded = true; break;
                case 23: sign401Ground = true; break;
                case 24: sign401NoClose = true; break;
            }
            ScoreGood();
            Sfx(opStep == 22 ? SfxKind.Pop : SfxKind.Clack, 0.7f);
            Toast("第 " + (opStep + 1) + " 步 ✓ " + TicketDoneHint[opStep], ToastKind.Good, 1.6f);
            opStep++;
            opPhase = 1;
            if (opStep >= TicketStepText.Length)
            {
                Sfx(SfxKind.Win, 0.5f);
                Toast("25 步全部完成 ✓", ToastKind.Good, 2f);
            }
            RefreshStage();
        }

        void TickOperate(float dt) { }

        // ============================================================ 阶段 8：故障排除（211 出线柜电缆室照明线路）

        RectTransform faultDoorRt, faultSwitchRt, faultLampRt, faultSpareRt, faultGuideRt;

        void BuildFault()
        {
            faultDoorRt = faultSwitchRt = faultLampRt = faultSpareRt = faultGuideRt = null;

            // 左：检查单
            var side = PanelBox(stageLayer, "故障单", 40f, ContentY + 12f, 456f, ContentH - 24f, Panel);
            Label(side.transform, "标题", "故障排除", 20f, 12f, 300f, 36f, 24, Ink, TextAnchor.MiddleLeft, true);
            Label(side.transform, "副题", "211 出线柜电缆室照明故障", 20f, 50f, 420f, 30f, 17, AccentLight, TextAnchor.MiddleLeft, true);
            string[] steps = { "打开电缆室门", "确认故障点", "更换照明灯", "合闸验证亮灯" };
            bool[] flags = { faultPhase >= 1, faultPhase >= 2, faultPhase >= 3, faultPhase >= 4 };
            for (int i = 0; i < 4; i++)
            {
                float y = 104f + i * 66f;
                var row = RoundBox(side.transform, "项" + i, 18f, y, 420f, 56f, flags[i] ? Hex("#163A2E") : Hex("#1B3350"), 10f);
                CircleBox(row.transform, "点", 28f, 28f, 28f, flags[i] ? Good : Hex("#33475C"));
                Label(row.transform, "文字", (i + 1) + ". " + steps[i], 54f, 0f, 360f, 56f, 17, flags[i] ? Good : Ink, TextAnchor.MiddleLeft, flags[i], true);
            }

            var rec = PanelBox(side.transform, "故障记录", 18f, 400f, 420f, 220f, PanelHi);
            Label(rec.transform, "记录标题", "故障记录", 14f, 8f, 380f, 30f, 18, Ink, TextAnchor.MiddleLeft, true);
            string recText = faultPhase < 2 ? "未确认故障点"
                : faultPhase < 3 ? "照明灯损坏" 
                : faultPhase < 4 ? "已换灯，待合闸验证" 
                : "故障排除完成 ✓";
            Label(rec.transform, "记录正文", recText, 14f, 42f, 392f, 160f, 17, Muted, TextAnchor.UpperLeft, false, true);

            var btn = TextButton(side.transform, "完成按钮", "K3201/ui_next",
                faultPhase >= 4 ? "完成 · 下一步 →" : "还差 " + (4 - ((faultPhase >= 1 ? 1 : 0) + (faultPhase >= 2 ? 1 : 0) + (faultPhase >= 3 ? 1 : 0) + (faultPhase >= 4 ? 1 : 0))) + " 步",
                18f, 660f, 420f, 76f, faultPhase >= 4 ? Good : Hex("#3B4E63"), () =>
                {
                    if (faultPhase >= 4) { ScoreGood(); NextStageLater(0.5f); }
                    else Toast("先完成故障排除", ToastKind.Warn, 1.6f);
                });
            if (faultPhase >= 4) faultGuideRt = btn.rectTransform;

            // 右：211 出线柜电缆室特写
            var scene = PanelBox(stageLayer, "电缆室现场", 520f, ContentY + 12f, 1368f, ContentH - 24f, Hex("#DCE4EC"));
            Label(scene.transform, "场景名", "211 出线柜 · 电缆室（KYN28-12）", 16f, 6f, 600f, 28f, 16, Hex("#334A60"), TextAnchor.MiddleLeft, true);
            var cab = DrawCabinet(scene.transform, "211电缆室", 240f, 44f, 900f, 700f, "211 出线柜 · 电缆室", "KYN28-12 · 出线（1# 变压器）", true);

            if (!cableDoorOpen)
            {
                // 关着的电缆室门
                var door = RoundBox(cab, "电缆室门", 18f, 70f, 864f, 616f, Hex("#E8EEF4"), 10f);
                door.raycastTarget = true;
                RoundBox(door.transform, "门框线", 0f, 0f, 864f, 616f, Hex("#C3CED9"), 10f);
                RoundBox(door.transform, "门板", 8f, 8f, 848f, 600f, Hex("#F4F8FB"), 8f);
                Label(door.transform, "门字", "电 缆 室\n（照明线路检修）", 200f, 180f, 470f, 130f, 26, Hex("#54687C"), TextAnchor.MiddleCenter, true);
                // 门把手
                RoundBox(door.transform, "把手", 760f, 248f, 44f, 120f, Hex("#2B3A4A"), 10f);
                Label(door.transform, "把手字", "把手", 748f, 372f, 68f, 26f, 13, Hex("#54687C"), TextAnchor.MiddleCenter, true);
                if (signCableDoor)
                    SignPlate(door.transform, "在此工作牌", K31SignKind.WorkHere, 706f, 380f, 144f, 88f);
                HookButton(door, OnClickFaultDoor);
                faultDoorRt = door.rectTransform;
            }
            else
            {
                // 打开后的电缆室内部
                Color innerBg = lampOn ? Hex("#2C3E50") : Hex("#141D27");
                var inner = RoundBox(cab, "电缆室内部", 18f, 70f, 864f, 616f, innerBg, 10f);
                Label(inner.transform, "室名", "电缆室 · 照明线路", 16f, 8f, 400f, 26f, 15, Hex("#A9BDD2"), TextAnchor.MiddleLeft, true);

                // 照明灯（顶部）
                var lampBox = RoundBox(inner.transform, "照明灯具", 70f, 46f, 260f, 104f, Hex("#3B4D5E"), 12f);
                lampBox.raycastTarget = true;
                HookButton(lampBox, OnClickFaultLamp);
                faultLampRt = lampBox.rectTransform;
                if (lampOn)
                {
                    var glow = ImageOf(AtC(inner.transform, "灯光", 200f, 98f, 420f, 420f), spGlow, new Color(1f, 0.92f, 0.55f, 0.55f));
                    glow.raycastTarget = false;
                }
                RoundBox(lampBox.transform, "灯管", 28f, 18f, 204f, 26f, lampOn ? Hex("#FFF4C2") : (lampFaultFound ? Hex("#6B5E5E") : Hex("#5A6B7C")), 12f);
                Label(lampBox.transform, "灯名", lampOn ? "电缆室照明灯 · 正常点亮" : "电缆室照明灯", 4f, 56f, 252f, 26f, 15, lampOn ? Hex("#FFE78A") : Hex("#D5E3F2"), TextAnchor.MiddleCenter, true);
                if (lampFaultFound && !lampReplaced && !lampOn)
                {
                    var badge = RoundBox(lampBox.transform, "故障牌", 62f, 84f, 136f, 34f, Hex("#C81E1E"), 6f);
                    Label(badge.transform, "字", "照明灯损坏", 0f, 0f, 136f, 34f, 16, Color.white, TextAnchor.MiddleCenter, true);
                }

                // 母排与电缆
                Line(inner.transform, "母排A", 40f, 210f, 560f, 210f, 12f, Hex("#F2C01A"));
                Line(inner.transform, "母排B", 40f, 236f, 560f, 236f, 12f, Hex("#22A64B"));
                Line(inner.transform, "母排C", 40f, 262f, 560f, 262f, 12f, Hex("#E03A2F"));
                Label(inner.transform, "母排字", "三相母排 A / B / C", 40f, 278f, 300f, 24f, 14, Hex("#A9BDD2"));
                for (int i = 0; i < 3; i++)
                {
                    Line(inner.transform, "电缆" + i, 140f + i * 120f, 300f, 140f + i * 120f, 590f, 16f, Hex("#4A5C6E"));
                    Label(inner.transform, "电缆字" + i, "出线电缆 " + ("ABC".Substring(i, 1)), 104f + i * 120f, 556f, 96f, 26f, 13, Hex("#9FB2C4"), TextAnchor.MiddleCenter);
                }
                // 照明接线盒与线路
                Line(inner.transform, "照明线", 200f, 150f, 200f, 200f, 4f, Hex("#D5E3F2"));
                Line(inner.transform, "照明线2", 60f, 150f, 200f, 150f, 4f, Hex("#D5E3F2"));
                Line(inner.transform, "照明线3", 60f, 150f, 60f, 400f, 4f, Hex("#D5E3F2"));
                RoundBox(inner.transform, "接线盒", 26f, 390f, 70f, 50f, Hex("#3B4D5E"), 6f);
                Label(inner.transform, "接线盒字", "接线盒", 26f, 408f, 70f, 22f, 12, Hex("#D5E3F2"), TextAnchor.MiddleCenter, true);

                // 照明开关
                var sw = RoundBox(inner.transform, "照明开关", 690f, 140f, 132f, 100f, Hex("#22323F"), 10f);
                sw.raycastTarget = true;
                HookButton(sw, OnClickFaultSwitch);
                faultSwitchRt = sw.rectTransform;
                Label(sw.transform, "标题", "照明开关", 4f, 8f, 124f, 34f, 17, Color.white, TextAnchor.MiddleCenter, true);
                Label(sw.transform, "状态", lampOn ? "已合闸 · 灯亮" : "断电（分）", 4f, 46f, 124f, 30f, 14, lampOn ? Hex("#6FD39B") : Hex("#FFD98A"), TextAnchor.MiddleCenter, true);
                CircleBox(sw.transform, "灯", 66f, 86f, 16f, lampOn ? Hex("#FFE78A") : Hex("#3A4652"));

                // 状态提示
                if (faultPhase == 1 && !faultTriedSwitch)
                    Label(inner.transform, "提示", "灯不亮：先试开关，再查灯", 340f, 300f, 480f, 60f, 17, Hex("#FFD98A"), TextAnchor.MiddleCenter, true, true);
                else if (faultPhase == 2)
                    Label(inner.transform, "提示", "灯坏了：把备用灯拖到灯具上", 300f, 300f, 540f, 60f, 17, Hex("#FFD98A"), TextAnchor.MiddleCenter, true, true);
                else if (faultPhase == 3)
                    Label(inner.transform, "提示", "已换灯：点开关验证", 360f, 300f, 460f, 60f, 17, Hex("#FFD98A"), TextAnchor.MiddleCenter, true, true);
                else if (faultPhase >= 4)
                    Label(inner.transform, "提示", "照明恢复正常 ✓", 340f, 300f, 500f, 56f, 17, Hex("#6FD39B"), TextAnchor.MiddleCenter, true, true);
            }

            // 备用照明灯（故障确认后可拖到灯具上）
            if (cableDoorOpen && faultPhase == 2)
            {
                var spare = RoundBox(scene.transform, "备用灯芯片", 1060f, 726f, 250f, 62f, Hex("#163A2E"), 12f);
                spare.raycastTarget = true;
                Pic(spare.transform, "图", "K3201/equip_lamp", 10f, 8f, 48f, 46f);
                Label(spare.transform, "名", "备用照明灯 · 拖到灯具", 60f, 0f, 186f, 62f, 16, Ink, TextAnchor.MiddleLeft, true, true);
                Draggable(spare,
                    onBegin: p => { BeginGhost("K3201/equip_lamp", p, 100f, 84f); spare.transform.localScale = Vector3.one * 0.94f; },
                    onDrag: MoveGhost,
                    onEnd: p =>
                    {
                        EndGhost();
                        spare.transform.localScale = Vector3.one;
                        if (faultPhase == 2 && faultLampRt != null && PageRect(faultLampRt).Contains(p))
                        {
                            faultPhase = 3;
                            lampReplaced = true;
                            ScoreGood();
                            Sfx(SfxKind.Pop, 0.8f);
                            Toast("已换灯 ✓ 合闸验证", ToastKind.Good, 1.8f);
                            RefreshStage();
                        }
                        else Toast("拖到灯具上", ToastKind.Info, 1.6f);
                    });
                faultSpareRt = spare.rectTransform;
            }

            // 引导
            if (faultPhase == 0)
            {
                SetTask("点把手打开电缆室门");
                GuideTo(faultDoorRt, 14f);
            }
            else if (faultPhase == 1)
            {
                if (!faultTriedSwitch) { SetTask("点照明开关试灯"); GuideTo(faultSwitchRt, 12f); }
                else { SetTask("点照明灯具查故障"); GuideTo(faultLampRt, 12f); }
            }
            else if (faultPhase == 2)
            {
                SetTask("拖备用灯到灯具上");
                GuideTo(faultSpareRt, 12f);
            }
            else if (faultPhase == 3)
            {
                SetTask("点开关验证亮灯");
                GuideTo(faultSwitchRt, 12f);
            }
            else
            {
                SetTask("故障排除完成 ✓");
                GuideTo(faultGuideRt, 12f);
            }
        }

        void OnClickFaultDoor()
        {
            if (cableDoorOpen) return;
            cableDoorOpen = true;
            if (faultPhase < 1) faultPhase = 1;
            ScoreGood();
            Sfx(SfxKind.Clack, 0.7f);
            Toast("电缆室门已打开", ToastKind.Good, 1.6f);
            RefreshStage();
        }

        void OnClickFaultSwitch()
        {
            if (!cableDoorOpen) return;
            if (faultPhase == 1)
            {
                faultTriedSwitch = true;
                Toast("灯不亮，查照明灯具", ToastKind.Warn, 1.8f);
                RefreshStage();
            }
            else if (faultPhase == 2)
            {
                Toast("先换灯再合闸", ToastKind.Warn, 1.6f);
            }
            else if (faultPhase == 3)
            {
                faultPhase = 4;
                lampOn = true;
                ScoreGood();
                Sfx(SfxKind.Win, 0.55f);
                Burst(faultSwitchRt);
                Toast("灯亮了 ✓ 故障排除完成", ToastKind.Good, 1.8f);
                RefreshStage();
            }
            else if (faultPhase < 1)
            {
                Toast("先开门", ToastKind.Warn, 1.4f);
            }
        }

        void OnClickFaultLamp()
        {
            if (!cableDoorOpen) return;
            if (faultPhase == 1)
            {
                faultPhase = 2;
                lampFaultFound = true;
                ScoreGood();
                Sfx(SfxKind.Tick, 0.7f);
                Burst(faultLampRt);
                Toast("照明灯损坏 ✓", ToastKind.Good, 1.6f);
                RefreshStage();
            }
            else if (faultPhase == 2)
            {
                Toast("拖备用灯到灯具上", ToastKind.Info, 1.6f);
            }
            else if (faultPhase == 0)
            {
                Toast("先打开电缆室门", ToastKind.Warn);
            }
        }

        void TickFault(float dt) { }

        // ============================================================ 阶段 9：整理场地 + 结算

        RectTransform finishBoxRt, finishGuideRt;
        readonly RectTransform[] finishChipRects = new RectTransform[4];
        bool finishResultShown;

        void BuildFinish()
        {
            finishBoxRt = finishGuideRt = null;
            Array.Clear(finishChipRects, 0, finishChipRects.Length);
            bool allPacked = finishPackedCount >= FinishItems.Length;

            // 左：收拾工器具
            var scene = PanelBox(stageLayer, "整理现场", 40f, ContentY + 12f, 920f, ContentH - 24f, Hex("#DCE4EC"));
            ImageOf(At(scene.transform, "地面", 0f, 470f, 920f, 320f), spRect, Hex("#B7C3CE"));
            Label(scene.transform, "场景名", "把工器具收回工具箱", 16f, 6f, 700f, 30f, 17, Hex("#334A60"), TextAnchor.MiddleLeft, true);

            // 工具箱
            var boxImg = PanelBox(scene.transform, "工具箱", 520f, 120f, 360f, 330f, Hex("#8A5A2B"));
            RoundBox(boxImg.transform, "箱盖", 0f, 0f, 360f, 64f, Hex("#A66B33"), 12f);
            Label(boxImg.transform, "箱名", "工 具 箱", 0f, 8f, 360f, 50f, 26, Color.white, TextAnchor.MiddleCenter, true);
            Label(boxImg.transform, "箱状", allPacked ? "齐了 ✓" : "拖进箱子\n" + finishPackedCount + "/4", 20f, 90f, 320f, 120f, 22, allPacked ? Hex("#C8F7DC") : Hex("#FFE8C4"), TextAnchor.MiddleCenter, true, true);
            finishBoxRt = boxImg.rectTransform;

            // 四样工器具
            for (int i = 0; i < FinishItems.Length; i++)
            {
                if (finishPacked[i]) continue;
                float x = 46f + (i % 2) * 224f, y = 110f + (i / 2) * 210f;
                var chip = RoundBox(scene.transform, "待收工器具" + i, x, y, 200f, 184f, Hex("#1B2C3E"), 12f);
                chip.raycastTarget = true;
                RoundBox(chip.transform, "底图", 20f, 8f, 160f, 112f, Hex("#E8EDF2"), 12f);
                Pic(chip.transform, "图", FinishSprites[i], 26f, 12f, 148f, 104f);
                Label(chip.transform, "名", FinishItems[i], 4f, 128f, 192f, 48f, 17, Ink, TextAnchor.MiddleCenter, true, true);
                finishChipRects[i] = chip.rectTransform;
                int idx = i;
                Draggable(chip,
                    onBegin: p => { BeginGhost(FinishSprites[idx], p, 130f, 98f); chip.transform.localScale = Vector3.one * 0.94f; },
                    onDrag: MoveGhost,
                    onEnd: p =>
                    {
                        EndGhost();
                        chip.transform.localScale = Vector3.one;
                        if (PageRect(finishBoxRt).Contains(p))
                        {
                            finishPacked[idx] = true;
                            finishPackedCount++;
                            ScoreGood();
                            Sfx(SfxKind.Pop, 0.8f);
                            Toast(FinishItems[idx] + " 已收回", ToastKind.Good, 1.2f);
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
                for (int i = 0; i < FinishItems.Length; i++)
                {
                    float y = 70f + i * 68f;
                    var row = RoundBox(side.transform, "清点" + i, 24f, y, 840f, 58f, finishPacked[i] ? Hex("#163A2E") : Hex("#1B3350"), 10f);
                    CircleBox(row.transform, "点", 30f, 29f, 28f, finishPacked[i] ? Good : Hex("#33475C"));
                    Label(row.transform, "文字", FinishItems[i], 60f, 0f, 700f, 58f, 19, finishPacked[i] ? Good : Ink, TextAnchor.MiddleLeft, finishPacked[i], true);
                }
                Label(side.transform, "要点", "清点齐全再收工", 24f, 360f, 840f, 40f, 17, Muted, TextAnchor.MiddleLeft);
                var btn = TextButton(side.transform, "结束按钮", "K3201/ui_next",
                    allPacked ? "完成 →" : "先收回 4 样工器具（" + finishPackedCount + "/4）",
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

                SetTask(allPacked ? "清点齐备 ✓" : "把 4 样工器具拖回工具箱（" + finishPackedCount + "/4）");
                if (!allPacked)
                {
                    for (int i = 0; i < FinishItems.Length; i++)
                        if (!finishPacked[i] && finishChipRects[i] != null) { GuideTo(finishChipRects[i], 12f); break; }
                }
                else if (finishGuideRt != null) GuideTo(finishGuideRt, 12f);
                else GuideOff();
            }
            else
            {
                Label(side.transform, "结算标题", "流程完成", 24f, 14f, 600f, 40f, 28, Ink, TextAnchor.MiddleLeft, true);
                Label(side.transform, "结算副题", "K31-01 高压出线柜照明故障排除", 24f, 54f, 800f, 30f, 18, Muted, TextAnchor.MiddleLeft);

                var doneCard = PanelBox(side.transform, "完成卡", 24f, 100f, 840f, 180f, PanelHi);
                Label(doneCard.transform, "完成", "完成 ✓", 30f, 22f, 300f, 90f, 56, Good, TextAnchor.MiddleLeft, true);
                Label(doneCard.transform, "说明", "9 个阶段全部走完", 340f, 36f, 470f, 44f, 24, Ink, TextAnchor.MiddleLeft, true);
                Label(doneCard.transform, "条", "操作票 · 工器具 · 互检 · 复诵 · 安全措施 · 模拟屏 · 倒闸 · 故障排除 · 整理场地", 340f, 88f, 480f, 60f, 15, Muted, TextAnchor.UpperLeft, false, true);

                var tRow = RoundBox(side.transform, "统计", 24f, 300f, 840f, 50f, Hex("#182B40"), 8f);
                Label(tRow.transform, "名", "用时", 20f, 0f, 300f, 50f, 19, Muted, TextAnchor.MiddleLeft);
                Label(tRow.transform, "值", levelTime.ToString("0.0") + " 秒", 360f, 0f, 460f, 50f, 19, Ink, TextAnchor.MiddleRight, true);

                var retry = TextButton(side.transform, "再玩一次", "K3201/ui_restart", "再玩一次", 24f, 560f, 400f, 80f, Accent, () => ResetLevel(true));
                var exit = TextButton(side.transform, "返回选关", "K3201/ui_exit", "返回选关大厅", 440f, 560f, 424f, 80f, Good, () => LevelExit.ToLevelSelect());
                SetTask("全部流程完成 ✓");
                GuideOff();
            }
        }

        void TickFinish(float dt) { }
    }
}
