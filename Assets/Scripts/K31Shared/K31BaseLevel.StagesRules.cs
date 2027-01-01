using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace K31Shared
{
    public abstract partial class K31BaseLevel
    {
        // ============================================================ 阶段 4：倒闸操作执行监护复诵制度（两个工人对话）

        protected static readonly string[] RuleStepText = { "退出 410 电容器组。", "拉开 211 出线开关。" };
        protected static readonly string[] RulePhaseNames = { "唱票", "复诵", "确认", "执行" };
        protected RectTransform[] ruleCardRects;

        protected RectTransform DrawWorkerFigure(Transform p, string name, float x, float y, float s, bool flip)
        {
            var root = At(p, name, x, y, 229f * s, 1018f * s);
            if (flip)
            {
                root.anchoredPosition = new Vector2(x + 229f * s, -y);
                root.localScale = new Vector3(-1f, 1f, 1f);
            }
            // 后层：远侧腿、躯干、远侧臂、头
            Pic(root, "legFar", "WorkshopVisual/legFar", 0f * s, 385f * s, 112f * s, 564f * s);
            Pic(root, "torso", "WorkshopVisual/torso", 30f * s, 117f * s, 159f * s, 350f * s);
            Pic(root, "armFar", "WorkshopVisual/armFar", 18f * s, 287f * s, 44f * s, 263f * s);
            Pic(root, "head", "WorkshopVisual/head", 37f * s, 0f * s, 131f * s, 158f * s);
            // 前层：近侧腿、近侧臂
            Pic(root, "legNear", "WorkshopVisual/legNear", 12f * s, 397f * s, 166f * s, 581f * s);
            Pic(root, "armNear", "WorkshopVisual/armNear", 50f * s, 161f * s, 139f * s, 393f * s);
            // 安全帽（已通过互检）
            var helmet = AtC(root, "安全帽", 104f * s, 33f * s, 156f * s, 127f * s);
            Pic(helmet, "图", "ClimbPole/helmet_electric", 0f, 0f, 156f * s, 127f * s);
            return root;
        }

        protected RectTransform RuleBubble(float x, float y, float w, float h, bool active, string role, string line, string hint, Action onClick)
        {
            var box = PanelBox(stageLayer, "对话气泡", x, y, w, h, active ? Accent : Panel);
            if (active)
            {
                box.raycastTarget = true;
                HookButton(box, onClick);
            }
            Color headCol = active ? new Color(1f, 1f, 1f, 0.92f) : Muted;
            Color lineCol = active ? Color.white : Ink;
            Label(box.transform, "角色", role, 22f, 12f, w - 44f, 32f, 21, headCol, TextAnchor.MiddleLeft, true);
            Label(box.transform, "台词", line, 22f, 46f, w - 44f, h - 96f, 30, lineCol, TextAnchor.MiddleLeft, true, true);
            if (active && !string.IsNullOrEmpty(hint))
            {
                RoundBox(box.transform, "点击提示", 22f, h - 46f, w - 44f, 34f, new Color(1f, 1f, 1f, 0.22f), 8f);
                Label(box.transform, "提示字", hint, 22f, h - 46f, w - 44f, 34f, 19, Color.white, TextAnchor.MiddleCenter, true);
            }
            return box.rectTransform;
        }

        protected void BuildRules()
        {
            ruleCardRects = new RectTransform[4];
            string[] ruleItems = RuleStepTexts;
            int ruleTotal = ruleItems.Length * 4;
            bool done = ruleStep >= ruleTotal;
            int phase = ruleStep % 4;
            int round = ruleStep / 4;
            string item = ruleItems[Mathf.Min(round, ruleItems.Length - 1)];
            string quote = "“" + item + "”";
            bool leftActive = !done && (phase == 0 || phase == 2);
            bool rightActive = !done && (phase == 1 || phase == 3);

            // 顶部：制度 + 当前操作
            var intro = PanelBox(stageLayer, "制度卡", 60f, ContentY + 12f, 1800f, 84f, Panel);
            Label(intro.transform, "制度标题", "监护复诵制度", 24f, 8f, 400f, 34f, 24, Ink, TextAnchor.MiddleLeft, true);
            Label(intro.transform, "制度正文", "两个工人一问一答：唱票 → 复诵 → 确认 → 执行 · 一次一项", 24f, 44f, 1740f, 34f, 20, Muted, TextAnchor.MiddleLeft);

            var cur = PanelBox(stageLayer, "当前操作", 60f, ContentY + 106f, 1800f, 100f, PanelHi);
            Label(cur.transform, "当前标题",
                done ? "监护复诵完成 ✓" : "第 " + (round + 1) + " 项 · " + (ruleStep + 1) + "/" + ruleTotal + " · 当前：" + RulePhaseNames[phase],
                20f, 8f, 1000f, 30f, 19, done ? Good : AccentLight, TextAnchor.MiddleLeft, true);
            Label(cur.transform, "当前内容", done ? "下一阶段：现场 " + StepTexts.Length + " 步倒闸操作" : item,
                20f, 40f, 1760f, 54f, 32, Ink, TextAnchor.MiddleLeft, true);

            // 两个工人（左：监护人，右：操作人）
            DrawWorkerFigure(stageLayer, "监护人工人", 36f, ContentY + 220f, 0.56f, true);
            DrawWorkerFigure(stageLayer, "操作人工人", 1756f, ContentY + 220f, 0.56f, false);
            Label(stageLayer, "监护人名牌", "监护人 · 李工", 6f, ContentY + 786f, 188f, 28f, 20, Ink, TextAnchor.MiddleCenter, true);
            Label(stageLayer, "操作人名牌", "操作人 · 张工", 1726f, ContentY + 786f, 188f, 28f, 20, Ink, TextAnchor.MiddleCenter, true);

            // 对话气泡
            string leftText, rightText, leftRole, rightRole;
            if (done)
            {
                leftRole = "监护人 · 李工";
                rightRole = "操作人 · 张工";
                leftText = "流程规范，下一项。";
                rightText = "本项操作完毕 ✓";
            }
            else if (phase == 0)
            {
                leftRole = "监护人 · 李工 · 唱票"; rightRole = "操作人 · 张工";
                leftText = quote; rightText = "……";
            }
            else if (phase == 1)
            {
                leftRole = "监护人 · 李工 · 唱票"; rightRole = "操作人 · 张工 · 复诵";
                leftText = quote; rightText = quote;
            }
            else if (phase == 2)
            {
                leftRole = "监护人 · 李工 · 确认"; rightRole = "操作人 · 张工 · 复诵";
                leftText = "对，可以执行。"; rightText = quote;
            }
            else
            {
                leftRole = "监护人 · 李工 · 确认"; rightRole = "操作人 · 张工 · 执行";
                leftText = "对，可以执行。"; rightText = "操作完毕，已回报 ✓";
            }

            var leftRt = RuleBubble(200f, ContentY + 250f, 620f, 200f, leftActive, leftRole, leftText,
                phase == 0 ? "点击监护人：唱票" : "点击监护人：确认", () => OnClickRuleCard(phase));
            var rightRt = RuleBubble(1100f, ContentY + 450f, 620f, 200f, rightActive, rightRole, rightText,
                phase == 1 ? "点击操作人：复诵" : "点击操作人：执行", () => OnClickRuleCard(phase));
            ruleCardRects[0] = leftRt;
            ruleCardRects[2] = leftRt;
            ruleCardRects[1] = rightRt;
            ruleCardRects[3] = rightRt;

            // 底部：四步进度 / 完成按钮
            if (done)
            {
                var btn = TextButton(stageLayer, "下一步", "K3201/ui_next", "下一步 →", 660f, ContentY + 676f, 600f, 72f, Good, () =>
                {
                    ScoreGood();
                    NextStageLater(0.5f);
                });
                SetTask("监护复诵完成 ✓");
                GuideTo(btn.rectTransform, 12f);
            }
            else
            {
                for (int i = 0; i < 4; i++)
                {
                    float x = 660f + i * 152f;
                    bool isCur = i == phase;
                    bool passed = i < phase || round > 0;
                    var pill = RoundBox(stageLayer, "环节" + i, x, ContentY + 676f, 142f, 52f, isCur ? Accent : passed ? Hex("#1E5A3C") : Hex("#1B3350"), 10f);
                    Label(pill.transform, "字", (i + 1) + " " + RulePhaseNames[i], 0f, 0f, 142f, 52f, 20, isCur ? Color.white : passed ? Ink : Muted, TextAnchor.MiddleCenter, isCur || passed, true);
                }
                Label(stageLayer, "进度", ruleStep + " / " + ruleTotal, 660f, ContentY + 738f, 600f, 28f, 19, Warn, TextAnchor.MiddleCenter, true);
                SetTask("当前：" + RulePhaseNames[phase] + "（" + (leftActive ? "监护人 李工" : "操作人 张工") + "）— 点击对方气泡");
                GuideTo(ruleCardRects[phase], 14f);
            }
        }

        protected void OnClickRuleCard(int idx)
        {
            int ruleTotal = RuleStepTexts.Length * 4;
            if (ruleStep >= ruleTotal) return;
            int phase = ruleStep % 4;
            if (idx != phase)
            {
                ScoreBad("顺序错：唱票 → 复诵 → 确认 → 执行");
                Shake(ruleCardRects[idx]);
                return;
            }
            ruleStep++;
            ScoreGood();
            Sfx(SfxKind.Tick, 0.7f);
            if (ruleStep >= ruleTotal)
            {
                Sfx(SfxKind.Win, 0.5f);
                Toast("监护复诵完成 ✓", ToastKind.Good, 1.6f);
            }
            RefreshStage();
        }
    }
}
