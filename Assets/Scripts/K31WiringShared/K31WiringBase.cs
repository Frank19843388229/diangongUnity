using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace K31WiringShared
{
    /// <summary>
    /// K31-03 / K31-04 / K31-05 接线关卡共用基类（三关只差器件数据、答案网络与少量 UI 文案）。
    /// 玩法：选导线颜色 → 点 / 拖两个端子接线 → 检查接线（按电气网络校验，触点反接等等价接法算对）。
    /// 器件图片摆在场景里，运行时只在端子上叠加高亮环、标签和导线，不改图片资源。
    /// </summary>
    public abstract partial class K31WiringBase : MonoBehaviour
    {
        // ------------------------------------------------------------ 关卡差异（由子类实现）

        protected abstract string ResDir { get; }
        protected abstract string[] PartFiles { get; }
        protected virtual string PartObjectName(int i) { return PartFiles[i] + "_0"; }
        protected abstract float PartScaleOf(int i, bool mobile);
        protected abstract Vector2[] DesktopPos { get; }
        protected abstract Vector2[] MobilePos { get; }
        protected abstract void BuildTermDefs();
        protected abstract void BuildNets();
        protected virtual string InitialHint { get { return "先选导线颜色，再点两个端子接线：主回路按相色，控制回路用黑色"; } }
        protected virtual string ResetHint { get { return "已重置：先选导线颜色，再点两个端子接线"; } }
        protected virtual bool TjOpen { get { return false; } }
        protected virtual void HandleTJointPointer(Vector2 sp) { }
        protected virtual void UpdateTJointAnim(float dt) { }
        protected virtual string TJWireBlockedStatus(Term a, Term b) { return null; }
        protected virtual bool TJAllDone { get { return true; } }
        protected virtual string TJIncompleteStatus { get { return ""; } }
        protected virtual void ResetTJoint() { }
        protected virtual void OpenTJoint() { }
        protected virtual void UpdateTJEntryButtons() { }
        protected virtual void RegisterTJEntryButton(RectTransform btn) { }
        protected virtual bool HasTJointEntry { get { return false; } }

        protected const float BaseDiameter = 0.30f;
        protected const float HitRadius = 0.36f;
        protected const float WireWidth = 0.075f;
        protected const float WireHitRadius = 0.15f;

        protected static readonly Color Orange = new Color(1f, 0.56f, 0.06f, 1f);
        protected static readonly Color TermBlue = new Color(0.15f, 0.38f, 0.92f, 0.92f);
        protected static readonly Color GrayDot = new Color(0.52f, 0.57f, 0.65f, 1f);

        protected class Term
        {
            public string id;        // 物理端子 id
            public string node;      // 电气节点（校验用）
            public string display;
            public Vector3 pos;
            public GameObject go;
            public SpriteRenderer ring;   // 高亮环：器件端子是贴着图片色圈的细蓝环，电源 / 地排圆点是粗彩环
            public SpriteRenderer dot;    // 电源 / 地排圆点的圆心（器件端子为 null）
            public TextMesh labelMesh;
            public Color color;           // 常态环色
            public float baseD;           // 常态环直径（世界单位）
            public int exit;              // 导线出线方向：+1 向上，-1 向下，0 不指定
        }

        protected class Wire
        {
            public Term a;
            public Term b;
            public int color;
            public LineRenderer line;
            public Vector3[] points;
        }

        protected readonly Dictionary<string, Term> terms = new Dictionary<string, Term>();
        protected readonly List<Term> termList = new List<Term>();
        protected readonly List<Wire> wires = new List<Wire>();
        protected Transform[] partTr;

        protected Camera cam;
        protected Transform worldRoot;
        protected Sprite ringSprite;
        protected Sprite dotRingSprite;
        protected Sprite circleSprite;
        protected Sprite uiCardSprite;
        protected Sprite uiPillSprite;
        protected Sprite uiDotSprite;
        protected Sprite uiRowSprite;
        protected Material lineMaterial;
        protected Font uiFont;

        protected LineRenderer previewLine;
        protected Term wireStart;
        protected Term hovered;
        protected int selectedColor = DefaultColor;
        protected bool everPickedColor;
        protected bool success;
        protected bool built;
        protected int lastScreenW, lastScreenH;

#if UNITY_EDITOR
        // 编辑器里验证桌面布局用：Game 视图宽高比 ≥ 1.8 时默认走手机布局，置 true 可强制桌面布局
        public static bool ForceDesktopUi;
#endif

        protected void Start()
        {
            if (built) return;
            Build();
        }

        protected void Build()
        {
            built = true;
            cam = Camera.main;
            if (cam == null)
            {
                var cgo = new GameObject("Main Camera");
                cgo.tag = "MainCamera";
                cam = cgo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5f;
                cam.backgroundColor = Color.white;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cgo.transform.position = new Vector3(0f, 0f, -10f);
            }

            uiFont = LoadUiFont();
            lineMaterial = new Material(Shader.Find("Sprites/Default"));
            ringSprite = BuildRingSprite(128, 0.94f, 0.80f);
            dotRingSprite = BuildRingSprite(128, 0.94f, 0.66f);
            circleSprite = BuildCircleSprite(64);
            uiCardSprite = BuildUiRoundedSprite(64, 20f, 24f);
            uiPillSprite = BuildUiRoundedSprite(48, 15f, 18f);
            uiDotSprite = BuildCircleSprite(64);
            uiRowSprite = BuildUiRoundedSprite(32, 10f, 12f);
            refTexture = Resources.Load<Texture2D>(ResDir + "/ref_schematic");
            mobileUi = IsMobileUi();

            var rootGo = new GameObject("K3103Wiring_Runtime");
            worldRoot = rootGo.transform;

            BuildNets();
            BuildTerminals();
            BuildUi();
            RefreshAllTerms();
            UpdateColorButtons();
            UpdateProgress();
            UpdateTaskHint();
            lastScreenW = Screen.width;
            lastScreenH = Screen.height;
            ShowStatus(InitialHint, InfoBg, 5f);
        }

        // =====================================================================
        //  器件排版与端子
        // =====================================================================
        // 运行时兜底排版：场景里器件的位置、缩放一律按排版表重设，
        // 场景文件没更新、桌面 / 手机两套排版切换都不受影响
        protected Transform PlacePart(int i, Vector2[] pos)
        {
            string objName = PartObjectName(i);
            var tr = FindTr(objName);
            if (tr == null)
            {
                // 场景里没有这个器件（场景没加载上 / 被删了）：用 Resources 里的抠图现建一个
                var sprites = Resources.LoadAll<Sprite>(ResDir + "/parts/" + PartFiles[i]);
                if (sprites == null || sprites.Length == 0) return null;
                var go = new GameObject(objName, typeof(SpriteRenderer));
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = sprites[0];
                sr.sortingOrder = 20;
                tr = go.transform;
            }
            float s = PartScaleOf(i, mobileUi);
            tr.position = new Vector3(pos[i].x, pos[i].y, 0f);
            tr.localScale = new Vector3(s, s, 1f);
            partTr[i] = tr;
            return tr;
        }

        protected static Transform FindTr(string name)
        {
            var go = GameObject.Find(name);
            return go != null ? go.transform : null;
        }

        // 原图像素坐标 → 世界坐标：按子精灵的 rect / pivot 换算
        //（抠图是 Tight 网格、Center 轴心、带裁切边，不能直接用 bounds 归一化）
        protected static Vector3 PartPoint(Transform tr, float px, float py)
        {
            var sr = tr.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) return new Vector3(tr.position.x, tr.position.y, 0f);
            var sp = sr.sprite;
            var tex = sp.texture;
            var r = sp.rect;
            // 原图以左上角为原点，纹理以左下角为原点
            Vector2 local = new Vector2(px - r.x, tex.height - py - r.y) - sp.pivot;
            Vector3 p = tr.TransformPoint(new Vector3(local.x / sp.pixelsPerUnit, local.y / sp.pixelsPerUnit, 0f));
            p.z = 0f;
            return p;
        }

        // 该器件上每个纹理像素对应的世界长度
        protected static float PartPixelSize(Transform tr)
        {
            var sr = tr.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) return 0.01f;
            return Mathf.Abs(tr.lossyScale.x) / sr.sprite.pixelsPerUnit;
        }

        protected void BuildTerminals()
        {
            BuildTermDefs();
            var pos = mobileUi ? MobilePos : DesktopPos;
            if (partTr == null || partTr.Length != PartFiles.Length) partTr = new Transform[PartFiles.Length];
            for (int i = 0; i < partTr.Length; i++) partTr[i] = PlacePart(i, pos);

            for (int i = 0; i < defs.Count; i++)
            {
                var d = defs[i];
                Vector3 p;
                if (d.part >= 0)
                {
                    var tr = partTr[d.part];
                    p = tr != null ? PartPoint(tr, d.px, d.py) : new Vector3(pos[d.part].x, pos[d.part].y, 0f);
                }
                else
                {
                    Term anchor;
                    p = (d.anchor != null && terms.TryGetValue(d.anchor, out anchor))
                        ? anchor.pos + new Vector3(d.offset.x, d.offset.y, 0f)
                        : new Vector3(pos[0].x, pos[0].y + 0.45f, 0f);
                }
                AddTerm(d, p, d.part >= 0 ? partTr[d.part] : null);
            }
            ComputeRingSizes();
        }

        protected void AddTerm(TermDef d, Vector3 pos, Transform partTr)
        {
            bool isDot = d.part < 0;
            var t = new Term
            {
                id = d.id,
                node = d.node,
                display = d.display,
                pos = new Vector3(pos.x, pos.y, 0f),
                color = isDot ? (d.dotColor >= 0 ? WirePalette[d.dotColor] : GrayDot) : TermBlue,
                exit = 0
            };
            // 出线方向：没指定的按端子在器件上的位置定（顶部 32% 向上出线，65% 以下向下出线，中间不指定）
            if (!isDot)
            {
                if (d.exit == 2)
                {
                    var sr = partTr != null ? partTr.GetComponent<SpriteRenderer>() : null;
                    float h = sr != null && sr.sprite != null ? sr.sprite.texture.height : 240f;
                    float rel = d.py / Mathf.Max(1f, h);
                    t.exit = rel < 0.32f ? 1 : (rel > 0.65f ? -1 : 0);
                }
                else
                {
                    t.exit = d.exit;
                }
            }

            var go = new GameObject("T_" + d.id);
            go.transform.SetParent(worldRoot, false);
            go.transform.position = t.pos;
            t.go = go;

            var ringGo = new GameObject("环");
            ringGo.transform.SetParent(go.transform, false);
            t.ring = ringGo.AddComponent<SpriteRenderer>();
            t.ring.sprite = isDot ? dotRingSprite : ringSprite;
            t.ring.color = t.color;
            t.ring.sortingOrder = 31;

            if (isDot)
            {
                var dotGo = new GameObject("圆点");
                dotGo.transform.SetParent(go.transform, false);
                t.dot = dotGo.AddComponent<SpriteRenderer>();
                t.dot.sprite = circleSprite;
                t.dot.color = t.color;
                t.dot.sortingOrder = 32;
            }

            if (!string.IsNullOrEmpty(d.label))
            {
                var labGo = new GameObject("标签");
                labGo.transform.SetParent(go.transform, false);
                labGo.transform.localPosition = new Vector3(d.labelOffset.x, d.labelOffset.y, 0f);
                t.labelMesh = labGo.AddComponent<TextMesh>();
                t.labelMesh.font = uiFont;
                t.labelMesh.fontSize = 56;
                t.labelMesh.characterSize = 0.11f;
                t.labelMesh.anchor = d.labelAnchor;
                t.labelMesh.alignment = d.labelAnchor == TextAnchor.MiddleRight ? TextAlignment.Right
                    : (d.labelAnchor == TextAnchor.MiddleLeft ? TextAlignment.Left : TextAlignment.Center);
                t.labelMesh.color = d.lightLabel ? new Color(1f, 1f, 1f, 0.96f) : new Color(0.12f, 0.16f, 0.22f, 1f);
                t.labelMesh.text = d.label;
                var lr = labGo.GetComponent<MeshRenderer>();
                if (lr != null)
                {
                    lr.sortingOrder = 36;
                    if (uiFont != null) lr.sharedMaterial = uiFont.material;
                }
                labGo.transform.localScale = Vector3.one * d.labelScale;
            }

            terms[d.id] = t;
            termList.Add(t);
        }

        // 常态高亮环直径：画在图片端子色圈外侧 7 px 处；相邻端子太近时收到间距的 92%，免得环叠在一起
        protected void ComputeRingSizes()
        {
            float ts = mobileUi ? 1.15f : 1f;
            for (int i = 0; i < termList.Count; i++)
            {
                var t = termList[i];
                var d = defs[i];
                float dia;
                if (d.part < 0)
                {
                    dia = BaseDiameter * ts;
                }
                else
                {
                    var tr = partTr[d.part];
                    float px = tr != null ? PartPixelSize(tr) : 0.0065f;
                    dia = (d.ring + 7f) * px * ts;
                }
                float nearest = 99f;
                for (int j = 0; j < termList.Count; j++)
                {
                    if (j == i) continue;
                    float dist = Vector2.Distance(new Vector2(t.pos.x, t.pos.y), new Vector2(termList[j].pos.x, termList[j].pos.y));
                    if (dist < nearest) nearest = dist;
                }
                if (nearest < 99f) dia = Mathf.Min(dia, nearest * 0.92f);
                t.baseD = Mathf.Max(0.10f, dia);
            }
        }

        // =====================================================================
        //  输入与交互
        // =====================================================================
        protected void Update()
        {
            if (!built) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            float dt = Time.deltaTime;
            if (Screen.width != lastScreenW || Screen.height != lastScreenH)
            {
                lastScreenW = Screen.width;
                lastScreenH = Screen.height;
                if (mobileUi) ApplyCameraFit();
            }

            Vector2 sp = PointerCompat.Screen;
            HandlePointer(sp);
            Vector3 wp = ScreenToWorld(sp);
            if (!TjOpen) UpdateHover(wp);
            UpdateMobileDrawers(dt);
            UpdateToast(dt);
            UpdateTJointAnim(dt);
            UpdateTaskHint();
        }

        protected void HandlePointer(Vector2 sp)
        {
            if (zoomOpen)
            {
                if (PointerCompat.PressedThisFrame) CloseZoom();
                return;
            }
            if (TjOpen)
            {
                HandleTJointPointer(sp);
                return;
            }

            if (edgeGesture != 0)
            {
                if (PointerCompat.Held) UpdateEdgeGesture(sp);
                else if (PointerCompat.ReleasedThisFrame) EndEdgeGesture();
                return;
            }

            if (PointerCompat.PressedThisFrame)
            {
                if (mobileUi)
                {
                    if (refCardRect != null && refCardRect.gameObject.activeInHierarchy &&
                        RectTransformUtility.RectangleContainsScreenPoint(refCardRect, sp, null))
                    {
                        OpenZoom();
                        return;
                    }
                    if (IsPointerOverUi()) return;
                    if (AnyDrawerOpen())
                    {
                        if (InsideAnyOpenDrawer(sp)) return;
                        CloseAllDrawers();
                        TryBeginEdgeGesture(sp);
                        return;
                    }
                    if (TryBeginEdgeGesture(sp)) return;
                }
                else
                {
                    if (refCardRect != null && RectTransformUtility.RectangleContainsScreenPoint(refCardRect, sp, null))
                    {
                        OpenZoom();
                        return;
                    }
                    if (IsPointerOverUi()) return;
                }

                if (success) return;
                HandlePress(ScreenToWorld(sp));
                return;
            }

            if (PointerCompat.Held)
            {
                if (wireStart != null) UpdatePreview(ScreenToWorld(sp));
            }
            else if (PointerCompat.ReleasedThisFrame)
            {
                if (wireStart != null)
                {
                    Vector3 wp = ScreenToWorld(sp);
                    var t = NearestTerm(wp, HitRadiusNow());
                    if (t != null && t != wireStart)
                    {
                        var a = wireStart;
                        SetWireStart(null);
                        AddWire(a, t, selectedColor);
                    }
                }
                HidePreview();
            }
        }

        protected Vector3 ScreenToWorld(Vector2 screen)
        {
            float z = Mathf.Abs(cam.transform.position.z);
            Vector3 p = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, z));
            p.z = 0f;
            return p;
        }

        protected bool IsPointerOverUi()
        {
            if (EventSystem.current == null) return false;
            var data = new PointerEventData(EventSystem.current);
            data.position = PointerCompat.Screen;
            data.pointerId = PointerCompat.PointerId;
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            return hits.Count > 0;
        }

        protected float TermVisualScale()
        {
            // 手机端器件整体缩小到 0.76 倍，高亮环放大 1.15 倍方便点选；最密的热继电器端子间距约 0.29，再大会叠环
            return mobileUi ? 1.15f : 1f;
        }

        protected float HitRadiusNow()
        {
            return HitRadius * (mobileUi ? 1.9f : 1f);
        }

        protected float WireHitRadiusNow()
        {
            return WireHitRadius * (mobileUi ? 1.8f : 1f);
        }

        protected void UpdateHover(Vector3 wp)
        {
            Term nearest = NearestTerm(wp, HitRadiusNow());
            if (nearest == hovered) return;
            hovered = nearest;
            RefreshAllTerms();
        }

        protected void RefreshAllTerms()
        {
            for (int i = 0; i < termList.Count; i++) RefreshTerm(termList[i]);
        }

        protected void RefreshTerm(Term t)
        {
            bool start = t == wireStart, hover = t == hovered;
            float d = t.baseD * TermVisualScale() * (start ? 1.3f : (hover ? (mobileUi ? 1.1f : 1.22f) : 1f));
            t.ring.transform.localScale = Vector3.one * d;
            t.ring.color = start ? Orange : (hover ? HoverColor(t.color) : t.color);
            if (t.dot != null) t.dot.transform.localScale = Vector3.one * (d * 0.46f);
        }

        protected static Color HoverColor(Color c)
        {
            // 悬停时环加亮一点，和常态区分
            return new Color(Mathf.Min(1f, c.r + 0.12f), Mathf.Min(1f, c.g + 0.12f), Mathf.Min(1f, c.b + 0.12f), 1f);
        }

        protected Term NearestTerm(Vector3 wp, float radius)
        {
            Term best = null;
            float bestD = radius;
            for (int i = 0; i < termList.Count; i++)
            {
                float d = Vector2.Distance(new Vector2(wp.x, wp.y), new Vector2(termList[i].pos.x, termList[i].pos.y));
                if (d < bestD)
                {
                    bestD = d;
                    best = termList[i];
                }
            }
            return best;
        }

        protected void SetWireStart(Term t)
        {
            if (wireStart == t) return;
            wireStart = t;
            RefreshAllTerms();
        }

        protected void HandlePress(Vector3 wp)
        {
            var term = NearestTerm(wp, HitRadiusNow());
            if (term != null)
            {
                if (wireStart == null)
                {
                    SetWireStart(term);
                    ShowStatus("已选中「" + term.display + "」，再点或拖到另一个端子完成接线", InfoBg, 2.6f);
                }
                else if (wireStart == term)
                {
                    SetWireStart(null);
                    HidePreview();
                    ShowStatus("已取消起点选择", InfoBg, 1.8f);
                }
                else
                {
                    var a = wireStart;
                    SetWireStart(null);
                    HidePreview();
                    AddWire(a, term, selectedColor);
                }
                return;
            }

            if (wireStart != null)
            {
                SetWireStart(null);
                HidePreview();
                ShowStatus("已取消起点选择", InfoBg, 1.8f);
                return;
            }

            var hitWire = NearestWire(wp, WireHitRadiusNow());
            if (hitWire != null)
            {
                RemoveWire(hitWire);
            }
        }

        protected void AddWire(Term a, Term b, int colorIdx)
        {
            if (a == null || b == null || a == b) return;
            string tjBlock = TJWireBlockedStatus(a, b);
            if (tjBlock != null)
            {
                ShowStatus(tjBlock, ErrorRed, 3.4f);
                return;
            }
            for (int i = 0; i < wires.Count; i++)
            {
                var w = wires[i];
                if ((w.a == a && w.b == b) || (w.a == b && w.b == a))
                {
                    ShowStatus("这两个端子之间已经接过一根导线，不能重复连接", ErrorRed, 2.8f);
                    return;
                }
            }
            int ca = WireCount(a), cb = WireCount(b);
            if (ca >= 2 || cb >= 2)
            {
                ShowStatus("该端子最多接两根线，请点击已有导线移除多余的一根", ErrorRed, 3f);
                return;
            }

            var wire = new Wire { a = a, b = b, color = colorIdx };
            StartTaskTimer();
            wire.points = BuildWirePoints(a, b);
            var go = new GameObject("Wire");
            go.transform.SetParent(worldRoot, false);
            wire.line = go.AddComponent<LineRenderer>();
            wire.line.material = lineMaterial;
            wire.line.useWorldSpace = true;
            wire.line.positionCount = wire.points.Length;
            wire.line.SetPositions(wire.points);
            wire.line.widthMultiplier = WireWidth;
            wire.line.startWidth = WireWidth;
            wire.line.endWidth = WireWidth;
            wire.line.numCapVertices = 4;
            wire.line.numCornerVertices = 2;
            wire.line.sortingOrder = 28;
            Color wc = WirePalette[Mathf.Clamp(colorIdx, 0, WirePalette.Length - 1)];
            wire.line.startColor = wc;
            wire.line.endColor = wc;
            wires.Add(wire);
            UpdateProgress();
            ShowStatus("已接好一根" + ColorNames[Mathf.Clamp(colorIdx, 0, ColorNames.Length - 1)] + "（" + a.display + " → " + b.display + "）", InfoBg, 2.4f);
        }

        protected int WireCount(Term t)
        {
            int c = 0;
            for (int i = 0; i < wires.Count; i++)
            {
                if (wires[i].a == t || wires[i].b == t) c++;
            }
            return c;
        }

        protected void RemoveWire(Wire w)
        {
            if (w == null) return;
            if (w.line != null) Destroy(w.line.gameObject);
            wires.Remove(w);
            UpdateProgress();
            ShowStatus("已移除一根" + ColorNames[Mathf.Clamp(w.color, 0, ColorNames.Length - 1)] + "导线", InfoBg, 2f);
        }

        protected void ClearWires()
        {
            for (int i = 0; i < wires.Count; i++)
            {
                if (wires[i].line != null) Destroy(wires[i].line.gameObject);
            }
            wires.Clear();
            wireStart = null;
            HidePreview();
            UpdateProgress();
        }

        protected Wire NearestWire(Vector3 wp, float radius)
        {
            Wire best = null;
            float bestD = radius;
            Vector2 p = new Vector2(wp.x, wp.y);
            for (int i = 0; i < wires.Count; i++)
            {
                var pts = wires[i].points;
                if (pts == null) continue;
                for (int k = 0; k < pts.Length - 1; k++)
                {
                    Vector2 a = pts[k], b = pts[k + 1];
                    float d = DistPointSeg(p, a, b);
                    if (d < bestD)
                    {
                        bestD = d;
                        best = wires[i];
                    }
                }
            }
            return best;
        }

        protected static float DistPointSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len = ab.sqrMagnitude;
            if (len < 1e-6f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len);
            return Vector2.Distance(p, a + ab * t);
        }

        // 导线形状：两端沿端子的出线方向竖直进出（上排端子从上方进、下排端子从下方出），
        // 中间是平滑的 S 形；两端差不多高时按自然下垂画。
        protected Vector3[] BuildWirePoints(Term a, Term b)
        {
            const int n = 36;
            var pts = new Vector3[n];
            Vector3 p0 = a.pos, p3 = b.pos;
            float dx = Mathf.Abs(p3.x - p0.x);
            float dy = p3.y - p0.y;
            // 没指定出线方向的端子：朝终点一侧出线、从远离起点的一侧进线
            int ea = a.exit != 0 ? a.exit : (dy >= 0f ? 1 : -1);
            int eb = b.exit != 0 ? b.exit : (dy >= 0f ? -1 : 1);
            // 出线越长、越是横着走，控制点越远：从下端子出的长线先竖直下探再横走，不会蹭到端子下方的相邻触点
            float h = Mathf.Clamp(0.45f * Mathf.Abs(dy) + 0.16f * dx, 0.12f, 0.95f);
            Vector3 p1 = p0 + new Vector3(0f, ea * h, 0f);
            Vector3 p2 = p3 + new Vector3(0f, eb * h, 0f);
            bool level = Mathf.Abs(dy) < 0.15f;
            if (level)
            {
                // 近似水平：两端都从下方绕，像自然下垂的线
                float sag = Mathf.Clamp(0.16f + dx * 0.10f, 0.18f, 0.55f);
                p1 = p0 + new Vector3(0f, -sag, 0f);
                p2 = p3 + new Vector3(0f, -sag * 0.85f, 0f);
            }
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                float u = 1f - t;
                Vector3 p = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
                p.z = 0f;
                pts[i] = p;
            }
            return pts;
        }

        protected void UpdatePreview(Vector3 wp)
        {
            if (wireStart == null) { HidePreview(); return; }
            if (previewLine == null)
            {
                var go = new GameObject("WirePreview");
                go.transform.SetParent(worldRoot, false);
                previewLine = go.AddComponent<LineRenderer>();
                previewLine.material = lineMaterial;
                previewLine.useWorldSpace = true;
                previewLine.numCapVertices = 4;
                previewLine.sortingOrder = 29;
            }
            Vector3 end = wp;
            var over = NearestTerm(wp, HitRadiusNow());
            if (over != null && over != wireStart) end = over.pos;
            var ghost = new Term { pos = end, exit = over != null && over != wireStart ? over.exit : 0 };
            var pts = BuildWirePoints(wireStart, ghost);
            previewLine.widthMultiplier = WireWidth * 0.85f;
            previewLine.startWidth = WireWidth * 0.85f;
            previewLine.endWidth = WireWidth * 0.85f;
            previewLine.positionCount = pts.Length;
            previewLine.SetPositions(pts);
            Color c = WirePalette[Mathf.Clamp(selectedColor, 0, WirePalette.Length - 1)];
            c.a = 0.72f;
            previewLine.startColor = c;
            previewLine.endColor = c;
            previewLine.enabled = true;
        }

        protected void HidePreview()
        {
            if (previewLine != null) previewLine.enabled = false;
        }

        // =====================================================================
        //  校验：按电气网络比对（触点朝向任意，取错误最少的朝向）
        // =====================================================================
        protected class Analysis
        {
            public int valid;        // 两端落在同一个网络里的导线数
            public int misplaced;    // 接错位置：两端不在同一网络，或接到了本电路不用的端子上
            public int missing;      // 还差几根（每个网络内连通块数 - 1）
            public int extra;        // 多余导线（同一网络里超过「端子数 - 1」根）
            public int wrongColor;   // 颜色不对的导线数
            public bool[] pairOk;
            public bool[] colorOk;
        }

        protected readonly Dictionary<string, int> anNodeOf = new Dictionary<string, int>();
        protected readonly Dictionary<string, string> anParent = new Dictionary<string, string>();

        protected Analysis Analyze()
        {
            int n = wires.Count;
            int nodeCount = nets.Count + ctrlNets.Count;
            Analysis best = new Analysis { pairOk = new bool[n], colorOk = new bool[n], missing = requiredCount, misplaced = n };
            if (n == 0) return best;

            int bestScore = int.MaxValue;
            int masks = 1 << switches.Count;
            var pairOk = new bool[n];
            var colorOk = new bool[n];
            var wireInNode = new int[nodeCount];
            var members = new List<string>[nodeCount];
            for (int i = 0; i < nodeCount; i++) members[i] = new List<string>();
            int[] nodeIdx = new int[n];

            for (int mask = 0; mask < masks; mask++)
            {
                BuildNodeMap(mask, anNodeOf);
                for (int i = 0; i < nodeCount; i++)
                {
                    members[i].Clear();
                    wireInNode[i] = 0;
                }
                foreach (var kv in anNodeOf) members[kv.Value].Add(kv.Key);
                anParent.Clear();
                int misplaced = 0, wrongColor = 0, valid = 0;
                for (int i = 0; i < n; i++)
                {
                    var w = wires[i];
                    int na, nb;
                    if (!anNodeOf.TryGetValue(w.a.node, out na) || !anNodeOf.TryGetValue(w.b.node, out nb) || na != nb)
                    {
                        nodeIdx[i] = -1;
                        misplaced++;
                        pairOk[i] = false;
                        colorOk[i] = false;
                        continue;
                    }
                    nodeIdx[i] = na;
                    valid++;
                    pairOk[i] = true;
                    wireInNode[na]++;
                    Union(w.a.node, w.b.node);
                    bool cOk = WireColorOk(w, na);
                    colorOk[i] = cOk;
                    if (!cOk) wrongColor++;
                }
                int missing = 0, extra = 0;
                for (int k = 0; k < nodeCount; k++)
                {
                    int m = members[k].Count;
                    if (m < 2) continue;
                    int comps = 0;
                    for (int j = 0; j < m; j++)
                    {
                        string x = members[k][j];
                        if (!anParent.ContainsKey(x)) anParent[x] = x;
                        if (Find(x) == x) comps++;
                    }
                    missing += comps - 1;
                    extra += Mathf.Max(0, wireInNode[k] - (m - 1));
                }
                int score = misplaced * 4 + extra * 2 + missing + wrongColor;
                if (score < bestScore)
                {
                    bestScore = score;
                    best.valid = valid;
                    best.misplaced = misplaced;
                    best.missing = missing;
                    best.extra = extra;
                    best.wrongColor = wrongColor;
                    Array.Copy(pairOk, best.pairOk, n);
                    Array.Copy(colorOk, best.colorOk, n);
                }
                if (bestScore == 0) break;
            }
            return best;
        }

        protected string Find(string x)
        {
            string r = x;
            while (anParent[r] != r) r = anParent[r];
            while (anParent[x] != r)
            {
                string nx = anParent[x];
                anParent[x] = r;
                x = nx;
            }
            return r;
        }

        protected void Union(string a, string b)
        {
            if (!anParent.ContainsKey(a)) anParent[a] = a;
            if (!anParent.ContainsKey(b)) anParent[b] = b;
            string ra = Find(a), rb = Find(b);
            if (ra != rb) anParent[ra] = rb;
        }

        protected bool WireColorOk(Wire w, int nodeIndex)
        {
            if (nodeIndex < nets.Count)
            {
                var net = nets[nodeIndex];
                int c;
                if (net.pairColor != null && net.pairColor.TryGetValue(PairKey(w.a.node, w.b.node), out c)) return w.color == c;
                return w.color == net.color;
            }
            return w.color == ctrlNets[nodeIndex - nets.Count].color;
        }

        protected void CheckWiring()
        {
            if (success) return;
            if (!TJAllDone)
            {
                AddMistake();
                ShowStatus(TJIncompleteStatus, ErrorRed, 4f);
                return;
            }
            if (wires.Count == 0)
            {
                AddMistake();
                ShowStatus("还没有接任何导线：先选导线颜色，再点两个端子接线", ErrorRed, 3.2f);
                return;
            }

            var an = Analyze();
            if (an.misplaced > 0)
            {
                AddMistake();
                ShowStatus("有 " + an.misplaced + " 根导线接错了位置：点击该导线可移除，请对照参考图检查", ErrorRed, 4f);
                return;
            }
            if (an.missing > 0)
            {
                AddMistake();
                ShowStatus("接线还不完整：还差 " + an.missing + " 根导线，请对照参考图继续接线", ErrorRed, 4f);
                return;
            }
            if (an.extra > 0)
            {
                AddMistake();
                ShowStatus("有 " + an.extra + " 根多余导线（同一处并了多余的线），请点击多余导线将其移除", ErrorRed, 4f);
                return;
            }
            if (an.wrongColor > 0)
            {
                AddMistake();
                ShowStatus("有 " + an.wrongColor + " 根导线颜色不对，请对照答案检查导线颜色", ErrorRed, 4f);
                return;
            }

            ShowSuccess();
        }

        protected void ResetLevel()
        {
            success = false;
            everPickedColor = false;
            taskMistakes = 0;
            taskTimerRunning = false;
            taskTimerStart = 0f;
            taskTimerStop = 0f;
            mistakeFlash = 0f;
            lastTaskSeconds = -1;
            lastTaskCompleted = -1;
            lastTaskMistakes = -1;
            lastTaskTitle = "";
            lastTaskHint = "";
            for (int i = 0; i < TaskStepCount; i++)
            {
                stepRowState[i] = -1;
                stepChipState[i] = -1;
            }
            if (taskMistakeText != null) taskMistakeText.rectTransform.localScale = Vector3.one;
            if (successOverlay != null) successOverlay.SetActive(false);
            hovered = null;
            ClearWires();
            ResetTJoint();
            RefreshAllTerms();
            selectedColor = DefaultColor;
            UpdateColorButtons();
            UpdateProgress();
            UpdateTaskHint();
            ShowStatus(ResetHint, InfoBg, 2.8f);
        }

        protected int TaskScore(int seconds)
        {
            return Mathf.Clamp(100 - taskMistakes * 10 - Mathf.Max(0, (seconds - 180) / 15) * 2, 0, 100);
        }

        protected void ShowSuccess()
        {
            success = true;
            if (taskTimerRunning && taskTimerStop <= 0f) taskTimerStop = Time.unscaledTime;
            SetWireStart(null);
            HidePreview();
            ShowStatus("校验通过：接线正确！全部导线颜色正确", SuccessGreen, 5f);
            if (successOverlay == null)
            {
                successOverlay = BuildSuccessOverlay();
            }
            int seconds = TaskElapsedSeconds();
            if (resultStatsText != null)
                resultStatsText.text = "用时 " + TaskClock(seconds) + "　　失误 " + taskMistakes + " 次　　评分 " + TaskScore(seconds);
            successOverlay.SetActive(true);
            successOverlay.transform.SetAsLastSibling();
            if (successGroup != null) successGroup.alpha = 0f;
            if (successCardRect != null) successCardRect.localScale = Vector3.one * 0.94f;
            StartCoroutine(PlaySuccessAnim());
        }

        protected IEnumerator PlaySuccessAnim()
        {
            float t = 0f;
            while (t < 0.22f && success)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.22f);
                if (successGroup != null) successGroup.alpha = k;
                if (successCardRect != null) successCardRect.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, k);
                yield return null;
            }
            if (!success) yield break;
            if (successGroup != null) successGroup.alpha = 1f;
            if (successCardRect != null) successCardRect.localScale = Vector3.one;
        }

        protected void UpdateProgress()
        {
            string txt = "已接导线 " + wires.Count + " / " + requiredCount;
            if (desktopProgressText != null) desktopProgressText.text = txt;
            if (mobileProgressText != null) mobileProgressText.text = txt;
            if (bottomBarCountText != null) bottomBarCountText.text = "已接 " + wires.Count + " / " + requiredCount;
        }

        // =====================================================================
        //  运行时程序化精灵
        // =====================================================================
        protected static Sprite BuildRingSprite(int size, float outerR, float innerR)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            float ro = outerR * c;
            float ri = innerR * c;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                    float a = Mathf.Clamp01(ro - d + 0.5f) * Mathf.Clamp01(d - ri + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sp.name = "RuntimeRing";
            return sp;
        }

        protected static Sprite BuildCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                    float a = Mathf.Clamp01(c - 2f - d + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sp.name = "RuntimeCircle";
            return sp;
        }

        protected static Sprite BuildUiRoundedSprite(int size, float radius, float border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = Mathf.Abs(x + 0.5f - c);
                    float py = Mathf.Abs(y + 0.5f - c);
                    float hw = c - 1f;
                    float qx = Mathf.Max(px - (hw - radius), 0f);
                    float qy = Mathf.Max(py - (hw - radius), 0f);
                    float d = Mathf.Sqrt(qx * qx + qy * qy) - radius;
                    float a = Mathf.Clamp01(0.5f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sp.name = "RuntimeUiRounded";
            return sp;
        }

        protected void OnDestroy()
        {
            if (lineMaterial != null) Destroy(lineMaterial);
            if (ringSprite != null) Destroy(ringSprite.texture);
            if (dotRingSprite != null) Destroy(dotRingSprite.texture);
            if (circleSprite != null) Destroy(circleSprite.texture);
            if (uiCardSprite != null) Destroy(uiCardSprite.texture);
            if (uiPillSprite != null) Destroy(uiPillSprite.texture);
            if (uiDotSprite != null) Destroy(uiDotSprite.texture);
            if (uiRowSprite != null) Destroy(uiRowSprite.texture);
        }
    }
}
