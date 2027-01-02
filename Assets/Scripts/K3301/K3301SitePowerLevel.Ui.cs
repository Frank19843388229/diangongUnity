using System;
using System.Collections;
using System.Collections.Generic;
using ClimbPole;
using K31Shared;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace K3301
{
    public partial class K3301SitePowerLevel
    {
        // ------------------------------------------------------------ 界面引用（公共字段见 K31UiBase）

        // 连击提示
        RectTransform comboHintRt;
        Text comboHintText;
        float comboPop;

        // ------------------------------------------------------------ 根节点搭建

        void BuildUiRoot()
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

            var go = new GameObject("K3301UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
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

            BuildChrome();
            BuildGuide();
            BuildToast();
            BuildComboHint();
        }

        // ------------------------------------------------------------ 资源加载

        // ------------------------------------------------------------ 布局基础件（页面坐标：左上角原点，y 向下）

        // ------------------------------------------------------------ 基础控件

        // ------------------------------------------------------------ 顶栏、任务条

        void BuildChrome()
        {
            Clear(chromeLayer);

            var bar = ImageOf(At(chromeLayer, "顶栏底", 0f, 0f, PageW, 100f), spPanel, Hex("#0D1A2A"));
            bar.type = Image.Type.Sliced;
            var stripe = ImageOf(At(chromeLayer, "警示条", 0f, 96f, PageW, 10f), spHazard, Color.white);
            stripe.type = Image.Type.Tiled;

            Label(chromeLayer, "标题", "K33-01  施工现场临时用电搭设", 24f, 10f, 470f, 46f, 27, Ink, TextAnchor.MiddleLeft, true);
            string voltageLabel = Sence6LevelSelect.SelectedVoltage == Sence6LevelSelect.VoltageKind.High ? "高压电工作业实操" : "低压电工作业实操";
            Label(chromeLayer, "副标题", voltageLabel + " · 科目三 · 三级配电两级保护", 26f, 58f, 470f, 26f, 16, Muted);

            chipBg.Clear();
            chipIcon.Clear();
            chipCheck.Clear();
            const float chipX0 = 500f, chipW = 158f, chipGap = 6f;
            for (int i = 0; i < (int)K33Stage.Count; i++)
            {
                float x = chipX0 + i * (chipW + chipGap);
                var bg = ImageOf(At(chromeLayer, "阶段" + (i + 1), x, 18f, chipW, 64f), spBtn, PanelHi);
                bg.type = Image.Type.Sliced;
                var numBg = CircleBox(bg.transform, "序号", 14f, 12f, 22f, Hex("#2C4663"));
                Label(numBg.rectTransform, "数字", (i + 1).ToString(), 0f, 0f, 22f, 22f, 14, Color.white, TextAnchor.MiddleCenter, true);
                var ic = Pic(bg.transform, "图标", StageIcons[i], 10f, 16f, 42f, 42f);
                Label(bg.transform, "名称", StageNames[i], 58f, 0f, chipW - 62f, 64f, 19, Muted, TextAnchor.MiddleLeft, true);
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

        void RefreshChrome()
        {
            for (int i = 0; i < chipBg.Count; i++)
            {
                bool done = i < (int)stage;
                bool cur = i == (int)stage;
                chipBg[i].color = cur ? Accent : done ? Hex("#1E5A3C") : PanelHi;
                chipIcon[i].color = cur ? Color.white : done ? Good : new Color(1f, 1f, 1f, 0.42f);
                chipCheck[i].gameObject.SetActive(done);
                var name = chipBg[i].transform.Find("名称");
                if (name != null) name.GetComponent<Text>().color = cur ? Color.white : done ? Ink : Muted;
            }
            RefreshBanner();
        }

        void RefreshBanner()
        {
            if (bannerTitle == null) return;
            // 接线阶段把画面尽量留给箱体，任务说明并到底部工具栏
            bannerRt.gameObject.SetActive(stage != K33Stage.Wire);
            bannerTitle.text = "第 " + ((int)stage + 1) + " 步 · " + StageNames[(int)stage];
            bannerNum.text = ((int)stage + 1).ToString();
            bannerTask.text = taskText ?? "";
        }

        // ------------------------------------------------------------ 引导

        /// <summary>让金色引导圈跟随某个界面元素（元素移动时圈也会跟着动）。</summary>
        public void GuideTo(Transform target, float pad = 14f)
        {
            var rt = target as RectTransform;
            if (rt == null) { GuideOff(); return; }
            guideTarget = rt;
            guideRadius = Mathf.Max(rt.rect.width, rt.rect.height) * 0.5f + pad;
            guideOn = true;
        }

        // ------------------------------------------------------------ 提示条

        // ------------------------------------------------------------ 连击提示

        void BuildComboHint()
        {
            comboHintRt = AtC(fxLayer, "连击", PageW - 150f, ContentY + 36f, 220f, 48f);
            comboHintText = Label(comboHintRt, "文字", "", 0f, 0f, 220f, 48f, 28, Warn, TextAnchor.MiddleCenter, true);
            comboHintRt.gameObject.SetActive(false);
        }

        void TickCombo(float dt)
        {
            if (comboHintRt == null || !comboHintRt.gameObject.activeSelf) return;
            comboPop = Mathf.Max(0f, comboPop - dt * 4f);
            float s = 1f + comboPop * 0.5f;
            comboHintRt.localScale = new Vector3(s, s, 1f);
        }

        // ------------------------------------------------------------ 通用动效

        void Confetti(bool big)
        {
            StartCoroutine(ConfettiRoutine(big ? 46 : 18, big));
        }

        IEnumerator ConfettiRoutine(int count, bool big)
        {
            var rng = new System.Random(big ? 7 : 3);
            var rts = new RectTransform[count];
            var imgs = new Image[count];
            var vel = new Vector2[count];
            var spin = new float[count];
            string[] keys = { "K3201/ui_star", "K3201/ui_spark", "K3201/ui_check" };
            Color[] cols = { Warn, Good, AccentLight, new Color(1f, 0.85f, 0.4f, 1f), new Color(0.95f, 0.45f, 0.55f, 1f) };
            for (int i = 0; i < count; i++)
            {
                var rt = AtC(fxLayer, "庆祝", PageW * 0.5f, PageH * (big ? 0.42f : 0.3f), 40f, 40f);
                var img = Pic(rt, "图", keys[rng.Next(keys.Length)], 0f, 0f, 40f, 40f);
                img.color = cols[rng.Next(cols.Length)];
                rts[i] = rt;
                imgs[i] = img;
                float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                float spd = 300f + (float)rng.NextDouble() * (big ? 620f : 420f);
                vel[i] = new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd - 200f);
                spin[i] = ((float)rng.NextDouble() - 0.5f) * 620f;
            }
            float t = 0f;
            const float dur = 1.7f;
            while (t < dur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                for (int i = 0; i < count; i++)
                {
                    if (rts[i] == null) continue;
                    vel[i] += new Vector2(0f, 560f * dt);
                    Vector2 pos = new Vector2(rts[i].anchoredPosition.x, -rts[i].anchoredPosition.y) + vel[i] * dt;
                    rts[i].anchoredPosition = new Vector2(pos.x, -pos.y);
                    rts[i].localEulerAngles = new Vector3(0f, 0f, rts[i].localEulerAngles.z + spin[i] * dt);
                    float k = t / dur;
                    var c = imgs[i].color;
                    c.a = k > 0.7f ? Mathf.Clamp01(1f - (k - 0.7f) / 0.3f) : 1f;
                    imgs[i].color = c;
                }
                yield return null;
            }
            for (int i = 0; i < count; i++)
            if (rts[i] != null) { rts[i].gameObject.SetActive(false); Destroy(rts[i].gameObject); }
        }

        // ------------------------------------------------------------ 弹窗

        // ------------------------------------------------------------ 程序生成音效

        void InitSfx()
        {
            var go = new GameObject("K3301Sfx");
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

        AudioClip MakeTone(float[] freqs, float durPer, float vol, bool square)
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
            var clip = AudioClip.Create("k3301_tone", total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioClip MakeSweep(float f0, float f1, float dur, float vol)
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
            var clip = AudioClip.Create("k3301_sweep", total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioClip MakeNoise(float dur, float vol)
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
            var clip = AudioClip.Create("k3301_noise", total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioClip MakeHum()
        {
            const int sr = 22050;
            int total = sr * 2;
            var data = new float[total];
            for (int i = 0; i < total; i++)
            {
                float ph = 2f * Mathf.PI * i / sr;
                data[i] = (Mathf.Sin(ph * 110f) * 0.5f + Mathf.Sin(ph * 220f) * 0.3f + Mathf.Sin(ph * 330f) * 0.12f) * 0.3f;
            }
            var clip = AudioClip.Create("k3301_hum", total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
