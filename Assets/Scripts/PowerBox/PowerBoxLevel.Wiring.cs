using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PowerBox
{
    public partial class PowerBoxLevel
    {
        // =====================================================================
        //  接线：三色导线（红 L / 蓝 N / 黄绿 PE）
        // =====================================================================
        void BeginWiring()
        {
            stage = Stage.Wiring;
            panelFocus = true;
            SetStageVisible(false);
            StopBeep();
            Relayout();
            BuildTerminals();
            SelectWireColor(0);
            if (wiringPanel != null) wiringPanel.SetActive(true);
            if (mobileUi)
            {
                CloseOtherDrawers(3);
                bottomTarget = 1f;
                if (bottomTab != null) bottomTab.SetActive(true);
            }
            if (progressText != null)
            {
                progressText.text = "已安装 6 / 6 · 接线前准备";
                progressText.color = AccentBlue;
            }
            UpdateWireCount();
            BeginBendPrep();
        }

        void EndWiring()
        {
            stage = Stage.Placing;
            HideBendPrep();
            HideLabelStep();
            pliersMode = false;
            pliersHover = null;
            pliersSnap = 0f;
            if (pliersRoot != null) pliersRoot.gameObject.SetActive(false);
            screwMode = false;
            screwTarget = null;
            screwHover = null;
            screwTwist = 0f;
            if (screwdriverRig != null)
            {
                var sd = screwdriverRig.GetComponent<SpriteRenderer>();
                if (sd != null) sd.enabled = false;
            }
            UpdateScrewButton();
            UpdatePliersButton();
            wireStart = null;
            wireHover = null;
            HidePreview();
            ClearWires();
            if (wiringPanel != null) wiringPanel.SetActive(false);
            if (mobileUi)
            {
                bottomTarget = 0f;
                bottomOff = 0f;
                if (bottomTab != null) bottomTab.SetActive(false);
                if (mobileWiringRect != null) mobileWiringRect.anchoredPosition = bottomClosedPos;
            }
            for (int i = 0; i < terminals.Count; i++)
            {
                if (terminals[i].ring != null) Destroy(terminals[i].ring.gameObject);
                if (terminals[i].label != null) Destroy(terminals[i].label.gameObject);
                if (terminals[i].loopRing != null) Destroy(terminals[i].loopRing.gameObject);
            }
            terminals.Clear();
            panelFocus = false;
            SetStageVisible(true);
            Relayout();
        }

        /// <summary>接线端子：每个器件上下两端（多极开关按两极算）、接线端子排 6 位、接地排 2 位、进线 L/N/PE。</summary>
        void BuildTerminals()
        {
            for (int i = 0; i < terminals.Count; i++)
            {
                if (terminals[i].ring != null) Destroy(terminals[i].ring.gameObject);
                if (terminals[i].label != null) Destroy(terminals[i].label.gameObject);
                if (terminals[i].loopRing != null) Destroy(terminals[i].loopRing.gameObject);
            }
            terminals.Clear();
            pliersHover = null;

            for (int s = 0; s < 6; s++)
            {
                Part q = slotParts[s];
                if (q == null) continue;
                float topY = RAIL_Y + H * PANEL_SCALE * 0.40f;
                float botY = RAIL_Y - H * PANEL_SCALE * 0.40f;
                ScrewOffsets(q.kind, out float[] top, out float[] bot);
                for (int k = 0; k < top.Length; k++)
                    AddTerminal("S" + s + "T" + (k + 1), new Vector2(slotCx[s] + top[k] * q.width * PANEL_SCALE, topY));
                for (int k = 0; k < bot.Length; k++)
                    AddTerminal("S" + s + "B" + (k + 1), new Vector2(slotCx[s] + bot[k] * q.width * PANEL_SCALE, botY));
            }

            for (int i = 0; i < 6; i++)
            {
                float y = TERM_CY - TERM_H * 0.5f + TERM_H * (i + 0.5f) / 6f;
                AddTerminal("TB" + (i + 1), new Vector2(TERM_CX - 0.04f * PANEL_SCALE, y));
            }

            AddTerminal("PE1", new Vector2(GND_CX - 0.2625f * PANEL_SCALE, GND_CY));
            AddTerminal("PE2", new Vector2(GND_CX + 0.2625f * PANEL_SCALE, GND_CY));
            // 箱体接地螺钉：地排要单独接一根黄绿线过来
            AddTerminal("BODY_PE", new Vector2(BODY_CX, GND_CY));
            // 进线端子放在柜体左侧外面，并加“L 火线 / N 零线 / PE 地线”标签
            float inX = -7.45f;
            AddTerminal("IN_L", new Vector2(inX, PANEL_CY + (1.55f - 0.43f) * PANEL_SCALE));
            AddTerminal("IN_N", new Vector2(inX, PANEL_CY + (1.15f - 0.43f) * PANEL_SCALE));
            AddTerminal("IN_PE", new Vector2(inX, PANEL_CY + (0.75f - 0.43f) * PANEL_SCALE));
        }

        /// <summary>柜体左侧常驻的进线 L/N/PE 端子：不接线时也能看到标签和端子。</summary>
        void BuildInputTerminals()
        {
            if (worldRoot == null || uiFont == null) return;
            const float inX = -7.45f;
            AddInputStud("进线端子L", new Vector2(inX, PANEL_CY + (1.55f - 0.43f) * PANEL_SCALE), WireColors[0], "L 火线", WireColors[0]);
            AddInputStud("进线端子N", new Vector2(inX, PANEL_CY + (1.15f - 0.43f) * PANEL_SCALE), WireColors[1], "N 零线", WireColors[1]);
            AddInputStud("进线端子PE", new Vector2(inX, PANEL_CY + (0.75f - 0.43f) * PANEL_SCALE), Hex("#9BBF2E"), "PE 地线", Hex("#5C7A12"));
        }

        void AddInputStud(string name, Vector2 pos, Color color, string text, Color textColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(worldRoot, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
            go.transform.localScale = Vector3.one * 1.9f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetInputStudSprite();
            sr.color = color;
            sr.sortingOrder = 26;
            AddWorldLabel(name + "标签", text, new Vector2(pos.x - 1.00f, pos.y), 0.085f, textColor, 33);
        }

        /// <summary>常驻进线端子的小圆片（白色，用 SpriteRenderer.color 染成红/蓝/黄绿）。</summary>
        static Sprite inputStudSprite;
        static Sprite GetInputStudSprite()
        {
            if (inputStudSprite != null) return inputStudSprite;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    int i = y * n + x;
                    if (d > 30f) px[i] = new Color32(255, 255, 255, 0);
                    else if (d > 26f) px[i] = new Color32(255, 255, 255, 235);
                    else if (d > 21f) px[i] = new Color32(120, 126, 136, 255);
                    else px[i] = new Color32(255, 255, 255, 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            inputStudSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 400f);
            return inputStudSprite;
        }

        Terminal AddTerminal(string id, Vector2 local)
        {
            var go = new GameObject("端子_" + id);
            go.transform.SetParent(worldRoot, false);
            go.transform.localPosition = new Vector3(local.x, local.y, 0f);
            float scale = 1.6f;
            if (id == "IN_L" || id == "IN_N" || id == "IN_PE") scale = 2.8f;
            else if (id.StartsWith("S")) scale = 2.2f;
            else if (id.StartsWith("PE")) scale = 2.0f;
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetAnchorSprite();
            sr.sortingOrder = 27;
            var t = new Terminal { id = id, local = local, ring = sr, baseScale = scale };
            // 螺钉：接线前要先用螺丝刀拧松，拧松后能看出十字槽转了角度
            var screwGo = new GameObject("螺钉_" + id);
            screwGo.transform.SetParent(go.transform, false);
            screwGo.transform.localPosition = Vector3.zero;
            screwGo.transform.localScale = Vector3.one * 0.42f;
            var screwSr = screwGo.AddComponent<SpriteRenderer>();
            screwSr.sprite = GetScrewSprite();
            screwSr.sortingOrder = 28;
            t.screw = screwSr;
            // 拧松提示：套在端子圈外面的橙色圆环，小端子（零排/地排）上也能一眼看出
            var haloGo = new GameObject("拧松提示_" + id);
            haloGo.transform.SetParent(go.transform, false);
            haloGo.transform.localPosition = Vector3.zero;
            haloGo.transform.localScale = Vector3.one * 1.25f;
            var haloSr = haloGo.AddComponent<SpriteRenderer>();
            haloSr.sprite = GetLooseHaloSprite();
            haloSr.sortingOrder = 26;
            haloSr.enabled = false;
            t.looseHalo = haloSr;
            terminals.Add(t);
            return t;
        }

        static Sprite looseHaloSprite;

        /// <summary>拧松提示圈：96px 橙色圆环（带深色描边），白底/蓝圈/黄绿底上都醒目。</summary>
        static Sprite GetLooseHaloSprite()
        {
            if (looseHaloSprite != null) return looseHaloSprite;
            const int n = 96;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 edge = new Color32(190, 82, 0, 255);
            Color32 gold = new Color32(255, 158, 11, 255);
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    Color32 col = clear;
                    if (d >= 32f && d <= 46f)
                        col = (d < 35f || d > 43f) ? edge : gold;
                    px[y * n + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            looseHaloSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 400f);
            return looseHaloSprite;
        }

        /// <summary>十字槽螺钉贴图：拧紧 0°，拧松转 45° 变「×」。</summary>
        static Sprite GetScrewSprite()
        {
            if (screwSprite != null) return screwSprite;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = x - c, dy = y - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 col = new Color32(0, 0, 0, 0);
                    if (d <= 30f)
                        col = d > 26f ? new Color32(138, 148, 160, 255) : new Color32(201, 211, 222, 255);
                    if ((Mathf.Abs(dy) <= 2.6f && Mathf.Abs(dx) <= 16f) || (Mathf.Abs(dx) <= 2.6f && Mathf.Abs(dy) <= 16f))
                        col = new Color32(90, 100, 112, 255);
                    px[y * n + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            screwSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 400f);
            return screwSprite;
        }

        static Sprite GetAnchorSprite()
        {
            if (anchorSprite != null) return anchorSprite;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    int i = y * n + x;
                    if (d > 30f) px[i] = new Color32(255, 255, 255, 0);
                    else if (d > 24f) px[i] = new Color32(255, 255, 255, 235);
                    else if (d > 19f) px[i] = new Color32(37, 99, 235, 255);
                    else if (d > 6f) px[i] = new Color32(37, 99, 235, 55);
                    else px[i] = new Color32(255, 255, 255, 0);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            anchorSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 400f);
            return anchorSprite;
        }

        Vector3 DesignToWorld(Vector2 d)
        {
            return worldRoot != null ? worldRoot.TransformPoint(new Vector3(d.x, d.y, 0f)) : Vector3.zero;
        }

        Terminal NearestTerminal(Vector2 d, float radius)
        {
            Terminal best = null;
            float bestD = radius;
            for (int i = 0; i < terminals.Count; i++)
            {
                float dist = Vector2.Distance(terminals[i].local, d);
                if (dist <= bestD) { bestD = dist; best = terminals[i]; }
            }
            return best;
        }

        bool TryWiringPress(Vector2 screen)
        {
            Vector2 d = ScreenToDesign(screen);
            Terminal t = NearestTerminal(d, 0.44f);
            if (t != null)
            {
                if (!t.loose)
                {
                    ShowToast("这个端子的螺钉还拧着：点「螺丝刀」拧松（套橙圈）就能接线", ToastWarn, 3.0f);
                    return true;
                }
                if (wireStart == null)
                {
                    // 选起点：可以按住拖到另一个端子松手，也可以松手后再点另一个端子（点选式）
                    wireStart = t;
                    wireHover = null;
                    if (t.ring != null) t.ring.transform.localScale = Vector3.one * (t.baseScale * 1.45f);
                    EnsurePreview();
                    previewEnd = DesignToWorld(d);
                    UpdatePreviewLine(d);
                    ShowToast("起点 " + t.id + " · 按住拖到另一个端子，或再点另一个端子完成接线", ToastInfo, 2.8f);
                    return true;
                }
                if (wireStart == t)
                {
                    CancelWireDrag();
                    ShowToast("已取消接线起点", ToastInfo, 1.6f);
                    return true;
                }
                Terminal from = wireStart;
                if (AddWire(from, t)) CancelWireDrag();
                else if (from.ring != null) from.ring.transform.localScale = Vector3.one * (from.baseScale * 1.45f);
                return true;
            }
            // 正在选线时点到空白：先取消起点，不误删导线
            if (wireStart != null)
            {
                CancelWireDrag();
                ShowToast("已取消接线起点", ToastInfo, 1.6f);
                return true;
            }
            Wire w = NearestWire(d, 0.16f);
            if (w != null)
            {
                RemoveWire(w);
                ShowToast("已拆除一根导线", ToastInfo, 2.0f);
                return true;
            }
            return false;
        }

        // ---------------- 尖嘴钳：接地线末端绕圈 ----------------
        static bool IsGroundPeId(string id)
        {
            return id == "PE1" || id == "PE2";
        }

        Terminal NearestLoopTarget(Vector2 d)
        {
            Terminal best = null;
            float bestD = 0.44f;
            for (int i = 0; i < terminals.Count; i++)
            {
                Terminal t = terminals[i];
                if (!IsGroundPeId(t.id)) continue;
                float dist = Vector2.Distance(t.local, d);
                if (dist <= bestD) { bestD = dist; best = t; }
            }
            return best;
        }

        // ---------------- 接线前准备 ①：剥线钳剥开导线两端绝缘皮套 ----------------
        bool TryStripPress(Vector2 screen)
        {
            if (!bendPrepActive || !stripMode) return false;
            Vector2 d = ScreenToDesign(screen);
            Vector2 c = BendPrepCenter();
            float dl = Vector2.Distance(d, new Vector2(c.x + BendLeftAnchor.x, c.y + BendLeftAnchor.y));
            float dr = Vector2.Distance(d, new Vector2(c.x + BendRightAnchor.x, c.y + BendRightAnchor.y));
            const float reach = 1.0f;
            if (Mathf.Min(dl, dr) > reach)
            {
                ShowToast("用剥线钳点导线两端的绝缘皮套，把它剥开露出铜芯", ToastInfo, 2.4f);
                return true;
            }
            bool left = dl <= dr;
            if (left && stripLeftDone) { ShowToast("左端绝缘皮已经剥开了，再点右端", ToastInfo, 2.2f); return true; }
            if (!left && stripRightDone) { ShowToast("右端绝缘皮已经剥开了，再点左端", ToastInfo, 2.2f); return true; }
            StripEndAt(left);
            return true;
        }

        void StripEndAt(bool left)
        {
            if (left) { stripLeftDone = true; stripLeftPop = 1f; }
            else { stripRightDone = true; stripRightPop = 1f; }
            stripperSnap = 0.34f;
            UpdateBendCaption();
            if (stripLeftDone && stripRightDone)
                CompleteStripStep();
            else
                ShowToast(left ? "左端绝缘皮已剥开 · 再用剥线钳点右端" : "右端绝缘皮已剥开 · 再用剥线钳点左端", ToastGood, 2.4f);
        }

        void CompleteStripStep()
        {
            stripMode = false;
            stripperSnap = 0f;
            if (stripperRoot != null) stripperRoot.gameObject.SetActive(false);
            UpdateStripperButton();
            UpdateBendCaption();
            ShowToast("两端绝缘皮剥好了 · 点「尖嘴钳」，把露出的铜线头弯成圆环", ToastGood, 3.4f);
        }

        // ---------------- 接线前准备 ②：尖嘴钳把导线两端弯成圆环 ----------------
        bool TryBendPress(Vector2 screen)
        {
            if (!bendPrepActive) return false;
            Vector2 d = ScreenToDesign(screen);
            Vector2 c = BendPrepCenter();
            float dl = Vector2.Distance(d, new Vector2(c.x + BendLeftAnchor.x, c.y + BendLeftAnchor.y));
            float dr = Vector2.Distance(d, new Vector2(c.x + BendRightAnchor.x, c.y + BendRightAnchor.y));
            const float reach = 1.0f;
            if (Mathf.Min(dl, dr) > reach)
            {
                ShowToast("用尖嘴钳点导线两端的线头，把它弯成圆环", ToastInfo, 2.4f);
                return true;
            }
            bool left = dl <= dr;
            if (left && bendLeftDone) { ShowToast("左端已经弯成圆环了，再点右端", ToastInfo, 2.2f); return true; }
            if (!left && bendRightDone) { ShowToast("右端已经弯成圆环了，再点左端", ToastInfo, 2.2f); return true; }
            BendEndAt(left);
            return true;
        }

        void BendEndAt(bool left)
        {
            if (left) { bendLeftDone = true; bendLeftPop = 1f; }
            else { bendRightDone = true; bendRightPop = 1f; }
            pliersSnap = 0.34f;
            RefreshBendWire();
            UpdateBendCaption();
            if (bendLeftDone && bendRightDone)
                CompleteBendPrep();
            else
                ShowToast(left ? "左端线头已弯成圆环 · 再用尖嘴钳点右端" : "右端线头已弯成圆环 · 再用尖嘴钳点左端", ToastGood, 2.4f);
        }

        void BeginBendPrep()
        {
            bendPrepActive = true;
            bendLeftDone = false;
            bendRightDone = false;
            bendLeftPop = 0f;
            bendRightPop = 0f;
            bendDoneTimer = 0f;
            stripMode = false;
            stripLeftDone = false;
            stripRightDone = false;
            stripLeftPop = 0f;
            stripRightPop = 0f;
            stripSleeveL = 0f;
            stripSleeveR = 0f;
            stripperSnap = 0f;
            pliersMode = false;
            EnsureBendPrepRig();
            RefreshBendWire();
            ResetBendSleeves();
            UpdateBendCaption();
            if (bendPrepRoot != null)
            {
                Vector2 c = BendPrepCenter();
                bendPrepRoot.localPosition = new Vector3(c.x, c.y, 0f);
                bendPrepRoot.gameObject.SetActive(true);
            }
            if (pliersRoot != null) pliersRoot.gameObject.SetActive(false);
            if (stripperRoot != null) stripperRoot.gameObject.SetActive(false);
            UpdatePliersButton();
            UpdateStripperButton();
            ShowToast("安装完成 · 接线前准备：点「剥线钳」，把导线两端绝缘皮剥开", ToastInfo, 4.2f);
        }

        void CompleteBendPrep()
        {
            bendPrepActive = false;
            bendDoneTimer = 0.85f;       // 两端都是圆环的样子展示一下再收起
            pliersMode = false;
            pliersSnap = 0f;
            stripMode = false;
            stripperSnap = 0f;
            if (pliersRoot != null) pliersRoot.gameObject.SetActive(false);
            if (stripperRoot != null) stripperRoot.gameObject.SetActive(false);
            UpdatePliersButton();
            UpdateStripperButton();
            if (progressText != null)
            {
                progressText.text = "已安装 6 / 6 · 请接线";
                progressText.color = AccentBlue;
            }
            UpdateBendCaption();
            ShowToast("导线两端已弯成圆环 · 开始接线：先拧松螺钉，再选颜色接线", ToastGood, 3.6f);
        }

        void HideBendPrep()
        {
            bendPrepActive = false;
            bendLeftDone = false;
            bendRightDone = false;
            bendLeftPop = 0f;
            bendRightPop = 0f;
            bendDoneTimer = 0f;
            stripMode = false;
            stripLeftDone = false;
            stripRightDone = false;
            stripLeftPop = 0f;
            stripRightPop = 0f;
            stripSleeveL = 0f;
            stripSleeveR = 0f;
            stripperSnap = 0f;
            if (bendPrepRoot != null) bendPrepRoot.gameObject.SetActive(false);
            if (stripperRoot != null) stripperRoot.gameObject.SetActive(false);
            ResetBendSleeves();
            UpdatePliersButton();
            UpdateStripperButton();
        }

        /// <summary>把两端未剥的绝缘皮套恢复原样（盖住铜芯、贴回端头）。左端皮套沿 x 镜像，让平口搭在绝缘皮上、圆头朝线端。</summary>
        void ResetBendSleeves()
        {
            if (bendLeftSleeveSr != null)
            {
                bendLeftSleeveSr.gameObject.SetActive(true);
                bendLeftSleeveSr.transform.localPosition = Vector3.zero;
                bendLeftSleeveSr.transform.localRotation = Quaternion.identity;
                bendLeftSleeveSr.transform.localScale = new Vector3(-1f, 1f, 1f);
                bendLeftSleeveSr.color = Color.white;
            }
            if (bendRightSleeveSr != null)
            {
                bendRightSleeveSr.gameObject.SetActive(true);
                bendRightSleeveSr.transform.localPosition = Vector3.zero;
                bendRightSleeveSr.transform.localRotation = Quaternion.identity;
                bendRightSleeveSr.transform.localScale = Vector3.one;
                bendRightSleeveSr.color = Color.white;
            }
        }

        void RefreshBendWire()
        {
            if (bendLeftEndSr != null)
            {
                bendLeftEndSr.sprite = bendLeftDone ? bendRingEndSprite : bendStraightEndSprite;
                bendLeftEndSr.flipX = true;   // 端头贴图按右端画，左端镜像
            }
            if (bendRightEndSr != null)
            {
                bendRightEndSr.sprite = bendRightDone ? bendRingEndSprite : bendStraightEndSprite;
                bendRightEndSr.flipX = false;
            }
        }

        void UpdateBendCaption()
        {
            if (bendCaption == null) return;
            if (!bendPrepActive) bendCaption.text = "两端都弯成了圆环 · 准备开始接线";
            else if (!stripLeftDone || !stripRightDone)
            {
                if (stripLeftDone || stripRightDone) bendCaption.text = "再用剥线钳点另一端，把绝缘皮也剥开";
                else bendCaption.text = "接线前准备 · 先点「剥线钳」，剥开导线两端绝缘皮";
            }
            else if (bendLeftDone || bendRightDone) bendCaption.text = "再用尖嘴钳点另一端，把线头也弯成圆环";
            else bendCaption.text = "绝缘皮剥好了 · 点「尖嘴钳」把线头弯成圆环";
        }

        /// <summary>准备导线所在位置：当前可视区域正中（手机端扣掉底部接线条）。</summary>
        Vector2 BendPrepCenter()
        {
            float barPx = (mobileUi && bottomTab != null && bottomTab.activeSelf) ? MOBILE_BAR_H / 1080f * Screen.height : 0f;
            return ScreenToDesign(new Vector2(Screen.width * 0.5f, (Screen.height + barPx) * 0.5f));
        }

        void EnsureBendPrepRig()
        {
            if (bendPrepRoot != null) return;
            if (worldRoot == null) return;
            if (bendBackdropSprite == null) bendBackdropSprite = BuildBendBackdropSprite();
            if (bendBodySprite == null) bendBodySprite = BuildBendBodySprite();
            if (bendStraightEndSprite == null) bendStraightEndSprite = BuildBendEndSprite(false);
            if (bendRingEndSprite == null) bendRingEndSprite = BuildBendEndSprite(true);
            if (bendSleeveSprite == null) bendSleeveSprite = BuildBendSleeveSprite();

            var rootGo = new GameObject("接线前准备导线");
            rootGo.transform.SetParent(worldRoot, false);
            bendPrepRoot = rootGo.transform;

            bendBackdropSr = AddBendChild(bendPrepRoot, "准备卡片", bendBackdropSprite, 50, Vector2.zero);
            bendBodySr = AddBendChild(bendPrepRoot, "导线绝缘皮", bendBodySprite, 52, new Vector2(0f, BendWireY));
            bendLeftEndSr = AddBendChild(bendPrepRoot, "导线左端", bendStraightEndSprite, 53, new Vector2(-BendEndSpriteX, BendWireY));
            bendRightEndSr = AddBendChild(bendPrepRoot, "导线右端", bendStraightEndSprite, 53, new Vector2(BendEndSpriteX, BendWireY));
            // 端头没剥皮前套着绝缘皮套（盖住铜芯）；剥开后滑出淡出露出铜芯
            bendLeftSleeveSr = AddSleeveChild(bendLeftEndSr, "左端绝缘皮套");
            bendRightSleeveSr = AddSleeveChild(bendRightEndSr, "右端绝缘皮套");

            var capGo = new GameObject("准备提示");
            capGo.transform.SetParent(bendPrepRoot, false);
            capGo.transform.localPosition = new Vector3(0f, 0.86f, 0f);
            bendCaption = capGo.AddComponent<TextMesh>();
            bendCaption.font = uiFont;
            bendCaption.fontSize = 48;
            bendCaption.characterSize = 0.050f;
            bendCaption.anchor = TextAnchor.MiddleCenter;
            bendCaption.alignment = TextAlignment.Center;
            bendCaption.color = Hex("#1F2A37");
            var mr = capGo.GetComponent<MeshRenderer>();
            if (mr != null && uiFont != null)
            {
                mr.sharedMaterial = uiFont.material;
                mr.sortingOrder = 55;
            }
            rootGo.SetActive(false);
        }

        static SpriteRenderer AddBendChild(Transform parent, string name, Sprite sprite, int order, Vector2 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        static SpriteRenderer AddSleeveChild(SpriteRenderer endSr, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(endSr.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = bendSleeveSprite;
            sr.sortingOrder = 54;   // 盖在端头铜芯之上
            return sr;
        }

        /// <summary>准备卡片底：半透明白色圆角卡 + 柔和投影 + 浅边框（1060×330px @100PPU）。</summary>
        Sprite BuildBendBackdropSprite()
        {
            const int W = 1060, H = 330;
            var p = new PowerBoxPainter(W, H);
            p.RoundRect(530f, 152f, 498f, 144f, 46f, WithA(Color.black, 0.22f), WithA(Color.black, 0.08f));
            p.RoundRect(530f, 168f, 486f, 140f, 42f, new Color(0.97f, 0.98f, 0.99f, 0.97f), new Color(1f, 1f, 1f, 0.99f));
            p.RoundRectStroke(530f, 168f, 486f, 140f, 42f, 3f, Hex("#E2E8F0"));
            var s = Sprite.Create(p.ToTexture(), new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            s.name = "BendBackdrop";
            return s;
        }

        /// <summary>导线的黄绿绝缘皮（横放，560×120px @100PPU）。</summary>
        Sprite BuildBendBodySprite()
        {
            const int W = 560, H = 120;
            var p = new PowerBoxPainter(W, H);
            p.RoundRect(280f, 60f, 260f, 21f, 21f, Hex("#8EB02B"), Hex("#C9E06A"));
            p.RoundRect(280f, 71f, 232f, 4.5f, 4.5f, WithA(Color.white, 0f), WithA(Color.white, 0.42f));
            p.RoundRect(280f, 46f, 236f, 5f, 5f, WithA(Hex("#3F5A12"), 0.32f), WithA(Hex("#3F5A12"), 0f));
            var s = Sprite.Create(p.ToTexture(), new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            s.name = "BendWireBody";
            return s;
        }

        /// <summary>未剥的线头绝缘皮套（180×120px @100PPU → 1.8×1.2 单位）：与导线绝缘皮同色同粗，左端多盖住一小段绝缘皮圆角接缝，盖住端头铜芯；剥开后滑出消失。
        /// 画布局部：px 0 → -0.9、px 180 → +0.9；皮套本体覆盖 px 0..150（-0.9..+0.6，即从绝缘皮内 0.3 到线端 3.8），右端圆头。左端靠 scale.x=-1 镜像。</summary>
        Sprite BuildBendSleeveSprite()
        {
            const int W = 180, H = 120;
            var p = new PowerBoxPainter(W, H);
            Color a = Hex("#8EB02B"), b = Hex("#C9E06A");
            // 主体右端圆头（px 14..150），左端补平成平口压进绝缘皮里，盖住绝缘皮圆角肩部
            p.RoundRect(82f, 60f, 68f, 21f, 21f, a, b);
            p.RoundRect(39f, 60f, 39f, 21f, 2f, a, b);
            // 高光 / 暗边与导线绝缘皮同样起止：从平口处起画（小圆角直边），盖住绝缘皮高光末端后无缝接续
            p.RoundRect(73f, 71f, 73f, 4.5f, 2f, WithA(Color.white, 0f), WithA(Color.white, 0.42f));
            p.RoundRect(70f, 46f, 70f, 5f, 2f, WithA(Hex("#3F5A12"), 0.32f), WithA(Hex("#3F5A12"), 0f));
            var s = Sprite.Create(p.ToTexture(), new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            s.name = "BendWireSleeve";
            return s;
        }

        /// <summary>导线一端的露铜线头：直铜棒 / 弯成圆环（都按“右端”画，左端靠 flipX 镜像）。</summary>
        Sprite BuildBendEndSprite(bool ring)
        {
            const int W = 120, H = 120;
            var p = new PowerBoxPainter(W, H);
            Color dark = Hex("#B5762F"), light = Hex("#F2C48A");
            if (!ring)
            {
                // 直铜线头：左侧接绝缘皮（x=0 内侧），右侧是线头尖；左端补平盖住绝缘皮圆角肩部，不留缝
                p.RoundRect(60f, 60f, 52f, 13f, 13f, dark, light);
                p.RoundRect(22f, 60f, 22f, 13f, 2f, dark, light);
                p.RoundRect(58f, 67f, 42f, 3.5f, 3.5f, WithA(Color.white, 0f), WithA(Color.white, 0.45f));
            }
            else
            {
                // 弯成圆环：铜环偏外侧（右），一小段铜脖颈向左接绝缘皮
                p.Capsule(44f, 60f, 6f, 60f, 11f, dark);
                p.Capsule(42f, 64f, 8f, 64f, 3.5f, WithA(light, 0.9f));
                PaintRing(p, 72f, 60f, 28f, 14f, dark, light);
            }
            var s = Sprite.Create(p.ToTexture(), new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            s.name = ring ? "BendWireEndRing" : "BendWireEndStraight";
            return s;
        }

        /// <summary>在 SDF 画布上画一个抗锯齿圆环（铜线环），上亮下暗渐变。</summary>
        static void PaintRing(PowerBoxPainter p, float cx, float cy, float radius, float thick, Color dark, Color light)
        {
            float outer = radius + thick * 0.5f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - outer - 1f));
            int x1 = Mathf.Min(p.W - 1, Mathf.CeilToInt(cx + outer + 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - outer - 1f));
            int y1 = Mathf.Min(p.H - 1, Mathf.CeilToInt(cy + outer + 1f));
            for (int y = y0; y <= y1; y++)
            {
                float dy = y + 0.5f - cy;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - cx;
                    float d = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - radius) - thick * 0.5f;
                    float cov = Mathf.Clamp01(0.5f - d);
                    if (cov <= 0f) continue;
                    float t = Mathf.Clamp01((dy + outer) / (2f * outer));
                    Color c = Color.Lerp(dark, light, t);
                    p.Blend(y * p.W + x, c.r, c.g, c.b, c.a * cov);
                }
            }
        }

        void ToggleStripperMode()
        {
            if (!wiringReady) return;
            if (labelStepActive || labelStepDone)
            {
                ShowToast(labelStepActive ? "接线已校验正确：把两个标识贴好就完成了，剥线钳用不上" : "配电箱已经安装完成，点「重置」可重新开始", ToastInfo, 2.8f);
                return;
            }
            if (wiringDone) return;
            if (!bendPrepActive)
            {
                ShowToast("导线两端已经处理好了，直接拧松螺钉选线接线即可，用不到剥线钳了", ToastInfo, 2.8f);
                return;
            }
            if (stripLeftDone && stripRightDone)
            {
                ShowToast("两端绝缘皮已经剥好了 · 用尖嘴钳把线头弯成圆环", ToastInfo, 2.8f);
                return;
            }
            stripMode = !stripMode;
            if (stripMode)
            {
                // 和螺丝刀、尖嘴钳互斥
                if (screwMode)
                {
                    screwMode = false;
                    if (screwdriverRig != null)
                    {
                        var sr = screwdriverRig.GetComponent<SpriteRenderer>();
                        if (sr != null) sr.enabled = false;
                    }
                    UpdateScrewButton();
                }
                if (pliersMode)
                {
                    pliersMode = false;
                    if (pliersHover != null && pliersHover.ring != null)
                        pliersHover.ring.transform.localScale = Vector3.one * pliersHover.baseScale;
                    pliersHover = null;
                    pliersSnap = 0f;
                    if (pliersRoot != null) pliersRoot.gameObject.SetActive(false);
                    UpdatePliersButton();
                }
                CancelWireDrag();
                EnsureStripperRig();
                UpdateStripperButton();
                ShowToast("剥线钳已拿起 · 点导线左端 / 右端的绝缘皮套，把它剥开", ToastInfo, 3.4f);
            }
            else
            {
                stripperSnap = 0f;
                if (stripperRoot != null) stripperRoot.gameObject.SetActive(false);
                UpdateStripperButton();
                ShowToast("已放下剥线钳", ToastInfo, 1.8f);
            }
        }

        void UpdateStripperButton()
        {
            for (int i = 0; i < stripperBtnBgs.Count; i++)
                if (stripperBtnBgs[i] != null) stripperBtnBgs[i].color = stripMode ? Hex("#2563EB") : Hex("#F2F5F9");
            for (int i = 0; i < stripperBtnLabels.Count; i++)
            {
                if (stripperBtnLabels[i] == null) continue;
                stripperBtnLabels[i].text = mobileUi ? (stripMode ? "剥线钳 · 使用中" : "剥线钳 · 剥皮") : "剥线钳";
                stripperBtnLabels[i].color = stripMode ? Color.white : Hex("#1F2A37");
            }
        }

        void TogglePliersMode()
        {
            if (!wiringReady) return;
            if (labelStepActive || labelStepDone)
            {
                ShowToast(labelStepActive ? "接线已校验正确：把两个标识贴好就完成了，尖嘴钳用不上" : "配电箱已经安装完成，点「重置」可重新开始", ToastInfo, 2.8f);
                return;
            }
            if (wiringDone) return;
            if (bendPrepActive)
            {
                if (!(stripLeftDone && stripRightDone))
                {
                    ShowToast("先用「剥线钳」把导线两端的绝缘皮剥开，再用尖嘴钳弯圆", ToastInfo, 2.8f);
                    return;
                }
                pliersMode = !pliersMode;
                if (pliersMode)
                {
                    // 和剥线钳、螺丝刀互斥
                    if (stripMode)
                    {
                        stripMode = false;
                        stripperSnap = 0f;
                        if (stripperRoot != null) stripperRoot.gameObject.SetActive(false);
                        UpdateStripperButton();
                    }
                    if (screwMode)
                    {
                        screwMode = false;
                        if (screwdriverRig != null)
                        {
                            var sd = screwdriverRig.GetComponent<SpriteRenderer>();
                            if (sd != null) sd.enabled = false;
                        }
                        UpdateScrewButton();
                    }
                    CancelWireDrag();
                    EnsurePliersRig();
                    UpdatePliersButton();
                    ShowToast("尖嘴钳已拿起 · 点导线左端 / 右端的铜线头，把它弯成圆环", ToastInfo, 3.4f);
                }
                else
                {
                    pliersSnap = 0f;
                    if (pliersRoot != null) pliersRoot.gameObject.SetActive(false);
                    UpdatePliersButton();
                    ShowToast("已放下尖嘴钳", ToastInfo, 1.8f);
                }
                return;
            }
            pliersMode = false;
            UpdatePliersButton();
            ShowToast("导线两端已弯成圆环，直接拧松螺钉选线接线即可，用不到尖嘴钳了", ToastInfo, 2.8f);
        }

        void UpdatePliersButton()
        {
            for (int i = 0; i < pliersBtnBgs.Count; i++)
                if (pliersBtnBgs[i] != null) pliersBtnBgs[i].color = pliersMode ? Hex("#2563EB") : Hex("#F2F5F9");
            for (int i = 0; i < pliersBtnLabels.Count; i++)
            {
                if (pliersBtnLabels[i] == null) continue;
                pliersBtnLabels[i].text = mobileUi ? (pliersMode ? "尖嘴钳 · 使用中" : "尖嘴钳 · 弯线") : "尖嘴钳";
                pliersBtnLabels[i].color = pliersMode ? Color.white : Hex("#1F2A37");
            }
        }

        // ---------------- 螺丝刀：拧松 / 拧紧端子螺钉 ----------------
        bool HasWireOn(Terminal t)
        {
            for (int i = 0; i < wires.Count; i++)
                if (wires[i].a == t || wires[i].b == t) return true;
            return false;
        }

        void ToggleScrewMode()
        {
            if (!wiringReady) return;
            if (labelStepActive || labelStepDone)
            {
                ShowToast(labelStepActive ? "接线已校验正确：把两个标识贴好就完成了，螺丝刀用不上" : "配电箱已经安装完成，点「重置」可重新开始", ToastInfo, 2.8f);
                return;
            }
            if (bendPrepActive)
            {
                ShowToast("接线前准备：先用剥线钳剥皮、尖嘴钳弯圆线头，再拿螺丝刀拧松螺钉", ToastInfo, 2.8f);
                return;
            }
            screwMode = !screwMode;
            if (screwMode)
            {
                // 和尖嘴钳互斥
                if (pliersMode)
                {
                    pliersMode = false;
                    if (pliersHover != null && pliersHover.ring != null)
                        pliersHover.ring.transform.localScale = Vector3.one * pliersHover.baseScale;
                    pliersHover = null;
                    pliersSnap = 0f;
                    if (pliersRoot != null) pliersRoot.gameObject.SetActive(false);
                    UpdatePliersButton();
                }
                CancelWireDrag();
                EnsureScrewdriverRig();
                ShowToast("螺丝刀已拿起 · 点端子拧松（套橙圈），接好线再点一次拧紧", ToastInfo, 3.8f);
            }
            else
            {
                if (screwdriverRig != null)
                {
                    var sr = screwdriverRig.GetComponent<SpriteRenderer>();
                    if (sr != null) sr.enabled = false;
                }
                ShowToast("已放下螺丝刀", ToastInfo, 1.8f);
            }
            UpdateScrewButton();
        }

        void CancelWireDrag()
        {
            if (wireStart == null) return;
            if (wireStart.ring != null) wireStart.ring.transform.localScale = Vector3.one * wireStart.baseScale;
            if (wireHover != null && wireHover.ring != null && wireHover != wireStart)
                wireHover.ring.transform.localScale = Vector3.one * wireHover.baseScale;
            wireStart = null;
            wireHover = null;
            HidePreview();
        }

        bool TryScrewPress(Vector2 screen)
        {
            Vector2 d = ScreenToDesign(screen);
            Terminal t = NearestTerminal(d, 0.40f);
            if (t == null)
            {
                ShowToast("用螺丝刀点端子上的螺钉，把它拧松", ToastInfo, 2.4f);
                return true;
            }
            SetTerminalLoose(t, !t.loose);
            return true;
        }

        /// <summary>拧松 / 拧紧：拧松后才能接线，接完要再拧紧才算完工。</summary>
        void SetTerminalLoose(Terminal t, bool loose)
        {
            if (t == null) return;
            t.loose = loose;
            RefreshScrew(t);
            screwTarget = t;
            screwTwist = 0.42f;
            EnsureScrewdriverRig();
            InvalidateWiring();
            if (loose) ShowToast("螺钉已拧松（橙圈 ×）· 现在可以把导线接到 " + t.id, ToastGood, 2.6f);
            else ShowToast("螺钉已拧紧 · " + t.id, ToastGood, 2.2f);
        }

        /// <summary>螺钉外观：拧紧时钢灰色十字正放；拧松后放大一圈、转 45° 变成橙色「×」，并在端子圈外套橙色提示环。</summary>
        static void RefreshScrew(Terminal t)
        {
            if (t == null) return;
            t.screwAngle = t.loose ? -45f : 0f;
            if (t.screw != null)
            {
                t.screw.transform.localRotation = Quaternion.Euler(0f, 0f, t.screwAngle);
                t.screw.transform.localScale = Vector3.one * (t.loose ? 0.58f : 0.42f);
                t.screw.color = t.loose ? new Color(1f, 0.60f, 0.05f, 1f) : Color.white;
            }
            if (t.looseHalo != null) t.looseHalo.enabled = t.loose;
        }

        void EnsureScrewdriverRig()
        {
            if (screwdriverRig != null || worldRoot == null) return;
            Sprite sp = screwdriverPart != null && screwdriverPart.sr != null ? screwdriverPart.sr.sprite : null;
            if (sp == null) return;
            var go = new GameObject("螺丝刀工具");
            go.transform.SetParent(worldRoot, false);
            go.transform.localScale = screwdriverPart.sr.transform.localScale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = 34;
            sr.enabled = false;
            screwdriverRig = go.transform;
        }

        void UpdateScrewButton()
        {
            for (int i = 0; i < screwBtnBgs.Count; i++)
                if (screwBtnBgs[i] != null) screwBtnBgs[i].color = screwMode ? Hex("#2563EB") : Hex("#F2F5F9");
            for (int i = 0; i < screwBtnLabels.Count; i++)
            {
                if (screwBtnLabels[i] == null) continue;
                screwBtnLabels[i].text = mobileUi ? (screwMode ? "螺丝刀 · 使用中" : "螺丝刀 · 拧松") : "螺丝刀";
                screwBtnLabels[i].color = screwMode ? Color.white : Hex("#1F2A37");
            }
        }

        void UpdateScrewdriver(float dt)
        {
            if (screwdriverRig == null) return;
            if (screwTwist > 0f) screwTwist = Mathf.Max(0f, screwTwist - dt);
            bool show = wiringReady && screwMode;
            var sr = screwdriverRig.GetComponent<SpriteRenderer>();
            if (sr != null && sr.enabled != show) sr.enabled = show;
            Vector2 d = ScreenToDesign(PointerCompat.Screen);
            Terminal hover = show ? NearestTerminal(d, 0.40f) : null;
            if (hover != screwHover)
            {
                if (screwHover != null && screwHover.ring != null)
                    screwHover.ring.transform.localScale = Vector3.one * screwHover.baseScale;
                screwHover = hover;
            }
            if (!show)
            {
                if (screwHover != null && screwHover.ring != null)
                    screwHover.ring.transform.localScale = Vector3.one * screwHover.baseScale;
                screwHover = null;
                return;
            }
            if (screwHover != null && screwHover.ring != null)
                screwHover.ring.transform.localScale = Vector3.one * (screwHover.baseScale * 1.35f);
            bool twisting = screwTwist > 0f && screwTarget != null;
            if (twisting)
            {
                float k = 1f - screwTwist / 0.42f;
                screwdriverRig.localPosition = new Vector3(screwTarget.local.x + 0.46f, screwTarget.local.y + 0.62f, 0f);
                screwdriverRig.localRotation = Quaternion.Euler(0f, 0f, -38f + Mathf.Sin(k * Mathf.PI) * 32f);
            }
            else
            {
                screwdriverRig.localPosition = new Vector3(d.x + 0.46f, d.y + 0.62f, 0f);
                screwdriverRig.localRotation = Quaternion.Euler(0f, 0f, -38f);
            }
        }

        void UpdatePliers(float dt)
        {
            if (bendLeftPop > 0f) bendLeftPop = Mathf.Max(0f, bendLeftPop - dt * 3.2f);
            if (bendRightPop > 0f) bendRightPop = Mathf.Max(0f, bendRightPop - dt * 3.2f);
            if (bendDoneTimer > 0f)
            {
                bendDoneTimer -= dt;
                if (bendDoneTimer <= 0f)
                {
                    bendDoneTimer = 0f;
                    if (bendPrepRoot != null) bendPrepRoot.gameObject.SetActive(false);
                }
            }
            if (pliersSnap > 0f) pliersSnap = Mathf.Max(0f, pliersSnap - dt);

            // 准备导线始终摆在可视区域正中（转屏 / 换分辨率也自动跟随）
            if (bendPrepRoot != null && bendPrepRoot.gameObject.activeSelf)
            {
                Vector2 c = BendPrepCenter();
                bendPrepRoot.localPosition = new Vector3(c.x, c.y, 0f);
            }

            bool show = wiringReady && pliersMode && bendPrepActive;
            if (pliersRoot != null && pliersRoot.gameObject.activeSelf != show)
                pliersRoot.gameObject.SetActive(show);

            bool hoverL = false, hoverR = false;
            bool prepMode = wiringReady && bendPrepActive && (pliersMode || stripMode);
            if (prepMode)
            {
                Vector2 d = ScreenToDesign(PliersPointerScreen());
                Vector2 c = BendPrepCenter();
                float dl = Vector2.Distance(d, new Vector2(c.x + BendLeftAnchor.x, c.y + BendLeftAnchor.y));
                float dr = Vector2.Distance(d, new Vector2(c.x + BendRightAnchor.x, c.y + BendRightAnchor.y));
                const float reach = 1.0f;
                if (stripMode)
                {
                    if (dl <= reach && !stripLeftDone && dl <= dr) hoverL = true;
                    if (dr <= reach && !stripRightDone && dr < dl) hoverR = true;
                }
                else
                {
                    if (dl <= reach && !bendLeftDone && dl <= dr) hoverL = true;
                    if (dr <= reach && !bendRightDone && dr < dl) hoverR = true;
                }
                if (show && pliersRoot != null)
                {
                    float S = PLIERS_SPRITE_SCALE * PliersPrepScale;
                    pliersRoot.localScale = Vector3.one * S;
                    // 闭合钳口尖对准指针
                    pliersRoot.localPosition = new Vector3(d.x - PliersJawLocal.x * S, d.y - PliersJawLocal.y * S, 0f);
                    ApplyPliersPose();
                }
            }

            // 线头悬停放大 / 剥皮、弯好瞬间弹一下
            if (bendLeftEndSr != null)
                bendLeftEndSr.transform.localScale = Vector3.one * ((hoverL ? 1.16f : 1f) + 0.24f * bendLeftPop + 0.22f * stripLeftPop);
            if (bendRightEndSr != null)
                bendRightEndSr.transform.localScale = Vector3.one * ((hoverR ? 1.16f : 1f) + 0.24f * bendRightPop + 0.22f * stripRightPop);
        }

        // ---------------- 剥线钳：跟随指针剥开两端绝缘皮套 ----------------
        void EnsureStripperRig()
        {
            if (stripperRoot != null) return;
            if (worldRoot == null) return;
            if (stripperSprite == null) stripperSprite = LoadPliersSprite("pliers_stripper", StripperJawPivot);
            if (stripperSprite == null) return;
            var go = new GameObject("剥线钳光标");
            go.transform.SetParent(worldRoot, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = stripperSprite;
            sr.sortingOrder = 58;
            stripperRoot = go.transform;
            stripperRoot.localScale = Vector3.one * STRIPPER_SCALE;
            go.SetActive(false);
        }

        void UpdateStripper(float dt)
        {
            if (stripperSnap > 0f) stripperSnap = Mathf.Max(0f, stripperSnap - dt);
            if (stripLeftPop > 0f) stripLeftPop = Mathf.Max(0f, stripLeftPop - dt * 3.2f);
            if (stripRightPop > 0f) stripRightPop = Mathf.Max(0f, stripRightPop - dt * 3.2f);

            // 皮套剥开：沿端头方向滑出、轻微翘起并淡出，露出里面的铜芯
            if (bendLeftSleeveSr != null) ApplySleevePose(bendLeftSleeveSr, stripLeftDone, ref stripSleeveL, dt, -1f, true);
            if (bendRightSleeveSr != null) ApplySleevePose(bendRightSleeveSr, stripRightDone, ref stripSleeveR, dt, 1f, false);

            bool show = wiringReady && stripMode && bendPrepActive;
            if (stripperRoot != null && stripperRoot.gameObject.activeSelf != show)
                stripperRoot.gameObject.SetActive(show);
            if (show && stripperRoot != null)
            {
                Vector2 d = ScreenToDesign(PliersPointerScreen());
                stripperRoot.localScale = Vector3.one * STRIPPER_SCALE;
                // 剥线口对准指针
                stripperRoot.localPosition = new Vector3(d.x, d.y, 0f);
                float a = 0f;
                if (stripperSnap > 0f) a = Mathf.Sin(stripperSnap * 34f) * 5f * (stripperSnap / 0.34f);
                stripperRoot.localRotation = Quaternion.Euler(0f, 0f, a);
            }
        }

        void ApplySleevePose(SpriteRenderer sr, bool done, ref float anim, float dt, float dir, bool mirror)
        {
            anim = Mathf.MoveTowards(anim, done ? 1f : 0f, dt * 3.4f);
            if (anim >= 1f)
            {
                if (sr.gameObject.activeSelf) sr.gameObject.SetActive(false);
                return;
            }
            if (!sr.gameObject.activeSelf) sr.gameObject.SetActive(true);
            float e = anim * anim;
            sr.transform.localPosition = new Vector3(dir * 0.62f * e, 0.14f * e, 0f);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, dir * -16f * e);
            sr.color = new Color(1f, 1f, 1f, 1f - anim);
            float sc = 1f - 0.10f * e;
            sr.transform.localScale = new Vector3(mirror ? -sc : sc, sc, 1f);
        }

        void ApplyPliersPose()
        {
            // 钳口闭合：钳身B 闭合角 +25°；夹线瞬间钳口轻夹一下（开合抖动）
            float angleB = 25f;
            if (pliersSnap > 0f)
                angleB -= Mathf.Abs(Mathf.Sin(pliersSnap * 40f)) * 12f * (pliersSnap / 0.36f);
            if (pliersArmA != null) pliersArmA.localRotation = Quaternion.identity;
            if (pliersArmB != null) pliersArmB.localRotation = Quaternion.Euler(0f, 0f, angleB);
        }

        /// <summary>桌面鼠标悬停也要能跟随；手机没有鼠标时用 PointerCompat 的最后触摸位置。</summary>
        static Vector2 PliersPointerScreen()
        {
            if (Mouse.current != null) return Mouse.current.position.ReadValue();
            return PointerCompat.Screen;
        }

        void EnsurePliersRig()
        {
            if (pliersRoot != null) { ApplyPliersPose(); return; }
            if (worldRoot == null) return;
            if (pliersSpriteA == null) pliersSpriteA = LoadPliersSprite("pliers_a");
            if (pliersSpriteB == null) pliersSpriteB = LoadPliersSprite("pliers_b");
            // 戴白色棉手套握钳柄的手：轴心取握拳虎口中心，对齐钳柄中段
            if (pliersHandSprite == null) pliersHandSprite = LoadPliersSprite("pliers_hand", new Vector2(0.4183f, 0.8160f));
            if (pliersWireSprite == null) pliersWireSprite = BuildPliersWireSprite();
            var go = new GameObject("尖嘴钳光标");
            go.transform.SetParent(worldRoot, false);
            go.transform.localScale = Vector3.one * PLIERS_SPRITE_SCALE;
            // 准备导线卡片在 50~55 层，钳子要画在导线上面（56~59）
            if (pliersHandSprite != null)
            {
                pliersHand = CreatePliersArm(go.transform, "握钳的手", pliersHandSprite, 56);
                pliersHand.localPosition = new Vector3(PliersHandPos.x, PliersHandPos.y, 0f);
                pliersHand.localRotation = Quaternion.Euler(0f, 0f, PliersHandRot);
                pliersHand.localScale = Vector3.one * PliersHandScale;
            }
            if (pliersWireSprite != null)
            {
                pliersWire = CreatePliersArm(go.transform, "钳口夹住的地线线头", pliersWireSprite, 57);
                pliersWire.localPosition = new Vector3(PliersWireTipPos.x, PliersWireTipPos.y, 0f);
                pliersWire.localRotation = Quaternion.Euler(0f, 0f, PliersWireRot);
                pliersWire.gameObject.SetActive(false);     // 弯线准备不夹线，钳口直接去夹导线线头
            }
            bool any = false;
            if (pliersSpriteB != null)
            {
                pliersArmB = CreatePliersArm(go.transform, "下手柄上钳口", pliersSpriteB, 58);
                any = true;
            }
            if (pliersSpriteA != null)
            {
                pliersArmA = CreatePliersArm(go.transform, "上手柄下钳口", pliersSpriteA, 59);
                any = true;
            }
            pliersRoot = go.transform;
            if (!any) { pliersRoot.gameObject.SetActive(false); return; }
            ApplyPliersPose();
            go.SetActive(false);
        }

        /// <summary>钳口夹住的地线线头：左端露铜（插进端子），右端黄绿绝缘皮（夹在钳口里）。ppu=100 与钳身贴图同尺度。</summary>
        static Sprite BuildPliersWireSprite()
        {
            if (pliersWireSprite != null) return pliersWireSprite;
            const int W = 620, H = 40;
            var p = new PowerBoxPainter(W, H);
            // 露铜线芯（PowerBoxPainter 第一个颜色偏下/暗，第二个偏上/亮）
            p.RoundRect(279f, 20f, 277f, 9.5f, 9.5f, Hex("#C6843E"), Hex("#F2C48A"));
            p.RoundRect(279f, 24.5f, 250f, 2.2f, 2.2f, WithA(Color.white, 0f), WithA(Color.white, 0.42f));
            // 黄绿绝缘皮
            p.RoundRect(561f, 20f, 55f, 13.5f, 13.5f, Hex("#8EB02B"), Hex("#D2E67A"));
            p.RoundRect(558f, 26f, 40f, 3f, 3f, WithA(Color.white, 0f), WithA(Color.white, 0.40f));
            // 轴心放在左端铜芯尖（x=2px）：子节点坐标原点即露铜线头尖端
            pliersWireSprite = Sprite.Create(p.ToTexture(), new Rect(0, 0, W, H), new Vector2(2f / W, 0.5f), 100f);
            pliersWireSprite.name = "PliersWire";
            return pliersWireSprite;
        }

        static Transform CreatePliersArm(Transform parent, string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return go.transform;
        }

        static Sprite LoadPliersSprite(string resName, Vector2? pivot = null)
        {
            Texture2D tex = Resources.Load<Texture2D>("PowerBox/" + resName);
            if (tex == null)
            {
                Sprite s = Resources.Load<Sprite>("PowerBox/" + resName);
                if (s != null) tex = s.texture;
            }
            if (tex == null) return null;
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), pivot ?? new Vector2(0.316629f, 0.497196f), 100f);
        }

        static Sprite GetLoopRingSprite()
        {
            if (loopRingSprite != null) return loopRingSprite;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            Color32 body = new Color32(155, 191, 46, 255);
            Color32 dark = new Color32(92, 122, 18, 255);
            Color32 clear = new Color32(0, 0, 0, 0);
            Vector2 c = new Vector2((n - 1) * 0.5f, (n - 1) * 0.5f);
            Vector2 tailDir = new Vector2(Mathf.Cos(205f * Mathf.Deg2Rad), Mathf.Sin(205f * Mathf.Deg2Rad));
            Vector2 t0 = c + tailDir * 48f, t1 = c + tailDir * 61f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float d = Vector2.Distance(p, c);
                    Color32 col = clear;
                    if (d <= 52f && d >= 34f)
                        col = (d > 48f || d < 38f) ? dark : body;
                    else
                    {
                        float td = DistancePointSegment(p, t0, t1);
                        if (td <= 5.5f) col = td > 3.5f ? dark : body;
                    }
                    px[y * n + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            loopRingSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 200f);
            return loopRingSprite;
        }

        void EnsureLoopRing(Terminal t)
        {
            if (t.loopRing == null)
            {
                var go = new GameObject("绕圈_" + t.id);
                go.transform.SetParent(worldRoot, false);
                go.transform.localPosition = new Vector3(t.local.x, t.local.y, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = GetLoopRingSprite();
                sr.sortingOrder = 28;
                t.loopRing = sr;
            }
            t.loopRing.enabled = true;
        }

        /// <summary>接线时指针位置：桌面有鼠标就取鼠标实时位置（没按住时预览线也能跟着走），触摸用 PointerCompat。</summary>
        static Vector2 WiringPointerScreen()
        {
            if (Mouse.current != null) return Mouse.current.position.ReadValue();
            return PointerCompat.Screen;
        }

        void UpdateWiringDrag()
        {
            if (!wiringReady || wireStart == null || pliersMode || screwMode) return;
            Vector2 d = ScreenToDesign(WiringPointerScreen());
            previewEnd = DesignToWorld(d);
            Terminal t = NearestTerminal(d, 0.44f);
            if (t != wireHover)
            {
                if (wireHover != null && wireHover.ring != null) wireHover.ring.transform.localScale = Vector3.one * wireHover.baseScale;
                wireHover = t;
                if (wireHover != null && wireHover.ring != null)
                    wireHover.ring.transform.localScale = Vector3.one * (wireHover.baseScale * (wireHover == wireStart ? 1.45f : 1.3f));
            }
            UpdatePreviewLine(d);
            if (PointerCompat.ReleasedThisFrame)
            {
                if (wireHover != null && wireHover != wireStart)
                {
                    Terminal from = wireStart, to = wireHover;
                    if (AddWire(from, to)) CancelWireDrag();
                    else if (from.ring != null) from.ring.transform.localScale = Vector3.one * (from.baseScale * 1.45f);
                }
                // 没拖到另一个端子上就松手：保留起点和预览线，改成点选式——再点另一个已拧松的端子即可接线
            }
        }

        void UpdateWires()
        {
            for (int i = 0; i < wires.Count; i++) UpdateWireLine(wires[i]);
        }

        /// <summary>导线用下垂的贝塞尔曲线，端子在两端跟着器件走。</summary>
        void UpdateWireLine(Wire w)
        {
            if (w.line == null) return;
            Vector3 p0 = DesignToWorld(w.a.local);
            Vector3 p3 = DesignToWorld(w.b.local);
            float k2 = worldRoot != null ? worldRoot.lossyScale.y : 1f;
            float sag = Mathf.Clamp(0.18f + Vector2.Distance(w.a.local, w.b.local) * 0.10f, 0.18f, 0.65f) * k2;
            Vector3 p1 = p0 + Vector3.down * sag;
            Vector3 p2 = p3 + Vector3.down * sag;
            int n = w.line.positionCount;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                float u = 1f - t;
                Vector3 p = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
                w.line.SetPosition(i, p);
            }
        }

        /// <summary>接一根导线；成功返回 true。失败时给出提示并返回 false（调用方据此决定是否保留起点）。</summary>
        bool AddWire(Terminal a, Terminal b)
        {
            if (a == null || b == null || a == b) return false;
            // 螺钉必须先拧松才能压线
            if (!a.loose || !b.loose)
            {
                string tight = !a.loose ? a.id : b.id;
                ShowToast("螺钉还没拧松：先用螺丝刀把 " + tight + " 的螺钉拧松再接线", ToastWarn, 3.4f);
                return false;
            }
            InvalidateWiring();
            for (int i = 0; i < wires.Count; i++)
            {
                if ((wires[i].a == a && wires[i].b == b) || (wires[i].a == b && wires[i].b == a))
                {
                    ShowToast("这两个端子之间已经接好导线了", ToastWarn, 2.2f);
                    return false;
                }
            }
            var w = new Wire
            {
                a = a,
                b = b,
                color = wireColor,
                line = MakeWireLine("导线_" + WireColorNames[wireColor], WireColors[wireColor], 0.07f, 21)
            };
            wires.Add(w);
            UpdateWireLine(w);
            UpdateWireCount();
            ShowToast("接好一根 · " + WireColorNames[wireColor], ToastGood, 2.2f);
            return true;
        }

        void RemoveWire(Wire w)
        {
            if (w == null) return;
            InvalidateWiring();
            wires.Remove(w);
            if (w.line != null) Destroy(w.line.gameObject);
            UpdateWireCount();
        }

        void ClearWires()
        {
            InvalidateWiring();
            for (int i = 0; i < wires.Count; i++)
                if (wires[i].line != null) Destroy(wires[i].line.gameObject);
            wires.Clear();
            ResetLoops();
            UpdateWireCount();
        }

        /// <summary>清除所有接地端子的绕圈状态。</summary>
        void ResetLoops()
        {
            for (int i = 0; i < terminals.Count; i++)
            {
                Terminal t = terminals[i];
                t.looped = false;
                t.loose = false;
                RefreshScrew(t);
                if (t.loopRing != null) t.loopRing.enabled = false;
                if (t == pliersHover && t.ring != null) t.ring.transform.localScale = Vector3.one * t.baseScale;
            }
        }

        Wire NearestWire(Vector2 d, float radius)
        {
            Wire best = null;
            float bestD = radius;
            for (int i = 0; i < wires.Count; i++)
            {
                float dist = WireDistance(wires[i], d);
                if (dist <= bestD) { bestD = dist; best = wires[i]; }
            }
            return best;
        }

        float WireDistance(Wire w, Vector2 p)
        {
            Vector2 p0 = w.a.local, p3 = w.b.local;
            float sag = Mathf.Clamp(0.18f + Vector2.Distance(p0, p3) * 0.10f, 0.18f, 0.65f);
            Vector2 p1 = p0 + new Vector2(0f, -sag);
            Vector2 p2 = p3 + new Vector2(0f, -sag);
            float best = 1e9f;
            Vector2 prev = p0;
            const int seg = 16;
            for (int i = 1; i <= seg; i++)
            {
                float t = i / (float)seg, u = 1f - t;
                Vector2 cur = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
                best = Mathf.Min(best, DistancePointSegment(p, prev, cur));
                prev = cur;
            }
            return best;
        }

        static float DistancePointSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len = ab.sqrMagnitude;
            float t = len > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        void EnsurePreview()
        {
            if (previewLine == null)
                previewLine = MakeWireLine("接线预览", WireColors[wireColor], 0.065f, 22);
            previewLine.startColor = previewLine.endColor = WireColors[wireColor];
            previewLine.enabled = true;
        }

        void UpdatePreviewLine(Vector2 d)
        {
            if (previewLine == null || wireStart == null) return;
            Vector3 p0 = DesignToWorld(wireStart.local);
            Vector3 p3 = previewEnd;
            float k2 = worldRoot != null ? worldRoot.lossyScale.y : 1f;
            float sag = Mathf.Clamp(0.18f + Vector2.Distance(wireStart.local, d) * 0.10f, 0.18f, 0.65f) * k2;
            Vector3 p1 = p0 + Vector3.down * sag;
            Vector3 p2 = p3 + Vector3.down * sag;
            int n = previewLine.positionCount;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1), u = 1f - t;
                Vector3 p = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
                previewLine.SetPosition(i, p);
            }
        }

        void HidePreview()
        {
            if (previewLine != null) previewLine.enabled = false;
        }

        LineRenderer MakeWireLine(string name, Color color, float width, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(worldRoot, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 22;
            lr.startWidth = lr.endWidth = width;
            lr.numCapVertices = 8;
            lr.numCornerVertices = 4;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.startColor = lr.endColor = color;
            lr.sortingOrder = order;
            if (wireMaterial == null) wireMaterial = new Material(Shader.Find("Sprites/Default"));
            lr.material = wireMaterial;
            return lr;
        }

        void SelectWireColor(int idx)
        {
            if (bendPrepActive)
            {
                ShowToast("接线前准备：先剥线、弯圆导线两端，再选颜色接线", ToastInfo, 2.8f);
                return;
            }
            if (labelStepActive || labelStepDone)
            {
                ShowToast(labelStepActive ? "内部接线已校验正确：把接地标识、零排标识贴好就完成了" : "配电箱已经安装完成，点「重置」可重新开始", ToastInfo, 2.8f);
                return;
            }
            // 选了导线颜色就是要接线：自动把螺丝刀放下，否则点端子只会去拧螺钉，看起来像“接不了线”
            if (pliersMode) TogglePliersMode();
            if (screwMode) ToggleScrewMode();
            wireColor = Mathf.Clamp(idx, 0, WireColors.Length - 1);
            if (wireSelBars != null)
                for (int i = 0; i < wireSelBars.Length; i++)
                    if (wireSelBars[i] != null) wireSelBars[i].enabled = i == wireColor;
            for (int i = 0; i < wireColorBtnBgs.Count; i++)
                if (wireColorBtnBgs[i] != null) wireColorBtnBgs[i].color = i == wireColor ? Hex("#DCEBFF") : Hex("#F2F5F9");
            if (previewLine != null) previewLine.startColor = previewLine.endColor = WireColors[wireColor];
            ShowToast("已选择导线：" + WireColorNames[wireColor] + " · 点两个已拧松的端子接线", ToastInfo, 2.6f);
        }

        void InvalidateWiring()
        {
            if (stage != Stage.Checked) return;
            stage = Stage.Wiring;
            if (progressText != null)
            {
                progressText.text = "已安装 6 / 6 · 请接线";
                progressText.color = AccentBlue;
            }
        }

        void UpdateWireCount()
        {
            if (wireCountText != null) wireCountText.text = "已接 " + wires.Count + " 根";
        }

        // ---------------- 任务提示：当前该做什么 ----------------
        static readonly string[] StepLines =
        {
            "①蜂鸣档测器件，合格才能上导轨",
            "②对照电路图把器件按顺序拖到导轨",
            "③剥线钳剥皮、尖嘴钳弯圆线头，螺丝刀拧松→接线→拧紧",
            "④地排再接一根黄绿线到箱体接地螺钉",
            "⑤校验接线，最后给零排、地排贴标识"
        };

        /// <summary>左侧说明卡（手机端为左抽屉）里的步骤列表：当前步骤只改字色为蓝色（不增删字符，避免换行变化）。</summary>
        void ApplyStepsHighlight(int hl)
        {
            if (stepsText == null || hl == lastStepsHl) return;
            lastStepsHl = hl;
            string s = "";
            for (int i = 0; i < StepLines.Length; i++)
            {
                if (i > 0) s += "\n";
                s += (i + 1 == hl) ? "<color=#2563EB>" + StepLines[i] + "</color>" : "<color=#475467>" + StepLines[i] + "</color>";
            }
            stepsText.text = s;
        }

        /// <summary>已接对的红/蓝/黄绿线数量（对照 CheckWiring 的 14 处必接回路）。</summary>
        int WiresDoneCount(out int red, out int blue, out int green)
        {
            red = blue = green = 0;
            if (HasWire(0, "IN_L", "S0T1")) red++;
            if (HasWire(0, "S0B1", "S1T1")) red++;
            if (HasWire(0, "S0B1", "S2T1")) red++;
            if (HasWire(0, "S0B1", "S3T1")) red++;
            if (HasWire(0, "S0B1", "S4T1")) red++;
            if (HasWire(0, "S0B1", "S5T1")) red++;
            if (HasWire(1, "IN_N", "S0T2")) blue++;
            if (HasWireAny(1, "S0B2", TbIds)) blue++;
            if (HasWireAny(1, "S1T2", TbIds)) blue++;
            if (HasWireAny(1, "S2T2", TbIds)) blue++;
            if (HasWireAny(1, "S3T2", TbIds)) blue++;
            if (HasWireAny(2, "IN_PE", PeIds)) green++;
            if (HasWireAny(2, "S1B1", PeIds)) green++;
            if (HasWireAny(2, "BODY_PE", PeIds)) green++;
            return red + blue + green;
        }

        /// <summary>手机端左上角常驻“任务”卡：实时显示当前该做的一步，跟着阶段/计数刷新。</summary>
        void BuildMobileTaskCard(Transform parent, float insL, float insT)
        {
            var card = MakeCard(parent, "任务卡", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(8f + insL, -6f - insT), new Vector2(240f, 158f), new Color(1f, 1f, 1f, 0.96f));
            taskCardRect = card;
            card.SetAsFirstSibling(); // 垫在抽屉/把手下面：左抽屉拉出时盖住它，不抢视线
            MakeImage(card, "色条", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(11f, -10f), new Vector2(5f, 26f), Hex("#2563EB"));
            MakeLabel(card, "标题", "任务", 26, Hex("#1B2733"), TextAnchor.MiddleLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -6f), new Vector2(200f, 32f));
            taskStepText = MakeLabel(card, "当前任务", "", 28, Hex("#1F2A37"), TextAnchor.UpperLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -40f), new Vector2(216f, 112f));
        }

        void UpdateTaskHint()
        {
            if (taskStepText == null && stepsText == null) return;
            int tested = 0, placed = 0, looseTotal = 0, looseWired = 0;
            int red = 0, blue = 0, green = 0, wDone = 0;
            bool orderOk = false;
            if (wiringReady)
            {
                wDone = WiresDoneCount(out red, out blue, out green);
                for (int i = 0; i < terminals.Count; i++)
                {
                    Terminal t = terminals[i];
                    if (!t.loose) continue;
                    looseTotal++;
                    if (HasWireOn(t)) looseWired++;
                }
            }
            else
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    Part p = parts[i];
                    if (p.kind >= 0 && p.tested) tested++;
                }
                for (int s = 0; s < 6; s++)
                    if (slotParts[s] != null) placed++;
                if (placed == 6)
                {
                    orderOk = true;
                    for (int s = 0; s < 6; s++)
                        if (slotParts[s] == null || slotParts[s].kind != SlotTargetKind[s]) { orderOk = false; break; }
                }
            }

            long sig = (wiringReady ? 1L : 0L) | (wiringDone ? 2L : 0L) | ((long)tested << 2) | ((long)placed << 6) | ((long)wDone << 10)
                | ((long)looseTotal << 15) | ((long)looseWired << 20) | ((orderOk ? 1L : 0L) << 25)
                | ((bendPrepActive ? 1L : 0L) << 26)
                | ((stripLeftDone ? 1L : 0L) << 27) | ((stripRightDone ? 1L : 0L) << 28)
                | ((bendLeftDone ? 1L : 0L) << 29) | ((bendRightDone ? 1L : 0L) << 30)
                | ((labelStepActive ? 1L : 0L) << 31) | ((groundLabelPasted ? 1L : 0L) << 32) | ((labelStepDone ? 1L : 0L) << 33);
            if (sig == lastTaskSig) return;
            lastTaskSig = sig;

            int hl;
            string body;
            if (labelStepDone)
            {
                hl = 5;
                body = "⑤ 接线正确 · 标识已贴\n配电箱安装完成！";
            }
            else if (labelStepActive)
            {
                hl = 5;
                if (!groundLabelPasted)
                    body = "⑤ 校验通过 · 贴标识\n点「接地标识」贴地排\n再贴「零排标识」";
                else
                    body = "⑤ 最后贴零排标识\n点零排标识或零排\n贴好就完成";
            }
            else if (wiringDone)
            {
                hl = 5;
                body = "接线正确\n安装完成！";
            }
            else if (wiringReady)
            {
                hl = 3;
                if (bendPrepActive)
                {
                    if (!stripLeftDone && !stripRightDone)
                        body = "③ 接线前准备\n点「剥线钳」\n剥开两端绝缘皮";
                    else if (!stripLeftDone)
                        body = "③ 已剥开右端\n再用剥线钳点\n左端绝缘皮";
                    else if (!stripRightDone)
                        body = "③ 已剥开左端\n再用剥线钳点\n右端绝缘皮";
                    else if (!bendLeftDone && !bendRightDone)
                        body = "③ 绝缘皮剥好了\n点「尖嘴钳」\n把两端弯成圆环";
                    else if (!bendLeftDone)
                        body = "③ 已弯好右端\n再用尖嘴钳点\n左端线头弯圆";
                    else if (!bendRightDone)
                        body = "③ 已弯好左端\n再用尖嘴钳点\n右端线头弯圆";
                    else
                        body = "③ 两端已弯圆\n准备开始接线";
                }
                else if (wDone >= 14)
                {
                    if (looseWired > 0)
                        body = "④ 拧紧螺钉\n螺丝刀点橙圈处\n还剩 " + looseWired + " 个没拧紧";
                    else
                    {
                        hl = 5;
                        body = "⑤ 点检查接线\n校验回路";
                    }
                }
                else if (looseTotal == 0)
                    body = "③ 拧松螺钉\n拿螺丝刀点端子\n变橙圈可接线";
                else if (wDone == 0)
                    body = "③ 选导线颜色\n点两个已拧松\n端子即可接线";
                else
                    body = "③ 接线 " + wDone + "/14 根\n选颜色点两个\n已拧松的端子";
            }
            else
            {
                if (tested < 6)
                {
                    hl = 1;
                    body = "① 测器件 " + tested + "/6\n旋钮转蜂鸣档\n红黑表笔检测";
                }
                else if (placed < 6)
                {
                    hl = 2;
                    body = "② 拖上导轨 " + placed + "/6\n按参考图排顺序";
                }
                else if (!orderOk)
                {
                    hl = 2;
                    body = "② 顺序不对\n把放错的器件\n拖到对方槽互换";
                }
                else
                {
                    hl = 2;
                    body = "② 排列正确\n准备接线…";
                }
            }
            ApplyStepsHighlight(hl);
            if (taskStepText != null) taskStepText.text = body;
        }

        // ---------------- 接线答案（按参考图） ----------------
        static readonly string[] TbIds = { "TB1", "TB2", "TB3", "TB4", "TB5", "TB6" };
        static readonly string[] PeIds = { "PE1", "PE2" };

        /// <summary>回路分组：0 L进线 1 L出线 2 N进线 3 N出线（零排） 4 PE（地排）。</summary>
        static int WireNetGroup(string id)
        {
            switch (id)
            {
                case "IN_L":
                case "S0T1":
                    return 0;
                case "S0B1":
                case "S1T1":
                case "S2T1":
                case "S3T1":
                case "S4T1":
                case "S5T1":
                    return 1;
                case "IN_N":
                case "S0T2":
                    return 2;
                case "S0B2":
                case "S1T2":
                case "S2T2":
                case "S3T2":
                case "TB1":
                case "TB2":
                case "TB3":
                case "TB4":
                case "TB5":
                case "TB6":
                    return 3;
                case "IN_PE":
                case "S1B1":
                case "PE1":
                case "PE2":
                case "BODY_PE":
                    return 4;
                default:
                    return -1;
            }
        }

        static int NetGroupColor(int group)
        {
            if (group == 4) return 2;                 // 黄绿 PE
            if (group == 2 || group == 3) return 1;   // 蓝 N
            return 0;                                 // 红 L
        }

        bool HasWire(int color, string idA, string idB)
        {
            for (int i = 0; i < wires.Count; i++)
            {
                Wire w = wires[i];
                if (w.color != color) continue;
                if ((w.a.id == idA && w.b.id == idB) || (w.a.id == idB && w.b.id == idA)) return true;
            }
            return false;
        }

        bool HasWireAny(int color, string idA, string[] idsB)
        {
            for (int i = 0; i < idsB.Length; i++)
                if (HasWire(color, idA, idsB[i])) return true;
            return false;
        }

        /// <summary>校验接线：L 红、N 蓝、PE 黄绿；N 可落在零排任意端子，PE 可落在地排任意端子（直接接线，无需绕圈）。</summary>
        void CheckWiring()
        {
            if (!wiringReady) return;
            if (labelStepActive || labelStepDone)
            {
                ShowToast(labelStepActive ? "内部接线已校验正确：把「接地标识」贴到地排、「零排标识」贴到零排就完成了" : "配电箱已经安装完成，点「重置」可重新开始", ToastInfo, 3.0f);
                return;
            }
            if (bendPrepActive)
            {
                ShowToast("接线前准备还没完成：先剥线，再用尖嘴钳把导线两端弯成圆环", ToastInfo, 2.8f);
                return;
            }
            int shorted = 0, wrongColor = 0;
            for (int i = 0; i < wires.Count; i++)
            {
                Wire w = wires[i];
                int ga = WireNetGroup(w.a.id);
                int gb = WireNetGroup(w.b.id);
                if (ga < 0 || gb < 0) continue;
                if (ga != gb) shorted++;
                else if (w.color != NetGroupColor(ga)) wrongColor++;
            }
            if (shorted > 0)
            {
                ShowToast("接线有短路：有导线跨到了别的回路上，检查后重接", ToastWarn, 4.2f);
                return;
            }
            if (wrongColor > 0)
            {
                ShowToast("导线颜色不对：相线用红色、零线用蓝色、地线用黄绿色", ToastWarn, 4.2f);
                return;
            }

            int missing = 0;
            missing += HasWire(0, "IN_L", "S0T1") ? 0 : 1;
            missing += HasWire(0, "S0B1", "S1T1") ? 0 : 1;
            missing += HasWire(0, "S0B1", "S2T1") ? 0 : 1;
            missing += HasWire(0, "S0B1", "S3T1") ? 0 : 1;
            missing += HasWire(0, "S0B1", "S4T1") ? 0 : 1;
            missing += HasWire(0, "S0B1", "S5T1") ? 0 : 1;
            missing += HasWire(1, "IN_N", "S0T2") ? 0 : 1;
            missing += HasWireAny(1, "S0B2", TbIds) ? 0 : 1;
            missing += HasWireAny(1, "S1T2", TbIds) ? 0 : 1;
            missing += HasWireAny(1, "S2T2", TbIds) ? 0 : 1;
            missing += HasWireAny(1, "S3T2", TbIds) ? 0 : 1;
            missing += HasWireAny(2, "IN_PE", PeIds) ? 0 : 1;
            missing += HasWireAny(2, "S1B1", PeIds) ? 0 : 1;
            missing += HasWireAny(2, "BODY_PE", PeIds) ? 0 : 1;
            if (missing > 0)
            {
                ShowToast("接线还不完整：还差 " + missing + " 处，对照电路图检查", ToastWarn, 4.2f);
                return;
            }
            // 接完线所有螺钉都要拧紧（视频里接完线要复紧端子）
            int looseCount = 0;
            for (int i = 0; i < terminals.Count; i++)
            {
                Terminal t = terminals[i];
                if (t.loose && HasWireOn(t)) looseCount++;
            }
            if (looseCount > 0)
            {
                ShowToast("还有 " + looseCount + " 个端子的螺钉没拧紧（橙圈处）：拿起螺丝刀点端子复紧", ToastWarn, 4.2f);
                return;
            }
            stage = Stage.Checked;
            BeginLabelStep();
        }

        // ---------------- 最后一步：贴标识（校验通过后把接地标识贴地排、零排标识贴零排） ----------------
        void BeginLabelStep()
        {
            // 放下手里的工具/起点，内部接线已校验通过，不再改线
            CancelWireDrag();
            if (screwMode)
            {
                screwMode = false;
                if (screwdriverRig != null)
                {
                    var sd = screwdriverRig.GetComponent<SpriteRenderer>();
                    if (sd != null) sd.enabled = false;
                }
                UpdateScrewButton();
            }
            if (pliersMode)
            {
                pliersMode = false;
                if (pliersRoot != null) pliersRoot.gameObject.SetActive(false);
                UpdatePliersButton();
            }
            labelStepActive = true;
            labelStepDone = false;
            groundLabelPasted = false;
            neutralLabelPasted = false;
            groundStickerT = 0f;
            neutralStickerT = 0f;
            EnsureLabelStickers();
            UpdateLabelStickers(0f);
            if (progressText != null)
            {
                progressText.text = "接线正确 · 贴标识 0 / 2";
                progressText.color = Hex("#16A34A");
            }
            ShowToast("接线正确！最后一步：把「接地标识」贴到地排，把「零排标识」贴到零排", ToastGood, 5.0f);
        }

        void HideLabelStep()
        {
            labelStepActive = false;
            labelStepDone = false;
            groundLabelPasted = false;
            neutralLabelPasted = false;
            groundStickerT = 0f;
            neutralStickerT = 0f;
            HideDoneOverlay();
            if (labelStickerRoot != null) labelStickerRoot.gameObject.SetActive(false);
        }

        bool TryLabelPress(Vector2 screen)
        {
            if (!labelStepActive) return false;
            Vector2 d = ScreenToDesign(screen);
            // 1) 直接点中待贴的贴纸（贴纸 1.6×0.68，判定按半宽/半高略放大）
            if (!groundLabelPasted && groundStickerSr != null && HitSticker(groundStickerSr, d))
            {
                PasteLabel(false);
                return true;
            }
            if (!neutralLabelPasted && neutralStickerSr != null && HitSticker(neutralStickerSr, d))
            {
                PasteLabel(true);
                return true;
            }
            // 2) 点对应排也能贴上去
            bool onGround = Mathf.Abs(d.x - GND_CX) <= GND_W * 0.5f + 0.12f && Mathf.Abs(d.y - GND_CY) <= GND_H * 0.5f + 0.22f;
            bool onNeutral = Mathf.Abs(d.x - TERM_CX) <= TERM_W * 0.5f + 0.22f && Mathf.Abs(d.y - TERM_CY) <= TERM_H * 0.5f + 0.18f;
            if (onGround)
            {
                if (!groundLabelPasted) PasteLabel(false);
                else ShowToast(neutralLabelPasted ? "两个标识都贴好了" : "地排的接地标识贴好了 · 再把「零排标识」贴到零排", ToastInfo, 2.6f);
                return true;
            }
            if (onNeutral)
            {
                if (!neutralLabelPasted) PasteLabel(true);
                else ShowToast(groundLabelPasted ? "两个标识都贴好了" : "零排的零排标识贴好了 · 再把「接地标识」贴到地排", ToastInfo, 2.6f);
                return true;
            }
            ShowToast(!groundLabelPasted ? "点地排下方的「接地标识」贴纸（或直接点地排）" : "点零排下方的「零排标识」贴纸（或直接点零排）", ToastInfo, 2.8f);
            return true;
        }

        void PasteLabel(bool neutral)
        {
            if (neutral)
            {
                if (neutralLabelPasted) return;
                neutralLabelPasted = true;
            }
            else
            {
                if (groundLabelPasted) return;
                groundLabelPasted = true;
            }
            int n = (groundLabelPasted ? 1 : 0) + (neutralLabelPasted ? 1 : 0);
            if (progressText != null)
            {
                progressText.text = "接线正确 · 贴标识 " + n + " / 2";
                progressText.color = Hex("#16A34A");
            }
            if (groundLabelPasted && neutralLabelPasted)
            {
                labelStepActive = false;
                labelStepDone = true;
                if (progressText != null)
                {
                    progressText.text = "接线正确 · 标识已贴 · 完成";
                    progressText.color = Hex("#16A34A");
                }
                ShowToast("标识贴好了！配电箱安装全部完成", ToastGood, 5.0f);
                ShowDoneOverlay();
            }
            else
            {
                ShowToast(neutral ? "零排标识已贴到零排 · 再把接地标识贴到地排" : "接地标识已贴到地排 · 最后把零排标识贴到零排", ToastGood, 2.8f);
            }
        }

        void EnsureLabelStickers()
        {
            if (labelStickerRoot != null)
            {
                labelStickerRoot.gameObject.SetActive(true);
                return;
            }
            if (worldRoot == null || uiFont == null) return;
            var rootGo = new GameObject("标识贴纸");
            rootGo.transform.SetParent(worldRoot, false);
            labelStickerRoot = rootGo.transform;
            groundStickerSr = CreateStickerObject("贴纸_接地标识", Track(BuildLabelStickerSprite(true)),
                "接地标识", Hex("#173D0B"), out groundStickerText, 34);
            neutralStickerSr = CreateStickerObject("贴纸_零排标识", Track(BuildLabelStickerSprite(false)),
                "零排标识", Color.white, out neutralStickerText, 35);
        }

        SpriteRenderer CreateStickerObject(string name, Sprite sprite, string text, Color textColor, out TextMesh textMesh, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(labelStickerRoot, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            var tg = new GameObject("文字");
            tg.transform.SetParent(go.transform, false);
            tg.transform.localPosition = new Vector3(0f, 0.006f, 0f);
            var tm = tg.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = uiFont;
            tm.fontSize = 48;
            tm.characterSize = StickerTextSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = textColor;
            var mr = tg.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = uiFont.material;
                mr.sortingOrder = order + 10;
            }
            textMesh = tm;
            return sr;
        }

        void UpdateLabelStickers(float dt)
        {
            if (labelStickerRoot == null || !labelStickerRoot.gameObject.activeSelf) return;
            groundStickerT = Mathf.MoveTowards(groundStickerT, groundLabelPasted ? 1f : 0f, dt * 6.5f);
            neutralStickerT = Mathf.MoveTowards(neutralStickerT, neutralLabelPasted ? 1f : 0f, dt * 6.5f);
            float time = Time.time;
            ApplyStickerPose(groundStickerSr, groundLabelPasted, groundStickerT,
                GroundStickerPending, GroundStickerOnBar, GroundStickerPastedScale, -3.2f, 0f, time);
            ApplyStickerPose(neutralStickerSr, neutralLabelPasted, neutralStickerT,
                NeutralStickerPending, NeutralStickerOnBar, NeutralStickerPastedScale, -2.8f, 1.8f, time);
        }

        void ApplyStickerPose(SpriteRenderer sr, bool pasted, float t, Vector2 pending, Vector2 onBar,
            float pastedScale, float pastedRot, float phase, float time)
        {
            if (sr == null) return;
            float e = 1f - (1f - t) * (1f - t);   // ease-out
            Vector2 pos = Vector2.Lerp(pending, onBar, e);
            float scale, rot;
            if (t >= 1f)
            {
                scale = pastedScale;
                rot = pastedRot;
            }
            else
            {
                // 待贴时轻轻呼吸/摆动提示可点；贴上去的过程带一点弹起
                float pulse = 1f + 0.035f * Mathf.Sin(time * 4.2f + phase);
                scale = Mathf.Lerp(pulse, pastedScale, e) + 0.16f * Mathf.Sin(t * Mathf.PI);
                rot = Mathf.Lerp(2.4f * Mathf.Sin(time * 3.0f + phase), pastedRot, e);
            }
            sr.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, rot);
            sr.transform.localScale = new Vector3(scale, scale, 1f);
        }

        static bool HitSticker(SpriteRenderer sr, Vector2 d)
        {
            if (sr == null) return false;
            Vector3 p = sr.transform.localPosition;
            return Mathf.Abs(d.x - p.x) <= 0.86f && Mathf.Abs(d.y - p.y) <= 0.52f;
        }

        /// <summary>标识贴纸贴图（320×136px @200PPU = 1.6×0.68 设计单位）：白边 + 彩色底 + 高光，文字由 TextMesh 叠加。</summary>
        Sprite BuildLabelStickerSprite(bool ground)
        {
            const int W = 320, H = 136;
            var p = new PowerBoxPainter(W, H);
            // 柔和投影
            p.RoundRect(162f, 58f, 148f, 58f, 26f, WithA(Color.black, 0.26f), WithA(Color.black, 0.10f));
            // 白色贴纸边
            p.RoundRect(160f, 70f, 148f, 58f, 26f, Hex("#FFFFFF"), Hex("#EDF2F7"));
            // 彩色底
            if (ground)
                p.RoundRect(160f, 70f, 137f, 47f, 20f, Hex("#4D7C0F"), Hex("#A3E635"));
            else
                p.RoundRect(160f, 70f, 137f, 47f, 20f, Hex("#1E3A8A"), Hex("#3B82F6"));
            // 高光
            p.RoundRect(160f, 94f, 104f, 7f, 7f, WithA(Color.white, 0f), WithA(Color.white, 0.34f));
            var s = Sprite.Create(p.ToTexture(), new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 200f);
            s.name = ground ? "StickerGround" : "StickerNeutral";
            return s;
        }

        /// <summary>桌面接线面板上的工具按钮（胶囊形 70×50）。</summary>
        void MakeToolButton(Transform card, string name, string text, float x, UnityAction onClick, List<Image> bgs, List<Text> labels)
        {
            var rt = MakeNode(card, name, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -340f), new Vector2(70f, 50f));
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = uiPillSprite;
            img.type = Image.Type.Sliced;
            img.color = Hex("#F2F5F9");
            img.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.9f, 0.94f, 0.99f, 1f);
            cb.pressedColor = new Color(0.8f, 0.87f, 0.96f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            btn.onClick.AddListener(onClick);
            bgs.Add(img);
            labels.Add(MakeLabel(rt, "文字", text, 13, Hex("#1F2A37"), TextAnchor.MiddleCenter, true, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70f, 50f)));
        }

        /// <summary>左侧接线面板：三种颜色 + 已接数量 + 清除接线。</summary>
        void BuildWiringUi(Transform root)
        {
            var card = MakeCard(root, "接线面板", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, -18f), new Vector2(252f, 520f), new Color(1f, 1f, 1f, 0.96f));
            wiringPanel = card.gameObject;
            MakeLabel(card, "标题", "接线", 26, Hex("#1B2733"), TextAnchor.MiddleLeft, true, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -12f), new Vector2(216f, 36f));
            MakeLabel(card, "说明", "剥线钳剥开导线两端皮套，尖嘴钳弯圆线头\n拧松螺钉 → 接线 → 拧紧\n<color=#B45309>橙圈×＝已拧松可接线</color>", 16, Hex("#667085"), TextAnchor.UpperLeft, false, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -46f), new Vector2(224f, 68f));

            wireSelBars = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var rt = MakeNode(card, "颜色" + i, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -112f - i * 66f), new Vector2(220f, 58f));
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = uiPillSprite;
                img.type = Image.Type.Sliced;
                img.color = Hex("#F2F5F9");
                img.raycastTarget = true;
                var btn = rt.gameObject.AddComponent<Button>();
                btn.targetGraphic = img;
                var cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(0.9f, 0.94f, 0.99f, 1f);
                cb.pressedColor = new Color(0.8f, 0.87f, 0.96f, 1f);
                cb.selectedColor = Color.white;
                cb.fadeDuration = 0.08f;
                btn.colors = cb;
                int idx = i;
                btn.onClick.AddListener(() => SelectWireColor(idx));

                MakeImage(rt, "色块", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(28f, 28f), WireColors[i]);
                MakeLabel(rt, "名称", WireColorNames[i], 17, Hex("#1F2A37"), TextAnchor.MiddleLeft, true, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(52f, 0f), new Vector2(156f, 32f));
                var bar = MakeImage(rt, "选中条", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(2f, 0f), new Vector2(4f, 38f), Hex("#2563EB"));
                bar.enabled = false;
                wireSelBars[i] = bar;
            }

            wireCountText = MakeLabel(card, "数量", "已接 0 根", 17, Hex("#667085"), TextAnchor.MiddleLeft, false, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -310f), new Vector2(216f, 24f));

            // 三个工具横排：剥线钳（剥皮）/ 尖嘴钳（弯圆）/ 螺丝刀（拧松）
            MakeToolButton(card, "剥线钳", "剥线钳", 16f, ToggleStripperMode, stripperBtnBgs, stripperBtnLabels);
            MakeToolButton(card, "尖嘴钳", "尖嘴钳", 89f, TogglePliersMode, pliersBtnBgs, pliersBtnLabels);
            MakeToolButton(card, "螺丝刀", "螺丝刀", 162f, ToggleScrewMode, screwBtnBgs, screwBtnLabels);

            // 检查接线
            var check = MakeNode(card, "检查接线", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -398f), new Vector2(220f, 54f));
            var chkImg = check.gameObject.AddComponent<Image>();
            chkImg.sprite = uiPillSprite;
            chkImg.type = Image.Type.Sliced;
            chkImg.color = Hex("#16A34A");
            chkImg.raycastTarget = true;
            var chkBtn = check.gameObject.AddComponent<Button>();
            chkBtn.targetGraphic = chkImg;
            var chkCb = chkBtn.colors;
            chkCb.normalColor = Color.white;
            chkCb.highlightedColor = new Color(0.9f, 0.98f, 0.93f, 1f);
            chkCb.pressedColor = new Color(0.8f, 0.93f, 0.84f, 1f);
            chkCb.selectedColor = Color.white;
            chkBtn.colors = chkCb;
            chkBtn.onClick.AddListener(CheckWiring);
            MakeLabel(check, "文字", "检查接线", 22, Color.white, TextAnchor.MiddleCenter, true, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 54f));

            var clr = MakeNode(card, "清除接线", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -458f), new Vector2(220f, 44f));
            var cimg = clr.gameObject.AddComponent<Image>();
            cimg.sprite = uiPillSprite;
            cimg.type = Image.Type.Sliced;
            cimg.color = Hex("#EEF2F7");
            cimg.raycastTarget = true;
            var cbtn = clr.gameObject.AddComponent<Button>();
            cbtn.targetGraphic = cimg;
            var ccb = cbtn.colors;
            ccb.normalColor = Color.white;
            ccb.highlightedColor = new Color(0.9f, 0.94f, 0.99f, 1f);
            ccb.pressedColor = new Color(0.8f, 0.87f, 0.96f, 1f);
            ccb.selectedColor = Color.white;
            cbtn.colors = ccb;
            cbtn.onClick.AddListener(() =>
            {
                if (labelStepActive || labelStepDone)
                {
                    ShowToast("内部接线已校验正确：不能再清除接线了", ToastInfo, 2.6f);
                    return;
                }
                ClearWires();
                ShowToast("已清除全部接线", ToastInfo, 2.0f);
            });
            MakeLabel(clr, "文字", "清除接线", 18, Hex("#334155"), TextAnchor.MiddleCenter, true, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 44f));

            wiringPanel.SetActive(false);
        }

        /// <summary>托盘上的工具名称标签，用世界坐标 TextMesh 画（万用表自带档位读数，不再重复标注）。</summary>
        void BuildTrayLabels()
        {
            if (worldRoot == null || uiFont == null) return;
            Color c = Hex("#475467");
            trayLabelGo = AddWorldLabel("螺丝刀标签", "螺丝刀", new Vector2(SCREW_X, TRAY_CY - 1.10f), 0.050f, c, 21).gameObject;

            // 箱体接地标识；地排/零排的“接地标识”“零排标识”改为校验通过后才能贴的贴纸（见 EnsureLabelStickers）
            AddWorldLabel("箱体接地标识", "箱体接地", new Vector2(BODY_CX, GND_CY + 0.30f), 0.055f, Hex("#3F6212"), 33);

            // 断路器上方的合闸/分闸小标签
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                if (p.kind < 0 || p.kind == 1) continue;
                p.stateLabel = AddWorldLabel("闸位_" + i, p.breakerOn ? "合闸" : "分闸",
                    new Vector2(p.pos.x, p.pos.y), 0.075f,
                    p.breakerOn ? Hex("#16A34A") : Hex("#DC2626"), 33);
            }
        }

        TextMesh AddWorldLabel(string name, string text, Vector2 pos, float charSize, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(worldRoot, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = uiFont;
            tm.fontSize = 48;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = uiFont.material;
                mr.sortingOrder = order;
            }
            return tm;
        }

        void MoveTo(Part p, Vector2 to, float rot, float scale, float dur, float delay)
        {
            p.animFrom = p.pos;
            p.animTo = to;
            p.animRotFrom = p.rotZ;
            p.animRotTo = rot;
            p.animScaleFrom = p.scaleMul;
            p.animScaleTo = scale;
            p.animT = 0f;
            p.animDur = dur;
            p.animDelay = delay;
            p.animating = true;
        }

        void Animate(float dt)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                if (p == dragging)
                {
                    p.scaleMul = Mathf.MoveTowards(p.scaleMul, 1.05f, dt * 2.4f);
                    ApplyPart(p);
                    continue;
                }
                if (p.animDelay > 0f)
                {
                    p.animDelay -= dt;
                    ApplyPart(p);
                    continue;
                }
                if (p.animating)
                {
                    p.animT += dt / Mathf.Max(0.01f, p.animDur);
                    float t = Mathf.Clamp01(p.animT);
                    float e = 1f - Mathf.Pow(1f - t, 3f);
                    p.pos = Vector2.LerpUnclamped(p.animFrom, p.animTo, e);
                    p.rotZ = Mathf.LerpUnclamped(p.animRotFrom, p.animRotTo, e);
                    p.scaleMul = Mathf.LerpUnclamped(p.animScaleFrom, p.animScaleTo, e);
                    if (t >= 1f) p.animating = false;
                }
                else
                {
                    float idle = p.slot >= 0 ? PANEL_SCALE : 1f;
                    p.scaleMul = Mathf.MoveTowards(p.scaleMul, idle, dt * 2.5f);
                }
                ApplyPart(p);
            }
        }

        void ApplyPart(Part p)
        {
            p.sr.transform.localPosition = new Vector3(p.pos.x, p.pos.y, 0f);
            p.sr.transform.localRotation = Quaternion.Euler(0f, 0f, p.rotZ);
            p.sr.transform.localScale = new Vector3(p.baseSx * p.scaleMul, p.baseSy * p.scaleMul, 1f);
            if (p.shadow != null)
            {
                p.shadow.transform.localPosition = new Vector3(p.pos.x + 0.035f, p.pos.y - 0.085f, 0f);
                p.shadow.transform.localRotation = Quaternion.Euler(0f, 0f, p.rotZ);
                p.shadow.transform.localScale = new Vector3(p.width * p.scaleMul * 1.34f + 0.04f, p.height * p.scaleMul * 1.26f + 0.04f, 1f);
            }
            if (p.badge != null)
            {
                float rad = p.rotZ * Mathf.Deg2Rad;
                float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
                float lx = p.width * p.scaleMul * 0.5f - 0.11f;
                float ly = p.height * p.scaleMul * 0.5f - 0.11f;
                p.badge.transform.localPosition = new Vector3(p.pos.x + lx * cos - ly * sin, p.pos.y + lx * sin + ly * cos, 0f);
                p.badge.transform.localRotation = Quaternion.Euler(0f, 0f, p.rotZ);
                p.badge.transform.localScale = Vector3.one * 0.25f * Mathf.Max(0.85f, p.scaleMul);
                p.badge.enabled = p.tested;
            }
        }

        void UpdateGhosts()
        {
            if (ghosts == null) return;
            for (int s = 0; s < 6; s++)
            {
                if (ghosts[s] == null) continue;
                float a = slotParts[s] == null ? 1f : 0f;
                Color c = ghosts[s].color;
                if (!Mathf.Approximately(c.a, a)) { c.a = a; ghosts[s].color = c; }
            }
        }
    }
}
