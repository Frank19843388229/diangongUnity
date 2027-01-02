using System.Collections.Generic;
using UnityEngine;
using K31Shared;
using UnityEngine.UI;

namespace K3301
{
    public partial class K3301SitePowerLevel
    {
        // ------------------------------------------------------------ 阶段 3：开箱检查
        // 视频第三步：打开总配电箱 → 箱体地排 / 箱门黄绿地线 → 元器件安装牢固 → 漏电保护器试验。
        bool rcdTested, rcdResetOk;
        RectTransform doorRt, lugRt, doorHandleRt;
        Vector2 lugHome;
        BoxView inspectZ;
        readonly Image[] inspectChecks = new Image[4];
        readonly List<RectTransform> inspectMarks = new List<RectTransform>();
        readonly List<Vector2> inspectMarkBase = new List<Vector2>();
        Text inspectTitle, inspectBody;
        static readonly string[] InspectItems = { "打开总配电箱箱门", "箱门黄绿地线接牢", "元器件卡牢在导轨上", "漏电保护器试验" };

        void EnterInspect()
        {
            rcdTested = false;
            rcdResetOk = false;
            inspectDone = false;
            testHitRt = null;
            doorRt = null;
            lugRt = null;
            doorHandleRt = null;
            inspectMarks.Clear();
        }

        bool InspectIssuesFixed
        {
            get { return doorPeFixed && boxGroundFixed && breakerSeated; }
        }

        void BuildInspect()
        {
            BeginBoard();
            switchesClickable = true;
            switchClick = InspectSwitchTap;
            testClick = InspectTestTap;
            boardK = 1.15f;
            inspectZ = PlaceBox(BoxKind.Z, 60f, 196f, boardK);
            EndBoard();
            if (!doorOpen) BuildDoor(inspectZ);
            Switch rcd = FindSwitch("Z_RCD");
            if (rcd != null) RefreshSwitch(rcd, false);

            // 检查单
            PanelBox(stageLayer, "检查单", 660f, 196f, 580f, 282f, Panel);
            Label(stageLayer, "检查单标题", "开箱检查单", 688f, 208f, 400f, 36f, 24, Ink, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < 4; i++)
            {
                float y = 258f + i * 52f;
                inspectChecks[i] = CircleBox(stageLayer, "检查" + i, 712f, y + 18f, 30f, Hex("#2A3B4F"));
                Label(stageLayer, "检查项" + i, InspectItems[i], 740f, y, 480f, 36f, 21, Muted, TextAnchor.MiddleLeft);
            }

            // 要点卡
            PanelBox(stageLayer, "要点", 660f, 498f, 580f, 300f, PanelHi);
            inspectTitle = Label(stageLayer, "要点标题", "", 688f, 512f, 524f, 40f, 24, Warn, TextAnchor.MiddleLeft, true);
            inspectBody = Label(stageLayer, "要点正文", "", 688f, 560f, 524f, 226f, 21, Ink, TextAnchor.UpperLeft, false, true);

            // 考试口述
            PanelBox(stageLayer, "口述", 1270f, 196f, 620f, 602f, Panel);
            Label(stageLayer, "口述标题", "考官常问", 1298f, 210f, 400f, 36f, 24, Ink, TextAnchor.MiddleLeft, true);
            Label(stageLayer, "口述正文",
                "· 施工现场临时用电采用 TN-S 接零保护系统，三级配电、两级漏电保护。\n\n" +
                "· 总配电箱和开关箱的漏电保护器，额定剩余电流动作电流和动作时间要能有效配合（上级动作电流更大、动作时间更长）。\n\n" +
                "· 箱体与箱门都要用黄绿双色线可靠接地，元器件必须卡牢在导轨上。\n\n" +
                "· 检查前先断电、验电，挂上「禁止合闸，有人工作」标示牌。",
                1298f, 258f, 564f, 520f, 21, Muted, TextAnchor.UpperLeft, false, true);

            CollectMarks();
            if (doorOpen && !doorPeFixed) BuildLug();
            RefreshInspect();
        }

        void CollectMarks()
        {
            inspectMarks.Clear();
            inspectMarkBase.Clear();
            string[] names = { "接地标记", "地线标记", "松动标记" };
            for (int i = 0; i < names.Length; i++)
            {
                var m = FindInBox(BoxKind.Z, names[i]);
                if (m != null) { inspectMarks.Add(m.rectTransform); inspectMarkBase.Add(m.rectTransform.anchoredPosition); }
            }
            var ground = FindInBox(BoxKind.Z, "接地标记");
            if (ground != null && FindDeep(inspectZ.rt, "接地点击区") == null)
            {
                var hit = ImageOf(AtC(ground.transform.parent, "接地点击区", ground.rectTransform.anchoredPosition.x, -ground.rectTransform.anchoredPosition.y, 90f, 90f), spRect, new Color(1f, 1f, 1f, 0.001f));
                Draggable(hit, null, null, p => FixBoxGround());
            }
        }

        void BuildDoor(BoxView z)
        {
            float k = z.k;
            float w = z.w - 8f * k, h = z.h - 8f * k;
            var rt = At(z.rt, "箱门", 4f * k, 4f * k, w, h);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(4f * k, -(4f * k + h * 0.5f));
            doorRt = rt;
            var shell = SlicePic(rt, "门板", "K3301/tex_box_yellow", 40, 0f, 0f, w, h, Color.white, 40f / (BoxPad * k));
            shell.raycastTarget = true;
            SlicePic(rt, "门板内衬", "K3301/tex_box_gray", 40, 18f * k, 18f * k, w - 36f * k, h - 36f * k, Color.white, 40f / (18f * k));

            // 观察窗里的三个指示灯
            var win = RoundBox(rt, "观察窗", w * 0.16f, h * 0.10f, w * 0.68f, h * 0.12f, Hex("#151A20"), 12f * k);
            float winW = w * 0.68f, winH = h * 0.12f;
            Color[] lamp = { Hex("#E2574C"), Hex("#2FBF71"), Hex("#F2C94C") };
            for (int i = 0; i < 3; i++) CircleBox(win.transform, "灯" + i, winW * (0.2f + 0.3f * i), winH * 0.5f, winH * 0.56f, lamp[i]);
            Label(rt, "灯说明", "电源        运行        试验", w * 0.12f, h * 0.23f, w * 0.76f, 24f * k, Mathf.Max(9, Mathf.RoundToInt(15f * k)), LightInk, TextAnchor.MiddleCenter);

            // 警示贴与门牌
            var warn = CircleBox(rt, "警示贴", w * 0.5f, h * 0.44f, 150f * k, Hex("#F5B31B"));
            Pic(warn.transform, "闪电", "K3301/ui_bolt", 22f * k, 22f * k, 106f * k, 106f * k).color = Hex("#1B1E22");
            Label(rt, "门牌", "总 配 电 箱", w * 0.1f, h * 0.58f, w * 0.8f, 50f * k, Mathf.Max(12, Mathf.RoundToInt(30f * k)), LightInk, TextAnchor.MiddleCenter, true);
            Label(rt, "门牌2", "禁止带电作业 · 闲人免动", w * 0.1f, h * 0.58f + 54f * k, w * 0.8f, 30f * k, Mathf.Max(9, Mathf.RoundToInt(17f * k)), Hex("#6B5A1E"), TextAnchor.MiddleCenter, true);
            for (int i = 0; i < 3; i++) CircleBox(rt, "铰链" + i, 10f * k, h * (0.2f + 0.3f * i), 14f * k, Hex("#8C6A14"));

            // 门把手：点一下或向左拖开
            var handle = RoundBox(rt, "门把手", w - 40f * k, h * 0.40f, 22f * k, 120f * k, Hex("#A6B0BA"), 9f * k);
            RoundBox(handle.transform, "把手槽", 5f * k, 14f * k, 12f * k, 92f * k, Hex("#5C6670"), 5f * k);
            var hit = AtC(rt, "把手点击区", w - 29f * k, h * 0.40f + 60f * k, 110f * k, 190f * k);
            var hi = ImageOf(hit, spRect, new Color(1f, 1f, 1f, 0.001f));
            doorHandleRt = hit;
            K31Drag drag = null;
            drag = Draggable(hi,
                onEnd: p => { if (drag.Last.x - p.x > 50f) OpenDoor(); },
                onClick: p => OpenDoor());
        }

        void OpenDoor()
        {
            if (doorOpen || doorRt == null) return;
            doorOpen = true;
            doorHandleRt = null;
            Sfx(SfxKind.Whoosh, 0.9f);
            var rt = doorRt;
            ScoreGood();
            BurstAt(PageOf(rt).x, PageOf(rt).y, 0);
            Tween(0.5f, v => { if (rt != null) rt.localScale = new Vector3(Mathf.Max(0.001f, 1f - v), 1f, 1f); },
                () => { if (rt != null) rt.gameObject.SetActive(false); AfterDoorOpen(); }, false);
        }

        void AfterDoorOpen()
        {
            // 检查漏保前先把开关合上
            Switch rcd = FindSwitch("Z_RCD");
            if (rcd != null) { rcd.on = true; RefreshSwitch(rcd, true); }
            CollectMarks();
            if (!doorPeFixed) BuildLug();
            RefreshInspect();
        }

        /// <summary>耷拉着的箱门接地线线鼻子（可拖到 PE 排上）。</summary>
        void BuildLug()
        {
            if (inspectZ == null) return;
            lugHome = inspectZ.Point(256f, 318f);
            lugRt = AtC(termLayer, "门地线鼻子", lugHome.x, lugHome.y, 80f, 80f);
            Pic(lugRt, "图", "K3301/lug_copper", 2f, 2f, 76f, 76f).rectTransform.localEulerAngles = new Vector3(0f, 0f, 125f);
            var hi = ImageOf(lugRt, spCircle, new Color(1f, 1f, 1f, 0.001f));
            RectTransform rt = lugRt;
            Draggable(hi,
                // 拖拽回调给的是页面坐标（y 向下），anchoredPosition 的 y 向上，要取反，否则线鼻子一拖就飞出屏幕上方
                onDrag: p => { if (rt != null) rt.anchoredPosition = new Vector2(p.x, -p.y); },
                onEnd: p =>
                {
                    Vector2 target = inspectZ.Point(262f, 208f);
                    if (Vector2.Distance(p, target) < 100f) FixDoorPe();
                    else
                    {
                        ScoreBad("把黄绿双色线的线鼻子接到箱内的 PE 排上");
                        Vector2 from = rt.anchoredPosition;
                        Vector2 home = new Vector2(lugHome.x, -lugHome.y);
                        Tween(0.25f, v => { if (rt != null) rt.anchoredPosition = Vector2.Lerp(from, home, v); });
                    }
                });
        }

        void FixDoorPe()
        {
            doorPeFixed = true;
            lugRt = null;
            ScoreGood();
            Sfx(SfxKind.Clack, 0.6f);
            Toast("箱门黄绿地线已接牢：箱门与箱体之间必须用黄绿双色线跨接", ToastKind.Good);
            RefreshStage();
        }

        void FixBoxGround()
        {
            if (boxGroundFixed) return;
            boxGroundFixed = true;
            ScoreGood();
            Switch rcd = FindSwitch("Z_RCD");
            Vector2 p = inspectZ.Point(222f, 430f);
            Spark(p.x, p.y, new Color(1f, 0.85f, 0.4f, 1f));
            Toast("PE 排已用黑色接地线与接地极可靠连接（重复接地）", ToastKind.Good);
            RefreshStage();
        }

        void InspectSwitchTap(Switch s)
        {
            if (s.id != "Z_RCD") { Info("检查阶段只对总配电箱的漏电保护器操作"); return; }
            if (!breakerSeated)
            {
                breakerSeated = true;
                var rt = s.rt;
                Vector2 from = rt.anchoredPosition;
                Vector2 to = from - new Vector2(6f * boardK, 10f * boardK);
                float a0 = rt.localEulerAngles.z;
                Sfx(SfxKind.Clack, 0.8f);
                Tween(0.22f, v =>
                {
                    if (rt == null) return;
                    rt.anchoredPosition = Vector2.Lerp(from, to, v);
                    rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(a0, 0f, v));
                }, () =>
                {
                    if (rt != null) Pop(rt, 0.08f);
                    Vector2 p = PageOf(rt);
                    BurstAt(p.x, p.y, 0);
                });
                ScoreGood();
                Toast("元器件已卡牢在导轨上 ✓", ToastKind.Good);
                var mark = FindInBox(BoxKind.Z, "松动标记");
                if (mark != null) mark.gameObject.SetActive(false);
                inspectMarks.Clear();
                RefreshInspect();
                return;
            }
            if (rcdTested && !rcdResetOk && !s.on)
            {
                rcdResetOk = true;
                s.on = true;
                s.tripped = false;
                RefreshSwitch(s, true);
                Sfx(SfxKind.Clack, 0.7f);
                ScoreGood();
                Toast("漏电保护器已复位合闸 ✓", ToastKind.Good);
                RefreshInspect();
                return;
            }
            Info(s.on ? "漏电保护器已在合闸位置" : "按一下手柄即可合闸");
        }

        void InspectTestTap(Switch s)
        {
            if (s.id != "Z_RCD") return;
            if (!InspectIssuesFixed) { Info("先把箱门地线、箱体接地和松动的元器件处理好"); return; }
            if (rcdTested) { Info("已经试验过了，按手柄复位"); return; }
            rcdTested = true;
            s.on = false;
            s.tripped = true;
            RefreshSwitch(s, true);
            Sfx(SfxKind.Trip, 0.9f);
            Vector2 p = PageOf(s.rt);
            FloatText(p.x, p.y - 60f, "咔嗒", Warn);
            Spark(p.x, p.y + 20f, new Color(1f, 0.7f, 0.3f, 1f));
            ScoreGood();
            Toast("按「T」试验按钮，漏电保护器可靠跳闸！按一下蓝色手柄复位", ToastKind.Good, 3.6f);
            RefreshInspect();
        }

        /// <summary>试验按钮在处理完三处隐患后才可按：这时才给它挂点击区。</summary>
        void EnableTestButton()
        {
            Switch rcd = FindSwitch("Z_RCD");
            if (rcd == null || rcd.rt == null) return;
            // 点击区必须挂在器件节点下并晚于整块器件的点击区创建，才能叠在它上面
            if (rcd.rt.Find("试验点击区") != null) return;
            var hit = AtC(rcd.rt, "试验点击区", rcd.w * 0.55f * boardK, rcd.h * 0.30f * boardK, rcd.w * 0.30f * boardK + 30f * boardK, rcd.h * 0.09f * boardK + 36f * boardK);
            var hi = ImageOf(hit, spRect, new Color(1f, 1f, 1f, 0.001f));
            Draggable(hi, null, null, p => InspectTestTap(rcd));
            testHitRt = hit;
        }

        RectTransform testHitRt;

        void RefreshInspect()
        {
            bool[] done = { doorOpen, doorPeFixed, breakerSeated, rcdTested && rcdResetOk };
            for (int i = 0; i < 4; i++)
            {
                if (inspectChecks[i] == null) continue;
                inspectChecks[i].color = done[i] ? Good : Hex("#2A3B4F");
                var lbl = stageLayer.Find("检查项" + i);
                if (lbl != null) lbl.GetComponent<Text>().color = done[i] ? Ink : Muted;
            }
            if (inspectTitle == null) return;

            if (!doorOpen)
            {
                SetTask("拉开总配电箱的箱门：点门把手，或按住向左拖");
                inspectTitle.text = "先断电、挂牌，再开箱";
                inspectBody.text = "作业前总开关必须断开，挂上「禁止合闸，有人工作」标示牌。\n\n打开箱门，检查箱体接地、箱门跨接线、元器件是否牢固，再试验漏电保护器。";
                if (doorHandleRt != null) GuideTo(doorHandleRt, 20f);
                return;
            }
            if (!InspectIssuesFixed)
            {
                var list = new List<string>();
                if (!doorPeFixed) list.Add("箱门黄绿地线脱开");
                if (!boxGroundFixed) list.Add("箱体接地线缺失");
                if (!breakerSeated) list.Add("漏电保护器没卡牢");
                SetTask("处理箱内的 " + list.Count + " 处问题：" + string.Join("、", list.ToArray()));
                inspectTitle.text = "箱内检查";
                inspectBody.text = "· 黄绿地线的线鼻子：拖到箱内 PE 排上压紧。\n· 橙色感叹号处：箱体接地线缺失，点一下补接。\n· 翘着的漏电保护器：点一下把它卡牢在导轨上。";
                Transform g = null;
                if (!doorPeFixed && lugRt != null) g = lugRt;
                else
                {
                    var m = FindInBox(BoxKind.Z, !boxGroundFixed ? "接地标记" : "松动标记");
                    if (m == null) m = FindInBox(BoxKind.Z, "松动标记");
                    if (m != null) g = m.rectTransform;
                }
                if (g != null) GuideTo(g, 16f);
                return;
            }
            if (!rcdTested)
            {
                EnableTestButton();
                SetTask("按漏电保护器上的橙色「T」试验按钮，看它会不会跳闸");
                inspectTitle.text = "漏电保护器试验";
                inspectBody.text = "按住「T」按钮相当于模拟漏电：合格的漏电保护器会立刻跳闸。\n\n总配电箱与开关箱两级漏保的额定剩余电流动作时间要能有效配合。";
                if (testHitRt != null) GuideTo(testHitRt, 14f);
                return;
            }
            if (!rcdResetOk)
            {
                Switch rcd = FindSwitch("Z_RCD");
                SetTask("漏电保护器跳闸了：按一下蓝色手柄复位");
                inspectTitle.text = "复位";
                inspectBody.text = "试验跳闸后要把手柄推回合闸位置，漏电保护器才能继续保护线路。";
                if (rcd != null && rcd.lever != null) GuideTo(rcd.rt, 10f);
                return;
            }
            GuideOff();
            SetTask("开箱检查完成 ✓");
            inspectTitle.text = "检查完成";
            inspectBody.text = "箱体接地可靠、箱门跨接线完好、元器件牢固、漏电保护器动作正常。";
            if (!inspectDone)
            {
                inspectDone = true;
                NextStageLater(1.2f);
            }
        }

        bool inspectDone;

        void TickInspect(float dt)
        {
            // 感叹号标记上下轻微跳动，吸引注意
            float bob = Mathf.Sin(Time.unscaledTime * 5f) * 4f;
            for (int i = 0; i < inspectMarks.Count; i++)
            {
                var m = inspectMarks[i];
                if (m == null || !m.gameObject.activeSelf || i >= inspectMarkBase.Count) continue;
                m.anchoredPosition = inspectMarkBase[i] + new Vector2(0f, bob);
            }
        }
    }
}
