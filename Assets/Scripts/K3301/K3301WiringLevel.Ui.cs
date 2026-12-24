using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace K3301Wiring
{
    public partial class K3301WiringLevel
    {
        static readonly Color UiBgTop = new Color(0.065f, 0.105f, 0.16f, 1f);
        static readonly Color UiBgBot = new Color(0.04f, 0.07f, 0.11f, 1f);
        static readonly Color UiPanel = new Color(0.10f, 0.16f, 0.24f, 1f);
        static readonly Color UiPanelSoft = new Color(0.13f, 0.20f, 0.30f, 1f);
        static readonly Color UiBtnIdle = new Color(0.18f, 0.26f, 0.37f, 1f);
        static readonly Color UiInk = new Color(0.93f, 0.96f, 0.99f, 1f);
        static readonly Color UiMuted = new Color(0.62f, 0.72f, 0.83f, 1f);
        static readonly Color UiAccent = new Color(0.18f, 0.50f, 0.93f, 1f);
        static readonly Color UiOrange = new Color(0.93f, 0.40f, 0.06f, 1f);
        static readonly Color UiGood = new Color(0.18f, 0.75f, 0.44f, 1f);
        static readonly Color UiWarn = new Color(0.95f, 0.79f, 0.30f, 1f);
        static readonly Color UiBad = new Color(0.95f, 0.36f, 0.33f, 1f);
        static readonly Color UiPassBg = new Color(0.08f, 0.28f, 0.20f, 1f);
        static readonly Color TipInfo = new Color(0.86f, 0.93f, 1f, 1f);
        static readonly Color TipGood = new Color(0.32f, 0.92f, 0.58f, 1f);
        static readonly Color TipWarn = new Color(1f, 0.83f, 0.36f, 1f);
        static readonly Color TipBad = new Color(1f, 0.52f, 0.46f, 1f);
        static readonly Color TipAccent = new Color(0.35f, 0.68f, 1f, 1f);

        static readonly Color YellowFrame = new Color(0.93f, 0.70f, 0.17f, 1f);
        static readonly Color YellowBand = new Color(0.98f, 0.82f, 0.31f, 1f);
        static readonly Color InnerPlate = new Color(0.99f, 0.99f, 0.97f, 1f);
        static readonly Color DarkInk = new Color(0.09f, 0.11f, 0.15f, 1f);
        static readonly Color DarkMuted = new Color(0.22f, 0.27f, 0.33f, 1f);
        static readonly Color CopperCol = new Color(0.83f, 0.56f, 0.30f, 1f);
        static readonly Color RailGray = new Color(0.62f, 0.67f, 0.73f, 1f);

        // 设计画布 1920×1080：子关卡栏 62 + 接线舞台 822 + 提示条 42 + 底栏 130（无顶栏，舞台尽量放大）
        const float StageX = 16f, StageY = 74f, StageW = 1888f, StageH = 822f;
        const float TermBase = 44f, TermHalo = 60f, TermScrew = 40f;
        const float TermTagSize = 17f, TermTagDrop = 44f, TermTagW = 64f;

        enum BoxKind { Z, F, L, D, LoadLamp, LoadMotor }

        RectTransform wireBtnLayer, previewLayer;
        readonly List<Image> previewSegs = new List<Image>();
        readonly List<Image> subTabBg = new List<Image>();
        readonly List<Text> subTabTitle = new List<Text>();
        readonly List<Text> subTabSub = new List<Text>();
        float termK = 1f, wireK = 1f;

        // ------------------------------------------------------------ 基础构建

        void BuildUiRoot()
        {
            circleSprite = LoadResSprite("circle", Vector4.zero);
            ringSprite = LoadResSprite("ring_white", Vector4.zero);
            screwHeadSprite = LoadResSprite("tex_screw_head", Vector4.zero);
            screwCrossSprite = LoadResSprite("tex_screw_slot", Vector4.zero);
            panelSprite = LoadResSprite("panel_round", new Vector4(16f, 16f, 16f, 16f));
            btnSprite = LoadResSprite("btn_round", new Vector4(18f, 18f, 18f, 18f));
            pillSprite = LoadResSprite("btn_pill", new Vector4(30f, 30f, 30f, 30f));
            whiteSprite = panelSprite;

            uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial" }, 32);
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var go = new GameObject("K3301UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root = (RectTransform)go.transform;

            var bg = AtStretch(root, "背景");
            var bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.sprite = whiteSprite;
            bgImg.type = Image.Type.Simple;
            bgImg.color = UiBgBot;
            bgImg.raycastTarget = false;

            // 居中的 1920×1080 设计框：配合 Expand，任何屏幕宽高比下整页完整显示不裁切、不变形
            var designGo = At(root, "设计画布", 0f, 0f, 1920f, 1080f);
            designGo.anchorMin = designGo.anchorMax = new Vector2(0.5f, 0.5f);
            designGo.pivot = new Vector2(0.5f, 0.5f);
            designGo.anchoredPosition = Vector2.zero;
            designGo.sizeDelta = new Vector2(1920f, 1080f);
            var pageRoot = designGo;

            BuildSubTabs(pageRoot);

            // 主接线舞台：拉丝金属背板贴图，整行铺满
            var stageImg = TexImg(pageRoot, "接线舞台", "tex_stage_bg", StageX, StageY, StageW, StageH,
                Vector4.zero, Image.Type.Simple);
            stageImg.raycastTarget = true;
            stageRect = stageImg.rectTransform;
            boardLayer = AtStretch(stageRect, "面板层");
            wireLayer = AtStretch(stageRect, "导线层");
            previewLayer = AtStretch(stageRect, "预览线层");
            termLayer = AtStretch(stageRect, "端子层");
            wireBtnLayer = AtStretch(stageRect, "拆线按钮层");

            for (int i = 0; i < 22; i++)
            {
                var seg = ChildSeg(previewLayer, "预览线" + i, 1f);
                seg.gameObject.SetActive(false);
                previewSegs.Add(seg);
            }

            BuildTipBar(pageRoot);
            BuildBottomBar(pageRoot);
            modalLayer = AtStretch(pageRoot, "弹窗层");
            fxLayer = AtStretch(pageRoot, "特效层");

            // 螺丝刀浮标（拧螺钉模式下跟随鼠标）
            var fl = At(fxLayer, "螺丝刀浮标", 0, 0, 84f, 84f);
            fl.anchorMin = fl.anchorMax = new Vector2(0.5f, 0.5f);
            fl.pivot = new Vector2(0.5f, 0.5f);
            var flImg = fl.gameObject.AddComponent<Image>();
            flImg.sprite = LoadResSprite("tool_screwdriver", Vector4.zero);
            flImg.preserveAspect = true;
            flImg.raycastTarget = false;
            screwdriverFloatRt = fl;
            screwdriverFloatRt.gameObject.SetActive(false);
        }

        // 顶部只保留子关卡栏：6 个子关标签 + 右侧「重玩 / 返回选关」；不显示标题、得分与进度牌
        void BuildSubTabs(Transform pageRoot)
        {
            var bar = PanelBox(pageRoot, "子关卡栏", 16f, 8f, 1888f, 62f, UiPanel);
            for (int i = 0; i < SubCount; i++)
            {
                int idx = i;
                float x = 10f + i * 280f;
                var b = PanelButton(bar.transform, "子关" + (i + 1), x, 7f, 272f, 48f, UiBtnIdle, () =>
                {
                    if (idx == curSub) { Sfx(0); return; }
                    GoToSub(idx);
                });
                subTabBg.Add(b);
                subTabTitle.Add(Label(b.transform, "标题", segs[i].title, 10f, 3f, 254f, 24f, 19, UiInk, TextAnchor.MiddleLeft, true));
                subTabSub.Add(Label(b.transform, "进度", "", 10f, 25f, 254f, 19f, 14, UiMuted, TextAnchor.MiddleLeft));
            }

            var retryBtn = PanelButton(bar.transform, "重玩", 1694f, 7f, 66f, 48f, UiBtnIdle, () => ResetWholeLevel());
            Label(retryBtn.transform, "文字", "重玩", 0f, 0f, 66f, 48f, 19, UiInk, TextAnchor.MiddleCenter, true);

            var exitBtn = PanelButton(bar.transform, "返回选关", 1768f, 7f, 110f, 48f, UiBtnIdle, () => LevelExit.ToLevelSelect());
            Label(exitBtn.transform, "文字", "返回选关", 0f, 0f, 110f, 48f, 19, UiInk, TextAnchor.MiddleCenter, true);
        }

        void BuildTipBar(Transform pageRoot)
        {
            var bar = PanelBox(pageRoot, "提示条", 16f, 900f, 1888f, 42f, new Color(0.09f, 0.15f, 0.23f, 1f));
            var icon = IconImg(bar.transform, "图标", "ui_info", 10f, 8f, 26f, 26f);
            icon.color = TipInfo;
            tipTextComp = Label(bar.transform, "提示文字", "", 46f, 0f, 1826f, 42f, 20, TipInfo, TextAnchor.MiddleLeft, true);
            tipTextComp.horizontalOverflow = HorizontalWrapMode.Wrap;
            tipTextComp.verticalOverflow = VerticalWrapMode.Truncate;
        }

        void ShowTip(string text, Color color)
        {
            tipText = text;
            tipColor = color;
            if (tipTextComp != null)
            {
                tipTextComp.text = text;
                tipTextComp.color = color;
            }
        }

        void BuildBottomBar(Transform pageRoot)
        {
            // 底栏只占左侧 1668，右下角留给 AI 助手按钮
            var bar = PanelBox(pageRoot, "底部操作栏", 16f, 946f, 1668f, 130f, UiPanel);
            screwdriverBtnBg = PanelButton(bar.transform, "螺丝刀按钮", 16f, 8f, 162f, 56f, UiAccent, ToggleScrewMode);
            IconImg(screwdriverBtnBg.transform, "图标", "tool_screwdriver", 10f, 10f, 36f, 36f);
            screwdriverIcon = screwdriverBtnBg.transform.Find("图标").GetComponent<Image>();
            Label(screwdriverBtnBg.transform, "文字", "螺丝刀", 50f, 0f, 108f, 56f, 23, Color.white, TextAnchor.MiddleLeft, true);

            var stripB = PanelButton(bar.transform, "拆线按钮", 188f, 8f, 116f, 56f, UiBtnIdle, ToggleStripMode);
            stripBtnBg = stripB;
            Label(stripB.transform, "文字", "拆线", 0f, 0f, 116f, 56f, 23, UiInk, TextAnchor.MiddleCenter, true);

            var clearB = PanelButton(bar.transform, "清线按钮", 314f, 8f, 112f, 56f, UiBtnIdle, () => ResetLevel(false));
            Label(clearB.transform, "文字", "清线", 0f, 0f, 112f, 56f, 23, UiInk, TextAnchor.MiddleCenter, true);

            PanelBox(bar.transform, "分隔线", 440f, 10f, 2f, 52f, new Color(1f, 1f, 1f, 0.14f));

            float[] packXs = { 454f, 668f, 882f, 1096f };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var b = PanelButton(bar.transform, "电缆包" + i, packXs[i], 8f, 204f, 56f, UiBtnIdle, () => SelectCablePack(idx));
                packBtns[i] = b;
                var t = Label(b.transform, "文字", "", 4f, 0f, 332f, 56f, 20, UiInk, TextAnchor.MiddleCenter, true);
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                packTexts[i] = t;
            }

            var checkB = PanelButton(bar.transform, "检查接线按钮", 1328f, 8f, 324f, 56f, UiGood, () => CheckWiring());
            checkBtnText = Label(checkB.transform, "文字", "检查接线", 0f, 0f, 324f, 56f, 26, Color.white, TextAnchor.MiddleCenter, true);

            // 第二行线芯颜色选择
            Label(bar.transform, "线芯提示", "线芯颜色：", 16f, 70f, 118f, 48f, 20, UiMuted, TextAnchor.MiddleLeft, true);
            colorBarRt = At(bar.transform, "色卡行", 134f, 70f, 900f, 48f);

            Label(bar.transform, "规则说明", "橙圈 ×＝已拧松可接线 ｜ 蓝线 N 只接零排、黄绿 PE 只接接地排\n每颗螺钉分孔压 1 根线 · 接完用螺丝刀复紧橙圈螺钉", 1050f, 68f, 606f, 54f, 15, UiMuted, TextAnchor.MiddleLeft);
        }

        void RefreshColorSwatches(bool rebuild)
        {
            var cd = GetCableDef(curPack);
            if (rebuild && colorBarRt != null)
            {
                ClearChildren(colorBarRt);
                colorButtons.Clear(); colorBtnBg.Clear(); colorBtnText.Clear();
                float bw = cd.colors.Length >= 4 ? 162f : 178f;
                float gap = 10f;
                for (int i = 0; i < cd.colors.Length; i++)
                {
                    int idx = i;
                    Color c = KindColors[cd.colors[i]];
                    var b = PanelButton(colorBarRt, "色卡" + i, i * (bw + gap), 1f, bw, 46f, UiBtnIdle, () => SelectWireColorIndex(idx));
                    var dot = ChildCircle(b.transform, "色点", 24f, c);
                    dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                    dot.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    dot.rectTransform.anchoredPosition = new Vector2(24f, 0f);
                    var lbl = Label(b.transform, "字", KindNames[cd.colors[i]], 40f, 0f, bw - 42f, 46f, 19, UiInk, TextAnchor.MiddleLeft, true);
                    colorButtons.Add(b.GetComponent<Button>());
                    colorBtnBg.Add(b);
                    colorBtnText.Add(lbl);
                }
            }

            for (int i = 0; i < colorBtnBg.Count; i++)
            {
                bool active = i < cd.colors.Length && cd.colors[i] == curColor && !screwMode && !stripMode;
                colorBtnBg[i].color = active ? UiAccent : UiBtnIdle;
            }

            // 底部线材按钮：每个子关只显示本子关需要的一种线材，并放大成一条横幅
            int needPack = (int)segs[curSub].pack;
            for (int i = 0; i < packBtns.Length; i++)
            {
                if (packBtns[i] == null) continue;
                bool show = i == needPack;
                var rt = packBtns[i].rectTransform;
                if (rt.gameObject.activeSelf != show) rt.gameObject.SetActive(show);
                if (!show) continue;
                rt.anchoredPosition = new Vector2(454f, -8f);
                rt.sizeDelta = new Vector2(340f, 56f);
                bool sel = i == (int)curPack;
                packBtns[i].color = sel ? UiAccent : UiBtnIdle;
                if (packTexts[i] != null)
                {
                    packTexts[i].text = cableDefs[i].name + " · " + cableDefs[i].sub;
                    packTexts[i].color = sel ? Color.white : UiInk;
                }
            }
        }

        void RefreshModeVisuals()
        {
            if (screwdriverBtnBg != null)
                screwdriverBtnBg.color = screwMode ? UiOrange : UiAccent;
            if (stripBtnBg != null)
                stripBtnBg.color = stripMode ? UiOrange : UiBtnIdle;
        }

        void RefreshSubTabs()
        {
            for (int i = 0; i < SubCount && i < subTabBg.Count; i++)
            {
                int total = 0, done = 0;
                foreach (var r in rules) if (r.segIdx == i) total++;
                bool passed = subPassed[i];
                bool cur = i == curSub;
                if (cur) { foreach (var r in activeRules) if (IsRuleWired(r)) done++; }
                else if (passed) done = total;

                subTabBg[i].color = cur ? UiAccent : (passed ? UiPassBg : UiBtnIdle);
                subTabTitle[i].color = (passed && !cur) ? TipGood : UiInk;
                subTabSub[i].color = passed ? TipGood : (cur ? TipInfo : UiMuted);
                string spec = segs[i].spec;
                subTabSub[i].text = passed
                    ? $"已通过 · {total}/{total} 根"
                    : (cur ? $"{spec} · {done}/{total} 根" : $"{spec} · 共 {total} 根");
            }
        }

        void RefreshTaskCards()
        {
            RefreshSubTabs();
            RefreshScoreUI();
        }

        bool IsRuleWired(WireRule r)
        {
            foreach (var w in wires)
            {
                if (!r.Matches(w.a, w.b)) continue;
                if (w.pack != r.pack || w.color != r.color) continue;
                if (CountWiresOn(w.a) == 1 && CountWiresOn(w.b) == 1) return true;
            }
            return false;
        }

        // ------------------------------------------------------------ 子关卡接线板

        static Vector2 BoxSize(BoxKind k)
        {
            switch (k)
            {
                case BoxKind.Z: return new Vector2(460f, 372f);
                case BoxKind.F: return new Vector2(680f, 372f);
                case BoxKind.L: return new Vector2(470f, 344f);
                case BoxKind.D: return new Vector2(520f, 344f);
                default: return new Vector2(518f, 216f);
            }
        }

        void RebuildBoard()
        {
            doorStatusText = null;
            ClearChildren(boardLayer);
            ClearChildren(wireLayer);
            ClearChildren(termLayer);
            ClearChildren(wireBtnLayer);
            foreach (var t in terms)
            {
                t.rt = null; t.screwRt = null; t.halo = null; t.border = null; t.screwHead = null; t.screwCross = null;
            }
            termStagePos.Clear();
            ClearPreviewLine();
            termK = 1f; wireK = 1f;

            switch (curSub)
            {
                case 0: BuildPair(BoxKind.Z, BoxKind.F); break;
                case 1: BuildPair(BoxKind.F, BoxKind.L); break;
                case 2: BuildPair(BoxKind.F, BoxKind.D); break;
                case 3: BuildPair(BoxKind.L, BoxKind.LoadLamp); break;
                case 4: BuildPair(BoxKind.D, BoxKind.LoadMotor); break;
                default: BuildSingle(BoxKind.D); break;
            }
        }

        void ClearChildren(Transform t)
        {
            if (t == null) return;
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i);
                // 先失活并摘出父节点，再延迟销毁：同一帧内重建时旧按钮不会与新按钮重名被误点
                c.gameObject.SetActive(false);
                c.SetParent(null, false);
                Destroy(c.gameObject);
            }
        }

        // 两个箱体并排，按舞台宽高取最大缩放
        void BuildPair(BoxKind ka, BoxKind kb)
        {
            Vector2 sa = BoxSize(ka), sb = BoxSize(kb);
            const float marginX = 24f, gap = 44f, marginY = 24f;
            float k = Mathf.Min((StageW - marginX * 2f - gap) / (sa.x + sb.x), (StageH - marginY * 2f) / Mathf.Max(sa.y, sb.y));
            k = Mathf.Min(k, 2.2f);
            float totalW = sa.x * k + gap + sb.x * k;
            float x0 = (StageW - totalW) * 0.5f;
            float ya = (StageH - sa.y * k) * 0.5f;
            float yb = (StageH - sb.y * k) * 0.5f;
            termK = k; wireK = k;
            PaintBox(ka, MakeBox(ka, x0, ya, k));
            PaintBox(kb, MakeBox(kb, x0 + sa.x * k + gap, yb, k));
        }

        void BuildSingle(BoxKind ka)
        {
            Vector2 s = BoxSize(ka);
            float k = Mathf.Min((StageW - 48f) / s.x, (StageH - 48f) / s.y);
            k = Mathf.Min(k, 2.1f);
            float x = (StageW - s.x * k) * 0.5f, y = (StageH - s.y * k) * 0.5f;
            termK = k; wireK = k;
            PaintBox(ka, MakeBox(ka, x, y, k));
        }

        BoxPainter MakeBox(BoxKind kind, float x, float y, float k)
        {
            string name, tex = "tex_box_yellow";
            switch (kind)
            {
                case BoxKind.Z: name = "总配电箱"; break;
                case BoxKind.F: name = "分配电箱"; break;
                case BoxKind.L: name = "照明开关箱"; break;
                case BoxKind.D: name = "动力开关箱"; break;
                case BoxKind.LoadLamp: name = "照明负荷箱"; tex = "tex_box_gray"; break;
                default: name = "动力负荷箱"; tex = "tex_box_gray"; break;
            }
            Vector2 size = BoxSize(kind);
            float sw = size.x * k, sh = size.y * k;
            float ppu = 1f / Mathf.Max(0.01f, k);
            var shadow = TexImg(boardLayer, name + "阴影", "tex_box_shadow", x - 10f * k, y - 8f * k, sw + 20f * k, sh + 22f * k,
                new Vector4(32f, 32f, 32f, 32f), Image.Type.Sliced, false, ppu);
            shadow.color = new Color(1f, 1f, 1f, 0.85f);
            var outer = TexImg(boardLayer, name, tex, x, y, sw, sh, new Vector4(40f, 40f, 40f, 40f), Image.Type.Sliced, false, ppu);
            return new BoxPainter { L = this, p = outer.rectTransform, k = k };
        }

        void PaintBox(BoxKind kind, BoxPainter b)
        {
            switch (kind)
            {
                case BoxKind.Z: PaintZ(b); break;
                case BoxKind.F: PaintF(b); break;
                case BoxKind.L: PaintL(b); break;
                case BoxKind.D: PaintD(b); break;
                case BoxKind.LoadLamp: PaintLoad(b, true); break;
                case BoxKind.LoadMotor: PaintLoad(b, false); break;
            }
        }

        void BoxHeader(BoxPainter b, string title, string rightTag, float w)
        {
            b.Txt("箱名", title, 28f, 21f, w - 56f, 26f, 22, new Color(0.16f, 0.11f, 0.02f), TextAnchor.MiddleLeft, true);
            if (!string.IsNullOrEmpty(rightTag))
                b.Txt("箱签", rightTag, w - 326f, 22f, 300f, 24f, 16, new Color(0.26f, 0.19f, 0.06f), TextAnchor.MiddleRight, true);
            b.Panel("眉线", 27f, 47f, w - 54f, 2f, new Color(0.20f, 0.14f, 0.05f, 0.28f));
        }

        // 一级箱 总配电箱（设计尺寸 460×372）
        void PaintZ(BoxPainter b)
        {
            BoxHeader(b, "一级箱  总配电箱", "", 460f);
            b.Txt("出线标题", "总出线断路器下端", 28f, 49f, 240f, 22f, 17, DarkInk, TextAnchor.MiddleLeft, true);
            b.Rail("导轨", 30f, 176f, 220f, 44f);
            b.Term("Z_L1", 64f, 118f);
            b.Term("Z_L2", 132f, 118f);
            b.Term("Z_L3", 200f, 118f);
            b.Dev("总断路器", "breaker_3p", 80f, 134f, 104f, 150f);

            b.Dev("N贴纸", "sticker_n", 276f, 66f, 28f, 28f);
            b.Strong("N标题", "N 零线排", 310f, 66f, 132f, 28f, 19, new Color(0.06f, 0.28f, 0.74f), TextAnchor.MiddleLeft, true);
            b.Bus("N铜排", 272f, 110f, 166f, 34f, new Color(0.18f, 0.44f, 0.89f));
            b.Term("Z_N0", 312f, 126f);
            b.Term("Z_N1", 398f, 126f);

            b.Dev("PE贴纸", "sticker_pe", 276f, 186f, 28f, 28f);
            b.Strong("PE标题", "PE 接地铜排", 310f, 186f, 138f, 26f, 19, new Color(0.24f, 0.40f, 0.04f), TextAnchor.MiddleLeft, true);
            b.Bus("PE铜排", 272f, 228f, 166f, 34f, new Color(0.65f, 0.78f, 0.16f));
            b.Term("Z_PE0", 312f, 244f);
            b.Term("Z_PE1", 398f, 244f);

            b.Dev("禁止合闸牌", "sign_noclose", 28f, 290f, 128f, 58f);
            b.Txt("挂牌1", "已分闸停电挂牌", 164f, 290f, 270f, 26f, 18, new Color(0.12f, 0.55f, 0.28f), TextAnchor.MiddleLeft, true);
            b.Txt("挂牌2", "隔离断开后方可接线", 164f, 318f, 270f, 26f, 17, DarkMuted, TextAnchor.MiddleLeft);
        }

        // 二级箱 分配电箱（设计尺寸 680×372）
        void PaintF(BoxPainter b)
        {
            BoxHeader(b, "二级箱  分配电箱", "进5芯 / 照明3芯 / 动力4芯", 680f);
            b.Txt("进线标题", "主断路器 QF（40A）进线", 22f, 49f, 210f, 22f, 16, DarkInk, TextAnchor.MiddleLeft, true);
            b.Txt("1QF标题", "照明支路 1QF（2P）", 232f, 49f, 160f, 22f, 16, DarkInk, TextAnchor.MiddleCenter, true);
            b.Txt("2QF标题", "动力支路 2QF（3P）", 430f, 49f, 170f, 22f, 16, DarkInk, TextAnchor.MiddleCenter, true);
            b.Rail("导轨", 24f, 174f, 628f, 44f);

            b.Term("F_QF_L1", 56f, 116f);
            b.Term("F_QF_L2", 116f, 116f);
            b.Term("F_QF_L3", 176f, 116f);
            b.Term("F_1QF_L", 308f, 116f);
            b.Term("F_2QF_L1", 448f, 116f);
            b.Term("F_2QF_L2", 512f, 116f);
            b.Term("F_2QF_L3", 576f, 116f);

            b.Dev("QF图", "breaker_3p", 58f, 139f, 116f, 112f);
            b.Dev("1QF图", "breaker_2p", 272f, 139f, 76f, 112f);
            b.Dev("2QF图", "breaker_3p", 454f, 139f, 116f, 112f);

            b.Dev("FN贴纸", "sticker_n", 24f, 261f, 26f, 26f);
            b.Strong("FN标题", "N 零排", 52f, 261f, 74f, 26f, 18, new Color(0.06f, 0.28f, 0.74f), TextAnchor.MiddleLeft, true);
            b.Bus("FN铜排", 126f, 257f, 534f, 34f, new Color(0.18f, 0.44f, 0.89f));
            for (int i = 0; i < 5; i++) b.Term("F_N" + i, 180f + i * 110f, 274f);

            b.Dev("FPE贴纸", "sticker_pe", 24f, 311f, 26f, 26f);
            b.Strong("FPE标题", "PE 地排", 52f, 311f, 74f, 26f, 18, new Color(0.24f, 0.40f, 0.04f), TextAnchor.MiddleLeft, true);
            b.Bus("FPE铜排", 126f, 308f, 534f, 34f, new Color(0.65f, 0.78f, 0.16f));
            for (int i = 0; i < 5; i++) b.Term("F_PE" + i, 180f + i * 110f, 325f);
        }

        // 三级箱 照明开关箱（设计尺寸 470×344）
        void PaintL(BoxPainter b)
        {
            BoxHeader(b, "三级箱  照明开关箱", "", 470f);
            b.Wire("内线L", 180f, 104f, 180f, 266f, new Color(0.80f, 0.38f, 0.34f));
            b.Wire("内线N", 270f, 104f, 270f, 266f, new Color(0.42f, 0.62f, 0.88f));
            b.Wire("内线PE", 360f, 104f, 360f, 266f, new Color(0.68f, 0.78f, 0.30f));
            b.Rail("导轨", 26f, 164f, 418f, 44f);
            b.Dev("QF1图", "breaker_2p", 148f, 128f, 64f, 94f);
            b.Dev("QF2图", "rcd_3p", 227f, 128f, 86f, 94f);

            b.Txt("进线标", "进线", 22f, 88f, 80f, 32f, 20, DarkInk, TextAnchor.MiddleLeft, true);
            b.Term("L_IN_L", 180f, 104f);
            b.Term("L_IN_N", 270f, 104f);
            b.Term("L_IN_PE", 360f, 104f);
            b.Txt("出线标", "出线", 22f, 250f, 80f, 32f, 20, DarkInk, TextAnchor.MiddleLeft, true);
            b.Term("L_OUT_L", 180f, 266f);
            b.Term("L_OUT_N", 270f, 266f);
            b.Term("L_OUT_PE", 360f, 266f);
            b.Txt("内部注", "箱内 QF1/漏保已预连，只需接外部线", 94f, 302f, 360f, 24f, 16, DarkMuted, TextAnchor.MiddleCenter);
        }

        // 三级箱 动力开关箱（设计尺寸 520×344）
        void PaintD(BoxPainter b)
        {
            BoxHeader(b, "三级箱  动力开关箱", "", 520f);
            doorStatusText = b.Txt("门状态", "保护线待补装", 300f, 21f, 190f, 26f, 16, new Color(0.50f, 0.08f, 0.02f), TextAnchor.MiddleRight, true);
            b.Wire("内线1", 158f, 100f, 158f, 236f, new Color(0.80f, 0.38f, 0.34f));
            b.Wire("内线2", 234f, 100f, 234f, 236f, new Color(0.68f, 0.78f, 0.30f));
            b.Wire("内线3", 310f, 100f, 310f, 236f, new Color(0.80f, 0.38f, 0.34f));
            b.Wire("内线4", 386f, 100f, 386f, 236f, new Color(0.68f, 0.78f, 0.30f));
            b.Rail("导轨", 118f, 146f, 344f, 44f);
            b.Dev("QF1图", "breaker_3p", 123f, 122f, 70f, 70f);
            b.Dev("QF2图", "rcd_3p", 265f, 122f, 90f, 70f);

            b.Txt("进线标", "进线", 22f, 84f, 70f, 32f, 20, DarkInk, TextAnchor.MiddleLeft, true);
            b.Term("D_IN_L1", 158f, 100f);
            b.Term("D_IN_L2", 234f, 100f);
            b.Term("D_IN_L3", 310f, 100f);
            b.Term("D_IN_PE", 386f, 100f);
            b.Txt("出线标", "出线", 22f, 220f, 70f, 32f, 20, DarkInk, TextAnchor.MiddleLeft, true);
            b.Term("D_OUT_U", 158f, 236f);
            b.Term("D_OUT_V", 234f, 236f);
            b.Term("D_OUT_W", 310f, 236f);
            b.Term("D_OUT_PE", 386f, 236f);

            // 箱门保护线维修区（底部）
            b.Panel("门立柱", 12f, 276f, 12f, 52f, YellowFrame);
            b.Dev("门PE贴纸", "sticker_pe", 34f, 289f, 26f, 26f);
            b.Bus("门PE铜座", 72f, 285f, 74f, 34f, new Color(0.65f, 0.78f, 0.16f));
            b.Term("D_DOOR_PE", 106f, 302f);
            b.Bus("箱PE铜排", 266f, 285f, 226f, 34f, new Color(0.65f, 0.78f, 0.16f));
            b.Term("D_BOX_PE0", 314f, 302f);
            b.Term("D_BOX_PE1", 444f, 302f);
        }

        // 负荷端子箱（单排：照明灯 3 端或三相电机 4 端，设计尺寸 518×216）
        void PaintLoad(BoxPainter b, bool lamp)
        {
            BoxHeader(b, "用电负荷接线端（出线接到这里）", "", 518f);
            if (lamp)
            {
                b.Dev("灯泡图", "bulb", 20f, 56f, 62f, 88f);
                b.Txt("灯标题", "照明灯负荷（一火一零一地）", 88f, 56f, 400f, 26f, 19, DarkInk, TextAnchor.MiddleLeft, true);
                b.Term("M_L_L", 230f, 130f);
                b.Term("M_L_N", 316f, 130f);
                b.Term("M_L_PE", 402f, 130f);
                b.Txt("灯注", "三芯 YC-3×4：L 红线 · N 蓝线 · PE 黄绿线", 20f, 170f, 478f, 24f, 15, DarkMuted, TextAnchor.MiddleCenter);
            }
            else
            {
                b.Dev("电机图", "motor", 14f, 52f, 86f, 78f);
                b.Txt("机标题", "三相电动机负荷（三火一地）", 104f, 54f, 400f, 26f, 19, DarkInk, TextAnchor.MiddleLeft, true);
                b.Term("M_U", 132f, 128f);
                b.Term("M_V", 226f, 128f);
                b.Term("M_W", 320f, 128f);
                b.Term("M_PE", 414f, 128f);
                b.Txt("机注", "四芯 YC-4×4：U 黄 · V 绿 · W 红 · PE 黄绿", 20f, 170f, 478f, 24f, 15, DarkMuted, TextAnchor.MiddleCenter);
            }
        }

        // 以设计坐标（箱体左上角为原点、未缩放）绘制箱内元素，BoxPainter 统一乘以缩放系数
        sealed class BoxPainter
        {
            public K3301WiringLevel L;
            public Transform p;
            public float k;
            public float S(float v) { return v * k; }
            public int F(float v) { return Mathf.Max(1, Mathf.RoundToInt(v * k)); }
            public Text Txt(string n, string text, float x, float y, float w, float h, int size, Color c,
                TextAnchor a = TextAnchor.MiddleLeft, bool bold = false)
            {
                return L.Label(p, n, text, S(x), S(y), S(w), S(h), F(size), c, a, bold);
            }
            public Text Strong(string n, string text, float x, float y, float w, float h, int size, Color c,
                TextAnchor a = TextAnchor.MiddleLeft, bool bold = true)
            {
                return L.StrongLabel(p, n, text, S(x), S(y), S(w), S(h), F(size), c, a, bold);
            }
            public RectTransform Panel(string n, float x, float y, float w, float h, Color c)
            {
                return L.PanelBox(p, n, S(x), S(y), S(w), S(h), c);
            }
            public Image Dev(string n, string key, float x, float y, float w, float h)
            {
                return L.DeviceImg(p, n, key, S(x), S(y), S(w), S(h), k);
            }
            public Image Pic(string n, string key, float x, float y, float w, float h)
            {
                return L.SpriteImg(p, n, key, S(x), S(y), S(w), S(h));
            }
            public void Bus(string n, float x, float y, float w, float h, Color stripe)
            {
                L.Busbar(p, n, S(x), S(y), S(w), S(h), stripe, k);
            }
            public void Rail(string n, float x, float y, float w, float h)
            {
                L.DinRail(p, n, S(x), S(y), S(w), S(h), k);
            }
            public void Wire(string n, float x1, float y1, float x2, float y2, Color c)
            {
                L.InternalWire(p, S(x1), S(y1), S(x2), S(y2), c, k);
            }
            public void Term(string id, float x, float y)
            {
                L.PlaceTermOn(p, id, S(x), S(y));
            }
        }

        // 端子与螺钉构建（所有端子统一在 termLayer 生成，保证在导线层之上不被线遮住）
        readonly Dictionary<string, Vector2> termStagePos = new Dictionary<string, Vector2>();

        void PlaceTermOn(Transform boxTransform, string id, float localX, float localY)
        {
            // 把端子放到全局 termLayer 上（不随箱子局部坐标），确保画在导线之上
            var t = boxTransform;
            float ax = 0f, ay = 0f;
            while (t != null && t != stageRect)
            {
                var trt = t as RectTransform;
                if (trt != null)
                {
                    ax += trt.anchoredPosition.x;
                    ay += trt.anchoredPosition.y;
                }
                t = t.parent;
            }
            termStagePos[id] = new Vector2(ax + localX, ay - localY);
            CreateTermButtonIfNeeded(id);
        }

        void CreateTermButtonIfNeeded(string id)
        {
            if (termMap == null || !termMap.TryGetValue(id, out var term) || term.rt != null) return;
            Vector2 p = termStagePos[id]; // anchoredPosition（x, -y）相对舞台左上角
            float k = termK;
            var rt = At(termLayer, "端子_" + id, p.x, -p.y, 50f * k, 50f * k);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = p;
            term.rt = rt;
            term.basePos = p;

            var border = ChildCircle(rt, "底座", TermBase * k, new Color(0.10f, 0.12f, 0.16f, 1f));
            border.raycastTarget = false;
            term.border = border;

            // 橙圈（拧松时显示）
            var haloGo = At(rt, "橙圈", 0f, 0f, TermHalo * k, TermHalo * k);
            haloGo.anchorMin = haloGo.anchorMax = new Vector2(0.5f, 0.5f);
            haloGo.pivot = new Vector2(0.5f, 0.5f);
            haloGo.anchoredPosition = Vector2.zero;
            var halo = haloGo.gameObject.AddComponent<Image>();
            halo.sprite = ringSprite;
            halo.color = new Color(1f, 0.60f, 0.05f, 1f);
            halo.raycastTarget = false;
            term.halo = halo;
            haloGo.gameObject.SetActive(false);

            // 螺钉头与十字槽容器（旋转拧动）
            var screwGo = At(rt, "螺钉", 0f, 0f, TermScrew * k, TermScrew * k);
            screwGo.anchorMin = screwGo.anchorMax = new Vector2(0.5f, 0.5f);
            screwGo.pivot = new Vector2(0.5f, 0.5f);
            screwGo.anchoredPosition = Vector2.zero;
            term.screwRt = screwGo;

            var headGo = At(screwGo, "头", 0f, 0f, TermScrew * k, TermScrew * k);
            headGo.anchorMin = headGo.anchorMax = new Vector2(0.5f, 0.5f);
            headGo.pivot = new Vector2(0.5f, 0.5f);
            headGo.anchoredPosition = Vector2.zero;
            var head = headGo.gameObject.AddComponent<Image>();
            head.sprite = screwHeadSprite;
            head.raycastTarget = false;
            term.screwHead = head;

            var crossGo = At(screwGo, "十字", 0f, 0f, TermScrew * k, TermScrew * k);
            crossGo.anchorMin = crossGo.anchorMax = new Vector2(0.5f, 0.5f);
            crossGo.pivot = new Vector2(0.5f, 0.5f);
            crossGo.anchoredPosition = Vector2.zero;
            var cross = crossGo.gameObject.AddComponent<Image>();
            cross.sprite = screwCrossSprite;
            cross.raycastTarget = false;
            term.screwCross = cross;

            RefreshScrewVisual(term);

            if (!string.IsNullOrEmpty(term.tag))
            {
                float yDown = -p.y - TermTagDrop * k; // p.y 为负的向下坐标，-p.y 即向下正坐标
                var tl = Label(termLayer, "标_" + id, term.tag, p.x - TermTagW * 0.5f * k, yDown, TermTagW * k, 20f * k,
                    Mathf.Max(1, Mathf.RoundToInt(TermTagSize * k)), new Color(0.05f, 0.07f, 0.10f, 1f), TextAnchor.MiddleCenter, true);
                var ol = tl.gameObject.AddComponent<Outline>();
                ol.effectColor = new Color(0.05f, 0.07f, 0.10f, 0.92f);
                ol.effectDistance = new Vector2(0.8f * k, -0.8f * k);
            }

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = border;
            var colors = btn.colors;
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            btn.colors = colors;
            var captured = term;
            btn.onClick.AddListener(() => OnTerminalClicked(captured));
        }

        // ------------------------------------------------------------ 导线绘制（贝塞尔曲线）

        Image ChildSeg(Transform parent, string name, float k = 1f)
        {
            var rt = At(parent, name, 0f, 0f, 10f, 8f);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = whiteSprite;
            im.type = Image.Type.Simple;
            im.raycastTarget = false;
            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.32f);
            sh.effectDistance = new Vector2(0f, -2f * k);
            return im;
        }

        void BuildWireVisual(Wire w)
        {
            Vector2 p0 = w.a.rt.localPosition;
            Vector2 p3 = w.b.rt.localPosition;
            Vector2 c1, c2;
            GetWireControls(p0, p3, out c1, out c2);
            const int N = 22;
            float k = wireK;
            for (int i = 0; i < N; i++)
            {
                Vector2 pa = Bezier(p0, c1, c2, p3, i / (float)N);
                Vector2 pb = Bezier(p0, c1, c2, p3, (i + 1) / (float)N);
                var seg = ChildSeg(wireLayer, "线段", k);
                if (w.color == ColorKind.PE)
                    seg.color = (i % 2 == 0) ? new Color(0.66f, 0.80f, 0.16f, 1f) : new Color(0.40f, 0.62f, 0.10f, 1f);
                else
                    seg.color = KindColors[w.color];
                PlaceSeg(seg, pa, pb, (w.color == ColorKind.PE ? 10f : 9f) * k);
                w.segs.Add(seg);
            }
            // 两端铜鼻子小圆头
            w.endA = MakeEndLug(p0);
            w.endB = MakeEndLug(p3);

            float bs = 32f * k;
            var midGo = At(wireBtnLayer, "拆线钮", 0f, 0f, bs, bs);
            midGo.anchorMin = midGo.anchorMax = new Vector2(0.5f, 0.5f);
            midGo.pivot = new Vector2(0.5f, 0.5f);
            midGo.anchoredPosition = Bezier(p0, c1, c2, p3, 0.5f);
            var bg = midGo.gameObject.AddComponent<Image>();
            bg.sprite = circleSprite;
            bg.color = UiOrange;
            bg.raycastTarget = true;
            var ic = IconImg(midGo.transform, "叉", "ui_cross", 7f * k, 7f * k, 18f * k, 18f * k);
            ic.color = Color.white;
            var btn = midGo.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            var cap = w;
            btn.onClick.AddListener(() =>
            {
                if (!stripMode) return;
                RemoveWire(cap);
                ShowTip("已拆下一根导线", TipInfo);
            });
            w.midBtn = btn;
            w.midGo = midGo.gameObject;
            midGo.gameObject.SetActive(stripMode);
        }

        Image MakeEndLug(Vector2 pos)
        {
            float d = 14f * wireK;
            var rt = At(wireLayer, "铜鼻子", 0f, 0f, d, d);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = circleSprite;
            im.color = new Color(0.85f, 0.63f, 0.30f, 1f);
            im.raycastTarget = false;
            return im;
        }

        void DestroyWireVisual(Wire w)
        {
            foreach (var s in w.segs) if (s != null) Destroy(s.gameObject);
            w.segs.Clear();
            if (w.endA != null) Destroy(w.endA.gameObject);
            if (w.endB != null) Destroy(w.endB.gameObject);
            if (w.midGo != null) Destroy(w.midGo);
        }

        void GetWireControls(Vector2 p0, Vector2 p3, out Vector2 c1, out Vector2 c2)
        {
            float dist = Vector2.Distance(p0, p3);
            float k = Mathf.Max(1f, wireK);
            float sag = Mathf.Clamp(dist * 0.08f, 12f * k, 46f * k);
            float dx = (p3.x - p0.x) * 0.16f;
            c1 = new Vector2(p0.x + dx, p0.y - sag - 14f * k);
            c2 = new Vector2(p3.x - dx, p3.y - sag - 14f * k);
        }

        static Vector2 Bezier(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float u = 1f - t;
            return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        }

        void PlaceSeg(Image img, Vector2 pa, Vector2 pb, float thick)
        {
            Vector2 d = pb - pa;
            float len = Mathf.Max(1f, d.magnitude);
            var rt = img.rectTransform;
            rt.sizeDelta = new Vector2(len + 2.5f, thick);
            rt.anchoredPosition = (pa + pb) * 0.5f;
            rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        void DrawPreviewLine()
        {
            if (wireStart == null || wireLayer == null) return;
            Vector2 p0 = wireStart.rt.localPosition;
            Vector2 screen = GetPointerScreenPos();
            Vector2 mouseLocal;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(wireLayer, screen, null, out mouseLocal))
                return;
            Vector2 p3 = mouseLocal;
            Vector2 c1, c2;
            GetWireControls(p0, p3, out c1, out c2);
            Color col = KindColors[curColor];
            col.a = 0.62f;
            int N = previewSegs.Count;
            for (int i = 0; i < N; i++)
            {
                Vector2 pa = Bezier(p0, c1, c2, p3, i / (float)N);
                Vector2 pb = Bezier(p0, c1, c2, p3, (i + 1) / (float)N);
                previewSegs[i].gameObject.SetActive(true);
                previewSegs[i].color = col;
                PlaceSeg(previewSegs[i], pa, pb, 7f * wireK);
            }
        }

        void ClearPreviewLine()
        {
            foreach (var im in previewSegs)
                if (im != null && im.gameObject.activeSelf) im.gameObject.SetActive(false);
        }

        void RefreshWireDeleteButtons()
        {
            foreach (var w in wires)
            {
                if (w.midGo != null && w.midGo.activeSelf != stripMode)
                    w.midGo.SetActive(stripMode);
            }
            ClearPreviewLine();
        }

        // ------------------------------------------------------------ 检查结果弹窗

        void OnSubPassed()
        {
            subPassed[curSub] = true;
            bool all = true;
            for (int i = 0; i < SubCount; i++) if (!subPassed[i]) all = false;
            RefreshTaskCards();
            if (all) OpenFinalModal(); else OpenSubPassModal();
        }

        int NextUnpassedSub()
        {
            for (int d = 1; d <= SubCount; d++)
            {
                int i = (curSub + d) % SubCount;
                if (!subPassed[i]) return i;
            }
            return curSub;
        }

        void MakeModalDim()
        {
            var dim = AtStretch(modalLayer, "遮罩");
            var dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.sprite = whiteSprite;
            dimImg.color = new Color(0f, 0f, 0f, 0.62f);
            dimImg.raycastTarget = true;
        }

        // 单个子关通过
        void OpenSubPassModal()
        {
            modalOpen = true;
            ClearChildren(modalLayer);
            MakeModalDim();

            float w = 900f, h = 640f;
            var card = PanelBox(modalLayer, "子关通过卡片", (1920f - w) * 0.5f, (1080f - h) * 0.5f, w, h, UiPanel);
            PanelBox(card.transform, "顶部色条", 20f, 0f, w - 40f, 8f, UiGood);
            var cBg = CircleBox(card.transform, "勾底", w * 0.5f, 104f, 104f, new Color(0.09f, 0.32f, 0.21f, 1f));
            SpriteImg(cBg.transform, "勾", "ui_check", 21f, 21f, 62f, 62f).color = TipGood;
            Label(card.transform, "标题", "子关通过！", 0f, 164f, w, 52f, 36, TipGood, TextAnchor.MiddleCenter, true);
            Label(card.transform, "子关名", segs[curSub].title, 0f, 214f, w, 40f, 26, UiInk, TextAnchor.MiddleCenter, true);
            Label(card.transform, "分数", score + " 分", 0f, 254f, w, 64f, 48, UiInk, TextAnchor.MiddleCenter, true);

            string[] lines =
            {
                $"本子关 {activeRules.Count} 根导线：电缆规格、线芯颜色、零地分排全部正确",
                $"用时 {Mathf.FloorToInt(levelTime / 60f):00}:{Mathf.FloorToInt(levelTime % 60f):00}  ·  端子全部复紧 · 无一孔多线"
            };
            for (int i = 0; i < lines.Length; i++)
                Label(card.transform, "说明" + i, lines[i], 40f, 330f + i * 40f, w - 80f, 34f, 21, i == 0 ? TipInfo : UiMuted, TextAnchor.MiddleCenter, i == 0);

            var again = PanelButton(card.transform, "再练一次", 90f, h - 122f, 270f, 72f, UiBtnIdle, () => ResetLevel(true));
            Label(again.transform, "字", "再练一次", 0f, 0f, 270f, 72f, 26, UiInk, TextAnchor.MiddleCenter, true);
            int next = NextUnpassedSub();
            var go = PanelButton(card.transform, "下一子关", w - 90f - 380f, h - 122f, 380f, 72f, UiGood, () => GoToSub(next));
            Label(go.transform, "字", "下一子关  ›", 0f, 0f, 380f, 72f, 27, Color.white, TextAnchor.MiddleCenter, true);
        }

        // 6 个子关全部通过
        void OpenFinalModal()
        {
            modalOpen = true;
            ClearChildren(modalLayer);
            MakeModalDim();

            float w = 920f, h = 700f;
            var card = PanelBox(modalLayer, "通关卡片", (1920f - w) * 0.5f, (1080f - h) * 0.5f, w, h, UiPanel);
            PanelBox(card.transform, "顶部色条", 20f, 0f, w - 40f, 8f, UiGood);
            var cBg = CircleBox(card.transform, "勾底", w * 0.5f, 108f, 108f, new Color(0.09f, 0.32f, 0.21f, 1f));
            SpriteImg(cBg.transform, "勾", "ui_check", 22f, 22f, 64f, 64f).color = TipGood;
            Label(card.transform, "标题", "整关通关！", 0f, 172f, w, 56f, 40, TipGood, TextAnchor.MiddleCenter, true);
            Label(card.transform, "子关总览", "K33-01 六个子关全部接线通过", 0f, 228f, w, 40f, 26, UiInk, TextAnchor.MiddleCenter, true);
            Label(card.transform, "分数", "100 分", 0f, 268f, w, 78f, 56, UiInk, TextAnchor.MiddleCenter, true);

            string[] lines =
            {
                "三级配电外部线路全部按 TN-S 规范搭设完成（6 个子关 · 共 20 根导线）",
                "电缆规格、线芯颜色、零地分排、箱门保护线全部正确",
                $"用时 {Mathf.FloorToInt(levelTime / 60f):00}:{Mathf.FloorToInt(levelTime % 60f):00}  ·  全部端子复紧 · 无一孔多线"
            };
            for (int i = 0; i < lines.Length; i++)
                Label(card.transform, "说明" + i, lines[i], 40f, 360f + i * 44f, w - 80f, 36f, 22, i == 0 ? TipInfo : UiMuted, TextAnchor.MiddleCenter, i == 0);

            var again = PanelButton(card.transform, "再练一次", 110f, h - 130f, 300f, 76f, UiAccent, () => ResetWholeLevel());
            Label(again.transform, "字", "再练一次", 0f, 0f, 300f, 76f, 28, Color.white, TextAnchor.MiddleCenter, true);
            var back = PanelButton(card.transform, "返回选关", w - 110f - 300f, h - 130f, 300f, 76f, UiBtnIdle, () => LevelExit.ToLevelSelect());
            Label(back.transform, "字", "返回选关", 0f, 0f, 300f, 76f, 28, UiInk, TextAnchor.MiddleCenter, true);
        }

        // 子关检查未通过
        void OpenFailModal(List<string> errors, int missingCount, int multiCount)
        {
            modalOpen = true;
            ClearChildren(modalLayer);
            MakeModalDim();

            float w = 1180f, h = 820f;
            var card = PanelBox(modalLayer, "检查结果卡片", (1920f - w) * 0.5f, (1080f - h) * 0.5f, w, h, UiPanel);
            PanelBox(card.transform, "顶部色条", 20f, 0f, w - 40f, 8f, UiWarn);
            SpriteImg(card.transform, "警示图标", "ui_warn", 34f, 26f, 52f, 52f).color = TipWarn;
            Label(card.transform, "标题", $"检查发现 {errors.Count} 处问题（修改后再次点「检查接线」）", 100f, 26f, w - 140f, 52f, 30, UiInk, TextAnchor.MiddleLeft, true);

            var scoreBox = PanelBox(card.transform, "分牌", w - 270f, 88f, 230f, 48f, UiPanelSoft);
            Label(scoreBox.transform, "分", "估算得分  " + score, 0f, 0f, 230f, 48f, 23, score >= 80 ? TipGood : TipWarn, TextAnchor.MiddleCenter, true);
            Label(card.transform, "说明", "提示：橙圈处为未拧紧螺钉；蓝线接 N 零排、黄绿线接 PE 排；同一颗螺钉只压一根线。", 36f, 92f, w - 330f, 44f, 20, UiMuted, TextAnchor.MiddleLeft);

            int maxRows = Mathf.Min(errors.Count, 10);
            for (int i = 0; i < maxRows; i++)
            {
                float ry = 148f + i * 46f;
                var row = PanelBox(card.transform, "错误行" + i, 34f, ry, w - 68f, 40f, new Color(0.14f, 0.21f, 0.31f, 1f));
                PanelBox(row.transform, "色标", 0f, 5f, 5f, 30f, UiBad);
                Label(row.transform, "字", errors[i], 16f, 0f, w - 110f, 40f, 21, UiInk, TextAnchor.MiddleLeft);
            }
            if (errors.Count > maxRows)
                Label(card.transform, "更多", $"……另有 {errors.Count - maxRows} 处问题未展开，可先修正以上项目再检查", 40f, 148f + maxRows * 46f + 6f, w - 80f, 34f, 20, TipWarn, TextAnchor.MiddleLeft);

            var cont = PanelButton(card.transform, "继续修改", 140f, h - 104f, 300f, 68f, UiAccent, () => { CloseModal(); Sfx(0); });
            Label(cont.transform, "字", "继续修改", 0f, 0f, 300f, 68f, 27, Color.white, TextAnchor.MiddleCenter, true);
            var reset = PanelButton(card.transform, "重新接线", w - 140f - 300f, h - 104f, 300f, 68f, UiBtnIdle, () => ResetLevel(false));
            Label(reset.transform, "字", "清空重接", 0f, 0f, 300f, 68f, 27, UiInk, TextAnchor.MiddleCenter, true);
        }

        void CloseModal()
        {
            modalOpen = false;
            if (modalLayer == null) return;
            ClearChildren(modalLayer);
        }

        // ------------------------------------------------------------ UI 工具方法

        Sprite LoadResSprite(string key, Vector4 border)
        {
            if (string.IsNullOrEmpty(key)) return whiteSprite;
            string cacheKey = key + "_" + border.x;
            if (spriteCache.TryGetValue(cacheKey, out var sp) && sp != null) return sp;
            var tex = Resources.Load<Texture2D>(ResDir + "/" + key);
            if (tex == null) tex = Texture2D.whiteTexture;
            float bw = Mathf.Min(border.x, tex.width * 0.45f);
            float bh = Mathf.Min(border.y, tex.height * 0.45f);
            sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(bw, bh, bw, bh));
            spriteCache[cacheKey] = sp;
            return sp;
        }

        RectTransform At(Transform p, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(p, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        RectTransform AtStretch(Transform p, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(p, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        RectTransform PanelBox(Transform p, string name, float x, float y, float w, float h, Color fill)
        {
            var rt = At(p, name, x, y, w, h);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = panelSprite;
            im.type = Image.Type.Sliced;
            im.color = fill;
            im.raycastTarget = false;
            return rt;
        }

        Image PanelButton(Transform p, string name, float x, float y, float w, float h, Color fill, UnityEngine.Events.UnityAction onClick)
        {
            var rt = At(p, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = btnSprite;
            img.type = Image.Type.Sliced;
            img.color = fill;
            img.raycastTarget = true;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.94f, 0.96f, 1f, 1f);
            cb.pressedColor = new Color(0.82f, 0.88f, 0.96f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.05f;
            b.colors = cb;
            if (onClick != null) b.onClick.AddListener(onClick);
            return img;
        }

        Image ChildCircle(Transform p, string name, float d, Color fill)
        {
            var rt = At(p, name, 0f, 0f, d, d);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = circleSprite;
            img.type = Image.Type.Simple;
            img.color = fill;
            img.raycastTarget = false;
            return img;
        }

        Image CircleBox(Transform p, string name, float cx, float cy, float d, Color fill)
        {
            var img = ChildCircle(p, name, d, fill);
            // CircleBox 的 cx/cy 是相对父节点左上角的坐标：父节点 pivot(0,1) anchor(0,1)
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f);
            img.rectTransform.anchoredPosition = new Vector2(cx, -cy);
            return img;
        }

        Text Label(Transform p, string name, string text, float x, float y, float w, float h, int size, Color col,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false)
        {
            var rt = At(p, name, x, y, w, h);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = uiFont;
            t.fontSize = size;
            t.color = col;
            t.alignment = anchor;
            t.text = text;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            return t;
        }

        // 小字号加硬边：提升在浅色面板/金属背景上的可读性
        Text StrongLabel(Transform p, string name, string text, float x, float y, float w, float h, int size, Color col,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = true)
        {
            var t = Label(p, name, text, x, y, w, h, size, col, anchor, bold);
            var ol = t.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(col.r, col.g, col.b, 0.85f);
            ol.effectDistance = new Vector2(0.7f, -0.7f);
            return t;
        }

        Image SpriteImg(Transform p, string name, string resKey, float x, float y, float w, float h)
        {
            var rt = At(p, name, x, y, w, h);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = LoadResSprite(resKey, Vector4.zero);
            im.preserveAspect = true;
            im.raycastTarget = false;
            return im;
        }

        Image DeviceImg(Transform p, string name, string resKey, float x, float y, float w, float h, float k = 1f)
        {
            var im = SpriteImg(p, name, resKey, x, y, w, h);
            var sh = im.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.34f);
            sh.effectDistance = new Vector2(2.2f * k, -2.6f * k);
            return im;
        }

        Image IconImg(Transform p, string name, string resKey, float x, float y, float w, float h)
        {
            return SpriteImg(p, name, resKey, x, y, w, h);
        }

        Image TexImg(Transform p, string name, string key, float x, float y, float w, float h,
            Vector4 border, Image.Type type, bool raycast = false, float ppuMul = 1f)
        {
            var rt = At(p, name, x, y, w, h);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = LoadResSprite(key, border);
            im.type = type;
            im.color = Color.white;
            im.raycastTarget = raycast;
            if (type == Image.Type.Sliced || type == Image.Type.Tiled) im.pixelsPerUnitMultiplier = ppuMul;
            return im;
        }

        void DinRail(Transform p, string name, float x, float y, float w, float h, float k = 1f)
        {
            PanelBox(p, name + "影", x + 2f * k, y + 4f * k, w, h - 4f * k, new Color(0f, 0f, 0f, 0.16f));
            var sp = LoadResSprite("tex_din_rail", Vector4.zero);
            if (sp != null && sp.texture != null) sp.texture.wrapMode = TextureWrapMode.Repeat;
            var rt = At(p, name, x, y, w, h);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = sp;
            im.type = Image.Type.Tiled;
            im.color = Color.white;
            im.raycastTarget = false;
            im.pixelsPerUnitMultiplier = 1f / Mathf.Max(0.01f, k);
        }

        void Busbar(Transform p, string name, float x, float y, float w, float h, Color stripe, float k = 1f)
        {
            var sh = PanelBox(p, name + "影", x + 3f * k, y + 4f * k, w, h, new Color(0f, 0f, 0f, 0.22f));
            sh.GetComponent<Image>().raycastTarget = false;
            TexImg(p, name, "tex_busbar", x, y, w, h, Vector4.zero, Image.Type.Simple, false);
            if (stripe.a > 0f)
                PanelBox(p, name + "色标", x + 10f * k, y + 5f * k, w - 20f * k, 4f * k, stripe);
        }

        void InternalWire(Transform parent, float x1, float y1, float x2, float y2, Color c, float k = 1f)
        {
            Line2D(parent, new Vector2(x1 + 1.2f * k, y1 + 1.2f * k), new Vector2(x2 + 1.2f * k, y2 + 1.2f * k), 5.4f * k, new Color(0f, 0f, 0f, 0.24f));
            Line2D(parent, new Vector2(x1, y1), new Vector2(x2, y2), 4.4f * k, c);
            Line2D(parent, new Vector2(x1 - 0.7f * k, y1), new Vector2(x2 - 0.7f * k, y2), 1.2f * k, new Color(1f, 1f, 1f, 0.25f));
        }

        void Line2D(Transform parent, Vector2 a, Vector2 b, float thick, Color c)
        {
            Vector2 d = b - a;
            float len = Mathf.Max(2f, d.magnitude);
            var rt = At(parent, "内线", 0f, 0f, len + 1f, thick);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2((a.x + b.x) * 0.5f, -(a.y + b.y) * 0.5f);
            rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = whiteSprite;
            im.color = c;
            im.raycastTarget = false;
        }
    }
}
