using System.Collections.Generic;
using UnityEngine;
using K31Shared;
using UnityEngine.UI;

namespace K3301
{
    public partial class K3301SitePowerLevel
    {
        // ------------------------------------------------------------ 阶段 7：送电试运
        // 摘牌 → 申请送电 → 先上级后下级、先动力后照明逐级合闸 → 末级漏保按 T 试跳并复位 → 申请停电 → 相反顺序停电
        enum PowerStep { Sign, Apply, Close, TripTest, Run, Open, Done }

        static readonly string[] CloseOrder = { "Z_QF", "Z_RCD", "F_QF", "F_P", "D_QF", "D_RCD", "M_SW", "F_L", "L_QF", "L_RCD" };
        static readonly string[] CloseNames = { "总断路器", "总漏电保护器", "分箱总开关", "动力支路开关", "动力箱开关", "动力箱漏保", "设备开关", "照明支路开关", "照明箱开关", "照明箱漏保" };

        PowerStep pStep;
        int powerIdx, openIdx;
        readonly List<Image> pChips = new List<Image>();
        readonly List<Text> pChipTexts = new List<Text>();
        readonly List<RectTransform> pChipDots = new List<RectTransform>();
        Image pButton;
        Text pButtonText;
        Image motorImg;
        float lampFlick;
        bool lampWas;

        void EnterPower()
        {
            pStep = PowerStep.Sign;
            powerIdx = 0;
            openIdx = 0;
            // 走到这一步时所有开关都应是分闸的
            for (int i = 0; i < switches.Count; i++) { switches[i].on = false; switches[i].tripped = false; }
        }

        bool Sw(string id)
        {
            var s = FindSwitch(id);
            return s != null && s.on;
        }

        /// <summary>某段回路的电缆是否带电：上级开关一路合下来才行。</summary>
        bool Energized(int run)
        {
            switch (run)
            {
                case 0: return Sw("Z_QF") && Sw("Z_RCD");
                case 1: return Energized(0) && Sw("F_QF") && Sw("F_L");
                case 2: return Energized(0) && Sw("F_QF") && Sw("F_P");
                case 3: return Energized(1) && Sw("L_QF") && Sw("L_RCD");
                default: return Energized(2) && Sw("D_QF") && Sw("D_RCD");
            }
        }

        void BuildPower()
        {
            BeginBoard();
            switchesClickable = true;
            testsClickable = true;
            BuildOverview();
            EndBoard();
            for (int r = 0; r < 5; r++) DrawCable(r, 1f);

            Image sign = null;
            if (signHung)
            {
                sign = FindInBox(BoxKind.Z, "禁止合闸牌");
                if (sign != null)
                {
                    sign.raycastTarget = true;
                    Draggable(sign, onClick: p => RemoveSign());
                }
            }
            BuildPowerBar();
            RefreshPower();

            switch (pStep)
            {
                case PowerStep.Sign:
                    SetTask("作业完毕，先把总配电箱上的「禁止合闸 · 有人工作」警示牌摘掉");
                    GuideTo(sign != null ? sign.rectTransform : null, 16f);
                    break;
                case PowerStep.Apply:
                    SetTask("向考官申请送电");
                    GuideTo(pButton != null ? pButton.rectTransform : null, 8f);
                    break;
                case PowerStep.Close:
                    SetTask("按顺序逐级合闸：总箱 → 分箱 → 动力开关箱 → 设备开关 → 照明");
                    GuideTo(NextSwitchRt());
                    break;
                case PowerStep.TripTest:
                    SetTask(Sw("L_RCD") ? "已送电 · 按下照明箱漏电保护器上的试验按钮 T 试跳" : "漏保跳闸 ✓ 排除原因后把手柄推回去复位");
                    GuideTo(FindSwitch("L_RCD").rt, 10f);
                    break;
                case PowerStep.Run:
                    SetTask("试运转：电动机运转、照明灯亮、漏保动作正常 · 确认后申请停电");
                    GuideTo(pButton != null ? pButton.rectTransform : null, 8f);
                    break;
                case PowerStep.Open:
                    SetTask("停电顺序与送电相反：从最末级开始逐级拉开");
                    GuideTo(NextSwitchRt());
                    break;
                default:
                    SetTask("停电完毕 ✓ 可以拆除临时用电设施");
                    GuideOff();
                    break;
            }
        }

        RectTransform NextSwitchRt()
        {
            string id = pStep == PowerStep.Open ? CloseOrder[CloseOrder.Length - 1 - openIdx] : CloseOrder[Mathf.Min(powerIdx, CloseOrder.Length - 1)];
            var s = FindSwitch(id);
            return s != null && s.rt != null ? s.rt : null;
        }

        void BuildPowerBar()
        {
            PanelBox(stageLayer, "操作栏", 30f, 866f, PageW - 60f, 126f, Panel);
            Label(stageLayer, "顺序说明", pStep == PowerStep.Open ? "停电顺序：与送电相反，从最末级开始" : "送电顺序：总箱 → 分箱 → 动力开关箱 → 设备开关 → 照明", 44f, 872f, 1100f, 30f, 19, Muted, TextAnchor.MiddleLeft);
            pChips.Clear();
            pChipTexts.Clear();
            pChipDots.Clear();
            for (int i = 0; i < CloseOrder.Length; i++)
            {
                var s = FindSwitch(CloseOrder[i]);
                float x = 44f + i * 154f;
                var chip = RoundBox(stageLayer, "步" + i, x, 906f, 144f, 70f, PanelHi, 12f);
                var txt = Label(chip.transform, "名", CloseNames[i], 8f, 6f, 128f, 30f, 17, Ink, TextAnchor.MiddleCenter, true);
                var sub = Label(chip.transform, "序", (i + 1).ToString(), 8f, 36f, 128f, 26f, 15, Muted, TextAnchor.MiddleCenter);
                var dot = CircleBox(chip.transform, "状态", 126f, 16f, 16f, Hex("#2C4663"));
                pChips.Add(chip);
                pChipTexts.Add(txt);
                pChipDots.Add(dot.rectTransform);
            }
            pButton = ImageOf(At(stageLayer, "操作按钮", 1604f, 906f, 262f, 70f), spBtn, Accent);
            pButton.type = Image.Type.Sliced;
            pButton.raycastTarget = true;
            HookButton(pButton, () => PowerButton());
            pButtonText = Label(pButton.transform, "文字", "", 8f, 0f, 246f, 70f, 21, Color.white, TextAnchor.MiddleCenter, true);
            UpdatePowerBar();
        }

        void UpdatePowerBar()
        {
            for (int i = 0; i < pChips.Count; i++)
            {
                var s = FindSwitch(CloseOrder[i]);
                bool on = s.on;
                bool next = (pStep == PowerStep.Close && i == powerIdx) || (pStep == PowerStep.Open && i == CloseOrder.Length - 1 - openIdx);
                pChips[i].color = on ? Hex("#1E5A3C") : next ? Accent : PanelHi;
                pChipDots[i].GetComponent<Image>().color = on ? Good : s.tripped ? Bad : Hex("#2C4663");
                pChipTexts[i].color = on ? Color.white : next ? Color.white : Ink;
            }
            if (pButtonText == null) return;
            bool on_ = pStep == PowerStep.Apply || pStep == PowerStep.Run;
            pButton.color = on_ ? Accent : Hex("#243A52");
            switch (pStep)
            {
                case PowerStep.Sign: pButtonText.text = "先摘警示牌"; break;
                case PowerStep.Apply: pButtonText.text = "申请送电"; break;
                case PowerStep.Close: pButtonText.text = "逐级合闸中"; break;
                case PowerStep.TripTest: pButtonText.text = "漏保试跳"; break;
                case PowerStep.Run: pButtonText.text = "试运转正常 · 申请停电"; break;
                case PowerStep.Open: pButtonText.text = "逐级停电中"; break;
                default: pButtonText.text = "停电完毕"; break;
            }
        }

        void PowerButton()
        {
            if (pStep == PowerStep.Apply)
            {
                ScoreGood();
                Toast("考官：同意送电 · 按先上级后下级、先动力后照明的顺序逐级合闸", ToastKind.Good, 3.4f);
                pStep = PowerStep.Close;
                RefreshStage();
            }
            else if (pStep == PowerStep.Run)
            {
                ScoreGood();
                Toast("考官：同意停电 · 按与送电相反的顺序，从最末级开始逐级拉开", ToastKind.Good, 3.4f);
                pStep = PowerStep.Open;
                RefreshStage();
            }
            else if (pStep == PowerStep.Sign) Info("先把「禁止合闸 · 有人工作」警示牌摘掉");
        }

        void RemoveSign()
        {
            if (pStep != PowerStep.Sign || !signHung) return;
            signHung = false;
            ScoreGood();
            Sfx(SfxKind.Whoosh, 0.8f);
            Vector2 sp = FindBox(BoxKind.Z).Point(392f, 270f);
            BurstAt(sp.x, sp.y, 0);
            Toast("「禁止合闸 · 有人工作」警示牌已摘下 · 下一步：申请送电", ToastKind.Good, 2.8f);
            pStep = PowerStep.Apply;
            RefreshStage();
        }

        void OnSwitchTap(Switch s)
        {
            if (s.tripped && pStep == PowerStep.TripTest)
            {
                s.tripped = false;
                s.on = true;
                RefreshSwitch(s, true);
                ScoreGood();
                Sfx(SfxKind.Clack, 0.8f, 1.15f);
                Toast("漏电保护器复位合闸 ✓ 照明恢复", ToastKind.Good, 2.4f);
                pStep = PowerStep.Run;
                RefreshPower();
                RefreshStage();
                return;
            }
            if (pStep == PowerStep.Close || pStep == PowerStep.Open)
            {
                bool closing = pStep == PowerStep.Close;
                string want = closing ? CloseOrder[powerIdx] : CloseOrder[CloseOrder.Length - 1 - openIdx];
                if (s.id != want)
                {
                    var w = FindSwitch(want);
                    ScoreBad(closing
                        ? "合闸要先上级后下级、先动力后照明 · 现在该合：" + w.name
                        : "停电顺序与送电相反，从最末级开始 · 现在该拉：" + w.name);
                    if (s.rt != null) Shake(s.rt);
                    return;
                }
                s.on = closing;
                s.tripped = false;
                RefreshSwitch(s, true);
                ScoreGood();
                Sfx(SfxKind.Clack, 0.8f, closing ? 1.05f : 0.9f);
                if (s.rt != null) Pop(s.rt, 0.06f);
                if (closing)
                {
                    powerIdx++;
                    if (powerIdx >= CloseOrder.Length)
                    {
                        pStep = PowerStep.TripTest;
                        Confetti(false);
                        Toast("送电成功 ✓ 电动机运转、照明灯亮 · 最后按一下照明箱漏保的试验按钮 T", ToastKind.Good, 3.6f);
                    }
                }
                else
                {
                    openIdx++;
                    if (openIdx >= CloseOrder.Length)
                    {
                        pStep = PowerStep.Done;
                        Sfx(SfxKind.Win, 0.6f);
                        Toast("停电完毕 ✓ 开关全部在分闸位置", ToastKind.Good, 3f);
                        NextStageLater(1.8f);
                    }
                }
                RefreshPower();
                UpdatePowerBar();
                GuideTo(NextSwitchRt());
                return;
            }
            Info(s.on ? "现在没有操作它的任务" : "还没轮到它");
        }

        void OnTestTap(Switch s)
        {
            if (pStep != PowerStep.TripTest) { Info("送电后才做试跳"); return; }
            if (s.id != "L_RCD") { Info("试跳末级照明箱的漏电保护器"); return; }
            if (!s.tripped)
            {
                s.tripped = true;
                s.on = false;
                RefreshSwitch(s, true);
                ScoreGood();
                Sfx(SfxKind.Trip, 1f);
                if (s.rt != null) Shake(s.rt);
                Toast("漏电保护器跳闸 ✓ 动作可靠，照明灯熄灭 · 排除原因后把手柄推回去复位", ToastKind.Good, 3.6f);
                RefreshPower();
                UpdatePowerBar();
                GuideTo(s.rt, 10f);
            }
        }

        /// <summary>按开关状态刷新带电效果：电缆电流点、灯亮、电机转。</summary>
        void RefreshPower()
        {
            for (int r = 0; r < 5; r++) SetCableEnergized(r, Energized(r));
            bool lamp = Energized(3), motor = Energized(4) && Sw("M_SW");
            var glow = FindInBox(BoxKind.Lamp, "灯光");
            if (glow != null) glow.color = new Color(1f, 0.9f, 0.5f, lamp ? 0.95f : 0f);
            var bulb = FindInBox(BoxKind.Lamp, "灯泡");
            if (bulb != null) bulb.color = lamp ? Color.white : new Color(0.62f, 0.6f, 0.56f);
            SetMotorRunning(motor);
            motorImg = FindInBox(BoxKind.Motor, "电机");
            if (motorImg != null) motorImg.color = motor ? Color.white : new Color(0.7f, 0.72f, 0.74f);
            // 刚点亮时闪两下再稳定亮
            if (lamp && !lampWas) lampFlick = 1f;
            lampWas = lamp;
        }

        void TickPower(float dt)
        {
            switchClick = OnSwitchTap;
            testClick = OnTestTap;
            TickCableDots();
            if (motorImg != null)
            {
                // 运转中的电机：轻微抖动
                bool running = Energized(4) && Sw("M_SW");
                motorImg.rectTransform.localEulerAngles = new Vector3(0f, 0f, running ? Mathf.Sin(Time.unscaledTime * 46f) * 0.7f : 0f);
            }
            if (lampFlick > 0f)
            {
                // 刚点亮时闪两下再稳定亮
                lampFlick = Mathf.Max(0f, lampFlick - dt / 0.7f);
                var glow = FindInBox(BoxKind.Lamp, "灯光");
                if (glow != null && lampFlick > 0f)
                {
                    float f = Mathf.PerlinNoise(Time.unscaledTime * 22f, 0f) > 0.45f || lampFlick < 0.15f ? 1f : 0.35f;
                    glow.color = new Color(1f, 0.9f, 0.5f, 0.95f * f);
                }
            }
        }

        public string DebugPower()
        {
            int on = 0;
            foreach (var s in switches) if (s.on) on++;
            return " pstep=" + pStep + " idx=" + powerIdx + "/" + openIdx + " on=" + on + " sign=" + signHung + " lamp=" + Energized(3) + " motor=" + (Energized(4) && Sw("M_SW"));
        }

#if UNITY_EDITOR
        public string TestSign() { RemoveSign(); return DebugPower(); }
        public string TestPowerButton() { PowerButton(); return DebugPower(); }
        public string TestSwitch(string id) { OnSwitchTap(FindSwitch(id)); return DebugPower(); }
        public string TestTrip(string id) { OnTestTap(FindSwitch(id)); return DebugPower(); }
#endif
    }
}
