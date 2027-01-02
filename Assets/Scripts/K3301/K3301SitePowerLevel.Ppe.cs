using System;
using System.Collections;
using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using K31Shared;
using UnityEngine.UI;

namespace K3301
{
    public partial class K3301SitePowerLevel
    {
        // ------------------------------------------------------------ 阶段 1：穿戴劳保
        // 人物由 WorkshopVisual 的侧身部件按 rig.json 拼成（面朝左），坐标单位为合成画布像素。
        const float RigS = 0.77f;
        static readonly Vector2 RigOrigin = new Vector2(300f, 200f);
        static readonly string[] RigBackParts = { "legFar", "torso", "armFar", "head" };
        static readonly float[,] RigBackRects = { { 0f, 385f, 112f, 564f }, { 30f, 117f, 159f, 350f }, { 18f, 287f, 44f, 263f }, { 37f, 0f, 131f, 158f } };
        static readonly string[] RigFrontParts = { "legNear", "armNear" };
        static readonly float[,] RigFrontRects = { { 12f, 397f, 166f, 581f }, { 50f, 161f, 139f, 393f } };

        const float FitLo = 0.40f, FitHi = 0.66f;   // 帽箍「合适」区间
        // 安全帽贴图（含帽衬束带）在人物合成画布里的位置：帽檐压在眉毛上方，后脑留出旋钮
        const float HelmetCx = 115f, HelmetCy = 44.5f, KnobCx = 194f, KnobCy = 62f;

        bool ppeHelmetOn, ppeFitOk, ppeGlovesOn, ppeShoesOn, ppeDone;
        float ppeFit;
        RectTransform ppeBehindRt, ppeHelmetRt, ppeNeedleRt, ppeKnobRt;
        Text ppeGaugeText;
        Image ppeKnobImg;
        readonly Image[] ppeChecks = new Image[3];
        readonly Dictionary<string, RectTransform> ppeCards = new Dictionary<string, RectTransform>();
        static readonly string[] PpeItemNames = { "安全帽（帽箍合适）", "绝缘手套", "绝缘鞋" };
        Image ppeGhost;
        RectTransform ppeGhostRt, ppeGaugeRt;

        static Vector2 RigPt(float x, float y)
        {
            return new Vector2(RigOrigin.x + x * RigS, RigOrigin.y + y * RigS);
        }

        void EnterPpe()
        {
            ppeHelmetOn = ppeFitOk = ppeGlovesOn = ppeShoesOn = ppeDone = false;
            ppeFit = 0f;
            ppeCards.Clear();
            ppeGhost = null;
            ppeGhostRt = null;
        }

        void BuildPpe()
        {
            // 站台阴影
            var floor = AtC(stageLayer, "站台", RigOrigin.x + 100f * RigS, RigOrigin.y + 1014f * RigS, 250f, 36f);
            ImageOf(floor, SpriteFactory.Ellipse(64, 16, new Color(0f, 0f, 0f, 0.38f)), Color.white);

            // 人物（后层 → 身后的手套/鞋 → 前层 → 身前的手套/鞋/安全帽）
            var figBack = At(stageLayer, "人物后层", RigOrigin.x, RigOrigin.y, 229f * RigS, 1018f * RigS);
            for (int i = 0; i < RigBackParts.Length; i++)
                Pic(figBack, RigBackParts[i], "WorkshopVisual/" + RigBackParts[i], RigBackRects[i, 0] * RigS, RigBackRects[i, 1] * RigS, RigBackRects[i, 2] * RigS, RigBackRects[i, 3] * RigS);
            ppeBehindRt = At(stageLayer, "身后用品", RigOrigin.x, RigOrigin.y, 229f * RigS, 1018f * RigS);
            var figFront = At(stageLayer, "人物前层", RigOrigin.x, RigOrigin.y, 229f * RigS, 1018f * RigS);
            for (int i = 0; i < RigFrontParts.Length; i++)
                Pic(figFront, RigFrontParts[i], "WorkshopVisual/" + RigFrontParts[i], RigFrontRects[i, 0] * RigS, RigFrontRects[i, 1] * RigS, RigFrontRects[i, 2] * RigS, RigFrontRects[i, 3] * RigS);
            ppeHelmetRt = null;

            // 用品架
            PanelBox(stageLayer, "用品架", 640f, ContentY + 8f, PageW - 640f - 30f, ContentH - 16f, Panel);
            Label(stageLayer, "架标题", "劳保用品架 · 把用品拖到人物身上对应的部位", 668f, ContentY + 18f, 900f, 34f, 22, Ink, TextAnchor.MiddleLeft, true);

            PpeCard("helmet", "安全帽", "ClimbPole/helmet_electric", 668f, ContentY + 70f);
            PpeCard("glasses", "墨镜（不需要）", "K3201/tool_sunglasses", 988f, ContentY + 70f);
            PpeCard("gloves", "绝缘手套", "ClimbPole/insulated_gloves", 668f, ContentY + 300f);
            PpeCard("shoes", "绝缘鞋", "ClimbPole/insulated_shoes", 668f, ContentY + 530f);
            PpeCard("sport", "运动鞋（不绝缘）", "K3201/tool_sportshoes", 988f, ContentY + 530f);

            // 右侧：穿戴检查 + 帽箍松紧表
            PanelBox(stageLayer, "检查单", 1340f, ContentY + 70f, 540f, 226f, PanelHi);
            Label(stageLayer, "检查单标题", "穿戴检查", 1364f, ContentY + 84f, 300f, 32f, 22, Ink, TextAnchor.MiddleLeft, true);
            string[] items = PpeItemNames;
            for (int i = 0; i < 3; i++)
            {
                float y = ContentY + 130f + i * 52f;
                ppeChecks[i] = CircleBox(stageLayer, "检查" + i, 1388f, y + 18f, 30f, Hex("#2A3B4F"));
                Label(stageLayer, "检查项" + i, items[i], 1416f, y, 440f, 36f, 21, Muted, TextAnchor.MiddleLeft);
            }

            ppeGaugeRt = PanelBox(stageLayer, "松紧表", 1340f, ContentY + 322f, 540f, 190f, PanelHi).rectTransform;
            Label(ppeGaugeRt, "松紧标题", "帽箍松紧", 24f, 14f, 300f, 32f, 22, Ink, TextAnchor.MiddleLeft, true);
            // 三段色带：太松 | 合适 | 太紧
            RoundBox(ppeGaugeRt, "松段", 30f, 74f, 480f * FitLo, 22f, Hex("#B8463E"), 8f);
            RoundBox(ppeGaugeRt, "合适段", 30f + 480f * FitLo, 74f, 480f * (FitHi - FitLo), 22f, Good, 8f);
            RoundBox(ppeGaugeRt, "紧段", 30f + 480f * FitHi, 74f, 480f * (1f - FitHi), 22f, Hex("#B8463E"), 8f);
            Label(ppeGaugeRt, "松", "太松", 30f, 100f, 150f, 24f, 17, Muted);
            Label(ppeGaugeRt, "合适", "合适", 30f + 480f * (FitLo + FitHi) * 0.5f - 75f, 100f, 150f, 24f, 17, Good, TextAnchor.MiddleCenter, true);
            Label(ppeGaugeRt, "紧", "太紧", 30f + 480f - 150f, 100f, 150f, 24f, 17, Muted, TextAnchor.MiddleRight);
            ppeNeedleRt = AtC(ppeGaugeRt, "松紧指针", 30f, 85f, 34f, 40f);
            ImageOf(ppeNeedleRt, Load("K3201/ui_enter"), Color.white);
            ppeGaugeText = Label(ppeGaugeRt, "松紧提示", "先戴上安全帽", 20f, 136f, 500f, 30f, 19, Warn, TextAnchor.MiddleCenter, true);
            ppeGaugeRt.gameObject.SetActive(false);

            PanelBox(stageLayer, "要点", 1340f, ContentY + 530f, 540f, 256f, Panel);
            Label(stageLayer, "要点正文",
                "· 安全帽要系紧下颚带、调好帽箍\n· 低压作业戴绝缘手套，穿绝缘鞋\n· 运动鞋、布鞋都不绝缘，不能代替",
                1364f, ContentY + 546f, 500f, 220f, 20, Muted, TextAnchor.UpperLeft, false, true);

            RefreshPpe();
            SetTask("把「安全帽」拖到人物头上");
            GuideTo(ppeCards["helmet"]);
        }

        void PpeCard(string id, string name, string sprite, float x, float y)
        {
            var card = PanelBox(stageLayer, "用品_" + id, x, y, 300f, 204f, Hex("#1A2C42"));
            card.raycastTarget = true;
            RoundBox(card.transform, "底图", 30f, 6f, 240f, 150f, Hex("#E8EDF2"), 12f);
            Pic(card.transform, "图", sprite, 30f, 6f, 240f, 150f);
            Label(card.transform, "名", name, 0f, 158f, 300f, 36f, 21, Ink, TextAnchor.MiddleCenter, true);
            var rt = card.rectTransform;
            ppeCards[id] = rt;
            string key = id;
            K31Drag drag = null;
            drag = Draggable(card,
                onBegin: p =>
                {
                    ppeGhostRt = AtC(fxLayer, "拖拽", p.x, p.y, 240f, 180f);
                    ppeGhost = Pic(ppeGhostRt, "图", sprite, 0f, 0f, 240f, 180f);
                    rt.localScale = new Vector3(0.94f, 0.94f, 1f);
                },
                onDrag: p => { if (ppeGhostRt != null) ppeGhostRt.anchoredPosition = new Vector2(p.x, -p.y); },
                onEnd: p =>
                {
                    if (ppeGhostRt != null) { ppeGhostRt.gameObject.SetActive(false); Destroy(ppeGhostRt.gameObject); ppeGhostRt = null; ppeGhost = null; }
                    rt.localScale = Vector3.one;
                    PpeDrop(key, p);
                });
        }

        static bool InRect(Vector2 p, float x, float y, float w, float h)
        {
            return p.x >= x && p.x <= x + w && p.y >= y && p.y <= y + h;
        }

        /// <summary>合成画布坐标的矩形转成页面坐标后判断。</summary>
        static bool InRig(Vector2 p, float x, float y, float w, float h)
        {
            Vector2 o = RigPt(x, y);
            return InRect(p, o.x, o.y, w * RigS, h * RigS);
        }

        void PpeDrop(string id, Vector2 p)
        {
            switch (id)
            {
                case "helmet":
                    if (ppeHelmetOn) { Info("安全帽已经戴好了"); return; }
                    if (!InRig(p, 10f, -70f, 220f, 250f)) { Info("把安全帽拖到人物的头上"); return; }
                    ppeHelmetOn = true;
                    ppeCards["helmet"].gameObject.SetActive(false);
                    Vector2 c = RigPt(HelmetCx, HelmetCy);
                    ppeHelmetRt = AtC(stageLayer, "安全帽", c.x, c.y, 150f * RigS, 123f * RigS);
                    Pic(ppeHelmetRt, "图", "ClimbPole/helmet_electric", 0f, 0f, 150f * RigS, 123f * RigS);
                    ppeFit = 0f;
                    // 后脑的帽箍旋钮（外圈 90 像素是点击 / 拖拽区，里面 44 像素是看得见的旋钮）
                    Vector2 k = RigPt(KnobCx, KnobCy);
                    ppeKnobRt = AtC(stageLayer, "帽箍旋钮", k.x, k.y, 100f, 100f);
                    var knobHit = ImageOf(ppeKnobRt, spCircle, new Color(1f, 1f, 1f, 0.001f));
                    ppeKnobImg = CircleBox(ppeKnobRt, "钮", 50f, 50f, 48f, Orange);
                    Line(ppeKnobImg.transform, "槽", 12f, 24f, 36f, 24f, 5f, Hex("#8A4A08"));
                    K31Drag drag = null;
                    drag = Draggable(knobHit,
                        onDrag: q =>
                        {
                            if (ppeFitOk) return;
                            float dy = drag.Last.y - q.y;
                            if (Mathf.Abs(dy) > 0.01f) ppeFit = Mathf.Clamp01(ppeFit + dy / 230f);
                            ApplyPpeFit();
                        },
                        onEnd: q => { if (!ppeFitOk) PpeFitRelease(); },
                        onClick: q => PpeKnobTap());
                    ApplyPpeFit();
                    ppeGaugeRt.gameObject.SetActive(true);
                    Pop(ppeHelmetRt, 0.22f);
                    Burst(ppeHelmetRt);
                    ScoreGood();
                    Sfx(SfxKind.Pop, 0.9f);
                    Toast("安全帽戴上了 · 再转动后脑的帽箍旋钮，把指针停进绿色「合适」区", ToastKind.Good);
                    RefreshPpe();
                    break;
                case "gloves":
                    if (ppeGlovesOn) { Info("绝缘手套已经戴好了"); return; }
                    if (!InRig(p, 8f, 430f, 200f, 150f)) { Info("把绝缘手套拖到人物的手上"); return; }
                    ppeGlovesOn = true;
                    ppeCards["gloves"].gameObject.SetActive(false);
                    // 两只手分别在合成画布 (28,500) / (87,497)（armFar / armNear 的皮肤像素中心），
                    // 手套倒转后指端朝下，罩住整个手掌，长袖口盖到手腕上方。
                    PpeGlove(ppeBehindRt, 28f, 500f, 122f, new Color(0.78f, 0.78f, 0.78f, 1f));
                    var near = PpeGlove(stageLayer, 87f, 497f, 128f, Color.white);
                    Pop(near, 0.3f);
                    Burst(near);
                    ScoreGood();
                    Toast("绝缘手套戴好了：带电作业前先做充气检查", ToastKind.Good);
                    RefreshPpe();
                    break;
                case "shoes":
                    if (ppeShoesOn) { Info("绝缘鞋已经穿好了"); return; }
                    if (!InRig(p, -10f, 860f, 210f, 160f)) { Info("把绝缘鞋拖到人物的脚上"); return; }
                    ppeShoesOn = true;
                    ppeCards["shoes"].gameObject.SetActive(false);
                    Pic(ppeBehindRt, "绝缘鞋_后", "ClimbPole/insulated_boot_side", (100f - 70f) * RigS, (906f - 71f) * RigS, 140f * RigS, 142f * RigS).color = new Color(0.78f, 0.78f, 0.78f, 1f);
                    var boot = Pic(stageLayer, "绝缘鞋_前", "ClimbPole/insulated_boot_side", RigPt(93f - 77f, 940f - 78f).x, RigPt(93f - 77f, 940f - 78f).y, 154f * RigS, 156f * RigS);
                    Pop(boot.rectTransform, 0.3f);
                    Burst(boot.rectTransform);
                    ScoreGood();
                    Toast("绝缘鞋穿好了：普通运动鞋、布鞋都不能代替", ToastKind.Good);
                    RefreshPpe();
                    break;
                case "sport":
                    if (InRig(p, -10f, 860f, 210f, 160f))
                    {
                        ScoreBad("运动鞋不绝缘！必须穿绝缘鞋");
                        Shake(ppeCards["sport"]);
                    }
                    else Info("这双运动鞋用不上，作业要穿绝缘鞋");
                    break;
                case "glasses":
                    if (InRig(p, 10f, -70f, 220f, 250f))
                    {
                        ScoreBad("墨镜不能代替安全帽！");
                        Shake(ppeCards["glasses"]);
                    }
                    else Info("墨镜用不上，头部防护要戴安全帽");
                    break;
            }
        }

        /// <summary>在人物上画一只手套（手指朝下）。parent 为人物层时用合成画布坐标，为 stageLayer 时用页面坐标；height 为合成画布像素高度。</summary>
        RectTransform PpeGlove(Transform parent, float cx, float cy, float height, Color tint)
        {
            bool rig = parent == ppeBehindRt;
            float px = rig ? cx * RigS : RigPt(cx, cy).x;
            float py = rig ? cy * RigS : RigPt(cx, cy).y;
            // 贴图被裁到不透明区（385x780），框必须同比例：否则 preserveAspect 会把 Image 缩到左上角，
            // 旋转 180° 后整只手套就偏到手掌右边去了。
            float w = height * 0.4936f * RigS, h = height * RigS;
            var rt = AtC(parent, "绝缘手套", px, py, w, h);
            var img = Pic(rt, "图", "ClimbPole/insulated_glove_single", 0f, 0f, w, h);
            img.color = tint;
            rt.localEulerAngles = new Vector3(0f, 0f, 180f);
            return rt;
        }

        void Info(string msg)
        {
            Toast(msg, ToastKind.Info, 2.6f);
        }

        void ApplyPpeFit()
        {
            if (ppeHelmetRt == null) return;
            Vector2 c = RigPt(HelmetCx, HelmetCy - (1f - ppeFit) * 20f);
            ppeHelmetRt.anchoredPosition = new Vector2(c.x, -c.y);
            float s = 1.10f - 0.10f * ppeFit;
            ppeHelmetRt.localScale = new Vector3(s, s, 1f);
            if (ppeKnobRt != null)
            {
                Vector2 k = RigPt(KnobCx, KnobCy - (1f - ppeFit) * 20f);
                ppeKnobRt.anchoredPosition = new Vector2(k.x, -k.y);
                ppeKnobImg.rectTransform.localEulerAngles = new Vector3(0f, 0f, -ppeFit * 540f);
            }
            if (ppeNeedleRt != null)
                ppeNeedleRt.anchoredPosition = new Vector2(30f + 480f * ppeFit, -85f);
            if (ppeGaugeText != null)
            {
                bool ok = ppeFit >= FitLo && ppeFit <= FitHi;
                ppeGaugeText.text = ppeFitOk ? "帽箍大小合适 ✓" : ok ? "就在这里！松手确认" : ppeFit < FitLo ? "太松：帽子会掉，往上转" : "太紧：夹得头疼，往回转一点";
                ppeGaugeText.color = ppeFitOk || ok ? Good : Warn;
            }
        }

        void PpeFitRelease()
        {
            Sfx(SfxKind.Tick, 0.6f);
            if (ppeFit >= FitLo && ppeFit <= FitHi) PpeFitDone();
            else
            {
                ScoreBad(ppeFit < FitLo ? "还是太松，安全帽一低头就会掉" : "太紧了，戴久了头疼");
                GuideTo(ppeKnobRt);
            }
        }

        void PpeKnobTap()
        {
            if (ppeFitOk) return;
            // 点一下 = 往合适的方向拧一格（只会更靠近合适区，不会卡死）
            ppeFit = ppeFit < FitLo ? Mathf.Min(ppeFit + 0.12f, (FitLo + FitHi) * 0.5f) : Mathf.Max(ppeFit - 0.12f, (FitLo + FitHi) * 0.5f);
            Sfx(SfxKind.Tick, 0.8f, 1f + ppeFit * 0.3f);
            ApplyPpeFit();
            if (ppeFit >= FitLo && ppeFit <= FitHi) PpeFitDone();
        }

        void PpeFitDone()
        {
            ppeFitOk = true;
            ScoreGood();
            Sfx(SfxKind.Clack, 0.6f);
            Burst(ppeKnobRt);
            FloatText(PageOf(ppeKnobRt).x, PageOf(ppeKnobRt).y - 40f, "咔哒", Good);
            Toast("帽箍调到合适大小 ✓ 下颚带扣好就能开工", ToastKind.Good);
            RefreshPpe();
        }

        void RefreshPpe()
        {
            for (int i = 0; i < 3; i++)
            {
                bool done = i == 0 ? ppeFitOk : i == 1 ? ppeGlovesOn : ppeShoesOn;
                ppeChecks[i].color = done ? Good : Hex("#2A3B4F");
                var lbl = stageLayer.Find("检查项" + i);
                if (lbl != null)
                {
                    var t = lbl.GetComponent<Text>();
                    t.color = done ? Ink : Muted;
                    t.text = (done ? "✓ " : "") + PpeItemNames[i];
                }
            }
            string task = null;
            Transform guide = null;
            if (!ppeHelmetOn) { task = "把「安全帽」拖到人物头上"; guide = ppeCards["helmet"]; }
            else if (!ppeFitOk) { task = "转动后脑的帽箍旋钮：把松紧指针停进绿色「合适」区"; guide = ppeKnobRt; }
            else if (!ppeGlovesOn) { task = "把「绝缘手套」拖到人物手上"; guide = ppeCards["gloves"]; }
            else if (!ppeShoesOn) { task = "把「绝缘鞋」拖到人物脚上（运动鞋不绝缘）"; guide = ppeCards["shoes"]; }
            if (task != null) { SetTask(task); GuideTo(guide); return; }
            GuideOff();
            SetTask("劳保用品穿戴齐全 ✓");
            if (!ppeDone)
            {
                ppeDone = true;
                NextStageLater(1.1f);
            }
        }

        IEnumerator Delayed(float seconds, Action action)
        {
            yield return new WaitForSecondsRealtime(seconds);
            action();
        }
    }
}
