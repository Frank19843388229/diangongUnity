using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using K31Shared;

namespace K3101
{
    public partial class K3101OutgoingLevel
    {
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
    }
}
