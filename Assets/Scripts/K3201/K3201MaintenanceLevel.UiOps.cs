using System;
using System.Collections;
using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

namespace K3201Maintenance
{
    public partial class K3201MaintenanceLevel
    {
        // ============================================================ 停电 / 送电 页面（小游戏：记忆顺序 + 拖拽挂牌 + 拖接地线）

        void BuildOpsPage()
        {
            bool powerOff = phase == LevelPhase.PowerOff;
            var stage = PanelBox(pageRoot, "舞台", 16f, 88f, 1320f, 800f, UiPanel);
            string[][] tabs =
            {
                new[] { "mimic", "ui_screen", "模拟屏" }, new[] { "fence", "ui_fence", "围栏挂牌" }, new[] { "cap", "ui_bolt", "补偿柜" },
                new[] { "out", "ui_breaker", "出线柜" }, new[] { "inc", "ui_breaker", "进线柜" }, new[] { "bus", "tool_groundwire", "验电接地" }
            };
            for (int i = 0; i < tabs.Length; i++)
            {
                string tv = tabs[i][0];
                TabButton(stage.transform, "页签_" + tv, tabs[i][1], tabs[i][2], 14f + i * 128f, 10f, view == tv, false,
                    () => { if (tv == "mimic") mimicHintShownFor = ""; SwitchSiteView(tv); });
            }
            var mode = SpriteImg(stage.transform, "模式", powerOff ? "ui_breaker" : "ui_bolt", 1262f, 14f, 40f, 40f);
            mode.color = powerOff ? UiBad : UiGood;
            Label(stage.transform, "模式名", powerOff ? "停电操作" : "送电操作", 1020f, 10f, 232f, 46f, 28, powerOff ? UiBad : UiGood, TextAnchor.MiddleRight, true);

            string hint;
            switch (view)
            {
                case "mimic": hint = "看闪烁演示记住顺序再点按；点错会重播，也可点下方“重看顺序演示”"; break;
                case "fence":
                    if (powerOff) hint = !fenceSet ? "点击“设置安全围栏”，把围栏摆到柜前" : offSignPromptActive ? "把“禁止入内”牌拖到围栏上（也可直接点击该牌）" : "围栏和标示牌已设置好，按顺序继续停电";
                    else hint = onSiteStep == 3 ? "拖走或点击围栏上的“禁止入内”牌，再拆除安全围栏" : "送电完成后，再来拆除围栏与标示牌";
                    break;
                case "cap": hint = powerOff ? "停电顺序：补偿柜 → 出线柜 → 进线柜（可返回模拟屏重看）" : "送电顺序：进线柜 → 出线柜 → 补偿柜（可返回模拟屏重看）"; break;
                case "out": hint = powerOff ? "停电顺序：补偿柜 → 出线柜 → 进线柜（逐个点停 4 个回路）" : "送电顺序：进线柜 → 出线柜 → 补偿柜（逐个合上 4 个回路）"; break;
                case "inc":
                    if (powerOff) hint = offSiteStep >= 5 ? "标示牌已挂好，点击“进入设备维护”" : "把“禁止合闸”牌拖到进线柜上";
                    else hint = onSiteStep >= 2 ? "点击进线柜上的合闸按钮，合上进线断路器" : "拖走或点击柜上的“禁止合闸”牌";
                    break;
                default:
                    if (powerOff) hint = offSiteStep == 2 ? "点击“验电笔自检”，再点触点或把夹具/验电笔拖到 L1、L2、L3 触点验电" : offSiteStep == 3 ? "按顺序拖拽夹具到对应颜色的母排触点：先 PE，再 L1 黄 → L2 绿 → L3 红" : "接地线已挂好，继续下一步";
                    else hint = onSiteStep == 1 ? "按顺序拖走夹具：先拆 L3 红 → L2 绿 → L1 黄，最后拆 PE" : "请先拆除进线柜上的“禁止合闸”牌";
                    break;
            }

            if (view == "mimic") BuildMimicStage(stage.transform, powerOff);
            else if (view == "fence") BuildFenceStage(stage.transform, powerOff);
            else if (view == "bus") BuildBusStage(stage.transform, powerOff);
            else if (view == "inc") BuildIncOpsStage(stage.transform, powerOff);
            else if (view == "out") BuildOutStage(stage.transform, true);
            else if (view == "cap") BuildCapStage(stage.transform, true);
            else { view = "mimic"; BuildMimicStage(stage.transform, powerOff); }

            var bar = PanelBox(pageRoot, "操作栏", 16f, 896f, 1320f, 104f, UiPanel);
            BuildOpsActions(bar.transform, powerOff);
            // 围栏挂牌页底部要摆 3 张标示牌卡，提示文字右移避免压住卡片
            bool signCards = powerOff && view == "fence" && fenceSet && offSignPromptActive;
            Label(bar.transform, "提示", hint, signCards ? 490f : 380f, 0f, signCards ? 810f : 920f, 104f, 24, UiMuted, TextAnchor.MiddleLeft);
            BuildOpsSide(powerOff);
        }

        // ------------------------------------------------------------ 小游戏：模拟屏记忆顺序

        void BuildMimicStage(Transform stage, bool powerOff)
        {
            Sprite sp = LoadSprite("mimic_diagram");
            var fit = FitRect(sp, 16f, 64f, 856f, 724f);
            var paper = PanelBox(stage, "屏底", fit.x - 8f, fit.y - 8f, fit.w + 16f, fit.h + 16f, new Color(0.94f, 0.94f, 0.92f, 1f));
            paper.transform.SetAsFirstSibling();
            SpriteImg(stage, "模拟屏图", "mimic_diagram", fit.x, fit.y, fit.w, fit.h);

            var p = PanelBox(stage, "模拟操作", 886f, 64f, 414f, 724f, UiPanelSoft);
            string[] ids = { "inc", "out", "cap" };
            string[] order = powerOff ? new[] { "cap", "out", "inc" } : new[] { "inc", "out", "cap" };
            int step = powerOff ? simOffStep : simOnStep;
            bool doneAll = powerOff ? offMimicDone : onMimicDone;
            bool[] closed = { simIncClosed, simOutClosed, simCapClosed };
            RectTransform[] cardRects = new RectTransform[3];
            string hintKey = powerOff ? "off" : "on";
            for (int i = 0; i < 3; i++)
            {
                string id = ids[i];
                bool cl = closed[i];
                float by = 20f + i * 146f;
                Color bg = cl ? new Color(0.24f, 0.13f, 0.12f, 0.95f) : new Color(0.10f, 0.24f, 0.18f, 0.95f);
                Image btn = null;
                btn = PanelButton(p.transform, "模拟开关" + id, 16f, by, 382f, 126f, bg, () =>
                {
                    int before = powerOff ? simOffStep : simOnStep;
                    MimicToggle(id);
                    int after = powerOff ? simOffStep : simOnStep;
                    Vector2 c = CenterOf(btn.rectTransform);
                    if (after > before)
                    {
                        Burst(c.x, c.y, 0);
                    }
                    else if (after == before && !(powerOff ? offMimicDone : onMimicDone))
                    {
                        // 点错：蜂鸣抖动并重新播放顺序演示
                        FxBad(btn.rectTransform);
                        if (!mimicFlashing)
                        {
                            mimicHintShownFor = hintKey;
                            StartCoroutine(FlashOrderRoutine(cardRects, order, ids, hintKey));
                        }
                    }
                });
                cardRects[i] = btn.rectTransform;
                // 真实设备照片：进线/出线为塑壳断路器，补偿为交流接触器
                string photoKey = id == "cap" ? "equip_contactor" : "equip_breaker";
                SpriteImg(btn.transform, "设备", photoKey, 10f, 10f, 104f, 106f);
                SpriteImg(btn.transform, "灯", cl ? "equip_lamp_red" : "equip_lamp_green", 118f, 28f, 68f, 68f);
                var sb = PanelBox(btn.transform, "条", 186f, 53f, 170f, 20f, new Color(1f, 1f, 1f, 0.12f), true);
                var sf = At(sb.transform, "填充", 0f, 0f, 170f, 20f).gameObject.AddComponent<Image>();
                sf.sprite = whiteSprite;
                sf.color = cl ? UiRed : UiGreen;
                sf.raycastTarget = false;
            }

            for (int i = 0; i < 3; i++)
                CircleBox(p.transform, "进度" + i, 50f + i * 42f, 486f, 26f, i < step ? UiGood : new Color(1f, 1f, 1f, 0.15f));

            // 顺序槽：未完成的步骤显示问号，不直接泄露顺序
            for (int i = 0; i < 3; i++)
            {
                bool revealed = i < step;
                Color bg = revealed ? new Color(0.09f, 0.24f, 0.19f, 0.92f) : (i == step ? UiPanelHi : new Color(1f, 1f, 1f, 0.04f));
                var chip = PanelBox(p.transform, "顺序" + i, 36f + i * 118f, 528f, 100f, 86f, bg);
                if (revealed)
                {
                    string oid = order[i];
                    string orderIcon = oid == "cap" ? "ui_bolt" : "ui_breaker";
                    string orderName = oid == "inc" ? "进线柜" : oid == "out" ? "出线柜" : "补偿柜";
                    var img = SpriteImg(chip.transform, "图", orderIcon, 26f, 10f, 48f, 48f);
                    img.color = UiGood;
                    Label(chip.transform, "名", orderName, 0f, 54f, 100f, 28f, 20, UiGood, TextAnchor.MiddleCenter);
                }
                else
                {
                    Label(chip.transform, "问号", "?", 0f, 0f, 100f, 62f, 36, UiMuted, TextAnchor.MiddleCenter, true);
                    Label(chip.transform, "步序", "第 " + (i + 1) + " 步", 0f, 62f, 100f, 24f, 16, UiDim, TextAnchor.MiddleCenter);
                }
                if (i < 2)
                {
                    var ar = SpriteImg(p.transform, "箭头" + i, "ui_next", 138f + i * 118f, 558f, 30f, 26f);
                    ar.color = i < step ? UiGood : UiDim;
                }
            }
            Label(p.transform, "提示", "看闪烁演示记住顺序，点错会重播",
                10f, 626f, 394f, 32f, 20, UiMuted, TextAnchor.MiddleCenter);
            Image replay = null;
            replay = TextButton(p.transform, "重看演示", "ui_restart", "重看顺序演示", 16f, 666f, 382f, 46f,
                new Color(0.14f, 0.20f, 0.28f, 1f), UiAccentLight, UiInk, () =>
                {
                    if (mimicFlashing) return;
                    mimicHintShownFor = hintKey;
                    StartCoroutine(FlashOrderRoutine(cardRects, order, ids, hintKey));
                });

            // 顺序记忆提示动画：每次进入模拟屏或点错时依次闪烁三个开关
            if (!doneAll && mimicHintShownFor != hintKey && !mimicFlashing)
            {
                mimicHintShownFor = hintKey;
                StartCoroutine(FlashOrderRoutine(cardRects, order, ids, hintKey));
            }
        }

        IEnumerator FlashOrderRoutine(RectTransform[] cardRects, string[] order, string[] ids, string hintKey)
        {
            mimicFlashing = true;
            yield return new WaitForSeconds(0.45f);
            for (int s = 0; s < order.Length; s++)
            {
                if (!string.Equals(mimicHintShownFor, hintKey)) { mimicFlashing = false; yield break; }
                int cardIdx = Array.IndexOf(ids, order[s]);
                if (cardIdx < 0 || cardIdx >= cardRects.Length || cardRects[cardIdx] == null) { mimicFlashing = false; yield break; }
                Vector2 c = CenterOf(cardRects[cardIdx]);
                var ring = At(fxLayer, "顺序提示", 0f, 0f, 400f, 144f);
                ring.pivot = new Vector2(0.5f, 0.5f);
                ring.anchoredPosition = new Vector2(c.x, -c.y);
                var img = ring.gameObject.AddComponent<Image>();
                img.sprite = ringSprite;
                img.type = Image.Type.Simple;
                img.color = new Color(1f, 0.84f, 0.34f, 1f);
                img.raycastTarget = false;
                Sfx(clipClick, 0.9f);
                float t = 0f;
                while (t < 0.5f && ring != null)
                {
                    t += Time.unscaledDeltaTime;
                    float k = Mathf.Clamp01(t / 0.5f);
                    float sc = 1f + 0.06f * Mathf.Sin(k * Mathf.PI);
                    ring.localScale = new Vector3(sc, sc, 1f);
                    var cc = img.color;
                    cc.a = k > 0.7f ? Mathf.Clamp01(1f - (k - 0.7f) / 0.3f) : 1f;
                    img.color = cc;
                    yield return null;
                }
                if (ring != null) { ring.gameObject.SetActive(false); Destroy(ring.gameObject); }
                yield return new WaitForSeconds(0.14f);
            }
            mimicFlashing = false;
        }

        // ------------------------------------------------------------ 小游戏：围栏与拖牌

        void BuildFenceStage(Transform stage, bool powerOff)
        {
            string[] keys = { "cab_outgoing", "cab_incoming", "cab_cap" };
            float[] xs = { 250f, 550f, 850f };
            for (int i = 0; i < 3; i++)
            {
                var fit = FitRect(LoadSprite(keys[i]), xs[i], 86f, 240f, 600f);
                SpriteImg(stage, "柜" + i, keys[i], fit.x, fit.y, fit.w, fit.h);
            }
            if (fenceSet)
            {
                // 真实伸缩带围栏照片
                SpriteImg(stage, "围栏", "equip_fence", 425f, 322f, 610f, 480f);
            }
            Vector2 signPagePos = new Vector2(16f + 640f + 85f, 88f + 340f + 101f);
            if (noInsideSignHung)
            {
                if (!powerOff && onSiteStep == 3)
                {
                    var signImg = SpriteButton(stage, "禁止入内牌", "sign_noinside", 640f, 340f, 170f, 202f, () =>
                    {
                        bool before = noInsideSignHung;
                        ClickFenceNoInsideSign();
                        if (before && !noInsideSignHung) Burst(signPagePos.x, signPagePos.y, 0);
                    });
                    MakeDraggable(signImg, "sign_noinside", 130f, 150f, p =>
                    {
                        bool before = noInsideSignHung;
                        ClickFenceNoInsideSign();
                        if (before && !noInsideSignHung) Burst(p.x, p.y, 0);
                        else FxBad(signImg.rectTransform);
                    });
                }
                else
                {
                    SpriteImg(stage, "禁止入内牌", "sign_noinside", 640f, 340f, 170f, 202f);
                }
            }
            if (noCloseSignOnInc)
                SpriteImg(stage, "禁止合闸牌", "sign_noclose", 556f, 180f, 230f, 104f);

            if (powerOff && fenceSet && offSignPromptActive)
                GuideAt(signPagePos.x, signPagePos.y, 110f, 1);
            else if (!powerOff && onSiteStep == 3 && noInsideSignHung)
                GuideAt(signPagePos.x, signPagePos.y, 110f, 0);
        }

        // ------------------------------------------------------------ 小游戏：验电 + 拖接地线

        void BuildBusStage(Transform stage, bool powerOff)
        {
            // 真实柜内母排照片作为背景 + 铜排/PE 实景
            var board = PanelBox(stage, "母排背板", 24f, 64f, 780f, 720f, new Color(0.10f, 0.13f, 0.17f, 1f));
            var busFit = FitRect(LoadSprite("int_bus"), 34f, 80f, 470f, 688f);
            SpriteImg(stage, "母排实景", "int_bus", busFit.x, busFit.y, busFit.w, busFit.h);

            // 母排实景照片里三根母排从左到右是红(L3)、绿(L2)、黄(L1)，挂点要对准各自母排的螺栓搭接板
            Vector2[] barN =
            {
                new Vector2(0.765f, 0.642f), new Vector2(0.664f, 0.639f), new Vector2(0.564f, 0.635f)
            };
            Vector2[] termPos = new Vector2[4];
            // PE 排：真实铜排照片 + PE 标识贴；接地夹挂点放在铜排左下角的螺栓孔上，别盖住 PE 标识
            termPos[0] = new Vector2(565f, 643f);
            SpriteImg(stage, "PE铜排", "equip_busbar", 498f, 420f, 276f, 276f);
            SpriteImg(stage, "PE标识", "equip_pe_label", 600f, 500f, 96f, 96f);
            for (int i = 0; i < 3; i++)
            {
                termPos[i + 1] = new Vector2(busFit.x + barN[i].x * busFit.w, busFit.y + barN[i].y * busFit.h);
                if (phaseTested[i])
                {
                    var tag = CircleBox(stage, "验电结果" + i, termPos[i + 1].x, termPos[i + 1].y - 50f, 30f, new Color(0.09f, 0.30f, 0.21f, 0.96f));
                    var ck = SpriteImg(tag.transform, "勾", "ui_check", 6f, 6f, 18f, 18f);
                    ck.color = Color.white;
                }
            }
            Vector2[] termPage = new Vector2[4];
            for (int i = 0; i < 4; i++) termPage[i] = new Vector2(16f + termPos[i].x, 88f + termPos[i].y);

            Color wireCol = new Color(0.78f, 0.84f, 0.25f, 1f);
            for (int i = 1; i <= 3; i++)
            {
                if (!clampAttached[i]) continue;
                float tx = termPos[i].x, ty = termPos[i].y + 20f;
                Line(stage, "接地线竖" + i, tx, ty, tx, 764f, 6f, wireCol);
                Line(stage, "接地线横" + i, tx, 764f, termPos[0].x, 764f, 6f, wireCol);
            }
            if (clampAttached[1] || clampAttached[2] || clampAttached[3])
                Line(stage, "接地线PE", termPos[0].x, 764f, termPos[0].x, termPos[0].y + 20f, 6f, wireCol);

            Color[] clampCols = { new Color(0.24f, 0.26f, 0.30f, 1f), UiYellow, UiGreen, UiRed };
            RectTransform[] termRects = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                bool attached = clampAttached[i];
                Color fill = attached ? clampCols[i] : new Color(0.16f, 0.2f, 0.25f, 0.95f);
                Image dot = null;
                dot = PanelButton(stage, "挂点" + i, termPos[i].x - 22f, termPos[i].y - 22f, 44f, 44f, fill, () =>
                {
                    bool wasAttached = clampAttached[idx];
                    bool wasTested = idx >= 1 && phaseTested[idx - 1];
                    HandleBusTerminalClick(idx);
                    Vector2 c = CenterOf(dot.rectTransform);
                    if (clampAttached[idx] && !wasAttached) Burst(c.x, c.y, 0);
                    else if (idx >= 1 && phaseTested[idx - 1] && !wasTested) Burst(c.x, c.y, 0);
                }, true);
                dot.sprite = circleSprite;
                dot.type = Image.Type.Simple;
                termRects[i] = dot.rectTransform;
                if (attached)
                {
                    var lug = SpriteImg(dot.transform, "铜端子", "equip_terminal", 5f, 5f, 34f, 34f);
                    lug.color = Color.white;
                }
                else
                {
                    var ic = SpriteImg(dot.transform, "图标", "ui_clamp", 9f, 9f, 26f, 26f);
                    ic.color = new Color(1f, 1f, 1f, 0.9f);
                    RingAround(stage, dot.rectTransform, 3f, new Color(1f, 1f, 1f, 0.28f));
                }
            }

            var side = PanelBox(stage, "操作卡", 820f, 64f, 476f, 720f, UiPanelSoft);
            string[] clampNames = { "接地端 PE", "L1 黄色线", "L2 绿色线", "L3 红色线" };
            if (powerOff)
            {
                Image penBtn = null;
                penBtn = PanelButton(side.transform, "自检", 20f, 22f, 140f, 140f, new Color(0.09f, 0.26f, 0.34f, 0.95f), () =>
                {
                    bool before = penSelfTested;
                    Vector2 c = CenterOf(penBtn.rectTransform);
                    PenSelfCheck();
                    SparkBurst(c.x, c.y - 12f);
                    if (!before) Burst(c.x, c.y - 70f, 0);
                }, true);
                SpriteImg(penBtn.transform, "验电笔", "tool_pen", 16f, 12f, 108f, 108f);
                Label(side.transform, "自检名", "验电笔自检", 20f, 164f, 140f, 30f, 20, UiMuted, TextAnchor.MiddleCenter, true);
                if (penSelfTested)
                {
                    RingAround(side.transform, penBtn.rectTransform, 4f, UiGood);
                    CheckBadge(penBtn.transform, 118f, 10f, 34f, true);
                }
                for (int i = 0; i < 3; i++)
                {
                    Color bg = phaseTested[i] ? new Color(0.09f, 0.30f, 0.21f, 0.96f) : new Color(1f, 1f, 1f, 0.06f);
                    var chip = PanelBox(side.transform, "验电" + i, 186f + i * 92f, 42f, 80f, 80f, bg);
                    var ck = SpriteImg(chip.transform, "图标", phaseTested[i] ? "ui_check" : "ui_bolt", 16f, 16f, 48f, 48f);
                    ck.color = phaseTested[i] ? UiGood : UiMuted;
                    Label(chip.transform, "相名", "L" + (i + 1), 0f, 76f, 80f, 26f, 20, phaseTested[i] ? UiGood : UiMuted, TextAnchor.MiddleCenter, true);
                }

                RectTransform[] clampRows = new RectTransform[4];
                for (int i = 0; i < 4; i++)
                {
                    int idx = i;
                    bool attached = clampAttached[i];
                    bool held = heldClamp == i;
                    float ry = 196f + i * 106f;
                    Color bg = attached ? new Color(0.09f, 0.24f, 0.19f, 0.95f) : (held ? new Color(0.12f, 0.30f, 0.48f, 0.96f) : UiPanelSoft);
                    Image row = null;
                    row = PanelButton(side.transform, "夹具" + i, 20f, ry, 436f, 90f, bg, () =>
                    {
                        if (!clampAttached[idx] && offSiteStep == 3) SelectGroundClamp(idx);
                    });
                    clampRows[i] = row.rectTransform;
                    var chip = CircleBox(row.transform, "色块", 44f, 45f, 50f, clampCols[i]);
                    SpriteImg(row.transform, "铜端子", "equip_terminal", 76f, 13f, 64f, 64f);
                    Label(row.transform, "名称", clampNames[idx], 154f, 8f, 240f, 30f, 22, UiInk, TextAnchor.MiddleLeft);
                    if (attached) CheckBadge(row.transform, 388f, 45f, 40f, true);
                    else if (held) RingAround(side.transform, row.rectTransform, 3f, UiWarn);
                    var sb = PanelBox(row.transform, "条", 154f, 46f, 176f, 14f, new Color(1f, 1f, 1f, 0.12f), true);
                    var sf = At(sb.transform, "填充", 0f, 0f, attached ? 176f : (held ? 88f : 0f), 14f).gameObject.AddComponent<Image>();
                    sf.sprite = whiteSprite;
                    sf.color = attached ? UiGood : UiWarn;
                    sf.raycastTarget = false;

                    // 拖拽夹具到母排挂点
                    MakeDraggable(row, "equip_terminal", 76f, 76f, p =>
                    {
                        if (phase != LevelPhase.PowerOff)
                        {
                            Sfx(clipBad, 0.8f);
                            return;
                        }
                        // 几个挂点挨得近，必须选距离最近的挂点；按编号取第一个在半径内的会把绿/红拖到黄点上
                        int target = -1;
                        float best = 64f;
                        for (int k = 0; k < 4; k++)
                        {
                            float d = Vector2.Distance(p, termPage[k]);
                            if (d < best) { best = d; target = k; }
                        }
                        if (offSiteStep == 2)
                        {
                            // 验电阶段：把夹具/验电笔拖到触点上与点击触点等效，不能拖到点上却静默无反应
                            if (target >= 1)
                            {
                                bool wasTested = phaseTested[target - 1];
                                HandleBusTerminalClick(target);
                                if (!wasTested && phaseTested[target - 1]) Burst(termPage[target].x, termPage[target].y, 0);
                                else if (phaseTested[target - 1]) Sfx(clipClick, 0.5f);
                                else FxBad(row.rectTransform);
                            }
                            else
                            {
                                Sfx(clipClick, 0.4f);
                                ShowToast(target == 0 ? "先完成三相验电，再挂 PE 接地端；请把夹具拖到 L1、L2、L3 触点上验电" : "把夹具/验电笔拖到母排 L1、L2、L3 触点上验电（也可直接点击触点）", ToastKind.Info, 2.8f);
                            }
                            return;
                        }
                        if (offSiteStep != 3)
                        {
                            Sfx(clipBad, 0.8f);
                            return;
                        }
                        if (clampAttached[idx]) return;
                        if (target < 0)
                        {
                            Sfx(clipClick, 0.4f);
                            ShowToast("把夹具拖到对应颜色的母排触点上（也可先点夹具再点触点）", ToastKind.Info, 2.6f);
                            return;
                        }
                        bool wasAttached = clampAttached[idx];
                        SelectGroundClamp(idx);
                        TryAttachGround(idx, target);
                        if (clampAttached[idx] && !wasAttached)
                        {
                            Burst(termPage[target].x, termPage[target].y, 0);
                        }
                        else
                        {
                            Sfx(clipBad, 0.9f);
                            Burst(termPage[target].x, termPage[target].y, 1);
                            Shake(row.rectTransform);
                        }
                    });
                }

                if (offSiteStep == 2)
                {
                    if (!penSelfTested) Guide(penBtn.rectTransform, 8f, 0);
                    else
                    {
                        for (int i = 0; i < 3; i++)
                            if (!phaseTested[i]) { Guide(termRects[i + 1], 8f, 0); break; }
                    }
                }
                // 挂接地线阶段不再引导，需按正确顺序自行判断（错误时会有提示）
            }
            else
            {
                RectTransform[] clampRows = new RectTransform[4];
                for (int i = 0; i < 4; i++)
                {
                    int idx = i;
                    bool attached = clampAttached[i];
                    float ry = 24f + i * 106f;
                    Color bg = attached ? new Color(0.24f, 0.16f, 0.10f, 0.95f) : new Color(0.09f, 0.24f, 0.19f, 0.95f);
                    Image row = null;
                    row = PanelButton(side.transform, "夹具" + i, 20f, ry, 436f, 90f, bg, () =>
                    {
                        if (clampAttached[idx] && onSiteStep == 1)
                        {
                            Vector2 c = CenterOf(row.rectTransform);
                            ClickAttachedClamp(idx);
                            if (!clampAttached[idx]) Burst(c.x, c.y, 0);
                            else FxBad(row.rectTransform);
                        }
                    });
                    clampRows[i] = row.rectTransform;
                    var chip = CircleBox(row.transform, "色块", 44f, 45f, 50f, clampCols[i]);
                    SpriteImg(row.transform, "铜端子", "equip_terminal", 76f, 13f, 64f, 64f);
                    Label(row.transform, "名称", clampNames[idx], 154f, 8f, 240f, 30f, 22, UiInk, TextAnchor.MiddleLeft);
                    if (!attached) CheckBadge(row.transform, 388f, 45f, 40f, true);
                    else
                    {
                        var sb = PanelBox(row.transform, "条", 154f, 46f, 176f, 14f, new Color(1f, 1f, 1f, 0.12f), true);
                        var sf = At(sb.transform, "填充", 0f, 0f, 176f, 14f).gameObject.AddComponent<Image>();
                        sf.sprite = whiteSprite;
                        sf.color = UiWarn;
                        sf.raycastTarget = false;
                    }
                    // 拖走拆除夹具
                    MakeDraggable(row, "equip_terminal", 76f, 76f, p =>
                    {
                        if (!clampAttached[idx] || onSiteStep != 1) { Sfx(clipClick, 0.4f); return; }
                        ClickAttachedClamp(idx);
                        if (!clampAttached[idx]) Burst(p.x, p.y, 0);
                        else FxBad(row.rectTransform);
                    });
                }
                // 拆接地线阶段不再引导，需按正确顺序自行判断
            }
        }

        void HandleBusTerminalClick(int idx)
        {
            if (phase == LevelPhase.PowerOff)
            {
                if (offSiteStep == 2)
                {
                    if (idx == 0) return;
                    TestPhasePoint(idx - 1);
                }
                else if (offSiteStep == 3)
                {
                    if (heldClamp < 0)
                    {
                        Sfx(clipBad, 0.7f);
                        return;
                    }
                    TryAttachGround(heldClamp, idx);
                }
            }
            else if (phase == LevelPhase.PowerOn)
            {
                if (onSiteStep == 1) ClickAttachedClamp(idx);
            }
        }

        // ------------------------------------------------------------ 小游戏：进线柜挂牌 / 合分闸

        void BuildIncOpsStage(Transform stage, bool powerOff)
        {
            var fit = FitRect(LoadSprite("cab_incoming"), 24f, 92f, 240f, 790f);
            SpriteImg(stage, "柜体", "cab_incoming", fit.x, fit.y, fit.w, fit.h);
            Vector2 signPagePos = new Vector2(16f + fit.x + fit.w * 0.5f, 88f + fit.y + 150f + 48f);
            if (noCloseSignOnInc)
            {
                if (!powerOff && onSiteStep == 0)
                {
                    var signImg = SpriteButton(stage, "柜上标示牌", "sign_noclose", fit.x + 14f, fit.y + 150f, fit.w - 28f, 96f, () =>
                    {
                        bool before = noCloseSignOnInc;
                        ClickIncNoCloseSign();
                        if (before && !noCloseSignOnInc) Burst(signPagePos.x, signPagePos.y, 0);
                    });
                    MakeDraggable(signImg, "sign_noclose", 200f, 90f, p =>
                    {
                        bool before = noCloseSignOnInc;
                        ClickIncNoCloseSign();
                        if (before && !noCloseSignOnInc) Burst(p.x, p.y, 0);
                        else FxBad(signImg.rectTransform);
                    });
                }
                else
                {
                    SpriteImg(stage, "柜上标示牌", "sign_noclose", fit.x + 14f, fit.y + 150f, fit.w - 28f, 96f);
                }
            }

            var card = PanelBox(stage, "操作卡", 272f, 66f, 1024f, 718f, UiPanelSoft);
            if (powerOff)
            {
                var st = PanelBox(card.transform, "状态", 24f, 24f, 976f, 110f, new Color(1f, 1f, 1f, 0.04f));
                CircleBox(st.transform, "灯", 46f, 55f, 40f, incBreakerClosed ? UiRed : UiGreen);
                var ic = SpriteImg(st.transform, "断路器", "ui_breaker", 86f, 27f, 56f, 56f);
                ic.color = incBreakerClosed ? UiRed : UiGood;
                var sb = PanelBox(st.transform, "条", 170f, 45f, 760f, 20f, new Color(1f, 1f, 1f, 0.12f), true);
                var sf = At(sb.transform, "填充", 0f, 0f, incBreakerClosed ? 760f : 380f, 20f).gameObject.AddComponent<Image>();
                sf.sprite = whiteSprite;
                sf.color = incBreakerClosed ? UiRed : UiGreen;
                sf.raycastTarget = false;

                if (offSiteStep == 4)
                {
                    string[] signKeys = { "sign_noclose", "sign_noinside", "tag_hot" };
                    for (int i = 0; i < 3; i++)
                    {
                        int ii = i;
                        string sicon = signKeys[i];
                        float sx = 24f + i * 332f;
                        Image signCard = null;
                        signCard = PanelButton(card.transform, "标示牌" + i, sx, 220f, 316f, 430f, UiPanelSoft, () =>
                        {
                            int before = offSiteStep;
                            Vector2 from = CenterOf(signCard.rectTransform);
                            HangOffSignChoice(ii);
                            if (offSiteStep > before)
                                FlyIcon("sign_noclose", from, signPagePos, 210f, 0.4f, 0.7f, () => Burst(signPagePos.x, signPagePos.y, 0));
                            else
                            {
                                Sfx(clipBad, 0.9f);
                                Burst(from.x, from.y, 1);
                                Shake(signCard.rectTransform);
                            }
                        });
                        SpriteImg(signCard.transform, "图", sicon, 68f, 40f, 180f, 220f);
                        MakeDraggable(signCard, sicon, 120f, 140f, p =>
                        {
                            if (Vector2.Distance(p, signPagePos) < 190f)
                            {
                                int before = offSiteStep;
                                HangOffSignChoice(ii);
                                if (offSiteStep > before)
                                {
                                    FlyIcon("sign_noclose", p, signPagePos, 210f, 0.4f, 0.7f, () => Burst(signPagePos.x, signPagePos.y, 0));
                                }
                                else
                                {
                                    Sfx(clipBad, 0.9f);
                                    Burst(p.x, p.y, 1);
                                    Shake(signCard.rectTransform);
                                }
                            }
                            else
                            {
                                Sfx(clipClick, 0.4f);
                            }
                        });
                    }
                    GuideAt(16f + fit.x + fit.w * 0.5f, 88f + fit.y + 150f + 48f, 100f, 1);
                }
                else if (offSiteStep >= 5 || noCloseSignOnInc)
                {
                    var ck = CircleBox(card.transform, "完成", 512f, 420f, 120f, UiGood);
                    var cki = SpriteImg(ck.transform, "勾", "ui_check", 28f, 28f, 64f, 64f);
                    cki.color = Color.white;
                }
                else if (offSubStep == 2 && offSiteStep == 1)
                {
                    Image brk = null;
                    brk = IconButton(card.transform, "分闸", "ui_breaker", 312f, 220f, 400f, 180f, UiBad, Color.white, () =>
                    {
                        bool before = incBreakerClosed;
                        OnSwitchClicked("inc");
                        if (before && !incBreakerClosed) Burst(CenterOf(brk.rectTransform).x, CenterOf(brk.rectTransform).y, 0);
                        else FxBad(brk.rectTransform);
                    }, true, 0.26f);
                    Guide(brk.rectTransform, 10f, 0);
                }
            }
            else
            {
                if (onSiteStep == 0 && noCloseSignOnInc)
                {
                    GuideAt(signPagePos.x, signPagePos.y, 96f, 0);
                }
                else
                {
                    var st = PanelBox(card.transform, "状态", 24f, 24f, 976f, 110f, new Color(1f, 1f, 1f, 0.04f));
                    CircleBox(st.transform, "灯", 46f, 55f, 40f, incBreakerClosed ? UiRed : UiGreen);
                    var ic = SpriteImg(st.transform, "断路器", "ui_breaker", 86f, 27f, 56f, 56f);
                    ic.color = incBreakerClosed ? UiRed : UiGood;
                    if (onSiteStep == 2 && onSubStep == 0)
                    {
                        Image brk = null;
                        brk = IconButton(card.transform, "合闸", "ui_breaker", 312f, 200f, 400f, 180f, UiGood, Color.white, () =>
                        {
                            bool before = incBreakerClosed;
                            OnSwitchClicked("inc");
                            if (!before && incBreakerClosed) Burst(CenterOf(brk.rectTransform).x, CenterOf(brk.rectTransform).y, 0);
                            else FxBad(brk.rectTransform);
                        }, true, 0.26f);
                        Guide(brk.rectTransform, 10f, 0);
                    }
                    else if (onSubStep > 0)
                    {
                        var ck = CircleBox(card.transform, "完成", 512f, 420f, 120f, UiGood);
                        var cki = SpriteImg(ck.transform, "勾", "ui_check", 28f, 28f, 64f, 64f);
                        cki.color = Color.white;
                    }
                }
            }
        }

        // ------------------------------------------------------------ 操作栏（图标按钮 / 拖牌）

        void BuildOpsActions(Transform bar, bool powerOff)
        {
            if (view == "mimic")
            {
                bool done = powerOff ? offMimicDone : onMimicDone;
                var next = TextButton(bar, "转现场", "ui_next", "去现场操作", 20f, 18f, 340f, 68f,
                    done ? UiGood : new Color(0.16f, 0.22f, 0.30f, 1f), done ? Color.white : UiMuted, done ? Color.white : UiMuted, GoSiteFromMimic);
                if (done) Guide(next.rectTransform, 10f, 0);
                return;
            }
            if (view == "fence")
            {
                if (powerOff)
                {
                    if (!fenceSet)
                    {
                        Image setBtn = null;
                        setBtn = TextButton(bar, "设围栏", "ui_fence", "设置安全围栏", 20f, 18f, 340f, 68f, UiAccent, Color.white, Color.white, () =>
                        {
                            bool before = fenceSet;
                            ToggleFence();
                            if (!before && fenceSet) Burst(CenterOf(setBtn.rectTransform).x, CenterOf(setBtn.rectTransform).y, 0);
                        });
                        Guide(setBtn.rectTransform, 8f, 0);
                    }
                    else if (offSignPromptActive)
                    {
                        string[] keys = { "sign_noinside", "sign_noclose", "tag_hot" };
                        Vector2 fencePos = new Vector2(16f + 640f + 85f, 88f + 340f + 101f);
                        // 整张围栏照片（含少量外扩）都算有效落点，避免必须精确丢进黄圈
                        float fxMin = 16f + 425f - 40f, fxMax = 16f + 425f + 610f + 40f;
                        float fyMin = 88f + 322f - 40f, fyMax = 88f + 322f + 480f + 40f;
                        for (int i = 0; i < 3; i++)
                        {
                            int ii = i;
                            string sicon = keys[i];
                            Image card = null;
                            card = PanelButton(bar, "牌" + i, 20f + i * 150f, 12f, 140f, 80f, UiPanelSoft, () =>
                            {
                                int before = offSiteStep;
                                Vector2 from = CenterOf(card.rectTransform);
                                HangFenceTagChoice(ii);
                                if (offSiteStep > before)
                                    FlyIcon("sign_noinside", from, fencePos, 150f, 0.36f, 1f, () => Burst(fencePos.x, fencePos.y, 0));
                                else
                                {
                                    Sfx(clipBad, 0.9f);
                                    Burst(from.x, from.y, 1);
                                    Shake(card.rectTransform);
                                }
                            });
                            SpriteImg(card.transform, "图", sicon, 24f, 4f, 92f, 72f);
                            MakeDraggable(card, sicon, 110f, 130f, p =>
                            {
                                bool onFence = (p.x >= fxMin && p.x <= fxMax && p.y >= fyMin && p.y <= fyMax)
                                               || Vector2.Distance(p, fencePos) < 220f;
                                if (onFence)
                                {
                                    int before = offSiteStep;
                                    HangFenceTagChoice(ii);
                                    if (offSiteStep > before)
                                    {
                                        FlyIcon("sign_noinside", p, fencePos, 150f, 0.36f, 1f, () => Burst(fencePos.x, fencePos.y, 0));
                                    }
                                    else
                                    {
                                        Sfx(clipBad, 0.9f);
                                        Burst(p.x, p.y, 1);
                                        Shake(card.rectTransform);
                                    }
                                }
                                else
                                {
                                    Sfx(clipClick, 0.4f);
                                    ShowToast("请把标示牌拖到围栏上（也可直接点击下方标示牌）", ToastKind.Info, 2.6f);
                                }
                            });
                        }
                    }
                    else
                    {
                        string goView = null, goLabel = null;
                        if (offSiteStep == 1)
                        {
                            if (offSubStep == 0) { goView = "cap"; goLabel = "去补偿柜停电"; }
                            else if (offSubStep == 1) { goView = "out"; goLabel = "去出线柜停电"; }
                            else { goView = "inc"; goLabel = "去进线柜操作"; }
                        }
                        else if (offSiteStep == 2 || offSiteStep == 3) { goView = "bus"; goLabel = "去验电接地"; }
                        else if (offSiteStep >= 4) { goView = "inc"; goLabel = "去进线柜操作"; }
                        if (goView != null)
                        {
                            string gv = goView;
                            var go = TextButton(bar, "去下一步", "ui_next", goLabel, 20f, 18f, 340f, 68f, UiAccent, Color.white, Color.white, () => SwitchSiteView(gv));
                            Guide(go.rectTransform, 10f, 0);
                        }
                    }
                }
                else
                {
                    if (onSiteStep == 3)
                    {
                        bool signOn = noInsideSignHung;
                        Image btn = null;
                        btn = TextButton(bar, "拆围栏", "ui_fence", "拆除安全围栏", 20f, 18f, 340f, 68f,
                            signOn ? new Color(0.16f, 0.22f, 0.30f, 1f) : UiGood, signOn ? UiMuted : Color.white, signOn ? UiMuted : Color.white, () =>
                            {
                                bool before = fenceSet;
                                ToggleFence();
                                if (before && !fenceSet) Burst(CenterOf(btn.rectTransform).x, CenterOf(btn.rectTransform).y, 0);
                                else FxBad(btn.rectTransform);
                            });
                        if (!signOn) Guide(btn.rectTransform, 8f, 0);
                    }
                    else if (onSiteStep >= 4)
                    {
                        var next = TextButton(bar, "整理", "ui_next", "去场地整理", 20f, 18f, 340f, 68f, UiGood, Color.white, Color.white, RequestEnterCleanup);
                        Guide(next.rectTransform, 10f, 0);
                    }
                }
                return;
            }
            if (view == "bus")
            {
                if ((powerOff && offSiteStep >= 4) || (!powerOff && onSiteStep >= 2))
                {
                    var go = TextButton(bar, "去进线柜", "ui_next", "去进线柜操作", 20f, 18f, 340f, 68f, UiAccent, Color.white, Color.white, () => SwitchSiteView("inc"));
                    Guide(go.rectTransform, 10f, 0);
                }
                return;
            }
            if (view == "inc")
            {
                if (powerOff && offSiteStep >= 5)
                {
                    var go = TextButton(bar, "进入维护", "ui_enter", "进入设备维护", 20f, 18f, 340f, 68f, UiGood, Color.white, Color.white, RequestEnterService);
                    Guide(go.rectTransform, 10f, 0);
                }
                else if (!powerOff && onSiteStep >= 4)
                {
                    var go = TextButton(bar, "整理", "ui_next", "去场地整理", 20f, 18f, 340f, 68f, UiGood, Color.white, Color.white, RequestEnterCleanup);
                    Guide(go.rectTransform, 10f, 0);
                }
            }
        }

        // ------------------------------------------------------------ 侧栏步骤（图标 + 进度）

        void BuildOpsSide(bool powerOff)
        {
            var side = PanelBox(pageRoot, "侧栏", 1350f, 88f, 554f, 912f, UiPanel);
            if (powerOff)
            {
                bool[] done = { offMimicDone, noInsideSignHung, offSubStep >= 3, offSiteStep >= 3, offSiteStep >= 4, noCloseSignOnInc, false };
                string[] icons = { "ui_screen", "ui_fence", "ui_breaker", "tool_pen", "tool_groundwire", "sign_noclose", "ui_door" };
                AddOpsSteps(side.transform, icons, done);
            }
            else
            {
                bool[] done = { onMimicDone, !noCloseSignOnInc, onSiteStep >= 2, onSiteStep >= 3, onSiteStep >= 4, false };
                string[] icons = { "ui_screen", "sign_noclose", "tool_groundwire", "ui_breaker", "ui_fence", "ui_box" };
                AddOpsSteps(side.transform, icons, done);
            }
        }

        void AddOpsSteps(Transform parent, string[] icons, bool[] done)
        {
            int n = icons.Length;
            float rowH = 122f;
            bool activeSet = false;
            for (int i = 0; i < n; i++)
            {
                bool d = done[i];
                bool active = !d && !activeSet;
                if (active) activeSet = true;
                float ry = 26f + i * rowH;
                Color bg = d ? new Color(0.09f, 0.24f, 0.19f, 0.92f) : (active ? UiPanelHi : UiPanelSoft);
                var row = PanelBox(parent, "步骤" + i, 20f, ry, 514f, 108f, bg);
                var circle = CircleBox(row.transform, "圆", 62f, 54f, 76f, d ? new Color(0.11f, 0.34f, 0.25f, 1f) : new Color(1f, 1f, 1f, 0.07f));
                var ic = SpriteImg(circle.transform, "图标", icons[i], 14f, 14f, 48f, 48f);
                ic.color = d ? UiGood : (active ? UiWarn : UiMuted);
                if (d) CheckBadge(row.transform, 466f, 54f, 40f, true);
                else if (active)
                {
                    var ar = SpriteImg(row.transform, "当前", "ui_next", 438f, 40f, 40f, 28f);
                    ar.color = UiWarn;
                }
                var barBg = PanelBox(row.transform, "进度底", 122f, 46f, 290f, 14f, new Color(1f, 1f, 1f, 0.1f), true);
                var fill = At(barBg.transform, "进度", 0f, 0f, d ? 290f : (active ? 145f : 0f), 14f).gameObject.AddComponent<Image>();
                fill.sprite = whiteSprite;
                fill.color = d ? UiGood : UiWarn;
                fill.raycastTarget = false;
            }
        }

        // ============================================================ 小游戏：设备维护（拖扳手 / 拖毛刷）

        void BuildServicePage()
        {
            var stage = PanelBox(pageRoot, "舞台", 16f, 88f, 1320f, 800f, UiPanel);
            var fit = FitRect(LoadSprite("int_cap"), 20f, 20f, 840f, 760f);
            SpriteImg(stage.transform, "柜内", "int_cap", fit.x, fit.y, fit.w, fit.h);

            Vector2 hp = new Vector2(fit.x + ThermalAnchors[HotCab, HotPoint].x * fit.w, fit.y + ThermalAnchors[HotCab, HotPoint].y * fit.h);
            Vector2 dp = new Vector2(fit.x + DustAnchor.x * fit.w, fit.y + DustAnchor.y * fit.h);
            Vector2 nutPage = new Vector2(16f + hp.x, 88f + hp.y);
            Vector2 dustPage = new Vector2(16f + dp.x, 88f + dp.y);

            RectTransform hotTarget = null, dustTarget = null;
            if (!hotTagRemoved)
            {
                Image tag = null;
                tag = SpriteButton(stage.transform, "发热点牌", "tag_hot", hp.x - 44f, hp.y - 54f, 88f, 100f, () =>
                {
                    Vector2 from = CenterOf(tag.rectTransform);
                    bool before = hotTagRemoved;
                    MaintenanceClickHotTag();
                    if (!before && hotTagRemoved)
                        FlyIcon("tag_hot", from, new Vector2(from.x - 130f, from.y - 170f), 88f, 0.45f, 0.5f, () => Burst(from.x, from.y, 0));
                });
                hotTarget = tag.rectTransform;
            }
            else
            {
                var glowRt = At(stage.transform, "发热红晕", hp.x - 86f, hp.y - 86f, 172f, 172f);
                var glowImg = glowRt.gameObject.AddComponent<Image>();
                glowImg.sprite = glowSprite;
                glowImg.color = new Color(1f, 0.22f, 0.08f, 0.5f);
                glowImg.raycastTarget = false;
                heatGlowRt = glowRt;
                heatGlowImg = glowImg;
                glowRt.gameObject.SetActive(!nutTightened);

                var nutRt = At(stage.transform, "螺母", hp.x - 48f, hp.y - 48f, 96f, 96f);
                // 绕中心旋转，避免旋转时螺母从发热点位置偏开
                nutRt.pivot = new Vector2(0.5f, 0.5f);
                nutRt.anchoredPosition = new Vector2(hp.x, -hp.y);
                var nutImg = nutRt.gameObject.AddComponent<Image>();
                nutImg.sprite = LoadSprite("equip_terminal");
                nutImg.preserveAspect = true;
                nutImg.raycastTarget = true;
                nutImg.color = Color.white;
                var nb = nutRt.gameObject.AddComponent<Button>();
                nb.targetGraphic = nutImg;
                var cb = nb.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.18f, 1.12f, 1.05f, 1f);
                cb.pressedColor = new Color(0.85f, 0.8f, 0.75f, 1f);
                cb.fadeDuration = 0.05f;
                nb.colors = cb;
                nb.onClick.AddListener(() =>
                {
                    bool beforeDone = nutTightened;
                    int beforeTurns = nutTurns;
                    Vector2 c = CenterOf(nutRt);
                    MaintenanceClickNut();
                    if (!beforeDone && nutTightened) Burst(c.x, c.y, 0);
                    else if (nutTurns > beforeTurns) SparkBurst(c.x, c.y);
                    else if (nutTurns == beforeTurns) { Sfx(clipBad, 0.7f); Shake(nutRt); }
                });
                nutRt.localEulerAngles = new Vector3(0f, 0f, nutAngle);
                nutRectRt = nutRt;

                if (maintTool == "wrench" && !nutTightened)
                {
                    var wr = SpriteImg(nutRt, "扳手", "tool_wrench", -36f, -36f, 152f, 152f);
                    wr.color = Color.white;
                    wr.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    wr.rectTransform.anchoredPosition = new Vector2(40f, -40f);
                    wr.rectTransform.localEulerAngles = new Vector3(0f, 0f, -38f);
                }
                if (nutTightened)
                {
                    var ck = CircleBox(stage.transform, "完成", hp.x, hp.y, 46f, UiGood);
                    var cki = SpriteImg(ck.transform, "勾", "ui_check", 11f, 11f, 24f, 24f);
                    cki.color = Color.white;
                }
                else hotTarget = nutRt;
            }

            if (!dustTagRemoved)
            {
                Image dtag = null;
                dtag = SpriteButton(stage.transform, "积灰牌", "tag_dust", dp.x - 40f, dp.y - 52f, 80f, 92f, () =>
                {
                    Vector2 from = CenterOf(dtag.rectTransform);
                    bool before = dustTagRemoved;
                    MaintenanceClickDustTag();
                    if (!before && dustTagRemoved)
                        FlyIcon("tag_dust", from, new Vector2(from.x + 120f, from.y - 160f), 80f, 0.45f, 0.5f, () => Burst(from.x, from.y, 0));
                });
                dustTarget = dtag.rectTransform;
            }
            else
            {
                if (!dustCleaned)
                {
                    float remain = 1f - dustWipes / 4f;
                    var dustRt = At(stage.transform, "积灰", dp.x - 64f, dp.y - 40f, 128f, 80f);
                    var dustImg = dustRt.gameObject.AddComponent<Image>();
                    dustImg.sprite = glowSprite;
                    dustImg.color = new Color(0.68f, 0.68f, 0.64f, 0.9f * Mathf.Clamp01(remain));
                    dustImg.raycastTarget = true;
                    var db = dustRt.gameObject.AddComponent<Button>();
                    db.targetGraphic = dustImg;
                    db.onClick.AddListener(() =>
                    {
                        int before = dustWipes;
                        Vector2 c = CenterOf(dustRt);
                        MaintenanceClickDustArea();
                        if (dustCleaned && dustWipes > before) Burst(c.x, c.y, 0);
                        else if (dustWipes > before) SparkBurst(c.x, c.y);
                        else if (dustWipes == before) { Sfx(clipBad, 0.7f); Shake(dustRt); }
                    });
                    dustOverlayImg = dustImg;
                    if (maintTool == "brush")
                        brushPreviewImg = SpriteImg(stage.transform, "毛刷预览", "tool_brush", dp.x + 26f, dp.y - 14f, 110f, 110f);
                    dustTarget = dustRt;
                }
                else
                {
                    var ck = CircleBox(stage.transform, "完成", dp.x, dp.y, 46f, UiGood);
                    var cki = SpriteImg(ck.transform, "勾", "ui_check", 11f, 11f, 24f, 24f);
                    cki.color = Color.white;
                }
            }

            var info = PanelBox(stage.transform, "步骤卡", 876f, 20f, 424f, 760f, UiPanelSoft);
            string[] stepIcons = { "tag_hot", "tool_wrench", "tag_dust", "tool_brush", "ui_screen" };
            string[] stepNames = { "摘除发热点牌", "用扳手紧固螺母", "摘除积灰牌", "用毛刷清扫积灰", "完成设备维护" };
            bool[] stepDone = { hotTagRemoved, nutTightened, dustTagRemoved, dustCleaned, false };
            for (int i = 0; i < 5; i++)
            {
                bool d = stepDone[i];
                bool act = !d && (i == 0 || stepDone[i - 1]);
                float ry = 20f + i * 142f;
                Color bg = d ? new Color(0.09f, 0.24f, 0.19f, 0.92f) : (act ? UiPanelHi : UiPanelSoft);
                var row = PanelBox(info.transform, "步骤" + i, 18f, ry, 388f, 126f, bg);
                var circle = CircleBox(row.transform, "圆", 70f, 63f, 84f, d ? new Color(0.11f, 0.34f, 0.25f, 1f) : new Color(1f, 1f, 1f, 0.07f));
                var ic = SpriteImg(circle.transform, "图标", stepIcons[i], 16f, 16f, 52f, 52f);
                ic.color = d ? UiGood : (act ? UiWarn : UiMuted);
                Label(row.transform, "名称", stepNames[i], 128f, 14f, 210f, 34f, 22, d ? UiGood : (act ? UiInk : UiMuted), TextAnchor.MiddleLeft, true);
                if (d) CheckBadge(row.transform, 340f, 30f, 38f, true);
                var barBg = PanelBox(row.transform, "进度底", 132f, 62f, 180f, 14f, new Color(1f, 1f, 1f, 0.1f), true);
                float frac = i == 1 ? Mathf.Clamp01(nutTurns / 3f) : (i == 3 ? Mathf.Clamp01(dustWipes / 4f) : (d ? 1f : 0f));
                var fill = At(barBg.transform, "进度", 0f, 0f, 180f * frac, 14f).gameObject.AddComponent<Image>();
                fill.sprite = whiteSprite;
                fill.color = d ? UiGood : UiWarn;
                fill.raycastTarget = false;
            }

            var bar = PanelBox(pageRoot, "操作栏", 16f, 896f, 1320f, 104f, UiPanel);
            string[] tids = { "wrench", "brush", "screwdriver", "wirebrush" };
            string[] tkeys = { "tool_wrench", "tool_brush", "tool_screwdriver", "tool_wirebrush" };
            string[] tnames = { "活动扳手", "干燥毛刷", "螺丝刀", "钢丝刷" };
            RectTransform[] toolRects = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                string tid = tids[i];
                string tkey = tkeys[i];
                bool sel = maintTool == tid;
                Image c = null;
                c = PanelButton(bar.transform, "工具_" + tid, 20f + i * 162f, 8f, 152f, 88f,
                    sel ? new Color(0.12f, 0.30f, 0.48f, 0.96f) : UiPanelSoft, () =>
                    {
                        SelectMaintTool(tid);
                        Vector2 cc = CenterOf(c.rectTransform);
                        Burst(cc.x, cc.y, 3);
                    });
                toolRects[i] = c.rectTransform;
                SpriteImg(c.transform, "图标", tkey, 8f, 12f, 64f, 64f);
                Label(c.transform, "名称", tnames[i], 76f, 0f, 74f, 88f, 20, sel ? Color.white : UiInk, TextAnchor.MiddleLeft, true);
                if (sel) RingAround(bar.transform, c.rectTransform, 3f, UiGood);

                if (tid == "wrench")
                {
                    MakeDraggable(c, tkey, 120f, 120f, p =>
                    {
                        if (Vector2.Distance(p, nutPage) < 100f)
                        {
                            SelectMaintTool("wrench");
                            if (hotTagRemoved && !nutTightened)
                            {
                                int before = nutTurns;
                                MaintenanceClickNut();
                                if (nutTightened) Burst(nutPage.x, nutPage.y, 0);
                                else if (nutTurns > before) SparkBurst(nutPage.x, nutPage.y);
                                else FxBad(c.rectTransform);
                            }
                            else
                            {
                                Sfx(clipBad, 0.9f);
                                Burst(p.x, p.y, 1);
                            }
                        }
                        else
                        {
                            SelectMaintTool("wrench");
                        }
                    });
                }
                else if (tid == "brush")
                {
                    MakeDraggable(c, tkey, 120f, 120f, p =>
                    {
                        if (Vector2.Distance(p, dustPage) < 105f)
                        {
                            SelectMaintTool("brush");
                            if (nutTightened && dustTagRemoved && !dustCleaned)
                            {
                                int before = dustWipes;
                                MaintenanceClickDustArea();
                                if (dustCleaned) Burst(dustPage.x, dustPage.y, 0);
                                else if (dustWipes > before) SparkBurst(dustPage.x, dustPage.y);
                                else FxBad(c.rectTransform);
                            }
                            else
                            {
                                Sfx(clipBad, 0.9f);
                                Burst(p.x, p.y, 1);
                            }
                        }
                        else
                        {
                            SelectMaintTool("brush");
                        }
                    });
                }
            }

            if (!hotTagRemoved) Guide(hotTarget, 10f, 0);
            else if (!nutTightened)
            {
                if (maintTool != "wrench") Guide(toolRects[0], 8f, 0);
                else Guide(hotTarget, 10f, 0);
            }
            else if (!dustTagRemoved) Guide(dustTarget, 10f, 0);
            else if (!dustCleaned)
            {
                if (maintTool != "brush") Guide(toolRects[1], 8f, 0);
                else Guide(dustTarget, 10f, 0);
            }

            BuildServiceSide();
        }

        void AddBigScoreRow(Transform parent, float y, string iconKey, string name, bool done, float frac)
        {
            var row = PanelBox(parent, "任务项", 20f, y, 514f, 180f, done ? new Color(0.09f, 0.24f, 0.19f, 0.92f) : UiPanelSoft);
            var circle = CircleBox(row.transform, "圆", 90f, 90f, 116f, done ? new Color(0.11f, 0.34f, 0.25f, 1f) : new Color(1f, 1f, 1f, 0.07f));
            var ic = SpriteImg(circle.transform, "图标", iconKey, 22f, 22f, 72f, 72f);
            ic.color = done ? UiGood : UiMuted;
            Label(row.transform, "名称", name, 170f, 18f, 280f, 36f, 26, done ? UiGood : UiInk, TextAnchor.MiddleLeft, true);
            var barBg = PanelBox(row.transform, "条底", 170f, 66f, 260f, 20f, new Color(1f, 1f, 1f, 0.1f), true);
            var fill = At(barBg.transform, "填充", 0f, 0f, 260f * (done ? 1f : frac), 20f).gameObject.AddComponent<Image>();
            fill.sprite = whiteSprite;
            fill.color = done ? UiGood : UiWarn;
            fill.raycastTarget = false;
            if (done) CheckBadge(row.transform, 460f, 90f, 48f, true);
        }

        void BuildServiceSide()
        {
            var side = PanelBox(pageRoot, "侧栏", 1350f, 88f, 554f, 912f, UiPanel);
            AddBigScoreRow(side.transform, 26f, "tool_wrench", "紧固松动螺母", nutTightened, Mathf.Clamp01(nutTurns / 3f));
            AddBigScoreRow(side.transform, 236f, "tool_brush", "清扫柜内积灰", dustCleaned, Mathf.Clamp01(dustWipes / 4f));
            bool allDone = nutTightened && dustCleaned;
            Image next = null;
            next = TextButton(side.transform, "去送电", "ui_next", "完成维护 · 进入送电操作", 20f, 800f, 514f, 84f,
                allDone ? UiGood : new Color(0.16f, 0.22f, 0.30f, 1f), allDone ? Color.white : UiMuted, allDone ? Color.white : UiMuted, () =>
                {
                    if (!nutTightened || !dustCleaned)
                    {
                        Sfx(clipBad, 0.9f);
                        Burst(CenterOf(next.rectTransform).x, CenterOf(next.rectTransform).y, 1);
                        Shake(next.rectTransform);
                        return;
                    }
                    RequestGoPowerOnFromService();
                });
            if (allDone) Guide(next.rectTransform, 10f, 0);
        }

        // ============================================================ 小游戏：拖工具归位 + 清理杂物

        void BuildCleanupPage()
        {
            var left = PanelBox(pageRoot, "归位面板", 16f, 88f, 1250f, 904f, UiPanel);
            Vector2 trayPos = new Vector2(16f + 625f, 88f + 830f);
            Vector2 dropMin = new Vector2(16f + 325f, 88f + 740f);
            Vector2 dropMax = new Vector2(16f + 925f, 88f + 904f);
            var tray = PanelBox(left.transform, "托盘", 325f, 770f, 600f, 120f, new Color(1f, 1f, 1f, 0.04f));
            SpriteImg(tray.transform, "工具箱图", "equip_toolbox", 8f, 6f, 110f, 110f);
            Label(tray.transform, "托盘名", "工具箱", 130f, 14f, 200f, 34f, 24, UiMuted, TextAnchor.MiddleLeft, true);
            int placed = 0;
            for (int i = 0; i < cleanupPlaced.Length; i++) if (cleanupPlaced[i]) placed++;
            var tbar = PanelBox(tray.transform, "条", 130f, 52f, 444f, 16f, new Color(1f, 1f, 1f, 0.1f), true);
            var tfill = At(tbar.transform, "填充", 0f, 0f, 444f * placed / cleanupPlaced.Length, 16f).gameObject.AddComponent<Image>();
            tfill.sprite = whiteSprite;
            tfill.color = UiGood;
            tfill.raycastTarget = false;

            RectTransform firstItem = null;
            for (int i = 0; i < cleanupPlaced.Length; i++)
            {
                int ii = i;
                int col = i % 5, row = i / 5;
                float cx = 24f + col * 240f;
                float cy = 24f + row * 380f;
                bool done = cleanupPlaced[i];
                Image c = null;
                c = PanelButton(left.transform, "归位_" + i, cx, cy, 228f, 356f, done ? new Color(0.09f, 0.26f, 0.20f, 0.95f) : UiPanelSoft, () =>
                {
                    if (cleanupPlaced[ii]) return;
                    Vector2 from = CenterOf(c.rectTransform);
                    PlaceCleanupItem(ii);
                    FlyIcon(CleanupIcons[ii], from, trayPos, 100f, 0.3f, 0.4f, () => Burst(trayPos.x, trayPos.y - 24f, 0));
                });
                PanelBox(c.transform, "底", 42f, 44f, 144f, 128f, UiPlate);
                var ic = SpriteImg(c.transform, "图标", CleanupIcons[i], 50f, 42f, 128f, 128f);
                ic.color = done ? new Color(1f, 1f, 1f, 0.32f) : Color.white;
                Label(c.transform, "名称", CleanupNames[i], 0f, 190f, 228f, 44f, 24, done ? UiGood : UiInk, TextAnchor.MiddleCenter, true);
                if (done) CheckBadge(c.transform, 190f, 36f, 40f, true);
                if (!done)
                {
                    if (firstItem == null) firstItem = c.rectTransform;
                    MakeDraggable(c, CleanupIcons[i], 120f, 120f, p =>
                    {
                        if (cleanupPlaced[ii]) return;
                        if (p.x >= dropMin.x && p.x <= dropMax.x && p.y >= dropMin.y && p.y <= dropMax.y)
                        {
                            PlaceCleanupItem(ii);
                            FlyIcon(CleanupIcons[ii], p, trayPos, 100f, 0.3f, 0.4f, () => Burst(trayPos.x, trayPos.y - 24f, 0));
                        }
                        else
                        {
                            Sfx(clipClick, 0.4f);
                        }
                    });
                }
            }

            var right = PanelBox(pageRoot, "清理面板", 1280f, 88f, 624f, 904f, UiPanel);
            var trash = SpriteImg(right.transform, "清理标", "ui_trash", 24f, 14f, 44f, 44f);
            trash.color = UiAccentLight;
            Label(right.transform, "标题", "清理杂物", 78f, 12f, 300f, 48f, 28, UiInk, TextAnchor.MiddleLeft, true);
            string[] debrisIcons = { "debris_bag", "debris_tape", "debris_wire", "debris_cardboard" };
            string[] debrisNames = { "包装塑料袋", "废绝缘胶带", "线头碎屑", "纸箱碎块" };
            RectTransform firstDebris = null;
            for (int i = 0; i < debrisCleared.Length; i++)
            {
                int ii = i;
                bool done = debrisCleared[i];
                float cy = 80f + i * 156f;
                Image c = null;
                c = PanelButton(right.transform, "杂物_" + i, 24f, cy, 576f, 140f, done ? new Color(0.09f, 0.22f, 0.18f, 0.9f) : UiPanelSoft, () =>
                {
                    if (debrisCleared[ii]) return;
                    Vector2 from = CenterOf(c.rectTransform);
                    ClearDebris(ii);
                    Burst(from.x, from.y, 0);
                });
                if (!done)
                {
                    PanelBox(c.transform, "杂物底", 12f, 8f, 136f, 124f, new Color(0.72f, 0.76f, 0.80f, 0.95f));
                    SpriteImg(c.transform, "杂物", debrisIcons[i], 16f, 12f, 128f, 116f);
                    Label(c.transform, "名称", debrisNames[i], 164f, 0f, 340f, 140f, 26, UiInk, TextAnchor.MiddleLeft, true);
                    if (firstDebris == null) firstDebris = c.rectTransform;
                }
                else
                {
                    Label(c.transform, "名称", debrisNames[i], 164f, 0f, 340f, 140f, 26, UiGood, TextAnchor.MiddleLeft, true);
                    CheckBadge(c.transform, 520f, 70f, 44f, true);
                }
            }
            Image submit = null;
            submit = TextButton(right.transform, "交卷", "ui_check", "交卷 · 完成全部关卡", 24f, 760f, 576f, 84f, UiGood, Color.white, Color.white, () =>
            {
                bool allPlaced = true;
                foreach (bool b in cleanupPlaced) if (!b) allPlaced = false;
                bool allCleared = true;
                foreach (bool b in debrisCleared) if (!b) allCleared = false;
                if (!allPlaced || !allCleared)
                {
                    Sfx(clipBad, 0.9f);
                    Burst(CenterOf(submit.rectTransform).x, CenterOf(submit.rectTransform).y, 1);
                    Shake(submit.rectTransform);
                    return;
                }
                SubmitCleanupAndFinish();
            });
            if (firstItem != null) Guide(firstItem, 8f, 0);
            else if (firstDebris != null) Guide(firstDebris, 8f, 0);
            else Guide(submit.rectTransform, 10f, 0);
        }
    }
}
