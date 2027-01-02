using System;
using System.Collections.Generic;
using UnityEngine;
using K31Shared;
using UnityEngine.UI;

namespace K3301
{
    public partial class K3301SitePowerLevel
    {
        // ------------------------------------------------------------ 阶段 6：线路检测
        // 送电前在总箱出线端检查：
        //   万用表 → 打到蜂鸣档 → 两表笔短接自检 → 两两测量，都不导通即无短路 → 摘表笔关表
        //   兆欧表 → 开路试验（指 ∞）、短路试验（指 0）→ 摇测相间、相对地绝缘，≥0.5MΩ 合格
        //   最后按条理向考官汇报
        enum TestStep { PickMeter, Gear, SelfCheck, Measure, Stow, PickMegger, Calibrate, Insulate, Report, Done }

        sealed class Probe
        {
            public Color color;
            public RectTransform rt;
            public Term on;             // 吸附的端子
            public Vector2 home, pos;   // 笔尖 / 夹口的页面坐标
            public bool dragging;
        }

        static readonly string[] GearLabels = { "OFF", "V~", "V-", "Ω", ")))", "mA", "A~", "TMP" };
        static readonly string[] GearNames = { "关", "交流电压档", "直流电压档", "电阻档", "蜂鸣 · 通断档", "毫安档", "交流电流档", "温度档" };
        const int GearContinuity = 4;
        static readonly string[] PairNames = { "相间（L-L）", "相零（L-N）", "相地（L-PE）", "零地（N-PE）" };
        static readonly string[] StepNames =
        {
            "取出万用表", "打到蜂鸣档", "两表笔短接自检", "两两测量查短路", "摘表笔、关表",
            "取出兆欧表", "开路 / 短路试验", "摇测绝缘电阻", "向考官汇报"
        };
        static readonly string[] ReportLines =
        {
            "报告考官：线路检查完毕", "相间、相零、相地均无短路", "电缆绝缘电阻大于 0.5 兆欧，合格", "线路具备送电条件，请示送电"
        };
        static readonly string[] PickTools = { "万用表", "兆欧表", "接地电阻测试仪" };
        static readonly string[] PickSprites = { "K3201/tool_multimeter", "K3201/tool_megger", "K3301/tool_earth_tester" };

        TestStep tStep;
        int tGear, tNextReport;
        bool tSelfPending, tTouching, tOpenTest, tShortTest, tWantRefresh, tProbesAreClips;
        readonly bool[] tPairDone = new bool[4];
        readonly List<string> tInsul = new List<string>();
        readonly List<Probe> tProbes = new List<Probe>();
        readonly List<RectTransform> tChecks = new List<RectTransform>();
        readonly List<RectTransform> reportChips = new List<RectTransform>();
        readonly List<Image> reportImgs = new List<Image>();
        Text mmText, gearCaption, mgText, reportLog;
        RectTransform mgNeedle, crankRt;
        Vector2 crankCenter;
        float crankPrev, crankTravel, crankAngle, needlePos = 1f, needleTarget = 1f, crankHeat, beepTimer;
        int cfgTurns, mgNeed;
        string mgConfig;
        // 汇报卡片打乱后的顺序（下标是 ReportLines 的序号）
        static readonly int[] ReportOrder = { 2, 0, 3, 1 };

        static bool IsPhase(Term t) { return t.color == WireL1 || t.color == WireL2 || t.color == WireL3; }

        /// <summary>两个端子属于哪一类测量：0 相间 / 1 相零 / 2 相地 / 3 零地 / -1 同一块排（本来就导通）。</summary>
        static int PairCategory(Term a, Term b)
        {
            if (a.group != "" && a.group == b.group) return -1;
            bool pa = IsPhase(a), pb = IsPhase(b), na = a.color == WireN, nb = b.color == WireN;
            if (pa && pb) return 0;
            if ((pa && nb) || (pb && na)) return 1;
            if (pa || pb) return 2;
            return 3;
        }

        static string PairKey(Term a, Term b)
        {
            return string.CompareOrdinal(a.id, b.id) < 0 ? a.id + "|" + b.id : b.id + "|" + a.id;
        }

        static string PairLabel(Term a, Term b)
        {
            string ta = a.tag != "" ? a.tag : (a.color == WireN ? "N" : "PE");
            string tb = b.tag != "" ? b.tag : (b.color == WireN ? "N" : "PE");
            return string.CompareOrdinal(ta, tb) < 0 ? ta + "-" + tb : tb + "-" + ta;
        }

        void EnterTest()
        {
            tStep = TestStep.PickMeter;
            tGear = 0;
            tNextReport = 0;
            tSelfPending = tTouching = tOpenTest = tShortTest = tWantRefresh = tProbesAreClips = false;
            for (int i = 0; i < tPairDone.Length; i++) tPairDone[i] = false;
            tInsul.Clear();
            tProbes.Clear();
            reportChips.Clear();
            reportImgs.Clear();
            crankAngle = crankTravel = crankHeat = 0f;
            needlePos = needleTarget = 1f;
            cfgTurns = 0;
            mgConfig = null;
        }

        void EnsureTestProbes(bool clips)
        {
            if (tProbes.Count == 2 && tProbesAreClips == clips) return;
            tProbes.Clear();
            tProbesAreClips = clips;
            Vector2 redHome, blackHome;
            if (clips) { redHome = new Vector2(1580f, 680f); blackHome = new Vector2(1670f, 680f); }
            else { redHome = new Vector2(1700f, 768f); blackHome = new Vector2(1700f, 688f); }
            tProbes.Add(new Probe { color = Hex("#D8362A"), home = redHome, pos = redHome });
            tProbes.Add(new Probe { color = Hex("#1B1F24"), home = blackHome, pos = blackHome });
        }

        void BuildTest()
        {
            BeginBoard();
            foreach (var t in terms)
                t.active = t.box == BoxKind.Z && (t.id.StartsWith("Z_L") || t.id.StartsWith("Z_N") || t.id.StartsWith("Z_PE"));
            PlaceBox(BoxKind.Z, 40f, 186f, 0.86f);
            EndBoard();

            bool withMeter = tStep >= TestStep.Gear && tStep <= TestStep.Stow;
            bool withMegger = tStep >= TestStep.Calibrate && tStep <= TestStep.Insulate;
            if (withMeter || withMegger) EnsureTestProbes(withMegger);

            // 左侧：检测步骤清单
            var list = PanelBox(stageLayer, "步骤清单", 480f, 186f, 420f, 704f, Panel);
            Label(list.transform, "标题", "检测步骤", 24f, 14f, 372f, 40f, 24, Ink, TextAnchor.MiddleLeft, true);
            tChecks.Clear();
            for (int i = 0; i < StepNames.Length; i++)
            {
                float y = 66f + i * 56f;
                int v = (int)tStep;                       // 0 取万用表、5 取兆欧表是两个分支，其余与清单序号一致
                bool done = v == 9 || (v == 5 ? i < 5 : v > 0 && v != 5 && v > i);
                bool cur = (v == 0 && i == 0) || (v == 5 && i == 5) || (v > 0 && v != 5 && v < 9 && v == i);
                var bg = RoundBox(list.transform, "行" + i, 10f, y, 400f, 48f, cur ? Accent : Hex("#0E1A2A"), 10f);
                var num = CircleBox(bg.transform, "序号", 30f, 24f, 30f, cur ? Color.white : Hex("#2C4663"));
                Label(num.rectTransform, "数字", (i + 1).ToString(), 0f, 0f, 30f, 30f, 16, cur ? Accent : Color.white, TextAnchor.MiddleCenter, true);
                string text = StepNames[i];
                if (i == 3) text += "  " + CountDone(tPairDone) + " / 4";
                if (i == 7) text += "  " + tInsul.Count + " / 3";
                Label(bg.transform, "文字", text, 54f, 0f, 290f, 48f, 21, cur ? Color.white : Ink, TextAnchor.MiddleLeft, true);
                var ck = AtC(bg.transform, "勾", 372f, 24f, 26f, 26f);
                ImageOf(ck, spCircle, done ? Good : Hex("#243A52"));
                if (done) Pic(ck, "勾图", "K3201/ui_check", 3f, 3f, 20f, 20f).color = Color.white;
                tChecks.Add(ck);
            }
            Label(list.transform, "提示", TestHint(), 20f, 578f, 380f, 122f, 19, Muted, TextAnchor.UpperLeft, false, true);
            SetTask("线路检测：" + StepName(tStep));

            // 右侧：取工具 / 仪表 / 汇报
            PanelBox(stageLayer, "仪器区", 930f, 186f, 950f, 704f, Hex("#0E1A2A"));
            if (tStep == TestStep.PickMeter || tStep == TestStep.PickMegger)
                BuildToolPick(tStep == TestStep.PickMeter ? 0 : 1);
            else if (withMeter)
            {
                BuildMultimeter(stageLayer);
                BuildTestProbes(stageLayer);
            }
            else if (withMegger)
            {
                BuildMegger(stageLayer);
                BuildTestProbes(stageLayer);
            }
            else if (tStep == TestStep.Report) BuildReport(stageLayer);
            if (tStep == TestStep.Stow)
                TextButton(stageLayer, "收表", "K3201/tool_multimeter", "摘下表笔、关表，收回万用表", 700f, 912f, 520f, 76f, Accent, () => StowMeter());
            UpdateTestReadout();
        }

        static int CountDone(bool[] arr)
        {
            int n = 0;
            for (int i = 0; i < arr.Length; i++) if (arr[i]) n++;
            return n;
        }

        static string StepName(TestStep s)
        {
            switch (s)
            {
                case TestStep.PickMeter: return StepNames[0];
                case TestStep.PickMegger: return StepNames[5];
                case TestStep.Done: return "检查完毕，可以送电";
                default: return StepNames[(int)s];
            }
        }

        string TestHint()
        {
            switch (tStep)
            {
                case TestStep.PickMeter: return "接线完成后先查有没有短路。点工具卡，取出要用的仪表。";
                case TestStep.Gear: return "点量程开关周围的档位，把表打到蜂鸣（通断）档。";
                case TestStep.SelfCheck: return "使用前先自检：把红、黑两支表笔的笔尖拖到一起，表应该蜂鸣。";
                case TestStep.Measure: return "把两支表笔分别拖到总箱出线端子上两两测量：相间、相零、相地、零地都不应导通。同一块排上的螺钉本来就是通的。";
                case TestStep.Stow: return "万用表用完要养成习惯：摘下表笔、把开关关掉再收起。";
                case TestStep.PickMegger: return "查绝缘要摇兆欧表。点工具卡取出兆欧表。";
                case TestStep.Calibrate: return "校表：两根线分开，摇一圈，指针应指到 ∞（开路试验）；把 L、E 两个夹子拖到一起摇一圈，指针应回 0（短路试验）。";
                case TestStep.Insulate: return "L、E 两个夹子分别夹到两根线芯的端子上，摇满 3 圈读数。要测两组相间、一组相对地，≥0.5MΩ 合格。";
                case TestStep.Report: return "向考官汇报要讲条理：按先后顺序把四句话点出来。";
                default: return "";
            }
        }

        void BuildToolPick(int correct)
        {
            Label(stageLayer, "选表标题", "点工具卡，取出仪表", 970f, 204f, 600f, 40f, 24, Ink, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < 3; i++)
            {
                float x = 980f + i * 300f;
                var card = PanelBox(stageLayer, "工具" + i, x, 262f, 420f, 600f, PanelHi);
                RoundBox(card.transform, "底图", 20f, 20f, 220f, 280f, Hex("#E8EDF2"), 16f);
                Pic(card.transform, "图", PickSprites[i], 30f, 30f, 200f, 260f);
                Label(card.transform, "名", PickTools[i], 0f, 320f, 260f, 50f, 24, Ink, TextAnchor.MiddleCenter, true);
                Label(card.transform, "用途", i == 0 ? "查通断 / 电压" : i == 1 ? "摇测绝缘电阻" : "测接地电阻", 0f, 368f, 260f, 36f, 18, Muted, TextAnchor.MiddleCenter);
                var img = card;
                img.raycastTarget = true;
                int idx = i;
                HookButton(img, () => TapPick(idx, correct));
            }
        }

        void TapPick(int idx, int correct)
        {
            if (idx != correct)
            {
                ScoreBad(correct == 0 ? "查线路有没有短路，要用万用表的蜂鸣档" : "查绝缘电阻要用兆欧表（摇表），万用表量不了");
                return;
            }
            ScoreGood();
            Sfx(SfxKind.Pop, 0.8f);
            tStep = correct == 0 ? TestStep.Gear : TestStep.Calibrate;
            Toast(correct == 0 ? "取出万用表 · 红表笔插 VΩ，黑表笔插 COM" : "取出兆欧表 · L 接线路，E 接地", ToastKind.Good, 2.4f);
            RefreshStage();
        }

        void TapGear(int g)
        {
            if (tStep != TestStep.Gear) return;
            tGear = g;
            if (g == GearContinuity)
            {
                ScoreGood();
                Toast("已打到蜂鸣档 · 下一步：两表笔短接自检", ToastKind.Good, 2.6f);
                tStep = TestStep.SelfCheck;
            }
            else ScoreBad(g == 0 ? "表还关着呢，先把量程开关打开" : "查线路通断要用蜂鸣档（)))），不是" + GearNames[g]);
            RefreshStage();
        }

        void BuildMultimeter(Transform p)
        {
            const float bx = 1010f, by = 198f, bw = 800f, bh = 660f;
            var body = RoundBox(p, "万用表", bx, by, bw, bh, Hex("#D9622B"), 34f);
            RoundBox(body.transform, "面板", 24f, 24f, bw - 48f, bh - 48f, Hex("#E9E3D7"), 20f);
            var lcd = RoundBox(body.transform, "液晶屏", 60f, 60f, 520f, 170f, Hex("#BFCBAD"), 14f);
            mmText = Label(lcd.transform, "读数", "", 20f, 10f, 480f, 150f, 104, Hex("#1E2A1E"), TextAnchor.MiddleRight, true);
            gearCaption = Label(body.transform, "档位说明", "", 600f, 70f, 170f, 150f, 20, Hex("#3A2A20"), TextAnchor.UpperLeft, true, true);

            // 量程开关：一圈 8 个档位
            const float cx = 330f, cy = 450f, r = 168f;
            CircleBox(body.transform, "旋钮盘", cx, cy, 380f, Hex("#2A2E33"));
            for (int i = 0; i < GearLabels.Length; i++)
            {
                float a = (-90f + i * 45f) * Mathf.Deg2Rad;
                float lx = cx + Mathf.Cos(a) * r, ly = cy + Mathf.Sin(a) * r;
                bool sel = i == tGear;
                var btn = RoundBox(body.transform, "档" + i, lx - 46f, ly - 24f, 92f, 48f, sel ? AccentLight : Hex("#3A4047"), 10f);
                btn.raycastTarget = true;
                int g = i;
                HookButton(btn, () => TapGear(g));
                Label(btn.transform, "字", GearLabels[i], 0f, 0f, 92f, 48f, i == GearContinuity ? 18 : 20, Color.white, TextAnchor.MiddleCenter, true);
            }
            var knob = AtC(body.transform, "旋钮", cx, cy, 170f, 170f);
            CircleBox(knob, "盘", 85f, 85f, 170f, Hex("#50575F"));
            RingBox(knob, "圈", 85f, 85f, 176f, Hex("#1F2429"));
            ImageOf(AtC(knob, "指示", 85f, 34f, 14f, 46f), spRect, Color.white);
            knob.localEulerAngles = new Vector3(0f, 0f, -45f * tGear);

            // 表笔插孔
            string[] jacks = { "20A", "mA", "COM", "VΩ" };
            for (int i = 0; i < 4; i++)
            {
                float jy = 330f + i * 80f;
                CircleBox(body.transform, "孔" + i, 690f, jy, 44f, Hex("#2A2E33"));
                CircleBox(body.transform, "孔芯" + i, 690f, jy, 22f, i == 3 ? Hex("#D8362A") : Hex("#1B1F24"));
                Label(body.transform, "孔名" + i, jacks[i], 560f, jy - 20f, 100f, 40f, 22, Hex("#3A2A20"), TextAnchor.MiddleRight, true);
            }
            Label(p, "表名", "数字万用表", bx, by + bh + 6f, bw, 30f, 20, Muted, TextAnchor.MiddleCenter);
        }

        /// <summary>表笔 / 测试夹：中心是笔尖（夹口），柄朝右下伸出。</summary>
        void BuildTestProbes(Transform p)
        {
            for (int i = 0; i < tProbes.Count; i++)
            {
                var pr = tProbes[i];
                var rt = AtC(p, (tProbesAreClips ? "测试夹" : "表笔") + (i == 0 ? "红" : "黑"), pr.pos.x, pr.pos.y, 96f, 96f);
                pr.rt = rt;
                var hit = ImageOf(rt, spCircle, new Color(1f, 1f, 1f, 0.001f));
                CircleBox(rt, "影", 2f, 3f, 26f, new Color(0f, 0f, 0f, 0.25f));
                CircleBox(rt, "尖", 0f, 0f, 16f, Hex("#C9D2DB"));
                var handle = AtC(rt, "柄", 44f, 44f, tProbesAreClips ? 28f : 20f, tProbesAreClips ? 96f : 124f);
                handle.localEulerAngles = new Vector3(0f, 0f, 45f);
                var hi = ImageOf(handle, spBtn, pr.color);
                hi.type = Image.Type.Sliced;
                var ring = RingBox(rt, "色环", 30f, 30f, 30f, pr.color);
                ring.name = "色环";
                Draggable(hit,
                    onEnd: v => { pr.dragging = false; SnapProbe(pr, v); ProbesMoved(); },
                    onDrag: v => { pr.pos = ClampPage(v); pr.on = null; pr.rt.anchoredPosition = new Vector2(pr.pos.x, -pr.pos.y); ProbesMoved(true); },
                    onClick: v => { },
                    onBegin: v => { pr.dragging = true; pr.on = null; Sfx(SfxKind.Click, 0.4f); });
            }
        }

        static Vector2 ClampPage(Vector2 p)
        {
            return new Vector2(Mathf.Clamp(p.x, 30f, PageW - 30f), Mathf.Clamp(p.y, 120f, 900f));
        }

        void SnapProbe(Probe pr, Vector2 p)
        {
            pr.pos = ClampPage(p);
            Term best = null;
            float bd = 50f;
            foreach (var t in terms)
            {
                if (!t.active || t.serial != boardSerial) continue;
                float d = Vector2.Distance(pr.pos, new Vector2(t.pageX, t.pageY));
                if (d < bd) { bd = d; best = t; }
            }
            pr.on = best;
            if (best != null) pr.pos = new Vector2(best.pageX, best.pageY);
            if (pr.rt != null) pr.rt.anchoredPosition = new Vector2(pr.pos.x, -pr.pos.y);
        }

        bool AnyProbeDragging()
        {
            for (int i = 0; i < tProbes.Count; i++) if (tProbes[i].dragging) return true;
            return false;
        }

        /// <summary>表笔 / 夹子位置变了：判断短接、吸附，并更新读数。</summary>
        void ProbesMoved(bool duringDrag = false)
        {
            if (tProbes.Count < 2) return;
            Probe r = tProbes[0], b = tProbes[1];
            float d = Vector2.Distance(r.pos, b.pos);
            bool touch = d < (tProbesAreClips ? 46f : 36f);
            if (tProbesAreClips)
            {
                ComputeMeggerConfig();
                if (!duringDrag) RefreshStage();
                return;
            }
            if (touch != tTouching)
            {
                tTouching = touch;
                if (touch) Sfx(SfxKind.Beep, 0.9f);
            }
            if (touch && tStep == TestStep.SelfCheck && !tSelfPending)
            {
                tSelfPending = true;
                Toast("两表笔短接，蜂鸣 ✓ 表是好的", ToastKind.Good, 2.4f);
            }
            if (duringDrag) return;

            // 停在两个端子上：读数
            if (tStep == TestStep.Measure && r.on != null && b.on != null && r.on != b.on)
            {
                int cat = PairCategory(r.on, b.on);
                if (cat < 0) Info("这两个螺钉在同一块排上，本来就导通 —— 要测的是不同排之间");
                else if (!tPairDone[cat])
                {
                    tPairDone[cat] = true;
                    ScoreGood();
                    Sfx(SfxKind.Pop, 0.5f);
                    Toast(PairLabel(r.on, b.on) + " " + PairNames[cat] + "：不导通，没有短路 ✓", ToastKind.Good, 2.4f);
                    if (CountDone(tPairDone) >= 4)
                    {
                        tStep = TestStep.Stow;
                        Toast("相间、相零、相地、零地都不导通 ✓ 线路没有短路", ToastKind.Good, 3f);
                    }
                }
            }
            if (tSelfPending && !AnyProbeDragging())
            {
                tSelfPending = false;
                ScoreGood();
                tStep = TestStep.Measure;
            }
            RefreshStage();
        }

        void UpdateTestReadout()
        {
            if (mmText != null && tProbes.Count == 2)
            {
                Probe r = tProbes[0], b = tProbes[1];
                string s = "";
                if (tGear != 0)
                {
                    if (tTouching) s = "0.00";
                    else if (r.on != null && b.on != null && r.on != b.on && PairCategory(r.on, b.on) < 0) s = "0.00";
                    else s = tGear == GearContinuity ? "0L" : "---";
                }
                mmText.text = s;
                gearCaption.text = GearNames[tGear] + (tGear == GearContinuity ? "\n红表笔 VΩ\n黑表笔 COM" : "");
            }
            if (mgText != null)
            {
                string s = "— 摇动手柄 —";
                if (crankHeat > 0.05f)
                {
                    if (mgConfig == "short") s = "0  Ω";
                    else if (mgConfig == "open") s = "∞";
                    else s = "25  MΩ";
                }
                mgText.text = s;
            }
        }

        void StowMeter()
        {
            if (tStep != TestStep.Stow) return;
            ScoreGood();
            Sfx(SfxKind.Clack, 0.7f);
            tGear = 0;
            Toast("摘下表笔、关表，万用表收回工具箱", ToastKind.Good, 2.4f);
            tStep = TestStep.PickMegger;
            RefreshStage();
        }

        // ---- 兆欧表

        void BuildMegger(Transform p)
        {
            const float bx = 990f, by = 208f, bw = 860f, bh = 620f;
            const float fx = 300f, fy = 330f, fr = 215f, px = 760f, py = 250f;
            var body = RoundBox(p, "兆欧表", bx, by, bw, bh, Hex("#2E4A44"), 30f);
            RoundBox(body.transform, "面板", 20f, 20f, bw - 40f, bh - 40f, Hex("#37564E"), 20f);

            // 表头
            RingBox(body.transform, "表圈", fx, fy, fr * 2f + 16f, Hex("#1C2422"));
            CircleBox(body.transform, "表盘", fx, fy, fr * 2f, Hex("#F3EFE2"));
            for (int i = 0; i <= 10; i++)
                RadialTick(body.transform, "刻度" + i, fx, fy, 55f - 11f * i, fr - 38f, i % 5 == 0 ? fr - 12f : fr - 24f, i % 5 == 0 ? 4f : 2.5f, Hex("#2B3440"));
            // 合格区（≥0.5MΩ）
            for (int i = 0; i < 8; i++)
            {
                float p0 = 0.72f + i * 0.035f, p1 = p0 + 0.035f;
                Vector2 q0 = FacePoint(fx, fy, p0, fr - 54f), q1 = FacePoint(fx, fy, p1, fr - 54f);
                Line(body.transform, "合格区", q0.x, q0.y, q1.x, q1.y, 9f, Good);
            }
            ScaleLabel(body.transform, "零", "0", fx, fy, 0f, fr - 78f, 22, Hex("#2B3440"));
            ScaleLabel(body.transform, "半兆", "0.5", fx, fy, 0.72f, fr - 78f, 22, Hex("#1B7A45"));
            ScaleLabel(body.transform, "无穷大", "∞", fx, fy, 1f, fr - 78f, 26, Hex("#2B3440"));
            Label(body.transform, "单位", "MΩ", fx - 30f, fy - 20f, 60f, 26f, 18, Hex("#6B7280"), TextAnchor.MiddleCenter, true);

            // 指针：枢轴在表盘下方
            mgNeedle = AtC(body.transform, "指针", fx, fy + 30f, 10f, fr - 20f);
            mgNeedle.pivot = new Vector2(0.5f, 0f);
            mgNeedle.anchoredPosition = new Vector2(fx, -(fy + 30f));
            ImageOf(mgNeedle, spRect, Hex("#C0271E"));
            CircleBox(body.transform, "枢轴", fx, fy + 30f, 24f, Hex("#1C2422"));
            mgNeedle.SetAsLastSibling();
            mgNeedle.localEulerAngles = new Vector3(0f, 0f, 55f - 110f * needlePos);

            // 读数窗
            var win = RoundBox(body.transform, "读数窗", 560f, 40f, 260f, 80f, Hex("#0F1721"), 12f);
            mgText = Label(win.transform, "读数", "", 10f, 0f, 240f, 80f, 44, Warn, TextAnchor.MiddleCenter, true);

            // 接线柱 L / E / G
            string[] tn = { "L", "E", "G" }, tl = { "L 线路", "E 接地", "G 屏蔽" };
            for (int i = 0; i < 3; i++)
            {
                float tx = 590f + i * 90f;
                CircleBox(body.transform, "柱" + i, tx, 470f, 50f, Hex("#C9A66B"));
                CircleBox(body.transform, "柱芯" + i, tx, 470f, 28f, Hex("#1C2422"));
                Label(body.transform, "柱名" + i, tl[i], tx - 50f, 500f, 100f, 26f, 17, Ink, TextAnchor.MiddleCenter, true);
            }

            // 摇柄：按住画圈
            CircleBox(body.transform, "摇柄座", px, py, 120f, Hex("#1C2422"));
            RingBox(body.transform, "摇柄圈", px, py, 130f, Hex("#8FA69E"));
            crankRt = AtC(body.transform, "摇柄", px, py, 120f, 120f);
            ImageOf(crankRt, spRect, new Color(1f, 1f, 1f, 0.001f));
            CircleBox(crankRt, "轴", 60f, 60f, 34f, Hex("#8FA69E"));
            var arm = AtC(crankRt, "臂", 60f, 32f, 16f, 56f);
            ImageOf(arm, spRect, Hex("#B9C2CC"));
            var grip = RoundBox(crankRt, "柄", 46f, 4f, 28f, 40f, Hex("#E9E3D7"), 12f);
            grip.name = "柄";
            crankRt.localEulerAngles = new Vector3(0f, 0f, crankAngle);
            crankCenter = new Vector2(bx + px, by + py);
            var hit = CircleBox(body.transform, "摇柄区", px, py, 270f, new Color(1f, 1f, 1f, 0.001f));
            Draggable(hit,
                onBegin: v => { crankPrev = CrankAngle(v); },
                onDrag: v =>
                {
                    float a = CrankAngle(v);
                    float delta = Mathf.DeltaAngle(crankPrev, a);
                    crankPrev = a;
                    if (!AnyProbeDragging()) TurnCrank(delta);
                },
                onClick: v => { },
                onEnd: v => { });
            Label(p, "摇柄说明", "按住摇柄画圈摇 · 约 120 转 / 分", bx + 600f, by + 350f, 250f, 30f, 18, Muted, TextAnchor.MiddleCenter);
            Label(p, "表名", "手摇式兆欧表（摇表）", bx, by + bh + 6f, bw, 30f, 20, Muted, TextAnchor.MiddleCenter);

            ComputeMeggerConfig();
        }

        void RadialTick(Transform p, string name, float cx, float cy, float aDeg, float r1, float r2, float thick, Color c)
        {
            float a = aDeg * Mathf.Deg2Rad;
            Line(p, name, cx - Mathf.Sin(a) * r1, cy - Mathf.Cos(a) * r1, cx - Mathf.Sin(a) * r2, cy - Mathf.Cos(a) * r2, thick, c);
        }

        /// <summary>表盘上读数位置 p（0 = 0Ω 在左，1 = ∞ 在右）沿半径 r 的点（相对表体左上角）。</summary>
        static Vector2 FacePoint(float fx, float fy, float p, float r)
        {
            float a = (55f - 110f * p) * Mathf.Deg2Rad;
            return new Vector2(fx - Mathf.Sin(a) * r, fy - Mathf.Cos(a) * r);
        }

        void ScaleLabel(Transform p, string name, string text, float fx, float fy, float pos, float r, int size, Color c)
        {
            Vector2 q = FacePoint(fx, fy, pos, r);
            Label(p, name, text, q.x - 34f, q.y - 15f, 68f, 30f, size, c, TextAnchor.MiddleCenter, true);
        }

        float CrankAngle(Vector2 p)
        {
            return Mathf.Atan2(-(p.y - crankCenter.y), p.x - crankCenter.x) * Mathf.Rad2Deg;
        }

        void TurnCrank(float deltaDeg)
        {
            crankAngle += deltaDeg;
            crankTravel += Mathf.Abs(deltaDeg);
            crankHeat = 1f;
            if (crankRt != null) crankRt.localEulerAngles = new Vector3(0f, 0f, crankAngle);
            while (crankTravel >= 360f)
            {
                crankTravel -= 360f;
                cfgTurns++;
                Sfx(SfxKind.Clack, 0.55f, 0.85f + 0.06f * (cfgTurns % 5));
                if (cfgTurns == mgNeed) RecordMegger();
            }
        }

        /// <summary>根据两个夹子的位置判断当前是开路、短路还是夹在某一对端子上；换了对象就把已摇圈数清零。</summary>
        void ComputeMeggerConfig()
        {
            if (tProbes.Count < 2) return;
            Probe r = tProbes[0], b = tProbes[1];
            string cfg;
            float target;
            int need;
            if (r.on != null && b.on != null && r.on != b.on) { cfg = PairKey(r.on, b.on); target = 0.95f; need = 3; }
            else if (Vector2.Distance(r.pos, b.pos) < 46f) { cfg = "short"; target = 0f; need = 1; }
            else { cfg = "open"; target = 1f; need = 1; }
            if (cfg != mgConfig)
            {
                mgConfig = cfg;
                cfgTurns = 0;
                needleTarget = target;
                mgNeed = need;
            }
        }

        void RecordMegger()
        {
            Probe r = tProbes[0], b = tProbes[1];
            tWantRefresh = true;
            if (tStep == TestStep.Calibrate)
            {
                if (mgConfig == "open" && !tOpenTest)
                {
                    tOpenTest = true;
                    ScoreGood();
                    Toast("开路试验：摇动手柄，指针指向 ∞ ✓", ToastKind.Good, 2.6f);
                }
                else if (mgConfig == "short" && !tShortTest)
                {
                    tShortTest = true;
                    ScoreGood();
                    Toast("短路试验：L、E 短接，指针回零 ✓", ToastKind.Good, 2.6f);
                }
                else Info("校表要做两项：两根线分开摇一次（指 ∞），再把 L、E 夹到一起摇一次（指 0）");
                if (tOpenTest && tShortTest)
                {
                    Toast("开路、短路试验都正常 ✓ 表是好的，可以测绝缘了", ToastKind.Good, 3f);
                    tStep = TestStep.Insulate;
                }
            }
            else if (tStep == TestStep.Insulate)
            {
                if (r.on == null || b.on == null)
                {
                    ScoreBad("先把 L、E 两个夹子分别夹到要测的端子上");
                    return;
                }
                bool pp = IsPhase(r.on) && IsPhase(b.on);
                bool pg = (IsPhase(r.on) && b.on.color == WirePE) || (IsPhase(b.on) && r.on.color == WirePE);
                string key = PairKey(r.on, b.on);
                if (!pp && !pg) ScoreBad("摇绝缘要测相间（L-L）和相对地（L-PE）");
                else if (tInsul.Contains(key)) Info("这一对已经测过了，换一对端子");
                else
                {
                    tInsul.Add(key);
                    ScoreGood();
                    Toast(PairLabel(r.on, b.on) + " 绝缘电阻 25MΩ ≥ 0.5MΩ 合格 ✓", ToastKind.Good, 2.6f);
                    if (tInsul.Count >= 3)
                    {
                        Toast("电缆绝缘电阻全部合格 ✓ 可以向考官汇报了", ToastKind.Good, 3f);
                        tStep = TestStep.Report;
                    }
                }
            }
        }

        void BuildReport(Transform p)
        {
            Label(p, "汇报标题", "向考官汇报", 970f, 204f, 600f, 44f, 26, Ink, TextAnchor.MiddleLeft, true);
            Label(p, "汇报说明", "按先后顺序点出四句话", 970f, 250f, 600f, 34f, 20, Muted);
            reportChips.Clear();
            reportImgs.Clear();
            for (int slot = 0; slot < ReportOrder.Length; slot++)
            {
                int idx = ReportOrder[slot];
                float x = 970f + (slot % 2) * 450f, y = 296f + (slot / 2) * 124f;
                var chip = RoundBox(p, "汇报" + idx, x, y, 420f, 110f, PanelHi, 16f);
                chip.raycastTarget = true;
                var txt = Label(chip.transform, "字", ReportLines[idx], 24f, 0f, 380f, 110f, 24, Ink, TextAnchor.MiddleLeft, true, true);
                int captured = idx;
                HookButton(chip, () => TapReport(captured));
                while (reportChips.Count <= idx) { reportChips.Add(null); reportImgs.Add(null); }
                reportChips[idx] = chip.rectTransform;
                reportImgs[idx] = chip;
                if (idx < tNextReport) chip.color = Good;
            }
            reportLog = Label(p, "汇报记录", "", 970f, 560f, 870f, 300f, 21, Warn, TextAnchor.UpperLeft, false, true);
            string log = "";
            // 已点出的句子按点选顺序显示
            for (int k = 0; k < tNextReport; k++) log += "第 " + (k + 1) + " 句：" + ReportLines[k] + "\n";
            reportLog.text = log;
        }

        void TapReport(int idx)
        {
            if (tStep != TestStep.Report) return;
            if (idx != tNextReport)
            {
                ScoreBad("汇报要讲条理：先报告检查完毕，再说结果，最后请示送电");
                if (reportChips[idx] != null) Shake(reportChips[idx]);
                return;
            }
            tNextReport++;
            ScoreGood();
            Sfx(SfxKind.Pop, 0.7f);
            if (reportImgs[idx] != null) reportImgs[idx].color = Good;
            if (reportLog != null) reportLog.text += "第 " + tNextReport + " 句：" + ReportLines[idx] + "\n";
            if (tNextReport >= ReportLines.Length)
            {
                tStep = TestStep.Done;
                SetTask("线路检查完毕 ✓ 考官答复：可以送电");
                Toast("汇报完毕 ✓ 考官：线路检查合格，按程序申请送电", ToastKind.Good, 3.4f);
                Confetti(false);
                NextStageLater(2f);
            }
        }

        void TickTest(float dt)
        {
            if (crankHeat > 0f) crankHeat = Mathf.Max(0f, crankHeat - dt / 1.1f);
            if (mgNeedle != null)
            {
                if (crankHeat > 0.05f) needlePos = Mathf.MoveTowards(needlePos, needleTarget, dt * 2.6f);
                float wobble = crankHeat > 0.05f ? Mathf.Sin(Time.unscaledTime * 40f) * 0.006f * crankHeat : 0f;
                mgNeedle.localEulerAngles = new Vector3(0f, 0f, 55f - 110f * (needlePos + wobble));
            }
            // 蜂鸣持续响
            if (tTouching && !tProbesAreClips)
            {
                beepTimer -= dt;
                if (beepTimer <= 0f) { Sfx(SfxKind.Beep, 0.5f); beepTimer = 0.45f; }
            }
            if (tWantRefresh && !AnyProbeDragging())
            {
                tWantRefresh = false;
                RefreshStage();
            }
            UpdateTestReadout();
        }

        public string DebugTest()
        {
            int done = 0;
            foreach (var b in tPairDone) if (b) done++;
            return " step=" + tStep + " gear=" + tGear + " pairs=" + done + "/4 open=" + tOpenTest + " short=" + tShortTest + " insul=" + tInsul.Count + " report=" + tNextReport + " cfg=" + mgConfig;
        }

#if UNITY_EDITOR
        public string TestPick(int idx)
        {
            TapPick(idx, tStep == TestStep.PickMeter ? 0 : 1);
            return DebugTest();
        }

        public string TestGear(int g)
        {
            TapGear(g);
            return DebugTest();
        }

        /// <summary>which：0 红 1 黑；termId 为空表示拖回原位；两支都传 "touch" 表示短接。</summary>
        public string TestProbeTo(int which, string termId)
        {
            EnsureTestProbes(tStep >= TestStep.Calibrate);
            var pr = tProbes[which];
            pr.dragging = true;
            if (termId == "touch")
            {
                pr.on = null;
                pr.pos = new Vector2(860f, 800f) + (which == 0 ? Vector2.zero : new Vector2(10f, 6f));
            }
            else if (termId == "")
            {
                pr.on = null;
                pr.pos = pr.home;
            }
            else SnapProbe(pr, new Vector2(termMap[termId].pageX, termMap[termId].pageY));
            pr.dragging = false;
            ProbesMoved();
            return DebugTest();
        }

        public string TestCrank(int turns)
        {
            for (int i = 0; i < turns; i++) TurnCrank(360f);
            return DebugTest();
        }

        public string TestReport(int idx)
        {
            TapReport(idx);
            return DebugTest();
        }

        public string TestStow()
        {
            StowMeter();
            return DebugTest();
        }
#endif
    }
}
