using System;
using System.Collections.Generic;
using UnityEngine;
using K31Shared;
using UnityEngine.UI;

namespace K3301
{
    public partial class K3301SitePowerLevel
    {
        // ------------------------------------------------------------ 阶段 5：配电箱接线
        // 器件、端子编号和 14 根线的答案照搬 PowerBox 配电箱安装关，流程也照它：
        // 剥线钳剥皮 → 尖嘴钳弯圆 → 螺丝刀拧松（套橙圈）→ 选导线颜色 → 点两个橙圈端子接线（或从一个橙圈拖到另一个）
        // → 螺丝刀复紧 → 全部复紧即校验通过 → 把「接地标识」「零排标识」贴到对应的排上。
        // 接错的线当场弹回并说明原因；接线交互遵循 WIRING_SCREWDRIVER_STANDARD.md。
        sealed class Rule
        {
            public int run, core;
            public string a, b, groupA, groupB, label;
            public bool done;
        }

        // 属性而非 static readonly 字段：静态字段跨文件初始化顺序不确定，直接引用 WireL1 等可能拿到透明色
        static Color[] CoreColors
        {
            get { return new[] { WireL1, WireL2, WireL3, WireL3, WireN, WirePE }; }
        }

        // 本关只用三种导线（沿用 CoreColors 的下标 3 / 4 / 5）
        static readonly int[] PbCores = { 3, 4, 5 };
        static readonly string[] PbCoreShort = { "红 L", "蓝 N", "黄绿 PE" };
        static readonly string[] PbCoreName = { "红色相线", "蓝色零线", "黄绿底线" };
        const int PbWireCount = 14;

        static string CoreCn(int core)
        {
            for (int i = 0; i < PbCores.Length; i++) if (PbCores[i] == core) return PbCoreName[i];
            return "导线";
        }

        // 出线端, 出线端的同组端子, 进线端, 进线端的同组端子, 线芯, 说明（与 PowerBox 的 CheckWiring 一一对应）
        // 零线排 TB1..TB6、接地排 PE1 / PE2 是同组端子，接在任意一颗上都算对；总开关下出线 L 要引出 5 根线，端子上允许叠压。
        static readonly string[,] RuleTable =
        {
            { "IN_L",    "",    "S0T1", "",   "3", "进线火线 → 总开关进线" },
            { "S0B1",    "",    "S1T1", "",   "3", "总开关出线火线 → 电源保护" },
            { "S0B1",    "",    "S2T1", "",   "3", "总开关出线火线 → 厨卫插座开关" },
            { "S0B1",    "",    "S3T1", "",   "3", "总开关出线火线 → 房间插座开关" },
            { "S0B1",    "",    "S4T1", "",   "3", "总开关出线火线 → 照明一" },
            { "S0B1",    "",    "S5T1", "",   "3", "总开关出线火线 → 照明二" },
            { "IN_N",    "",    "S0T2", "",   "4", "进线零线 → 总开关进线" },
            { "S0B2",    "",    "TB1",  "TB", "4", "总开关出线零线 → 零线排" },
            { "S1T2",    "",    "TB1",  "TB", "4", "电源保护零线 → 零线排" },
            { "S2T2",    "",    "TB1",  "TB", "4", "厨卫插座开关零线 → 零线排" },
            { "S3T2",    "",    "TB1",  "TB", "4", "房间插座开关零线 → 零线排" },
            { "IN_PE",   "",    "PE1",  "PEB", "5", "进线地线 → 接地排" },
            { "S1B1",    "",    "PE1",  "PEB", "5", "电源保护地线 → 接地排" },
            { "BODY_PE", "",    "PE1",  "PEB", "5", "箱体接地螺钉 → 接地排" },
        };

        readonly List<Rule> rules = new List<Rule>();
        int wireCore;
        bool screwMode, wireAdvancing;
        Term wireStart, dragFrom;
        Image previewLine;
        Image screwBtnImg;
        Text screwBtnText, wireProgress, wireHint;
        readonly List<RectTransform> wireDots = new List<RectTransform>();

        enum WirePhase { Prep, Wiring, Sticker, Done }

        WirePhase wirePhase;
        // 接线前准备：0 没拿工具，1 剥线钳，2 尖嘴钳
        int prepTool;
        bool stripL, stripR, bendL, bendR;
        RectTransform prepHitL, prepHitR, prepSleeveL, prepSleeveR, prepCoreL, prepCoreR, prepStubL, prepStubR, prepRingL, prepRingR;
        Image prepStripBtn, prepPliersBtn;
        // 贴标识
        bool stickerPe, stickerN, stickerPopPe, stickerPopN;
        RectTransform stickerPeRt, stickerNRt;

        void BuildRules()
        {
            rules.Clear();
            for (int i = 0; i < RuleTable.GetLength(0); i++)
            {
                rules.Add(new Rule
                {
                    a = RuleTable[i, 0], groupA = RuleTable[i, 1], b = RuleTable[i, 2], groupB = RuleTable[i, 3],
                    core = int.Parse(RuleTable[i, 4]), label = RuleTable[i, 5]
                });
            }
        }

        /// <summary>端子能否作为规则某一端的接线点（同组端子里任选一个空位都算对）。</summary>
        static bool MatchEnd(Rule r, Term t, bool sideA)
        {
            if (sideA) return r.a == t.id || (r.groupA != "" && t.group == r.groupA);
            return r.b == t.id || (r.groupB != "" && t.group == r.groupB);
        }

        static bool RuleEnd(Rule r, Term t)
        {
            return MatchEnd(r, t, true) || MatchEnd(r, t, false);
        }

        /// <summary>本次建板里可点的端子。</summary>
        bool IsLive(Term t)
        {
            return t.active && t.serial == boardSerial && t.rt != null;
        }

        void EnterWire()
        {
            if (rules.Count == 0) BuildRules();
            wirePhase = WirePhase.Prep;
            prepTool = 0;
            stripL = stripR = bendL = bendR = false;
            stickerPe = stickerN = false;
            stickerPopPe = stickerPopN = false;
            wireCore = PbCores[0];
            screwMode = false;
            wireAdvancing = false;
            wireStart = null;
            dragFrom = null;
            previewLine = null;
            wireDots.Clear();
        }

        void BuildWire()
        {
            BeginBoard();
            // 只有规则里用到的端子可以操作（负荷侧出线画成静态螺钉）
            foreach (var t in terms) t.active = false;
            foreach (var r in rules)
                foreach (var t in terms) if (t.box == BoxKind.PB && RuleEnd(r, t)) t.active = true;

            // 箱体（含左侧箱外进线区）按高度顶满版心、靠左放，右边留给参考电路图
            float sw = BoxContentW(BoxKind.PB) + BoxPad * 2f, sh = BoxContentH(BoxKind.PB) + BoxPad * 2f;
            const float areaY = 110f, areaH = 776f;
            float k = Mathf.Min(areaH / sh, 1.15f);
            BoxView pb = PlaceBox(BoxKind.PB, 36f, areaY + (areaH - sh * k) * 0.5f, k);
            EndBoard();
            RedrawWires();

            // 底部工具栏：螺丝刀 / 三种导线 / 进度 / 说明（准备和贴标识期间工具栏变灰）
            bool wiring = wirePhase == WirePhase.Wiring && !wireAdvancing;
            PanelBox(stageLayer, "接线工具栏", 30f, 898f, PageW - 60f, 100f, Panel);
            screwBtnImg = ImageOf(At(stageLayer, "螺丝刀", 44f, 906f, 250f, 84f), spBtn, wiring ? PanelHi : Dim);
            screwBtnImg.type = Image.Type.Sliced;
            screwBtnImg.raycastTarget = true;
            HookButton(screwBtnImg, () => { if (wiring) ToggleScrewMode(); else Info(wirePhase == WirePhase.Prep ? "先完成接线前准备：剥线、弯圆" : "接线已经校验通过，去贴标识吧"); });
            Pic(screwBtnImg.transform, "图标", "K3301/tool_screwdriver", 12f, 10f, 64f, 64f);
            screwBtnText = Label(screwBtnImg.transform, "文字", "螺丝刀", 80f, 0f, 160f, 84f, 20, wiring ? Ink : Muted, TextAnchor.MiddleLeft, true);

            for (int i = 0; i < PbCores.Length; i++)
            {
                float x = 314f + i * 142f;
                int core = PbCores[i];
                bool sel = wiring && core == wireCore && !screwMode;
                var card = ImageOf(At(stageLayer, "导线" + core, x, 906f, 132f, 84f), spBtn, sel ? Accent : wiring ? PanelHi : Dim);
                card.type = Image.Type.Sliced;
                card.raycastTarget = true;
                HookButton(card, () => { if (wiring) SelectWireColor(core); });
                if (core == 5)
                {
                    for (int s = 0; s < 6; s++) ImageOf(At(card.transform, "色带" + s, 12f + s * 18f, 10f, 18f, 28f), spRect, s % 2 == 0 ? WirePE : Hex("#5E8A12"));
                }
                else ImageOf(At(card.transform, "色块", 12f, 10f, 108f, 28f), spBtn, CoreColors[core]).type = Image.Type.Sliced;
                Label(card.transform, "名", PbCoreShort[i], 0f, 42f, 132f, 36f, 19, sel ? Color.white : wiring ? Ink : Muted, TextAnchor.MiddleCenter, true);
            }

            const float dotsX = 756f;
            wireDots.Clear();
            for (int i = 0; i < rules.Count; i++)
            {
                var dot = CircleBox(stageLayer, "进度" + i, dotsX + i * 36f + 14f, 922f, 28f, rules[i].done ? CoreColors[rules[i].core] : Hex("#2A3B4F"));
                if (rules[i].done) Pic(dot.transform, "勾", "K3201/ui_check", 3f, 3f, 22f, 22f).color = Color.white;
                wireDots.Add(dot.rectTransform);
            }
            wireProgress = Label(stageLayer, "进度文字", "", dotsX - 4f, 938f, 300f, 40f, 21, Warn, TextAnchor.MiddleLeft, true);
            wireHint = Label(stageLayer, "接线说明", "", 1290f, 904f, PageW - 30f - 1290f, 88f, 21, Ink, TextAnchor.MiddleLeft, false, true);

            BuildRefCard(pb);
            if (wirePhase == WirePhase.Prep) BuildPrepCard();

            // 刚贴好的标识「啵」一下
            if (stickerPopPe || stickerPopN)
            {
                bool pe = stickerPopPe;
                stickerPopPe = stickerPopN = false;
                var s = FindInBox(BoxKind.PB, pe ? "接地标识" : "零排标识");
                if (s != null) Pop(s.rectTransform, 0.5f);
            }
            RefreshWireUi();
        }

        // ------------------------------------------------------------ 参考电路图（右侧）

        void BuildRefCard(BoxView pb)
        {
            float x = pb.x + pb.w + 22f, w = 1890f - x, y = 110f, h = 776f;
            var card = PanelBox(stageLayer, "参考图", x, y, w, h, Panel);
            Label(card.transform, "标题", "参考电路图", 20f, 14f, w - 40f, 32f, 22, Ink, TextAnchor.MiddleLeft, true);
            Label(card.transform, "副标题", "点图放大", 20f, 46f, w - 40f, 24f, 15, Muted);

            // 图是黑线透明底，垫一张白纸才看得清；高度给下面的说明留够位置
            float notesH = wirePhase == WirePhase.Sticker ? 280f : 292f;
            float ih = Mathf.Min((w - 40f) * 818f / 1002f, h - 78f - notesH - 12f), iw = ih * 1002f / 818f;
            float ix = (w - iw) * 0.5f;
            RoundBox(card.transform, "图纸底", ix - 8f, 78f, iw + 16f, ih + 16f, Color.white, 8f);
            var pic = Pic(card.transform, "电路图", "PowerBox/ref_schematic", ix, 86f, iw, ih);
            pic.raycastTarget = true;
            HookButton(pic, ShowRefPopup);

            float ny = 78f + ih + 24f;
            if (wirePhase == WirePhase.Sticker) BuildStickerTray(card.transform, 20f, ny + 34f, w - 40f);
            else
            {
                Color[] col = { WireL3, WireN, WirePE };
                string[] head = { "红色相线 · 六根", "蓝色零线 · 四根", "黄绿底线 · 三根" };
                string[][] lines =
                {
                    new[] { "进线火线 → 总开关上进线", "总开关下出线火线 → 五个支路开关上进线" },
                    new[] { "进线零线 → 总开关上进线", "总开关出线零线、电源保护零线、", "两个插座开关的零线 → 零线排" },
                    new[] { "进线地线、电源保护下地线、", "箱体接地螺钉 → 接地排" },
                };
                for (int i = 0; i < 3; i++)
                {
                    CircleBox(card.transform, "色点" + i, 32f, ny + 13f, 16f, col[i]);
                    Label(card.transform, "组" + i, head[i], 48f, ny, w - 80f, 26f, 19, Ink, TextAnchor.MiddleLeft, true);
                    for (int j = 0; j < lines[i].Length; j++)
                        Label(card.transform, "行" + i + "_" + j, lines[i][j], 48f, ny + 27f + j * 24f, w - 80f, 24f, 16, Muted);
                    ny += 27f + lines[i].Length * 24f + 8f;
                }
            }
        }

        /// <summary>放大看电路图（点任意处关闭）。</summary>
        void ShowRefPopup()
        {
            CloseModal();
            modalOpen = true;
            modalDim = Stretch(modalLayer, "遮罩");
            var dim = ImageOf(modalDim, spRect, new Color(0.02f, 0.05f, 0.09f, 0.8f));
            dim.raycastTarget = true;
            Draggable(dim, null, null, p => CloseModal());
            // 图纸宽高比 1002 : 818，白底黑线
            const float iw = 980f, ih = 800f;
            float x = (PageW - iw) * 0.5f - 20f, y = (PageH - ih) * 0.5f - 30f;
            RoundBox(modalDim, "图纸底", x, y, iw + 40f, ih + 40f, Color.white, 10f);
            var pic = Pic(modalDim, "电路图", "PowerBox/ref_schematic", x + 20f, y + 20f, iw, ih);
            pic.raycastTarget = true;
            Label(modalDim, "提示", "点击任意处关闭", x, y + ih + 52f, iw + 40f, 30f, 18, Ink, TextAnchor.MiddleCenter);
            modalCard = pic.rectTransform;
            Pop(modalCard, 0.12f);
        }

        // ------------------------------------------------------------ ① 接线前准备：剥线、弯圆

        void BuildPrepCard()
        {
            // 遮罩：准备期间不去动箱内端子
            var dimRt = Stretch(stageLayer, "准备遮罩");
            var dim = ImageOf(dimRt, spRect, new Color(0.02f, 0.05f, 0.09f, 0.62f));
            dim.raycastTarget = true;

            const float cw = 760f, ch = 430f;
            float x0 = PageW * 0.5f - cw * 0.5f, y0 = 486f - ch * 0.5f;
            var card = PanelBox(dimRt, "准备卡", x0, y0, cw, ch, Hex("#152840"));
            var p = card.transform;
            Label(p, "标题", "接线前准备 · 加工导线线头", 36f, 22f, cw - 72f, 44f, 26, Ink, TextAnchor.MiddleLeft, true);
            Label(p, "说明", PrepCaption(), 36f, 66f, cw - 72f, 30f, 19, Muted, TextAnchor.MiddleLeft);

            // 导线：两端铜芯 + 中间绝缘皮；没剥的线头盖着一段绝缘皮套，弯圆后铜芯换成圆环
            const float wy = 190f, lx = 110f, rx = cw - 110f, end = 76f, ringD = 44f;
            prepCoreL = Line(p, "铜芯L", lx, wy, lx + end, wy, 8f, Copper).rectTransform;
            prepCoreR = Line(p, "铜芯R", rx - end, wy, rx, wy, 8f, Copper).rectTransform;
            prepStubL = Line(p, "圆环柄L", lx + ringD, wy, lx + end, wy, 8f, Copper).rectTransform;
            prepStubR = Line(p, "圆环柄R", rx - end, wy, rx - ringD, wy, 8f, Copper).rectTransform;
            Line(p, "绝缘皮", lx + end, wy, rx - end, wy, 18f, WireN);
            prepRingL = RingBox(p, "圆环L", lx + ringD * 0.5f, wy, ringD, Copper).rectTransform;
            prepRingR = RingBox(p, "圆环R", rx - ringD * 0.5f, wy, ringD, Copper).rectTransform;
            prepSleeveL = Line(p, "皮套L", lx - 6f, wy, lx + end + 2f, wy, 18f, WireN).rectTransform;
            prepSleeveR = Line(p, "皮套R", rx - end - 2f, wy, rx + 6f, wy, 18f, WireN).rectTransform;
            prepCoreL.gameObject.SetActive(stripL && !bendL);
            prepCoreR.gameObject.SetActive(stripR && !bendR);
            prepStubL.gameObject.SetActive(bendL);
            prepStubR.gameObject.SetActive(bendR);
            prepRingL.gameObject.SetActive(bendL);
            prepRingR.gameObject.SetActive(bendR);
            prepSleeveL.gameObject.SetActive(!stripL);
            prepSleeveR.gameObject.SetActive(!stripR);

            prepHitL = AtC(p, "线头L", lx + 34f, wy, 120f, 110f);
            prepHitR = AtC(p, "线头R", rx - 34f, wy, 120f, 110f);
            var hl = ImageOf(prepHitL, spCircle, new Color(1f, 1f, 1f, 0.001f));
            var hr = ImageOf(prepHitR, spCircle, new Color(1f, 1f, 1f, 0.001f));
            Draggable(hl, null, null, v => TapPrepEnd(true));
            Draggable(hr, null, null, v => TapPrepEnd(false));

            prepStripBtn = PrepToolBtn(p, "剥线钳", "PowerBox/pliers_stripper", 135f, 272f, () => SelectPrepTool(1));
            prepPliersBtn = PrepToolBtn(p, "尖嘴钳", "PowerBox/pliers_a", 395f, 272f, () => SelectPrepTool(2));
            bool ok2 = stripL && stripR;
            prepStripBtn.color = prepTool == 1 ? Accent : PanelHi;
            prepPliersBtn.color = prepTool == 2 ? Accent : ok2 ? PanelHi : Hex("#1A2C42");
            PrepToolText(prepStripBtn).color = prepTool == 1 ? Color.white : Ink;
            PrepToolText(prepPliersBtn).color = prepTool == 2 ? Color.white : ok2 ? Ink : Muted;
        }

        Image PrepToolBtn(Transform p, string name, string icon, float x, float y, Action onClick)
        {
            var img = ImageOf(At(p, name, x, y, 230f, 92f), spBtn, PanelHi);
            img.type = Image.Type.Sliced;
            img.raycastTarget = true;
            HookButton(img, onClick);
            Pic(img.transform, "图标", icon, 4f, 6f, 96f, 80f);
            Label(img.transform, "文字", name, 104f, 0f, 120f, 92f, 22, Ink, TextAnchor.MiddleLeft, true);
            return img;
        }

        static Text PrepToolText(Image btn)
        {
            var t = btn.transform.Find("文字");
            return t != null ? t.GetComponent<Text>() : null;
        }

        string PrepCaption()
        {
            if (prepTool == 1) return "剥线钳：点导线两端的绝缘皮，把它剥开露出铜芯";
            if (prepTool == 2) return "尖嘴钳：点导线两端露出的铜线头，把它弯成圆环（压接用）";
            return stripL && stripR ? "绝缘皮已剥开 · 点「尖嘴钳」把铜线头弯成圆环" : "先点「剥线钳」，再点导线两端的绝缘皮";
        }

        void SelectPrepTool(int tool)
        {
            if (wirePhase != WirePhase.Prep) return;
            if (tool == 2 && !(stripL && stripR)) { Info("先用剥线钳把两端的绝缘皮剥开"); return; }
            if (tool == 1 && stripL && stripR) Info("两端的绝缘皮都剥好了：点「尖嘴钳」弯圆");
            prepTool = prepTool == tool ? 0 : tool;
            if (tool == 1 && stripL && stripR) prepTool = 0;
            RefreshStage();
        }

        void TapPrepEnd(bool left)
        {
            if (wirePhase != WirePhase.Prep) return;
            bool stripped = left ? stripL : stripR, bent = left ? bendL : bendR;
            string side = left ? "左端" : "右端", other = left ? "右端" : "左端";
            if (prepTool == 0)
            {
                Info(stripped ? "先点「尖嘴钳」，再点线头弯圆" : "先点下面的「剥线钳」");
                return;
            }
            if (prepTool == 1)
            {
                if (stripped) { Info(side + "的绝缘皮已经剥开了，再点" + other); return; }
                if (left) stripL = true; else stripR = true;
                ScoreGood();
                Sfx(SfxKind.Clack, 0.7f);
                // 皮套往线端外侧滑脱，动画放完再重建界面
                var sleeve = left ? prepSleeveL : prepSleeveR;
                var img = sleeve != null ? sleeve.GetComponent<Image>() : null;
                float dir = left ? -1f : 1f;
                Vector2 from = sleeve != null ? sleeve.anchoredPosition : Vector2.zero;
                Tween(0.24f, v =>
                {
                    if (sleeve == null) return;
                    sleeve.anchoredPosition = from + new Vector2(dir * 46f * v, 0f);
                    if (img != null) img.color = new Color(img.color.r, img.color.g, img.color.b, 1f - v);
                });
                if (stripL && stripR)
                {
                    prepTool = 0;
                    Toast("两端绝缘皮剥好了 · 点「尖嘴钳」，把露出的铜线头弯成圆环", ToastKind.Good, 3f);
                }
                else
                    Info(side + "绝缘皮已剥开 · 再点" + other);
                StartCoroutine(Delayed(0.24f, RefreshStage));
                return;
            }
            if (bent) { Info(side + "已经弯成圆环了，再点" + other); return; }
            if (left) bendL = true; else bendR = true;
            ScoreGood();
            Sfx(SfxKind.Pop, 0.8f);
            RefreshStage();
            StartCoroutine(Delayed(0.05f, () =>
            {
                var ring = left ? prepRingL : prepRingR;
                if (ring != null) Pop(ring, 0.6f);
            }));
            if (bendL && bendR)
            {
                wireAdvancing = true;
                Toast("导线两端已弯成圆环 · 开始接线：先用螺丝刀拧松螺钉", ToastKind.Good, 3.2f);
                int e = stageEpoch;
                StartCoroutine(Delayed(0.9f, () =>
                {
                    if (e != stageEpoch) return;
                    wireAdvancing = false;
                    wirePhase = WirePhase.Wiring;
                    RefreshStage();
                }));
            }
            else
                Info(side + "线头已弯成圆环 · 再点" + other);
        }

        // ------------------------------------------------------------ ② 接线

        void ToggleScrewMode()
        {
            if (wireAdvancing || wirePhase != WirePhase.Wiring) return;
            screwMode = !screwMode;
            SetStart(null);
            if (screwMode) Toast("螺丝刀已拿起 · 点端子拧松（套橙圈），接好线再点一次拧紧", ToastKind.Info, 2.6f);
            else Toast("螺丝刀已放下 · 选导线颜色后点两个橙圈端子接线", ToastKind.Info, 2.6f);
            RefreshStage();
        }

        void SelectWireColor(int core)
        {
            if (wireAdvancing || wirePhase != WirePhase.Wiring) return;
            wireCore = core;
            // 规范：选导线就是准备接线，自动放下螺丝刀
            screwMode = false;
            SetStart(null);
            Sfx(SfxKind.Click, 0.5f);
            RefreshStage();
        }

        void SetStart(Term t)
        {
            if (wireStart != null && wireStart.haloRt != null) wireStart.haloRt.GetComponent<Image>().color = Orange;
            wireStart = t;
            if (t != null && t.haloRt != null) t.haloRt.GetComponent<Image>().color = AccentLight;
        }

        void OnTermClicked(Term t)
        {
            if (wireAdvancing || wirePhase != WirePhase.Wiring) return;
            if (screwMode)
            {
                ToggleScrew(t);
                return;
            }
            if (!t.loose)
            {
                ScoreBad("这个端子的螺钉还拧着：点「螺丝刀」拧松（套橙圈）就能接线");
                return;
            }
            if (wireStart == null)
            {
                SetStart(t);
                Sfx(SfxKind.Click, 0.5f);
                Toast("接线起点：" + t.name + " · 当前导线 " + CoreCn(wireCore) + " · 再点另一个橙圈端子", ToastKind.Info, 2.6f);
                GuideTo(t.rt, 10f);
                return;
            }
            if (wireStart == t)
            {
                SetStart(null);
                Info("已取消起点");
                return;
            }
            Term s = wireStart;
            SetStart(null);
            TryWire(s, t, true);
        }

        void ToggleScrew(Term t)
        {
            bool wasLoose = t.loose;
            t.loose = !t.loose;
            RefreshTermVisual(t);
            AnimateScrew(t, wasLoose ? 45f : 0f, wasLoose ? 0f : 45f);
            if (t.loose)
            {
                Sfx(SfxKind.Tick, 0.9f);
                Toast("螺钉已拧松（橙圈 ×）· 现在可以把导线接到 " + t.name, ToastKind.Warn, 2.4f);
            }
            else
            {
                ScoreGood();
                FloatText(t.pageX, t.pageY - 34f * boardK, "拧紧", Good, Mathf.Max(16, Mathf.RoundToInt(22f * boardK)));
                Toast("螺钉已拧紧 · " + t.name, ToastKind.Good, 2f);
            }
            RefreshWireUi();
        }

        /// <summary>在两个端子之间接一根当前颜色的导线；接错当场弹回并说明原因。</summary>
        void TryWire(Term a, Term b, bool fromTap)
        {
            Rule hit = null;
            int hitIdx = -1;
            for (int i = 0; i < rules.Count; i++)
            {
                var r = rules[i];
                if ((MatchEnd(r, a, true) && MatchEnd(r, b, false)) || (MatchEnd(r, a, false) && MatchEnd(r, b, true))) { hit = r; hitIdx = i; break; }
            }
            if (hit == null)
            {
                ScoreBad(WrongPairHint(a, b));
                if (a.rt != null) Shake(a.rt);
                if (b.rt != null) Shake(b.rt);
                if (fromTap) SetStart(a);
                return;
            }
            if (hit.done)
            {
                ScoreBad("这根线已经接好了：" + hit.label);
                if (fromTap) SetStart(a);
                return;
            }
            if (hit.core != wireCore)
            {
                ScoreBad("端子找对了，但这根线应该用「" + CoreCn(hit.core) + "」");
                if (fromTap) SetStart(a);
                return;
            }
            hit.done = true;
            var w = new Wire { a = a, b = b, color = CoreColors[hit.core], run = 0, ri = hitIdx, pe = hit.core == 5 };
            wires.Add(w);
            a.wireColor = w.color;
            b.wireColor = w.color;
            ScoreGood();
            Sfx(SfxKind.Zap, 0.5f);
            Vector2 mid = new Vector2((a.pageX + b.pageX) * 0.5f, (a.pageY + b.pageY) * 0.5f);
            Spark(mid.x, mid.y, w.pe ? new Color(0.7f, 0.9f, 0.3f, 1f) : w.color);
            Toast("接好了：" + hit.label + " · 别忘了用螺丝刀复紧两颗螺钉", ToastKind.Good, 2.6f);

            // 自动切到还没接的下一根线的颜色
            Rule next = CurrentRule();
            if (next != null) wireCore = next.core;
            RefreshWireUi();
        }

        /// <summary>接错时的原因：按两个端子各自属于哪一类回路来提示。</summary>
        static string WrongPairHint(Term a, Term b)
        {
            bool na = a.color == WireN, nb = b.color == WireN, pa = a.color == WirePE, pb = b.color == WirePE;
            if (!na && !pa && !nb && !pb) return "相线要从总开关下出线分别引到各支路开关的上进线，这两处不这样接";
            if ((!na && !pa && nb) || (!nb && !pb && na)) return "相线和零线不能直接相连，会短路！";
            if ((!na && !pa && pb) || (!nb && !pb && pa)) return "相线不能接地！";
            if (na && pb || nb && pa) return "TN-S 系统里零线排和接地排必须分开，不能混接";
            if (na || nb) return "零线先经过总开关：进线零线接总开关，再从总开关下出线和各开关的零线端子去零线排";
            return "接地线要分别压接到接地排上：进线地线、电源保护下地线、箱体接地螺钉各接一根";
        }

        Term NearestLiveTerm(Vector2 p, float radius)
        {
            Term best = null;
            float bd = radius;
            foreach (var t in terms)
            {
                if (!IsLive(t)) continue;
                float d = Vector2.Distance(p, new Vector2(t.pageX, t.pageY));
                if (d < bd) { bd = d; best = t; }
            }
            return best;
        }

        void ShowPreview(Term from, Vector2 p)
        {
            if (previewLine == null)
            {
                previewLine = ImageOf(At(fxLayer, "预览线", 0f, 0f, 1f, 1f), spRect, CoreColors[wireCore]);
                previewLine.raycastTarget = false;
            }
            previewLine.gameObject.SetActive(true);
            var rt = previewLine.rectTransform;
            float dx = p.x - from.pageX, dy = p.y - from.pageY;
            rt.sizeDelta = new Vector2(Mathf.Max(1f, Mathf.Sqrt(dx * dx + dy * dy)), 10f * boardK);
            rt.anchoredPosition = new Vector2((from.pageX + p.x) * 0.5f, -(from.pageY + p.y) * 0.5f);
            rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(-dy, dx) * Mathf.Rad2Deg);
        }

        void HidePreview()
        {
            if (previewLine != null) previewLine.gameObject.SetActive(false);
        }

        void OnTermPressed(Term t)
        {
            // 同一个端子可以叠压多根线（总开关下出线 L 要引出五根），所以已经接了线也能再从这里起头
            dragFrom = !wireAdvancing && wirePhase == WirePhase.Wiring && !screwMode && t.loose ? t : null;
        }

        void OnTermDragged(Term t, Vector2 p)
        {
            if (dragFrom == t) ShowPreview(t, p);
        }

        void OnTermReleased(Term t, Vector2 p)
        {
            if (dragFrom != t) { dragFrom = null; return; }
            dragFrom = null;
            HidePreview();
            Term target = NearestLiveTerm(p, 64f * boardK);
            if (target != null && target != t) TryWire(t, target, false);
        }

        /// <summary>是否全部接好并复紧；完成就进入贴标识。</summary>
        bool CheckComplete()
        {
            if (wireAdvancing || wirePhase != WirePhase.Wiring) return true;
            bool allWired = true;
            int looseCount = 0;
            foreach (var r in rules) if (!r.done) allWired = false;
            foreach (var t in terms)
                if (IsLive(t) && WireOn(t) != null && t.loose) looseCount++;
            if (!allWired || looseCount > 0)
            {
                if (allWired && looseCount > 0 && wireHint != null)
                    wireHint.text = "导线已接好，还有 " + looseCount + " 颗螺钉待复紧：拿起螺丝刀逐个拧紧";
                return false;
            }
            wireAdvancing = true;
            GuideOff();
            HidePreview();
            Sfx(SfxKind.Win, 0.6f);
            Confetti(false);
            if (wireHint != null) wireHint.text = "导线全部接好并复紧 ✓ 接线校验通过";
            Toast(PbWireCount + " 根导线全部接好并复紧 ✓ 接线校验通过！最后贴标识", ToastKind.Good, 3.2f);
            int e = stageEpoch;
            StartCoroutine(Delayed(1.3f, () =>
            {
                if (e != stageEpoch) return;
                wireAdvancing = false;
                wirePhase = WirePhase.Sticker;
                RefreshStage();
            }));
            return true;
        }

        /// <summary>这根规则的这一侧有没有一个拧松的端子可以接线：同组端子先找没压线的空位，组内都占满了才允许叠压。</summary>
        bool SideReady(Rule r, bool sideA)
        {
            bool anyLoose = false;
            foreach (var t in terms)
            {
                if (!IsLive(t) || !t.loose || !MatchEnd(r, t, sideA)) continue;
                if (WireOn(t) == null) return true;
                anyLoose = true;
            }
            if (!anyLoose) return false;
            string grp = sideA ? r.groupA : r.groupB;
            if (grp == "") return true;         // 单个端子（如总开关下出线 L）本来就允许叠压
            foreach (var t in terms)
                if (IsLive(t) && WireOn(t) == null && MatchEnd(r, t, sideA)) return false;   // 组里还有空位没拧松
            return true;                        // 组里所有端子都压过线：允许叠压
        }

        /// <summary>这一侧可以接线的拧松端子（优先还没压线的空位）。</summary>
        Term FindLooseEnd(Rule r, bool sideA)
        {
            Term fallback = null;
            foreach (var t in terms)
            {
                if (!IsLive(t) || !t.loose || !MatchEnd(r, t, sideA)) continue;
                if (WireOn(t) == null) return t;
                if (fallback == null) fallback = t;
            }
            return fallback;
        }

        /// <summary>这一侧还需要拧松的端子（优先还没压线的空位）。</summary>
        Term FindTightEnd(Rule r, bool sideA)
        {
            Term fallback = null;
            foreach (var t in terms)
            {
                if (!IsLive(t) || t.loose || !MatchEnd(r, t, sideA)) continue;
                if (WireOn(t) == null) return t;
                if (fallback == null) fallback = t;
            }
            return fallback;
        }

        /// <summary>还没接、而且两端还没各备好一个橙圈端子的导线数。</summary>
        int CountTightNeeded()
        {
            int n = 0;
            foreach (var r in rules)
                if (!r.done && !(SideReady(r, true) && SideReady(r, false))) n++;
            return n;
        }

        /// <summary>当前说明该讲哪根导线：优先当前颜色还没接的第一根。</summary>
        Rule CurrentRule()
        {
            Rule first = null;
            foreach (var r in rules)
            {
                if (r.done) continue;
                if (first == null) first = r;
                if (r.core == wireCore) return r;
            }
            return first;
        }

        /// <summary>下一步最该点的地方（用来放引导圈）。</summary>
        RectTransform WireGuideTarget()
        {
            if (wirePhase == WirePhase.Prep)
            {
                if (prepTool == 0) return !(stripL && stripR) ? RectOf(prepStripBtn) : RectOf(prepPliersBtn);
                bool leftDone = prepTool == 1 ? stripL : bendL;
                return leftDone ? prepHitR : prepHitL;
            }
            if (wirePhase != WirePhase.Wiring) return null;
            if (screwMode)
            {
                foreach (var t in terms) if (IsLive(t) && WireOn(t) != null && t.loose) return t.rt;
                foreach (var r in rules)
                {
                    if (r.done) continue;
                    if (!SideReady(r, true)) { var a = FindTightEnd(r, true); if (a != null) return a.rt; }
                    if (!SideReady(r, false)) { var b = FindTightEnd(r, false); if (b != null) return b.rt; }
                }
                return null;
            }
            Rule cur = CurrentRule();
            if (cur != null)
            {
                Term a = FindLooseEnd(cur, true), b = FindLooseEnd(cur, false);
                if (a != null && b != null) return (WireOn(b) == null ? b : a).rt;
            }
            return RectOf(screwBtnImg);
        }

        static RectTransform RectOf(Image img)
        {
            return img != null ? img.rectTransform : null;
        }

        void RefreshWireUi()
        {
            if (screwBtnImg != null)
            {
                bool wiring = wirePhase == WirePhase.Wiring && !wireAdvancing;
                screwBtnImg.color = wiring ? (screwMode ? Accent : PanelHi) : Dim;
                screwBtnText.text = screwMode && wiring ? "螺丝刀 · 使用中" : "螺丝刀";
                screwBtnText.color = screwMode && wiring ? Color.white : wiring ? Ink : Muted;
            }
            int wired = 0, tight = 0, wiredTerms = 0;
            foreach (var r in rules) if (r.done) wired++;
            foreach (var t in terms)
                if (IsLive(t) && WireOn(t) != null) { wiredTerms++; if (!t.loose) tight++; }
            if (wireProgress != null) wireProgress.text = wired + " / " + PbWireCount + " 根 · 复紧 " + tight + " / " + wiredTerms;
            SetTask("配电箱内接线 · 剥线弯圆 → 拧松螺钉 → 接线 → 复紧 → 贴标识");
            if (wireHint == null) return;

            if (wirePhase == WirePhase.Prep)
                wireHint.text = wireAdvancing ? "线头加工好了 ✓ 马上开始接线" : "先把导线两端剥线、弯成圆环，再开始接线";
            else if (wirePhase == WirePhase.Sticker)
                wireHint.text = "接线校验通过 ✓ 点右侧的「接地标识」「零排标识」，贴到对应的排上";
            else if (wireAdvancing)
                wireHint.text = "导线全部接好并复紧 ✓ 接线校验通过";
            else if (screwMode)
            {
                int need = CountTightNeeded();
                wireHint.text = need > 0 ? "用螺丝刀逐个点端子拧松螺钉（橙圈 ×），还有 " + need + " 根线待拧松"
                    : "螺钉都拧松了：放下螺丝刀，选导线颜色后点两个橙圈端子接线";
            }
            else
            {
                Rule cur = CurrentRule();
                if (cur != null)
                {
                    string s = CoreCn(wireCore) + "：" + cur.label;
                    if (cur.core != wireCore) s = "「" + CoreCn(wireCore) + "」已经接完 · 下一根请选「" + CoreCn(cur.core) + "」：" + cur.label;
                    if (CountTightNeeded() > 0) s += "\n（先点「螺丝刀」把要接的端子拧松，两端都要松）";
                    wireHint.text = s;
                }
            }
            if (wireStart != null && wirePhase == WirePhase.Wiring) GuideTo(wireStart.rt, 10f);
            else if (wirePhase == WirePhase.Sticker)
            {
                // 依次引导还没贴的那张：金圈只套贴纸图标，别遮住下面的说明字
                var next = !stickerPe ? stickerPeRt : !stickerN ? stickerNRt : null;
                var icon = next != null ? next.Find("贴纸") : null;
                if (icon != null) GuideTo(icon, 10f);
                else GuideOff();
            }
            else
            {
                var target = WireGuideTarget();
                if (target != null) GuideTo(target, 8f);
                else GuideOff();
            }
            CheckComplete();
        }

        void TickWire(float dt)
        {
            termClick = OnTermClicked;
            termPress = OnTermPressed;
            termDrag = OnTermDragged;
            termRelease = OnTermReleased;
        }

        // ------------------------------------------------------------ ③ 贴标识

        void BuildStickerTray(Transform p, float x, float y, float w)
        {
            Label(p, "贴标识标题", "接线校验通过 · 给零线排、接地排贴标识", 0f, y - 34f, w + 40f, 30f, 19, Warn, TextAnchor.MiddleLeft, true);
            float hw = (w - 20f) * 0.5f;
            stickerPeRt = TraySticker(p, "接地标识", "K3301/sticker_pe", "PE 接地排", x, y, hw, !stickerPe, () => TapSticker(true));
            stickerNRt = TraySticker(p, "零排标识", "K3301/sticker_n", "N 零线排", x + hw + 20f, y, hw, !stickerN, () => TapSticker(false));
        }

        RectTransform TraySticker(Transform p, string name, string key, string target, float x, float y, float w, bool todo, Action onTap)
        {
            var card = RoundBox(p, name + "待贴", x, y, w, 236f, todo ? PanelHi : Hex("#1E5A3C"), 12f);
            card.raycastTarget = true;
            var rt = card.rectTransform;
            Pic(rt, "贴纸", key, w * 0.5f - 56f, 14f, 112f, 112f);
            Label(rt, "名", todo ? "点一下贴上去" : "已贴好 ✓", 10f, 136f, w - 20f, 34f, 21, todo ? Ink : Good, TextAnchor.MiddleCenter, true);
            Label(rt, "副", name + " → " + target, 10f, 174f, w - 20f, 30f, 18, todo ? Muted : Ink, TextAnchor.MiddleCenter, true);
            if (todo) HookButton(card, onTap);
            return rt;
        }

        void TapSticker(bool pe)
        {
            if (wirePhase != WirePhase.Sticker || wireAdvancing) return;
            if (pe ? stickerPe : stickerN) { Info(pe ? "接地标识已经贴好了" : "零排标识已经贴好了"); return; }
            if (pe) stickerPe = true; else stickerN = true;

            // 贴纸从右侧卡片飞到对应的排上
            var fromRt = pe ? stickerPeRt : stickerNRt;
            BoxView pb = FindBox(BoxKind.PB);
            if (fromRt == null || pb == null) { RefreshStage(); return; }
            Vector2 from = PageOf(fromRt), to = pb.Point(pe ? 116f : PbTbX, pe ? PbPeY : 490f);
            var fly = AtC(fxLayer, "贴纸飞行", from.x, from.y, 120f, 120f);
            Pic(fly, "图", pe ? "K3301/sticker_pe" : "K3301/sticker_n", 0f, 0f, 120f, 120f);
            Sfx(SfxKind.Whoosh, 0.8f);
            GuideOff();
            Tween(0.5f, v =>
            {
                if (fly == null) return;
                // 页面坐标 y 向下：先升高再落下
                Vector2 q = Vector2.Lerp(from, to, v) + new Vector2(0f, -Mathf.Sin(v * Mathf.PI) * 110f);
                fly.anchoredPosition = new Vector2(q.x, -q.y);
                float s = 1f - 0.5f * v;
                fly.localScale = new Vector3(s, s, 1f);
            }, () =>
            {
                if (fly != null) { fly.gameObject.SetActive(false); Destroy(fly.gameObject); }
                ScoreGood();
                Sfx(SfxKind.Pop, 0.8f);
                if (pe) stickerPopPe = true; else stickerPopN = true;
                bool last = stickerPe && stickerN;
                if (last) wireAdvancing = true;
                RefreshStage();
                if (last)
                {
                    Toast("配电箱接线完成 ✓ 零排、接地排标识已贴好", ToastKind.Good, 3.4f);
                    Confetti(true);
                    NextStageLater(1.8f);
                }
            });
        }

        // ------------------------------------------------------------ 调试

        public string DebugWire()
        {
            int done = 0;
            foreach (var r in rules) if (r.done) done++;
            return " phase=" + wirePhase + " wired=" + done + "/" + PbWireCount + " screw=" + screwMode + " core=" + wireCore
                + " advancing=" + wireAdvancing + " prep=" + prepTool + "," + stripL + stripR + bendL + bendR + " sticker=" + stickerPe + "," + stickerN;
        }

#if UNITY_EDITOR
        /// <summary>编辑器自测：直接按端子 id 触发点击。</summary>
        public string TestTerm(string id)
        {
            Term t;
            if (!termMap.TryGetValue(id, out t) || termClick == null) return "no term " + id;
            termClick(t);
            return "tap " + id + " loose=" + t.loose;
        }

        /// <summary>编辑器自测：线头准备：剥线、弯圆一次做完。</summary>
        public string TestPrep()
        {
            stripL = stripR = bendL = bendR = true;
            prepTool = 0;
            if (wirePhase == WirePhase.Prep) wirePhase = WirePhase.Wiring;
            wireAdvancing = false;
            RefreshStage();
            return DebugWire();
        }

        /// <summary>编辑器自测：按「拧松 → 接线 → 复紧」的规范流程把没接完的线一键接完。</summary>
        public string TestAutoRun()
        {
            if (wireAdvancing) return DebugWire();
            if (wirePhase == WirePhase.Prep) TestPrep();
            if (wirePhase != WirePhase.Wiring) return DebugWire();
            if (!screwMode) ToggleScrewMode();
            foreach (var r in rules)
            {
                if (r.done) continue;
                if (!SideReady(r, true)) { var ta = FindTightEnd(r, true); if (ta != null && !ta.loose) termClick(ta); }
                if (!SideReady(r, false)) { var tb = FindTightEnd(r, false); if (tb != null && !tb.loose) termClick(tb); }
            }
            ToggleScrewMode();
            foreach (var r in rules)
            {
                if (r.done) continue;
                Term ta = FindLooseEnd(r, true), tb = FindLooseEnd(r, false);
                if (ta == null || tb == null) continue;
                SelectWireColor(r.core);
                termClick(ta);
                termClick(tb);
            }
            ToggleScrewMode();
            foreach (var t in terms)
                if (IsLive(t) && WireOn(t) != null && t.loose) termClick(t);
            return DebugWire();
        }

        public string TestScrewMode()
        {
            ToggleScrewMode();
            return "screw=" + screwMode;
        }

        /// <summary>编辑器自测：选导线颜色（3 红 / 4 蓝 / 5 黄绿）。</summary>
        public string TestCore(int core)
        {
            SelectWireColor(core);
            return "core=" + wireCore;
        }

        /// <summary>编辑器自测：贴标识，0 接地标识，1 零排标识。</summary>
        public string TestSticker(int which)
        {
            TapSticker(which == 0);
            return DebugWire();
        }
#endif
    }
}
