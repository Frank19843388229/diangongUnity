using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ClimbPole2
{
    /// <summary>
    /// 视频互动版 HUD：左侧竖屏视频，右侧 galgame 式对话框 + 选项 + 步骤卡，另有顶栏、提示与结算页。
    /// 版面按画布实际尺寸自适应（只在尺寸变化时重排，安全区让位由 MobileAdapt 每帧补）。
    /// </summary>
    public class VgHud : MonoBehaviour
    {
        public Action onBack;
        public Action onReplaySegment;

        const float VideoAspect = 324f / 590f;
        const float Margin = 48f;

        Canvas canvas;
        RectTransform root, videoFrame, videoImg, rightCol, optionsRoot, resultRoot, toastLayer;
        RectTransform answerCover;
        AspectRatioFitter videoFit;
        RawImage videoImage;
        Text headTitle, headSub;
        Text scoreText, timeText, stepText, phaseText, titleText, hintText;
        Text speakerText, lineText, explainText, continueLabel;
        Text coverStepText;
        RectTransform continueRoot;
        RectTransform dotsRoot;
        readonly List<Image> dots = new List<Image>();
        readonly List<Image> optionCards = new List<Image>();
        readonly List<Button> optionButtons = new List<Button>();

        Coroutine typeCo;
        Coroutine toastCo;
        string fullLine = "";
        Action onContinue;

        Vector2 lastSize = Vector2.zero;
        int dotsTotal = 13;
        int dotsCurrent;

        public static VgHud Create(Transform parent)
        {
            var go = new GameObject("VgHUD");
            go.transform.SetParent(parent, false);
            var hud = go.AddComponent<VgHud>();
            hud.Build();
            return hud;
        }

        void Update()
        {
            if (root == null) return;
            var sz = root.rect.size;
            if (Mathf.Abs(sz.x - lastSize.x) < 0.5f && Mathf.Abs(sz.y - lastSize.y) < 0.5f) return;
            lastSize = sz;
            Layout(sz.x, sz.y);
        }

        // ------------------------------------------------------------------ build
        void Build()
        {
            canvas = UiKit.CreateCanvas("ClimbPole2_VideoCanvas", 50);
            canvas.transform.SetParent(transform, false);
            root = (RectTransform)canvas.transform;

            BuildBackdrop();
            BuildVideo();
            BuildTopBar();
            BuildStepCard();
            BuildDialogue();
            BuildOptions();
            BuildToast();
            BuildResult();
        }

        void BuildBackdrop()
        {
            var bg = UiKit.Panel(root, "背景", new Color(0.035f, 0.06f, 0.08f, 1f), 0);
            Stretch(bg.rectTransform, 0f, 0f, 0f, 0f);
        }

        void BuildVideo()
        {
            videoFrame = UiKit.RT(root, "视频框");
            var frame = UiKit.Panel(videoFrame, "边框", new Color(0.06f, 0.11f, 0.14f, 1f), 20, GameDefs.Hex("#1D3A4A"), 2f);
            Stretch(frame.rectTransform, 0f, 0f, 0f, 0f);

            videoImg = UiKit.RT(videoFrame, "视频");
            Stretch(videoImg, 0f, 0f, 0f, 0f);
            videoImage = videoImg.gameObject.AddComponent<RawImage>();
            videoImage.color = Color.white; // 必须是白色：RawImage 会用颜色去乘贴图
            videoImage.raycastTarget = false;
            // 两段视频宽高比不同（0.594 / 0.549），按实际比例内嵌，避免被拉伸变形
            videoFit = videoImg.gameObject.AddComponent<AspectRatioFitter>();
            videoFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            videoFit.aspectRatio = 0.549f;

            var badge = UiKit.Panel(videoFrame, "角标", new Color(0.03f, 0.07f, 0.09f, 0.82f), 12);
            Pin(badge, 0f, 1f, new Vector2(16f, -16f), new Vector2(132f, 38f));
            var t = UiKit.Label(badge.transform, "● 播放中", 18, GameDefs.Accent, TextAnchor.MiddleCenter, true);
            Stretch(t.rectTransform, 6f, 4f, 6f, 4f);
            playingText = t;

            // 提问时盖住视频：视频里的字幕会直接写出正确做法，不能让学生边看边选。
            // 遮罩做成一张「暂停答题」卡片，避免整块黑屏看起来像视频坏了。
            answerCover = UiKit.RT(videoFrame, "作答遮罩");
            Stretch(answerCover, 0f, 0f, 0f, 0f);

            var coverBg = answerCover.gameObject.AddComponent<Image>();
            coverBg.sprite = ClimbPole.SpriteFactory.VerticalGradient(8, 256,
                GameDefs.Hex("#123044"), GameDefs.Hex("#07131D"));
            coverBg.type = Image.Type.Simple;
            coverBg.preserveAspect = false;
            coverBg.color = Color.white;
            coverBg.raycastTarget = true;

            // 柔和圆环增加层次，避免纯色底太单调
            var halo = UiKit.Img(answerCover, "装饰环",
                ClimbPole.SpriteFactory.Ring(340, 2, new Color(0.17f, 0.70f, 0.75f, 0.16f)));
            Pin(halo.rectTransform, 0.5f, 0.5f, new Vector2(0f, 42f), new Vector2(380f, 380f));

            // 手机端观看距离远，卡片和字号都比桌面版放大
            var card = UiKit.Panel(answerCover, "答题卡", GameDefs.Hex("#0B1E2BF2"), 24,
                GameDefs.Hex("#2B4C60"), 2f);
            Pin(card.rectTransform, 0.5f, 0.5f, new Vector2(0f, 8f), new Vector2(460f, 490f));

            var chip = UiKit.Panel(card.transform, "暂停标签", GameDefs.Hex("#173747"), 14,
                GameDefs.Hex("#2E5A70"), 1.5f);
            Pin(chip.rectTransform, 0.5f, 1f, new Vector2(0f, -28f), new Vector2(250f, 48f));
            var chipText = UiKit.Label(chip.transform, "❚❚  视频已暂停", 22, GameDefs.Warn,
                TextAnchor.MiddleCenter, true);
            Stretch(chipText.rectTransform, 8f, 2f, 8f, 2f);

            var icon = UiKit.Img(card.transform, "问号底",
                UiKit.Circle(136, GameDefs.Hex("#1D4A5C"), GameDefs.Hex("#0E2632")));
            Pin(icon.rectTransform, 0.5f, 1f, new Vector2(0f, -96f), new Vector2(128f, 128f));
            var q = UiKit.Label(icon.transform, "?", 64, GameDefs.Accent, TextAnchor.MiddleCenter, true);
            Stretch(q.rectTransform, 0f, 6f, 0f, 0f);

            var title = UiKit.Label(card.transform, "请选择正确答案", 40, GameDefs.Text,
                TextAnchor.MiddleCenter, true);
            Pin(title.rectTransform, 0.5f, 1f, new Vector2(0f, -252f), new Vector2(430f, 54f));

            var sub = UiKit.Label(card.transform, "答对后继续看示范", 27, GameDefs.Muted,
                TextAnchor.MiddleCenter);
            Pin(sub.rectTransform, 0.5f, 1f, new Vector2(0f, -308f), new Vector2(430f, 38f));

            var rule = UiKit.Panel(card.transform, "分隔线", GameDefs.Hex("#24465A"), 0);
            Pin(rule.rectTransform, 0.5f, 1f, new Vector2(0f, -360f), new Vector2(360f, 2f));

            coverStepText = UiKit.Label(card.transform, "第 1 / 21 题", 27, GameDefs.Accent2,
                TextAnchor.MiddleCenter, true);
            Pin(coverStepText.rectTransform, 0.5f, 1f, new Vector2(0f, -380f), new Vector2(430f, 36f));

            var hint = UiKit.Label(card.transform, "作答后可点「重看本段」复习", 22, GameDefs.Dim,
                TextAnchor.MiddleCenter);
            Pin(hint.rectTransform, 0.5f, 1f, new Vector2(0f, -426f), new Vector2(430f, 32f));

            var arrow = UiKit.Label(answerCover, "在右侧选择答案  →", 26, GameDefs.Accent,
                TextAnchor.MiddleCenter, true);
            Pin(arrow.rectTransform, 0.5f, 0f, new Vector2(0f, 40f), new Vector2(480f, 38f));

            answerCover.gameObject.SetActive(false);
        }

        Text playingText;

        void BuildTopBar()
        {
            rightCol = UiKit.RT(root, "右栏");

            var bar = UiKit.Panel(rightCol, "顶栏", GameDefs.Hex("#0B1B26F2"), 18, GameDefs.Hex("#1D3A4A"), 2f);
            Top(bar.rectTransform, 0f, 92f);

            var title = UiKit.Label(bar.transform, "10kV 配电线路 · 登杆作业", 30, GameDefs.Text, TextAnchor.MiddleLeft, true);
            Top(title.rectTransform, 8f, 40f, 26f, 620f);
            headTitle = title;
            var sub = UiKit.Label(bar.transform, "实操视频 · 互动闯关", 18, GameDefs.Muted, TextAnchor.MiddleLeft);
            Top(sub.rectTransform, 50f, 26f, 26f, 620f);
            headSub = sub;

            var replay = UiKit.Button(bar.transform, "重看本段", 21, GameDefs.Hex("#122A38"), () =>
            {
                if (onReplaySegment != null) onReplaySegment();
            }, true, 14);
            Pin(replay, 1f, 0.5f, new Vector2(-196f, 0f), new Vector2(160f, 54f));

            var back = UiKit.Button(bar.transform, "‹ 返回", 21, GameDefs.Hex("#122A38"), () =>
            {
                if (onBack != null) onBack();
            }, true, 14);
            Pin(back, 1f, 0.5f, new Vector2(-22f, 0f), new Vector2(150f, 54f));

            scoreText = UiKit.Label(bar.transform, "得分 100", 28, GameDefs.Good, TextAnchor.MiddleRight, true);
            Pin(scoreText, 1f, 0.5f, new Vector2(-380f, 14f), new Vector2(240f, 34f));
            timeText = UiKit.Label(bar.transform, "用时 00:00", 19, GameDefs.Muted, TextAnchor.MiddleRight);
            Pin(timeText, 1f, 0.5f, new Vector2(-380f, -20f), new Vector2(240f, 26f));

            stepText = UiKit.Label(bar.transform, "步骤 1 / 13", 23, GameDefs.Accent, TextAnchor.MiddleRight, true);
            Pin(stepText, 1f, 0.5f, new Vector2(-640f, 0f), new Vector2(220f, 36f));
        }

        void BuildStepCard()
        {
            var card = UiKit.Panel(rightCol, "步骤卡", GameDefs.Hex("#0B1B26F0"), 20, GameDefs.Hex("#1D3A4A"), 2f);
            Top(card.rectTransform, 108f, 190f);

            phaseText = UiKit.Label(card.transform, "阶段一 · 作业准备", 20, GameDefs.Accent2, TextAnchor.MiddleLeft, true);
            Top(phaseText.rectTransform, 16f, 28f, 26f, 26f);
            titleText = UiKit.Label(card.transform, "穿戴劳保用品", 34, GameDefs.Text, TextAnchor.MiddleLeft, true);
            Top(titleText.rectTransform, 48f, 50f, 26f, 26f);
            hintText = UiKit.Label(card.transform, "", 22, GameDefs.Muted, TextAnchor.UpperLeft);
            hintText.lineSpacing = 1.3f;
            Top(hintText.rectTransform, 104f, 56f, 26f, 26f);

            dotsRoot = UiKit.RT(card.transform, "进度点");
            Bottom(dotsRoot, 20f, 22f, 26f, 26f);
        }

        void BuildDialogue()
        {
            var box = UiKit.Panel(rightCol, "对话框", GameDefs.Hex("#081520F4"), 22, GameDefs.Hex("#2B4C60"), 2f);
            Bottom(box.rectTransform, 312f, 316f);

            // 点对话框任意处可跳过逐字显示
            box.raycastTarget = true;
            var boxBtn = box.gameObject.AddComponent<Button>();
            boxBtn.targetGraphic = box;
            var bc = boxBtn.colors;
            bc.normalColor = Color.white;
            bc.highlightedColor = Color.white;
            bc.pressedColor = Color.white;
            bc.fadeDuration = 0f;
            boxBtn.colors = bc;
            boxBtn.onClick.AddListener(SkipTyping);

            var tag = UiKit.Panel(box.transform, "名牌", GameDefs.Accent, 14);
            Pin(tag, 0f, 1f, new Vector2(28f, -22f), new Vector2(168f, 46f));
            speakerText = UiKit.Label(tag.transform, "考评员", 24, Color.white, TextAnchor.MiddleCenter, true);
            Stretch(speakerText.rectTransform, 8f, 4f, 8f, 4f);

            lineText = UiKit.Label(box.transform, "", 30, GameDefs.Text, TextAnchor.UpperLeft);
            lineText.lineSpacing = 1.4f;
            Top(lineText.rectTransform, 74f, 96f, 34f, 34f);

            var rule = UiKit.Panel(box.transform, "线", GameDefs.Hex("#1E3B4C"), 0);
            Top(rule.rectTransform, 176f, 2f, 34f, 34f);

            explainText = UiKit.Label(box.transform, "", 26, GameDefs.Muted, TextAnchor.UpperLeft);
            explainText.lineSpacing = 1.35f;
            Top(explainText.rectTransform, 190f, 108f, 34f, 300f);

            continueRoot = UiKit.RT(box.transform, "继续");
            Pin(continueRoot, 1f, 0f, new Vector2(-30f, 24f), new Vector2(214f, 60f));
            var cbtn = UiKit.Panel(continueRoot, "底", GameDefs.Accent, 16);
            Stretch(cbtn.rectTransform, 0f, 0f, 0f, 0f);
            cbtn.raycastTarget = true;
            var btn = cbtn.gameObject.AddComponent<Button>();
            btn.targetGraphic = cbtn;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            cb.fadeDuration = 0.06f;
            btn.colors = cb;
            btn.onClick.AddListener(() =>
            {
                if (onContinue == null) return;
                var a = onContinue;
                onContinue = null;
                a();
            });
            continueLabel = UiKit.Label(continueRoot, "继续 ▶", 24, Color.white, TextAnchor.MiddleCenter, true);
            Stretch(continueLabel.rectTransform, 10f, 6f, 10f, 6f);
            continueRoot.gameObject.SetActive(false);
        }

        void BuildOptions()
        {
            optionsRoot = UiKit.RT(rightCol, "选项区");
            Bottom(optionsRoot, 0f, 296f);
        }

        void BuildToast()
        {
            toastLayer = UiKit.RT(root, "提示层");
            Pin(toastLayer, 0.5f, 1f, new Vector2(0f, -40f), new Vector2(900f, 70f));
        }

        void BuildResult()
        {
            resultRoot = UiKit.RT(root, "结算");
            Stretch(resultRoot, 0f, 0f, 0f, 0f);
            var dim = UiKit.Panel(resultRoot, "遮罩", new Color(0.02f, 0.05f, 0.07f, 0.86f), 0);
            Stretch(dim.rectTransform, 0f, 0f, 0f, 0f);
            dim.raycastTarget = true;
            resultRoot.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ layout
        void Layout(float W, float H)
        {
            if (W < 10f || H < 10f) return;

            float videoH = H - Margin * 2f;
            float videoW = videoH * VideoAspect;
            float maxW = W * 0.32f;
            if (videoW > maxW)
            {
                videoW = maxW;
                videoH = videoW / VideoAspect;
            }

            videoFrame.anchorMin = videoFrame.anchorMax = new Vector2(0f, 0.5f);
            videoFrame.pivot = new Vector2(0f, 0.5f);
            videoFrame.anchoredPosition = new Vector2(Margin, 0f);
            videoFrame.sizeDelta = new Vector2(videoW + 16f, videoH + 16f);

            float colX = Margin + videoW + 16f + 32f;
            float colW = W - colX - Margin;
            float colH = H - Margin * 2f;
            rightCol.anchorMin = rightCol.anchorMax = new Vector2(0f, 0.5f);
            rightCol.pivot = new Vector2(0f, 0.5f);
            rightCol.anchoredPosition = new Vector2(colX, 0f);
            rightCol.sizeDelta = new Vector2(colW, colH);

            RebuildDots();
        }

        // ------------------------------------------------------------------ api
        public void SetVideo(Texture tex)
        {
            videoImage.texture = tex;
        }

        /// <summary>按视频真实宽高比内嵌，避免不同来源的竖屏视频被拉伸。</summary>
        public void SetVideoAspect(float aspect)
        {
            if (videoFit != null && aspect > 0.05f) videoFit.aspectRatio = aspect;
        }

        /// <summary>顶栏大标题随当前视频（科目一 / 登杆作业）切换。</summary>
        public void SetHeader(string title, string sub)
        {
            if (headTitle != null) headTitle.text = title;
            if (headSub != null) headSub.text = sub;
        }

        public void SetPlaying(bool playing)
        {
            if (playingText == null) return;
            playingText.text = playing ? "● 播放中" : "❚❚ 已暂停";
            playingText.color = playing ? GameDefs.Accent : GameDefs.Warn;
        }

        /// <summary>提问期间盖住视频，避免视频字幕直接露出答案。</summary>
        public void ShowAnswerCover()
        {
            if (answerCover != null) answerCover.gameObject.SetActive(true);
        }

        public void HideAnswerCover()
        {
            if (answerCover != null) answerCover.gameObject.SetActive(false);
        }

        public void SetNode(int index, int total, VgNode node)
        {
            stepText.text = string.Format("步骤 {0} / {1}", index + 1, total);
            phaseText.text = node.Phase;
            titleText.text = node.Title;
            hintText.text = node.Hint;
            if (coverStepText != null)
                coverStepText.text = string.Format("第 {0} / {1} 题", index + 1, total);
            dotsTotal = total;
            dotsCurrent = index;
            RebuildDots();
        }

        void RebuildDots()
        {
            if (dotsRoot == null) return;
            for (int i = dotsRoot.childCount - 1; i >= 0; i--) Destroy(dotsRoot.GetChild(i).gameObject);
            dots.Clear();
            float w = dotsRoot.rect.width;
            if (w <= 1f) w = 1100f;
            float step = dotsTotal > 1 ? (w - 20f) / (dotsTotal - 1) : 0f;
            for (int i = 0; i < dotsTotal; i++)
            {
                var go = new GameObject("点");
                var rt = go.AddComponent<RectTransform>();
                rt.SetParent(dotsRoot, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(10f + i * step, 0f);
                rt.sizeDelta = i == dotsCurrent ? new Vector2(20f, 20f) : new Vector2(13f, 13f);
                var img = go.AddComponent<Image>();
                img.color = i < dotsCurrent ? GameDefs.Good : i == dotsCurrent ? GameDefs.Accent : GameDefs.Hex("#25404F");
                img.raycastTarget = false;
                dots.Add(img);
            }
        }

        public void SetScore(int score)
        {
            scoreText.text = "得分 " + Mathf.Max(0, score);
            scoreText.color = score >= 90 ? GameDefs.Good : score >= 70 ? GameDefs.Warn : GameDefs.Bad;
        }

        public void SetTime(float seconds)
        {
            int m = Mathf.FloorToInt(seconds / 60f);
            int s = Mathf.FloorToInt(seconds % 60f);
            timeText.text = string.Format("用时 {0:00}:{1:00}", m, s);
        }

        /// <summary>对话框逐字显示台词（点对话框可跳过）。</summary>
        public void Say(string speaker, string line)
        {
            speakerText.text = speaker;
            fullLine = line;
            if (typeCo != null) StopCoroutine(typeCo);
            typeCo = StartCoroutine(TypeRoutine(line));
        }

        IEnumerator TypeRoutine(string line)
        {
            lineText.text = "";
            int n = 0;
            float acc = 0f;
            while (n < line.Length)
            {
                acc += Time.deltaTime * 46f;
                int target = Mathf.Min(line.Length, Mathf.FloorToInt(acc));
                if (target != n)
                {
                    n = target;
                    lineText.text = line.Substring(0, n);
                }
                yield return null;
            }
            lineText.text = line;
            typeCo = null;
        }

        public void SkipTyping()
        {
            if (typeCo == null) return;
            StopCoroutine(typeCo);
            typeCo = null;
            lineText.text = fullLine;
        }

        public bool IsTyping { get { return typeCo != null; } }

        public void SetExplain(string text, Color color)
        {
            explainText.text = text;
            explainText.color = color;
        }

        /// <summary>显示对话框右下角的「继续」按钮，点击后回调。</summary>
        public void ShowContinue(string label, Action onClick)
        {
            onContinue = onClick;
            continueRoot.gameObject.SetActive(true);
            continueLabel.text = label;
        }

        public void HideContinue()
        {
            onContinue = null;
            continueRoot.gameObject.SetActive(false);
        }

        /// <summary>在选项区竖排显示 galgame 式选项。</summary>
        public void ShowOptions(string[] labels, Action<int> pick)
        {
            ClearOptions();
            int n = labels.Length;
            const float h = 92f, gap = 10f;
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                var card = UiKit.Panel(optionsRoot, "选项" + i, GameDefs.Hex("#122A38"), 16, GameDefs.Hex("#2B4C60"), 2f);
                Top(card.rectTransform, i * (h + gap), h);
                card.raycastTarget = true;

                var btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = card;
                var cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
                cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
                cb.disabledColor = new Color(0.7f, 0.7f, 0.7f, 0.6f);
                cb.fadeDuration = 0.06f;
                btn.colors = cb;
                btn.onClick.AddListener(() => { if (pick != null) pick(idx); });

                var badge = UiKit.Panel(card.transform, "序号", GameDefs.Hex("#1D3A4A"), 12);
                Pin(badge, 0f, 0.5f, new Vector2(18f, 0f), new Vector2(52f, 52f));
                var bt = UiKit.Label(badge.transform, ((char)('A' + i)).ToString(), 26, GameDefs.Accent, TextAnchor.MiddleCenter, true);
                Stretch(bt.rectTransform, 4f, 4f, 4f, 4f);

                var t = UiKit.Label(card.transform, labels[i], 30, GameDefs.Text, TextAnchor.MiddleLeft);
                Stretch(t.rectTransform, 88f, 10f, 24f, 10f);

                optionCards.Add(card);
                optionButtons.Add(btn);
            }
        }

        /// <summary>标记某个选项：正确变绿并禁用全部，错误变红并只禁用自己。</summary>
        public void MarkOption(int index, bool correct)
        {
            if (index < 0 || index >= optionCards.Count) return;
            var card = optionCards[index];
            if (correct)
            {
                card.sprite = UiKit.RoundedSlice(16, new Color(0.10f, 0.32f, 0.22f, 0.96f), GameDefs.Good, 2f);
                for (int i = 0; i < optionButtons.Count; i++) optionButtons[i].interactable = false;
            }
            else
            {
                card.sprite = UiKit.RoundedSlice(16, new Color(0.32f, 0.12f, 0.11f, 0.96f), GameDefs.Bad, 2f);
                optionButtons[index].interactable = false;
            }
        }

        public void ClearOptions()
        {
            for (int i = optionsRoot.childCount - 1; i >= 0; i--) Destroy(optionsRoot.GetChild(i).gameObject);
            optionCards.Clear();
            optionButtons.Clear();
        }

        public void Toast(string text, Color color)
        {
            if (toastCo != null) StopCoroutine(toastCo);
            toastCo = StartCoroutine(ToastRoutine(text, color));
        }

        IEnumerator ToastRoutine(string text, Color color)
        {
            for (int i = toastLayer.childCount - 1; i >= 0; i--) Destroy(toastLayer.GetChild(i).gameObject);
            var panel = UiKit.Panel(toastLayer, "提示", new Color(0.03f, 0.09f, 0.12f, 0.95f), 16, color, 2f);
            Stretch(panel.rectTransform, 40f, 0f, 40f, 0f);
            var t = UiKit.Label(panel.transform, text, 24, color, TextAnchor.MiddleCenter, true);
            Stretch(t.rectTransform, 20f, 6f, 20f, 6f);
            var cg = panel.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 1f;
            var rt = (RectTransform)panel.transform;
            float t0 = 0f, dur = 2.0f;
            var baseP = rt.anchoredPosition;
            while (t0 < dur)
            {
                t0 += Time.deltaTime;
                float k = t0 / dur;
                cg.alpha = k < 0.15f ? k / 0.15f : Mathf.Clamp01(1f - (k - 0.7f) / 0.3f);
                rt.anchoredPosition = baseP + new Vector2(0f, Mathf.Lerp(-8f, 12f, k));
                yield return null;
            }
            if (panel != null) Destroy(panel.gameObject);
        }

        public void ShowResult(int score, int stars, List<string> notes, Action replay, Action back)
        {
            resultRoot.gameObject.SetActive(true);
            for (int i = resultRoot.childCount - 1; i >= 0; i--)
            {
                var c = resultRoot.GetChild(i);
                if (c.name == "遮罩") continue;
                Destroy(c.gameObject);
            }
            var panel = UiKit.Panel(resultRoot, "结算面板", GameDefs.Hex("#0B1B26F7"), 26, GameDefs.Hex("#244B60"), 2f);
            Pin(panel, 0.5f, 0.5f, Vector2.zero, new Vector2(780f, 640f));

            var head = UiKit.Label(panel.transform, "实训结束", 22, GameDefs.Muted, TextAnchor.MiddleCenter);
            Pin(head, 0.5f, 1f, new Vector2(0f, -34f), new Vector2(600f, 30f));

            var sc = UiKit.Label(panel.transform, score.ToString(), 96,
                score >= 90 ? GameDefs.Good : score >= 70 ? GameDefs.Warn : GameDefs.Bad, TextAnchor.MiddleCenter, true);
            Pin(sc, 0.5f, 1f, new Vector2(-40f, -70f), new Vector2(300f, 110f));
            var unit = UiKit.Label(panel.transform, "分", 26, GameDefs.Muted, TextAnchor.MiddleLeft);
            Pin(unit, 0.5f, 1f, new Vector2(96f, -140f), new Vector2(80f, 40f));

            for (int i = 0; i < 3; i++)
            {
                var s = UiKit.Label(panel.transform, "★", 52, i < stars ? GameDefs.Warn : GameDefs.Hex("#2B4354"), TextAnchor.MiddleCenter, true);
                Pin(s, 0.5f, 1f, new Vector2(-84f + i * 84f, -206f), new Vector2(80f, 64f));
            }

            var rule = UiKit.Panel(panel.transform, "线", GameDefs.Hex("#1E3B4C"), 0);
            Pin(rule, 0.5f, 1f, new Vector2(0f, -272f), new Vector2(660f, 2f));

            string body = notes != null && notes.Count > 0 ? string.Join("\n", notes.ToArray()) : "按规程完成全部操作。";
            var note = UiKit.Label(panel.transform, body, 21, GameDefs.Muted, TextAnchor.UpperLeft);
            note.lineSpacing = 1.5f;
            Pin(note, 0.5f, 1f, new Vector2(0f, -292f), new Vector2(660f, 180f));

            var replayBtn = UiKit.Button(panel.transform, "再练一次", 26, GameDefs.Accent, replay, false, 16);
            Pin(replayBtn, 0.5f, 0f, new Vector2(-140f, 34f), new Vector2(250f, 68f));
            var backBtn = UiKit.Button(panel.transform, "返回关卡", 26, GameDefs.Hex("#122A38"), back, true, 16);
            Pin(backBtn, 0.5f, 0f, new Vector2(140f, 34f), new Vector2(250f, 68f));
        }

        // ------------------------------------------------------------------ 布局工具
        static RectTransform Stretch(RectTransform rt, float l, float b, float r, float t)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        static RectTransform Top(RectTransform rt, float top, float height, float l = 0f, float r = 0f)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(l, -top - height);
            rt.offsetMax = new Vector2(-r, -top);
            return rt;
        }

        static RectTransform Bottom(RectTransform rt, float bottom, float height, float l = 0f, float r = 0f)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(l, bottom);
            rt.offsetMax = new Vector2(-r, bottom + height);
            return rt;
        }

        static RectTransform Pin(Component c, float ax, float ay, Vector2 pos, Vector2 size)
        {
            return Pin((RectTransform)c.transform, ax, ay, pos, size);
        }

        static RectTransform Pin(RectTransform rt, float ax, float ay, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(ax, ay);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }
    }
}
