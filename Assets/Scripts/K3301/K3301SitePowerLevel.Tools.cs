using System.Collections.Generic;
using UnityEngine;
using K31Shared;
using UnityEngine.UI;

namespace K3301
{
    public partial class K3301SitePowerLevel
    {
        // ------------------------------------------------------------ 阶段 2：备齐工器具（传送带）
        // 要接住的 8 样：螺丝刀、尖嘴钳、剥线钳（配电箱接线用）、万用表、万用表笔线、兆欧表、兆欧表线、接地电阻测试仪（检测用）；其余是干扰项。
        // 前 NeedToolCount 行是需要的。
        sealed class BeltItem
        {
            public string id, name;
            public string[] sprites;
            public bool need, caught, rejected;
            public RectTransform rt;
        }

        // id、名称、贴图（最多两张）、是否需要
        static readonly string[,] ToolTable =
        {
            { "screwdriver", "螺丝刀", "K3301/tool_screwdriver", "" },
            { "pliers", "尖嘴钳", "PowerBox/pliers_a", "" },
            { "stripper", "剥线钳", "PowerBox/pliers_stripper", "" },
            { "multimeter", "万用表", "K3201/tool_multimeter", "" },
            { "mmLeads", "万用表笔线", "PowerBox/dmm_probe_red", "PowerBox/dmm_probe_black" },
            { "megger", "兆欧表", "K3201/tool_megger", "" },
            { "megLeads", "兆欧表线", "PowerBox/dmm_probe_red", "PowerBox/dmm_probe_black" },
            { "earth", "接地电阻测试仪", "K3301/tool_earth_tester", "" },
            { "ir", "红外测温仪", "K3201/tool_ir", "" },
            { "brush", "毛刷", "K3201/tool_brush", "" },
            { "wrench", "扳手", "K3201/tool_wrench", "" },
            { "knife", "美工刀", "K3201/tool_knife", "" },
            { "flash", "手电筒", "K3201/tool_flashlight", "" },
            { "pen", "验电笔", "K3201/tool_pen", "" },
            { "vacuum", "吸尘器", "K3201/tool_vacuum", "" },
        };
        const int NeedToolCount = 8;
        const float BeltY = 640f;          // 传送带上沿
        const float BeltRight = 2000f;     // 物件出现的位置

        readonly List<BeltItem> belt = new List<BeltItem>();
        readonly Queue<string> toolQueue = new Queue<string>();
        readonly HashSet<string> toolGot = new HashSet<string>();
        readonly Image[] toolChips = new Image[NeedToolCount];
        readonly RectTransform[] toolChipChecks = new RectTransform[NeedToolCount];
        readonly List<RectTransform> beltStripes = new List<RectTransform>();
        RectTransform toolboxRt;
        float toolSpawnTimer, beltOffset;
        bool toolsDone;

        static BeltItem ToolDef(string id)
        {
            for (int i = 0; i < ToolTable.GetLength(0); i++)
            {
                if (ToolTable[i, 0] != id) continue;
                var sprites = ToolTable[i, 3] != "" ? new[] { ToolTable[i, 2], ToolTable[i, 3] } : new[] { ToolTable[i, 2] };
                return new BeltItem { id = id, name = ToolTable[i, 1], sprites = sprites, need = i < NeedToolCount };
            }
            return null;
        }

        void EnterTools()
        {
            belt.Clear();
            toolQueue.Clear();
            toolGot.Clear();
            beltStripes.Clear();
            toolboxRt = null;
            toolSpawnTimer = 0.5f;
            beltOffset = 0f;
            toolsDone = false;
            // 需要的和干扰项交替上场，保证一直有东西可点
            var rng = new System.Random();
            for (int i = 0; i < NeedToolCount; i++)
            {
                toolQueue.Enqueue(ToolTable[i, 0]);
                toolQueue.Enqueue(ToolTable[NeedToolCount + rng.Next(ToolTable.GetLength(0) - NeedToolCount), 0]);
            }
        }

        void BuildTools()
        {
            // 清单
            for (int i = 0; i < NeedToolCount; i++)
            {
                var def = ToolDef(ToolTable[i, 0]);
                // 8 张清单卡排满一行（每张 224 宽）
                float x = 30f + i * 233f;
                var chip = PanelBox(stageLayer, "工具清单" + i, x, ContentY + 6f, 224f, 150f, Panel);
                RoundBox(chip.transform, "底图", 10f, 12f, 86f, 126f, Hex("#E8EDF2"), 12f);
                for (int s = 0; s < def.sprites.Length; s++)
                {
                    if (def.sprites.Length == 1) Pic(chip.transform, "图" + s, def.sprites[s], 12f, 14f, 82f, 122f);
                    else Pic(chip.transform, "图" + s, def.sprites[s], 4f, 42f + s * 40f, 98f, 44f);
                }
                var name = Label(chip.transform, "名", def.name, 100f, 12f, 118f, 126f, 16, Muted, TextAnchor.MiddleLeft, true);
                name.name = "名";
                var ck = AtC(chip.transform, "勾", 204f, 16f, 30f, 30f);
                ImageOf(ck, spCircle, Good);
                Pic(ck, "勾图", "K3201/ui_check", 4f, 4f, 22f, 22f).color = Color.white;
                ck.gameObject.SetActive(false);
                toolChips[i] = chip;
                toolChipChecks[i] = ck;
            }

            // 工具箱（左端）
            PanelBox(stageLayer, "工作台", 30f, 400f, 300f, 420f, Panel);
            var box = Pic(stageLayer, "工具箱", "K3201/equip_toolbox", 50f, 440f, 260f, 260f);
            toolboxRt = box.rectTransform;
            Label(stageLayer, "箱名", "工具箱", 30f, 716f, 300f, 36f, 22, Ink, TextAnchor.MiddleCenter, true);
            var got = Label(stageLayer, "已备", "0 / " + NeedToolCount, 30f, 756f, 300f, 36f, 22, Warn, TextAnchor.MiddleCenter, true);
            got.name = "已备";

            // 传送带
            var beltBg = RoundBox(stageLayer, "传送带", 350f, BeltY, PageW - 350f, 122f, Hex("#161D26"), 20f);
            beltStripes.Clear();
            for (int i = 0; i < 14; i++)
            {
                var st = RoundBox(beltBg.transform, "纹" + i, 0f, 10f, 46f, 14f, Hex("#2B3644"), 7f);
                beltStripes.Add(st.rectTransform);
                var st2 = RoundBox(beltBg.transform, "纹下" + i, 0f, 98f, 46f, 14f, Hex("#2B3644"), 7f);
                beltStripes.Add(st2.rectTransform);
            }
            var sp = Label(stageLayer, "速度", "传送带速度 ×1.0", 350f, BeltY + 132f, 420f, 30f, 19, Muted);
            sp.name = "速度";

            Label(stageLayer, "说明", "点一下需要的工具，把它接进工具箱 · 用不上的别接 · 接得越多传送带越快",
                30f, BeltY + 180f, PageW - 60f, 34f, 22, Ink, TextAnchor.MiddleCenter, true);

            SetTask("接住 8 样工器具：螺丝刀 / 尖嘴钳 / 剥线钳 / 万用表 / 万用表笔线 / 兆欧表 / 兆欧表线 / 接地电阻测试仪");
            GuideOff();
        }

        void SpawnTool(string id)
        {
            var item = ToolDef(id);
            if (item == null) return;
            var rt = AtC(stageLayer, "带上_" + id, BeltRight, BeltY - 90f, 180f, 180f);
            var card = ImageOf(At(rt, "卡", -90f, -90f, 180f, 180f), spBtn, Hex("#1F3147"));
            card.type = Image.Type.Sliced;
            card.raycastTarget = true;
            RoundBox(rt, "底图", -76f, -84f, 152f, 124f, Hex("#E8EDF2"), 12f);
            if (item.sprites.Length == 1) Pic(rt, "图0", item.sprites[0], -72f, -80f, 144f, 116f);
            else
            {
                Pic(rt, "图0", item.sprites[0], -76f, -62f, 152f, 46f);
                Pic(rt, "图1", item.sprites[1], -76f, -16f, 152f, 46f);
            }
            var t = Label(rt, "名", item.name, -90f, 44f, 180f, 36f, 20, Ink, TextAnchor.MiddleCenter, true);
            var ol = t.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.6f);
            ol.effectDistance = new Vector2(1f, -1f);
            item.rt = rt;
            var b = card.gameObject.AddComponent<Button>();
            b.targetGraphic = card;
            b.onClick.AddListener(() => OnToolTap(item));
            belt.Add(item);
        }

        void TickTools(float dt)
        {
            float speed = 150f + toolGot.Count * 14f;
            beltOffset = (beltOffset + speed * dt) % 150f;
            for (int i = 0; i < beltStripes.Count; i++)
            {
                float baseX = (i / 2) * 150f + 20f;
                float w = PageW - 350f - 40f;
                float x = baseX - beltOffset;
                if (x < 0f) x += w;
                if (x > w) x -= w;
                beltStripes[i].anchoredPosition = new Vector2(x, -(i % 2 == 0 ? 10f : 98f));
            }
            if (toolsDone) return;
            toolSpawnTimer -= dt;
            if (toolSpawnTimer <= 0f && belt.Count < 6)
            {
                string id = toolQueue.Count > 0 ? toolQueue.Dequeue() : ToolTable[NeedToolCount + UnityEngine.Random.Range(0, ToolTable.GetLength(0) - NeedToolCount), 0];
                SpawnTool(id);
                toolSpawnTimer = Mathf.Lerp(1.7f, 1.0f, toolGot.Count / (float)NeedToolCount);
            }
            for (int i = belt.Count - 1; i >= 0; i--)
            {
                var it = belt[i];
                if (it.caught || it.rt == null) { if (it.rt == null) belt.RemoveAt(i); continue; }
                Vector2 p = it.rt.anchoredPosition;
                p.x -= speed * dt;
                it.rt.anchoredPosition = p;
                if (p.x < 270f)   // 到了传送带左端（工具箱前）就下场
                {
                    // 需要的工具滑过去了：稍后再送回来，不会卡关
                    if (it.need && !toolGot.Contains(it.id)) toolQueue.Enqueue(it.id);
                    it.rt.gameObject.SetActive(false);
                    Destroy(it.rt.gameObject);
                    it.rt = null;
                    belt.RemoveAt(i);
                }
            }
        }

        void OnToolTap(BeltItem item)
        {
            if (toolsDone || item.caught || item.rejected || item.rt == null) return;
            if (!item.need)
            {
                item.rejected = true;
                ScoreBad(item.name + "这次用不上，不要混进工具箱");
                Shake(item.rt);
                foreach (var g in item.rt.GetComponentsInChildren<Graphic>()) g.color = new Color(g.color.r, g.color.g, g.color.b, 0.45f);
                return;
            }
            item.caught = true;
            toolGot.Add(item.id);
            ScoreGood();
            Sfx(SfxKind.Pop, 0.8f);
            Burst(item.rt);
            int idx = -1;
            for (int i = 0; i < NeedToolCount; i++) if (ToolTable[i, 0] == item.id) idx = i;
            if (idx >= 0)
            {
                toolChipChecks[idx].gameObject.SetActive(true);
                toolChips[idx].color = Hex("#1E5A3C");
                var nm = toolChips[idx].transform.Find("名");
                if (nm != null) nm.GetComponent<Text>().color = Ink;
            }
            var got = stageLayer.Find("已备");
            if (got != null) got.GetComponent<Text>().text = toolGot.Count + " / " + NeedToolCount;
            var spd = stageLayer.Find("速度");
            if (spd != null) spd.GetComponent<Text>().text = "传送带速度 ×" + (1f + toolGot.Count * 0.09f).ToString("0.00");
            // 飞进工具箱
            var rt = item.rt;
            Vector2 from = rt.anchoredPosition;
            Vector2 to = new Vector2(180f, -570f);
            Tween(0.42f, v =>
            {
                if (rt == null) return;
                Vector2 p = Vector2.Lerp(from, to, v) + new Vector2(0f, Mathf.Sin(v * Mathf.PI) * 60f);
                rt.anchoredPosition = p;
                float s = 1f - v * 0.7f;
                rt.localScale = new Vector3(s, s, 1f);
            }, () =>
            {
                if (rt != null) { rt.gameObject.SetActive(false); Destroy(rt.gameObject); }
                if (toolboxRt != null) Pop(toolboxRt, 0.12f);
                if (toolGot.Count >= NeedToolCount) CompleteTools();
            });
            item.rt = rt;
        }

#if UNITY_EDITOR
        /// <summary>编辑器自测：把还缺的工器具直接接进工具箱。</summary>
        public string TestCatchAll()
        {
            for (int i = 0; i < NeedToolCount; i++)
            {
                string id = ToolTable[i, 0];
                if (toolGot.Contains(id)) continue;
                SpawnTool(id);
                OnToolTap(belt[belt.Count - 1]);
            }
            return "got " + toolGot.Count + " / " + NeedToolCount;
        }
#endif

        void CompleteTools()
        {
            // 最后两件工具接连入箱时，每个入箱动画结束都会调到这里：只收尾一次
            if (toolsDone) return;
            toolsDone = true;
            Sfx(SfxKind.Clack, 0.8f);
            Confetti(false);
            SetTask(NeedToolCount + " 样工器具备齐 ✓ 装箱出发");
            Toast("工器具备齐：接线用的螺丝刀、尖嘴钳、剥线钳，检测用的万用表、兆欧表和接地电阻测试仪", ToastKind.Good, 3.5f);
            NextStageLater(1.4f);
        }
    }
}
