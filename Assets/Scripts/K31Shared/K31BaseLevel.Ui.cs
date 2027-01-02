using System;
using System.Collections;
using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace K31Shared
{
    public abstract partial class K31BaseLevel : K31UiBase
    {
        // ------------------------------------------------------------ 根节点搭建

        protected void BuildUiRoot()
        {
            spCircle = SpriteFactory.Circle(64, Color.white);
            spRing = SpriteFactory.Ring(96, 7, Color.white);
            spRect = SpriteFactory.Rect(8, 8, Color.white);
            spPanel = SpriteFactory.RoundedSlice(18, Color.white);
            spBtn = SpriteFactory.RoundedSlice(14, Color.white);
            spCheck = SpriteFactory.Check(64, Color.white);
            spCross = SpriteFactory.RoundedSlice(6, Color.white);
            spGlow = MakeGlowSprite(128);
            spHazard = MakeHazardSprite();
            uiFont = LoadUiFont();
            InitSfx();

            var go = new GameObject("K31UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(PageW, PageH);
            // Expand：任何屏幕比例下 1920×1080 设计画布都完整可见，多出来的部分由背景填充
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root = (RectTransform)go.transform;

            bgLayer = Stretch(root, "背景");
            var bg = bgLayer.gameObject.AddComponent<Image>();
            bg.sprite = SpriteFactory.VerticalGradient(8, 256, BgTop, BgBot);
            bg.raycastTarget = false;

            page = At(root, "页面", 0f, 0f, PageW, PageH);
            page.anchorMin = page.anchorMax = new Vector2(0.5f, 0.5f);
            page.pivot = new Vector2(0.5f, 0.5f);
            page.anchoredPosition = Vector2.zero;

            chromeLayer = Stretch(page, "顶栏");
            stageLayer = Stretch(page, "阶段内容");
            fxLayer = Stretch(page, "特效");
            modalLayer = Stretch(page, "弹窗");
            toastLayer = Stretch(page, "提示条");
            // 庆祝碎纸屑单独一层：独立于 fxLayer，切阶段重建页面时不会被 ClearTransientFx 清掉
            confettiLayer = Stretch(page, "彩纸屑");

            BuildChrome();
            BuildGuide();
            BuildToast();
        }

        // ------------------------------------------------------------ 资源加载

        // ------------------------------------------------------------ 布局基础件（页面坐标：左上角原点，y 向下）

        // ------------------------------------------------------------ 基础控件

        // ------------------------------------------------------------ 顶栏、任务条

        protected void BuildChrome()
        {
            Clear(chromeLayer);

            var bar = ImageOf(At(chromeLayer, "顶栏底", 0f, 0f, PageW, 100f), spPanel, Hex("#0D1A2A"));
            bar.type = Image.Type.Sliced;
            var stripe = ImageOf(At(chromeLayer, "警示条", 0f, 96f, PageW, 10f), spHazard, Color.white);
            stripe.type = Image.Type.Tiled;

            Label(chromeLayer, "标题", LevelTitle, 24f, 10f, 470f, 46f, TitleFontSize, Ink, TextAnchor.MiddleLeft, true);
            Label(chromeLayer, "副标题", HeaderSubtitle, 26f, 58f, 470f, 26f, 15, Muted);

            chipBg.Clear();
            chipIcon.Clear();
            chipCheck.Clear();
            const float chipX0 = 496f, chipW = 136f, chipGap = 4f;
            for (int i = 0; i < StageChipCount; i++)
            {
                float x = chipX0 + i * (chipW + chipGap);
                var bg = ImageOf(At(chromeLayer, "阶段" + (i + 1), x, 18f, chipW, 64f), spBtn, PanelHi);
                bg.type = Image.Type.Sliced;
                var numBg = CircleBox(bg.transform, "序号", 14f, 12f, 22f, Hex("#2C4663"));
                Label(numBg.rectTransform, "数字", (i + 1).ToString(), 0f, 0f, 22f, 22f, 13, Color.white, TextAnchor.MiddleCenter, true);
                var ic = Pic(bg.transform, "图标", StageIconKeys[i], 8f, 20f, 34f, 34f);
                Label(bg.transform, "名称", StageShortNames[i], 46f, 0f, chipW - 48f, 64f, 15, Muted, TextAnchor.MiddleLeft, true);
                var ck = AtC(bg.transform, "完成", chipW - 10f, 10f, 22f, 22f);
                ImageOf(ck, spCircle, Good);
                var cki = Pic(ck, "勾", "K3201/ui_check", 3f, 3f, 16f, 16f);
                cki.color = Color.white;
                ck.gameObject.SetActive(false);
                chipBg.Add(bg);
                chipIcon.Add(ic);
                chipCheck.Add(ck);
            }

            IconButton(chromeLayer, "重玩", "K3201/ui_restart", 1806f, 24f, 52f, PanelHi, Ink, () => ResetLevel(true));
            IconButton(chromeLayer, "返回选关", "K3201/ui_exit", 1864f, 24f, 52f, PanelHi, Ink, () => LevelExit.ToLevelSelect());

            bannerRt = PanelBox(chromeLayer, "任务条", 30f, 112f, PageW - 60f, 64f, Panel).rectTransform;
            var num = CircleBox(bannerRt, "序号", 44f, 32f, 44f, Accent);
            bannerNum = Label(num.rectTransform, "序号文字", "1", 0f, 0f, 44f, 44f, 24, Color.white, TextAnchor.MiddleCenter, true);
            bannerTitle = Label(bannerRt, "阶段名", "", 82f, 0f, 330f, 64f, 25, Ink, TextAnchor.MiddleLeft, true);
            bannerTask = Label(bannerRt, "任务", "", 410f, 0f, PageW - 60f - 430f, 64f, 22, Muted);
        }

        protected void RefreshChrome()
        {
            int curChip = ChipIndexOf(stage);
            for (int i = 0; i < chipBg.Count; i++)
            {
                bool done = i < curChip;
                bool cur = i == curChip;
                chipBg[i].color = cur ? Accent : done ? Hex("#1E5A3C") : PanelHi;
                chipIcon[i].color = cur ? Color.white : done ? Good : new Color(1f, 1f, 1f, 0.42f);
                chipCheck[i].gameObject.SetActive(done);
                var name = chipBg[i].transform.Find("名称");
                if (name != null) name.GetComponent<Text>().color = cur ? Color.white : done ? Ink : Muted;
            }
            RefreshBanner();
        }

        protected void RefreshBanner()
        {
            if (bannerTitle == null) return;
            bannerRt.gameObject.SetActive(true);
            int chip = ChipIndexOf(stage);
            bannerTitle.text = "第 " + (chip + 1) + " 步 · " + StageShortNames[chip];
            bannerNum.text = (chip + 1).ToString();
            bannerTask.text = taskText ?? "";
        }

        // ------------------------------------------------------------ 引导

        /// <summary>让金色引导圈跟随某个界面元素（元素移动时圈也会跟着动）。</summary>
        public void GuideTo(Transform target, float pad = 14f)
        {
            var rt = target as RectTransform;
            if (rt == null) { GuideOff(); return; }
            guideTarget = rt;
            float gw = rt.rect.width, gh = rt.rect.height;
            guideRadius = Mathf.Min(Mathf.Max(gw, gh) * 0.5f, Mathf.Min(gw, gh) * 0.5f + 18f) + pad;
            guideOn = true;
        }

        // ------------------------------------------------------------ 提示条

        // ------------------------------------------------------------ 通用动效


        /// <summary>点击正确设备时的反馈动画：图块放大回弹 + 白光 + 扩散圈 + 对勾。</summary>
        protected void PopTile(RectTransform rt, Color col)
        {
            if (rt == null) return;
            StartCoroutine(PopTileRoutine(rt));
            Vector2 c = PageOf(rt);
            float w = rt.rect.width, h = rt.rect.height;
            BurstAt(c.x, c.y - 4f, 0);
            StartCoroutine(ClickFxRoutine(c.x, c.y, w, h, col));
        }

        protected IEnumerator PopAfterRebuild(string key)
        {
            yield return null;
            RectTransform rt;
            if (equipTargets.TryGetValue(key, out rt) && rt != null) PopTile(rt, Good);
        }

        protected IEnumerator PopTileRoutine(RectTransform rt)
        {
            Vector2 basePos = rt.anchoredPosition;
            float w = rt.rect.width, h = rt.rect.height;
            float t = 0f;
            const float dur = 0.30f;
            while (t < dur && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                float s = 1f + Mathf.Sin(k * Mathf.PI) * 0.18f;
                rt.localScale = new Vector3(s, s, 1f);
                rt.anchoredPosition = basePos + new Vector2(-w * (s - 1f) * 0.5f, h * (s - 1f) * 0.5f);
                yield return null;
            }
            if (rt != null) { rt.localScale = Vector3.one; rt.anchoredPosition = basePos; }
        }

        protected IEnumerator ClickFxRoutine(float cx, float cy, float w, float h, Color col)
        {
            float ringSize = Mathf.Max(w, h);
            var ring = AtC(fxLayer, "点击圈", cx, cy, ringSize, ringSize);
            var rimg = ImageOf(ring, spRing, col);
            var flash = AtC(fxLayer, "点击光", cx, cy, w, h);
            var fimg = ImageOf(flash, spPanel, new Color(1f, 1f, 1f, 0.55f));
            fimg.type = Image.Type.Sliced;
            float fa = w * h > 30000f ? 0.28f : 0.55f;
            float t = 0f;
            const float dur = 0.38f;
            while (t < dur && ring != null && flash != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                float e = 1f - Mathf.Pow(1f - k, 2.2f);
                float rs = 0.72f + e * 0.72f;
                ring.localScale = new Vector3(rs, rs, 1f);
                var rc = col; rc.a = 0.95f * (1f - k);
                rimg.color = rc;
                float fs = 1f + e * 0.22f;
                flash.localScale = new Vector3(fs, fs, 1f);
                fimg.color = new Color(1f, 1f, 1f, fa * (1f - k));
                yield return null;
            }
            if (ring != null) { ring.gameObject.SetActive(false); Destroy(ring.gameObject); }
            if (flash != null) { flash.gameObject.SetActive(false); Destroy(flash.gameObject); }
        }

        protected void Confetti(bool big)
        {
            if (confettiLayer == null) confettiLayer = Stretch(page, "彩纸屑");
            ClearConfetti();
            confettiCo = StartCoroutine(ConfettiRoutine(big ? 90 : 44, big));
        }

        /// <summary>清掉正在飘落 / 还没落完的碎纸屑（开始新一轮庆祝或重玩时调用）。</summary>
        protected void ClearConfetti()
        {
            if (confettiCo != null) { StopCoroutine(confettiCo); confettiCo = null; }
            if (confettiLayer == null) return;
            for (int i = confettiLayer.childCount - 1; i >= 0; i--)
            {
                var c = confettiLayer.GetChild(i);
                c.gameObject.SetActive(false);
                Destroy(c.gameObject);
            }
        }

        /// <summary>完成时的碎纸屑：彩色小纸片/长条从屏幕上方飘落，边下坠边左右摇摆、翻转（scaleX 翻面模拟纸片打转）。</summary>
        protected IEnumerator ConfettiRoutine(int count, bool big)
        {
            if (confettiLayer == null) yield break;
            var rng = new System.Random(big ? 17 : 9);
            Color[] cols =
            {
                Hex("#FF5A5F"), Hex("#FFC44E"), Hex("#4FC3F7"), Hex("#7ED957"),
                Hex("#B388FF"), Hex("#F06292"), Hex("#FF8A65"), Hex("#4DD0E1"), Hex("#FFF1C9")
            };
            var rts = new RectTransform[count];
            var imgs = new Image[count];
            var bx = new float[count];
            var x = new float[count];
            var y = new float[count];
            var vx = new float[count];
            var vy = new float[count];
            var rot = new float[count];
            var rotSpd = new float[count];
            var swayAmp = new float[count];
            var swayFreq = new float[count];
            var swayPhase = new float[count];
            var flipPhase = new float[count];
            var flipSpd = new float[count];
            var alive = new bool[count];

            for (int i = 0; i < count; i++)
            {
                float w, h;
                if (rng.NextDouble() < 0.25)
                {
                    w = 7f + (float)rng.NextDouble() * 5f;   // 细长彩带
                    h = 20f + (float)rng.NextDouble() * 14f;
                }
                else
                {
                    w = 10f + (float)rng.NextDouble() * 8f;  // 小方纸片
                    h = 9f + (float)rng.NextDouble() * 9f;
                }
                float px = big
                    ? 30f + (float)rng.NextDouble() * (PageW - 60f)
                    : PageW * 0.22f + (float)rng.NextDouble() * PageW * 0.56f;
                float py = -30f - (float)rng.NextDouble() * (big ? 360f : 220f);
                var rt = AtC(confettiLayer, "碎纸屑", px, py, w, h);
                var img = ImageOf(rt, spRect, cols[rng.Next(cols.Length)]);
                img.raycastTarget = false;
                rt.localEulerAngles = new Vector3(0f, 0f, (float)rng.NextDouble() * 360f);

                rts[i] = rt; imgs[i] = img; alive[i] = true;
                bx[i] = px; x[i] = px; y[i] = py;
                vx[i] = ((float)rng.NextDouble() - 0.5f) * 90f;
                vy[i] = 70f + (float)rng.NextDouble() * (big ? 150f : 100f);
                rot[i] = (float)rng.NextDouble() * 360f;
                rotSpd[i] = ((float)rng.NextDouble() - 0.5f) * 420f;
                swayAmp[i] = 18f + (float)rng.NextDouble() * 42f;
                swayFreq[i] = 1.6f + (float)rng.NextDouble() * 2.2f;
                swayPhase[i] = (float)rng.NextDouble() * Mathf.PI * 2f;
                flipPhase[i] = (float)rng.NextDouble() * Mathf.PI * 2f;
                flipSpd[i] = 3f + (float)rng.NextDouble() * 5f;
            }

            const float maxDur = 4.2f;
            float t = 0f;
            int remaining = count;
            while (t < maxDur && remaining > 0)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                t += dt;
                for (int i = 0; i < count; i++)
                {
                    if (!alive[i] || rts[i] == null) continue;
                    vy[i] += 130f * dt;                 // 纸片很轻，慢慢加速下落
                    vx[i] *= 1f - 0.25f * dt;
                    bx[i] += vx[i] * dt;
                    y[i] += vy[i] * dt;
                    x[i] = bx[i] + Mathf.Sin(t * swayFreq[i] + swayPhase[i]) * swayAmp[i];
                    rot[i] += rotSpd[i] * dt;
                    rts[i].anchoredPosition = new Vector2(x[i], -y[i]);
                    rts[i].localEulerAngles = new Vector3(0f, 0f, rot[i]);
                    float flip = Mathf.Cos(flipPhase[i] + t * flipSpd[i]);
                    float sx = (flip >= 0f ? 1f : -1f) * Mathf.Max(0.18f, Mathf.Abs(flip));
                    rts[i].localScale = new Vector3(sx, 1f, 1f);

                    float alpha = t > maxDur - 0.6f ? Mathf.Clamp01((maxDur - t) / 0.6f) : 1f;
                    var c = imgs[i].color;
                    if (!Mathf.Approximately(c.a, alpha)) { c.a = alpha; imgs[i].color = c; }
                    if (y[i] > PageH + 40f || alpha <= 0f)
                    {
                        alive[i] = false;
                        remaining--;
                        rts[i].gameObject.SetActive(false);
                    }
                }
                yield return null;
            }
            for (int i = 0; i < count; i++)
                if (rts[i] != null) { rts[i].gameObject.SetActive(false); Destroy(rts[i].gameObject); }
            confettiCo = null;
        }

        // ------------------------------------------------------------ 弹窗

        // ------------------------------------------------------------ 程序生成音效

        protected void InitSfx()
        {
            var go = new GameObject(GetType().Name + "Sfx");
            go.transform.SetParent(transform, false);
            if (FindAnyObjectByType<AudioListener>() == null) go.AddComponent<AudioListener>();
            sfxSource = go.AddComponent<AudioSource>();
            goodSource = go.AddComponent<AudioSource>();
            motorSource = go.AddComponent<AudioSource>();
            foreach (var s in new[] { sfxSource, goodSource, motorSource })
            {
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                s.volume = 0.85f;
            }
            clips[SfxKind.Click] = MakeTone(new[] { 880f }, 0.05f, 0.3f, false);
            clips[SfxKind.Pop] = MakeTone(new[] { 520f, 920f }, 0.045f, 0.34f, false);
            clips[SfxKind.Good] = MakeTone(new[] { 1175f, 1568f }, 0.07f, 0.34f, false);
            clips[SfxKind.Bad] = MakeTone(new[] { 196f, 147f }, 0.13f, 0.3f, true);
            clips[SfxKind.Tick] = MakeTone(new[] { 2300f, 2900f }, 0.024f, 0.22f, false);
            clips[SfxKind.Clack] = MakeTone(new[] { 150f, 92f }, 0.045f, 0.5f, true);
            clips[SfxKind.Trip] = MakeTone(new[] { 430f, 120f }, 0.07f, 0.45f, true);
            clips[SfxKind.Beep] = MakeTone(new[] { 2700f }, 0.17f, 0.36f, false);
            clips[SfxKind.Zap] = MakeSweep(1500f, 320f, 0.14f, 0.3f);
            clips[SfxKind.Whoosh] = MakeNoise(0.4f, 0.24f);
            clips[SfxKind.Win] = MakeTone(new[] { 523f, 659f, 784f, 1047f }, 0.1f, 0.36f, false);
            humClip = MakeHum();
        }

        protected AudioClip MakeTone(float[] freqs, float durPer, float vol, bool square)
        {
            const int sr = 44100;
            int per = Mathf.RoundToInt(sr * durPer);
            int total = per * freqs.Length;
            var data = new float[total];
            for (int i = 0; i < total; i++)
            {
                int fi = i / per;
                int local = i % per;
                float t = local / (float)per;
                float env = Mathf.Pow(1f - t, 1.5f);
                float ph = 2f * Mathf.PI * freqs[fi] * local / sr;
                float s = Mathf.Sin(ph);
                if (square) s = Mathf.Sign(s) * 0.6f;
                data[i] = s * env * vol;
            }
            var clip = AudioClip.Create("k31_tone", total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        protected AudioClip MakeSweep(float f0, float f1, float dur, float vol)
        {
            const int sr = 44100;
            int total = Mathf.RoundToInt(sr * dur);
            var data = new float[total];
            float ph = 0f;
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)total;
                ph += 2f * Mathf.PI * Mathf.Lerp(f0, f1, t) / sr;
                data[i] = Mathf.Sin(ph) * Mathf.Pow(1f - t, 1.2f) * vol;
            }
            var clip = AudioClip.Create("k31_sweep", total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        protected AudioClip MakeNoise(float dur, float vol)
        {
            const int sr = 22050;
            int total = Mathf.RoundToInt(sr * dur);
            var data = new float[total];
            var rng = new System.Random(11);
            float last = 0f;
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)total;
                float env = Mathf.Sin(t * Mathf.PI);
                last = Mathf.Lerp(last, (float)(rng.NextDouble() * 2.0 - 1.0), 0.18f);
                data[i] = last * env * vol;
            }
            var clip = AudioClip.Create("k31_noise", total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        protected AudioClip MakeHum()
        {
            const int sr = 22050;
            int total = sr * 2;
            var data = new float[total];
            for (int i = 0; i < total; i++)
            {
                float ph = 2f * Mathf.PI * i / sr;
                data[i] = (Mathf.Sin(ph * 110f) * 0.5f + Mathf.Sin(ph * 220f) * 0.3f + Mathf.Sin(ph * 330f) * 0.12f) * 0.3f;
            }
            var clip = AudioClip.Create("k31_hum", total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
