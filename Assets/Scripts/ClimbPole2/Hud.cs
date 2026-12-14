using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ClimbPole2
{
    /// <summary>运行时生成的 HUD：顶部状态条、左侧步骤卡、右侧工器具、底部操作区、结算页。</summary>
    public class Hud : MonoBehaviour
    {
        public Action onBack;
        public Action<Gear> onGearClick;

        Canvas canvas;
        RectTransform root, gearList, actionRoot, actionDyn, dotsRoot, resultRoot, toastLayer;
        Text scoreText, timeText, stepText, phaseText, titleText, hintText, promptText, heightText;
        Image heightFill;
        RectTransform balanceRoot;
        RectTransform balanceNeedle;
        GameObject heightBox;

        readonly List<Image> dots = new List<Image>();
        readonly Dictionary<Gear, GearRow> rows = new Dictionary<Gear, GearRow>();
        Coroutine toastCo;

        class GearRow
        {
            public Image bg;
            public Text state;
            public Button button;
            public Image icon;
            public CanvasGroup group;
        }

        public static Hud Create(Transform parent)
        {
            var go = new GameObject("HUD");
            go.transform.SetParent(parent, false);
            var hud = go.AddComponent<Hud>();
            hud.Build();
            return hud;
        }

        // ------------------------------------------------------------------ build
        void Build()
        {
            canvas = UiKit.CreateCanvas("ClimbPole2_Canvas", 50);
            canvas.transform.SetParent(transform, false);
            root = (RectTransform)canvas.transform;

            BuildVignette();
            BuildTopBar();
            BuildStepCard();
            BuildGearPanel();
            BuildActionArea();
            BuildHeightMeter();
            BuildToast();
            BuildResult();
        }

        void BuildTopBar()
        {
            var bar = UiKit.Panel(root, "顶栏", GameDefs.Hex("#081520F2"), 0);
            Place(bar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1920f, 96f));
            var line = UiKit.Panel(root, "顶栏线", GameDefs.Accent, 0);
            Place(line.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(1920f, 3f));
            line.color = new Color(1f, 1f, 1f, 0.55f);

            var title = UiKit.Label(bar.transform, "10kV 配电线路 · 登杆作业", 30, GameDefs.Text, TextAnchor.MiddleLeft, true);
            Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 6f), new Vector2(760f, 40f));
            var sub = UiKit.Label(bar.transform, "2.5D 实景实训", 18, GameDefs.Muted, TextAnchor.MiddleLeft);
            Place(sub.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, -24f), new Vector2(760f, 26f));

            var back = UiKit.Button(bar.transform, "‹  返回", 22, GameDefs.Hex("#13293500"), () =>
            {
                if (onBack != null) onBack();
            }, true, 14);
            Place((RectTransform)back.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-40f, 0f), new Vector2(148f, 56f));

            scoreText = UiKit.Label(bar.transform, "得分 100", 28, GameDefs.Text, TextAnchor.MiddleRight, true);
            Place(scoreText.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-228f, 12f), new Vector2(260f, 36f));
            timeText = UiKit.Label(bar.transform, "用时 00:00", 20, GameDefs.Muted, TextAnchor.MiddleRight);
            Place(timeText.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-228f, -20f), new Vector2(260f, 28f));

            stepText = UiKit.Label(bar.transform, "步骤 1 / 7", 24, GameDefs.Accent, TextAnchor.MiddleRight, true);
            Place(stepText.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-520f, 0f), new Vector2(260f, 40f));
        }

        void BuildVignette()
        {
            var v = UiKit.Img(root, "暗角", Art2.Vignette(256), false);
            var rt = v.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            v.color = new Color(1f, 1f, 1f, 0.85f);
            v.raycastTarget = false;
        }

        void BuildStepCard()        {
            var card = UiKit.Panel(root, "步骤卡", GameDefs.Hex("#0B1B26F0"), 22, GameDefs.Hex("#1D3A4A"), 2f);
            Place(card.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -132f), new Vector2(430f, 372f));

            phaseText = UiKit.Label(card.transform, "阶段一 · 防护检查", 20, GameDefs.Accent2, TextAnchor.MiddleLeft, true);
            Place(phaseText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -22f), new Vector2(378f, 28f));

            titleText = UiKit.Label(card.transform, "检查安全带", 36, GameDefs.Text, TextAnchor.UpperLeft, true);
            Place(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -58f), new Vector2(378f, 52f));

            var rule = UiKit.Panel(card.transform, "线", GameDefs.Hex("#1E3B4C"), 0);
            Place(rule.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -118f), new Vector2(378f, 2f));

            hintText = UiKit.Label(card.transform, "", 22, GameDefs.Muted, TextAnchor.UpperLeft);
            hintText.lineSpacing = 1.35f;
            Place(hintText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -134f), new Vector2(378f, 150f));

            dotsRoot = UiKit.RT(card.transform, "进度点");
            Place(dotsRoot, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(26f, 24f), new Vector2(378f, 22f));
        }

        void BuildGearPanel()
        {
            var card = UiKit.Panel(root, "工器具", GameDefs.Hex("#0B1B26F0"), 22, GameDefs.Hex("#1D3A4A"), 2f);
            Place(card.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36f, -132f), new Vector2(430f, 400f));

            var head = UiKit.Label(card.transform, "工器具", 24, GameDefs.Text, TextAnchor.MiddleLeft, true);
            Place(head.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -18f), new Vector2(200f, 32f));
            var tip = UiKit.Label(card.transform, "点击取用", 18, GameDefs.Dim, TextAnchor.MiddleRight);
            Place(tip.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -20f), new Vector2(180f, 26f));

            gearList = UiKit.RT(card.transform, "列表");
            Place(gearList, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -62f), new Vector2(390f, 322f));

            AddGearRow(Gear.Harness, "安全带", "全身式安全带 · 双钩", "safety_belt");
            AddGearRow(Gear.Rope, "安全绳", "带缓冲器 · 后备保护", "safety_rope");
            AddGearRow(Gear.Clasp, "脚扣", "水泥杆专用", "foot_clasp");
        }

        void AddGearRow(Gear gear, string name, string desc, string tex)
        {
            var row = UiKit.Panel(gearList, "工器具_" + name, GameDefs.Hex("#122A38"), 16);
            Place(row.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -rows.Count * 106f), new Vector2(390f, 96f));
            row.raycastTarget = true;

            var highlight = UiKit.Panel(row.transform, "高亮", GameDefs.Hex("#2BB3C0"), 16, GameDefs.Accent, 2f);
            Place(highlight.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(390f, 96f));
            highlight.color = new Color(1f, 1f, 1f, 0f);
            highlight.raycastTarget = false;

            var iconBg = UiKit.Panel(row.transform, "图标底", GameDefs.Hex("#0A1720"), 12);
            Place(iconBg.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(84f, 72f));

            var icon = UiKit.Img(iconBg.transform, "图标", Art2.Spr(tex, new Vector2(0.5f, 0.5f)), true);
            Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76f, 64f));
            icon.color = new Color(1f, 1f, 1f, 0.85f);

            var nm = UiKit.Label(row.transform, name, 25, GameDefs.Text, TextAnchor.MiddleLeft, true);
            Place(nm.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(110f, 14f), new Vector2(260f, 30f));
            var ds = UiKit.Label(row.transform, desc, 17, GameDefs.Muted, TextAnchor.MiddleLeft);
            Place(ds.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(110f, -16f), new Vector2(260f, 24f));

            var st = UiKit.Label(row.transform, "未取用", 16, GameDefs.Dim, TextAnchor.MiddleRight);
            Place(st.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, -34f), new Vector2(120f, 22f));

            var btn = row.gameObject.AddComponent<Button>();
            btn.targetGraphic = row;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            cb.pressedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            cb.disabledColor = new Color(0.72f, 0.72f, 0.72f, 0.55f);
            cb.fadeDuration = 0.06f;
            btn.colors = cb;
            btn.onClick.AddListener(() => { if (onGearClick != null) onGearClick(gear); });

            rows[gear] = new GearRow { bg = highlight, state = st, button = btn, icon = icon, group = row.gameObject.AddComponent<CanvasGroup>() };
            btn.interactable = false;
        }

        void BuildActionArea()
        {
            actionRoot = UiKit.RT(root, "操作区");
            Place(actionRoot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-36f, 36f), new Vector2(900f, 214f));

            var bg = UiKit.Panel(actionRoot, "底", GameDefs.Hex("#081520E8"), 24, GameDefs.Hex("#1D3A4A"), 2f);
            Place(bg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 214f));

            promptText = UiKit.Label(bg.transform, "", 23, GameDefs.Text, TextAnchor.MiddleCenter);
            Place(promptText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(840f, 40f));

            actionDyn = UiKit.RT(bg.transform, "动态");
            Place(actionDyn, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 214f));
        }

        void BuildHeightMeter()
        {
            heightBox = new GameObject("高度计");
            var rt = heightBox.AddComponent<RectTransform>();
            rt.SetParent(root, false);
            Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(486f, -160f), new Vector2(120f, 470f));

            var bg = UiKit.Panel(rt, "底", GameDefs.Hex("#081520D0"), 20, GameDefs.Hex("#1D3A4A"), 2f);
            Place(bg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 470f));

            var track = UiKit.Panel(bg.transform, "轨道", GameDefs.Hex("#0E2230"), 8);
            Place(track.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(34f, 330f));

            heightFill = UiKit.Panel(track.transform, "填充", GameDefs.Accent2, 8);
            heightFill.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            heightFill.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            heightFill.rectTransform.pivot = new Vector2(0.5f, 0f);
            heightFill.rectTransform.anchoredPosition = new Vector2(0f, 3f);
            heightFill.rectTransform.sizeDelta = new Vector2(28f, 0f);
            heightFill.raycastTarget = false;

            heightText = UiKit.Label(bg.transform, "0.0 m", 20, GameDefs.Text, TextAnchor.MiddleCenter, true);
            Place(heightText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(112f, 26f));
            var cap = UiKit.Label(bg.transform, "高度", 16, GameDefs.Muted, TextAnchor.MiddleCenter);
            Place(cap.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(112f, 24f));
            heightBox.SetActive(false);
        }

        void BuildToast()
        {
            toastLayer = UiKit.RT(root, "提示层");
            Place(toastLayer, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(900f, 70f));
        }

        void BuildResult()
        {
            resultRoot = UiKit.RT(root, "结算");
            Place(resultRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
            var dim = UiKit.Panel(resultRoot, "遮罩", new Color(0.02f, 0.05f, 0.07f, 0.82f), 0);
            Place(dim.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
            dim.raycastTarget = true;
            resultRoot.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ api
        public void SetStep(int index, int total, string phase, string title, string hint)
        {
            stepText.text = string.Format("步骤 {0} / {1}", index + 1, total);
            phaseText.text = phase;
            titleText.text = title;
            hintText.text = hint;
            RebuildDots(total, index);
        }

        void RebuildDots(int total, int current)
        {
            for (int i = dotsRoot.childCount - 1; i >= 0; i--) Destroy(dotsRoot.GetChild(i).gameObject);
            dots.Clear();
            float step = total > 1 ? 352f / (total - 1) : 0f;
            for (int i = 0; i < total; i++)
            {
                var go = new GameObject("点");
                var rt = go.AddComponent<RectTransform>();
                rt.SetParent(dotsRoot, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(6f + i * step, 0f);
                rt.sizeDelta = new Vector2(12f, 12f);
                var img = go.AddComponent<Image>();
                img.color = i < current ? GameDefs.Good : i == current ? GameDefs.Accent : GameDefs.Hex("#25404F");
                img.raycastTarget = false;
                if (i == current) rt.sizeDelta = new Vector2(18f, 18f);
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

        public void SetGear(Gear gear, int state)
        {
            GearRow r;
            if (!rows.TryGetValue(gear, out r)) return;
            switch (state)
            {
                case 0:
                    r.state.text = "未取用";
                    r.state.color = GameDefs.Dim;
                    r.icon.color = new Color(1f, 1f, 1f, 0.30f);
                    r.button.interactable = false;
                    break;
                case 1:
                    r.state.text = "点击取用";
                    r.state.color = GameDefs.Accent;
                    r.icon.color = new Color(1f, 1f, 1f, 0.95f);
                    r.button.interactable = true;
                    break;
                case 2:
                    r.state.text = "已穿戴";
                    r.state.color = GameDefs.Good;
                    r.icon.color = Color.white;
                    r.button.interactable = false;
                    break;
                case 3:
                    r.state.text = "已拆除";
                    r.state.color = GameDefs.Dim;
                    r.icon.color = new Color(1f, 1f, 1f, 0.25f);
                    r.button.interactable = false;
                    break;
            }
        }

        public void PulseGear(Gear gear, bool on)
        {
            GearRow r;
            if (!rows.TryGetValue(gear, out r)) return;
            r.bg.color = new Color(1f, 1f, 1f, on ? 0.85f : 0f);
            r.bg.CrossFadeAlpha(on ? 1f : 0f, 0.01f, true);
        }

        public void SetActiveGear(Gear? gear)
        {
            foreach (var kv in rows)
            {
                bool on = gear.HasValue && kv.Key == gear.Value;
                kv.Value.bg.color = new Color(1f, 1f, 1f, on ? 0.10f : 0f);
                kv.Value.bg.raycastTarget = false;
            }
        }

        public void SetPrompt(string text)
        {
            promptText.text = text;
        }

        public void ClearAction()
        {
            if (actionDyn == null) return;
            for (int i = actionDyn.childCount - 1; i >= 0; i--)
                Destroy(actionDyn.GetChild(i).gameObject);
        }

        public void ShowPrompt(string prompt)
        {
            SetPrompt(prompt);
        }

        /// <summary>显示长按按钮，required 秒后完成。</summary>
        public void ShowHold(string prompt, string label, float required, Action onDone, Action onEarly)
        {
            ClearAction();
            SetPrompt(prompt);
            Transform parent = actionDyn;

            var bar = UiKit.RT(parent, "长按条");
            Place(bar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(760f, 96f));
            bar.SetAsLastSibling();

            var track = UiKit.Panel(bar, "轨道", GameDefs.Hex("#0E2230"), 18, GameDefs.Hex("#2B4C60"), 2f);
            Place(track.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 96f));
            track.raycastTarget = true;

            var fill = UiKit.Panel(bar, "进度", GameDefs.Accent, 18);
            var frt = fill.rectTransform;
            frt.anchorMin = new Vector2(0f, 0.5f);
            frt.anchorMax = new Vector2(0f, 0.5f);
            frt.pivot = new Vector2(0f, 0.5f);
            frt.anchoredPosition = new Vector2(3f, 0f);
            frt.sizeDelta = new Vector2(0f, 90f);
            fill.raycastTarget = false;

            var lab = UiKit.Label(bar, label, 25, Color.white, TextAnchor.MiddleCenter, true);
            Place(lab.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740f, 60f));

            var hold = track.gameObject.AddComponent<HoldButton>();
            hold.required = required;
            hold.onProgress = p => frt.sizeDelta = new Vector2(Mathf.Lerp(0f, 754f, p), 90f);
            hold.onDone = () =>
            {
                fill.color = GameDefs.Good;
                lab.text = "试验合格";
                if (onDone != null) onDone();
            };
            hold.onEarly = () =>
            {
                fill.color = GameDefs.Warn;
                frt.sizeDelta = new Vector2(0f, 90f);
                if (onEarly != null) onEarly();
            };
        }

        public void ShowChoices(string prompt, string[] labels, string[] subs, Action<int> pick)
        {
            ClearAction();
            SetPrompt(prompt);
            Transform parent = actionDyn;

            int n = labels.Length;
            float w = Mathf.Min(320f, (860f - (n - 1) * 18f) / n);
            float totalW = n * w + (n - 1) * 20f;
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                var card = UiKit.Panel(parent, "选项" + i, GameDefs.Hex("#122A38"), 18, GameDefs.Hex("#2B4C60"), 2f);
                Place((RectTransform)card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(-totalW * 0.5f + w * 0.5f + i * (w + 20f), 18f), new Vector2(w, 108f));                card.raycastTarget = true;
                var btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = card;
                var cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
                cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
                cb.fadeDuration = 0.06f;
                btn.colors = cb;
                btn.onClick.AddListener(() => { if (pick != null) pick(idx); });

                var t = UiKit.Label(card.transform, labels[i], 28, GameDefs.Text, TextAnchor.MiddleCenter, true);
                Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 16f), new Vector2(w - 24f, 40f));
                if (subs != null && i < subs.Length && !string.IsNullOrEmpty(subs[i]))
                {
                    var s = UiKit.Label(card.transform, subs[i], 18, GameDefs.Muted, TextAnchor.MiddleCenter);
                    Place(s.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(w - 24f, 28f));
                }
            }
        }

        public void ShowButtons(string prompt, string[] labels, Color[] colors, Action<int> pick)
        {
            ShowChoices(prompt, labels, null, pick);
            if (colors == null) return;
            int k = 0;
            for (int i = 0; i < actionDyn.childCount && k < colors.Length; i++)
            {
                var c = actionDyn.GetChild(i);
                if (!c.name.StartsWith("选项")) continue;
                var img = c.GetComponent<Image>();
                if (img != null) img.sprite = UiKit.RoundedSlice(18, colors[k], Color.clear, 0f);
                k++;
            }
        }

        public void ShowHeight(float h, float target)
        {
            heightBox.SetActive(true);
            heightText.text = h.ToString("0.0") + " m";
            heightFill.rectTransform.sizeDelta = new Vector2(28f, Mathf.Lerp(0f, 330f, Mathf.Clamp01(h / 2.2f)));
            heightFill.color = h >= target - 0.01f ? GameDefs.Good : GameDefs.Accent2;
        }

        public void HideHeight()
        {
            if (heightBox != null) heightBox.SetActive(false);
        }

        public void ShowBalance(float v)
        {
            if (balanceRoot == null) return;
            balanceRoot.gameObject.SetActive(true);
            float x = Mathf.Clamp(v, -1f, 1f) * 300f;
            balanceNeedle.anchoredPosition = new Vector2(x, 0f);
            var img = balanceNeedle.GetComponent<Image>();
            img.color = Mathf.Abs(v) < 0.45f ? GameDefs.Good : Mathf.Abs(v) < 0.8f ? GameDefs.Warn : GameDefs.Bad;
        }

        public void HideBalance()
        {
            if (balanceRoot != null) balanceRoot.gameObject.SetActive(false);
        }

        public void Toast(string text, Color color)
        {
            if (toastCo != null) StopCoroutine(toastCo);
            toastCo = StartCoroutine(ToastRoutine(text, color));
        }

        IEnumerator ToastRoutine(string text, Color color)
        {
            for (int i = toastLayer.childCount - 1; i >= 0; i--) Destroy(toastLayer.GetChild(i).gameObject);
            var panel = UiKit.Panel(toastLayer, "提示", new Color(0.03f, 0.09f, 0.12f, 0.94f), 16, color, 2f);
            Place((RectTransform)panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 68f));
            var t = UiKit.Label(panel.transform, text, 24, color, TextAnchor.MiddleCenter, true);
            Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 56f));
            var cg = panel.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 1f;
            var rt = (RectTransform)panel.transform;
            float t0 = 0f, dur = 1.9f;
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

        // 平衡小游戏条（在需要时创建一次）
        public void EnsureBalance()
        {
            if (balanceRoot != null) { balanceRoot.gameObject.SetActive(true); return; }
            balanceRoot = UiKit.RT(root, "平衡条");
            Place(balanceRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 274f), new Vector2(800f, 92f));
            var bg = UiKit.Panel(balanceRoot, "底", GameDefs.Hex("#081520E8"), 18, GameDefs.Hex("#1D3A4A"), 2f);
            Place(bg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 92f));
            var track = UiKit.Panel(bg.transform, "轨道", GameDefs.Hex("#0E2230"), 10);
            Place(track.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(700f, 22f));
            var safe = UiKit.Panel(track.transform, "安全区", new Color(0.18f, 0.75f, 0.45f, 0.35f), 6);
            Place(safe.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(630f, 22f));
            for (int i = -1; i <= 1; i++)
            {
                var tick = UiKit.Panel(track.transform, "刻度", GameDefs.Hex("#2B4C60"), 1);
                Place(tick.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(i * 233f, 0f), new Vector2(3f, 34f));
            }
            var needle = new GameObject("指针");
            var nrt = needle.AddComponent<RectTransform>();
            nrt.SetParent(track.transform, false);
            nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 0.5f);
            nrt.pivot = new Vector2(0.5f, 0.5f);
            nrt.sizeDelta = new Vector2(26f, 54f);
            var img = needle.AddComponent<Image>();
            img.color = GameDefs.Good;
            img.raycastTarget = false;
            balanceNeedle = nrt;
            var lab = UiKit.Label(bg.transform, "保持三点接触 · 用左右键修正重心", 17, GameDefs.Muted, TextAnchor.MiddleCenter);
            Place(lab.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(740f, 22f));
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
            Place((RectTransform)panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 620f));

            var head = UiKit.Label(panel.transform, "实训结束", 22, GameDefs.Muted, TextAnchor.MiddleCenter);
            Place(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(600f, 30f));

            var sc = UiKit.Label(panel.transform, score.ToString(), 96, score >= 90 ? GameDefs.Good : score >= 70 ? GameDefs.Warn : GameDefs.Bad,
                TextAnchor.MiddleCenter, true);
            Place(sc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-40f, -70f), new Vector2(300f, 110f));
            var unit = UiKit.Label(panel.transform, "分", 26, GameDefs.Muted, TextAnchor.MiddleLeft);
            Place(unit.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(96f, -140f), new Vector2(80f, 40f));

            string[] starText = { "★", "★", "★" };
            for (int i = 0; i < 3; i++)
            {
                var s = UiKit.Label(panel.transform, starText[i], 52, i < stars ? GameDefs.Warn : GameDefs.Hex("#2B4354"), TextAnchor.MiddleCenter, true);
                Place(s.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-84f + i * 84f, -206f), new Vector2(80f, 64f));
            }

            var rule = UiKit.Panel(panel.transform, "线", GameDefs.Hex("#1E3B4C"), 0);
            Place(rule.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -272f), new Vector2(640f, 2f));

            string body = notes != null && notes.Count > 0 ? string.Join("\n", notes.ToArray()) : "按规程完成全部操作。";
            var note = UiKit.Label(panel.transform, body, 21, GameDefs.Muted, TextAnchor.UpperLeft);
            note.lineSpacing = 1.5f;
            Place(note.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -292f), new Vector2(640f, 160f));

            var replayBtn = UiKit.Button(panel.transform, "再练一次", 26, GameDefs.Accent, replay, false, 16);
            Place((RectTransform)replayBtn.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-140f, 34f), new Vector2(250f, 68f));
            var backBtn = UiKit.Button(panel.transform, "返回关卡", 26, GameDefs.Hex("#122A38"), back, true, 16);
            Place((RectTransform)backBtn.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(140f, 34f), new Vector2(250f, 68f));
        }

        static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }
    }
}
