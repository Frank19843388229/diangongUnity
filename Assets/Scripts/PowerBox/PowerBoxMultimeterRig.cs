using UnityEngine;

namespace PowerBox
{
    /// <summary>
    /// 数字万用表工作台：从 Scene2 的「万用表通断测试」整套搬过来。
    /// 表身 + 可旋转档位旋钮（MultimeterDial）+ 红黑表笔（ProbeDrag2D）+ 表笔导线（ProbeLeadWire）。
    /// 表身固定不动，玩家先转旋钮到蜂鸣档，再把两支表笔的笔尖搭到要检测的器件两端；
    /// 是否检测通过由 PowerBoxLevel 读两支笔尖的位置判定（这里只管外观、拖动和接触点）。
    /// </summary>
    [DisallowMultipleComponent]
    public class PowerBoxMultimeterRig : MonoBehaviour
    {
        // Scene2 里表笔缩放 0.38 / 表身缩放 0.4205，这里保持同样比例
        const float ProbeScaleRatio = 0.904f;
        const float ContactDotSize = 0.20f; // 笔尖接触点直径（设计单位）

        public MultimeterDial Dial { get; private set; }
        public ProbeDrag2D RedProbe { get; private set; }
        public ProbeDrag2D BlackProbe { get; private set; }
        public SpriteRenderer Body { get; private set; }
        public SpriteRenderer Shadow { get; private set; }

        SpriteRenderer dotRed, dotBlack;
        TextMesh gearText;

        static readonly Color GearTextColor = new Color(0.105f, 0.153f, 0.2f, 1f);   // #1B2733
        static readonly Color GearTextGood = new Color(0.086f, 0.639f, 0.29f, 1f);   // #16A34A

        public Vector3 RedTip => RedProbe != null ? RedProbe.Tip.position : Vector3.zero;
        public Vector3 BlackTip => BlackProbe != null ? BlackProbe.Tip.position : Vector3.zero;

        static Sprite circleRed, circleBlack;

        /// <summary>在 parent（PowerBox 的 worldRoot）下搭一套万用表，center 为表身中心（设计坐标）。</summary>
        public static PowerBoxMultimeterRig Build(Transform parent, Vector2 center, float bodyHeight,
            Material mat, Sprite shadowSprite)
        {
            Sprite bodySprite = Resources.Load<Sprite>("PowerBox/multimeter");
            Sprite probeRedSprite = Resources.Load<Sprite>("PowerBox/dmm_probe_red");
            Sprite probeBlackSprite = Resources.Load<Sprite>("PowerBox/dmm_probe_black");
            if (bodySprite == null || probeRedSprite == null || probeBlackSprite == null)
            {
                Debug.LogWarning("[PowerBox] 万用表资源缺失，无法搭建万用表工作台");
                return null;
            }

            var rootGo = new GameObject("数字万用表工作台");
            rootGo.transform.SetParent(parent, false);
            rootGo.transform.localPosition = new Vector3(center.x, center.y, 0f);
            var rig = rootGo.AddComponent<PowerBoxMultimeterRig>();

            float ws = Mathf.Max(0.01f, parent.lossyScale.x);
            Vector3 native = bodySprite.bounds.size;
            float bodyScale = bodyHeight / Mathf.Max(0.01f, native.y);
            float bodyWidth = native.x * bodyScale;

            if (shadowSprite != null)
            {
                var shGo = new GameObject("表身阴影");
                shGo.transform.SetParent(rootGo.transform, false);
                shGo.transform.localPosition = new Vector3(0.035f, -0.085f, 0f);
                shGo.transform.localScale = new Vector3(bodyWidth * 1.34f + 0.04f, bodyHeight * 1.26f + 0.04f, 1f);
                var sh = shGo.AddComponent<SpriteRenderer>();
                sh.sprite = shadowSprite;
                sh.sortingOrder = 14;
                if (mat != null) sh.sharedMaterial = mat;
                rig.Shadow = sh;
            }

            // ---------------- 表身 + 插孔 + 旋钮 ----------------
            var bodyGo = new GameObject("表身");
            bodyGo.transform.SetParent(rootGo.transform, false);
            bodyGo.transform.localPosition = Vector3.zero;
            bodyGo.transform.localScale = new Vector3(bodyScale, bodyScale, 1f);
            var bodySr = bodyGo.AddComponent<SpriteRenderer>();
            bodySr.sprite = bodySprite;
            bodySr.sortingOrder = 18;
            if (mat != null) bodySr.sharedMaterial = mat;
            rig.Body = bodySr;

            Transform jackV = NewChild(bodyGo.transform, "插孔_VΩ", new Vector3(1.196f, -2.125f, 0f));
            Transform jackCom = NewChild(bodyGo.transform, "插孔_COM", new Vector3(0.406f, -2.139f, 0f));

            // MultimeterDial 在 Awake 里按字段值抠旋钮、建档位标注，所以先关掉物体、配好字段再激活
            bodyGo.SetActive(false);
            var dial = bodyGo.AddComponent<MultimeterDial>();
            // 表身只有 2 个单位高，8 个档位标注围着旋钮会糊成一团：
            // 改为在表身上方显示一行当前档位（见 Update），旋钮照旧可拖着转、可点击换档
            dial.showGearLabels = false;
            dial.startIndex = 1;               // 开场在交流电压档，玩家需要自己转到蜂鸣档
            dial.ownToast = false;             // 提示统一走关卡自己的提示条
            dial.continuityReadyHint = "把红黑表笔搭到要检测的器件两端";
            bodyGo.SetActive(true);
            rig.Dial = dial;

            // 表身上方的档位读数
            var gearGo = new GameObject("档位读数");
            gearGo.transform.SetParent(rootGo.transform, false);
            gearGo.transform.localPosition = new Vector3(0f, bodyHeight * 0.5f + 0.14f, 0f);
            var gearText = gearGo.AddComponent<TextMesh>();
            gearText.font = ClimbPole.UITheme.Font;
            gearText.fontSize = 46;
            gearText.characterSize = 0.050f * ws;
            gearText.anchor = TextAnchor.MiddleCenter;
            gearText.alignment = TextAlignment.Center;
            gearText.fontStyle = FontStyle.Bold;
            gearText.text = "档位 · " + dial.CurrentName;
            gearText.color = GearTextColor;
            var gearMr = gearGo.GetComponent<MeshRenderer>();
            if (gearMr != null)
            {
                gearMr.sharedMaterial = gearText.font.material;
                gearMr.sortingOrder = 201;
            }
            rig.gearText = gearText;

            // ---------------- 红黑表笔 ----------------
            float probeScale = bodyScale * ProbeScaleRatio;
            float halfW = bodyWidth * 0.5f;
            Vector2 redLocal = new Vector2(-halfW - 0.76f, 0.55f);
            Vector2 blackLocal = new Vector2(-halfW - 0.76f, -0.62f);
            rig.RedProbe = BuildProbe(rootGo.transform, "红表笔", probeRedSprite, redLocal, -7f, probeScale, ws, mat,
                jackV, new Color(0.72f, 0.13f, 0.11f, 1f));
            rig.BlackProbe = BuildProbe(rootGo.transform, "黑表笔", probeBlackSprite, blackLocal, 7f, probeScale, ws, mat,
                jackCom, new Color(0.08f, 0.09f, 0.11f, 1f));

            // ---------------- 笔尖接触点标记 ----------------
            rig.dotRed = BuildDot(rootGo.transform, "接触点_红", GetDotSprite(true));
            rig.dotBlack = BuildDot(rootGo.transform, "接触点_黑", GetDotSprite(false));

            return rig;
        }

        static Transform NewChild(Transform parent, string name, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static ProbeDrag2D BuildProbe(Transform parent, string name, Sprite sprite, Vector2 localPos, float rotZ,
            float scale, float ws, Material mat, Transform socket, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(localPos.x, localPos.y, 0f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            go.transform.localScale = new Vector3(scale, scale, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 30;
            if (mat != null) sr.sharedMaterial = mat;

            Transform tip = NewChild(go.transform, "笔尖", new Vector3(2.12f, 0f, 0f));
            Transform wireEnd = NewChild(go.transform, "出线口", new Vector3(-2.12f, -0.38f, 0f));

            // 先关掉再挂组件：ProbeDrag2D.Awake 会记录开场位置、ProbeLeadWire.Awake 按字段建线，
            // 必须等字段都配好再激活
            go.SetActive(false);
            var drag = go.AddComponent<ProbeDrag2D>();
            drag.tip = tip;
            drag.dragSortingOrder = 40;
            drag.edgePadding = 0.15f * ws;
            drag.minimumHitDiameterPixels = 48f;

            var lead = go.AddComponent<ProbeLeadWire>();
            lead.wireEnd = wireEnd;
            lead.socket = socket;
            lead.color = color;
            lead.thickness = 0.058f * ws;
            lead.segments = 28;
            lead.startSag = 0.26f * ws;
            lead.endSag = 0.34f * ws;
            lead.sortingOrder = 16;            // 走在表身下面，导线从表身后方接进插孔
            go.SetActive(true);
            return drag;
        }

        static SpriteRenderer BuildDot(Transform parent, string name, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * ContactDotSize;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 29;              // 器件(20)之上、表笔(30)之下
            sr.enabled = false;
            return sr;
        }

        /// <summary>笔尖落在器件上时在笔尖位置亮出接触点，离开则隐藏。</summary>
        public void SetContact(bool red, bool on, Vector3 worldTip)
        {
            var dot = red ? dotRed : dotBlack;
            if (dot == null) return;
            if (dot.enabled != on) dot.enabled = on;
            if (on)
            {
                Vector3 p = worldTip;
                p.z = dot.transform.position.z;
                dot.transform.position = p;
            }
        }

        public void ResetProbes()
        {
            if (RedProbe != null) RedProbe.ResetToHome();
            if (BlackProbe != null) BlackProbe.ResetToHome();
            if (dotRed != null) dotRed.enabled = false;
            if (dotBlack != null) dotBlack.enabled = false;
        }

        void Update()
        {
            if (gearText == null || Dial == null) return;
            string t = "档位 · " + Dial.CurrentName;
            if (gearText.text != t)
            {
                gearText.text = t;
                gearText.color = Dial.ContinuityEnabled ? GearTextGood : GearTextColor;
            }
        }

        public void ResetAll()
        {
            ResetProbes();
            if (Dial != null) Dial.ResetDial();
        }

        /// <summary>指针是否落在表身或表笔上（落在上面时不要再去抓托盘里的器件）。</summary>
        public bool PointerOverRig(Vector2 screen)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 w = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
            if (Body != null && Body.sprite != null)
            {
                Bounds bb = Body.bounds;
                if (w.x >= bb.min.x && w.x <= bb.max.x && w.y >= bb.min.y && w.y <= bb.max.y) return true;
            }
            return PointOnProbe(RedProbe, w) || PointOnProbe(BlackProbe, w);
        }

        static bool PointOnProbe(ProbeDrag2D probe, Vector3 world)
        {
            if (probe == null) return false;
            var sr = probe.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) return false;
            Vector3 l = probe.transform.InverseTransformPoint(world);
            Bounds b = sr.sprite.bounds;
            return l.x >= b.min.x && l.x <= b.max.x && l.y >= b.min.y && l.y <= b.max.y;
        }

        /// <summary>圆形接触点：实色内盘 + 白色描边，器件和托盘上都看得清。</summary>
        static Sprite GetDotSprite(bool red)
        {
            if (red && circleRed != null) return circleRed;
            if (!red && circleBlack != null) return circleBlack;

            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            float rOut = n * 0.5f - 1f;
            float rRing = rOut - 7f;
            Color32 fill = red ? new Color32(235, 60, 50, 255) : new Color32(30, 30, 36, 255);
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    int i = y * n + x;
                    if (d > rOut) px[i] = new Color32(255, 255, 255, 0);
                    else if (d > rRing) px[i] = new Color32(255, 255, 255, 255);
                    else px[i] = d > rRing - 1.5f ? new Color32(255, 255, 255, 128) : fill;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            if (red) circleRed = s; else circleBlack = s;
            return s;
        }
    }
}
