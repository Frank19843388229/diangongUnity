using System.Collections.Generic;
using UnityEngine;
using K31Shared;
using UnityEngine.UI;

namespace K3301
{
    public partial class K3301SitePowerLevel
    {
        // ------------------------------------------------------------ 阶段 8：停电收工
        // 按与敷设相反的顺序收回电缆（先末级）→ 工器具清点装车 → 结算
        enum FinishStep { Reel, Tools, Done }

        static readonly int[] ReelOrder = { 4, 3, 2, 1, 0 };
        static readonly string[] ReelNames = { "电动机电缆", "照明灯电缆", "动力开关箱进线", "照明开关箱进线", "总箱到分箱的主电缆" };
        static readonly string[] Recap =
        {
            "三级配电：总配电箱 → 分配电箱 → 开关箱，一机一闸一漏一箱",
            "两级保护：总箱和开关箱各设漏电保护器，N 线与 PE 线全程分开",
            "送电先上级后下级，停电顺序相反；作业前挂「禁止合闸」牌",
        };

        FinishStep fStep;
        int reelIdx;
        bool reeling, packing;
        readonly List<RectTransform> reelLabels = new List<RectTransform>();
        readonly List<Image> reelChecks = new List<Image>();
        readonly List<RectTransform> toolCards = new List<RectTransform>();
        RectTransform toolBoxRt;
        Text finishHint;
        int stars;

        void EnterFinish()
        {
            fStep = FinishStep.Reel;
            reelIdx = 0;
            reeling = false;
            packing = false;
            SetMotorRunning(false);
            ClearCableDots();
        }

        void BuildFinish()
        {
            if (fStep == FinishStep.Done)
            {
                BuildResult();
                return;
            }
            BeginBoard();
            BuildOverview();
            EndBoard();
            reelLabels.Clear();
            for (int r = 0; r < 5; r++)
            {
                if (cableProgress[r] <= 0.01f) continue;
                DrawCable(r, 1f);
                var lab = cableLabelRts[r];
                if (lab == null) continue;
                var img = lab.GetComponent<Image>();
                img.raycastTarget = true;
                int run = r;
                HookButton(img, () => ReelCable(run));
                reelLabels.Add(lab);
            }

            // 底部：拆除清单 / 工器具
            PanelBox(stageLayer, "收工栏", 30f, 866f, PageW - 60f, 126f, Panel);
            reelChecks.Clear();
            if (fStep == FinishStep.Reel)
            {
                Label(stageLayer, "清单标题", "停电完毕 · 按与敷设相反的顺序点电缆牌收线", 44f, 872f, 900f, 30f, 19, Muted, TextAnchor.MiddleLeft);
                for (int i = 0; i < ReelOrder.Length; i++)
                {
                    float x = 44f + i * 270f;
                    bool gone = cableProgress[ReelOrder[i]] <= 0.01f;
                    bool next = !gone && i == reelIdx;
                    var chip = RoundBox(stageLayer, "拆除" + i, x, 906f, 256f, 70f, gone ? Hex("#1E5A3C") : next ? Accent : PanelHi, 12f);
                    Label(chip.transform, "名", ReelNames[ReelOrder[i]], 12f, 6f, 232f, 34f, 19, gone ? Color.white : Ink, TextAnchor.MiddleCenter, true);
                    Label(chip.transform, "序", gone ? "已收回 ✓" : next ? "点对应的电缆牌" : "待拆", 12f, 38f, 232f, 26f, 15, gone ? Color.white : Muted, TextAnchor.MiddleCenter);
                    var ck = ImageOf(AtC(chip.transform, "勾", 236f, 14f, 16f, 16f), spCircle, gone ? Good : Hex("#2C4663"));
                    reelChecks.Add(ck);
                }
                finishHint = null;
                SetTask("拆除临时用电线路：从最末级开始，点到电缆牌就把线收回来");
                int nextIdx = -1;
                for (int i = 0; i < ReelOrder.Length; i++) if (cableProgress[ReelOrder[i]] > 0.01f) { nextIdx = ReelOrder[i]; break; }
                GuideTo(nextIdx >= 0 && cableLabelRts[nextIdx] != null ? cableLabelRts[nextIdx] : null, 12f);
                TintReelLabels();
            }
            else
            {
                Label(stageLayer, "清单标题", "线路已全部拆除 · 清点工器具，装车撤离", 44f, 872f, 900f, 30f, 19, Muted, TextAnchor.MiddleLeft);
                toolCards.Clear();
                for (int i = 0; i < NeedToolCount; i++)
                {
                    var def = ToolDef(ToolTable[i, 0]);
                    // 8 样工具要排在左侧 1320 的工具箱之前：卡宽 152、间距 156
                    float x = 44f + i * 156f;
                    var card = RoundBox(stageLayer, "工具" + i, x, 904f, 152f, 76f, PanelHi, 12f);
                    RoundBox(card.transform, "底图", 6f, 14f, 48f, 48f, Hex("#E8EDF2"), 8f);
                    if (def.sprites.Length == 1) Pic(card.transform, "图", def.sprites[0], 8f, 16f, 44f, 44f);
                    else
                    {
                        Pic(card.transform, "图0", def.sprites[0], 8f, 18f, 44f, 19f);
                        Pic(card.transform, "图1", def.sprites[1], 8f, 40f, 44f, 19f);
                    }
                    Label(card.transform, "名", def.name, 56f, 0f, 92f, 76f, 12, Ink, TextAnchor.MiddleLeft, true);
                    toolCards.Add(card.rectTransform);
                }
                var box = Pic(stageLayer, "工具箱", "K3201/equip_toolbox", 1320f, 880f, 100f, 100f);
                toolBoxRt = box.rectTransform;
                var btn = TextButton(stageLayer, "装箱", "K3201/equip_toolbox", "清点齐全 · 装车", 1440f, 906f, 426f, 70f, Accent, () => PackTools());
                SetTask("清点工器具：" + NeedToolCount + " 样一样不少，装车撤离");
                GuideTo(btn.rectTransform, 8f);
            }
        }

        /// <summary>还没拆的电缆里，轮到的那块电缆牌高亮。</summary>
        void TintReelLabels()
        {
            for (int i = 0; i < reelLabels.Count; i++)
            {
                var lab = reelLabels[i];
                if (lab == null) continue;
                int run = int.Parse(lab.name.Substring(3));
                lab.GetComponent<Image>().color = run == ReelOrder[Mathf.Min(reelIdx, ReelOrder.Length - 1)] ? Accent : Hex("#0F1721");
                lab.SetAsLastSibling();
            }
        }

        void ReelCable(int run)
        {
            if (fStep != FinishStep.Reel || reeling) return;
            if (run != ReelOrder[reelIdx])
            {
                ScoreBad("拆除顺序与敷设时相反：从最末级开始，先拆 " + ReelNames[ReelOrder[reelIdx]]);
                if (cableLabelRts[run] != null) Shake(cableLabelRts[run]);
                return;
            }
            reeling = true;
            ScoreGood();
            Sfx(SfxKind.Whoosh, 0.9f, 1.1f);
            int serial = boardSerial;
            StartCoroutine(ReelRoutine(run, serial, () =>
            {
                reeling = false;
                reelIdx++;
                if (reelIdx >= ReelOrder.Length)
                {
                    Sfx(SfxKind.Clack, 0.8f);
                    Toast("5 条电缆全部收回 ✓ 最后清点工器具", ToastKind.Good, 2.8f);
                    fStep = FinishStep.Tools;
                    RefreshStage();
                }
                else
                {
                    GuideTo(cableLabelRts[ReelOrder[reelIdx]] != null ? cableLabelRts[ReelOrder[reelIdx]] : null, 12f);
                    TintReelLabels();
                    RefreshStage();
                }
            }));
        }

        System.Collections.IEnumerator ReelRoutine(int run, int serial, System.Action onDone)
        {
            float p = 1f;
            while (p > 0f && boardSerial == serial)
            {
                p = Mathf.Max(0f, p - Time.unscaledDeltaTime * 2.4f);
                DrawCable(run, p);
                yield return null;
            }
            if (boardSerial != serial) yield break;
            DrawCable(run, 0f);
            onDone();
        }

        void PackTools()
        {
            if (fStep != FinishStep.Tools || packing) return;
            packing = true;
            ScoreGood();
            int n = toolCards.Count;
            for (int i = 0; i < n; i++)
            {
                var rt = toolCards[i];
                int k = i;
                StartCoroutine(Delayed(0.1f + i * 0.12f, () =>
                {
                    if (rt == null || toolBoxRt == null) return;
                    Vector2 from = rt.anchoredPosition + new Vector2(84f, -38f);
                    Vector2 to = toolBoxRt.anchoredPosition + new Vector2(50f, -50f);
                    Sfx(SfxKind.Pop, 0.5f, 0.9f + i * 0.05f);
                    Tween(0.38f, v =>
                    {
                        if (rt == null) return;
                        rt.anchoredPosition = Vector2.Lerp(from, to, v) - new Vector2(84f, -38f);
                        float s = 1f - v * 0.75f;
                        rt.localScale = new Vector3(s, s, 1f);
                    }, () => { if (rt != null) rt.gameObject.SetActive(false); if (k == n - 1) { Pop(toolBoxRt, 0.14f); Sfx(SfxKind.Clack, 0.8f); } });
                }));
            }
            StartCoroutine(Delayed(0.1f + n * 0.12f + 0.6f, () =>
            {
                packing = false;
                fStep = FinishStep.Done;
                stars = mistakes == 0 ? 3 : mistakes <= 3 ? 2 : 1;
                finished = true;
                Sfx(SfxKind.Win, 0.9f);
                Confetti(true);
                SetMotorRunning(false);
                RefreshStage();
            }));
        }

        void BuildResult()
        {
            var dim = ImageOf(Stretch(stageLayer, "结算遮罩"), spRect, new Color(0.02f, 0.05f, 0.09f, 0.72f));
            dim.raycastTarget = true;
            var card = PanelBox(stageLayer, "结算卡", 480f, 196f, 960f, 690f, Hex("#132337"));
            var deco = ImageOf(At(card.transform, "顶条", 0f, 0f, 960f, 12f), spHazard, Color.white);
            deco.type = Image.Type.Tiled;
            Label(card.transform, "标题", "K33-01 完成！", 0f, 30f, 960f, 70f, 48, Warn, TextAnchor.MiddleCenter, true);
            Label(card.transform, "副标题", "施工现场临时用电搭设 · 全流程走通", 0f, 100f, 960f, 36f, 23, Muted, TextAnchor.MiddleCenter);

            // 星级
            for (int i = 0; i < 3; i++)
            {
                var star = Label(card.transform, "星" + i, "★", 480f - 150f + i * 100f - 40f, 146f, 80f, 80f, 64, i < stars ? Warn : Hex("#2C4663"), TextAnchor.MiddleCenter, true);
                if (i < stars) Pop(star.rectTransform, 0.1f);
            }

            // 数据
            string[] names = { "用时", "失误", "最高连击" };
            string[] values = { FormatTime(levelTime), mistakes + " 次", comboBest + " 连击" };
            for (int i = 0; i < 3; i++)
            {
                float x = 60f + i * 300f;
                var cell = RoundBox(card.transform, "数据" + i, x, 250f, 280f, 110f, PanelHi, 16f);
                Label(cell.transform, "名", names[i], 0f, 8f, 280f, 32f, 19, Muted, TextAnchor.MiddleCenter);
                Label(cell.transform, "值", values[i], 0f, 40f, 280f, 60f, 34, Ink, TextAnchor.MiddleCenter, true);
            }

            // 要点回顾
            var recap = RoundBox(card.transform, "回顾", 60f, 384f, 840f, 150f, Hex("#0E1A2A"), 16f);
            Label(recap.transform, "回顾标题", "本关要点", 20f, 8f, 300f, 30f, 19, Warn, TextAnchor.MiddleLeft, true);
            string lines = "";
            for (int i = 0; i < Recap.Length; i++) lines += "· " + Recap[i] + "\n";
            Label(recap.transform, "回顾正文", lines, 20f, 40f, 800f, 106f, 19, Ink, TextAnchor.UpperLeft, false, true);

            TextButton(card.transform, "再玩一次", "K3201/ui_restart", "再玩一次", 110f, 566f, 360f, 80f, Accent, () => ResetLevel(true));
            TextButton(card.transform, "返回选关", "K3201/ui_exit", "返回选关", 490f, 566f, 360f, 80f, PanelHi, () => LevelExit.ToLevelSelect());
            GuideOff();
            SetTask("收工 ✓ 临时用电设施已拆除，工器具齐全");
        }

        static string FormatTime(float t)
        {
            int m = (int)(t / 60f), s = (int)(t % 60f);
            return (m < 10 ? "0" : "") + m + ":" + (s < 10 ? "0" : "") + s;
        }

        void TickFinish(float dt) { }

        public string DebugFinish()
        {
            return " fstep=" + fStep + " reel=" + reelIdx + "/5 packing=" + packing + " finished=" + finished;
        }

#if UNITY_EDITOR
        public string TestReel(int run) { ReelCable(run); return DebugFinish(); }
        public string TestPack() { PackTools(); return DebugFinish(); }
#endif
    }
}
