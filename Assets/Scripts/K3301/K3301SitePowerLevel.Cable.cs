using System;
using ClimbPole;
using UnityEngine;
using K31Shared;
using UnityEngine.UI;

namespace K3301
{
    public partial class K3301SitePowerLevel
    {
        // ------------------------------------------------------------ 阶段 4：敷设电缆
        // 五条回路：总箱→分箱（五芯）、分箱→照明箱（三芯）、分箱→动力箱（四芯）、照明箱→灯（三芯）、动力箱→电机（四芯）。
        // 用属性而不是 static readonly 字段：静态字段的初始化顺序跨文件不确定，直接引用 WireL1 等可能拿到透明色
        static Color[][] CableCoreColors
        {
            get
            {
                return new[]
                {
                    new[] { WireL1, WireL2, WireL3, WireN, WirePE },
                    new[] { WireL1, WireL2, WireL3, WirePE },
                    new[] { WireL3, WireN, WirePE },
                };
            }
        }
        static readonly string[] CableTypeNames = { "五芯电缆 YC-5×6", "四芯电缆 YC-4×4", "三芯电缆 YC-3×4" };
        static readonly string[] CableTypeDesc = { "三火一零一地", "三火一地", "一火一零一地" };
        static readonly string[] RunNames =
        {
            "总配电箱 → 分配电箱", "分配电箱 → 照明开关箱", "分配电箱 → 动力开关箱", "照明开关箱 → 照明灯", "动力开关箱 → 三相电动机"
        };
        static readonly int[] RunType = { 0, 2, 1, 2, 1 };

        int cableRun;
        readonly bool[] cableLaid = new bool[5];
        float cableAnim = 1f;
        bool cableBusy, cableDone;
        readonly RectTransform[] cableCoils = new RectTransform[3];
        RectTransform cableCardRt;
        Text cableCardTitle, cableCardBody;
        RectTransform outlineA, outlineB;

        /// <summary>总览布局（选电缆、送电、收工阶段共用）。</summary>
        /// <summary>
        /// 全场总览：三级箱上下叠放，箱间留 84px 走线槽。默认 0.8 倍、上沿 236（顶部线槽让开任务条、底部给电缆线槽留位置）；
        /// 敷设阶段用 0.86 倍、上沿 186（不画导线，底部要放电缆盘架）。
        /// </summary>
        void BuildOverview(float k = 0.8f, float top = 236f)
        {
            const float gap = 84f;
            boardK = k;
            float total = (476f + 596f + 436f + 236f) * k + gap * 3f;
            float x1 = 30f + (1860f - total) * 0.5f, x2 = x1 + 476f * k + gap, x3 = x2 + 596f * k + gap, x4 = x3 + 436f * k + gap;
            float low = top + 366f * k + 12f;
            PlaceBox(BoxKind.Z, x1, top, k);
            PlaceBox(BoxKind.F, x2, top + 10f, k);
            PlaceBox(BoxKind.L, x3, top, k);
            PlaceBox(BoxKind.D, x3, low, k);
            PlaceBox(BoxKind.Lamp, x4, top, k);
            PlaceBox(BoxKind.Motor, x4, low, k);
            // 没送电时灯灭、电机停（送电阶段再由 RefreshPower 点亮）
            var glow = FindInBox(BoxKind.Lamp, "灯光");
            if (glow != null) glow.color = new Color(1f, 0.9f, 0.5f, 0f);
            var bulb = FindInBox(BoxKind.Lamp, "灯泡");
            if (bulb != null) bulb.color = new Color(0.62f, 0.6f, 0.56f);
            var motor = FindInBox(BoxKind.Motor, "电机");
            if (motor != null) motor.color = new Color(0.7f, 0.72f, 0.74f);
        }

        void EnterCable()
        {
            cableRun = 0;
            for (int i = 0; i < cableLaid.Length; i++) cableLaid[i] = false;
            cableAnim = 1f;
            cableBusy = false;
            cableDone = false;
        }

        void BuildCable()
        {
            BeginBoard();
            BuildOverview(0.86f, 186f);
            EndBoard();
            for (int r = 0; r < 5; r++)
            {
                cableLaid[r] = r < cableRun;
                if (cableLaid[r]) DrawCable(r, 1f);
            }

            // 底部电缆盘架
            PanelBox(stageLayer, "电缆盘架", 30f, 862f, PageW - 60f, 128f, Panel);
            Label(stageLayer, "架标题", "电缆盘架", 54f, 872f, 200f, 30f, 20, Ink, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < 3; i++) cableCoils[i] = BuildCableCoil(stageLayer, 150f + i * 250f, 938f, i);
            cableCardRt = PanelBox(stageLayer, "回路卡", 860f, 872f, PageW - 60f - 830f, 108f, PanelHi).rectTransform;
            cableCardTitle = Label(cableCardRt, "卡标题", "", 24f, 8f, 980f, 40f, 23, Ink, TextAnchor.MiddleLeft, true);
            cableCardBody = Label(cableCardRt, "卡正文", "", 24f, 50f, 980f, 50f, 20, Muted, TextAnchor.MiddleLeft);

            outlineA = BoxOutline(FindBox(RunFrom[0]), Warn);
            outlineB = BoxOutline(FindBox(RunTo[0]), Warn);
            RefreshCableCard();
        }

        RectTransform BuildCableCoil(Transform parent, float cx, float cy, int type)
        {
            var rt = AtC(parent, "电缆盘" + type, cx, cy, 190f, 116f);
            var hit = ImageOf(AtC(rt, "点击区", 95f, 58f, 190f, 116f), spRect, new Color(1f, 1f, 1f, 0.001f));
            float ringX = 50f, ringY = 56f;
            // 电缆盘：浅色法兰外缘 + 深色缆绕组，绕组上露出所含线芯的颜色
            ImageOf(AtC(rt, "盘缘", ringX, ringY, 104f, 104f), SpriteFactory.Ring(128, 16, Hex("#AEB6BF")), Color.white);
            ImageOf(AtC(rt, "盘", ringX, ringY, 104f, 104f), SpriteFactory.Ring(128, 40, Hex("#2A3036")), Color.white);
            ImageOf(AtC(rt, "盘光", ringX, ringY, 104f, 104f), SpriteFactory.Ring(128, 5, Hex("#4A535D")), Color.white);
            ImageOf(AtC(rt, "盘芯", ringX, ringY, 40f, 40f), spCircle, Hex("#0F1419"));
            Color[] cores = CableCoreColors[type];
            for (int i = 0; i < cores.Length; i++)
            {
                float a = -Mathf.PI * 0.5f + i * Mathf.PI * 2f / cores.Length;
                CircleBox(rt, "芯" + i, ringX + Mathf.Cos(a) * 32f, ringY + Mathf.Sin(a) * 32f, 15f, cores[i]);
            }
            var name = Label(rt, "名", CableTypeNames[type], 100f, 26f, 90f, 30f, 18, Ink, TextAnchor.MiddleLeft, true);
            var desc = Label(rt, "说明", CableTypeDesc[type], 100f, 58f, 90f, 26f, 16, Muted, TextAnchor.MiddleLeft);
            int captured = type;
            Draggable(hit,
                onEnd: p =>
                {
                    // 拖到回路两端任一箱体上也算选中
                    var a = FindBox(RunFrom[cableRun]);
                    var b = FindBox(RunTo[cableRun]);
                    if (a != null && InRect(p, a.x, a.y, a.w, a.h)) ChooseCable(captured);
                    else if (b != null && InRect(p, b.x, b.y, b.w, b.h)) ChooseCable(captured);
                    else if (cableBusy || cableDone) { }
                    else Info("把电缆盘拖到高亮的箱体上，或直接点电缆盘");
                },
                onClick: p => ChooseCable(captured));
            return rt;
        }

        /// <summary>箱体外围的呼吸描边（当前回路的两端）。</summary>
        RectTransform BoxOutline(BoxView bv, Color col)
        {
            if (bv == null) return null;
            var rt = AtC(stageLayer, "回路边框", bv.x + bv.w * 0.5f, bv.y + bv.h * 0.5f, bv.w + 26f, bv.h + 26f);
            var img = ImageOf(rt, SpriteFactory.RoundedSlice(20, new Color(0f, 0f, 0f, 0f), col, 5f), col);
            img.type = Image.Type.Sliced;
            img.transform.SetAsFirstSibling();
            return rt;
        }

        void RefreshCableCard()
        {
            if (cableCardTitle == null) return;
            if (cableRun >= 5)
            {
                cableCardTitle.text = "5 条回路电缆全部敷设完毕 ✓";
                cableCardBody.text = "三级配电：总配电箱 → 分配电箱 → 开关箱，N 线与 PE 线全程分开。";
                return;
            }
            cableCardTitle.text = "第 " + (cableRun + 1) + " 条回路：" + RunNames[cableRun];
            string cores = RunType[cableRun] == 0 ? "三火 + 一零 + 一地" : RunType[cableRun] == 1 ? "三火 + 一地（动力箱不接零线）" : "一火 + 一零 + 一地";
            cableCardBody.text = "需要 " + cores + " · 选 " + CableTypeNames[RunType[cableRun]] + "，点电缆盘或把它拖到高亮的箱体上";
            SetTask("敷设第 " + (cableRun + 1) + " / 5 条回路：" + RunNames[cableRun] + "（" + cores + "）");
            if (outlineA != null) outlineA.gameObject.SetActive(true);
            if (outlineB != null) outlineB.gameObject.SetActive(true);
        }

        void MoveOutline(RectTransform rt, BoxKind kind)
        {
            var bv = FindBox(kind);
            if (rt == null || bv == null) return;
            rt.anchoredPosition = new Vector2(bv.x + bv.w * 0.5f, -(bv.y + bv.h * 0.5f));
            rt.sizeDelta = new Vector2(bv.w + 26f, bv.h + 26f);
        }

        void ChooseCable(int type)
        {
            if (cableBusy || cableDone || cableRun >= 5) return;
            if (type != RunType[cableRun])
            {
                ScoreBad(RunNeedHint(cableRun) + "，应该选" + CableTypeNames[RunType[cableRun]]);
                if (cableCoils[type] != null) Shake(cableCoils[type]);
                return;
            }
            cableBusy = true;
            Sfx(SfxKind.Whoosh, 1f);
            if (cableCoils[type] != null) Pop(cableCoils[type], 0.18f);
            int run = cableRun;
            cableAnim = 0f;
            StartCoroutine(CableLayRoutine(run, () =>
            {
                cableLaid[run] = true;
                ScoreGood();
                Sfx(SfxKind.Clack, 0.6f);
                BoxView a = FindBox(RunFrom[run]), b = FindBox(RunTo[run]);
                if (a != null) { var r = FindBox(RunFrom[run]); Pop(r.rt, 0.05f); BurstAt(r.x + r.w * 0.5f, r.y + r.h - 10f, 0); }
                if (b != null) BurstAt(b.x + b.w * 0.5f, b.y + b.h - 10f, 0);
                cableRun++;
                cableBusy = false;
                if (cableRun >= 5)
                {
                    cableDone = true;
                    if (outlineA != null) outlineA.gameObject.SetActive(false);
                    if (outlineB != null) outlineB.gameObject.SetActive(false);
                    GuideOff();
                    RefreshCableCard();
                    Confetti(false);
                    Toast("5 条回路电缆敷设完毕：五芯进分箱、三芯供照明、四芯供动力", ToastKind.Good, 3.5f);
                    NextStageLater(1.5f);
                }
                else
                {
                    MoveOutline(outlineA, RunFrom[cableRun]);
                    MoveOutline(outlineB, RunTo[cableRun]);
                    RefreshCableCard();
                }
            }));
        }

        static string RunNeedHint(int run)
        {
            switch (run)
            {
                case 0: return "总箱到分箱要三火一零一地";
                case 1: return "照明回路是一火一零一地";
                case 2: return "动力箱是三相动力，三火一地";
                case 3: return "照明灯是一火一零一地";
                default: return "三相电动机是三火一地";
            }
        }

        System.Collections.IEnumerator CableLayRoutine(int run, Action onDone)
        {
            int serial = boardSerial;
            while (cableAnim < 1f && boardSerial == serial)
            {
                cableAnim = Mathf.Min(1f, cableAnim + Time.unscaledDeltaTime * 1.6f);
                DrawCable(run, cableAnim);
                yield return null;
            }
            // 敷设途中界面被重建（重玩 / 跳阶段）：不再收尾，标志由 EnterCable 复位
            if (boardSerial != serial) yield break;
            DrawCable(run, 1f);
            onDone();
        }

        void TickCable(float dt)
        {
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.012f;
            if (outlineA != null && outlineA.gameObject.activeSelf) outlineA.localScale = new Vector3(pulse, pulse, 1f);
            if (outlineB != null && outlineB.gameObject.activeSelf) outlineB.localScale = new Vector3(2f - pulse, 2f - pulse, 1f);

        }
    }
}
