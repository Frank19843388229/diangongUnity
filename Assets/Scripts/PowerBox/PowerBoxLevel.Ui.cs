using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PowerBox
{
    public partial class PowerBoxLevel
    {
        // =====================================================================
        //  UI
        // =====================================================================
        void BuildUi()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            uiFont = LoadUiFont();
            refTexture = Resources.Load<Texture2D>("PowerBox/ref_schematic");
            if (refTexture == null) refTexture = Resources.Load<Texture2D>("PowerBox/ref_breakers");

            uiCardSprite = Track(BuildRoundedUiSprite(64, 20f, 24f));
            uiPillSprite = Track(BuildRoundedUiSprite(48, 15f, 18f));

            var go = new GameObject("PowerBoxUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            uiCanvas = canvas;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            Transform root = go.transform;

            // ---------- 左上：说明卡 ----------
            var left = MakeCard(root, "说明卡", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -32f), new Vector2(392f, 392f), new Color(1f, 1f, 1f, 0.96f));
            leftCardRect = left;
            MakeLabel(left, "标题", "配电箱断路器安装", 30, Hex("#1B2733"), TextAnchor.MiddleLeft, true, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -16f), new Vector2(348f, 40f));
            MakeImage(left, "分隔线", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -66f), new Vector2(348f, 1.5f), Hex("#E3E8EF"));
            stepsText = MakeLabel(left, "步骤",
                "①蜂鸣档测器件，合格才能上导轨\n②对照电路图把器件按顺序拖到导轨\n③剥线钳剥皮、尖嘴钳弯圆线头，螺丝刀拧松→接线→拧紧\n④地排再接一根黄绿线到箱体接地螺钉\n⑤校验接线，最后给零排、地排贴标识",
                17, Hex("#475467"), TextAnchor.UpperLeft, false, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -78f), new Vector2(348f, 124f));
            deviceListText = MakeLabel(left, "器件进度", "", 17, Hex("#475467"), TextAnchor.UpperLeft, false, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -212f), new Vector2(348f, 150f));
            progressText = MakeLabel(left, "进度", "已安装 0 / 6", 21, AccentBlue, TextAnchor.MiddleLeft, true, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(22f, 16f), new Vector2(226f, 36f));

            var btnRt = MakeNode(left, "重置按钮", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 12f), new Vector2(108f, 46f));
            var btnImg = btnRt.gameObject.AddComponent<Image>();
            btnImg.sprite = uiPillSprite;
            btnImg.type = Image.Type.Sliced;
            btnImg.color = Hex("#EEF2F7");
            btnImg.raycastTarget = true;
            var btn = btnRt.gameObject.AddComponent<Button>();
            btn.targetGraphic = btnImg;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.9f, 0.94f, 0.99f, 1f);
            cb.pressedColor = new Color(0.8f, 0.87f, 0.96f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            btn.onClick.AddListener(OnResetClicked);
            resetBtnRect = btnRt;
            MakeLabel(btnRt, "文字", "重置", 20, Hex("#334155"), TextAnchor.MiddleCenter, true, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(108f, 46f));

            // ---------- 右上：参考图卡 ----------
            var refCard = MakeCard(root, "参考图卡", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-32f, -32f), new Vector2(452f, 470f), new Color(1f, 1f, 1f, 0.96f));
            refCardRect = refCard;
            MakeLabel(refCard, "标题", "参考电路图", 28, Hex("#1B2733"), TextAnchor.MiddleLeft, true, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(200f, 36f));
            MakeLabel(refCard, "放大提示", "点击放大查看", 19, Hex("#2563EB"), TextAnchor.MiddleRight, true, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -18f), new Vector2(190f, 28f));
            var frame = MakeImage(refCard, "图框", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(17f, -56f), new Vector2(418f, 350f), Hex("#D5DCE5"));
            var raw = MakeRefImage(frame.rectTransform, "参考电路图", new Vector2(412f, 344f));
            raw.color = refTexture != null ? Color.white : new Color(0.9f, 0.9f, 0.9f, 1f);
            MakeLabel(refCard, "说明", "对照电路图排列器件，并按颜色接线", 19, Hex("#667085"), TextAnchor.MiddleLeft, false, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -412f), new Vector2(416f, 28f));

            // ---------- 顶部居中：提示条 ----------
            var toastRt = MakeNode(root, "提示条", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(760f, 60f));
            toastRect = toastRt;
            toastImg = toastRt.gameObject.AddComponent<Image>();
            toastImg.sprite = uiPillSprite;
            toastImg.type = Image.Type.Sliced;
            toastImg.color = ToastInfo;
            toastImg.raycastTarget = false;
            toastGroup = toastRt.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            toastGroup.interactable = false;
            toastText = MakeLabel(toastRt, "文字", "", 23, Color.white, TextAnchor.MiddleCenter, true, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740f, 60f));

            // ---------- 常驻返回选关（左下角，桌面/手机布局通用；放在放大层/抽屉层之前，面板打开时让位） ----------
            MakeMobileButton(root, "返回选关", "返回选关", new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(20f, 20f), new Vector2(170f, 52f), Hex("#16A34A"), Color.white, LevelExit.ToLevelSelect);

            // ---------- 接线面板 ----------
            BuildWiringUi(root);

            // ---------- 参考图放大层 ----------
            zoomRoot = MakeNode(root, "参考图放大层", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
            zoomRoot.anchorMin = Vector2.zero;
            zoomRoot.anchorMax = Vector2.one;
            zoomRoot.offsetMin = Vector2.zero;
            zoomRoot.offsetMax = Vector2.zero;
            var dim = zoomRoot.gameObject.AddComponent<Image>();
            dim.color = new Color(0.04f, 0.07f, 0.11f, 0.78f);
            dim.raycastTarget = false;
            var zoomCard = MakeCard(zoomRoot, "放大卡", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f), new Color(1f, 1f, 1f, 0.99f));
            zoomCard.anchorMin = Vector2.zero;
            zoomCard.anchorMax = Vector2.one;
            zoomCard.offsetMin = Vector2.zero;
            zoomCard.offsetMax = Vector2.zero;
            float uiScale = Mathf.Max(0.01f, Mathf.Sqrt((Screen.width / 1920f) * (Screen.height / 1080f)));
            float canvasW = Screen.width / uiScale, canvasH = Screen.height / uiScale;
            MakeLabel(zoomCard, "标题", "参考电路图 · 点击任意处关闭", 28, Hex("#1B2733"), TextAnchor.MiddleCenter, true, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(760f, 38f));
            var zframe = MakeImage(zoomCard, "图框", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(canvasW - 24f, canvasH - 76f), Hex("#FFFFFF"));
            var zraw = MakeRefImage(zframe.rectTransform, "照片", new Vector2(canvasW - 44f, canvasH - 96f));
            zraw.raycastTarget = false;
            zoomRoot.gameObject.SetActive(false);

            // ---------- 手机：全屏 + 四边抽屉 ----------
            if (IsMobileUi()) SetupMobileLayout(root);

            // ---------- 完成弹窗（最后创建，盖在所有抽屉之上） ----------
            BuildDoneOverlay(root);
        }

        void BuildDoneOverlay(Transform root)
        {
            var overlay = MakeNode(root, "完成弹窗", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = Vector2.zero;
            overlay.offsetMax = Vector2.zero;
            var dim = overlay.gameObject.AddComponent<Image>();
            dim.color = new Color(0.04f, 0.07f, 0.11f, 0.62f);
            dim.raycastTarget = true;

            var card = MakeCard(overlay, "完成卡", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(660f, 340f), new Color(1f, 1f, 1f, 0.99f));
            MakeImage(card, "色条", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(56f, 6f), Hex("#16A34A"));
            MakeLabel(card, "标题", "配电箱安装完成", 40, Hex("#1B2733"), TextAnchor.MiddleCenter, true,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(600f, 54f));
            MakeLabel(card, "说明", "器件安装、接线复紧与标识粘贴均已通过校验", 22, Hex("#667085"), TextAnchor.MiddleCenter, false,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(600f, 36f));

            var again = MakeMobileButton(card, "再练一次", "再练一次", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-140f, 52f), new Vector2(240f, 64f), Hex("#EEF2F7"), Hex("#334155"), () =>
                {
                    HideDoneOverlay();
                    OnResetClicked();
                });

            var exit = MakeMobileButton(card, "返回选关", "返回选关", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(130f, 52f), new Vector2(240f, 64f), Hex("#16A34A"), Color.white, LevelExit.ToLevelSelect);

            overlay.gameObject.SetActive(false);
            doneOverlay = overlay;
        }

        void ShowDoneOverlay()
        {
            if (doneOverlay == null) return;
            doneOverlay.gameObject.SetActive(true);
            doneOverlay.SetAsLastSibling();
        }

        void HideDoneOverlay()
        {
            if (doneOverlay != null) doneOverlay.gameObject.SetActive(false);
        }

        bool IsMobileUi()
        {
            if (MobileAdapt.IsMobile) return true;
            if (Touchscreen.current != null) return true;
            float aspect = Screen.width / Mathf.Max(1f, (float)Screen.height);
            return aspect >= 1.8f;
        }

        // =====================================================================
        //  手机布局：全屏 + 四边抽屉（左说明 / 右参考 / 上进度 / 下接线）
        // =====================================================================
        void SetupMobileLayout(Transform root)
        {
            mobileUi = true;

            var mr = MakeNode(root, "手机抽屉层", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
            mr.anchorMin = Vector2.zero;
            mr.anchorMax = Vector2.one;
            mr.offsetMin = Vector2.zero;
            mr.offsetMax = Vector2.zero;

            float scale = uiCanvas != null ? Mathf.Max(0.01f, uiCanvas.scaleFactor) : 1f;
            float insL = MobileAdapt.InsetLeft / scale;
            float insR = MobileAdapt.InsetRight / scale;
            float insT = (Screen.height - MobileAdapt.SafeArea.yMax) / scale;
            float insB = MobileAdapt.SafeArea.yMin / scale;

            // 左说明卡 → 左抽屉
            leftCardRect.SetParent(mr, false);
            leftClosedPos = new Vector2(-392f - 24f - insL, -32f - insT);
            leftOpenPos = new Vector2(24f + insL, -32f - insT);
            leftCardRect.anchoredPosition = leftClosedPos;
            leftCardRect.gameObject.SetActive(false);

            // 进度/重置挪到顶部抽屉，原控件隐藏
            if (progressText != null) progressText.gameObject.SetActive(false);
            if (resetBtnRect != null) resetBtnRect.gameObject.SetActive(false);

            // 右参考图卡 → 右抽屉
            refCardRect.SetParent(mr, false);
            rightClosedPos = new Vector2(452f + 24f + insR, -32f - insT);
            rightOpenPos = new Vector2(-24f - insR, -32f - insT);
            refCardRect.anchoredPosition = rightClosedPos;
            refCardRect.gameObject.SetActive(false);

            BuildMobileTaskCard(mr, insL, insT);
            BuildMobileTopDrawer(mr, insT);
            BuildMobileWiringBar(mr, insB);
            BuildMobileTabs(mr, insL, insR, insT, insB);

            if (toastRect != null) toastRect.anchoredPosition = new Vector2(0f, -210f - insT);

            leftOff = rightOff = topOff = bottomOff = 0f;
            leftTarget = rightTarget = topTarget = bottomTarget = 0f;
        }

        void BuildMobileTopDrawer(Transform parent, float insT)
        {
            var card = MakeCard(parent, "手机进度抽屉", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -16f - insT), new Vector2(600f, 330f), new Color(1f, 1f, 1f, 0.97f));
            topStatusRect = card;
            topClosedPos = new Vector2(0f, 330f + 24f + insT);
            topOpenPos = new Vector2(0f, -24f - insT);
            card.anchoredPosition = topClosedPos;
            card.gameObject.SetActive(false);

            if (deviceListText != null) deviceListText.gameObject.SetActive(false);
            MakeLabel(card, "标题", "进度", 22, Hex("#1B2733"), TextAnchor.MiddleLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -14f), new Vector2(100f, 32f));
            mobileProgressText = MakeLabel(card, "进度值", "已安装 0 / 6", 30, AccentBlue, TextAnchor.MiddleLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -50f), new Vector2(400f, 44f));
            progressText = mobileProgressText;
            deviceListText = MakeLabel(card, "器件进度", "", 22, Hex("#475467"), TextAnchor.UpperLeft, false,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -158f), new Vector2(552f, 150f));

            resetBtnRect = MakeMobileButton(card, "手机重置", "重置", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -104f), new Vector2(160f, 48f), Hex("#EEF2F7"), Hex("#334155"), OnResetClicked);
            MakeMobileButton(card, "手机全屏", "全屏", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(200f, -104f), new Vector2(160f, 48f), Hex("#E8F0FE"), Hex("#2563EB"), ToggleFullscreen);

            MakeLabel(card, "提示", "四条边往里滑，也可点边上把手", 16, Hex("#98A2B3"), TextAnchor.MiddleRight, false,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -14f), new Vector2(300f, 28f));
        }

        void BuildMobileWiringBar(Transform parent, float insB)
        {
            var card = MakeCard(parent, "手机接线条", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f + insB), new Vector2(MOBILE_BAR_W, MOBILE_BAR_H), new Color(1f, 1f, 1f, 0.98f));
            mobileWiringRect = card;
            bottomOpenPos = new Vector2(0f, 16f + insB);
            bottomClosedPos = new Vector2(0f, -MOBILE_BAR_H - 16f - insB);
            card.anchoredPosition = bottomClosedPos;
            card.gameObject.SetActive(false);
            wiringPanel = card.gameObject;

            MakeLabel(card, "标题", "接线", 34, Hex("#1B2733"), TextAnchor.MiddleLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -10f), new Vector2(160f, 48f));
            MakeLabel(card, "图例", "<color=#B45309>橙圈 × ＝ 已拧松可接线</color>　｜　蓝圈灰十字 ＝ 未拧松", 26, Hex("#667085"), TextAnchor.MiddleLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, -10f), new Vector2(900f, 48f));

            mobileWireBars = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                float x = 26f + i * 460f;
                var rt = MakeNode(card, "颜色" + i, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -62f), new Vector2(452f, 92f));
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = uiPillSprite;
                img.type = Image.Type.Sliced;
                img.color = Hex("#F2F5F9");
                img.raycastTarget = true;
                var btn = rt.gameObject.AddComponent<Button>();
                btn.targetGraphic = img;
                var cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(0.9f, 0.94f, 0.99f, 1f);
                cb.pressedColor = new Color(0.8f, 0.87f, 0.96f, 1f);
                cb.selectedColor = Color.white;
                cb.fadeDuration = 0.08f;
                btn.colors = cb;
                int idx = i;
                btn.onClick.AddListener(() => SelectWireColor(idx));
                wireColorBtnBgs.Add(img);

                MakeImage(rt, "色块", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(44f, 44f), WireColors[i]);
                MakeLabel(rt, "名称", WireColorNames[i], 34, Hex("#1F2A37"), TextAnchor.MiddleLeft, true,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(78f, 0f), new Vector2(356f, 48f));
                var bar = MakeImage(rt, "选中条", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(2f, 0f), new Vector2(6f, 62f), Hex("#2563EB"));
                bar.enabled = false;
                mobileWireBars[i] = bar;
            }
            wireSelBars = mobileWireBars;

            wireCountText = MakeLabel(card, "数量", "已接 0 根", 30, Hex("#667085"), TextAnchor.MiddleLeft, false,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -196f), new Vector2(176f, 44f));
            var stRt = MakeMobileButton(card, "剥线钳", "剥线钳 · 剥皮", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, -172f), new Vector2(256f, 86f), Hex("#F2F5F9"), Hex("#1F2A37"), ToggleStripperMode);
            var stImg = stRt.GetComponent<Image>();
            if (stImg != null) stripperBtnBgs.Add(stImg);
            Transform stLabelT = stRt.Find("文字");
            if (stLabelT != null)
            {
                var stText = stLabelT.GetComponent<Text>();
                if (stText != null) stripperBtnLabels.Add(stText);
            }
            var plRt = MakeMobileButton(card, "尖嘴钳", "尖嘴钳 · 弯线", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(286f, -172f), new Vector2(256f, 86f), Hex("#F2F5F9"), Hex("#1F2A37"), TogglePliersMode);
            var plImg = plRt.GetComponent<Image>();
            if (plImg != null) pliersBtnBgs.Add(plImg);
            Transform plLabelT = plRt.Find("文字");
            if (plLabelT != null)
            {
                var plText = plLabelT.GetComponent<Text>();
                if (plText != null) pliersBtnLabels.Add(plText);
            }
            var sdRt = MakeMobileButton(card, "螺丝刀", "螺丝刀 · 拧松", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(552f, -172f), new Vector2(256f, 86f), Hex("#F2F5F9"), Hex("#1F2A37"), ToggleScrewMode);
            var sdImg = sdRt.GetComponent<Image>();
            if (sdImg != null) screwBtnBgs.Add(sdImg);
            Transform sdLabelT = sdRt.Find("文字");
            if (sdLabelT != null)
            {
                var sdText = sdLabelT.GetComponent<Text>();
                if (sdText != null) screwBtnLabels.Add(sdText);
            }
            MakeMobileButton(card, "检查接线", "检查接线", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(824f, -172f), new Vector2(320f, 86f), Hex("#16A34A"), Color.white, CheckWiring);
            MakeMobileButton(card, "清除接线", "清除", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(1156f, -172f), new Vector2(232f, 80f), Hex("#EEF2F7"), Hex("#334155"), () =>
                {
                    ClearWires();
                    ShowToast("已清除全部接线", ToastInfo, 2.0f);
                });
        }

        void BuildMobileTabs(Transform parent, float insL, float insR, float insT, float insB)
        {
            MakeMobileTab(parent, "左把手", "说明", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(4f + insL, 0f), new Vector2(64f, 92f), 1);
            MakeMobileTab(parent, "右把手", "参考", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-4f - insR, 0f), new Vector2(64f, 92f), 2);
            MakeMobileTab(parent, "上把手", "进度", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -2f - insT), new Vector2(120f, 38f), 4);
            bottomTab = MakeMobileTab(parent, "下把手", "接线", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 2f + insB), new Vector2(120f, 44f), 3);
            bottomTab.SetActive(false);
        }

        GameObject MakeMobileTab(Transform parent, string name, string text, Vector2 anchor, Vector2 pivot,
            Vector2 pos, Vector2 size, int which)
        {
            var rt = MakeNode(parent, name, anchor, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = uiPillSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.94f, 0.97f, 1f, 0.95f);
            img.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.9f, 0.95f, 1f, 1f);
            cb.pressedColor = new Color(0.8f, 0.88f, 0.97f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            btn.onClick.AddListener(() => OpenDrawer(which));
            MakeLabel(rt, "文字", text, 18, Hex("#2563EB"), TextAnchor.MiddleCenter, true,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            return rt.gameObject;
        }

        RectTransform MakeMobileButton(Transform parent, string name, string text, Vector2 anchor, Vector2 pivot,
            Vector2 pos, Vector2 size, Color bg, Color fg, UnityAction onClick)
        {
            var rt = MakeNode(parent, name, anchor, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = uiPillSprite;
            img.type = Image.Type.Sliced;
            img.color = bg;
            img.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.92f, 0.95f, 1f, 1f);
            cb.pressedColor = new Color(0.82f, 0.88f, 0.97f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            btn.onClick.AddListener(onClick);
            MakeLabel(rt, "文字", text, 30, fg, TextAnchor.MiddleCenter, true,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            return rt;
        }

        void ToggleFullscreen()
        {
            Screen.fullScreen = !Screen.fullScreen;
            ShowToast(Screen.fullScreen ? "已进入全屏" : "已退出全屏", ToastInfo, 2.0f);
        }

        /// <summary>在给定框内按图片原始比例放一张参考图（不拉伸变形）。</summary>
        RawImage MakeRefImage(RectTransform frame, string name, Vector2 maxSize)
        {
            var rt = MakeNode(frame, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, maxSize);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = refTexture;
            raw.raycastTarget = false;
            if (refTexture != null && refTexture.width > 0 && refTexture.height > 0)
            {
                float scale = Mathf.Min(maxSize.x / refTexture.width, maxSize.y / refTexture.height);
                rt.sizeDelta = new Vector2(refTexture.width * scale, refTexture.height * scale);
            }
            return raw;
        }

        void OpenZoom()
        {
            zoomOpen = true;
            zoomRoot.gameObject.SetActive(true);
            zoomRoot.SetAsLastSibling();
        }

        void CloseZoom()
        {
            zoomOpen = false;
            zoomRoot.gameObject.SetActive(false);
        }

        static Font LoadUiFont()
        {
            Font f = Resources.Load<Font>("ClimbPoleFont");
            if (f == null) f = Resources.Load<Font>("ClimbPole/Font");
            if (f == null) f = Resources.Load<Font>("Scene4ChineseFont");
            if (f == null)
            {
                string[] names = { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Source Han Sans SC", "Arial Unicode MS", "Arial" };
                f = Font.CreateDynamicFontFromOSFont(names, 40);
            }
            if (f == null) f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return f;
        }

        static RectTransform MakeNode(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        RectTransform MakeCard(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color fill)
        {
            var rt = MakeNode(parent, name, anchor, pivot, pos, size);
            var shRt = MakeNode(rt, "阴影", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), size + new Vector2(6f, 6f));
            var shImg = shRt.gameObject.AddComponent<Image>();
            shImg.sprite = uiCardSprite;
            shImg.type = Image.Type.Sliced;
            shImg.color = new Color(0.06f, 0.12f, 0.2f, 0.16f);
            shImg.raycastTarget = false;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = uiCardSprite;
            img.type = Image.Type.Sliced;
            img.color = fill;
            img.raycastTarget = false;
            return rt;
        }

        Image MakeImage(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var rt = MakeNode(parent, name, anchor, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        Text MakeLabel(Transform parent, string name, string text, int size, Color color, TextAnchor align, bool bold, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box)
        {
            var rt = MakeNode(parent, name, anchor, pivot, pos, box);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = uiFont;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.lineSpacing = 1.3f;
            return t;
        }
    }
}
