using System;
using UnityEngine;
using K31Shared;
using UnityEngine.UI;

namespace K3102
{
    public partial class K3102WindingLevel
    {
        // ============================================================ 阶段 8：1# 变压器低压绕组对地绝缘测试
        // 兆欧表交互参考 Scene2（MegohmmeterFlow）：
        //   开路试验（∞）→ 短路试验（0）→ 夹到测点摇表 → 读数判定。
        //   第一步不需要拖表笔接 L/E，直接点击摇柄开始。
        //   点一下摇柄持续摇（约 120 r/min），静止时指针自由垂落、读数 —。
        // 外观也按 Scene2：兆欧表居中放大、顶部 L/E 接线柱接红黑球头表笔、
        // 摇柄在表体下方（握把保持竖直随摇臂摆动）、转速显示在表体下方。

        const float TestSceneX = 520f, TestSceneY = ContentY + 12f;
        const float TestSpinMax = 720f;          // 120 r/min → 720°/s
        const float TestSpinMin = 540f;          // 最低有效转速（0.75 倍）
        const float TestSpinUp = 0.45f;
        const float TestSpinDown = 0.90f;
        const float TestInfAngle = 38f;
        const float TestZeroAngle = -41f;
        const float TestShortDist = 60f;
        const float TestTermSnap = 130f;
        const float TestPointSnap = 130f;
        const float TestPointPad = 45f;          // 测试点卡片四周额外放宽的命中范围
        const float TestResultMohm = 500f;       // 1# 变压器低压绕组对地绝缘电阻（≥0.5MΩ 合格）
        const float TestPassMohm = 0.5f;

        // 表体（沿用 Scene2 实物贴图 277×432 的比例放大 1.227 倍）
        const float BodyW = 340f, BodyH = 530f;
        const float BodyX = 130f, BodyY = 84f;
        const float BodyCx = BodyX + BodyW * 0.5f;         // 300
        const float BodyCy = BodyY + BodyH * 0.5f;         // 305

        // 右场景内局部坐标（scene 左上角原点）
        static readonly Vector2 TestTermL = new Vector2(BodyCx - 66f, BodyY + 64f);      // L 接线柱（贴图里接线柱的实际中心）
        static readonly Vector2 TestTermE = new Vector2(BodyCx + 63f, BodyY + 64f);      // E 接线柱
        // 摇柄轴心：表体贴图实际内容下沿（432px 高里内容到 ~354px，底部 78px 是透明边），
        // 轴心压在表体下沿上一点，摇柄与兆欧表连成一体（不能按 BodyY+BodyH 算，否则会被透明边隔开）
        static readonly Vector2 TestCrankC = new Vector2(BodyCx, BodyY + BodyH * (354f / 432f) - 12f);
        static readonly Vector2 TestParkR = new Vector2(BodyCx - 108f, 114f);            // 红表笔接好后的挂位
        static readonly Vector2 TestParkB = new Vector2(BodyCx + 108f, 114f);            // 黑表笔接好后的挂位
        static readonly Vector2 TestClipStartR = new Vector2(74f, 600f);
        static readonly Vector2 TestClipStartB = new Vector2(196f, 600f);
        static readonly Vector2 TestWindingPt = new Vector2(884f, 455f);                 // 低压绕组测试点
        static readonly Vector2 TestGroundPt = new Vector2(1200f, 575f);                 // 接地 PE 测试点

        const int WireSegs = 10;
        Vector2 testRedLocal, testBlackLocal;
        RectTransform testNeedleRt, testBodyRt, testCrankRt, testCrankGripRt, testCrankArmRt;
        RectTransform testCrankHubRt, testCrankRingRt;
        bool testCrankFront = true;
        RectTransform testRedClipRt, testBlackClipRt, testDoneBtnRt, testGuideRt;
        Image[] testWireRedSegs, testWireBlackSegs;
        Text testReadingText, testRpmText, testRecordText;
        Image testCrankHit;

        static Vector2 TestLocalToPage(Vector2 local) => new Vector2(TestSceneX + local.x, TestSceneY + local.y);
        static Vector2 TestPageToLocal(Vector2 page) => new Vector2(page.x - TestSceneX, page.y - TestSceneY);

        // ------------------------------------------------------------ 绘制

        void BuildTest()
        {
            testNeedleRt = testBodyRt = testCrankRt = testCrankGripRt = testCrankArmRt = null;
            testCrankHubRt = testCrankRingRt = null;
            testCrankFront = true;
            testRedClipRt = testBlackClipRt = testDoneBtnRt = testGuideRt = null;
            testWireRedSegs = testWireBlackSegs = null;
            testReadingText = testRpmText = testRecordText = null;
            testCrankHit = null;

            BuildTestSidePanel();
            BuildTestScene();
            BuildTestGuide();
        }

        void BuildTestSidePanel()
        {
            var side = PanelBox(stageLayer, "测试单", 40f, ContentY + 12f, 456f, ContentH - 24f, Panel);
            Label(side.transform, "标题", "绝缘测试", 20f, 12f, 300f, 36f, 24, Ink, TextAnchor.MiddleLeft, true);
            Label(side.transform, "副题", "1# 变压器低压绕组对地绝缘", 20f, 50f, 420f, 30f, 17, AccentLight, TextAnchor.MiddleLeft, true);

            bool openOk = testPhase >= 2;
            bool shortOk = testPhase >= 3;
            bool measureOk = testPhase >= 4;
            string[] steps = { "开路试验：指针指 ∞", "短路试验：指针指 0", "摇测绕组对地绝缘" };
            bool[] flags = { openOk, shortOk, measureOk };
            for (int i = 0; i < 3; i++)
            {
                float y = 100f + i * 62f;
                var row = RoundBox(side.transform, "项" + i, 18f, y, 420f, 52f, flags[i] ? Hex("#163A2E") : Hex("#1B3350"), 10f);
                CircleBox(row.transform, "点", 28f, 26f, 26f, flags[i] ? Good : Hex("#33475C"));
                Label(row.transform, "文字", (i + 1) + ". " + steps[i], 52f, 0f, 356f, 52f, 16, flags[i] ? Good : Ink, TextAnchor.MiddleLeft, flags[i], true);
            }

            var rec = PanelBox(side.transform, "测量记录", 18f, 370f, 420f, 250f, PanelHi);
            Label(rec.transform, "记录标题", "测量记录", 14f, 8f, 380f, 30f, 18, Ink, TextAnchor.MiddleLeft, true);
            string recText;
            if (testPhase < 3) recText = "兆欧表使用前检查完成后\n再摇测低压绕组对地绝缘";
            else if (testPhase < 4) recText = "把红夹(L)夹到低压绕组测点\n把黑夹(E)夹到接地测点，摇表 1 秒";
            else recText = "低压绕组对地绝缘电阻：" + ValueText(TestResultMohm) + " MΩ\n≥ 0.5 MΩ，绝缘合格 ✓";
            testRecordText = Label(rec.transform, "记录正文", recText, 14f, 42f, 392f, 100f, 17, testPhase >= 4 ? Good : Muted, TextAnchor.UpperLeft, false, true);

            var live = RoundBox(rec.transform, "实时读数", 14f, 160f, 392f, 74f, Hex("#0F1721"), 10f);
            Label(live.transform, "名", "表盘读数", 14f, 0f, 150f, 74f, 16, Muted, TextAnchor.MiddleLeft);
            Label(live.transform, "值", testReading + " MΩ", 150f, 0f, 226f, 74f, 26, Warn, TextAnchor.MiddleRight, true);

            var btn = TextButton(side.transform, "完成按钮", "K3201/ui_next",
                testPhase >= 4 ? "完成 · 下一步 →" : "还差 " + (3 - ((openOk ? 1 : 0) + (shortOk ? 1 : 0) + (measureOk ? 1 : 0))) + " 步",
                18f, 680f, 420f, 76f, testPhase >= 4 ? Good : Hex("#3B4E63"), () =>
                {
                    if (testPhase >= 4) { ScoreGood(); NextStageLater(0.5f); }
                    else Toast("先完成绝缘测试", ToastKind.Warn, 1.6f);
                });
            if (testPhase >= 4) testDoneBtnRt = btn.rectTransform;
        }

        void BuildTestScene()
        {
            var scene = PanelBox(stageLayer, "绝缘测试现场", TestSceneX, TestSceneY, 1368f, ContentH - 24f, Hex("#E9EEF4"));
            Label(scene.transform, "场景名", "1# 变压器低压侧 · 兆欧表绝缘测试（10/0.4kV）", 740f, 6f, 610f, 28f, 16, Hex("#334A60"), TextAnchor.MiddleLeft, true);

            // 兆欧表卡片底（白色圆角卡片，贴近 Scene2 的展示效果）
            var meterCard = PanelBox(scene.transform, "兆欧表卡片", 0f, 0f, 700f, 788f, Hex("#F7FAFD"));
            // 标题条
            Label(meterCard.transform, "表卡标题", "兆 欧 表", 170f, 26f, 320f, 44f, 28, Hex("#1E3A4A"), TextAnchor.MiddleCenter, true);
            Line(meterCard.transform, "标题线", 110f, 74f, 550f, 74f, 3f, Hex("#3F8F7A"));

            // ---- 表体（沿用 Scene2 实物贴图）
            testBodyRt = At(meterCard.transform, "兆欧表表体", BodyX, BodyY, BodyW, BodyH);
            Pic(testBodyRt, "图", "K3102/megger_body", 0f, 0f, BodyW, BodyH);

            // 表盘指针：轴心在表盘弧线上方，朝下扫（0 在左、∞ 在右），静止时垂落
            Vector2 pivotLocal = new Vector2(BodyCx - 2f, BodyCy - 107f);
            const float needleLen = 147f;
            testNeedleRt = AtC(meterCard.transform, "指针", pivotLocal.x, pivotLocal.y, 5f, needleLen);
            testNeedleRt.pivot = new Vector2(0.5f, 1f);
            testNeedleRt.anchoredPosition = new Vector2(pivotLocal.x, -pivotLocal.y);
            ImageOf(testNeedleRt, spRect, Hex("#C0271E"));
            CircleBox(meterCard.transform, "指针轴", pivotLocal.x, pivotLocal.y, 14f, Hex("#1C2422"));

            // 读数（表盘下沿小字）
            testReadingText = Label(meterCard.transform, "表盘读数", "—", BodyCx - 70f, BodyCy + 66f, 140f, 28f, 20, Hex("#2A1E14"), TextAnchor.MiddleCenter, true);

            // L / E 接线柱标记
            Label(meterCard.transform, "L名", "L", TestTermL.x - 40f, TestTermL.y - 12f, 80f, 24f, 15, Hex("#B83227"), TextAnchor.MiddleCenter, true);
            Label(meterCard.transform, "E名", "E", TestTermE.x - 40f, TestTermE.y - 12f, 80f, 24f, 15, Hex("#1E2D3C"), TextAnchor.MiddleCenter, true);

            // ---- 摇柄（表体下方，绕竖轴 Y 转动：握把始终竖直，随摇臂左右摆动并按纵深轻微上下，同 Scene2）
            Vector2 hub = TestCrankC;
            testCrankHubRt = CircleBox(meterCard.transform, "摇柄座", hub.x, hub.y, 44f, Hex("#1C2422")).rectTransform;
            testCrankRingRt = RingBox(meterCard.transform, "摇柄圈", hub.x, hub.y, 54f, Hex("#8FA69E")).rectTransform;
            var arm = AtC(meterCard.transform, "摇臂", hub.x, hub.y, 10f, 10f);
            ImageOf(arm, spRect, Hex("#B9C2CC"));
            testCrankArmRt = arm;
            var grip = AtC(meterCard.transform, "握把", hub.x, hub.y, 28f, 52f);
            var gripImg = ImageOf(grip, spBtn, Hex("#C9D1D6"));
            gripImg.type = Image.Type.Sliced;
            testCrankGripRt = grip;
            testCrankRt = arm;

            testCrankHit = CircleBox(meterCard.transform, "摇柄热区", hub.x, hub.y, 190f, new Color(1f, 1f, 1f, 0.001f));
            Draggable(testCrankHit, onClick: p => ToggleTestCrank());
            Label(meterCard.transform, "摇柄说明", "点一下摇柄开始摇 · 约 120 转 / 分", hub.x - 190f, hub.y + 158f, 380f, 28f, 15, Hex("#334A60"), TextAnchor.MiddleCenter, true);
            testRpmText = Label(meterCard.transform, "转速", "0 r/min", hub.x - 90f, hub.y + 186f, 180f, 28f, 18, Hex("#8A5A00"), TextAnchor.MiddleCenter, true);

            // ---- 1# 变压器低压侧
            var cab = DrawCabinet(scene.transform, "1#变压器", 730f, 40f, 620f, 660f, "1# 变压器", "", true);
            Label(cab.transform, "副铭牌", "10/0.4kV · 低压侧", 10f, 38f, 596f, 22f, 14, Hex("#54687C"), TextAnchor.MiddleCenter, true);
            RoundBox(cab, "器身", 30f, 96f, 170f, 128f, Hex("#9AA7B4"), 8f);
            Label(cab.transform, "器名字", "1# 变压器器身", 30f, 228f, 170f, 26f, 14, Hex("#1E2D3C"), TextAnchor.MiddleCenter, true);
            Label(cab.transform, "低压字", "低压绕组 0.4kV", 30f, 270f, 170f, 28f, 16, Hex("#1E2D3C"), TextAnchor.MiddleLeft, true);
            for (int i = 0; i < 3; i++)
            {
                float cx = 280f + i * 88f;
                CircleBox(cab, "出线" + i, cx, 150f, 32f, i == 0 ? Hex("#F2C01A") : i == 1 ? Hex("#22A64B") : Hex("#E03A2F"));
                Label(cab.transform, "相" + i, "ABC".Substring(i, 1), cx - 20f, 170f, 40f, 24f, 14, Hex("#334A60"), TextAnchor.MiddleCenter, true);
            }
            Line(cab, "母线", 280f, 190f, 456f, 190f, 6f, Hex("#B83227"));
            Line(cab, "引线横", 280f, 190f, 154f, 190f, 6f, Hex("#B83227"));
            Line(cab, "引线竖", 154f, 190f, 154f, 360f, 6f, Hex("#B83227"));

            // 低压绕组测试点
            Vector2 windingLocal = TestWindingPt - new Vector2(730f, 40f);
            var winding = RoundBox(cab, "绕组测点", windingLocal.x - 120f, windingLocal.y - 55f, 240f, 110f, testRedDone ? Hex("#D8F3E4") : Hex("#FFF4D6"), 12f);
            Label(winding.transform, "标题", "低压绕组 测试点", 6f, 10f, 228f, 34f, 17, Hex("#1E2D3C"), TextAnchor.MiddleCenter, true);
            Label(winding.transform, "状态", testRedDone ? "红夹 L 已夹上 ✓" : "把红夹拖到这里", 6f, 52f, 228f, 36f, 14, testRedDone ? Hex("#14532D") : Hex("#8A4A08"), TextAnchor.MiddleCenter, true);

            // 接地测试点
            Vector2 groundLocal = TestGroundPt - new Vector2(730f, 40f);
            var ground = RoundBox(cab, "接地测点", groundLocal.x - 90f, groundLocal.y - 55f, 180f, 110f, testBlackDone ? Hex("#D8F3E4") : Hex("#E8F1FA"), 12f);
            Line(cab, "接地线", windingLocal.x + 120f, groundLocal.y, groundLocal.x - 90f, groundLocal.y, 5f, Hex("#1E9E54"));
            Label(ground.transform, "标题", "接地 PE", 6f, 10f, 168f, 34f, 17, Hex("#1E2D3C"), TextAnchor.MiddleCenter, true);
            Label(ground.transform, "状态", testBlackDone ? "黑夹 E 已夹上 ✓" : "把黑夹拖到这里", 6f, 52f, 168f, 36f, 14, testBlackDone ? Hex("#14532D") : Hex("#334A60"), TextAnchor.MiddleCenter, true);

            // ---- 测试线（每帧从接线柱弯到表笔球）
            testWireRedSegs = MakeTestWire(scene.transform, "测试线红", Hex("#C81E1E"));
            testWireBlackSegs = MakeTestWire(scene.transform, "测试线黑", Hex("#1E2D3C"));

            // ---- 两个表笔球头（红/黑圆球）
            testRedClipRt = MakeTestClip(scene.transform, true);
            testBlackClipRt = MakeTestClip(scene.transform, false);
            UpdateTestClipRects();
            UpdateTestWires();
            UpdateTestNeedle(0f, true);
        }

        Image[] MakeTestWire(Transform parent, string name, Color col)
        {
            var segs = new Image[WireSegs];
            for (int i = 0; i < WireSegs; i++) segs[i] = Line(parent, name + i, 0f, 0f, 1f, 0f, 7f, col);
            return segs;
        }

        RectTransform MakeTestClip(Transform parent, bool red)
        {
            Vector2 lp = red ? testRedLocal : testBlackLocal;
            if (lp == Vector2.zero) lp = red ? TestClipStartR : TestClipStartB;
            var rt = AtC(parent, red ? "红表笔" : "黑表笔", lp.x, lp.y, 54f, 54f);
            var ball = ImageOf(rt, spCircle, red ? Hex("#D21F1F") : Hex("#1A1A1A"));
            ball.raycastTarget = false;
            // 球头高光
            var hi = CircleBox(rt, "高光", -15f, -15f, 12f, new Color(1f, 1f, 1f, 0.32f));
            hi.raycastTarget = false;
            // 比球头大一圈的透明拖拽热区，手机上更好抓
            var hit = CircleBox(rt, "拖拽热区", 0f, 0f, 128f, new Color(1f, 1f, 1f, 0.001f));
            hit.raycastTarget = true;
            bool isRed = red;
            Draggable(hit,
                onBegin: p => { },
                onDrag: p => OnDragTestClip(isRed, p),
                onEnd: p => OnDropTestClip(isRed, p));
            return rt;
        }

        void UpdateTestClipRects()
        {
            if (testRedClipRt != null) testRedClipRt.anchoredPosition = new Vector2(testRedLocal.x, -testRedLocal.y);
            if (testBlackClipRt != null) testBlackClipRt.anchoredPosition = new Vector2(testBlackLocal.x, -testBlackLocal.y);
        }

        void UpdateTestWires()
        {
            UpdateTestWire(testWireRedSegs, TestTermL, testRedLocal);
            UpdateTestWire(testWireBlackSegs, TestTermE, testBlackLocal);
        }

        void UpdateTestWire(Image[] segs, Vector2 a, Vector2 b)
        {
            if (segs == null) return;
            // 二次贝塞尔下垂：控制点在起终点下方（贴近 Scene2 的测试线下垂）
            Vector2 c = new Vector2((a.x + b.x) * 0.5f, Mathf.Max(a.y, b.y) + 70f);
            Vector2 prev = a;
            for (int i = 0; i < segs.Length; i++)
            {
                float t = (i + 1) / (float)segs.Length;
                float u = 1f - t;
                Vector2 p = a * (u * u) + c * (2f * u * t) + b * (t * t);
                SetTestLine(segs[i], prev, p);
                prev = p;
            }
        }

        static void SetTestLine(Image img, Vector2 a, Vector2 b)
        {
            if (img == null) return;
            var line = img.rectTransform;
            float dx = b.x - a.x, dy = b.y - a.y;
            float len = Mathf.Max(1f, Mathf.Sqrt(dx * dx + dy * dy));
            line.sizeDelta = new Vector2(len + 1f, 7f);
            line.anchoredPosition = new Vector2((a.x + b.x) * 0.5f, -(a.y + b.y) * 0.5f);
            line.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(-(b.y - a.y), dx) * Mathf.Rad2Deg);
        }

        // ------------------------------------------------------------ 交互

        void ToggleTestCrank()
        {
            if (testPhase >= 4) return;
            testCranking = !testCranking;
            Sfx(SfxKind.Clack, 0.5f, testCranking ? 0.9f : 0.7f);
        }

        bool TestShorted => Vector2.Distance(testRedLocal, testBlackLocal) <= TestShortDist;

        static bool InTestRect(Vector2 local, Vector2 center, float halfW, float halfH)
        {
            return Mathf.Abs(local.x - center.x) <= halfW + TestPointPad
                && Mathf.Abs(local.y - center.y) <= halfH + TestPointPad;
        }

        bool NearWindingPoint(Vector2 local)
        {
            return InTestRect(local, TestWindingPt, 120f, 55f)
                || Vector2.Distance(local, TestWindingPt) <= TestPointSnap;
        }

        bool NearGroundPoint(Vector2 local)
        {
            return InTestRect(local, TestGroundPt, 90f, 55f)
                || Vector2.Distance(local, TestGroundPt) <= TestPointSnap;
        }

        void OnDragTestClip(bool red, Vector2 page)
        {
            if (testPhase >= 4) return;
            Vector2 local = TestPageToLocal(page);
            local.x = Mathf.Clamp(local.x, 36f, 1338f);
            local.y = Mathf.Clamp(local.y, 36f, 758f);
            if (red) testRedLocal = local; else testBlackLocal = local;
            UpdateTestClipRects();
            UpdateTestWires();
        }

        void OnDropTestClip(bool red, Vector2 page)
        {
            if (testPhase >= 4) return;
            Vector2 local = TestPageToLocal(page);
            local.x = Mathf.Clamp(local.x, 36f, 1338f);
            local.y = Mathf.Clamp(local.y, 36f, 758f);
            if (red) testRedLocal = local; else testBlackLocal = local;

            if (testPhase == 3)
            {
                if (red)
                {
                    if (NearWindingPoint(local))
                    {
                        testRedDone = true;
                        testRedLocal = TestWindingPt + new Vector2(-80f, -30f);
                        ScoreGood();
                        Sfx(SfxKind.Clack, 0.65f);
                        RefreshStage();
                        return;
                    }
                    if (NearGroundPoint(local) && !testPolarityHinted)
                    {
                        testPolarityHinted = true;
                        ScoreBad("红表笔(L)接低压绕组，黑表笔(E)接地");
                    }
                    testRedDone = false;
                    testRedLocal = TestParkR;
                    Toast("红表笔(L)拖到低压绕组测点（黄色框）", ToastKind.Warn, 1.8f);
                }
                else
                {
                    if (NearGroundPoint(local))
                    {
                        testBlackDone = true;
                        testBlackLocal = TestGroundPt + new Vector2(-60f, -30f);
                        ScoreGood();
                        Sfx(SfxKind.Clack, 0.65f);
                        RefreshStage();
                        return;
                    }
                    if (NearWindingPoint(local) && !testPolarityHinted)
                    {
                        testPolarityHinted = true;
                        ScoreBad("红表笔(L)接低压绕组，黑表笔(E)接地");
                    }
                    testBlackDone = false;
                    testBlackLocal = TestParkB;
                    Toast("黑表笔(E)拖到接地 PE（蓝色框）", ToastKind.Warn, 1.8f);
                }
                UpdateTestClipRects();
                UpdateTestWires();
                return;
            }

            UpdateTestClipRects();
            UpdateTestWires();
        }

        // ------------------------------------------------------------ 每帧

        void TickTest(float dt)
        {
            if (testBodyRt == null && testRedClipRt == null) return;

            float target = testCranking ? TestSpinMax : 0f;
            float span = Mathf.Max(0.05f, testCranking ? TestSpinUp : TestSpinDown);
            float rate = TestSpinMax / span;
            testCrankSpeed = Mathf.MoveTowards(testCrankSpeed, target, rate * dt);
            // 摇柄逆时针转动（屏幕 y 向下时 θ 递减：右 → 上 → 左 → 下）
            testCrankAngle = Mathf.Repeat(testCrankAngle - testCrankSpeed * dt, 360f);
            UpdateTestCrankVisual();

            bool spinning = testCrankSpeed >= TestSpinMin;

            if (testPhase == 1)
            {
                if (spinning && !TestShorted)
                {
                    testRecordTimer += dt;
                    if (testRecordTimer >= 0.45f)
                    {
                        testRecordTimer = 0f;
                        testPhase = 2;
                        ScoreGood();
                        Sfx(SfxKind.Clack, 0.6f);
                        Toast("开路试验通过 · 指针 ∞", ToastKind.Good, 1.8f);
                        RefreshStage();
                        return;
                    }
                }
                else
                {
                    testRecordTimer = 0f;
                    if (spinning && TestShorted && !testOpenHinted)
                    {
                        testOpenHinted = true;
                        Toast("这是短路状态：先拉开两个表笔再摇", ToastKind.Warn, 2.4f);
                    }
                }
            }
            else if (testPhase == 2)
            {
                if (spinning && TestShorted)
                {
                    testRecordTimer += dt;
                    if (testRecordTimer >= 0.45f)
                    {
                        testRecordTimer = 0f;
                        testPhase = 3;
                        testCranking = false;
                        // 短路试验时两支表笔碰在一起，进入绝缘测试前把它们分开放回挂位，
                        // 避免叠在一起看不清/抓不到红表笔
                        testRedLocal = TestParkR;
                        testBlackLocal = TestParkB;
                        ScoreGood();
                        Sfx(SfxKind.Clack, 0.6f);
                        Toast("短路试验通过 · 指针 0", ToastKind.Good, 2f);
                        RefreshStage();
                        return;
                    }
                }
                else
                {
                    testRecordTimer = 0f;
                    if (spinning && !TestShorted && !testShortHinted)
                    {
                        testShortHinted = true;
                        Toast("把红黑两个表笔碰在一起再摇", ToastKind.Warn, 2.4f);
                    }
                }
            }
            else if (testPhase == 3)
            {
                if (spinning && testRedDone && testBlackDone && !TestShorted)
                {
                    testRecordTimer += dt;
                    if (testRecordTimer >= 1.0f)
                    {
                        testRecordTimer = 0f;
                        testPhase = 4;
                        ScoreGood();
                        Sfx(SfxKind.Win, 0.55f);
                        Toast("绝缘电阻 " + ValueText(TestResultMohm) + " MΩ · 绝缘合格 ✓", ToastKind.Good, 2.6f);
                        RefreshStage();
                        return;
                    }
                }
                else
                {
                    testRecordTimer = 0f;
                    if (spinning && !(testRedDone && testBlackDone) && !testPairHinted)
                    {
                        testPairHinted = true;
                        Toast("红表笔接低压绕组测点、黑表笔接接地测点", ToastKind.Warn, 2.4f);
                    }
                }
            }

            UpdateTestWires();
            UpdateTestNeedle(dt, false);
        }

        /// <summary>
        /// 摇柄绕竖直轴（Y）转动（同 Scene2）：握把在画面里随摇臂左右摆动，
        /// 转到正对/背对镜头时摇臂按透视缩短，并略加纵深上下摆动显得立体；
        /// 握把始终保持竖直，只平移+轻微缩放，不跟着旋转。
        /// </summary>
        void UpdateTestCrankVisual()
        {
            Vector2 hub = TestCrankC;
            float th = testCrankAngle * Mathf.Deg2Rad;
            float cs = Mathf.Cos(th), sn = Mathf.Sin(th);
            const float armLen = 58f;      // 摇臂水平投影基准长度
            const float depthAmp = 14f;    // 绕 Y 轴转动的纵深投影幅度（略俯视）
            Vector2 end = hub + new Vector2(armLen * cs, depthAmp * sn);
            if (testCrankArmRt != null)
            {
                SetTestLine(testCrankArmRt.GetComponent<Image>(), hub, end);
            }
            if (testCrankGripRt != null)
            {
                testCrankGripRt.anchoredPosition = new Vector2(end.x, -end.y);
                float gs = 1f + 0.06f * sn;
                testCrankGripRt.localScale = new Vector3(gs, gs, 1f);
            }

            // 转到轴后（sn<0）时握把被轴座压住，转到轴前（sn>=0）时握把压住轴座
            bool front = sn >= 0f;
            if (front != testCrankFront && testCrankHubRt != null && testCrankRingRt != null
                && testCrankArmRt != null && testCrankGripRt != null)
            {
                testCrankFront = front;
                if (front)
                {
                    testCrankArmRt.SetAsLastSibling();
                    testCrankGripRt.SetAsLastSibling();
                }
                else
                {
                    testCrankHubRt.SetAsLastSibling();
                    testCrankRingRt.SetAsLastSibling();
                }
            }
        }

        void UpdateTestNeedle(float dt, bool snap)
        {
            bool spinning = testCrankSpeed >= TestSpinMin;
            float targetAngle;
            string r;
            bool shorted = TestShorted;

            if (testPhase >= 3 && testRedDone && testBlackDone && !shorted)
            {
                targetAngle = spinning ? TestMohmToAngle(TestResultMohm) : 0f;
                r = spinning ? ValueText(TestResultMohm) : "—";
            }
            else
            {
                targetAngle = spinning ? (shorted ? TestZeroAngle : TestInfAngle) : 0f;
                r = spinning ? (shorted ? "0" : "∞") : "—";
            }

            testNeedleAngle = snap ? targetAngle : Mathf.Lerp(testNeedleAngle, targetAngle, 1f - Mathf.Exp(-7f * Mathf.Max(0.001f, dt)));
            if (testNeedleRt != null) testNeedleRt.localEulerAngles = new Vector3(0f, 0f, testNeedleAngle);

            if (testReading != r)
            {
                testReading = r;
                if (testReadingText != null) testReadingText.text = r;
            }
            if (testRpmText != null)
            {
                string s = Mathf.RoundToInt(testCrankSpeed * 60f / 360f) + " r/min";
                if (testRpmText.text != s) testRpmText.text = s;
            }
        }

        static float TestMohmToAngle(float mohm)
        {
            float t = Mathf.Clamp01(Mathf.Log10(1f + mohm) / 3f);
            return Mathf.Lerp(TestZeroAngle, TestInfAngle, t);
        }

        void BuildTestGuide()
        {
            testGuideRt = null;
            if (testPhase == 1)
            {
                SetTask("开路试验：两表笔分开，直接点摇柄摇表到指针 ∞");
                Vector2 cp = TestLocalToPage(TestCrankC);
                GuideAt(cp.x, cp.y, 60f);
                return;
            }
            else if (testPhase == 2)
            {
                SetTask("短路试验：把红黑表笔碰在一起，再点摇柄摇表到 0");
                Vector2 cp = TestLocalToPage(TestCrankC);
                GuideAt(cp.x, cp.y, 60f);
                return;
            }
            else if (testPhase == 3)
            {
                if (!testRedDone) { SetTask("把红表笔(L)拖到低压绕组测点（黄色框）"); Vector2 p = TestLocalToPage(TestWindingPt); GuideAt(p.x, p.y, 48f); }
                else if (!testBlackDone) { SetTask("把黑表笔(E)拖到接地 PE（蓝色框）"); Vector2 p = TestLocalToPage(TestGroundPt); GuideAt(p.x, p.y, 48f); }
                else { SetTask("点摇柄摇表，稳定 1 秒记录绝缘电阻"); Vector2 cp = TestLocalToPage(TestCrankC); GuideAt(cp.x, cp.y, 60f); }
                return;
            }
            else
            {
                SetTask("绝缘电阻 " + ValueText(TestResultMohm) + " MΩ · 合格 ✓");
                testGuideRt = testDoneBtnRt;
            }
            if (testGuideRt != null) GuideTo(testGuideRt, 12f); else GuideOff();
        }

        static string ValueText(float mohm)
        {
            if (mohm < 0f) return "∞";
            if (mohm <= 0.05f) return "0";
            if (mohm >= 999f) return "≥1000";
            return Mathf.RoundToInt(mohm).ToString();
        }
    }
}
