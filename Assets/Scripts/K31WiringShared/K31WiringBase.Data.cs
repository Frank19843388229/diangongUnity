using System.Collections.Generic;
using UnityEngine;

namespace K31WiringShared
{
    public abstract partial class K31WiringBase
    {
        // =====================================================================
        //  导线颜色：主回路 黄/绿/红，控制回路黑色，PE 接地用黄绿（三关一致）
        // =====================================================================
        static readonly string[] ColorHex = { "#F2C200", "#28B93C", "#E0352C", "#93B82E", "#16181D" };
        protected static readonly string[] ColorShort = { "黄 L1", "绿 L2", "红 L3", "黄绿 PE", "黑 控制" };
        protected virtual string[] ColorNames
        {
            get
            {
                return new[] { "黄色 L1 相线", "绿色 L2 相线", "红色 L3 相线", "黄绿色 PE 接地线", "黑色 控制线" };
            }
        }
        protected static readonly Color[] WirePalette = BuildPalette();
        protected const int ColL1 = 0, ColL2 = 1, ColL3 = 2, ColPE = 3, ColCtrl = 4;
        // 进关卡默认选黑色：控制回路都是黑线
        protected const int DefaultColor = ColCtrl;

        protected static Color[] BuildPalette()
        {
            var arr = new Color[ColorHex.Length];
            for (int i = 0; i < arr.Length; i++)
            {
                Color c;
                if (!ColorUtility.TryParseHtmlString(ColorHex[i], out c)) c = Color.white;
                arr[i] = c;
            }
            return arr;
        }

        // =====================================================================
        //  端子表
        // =====================================================================
        protected struct TermDef
        {
            public string id;        // 物理端子 id
            public string node;      // 电气节点（同名即同一节点，如接触器上、下两个 A2）
            public string display;   // 提示文字里用的名字
            public int part;         // 所属器件（< 0 表示运行时生成的电源 / 地排圆点）
            public float px, py;     // 器件端子：原图像素坐标
            public string anchor;    // 圆点端子：相对哪个端子偏移
            public Vector2 offset;   // 圆点端子：相对锚点的偏移
            public string label;     // 端子旁的文字（空 = 不画，图片上已印有标识）
            public Vector2 labelOffset;
            public TextAnchor labelAnchor;
            public float labelScale;
            public bool lightLabel;  // 深色器件上用白字
            public Color? labelCol;  // 指定标签颜色（空 = 按 lightLabel 自动取色）
            public int dotColor;     // 圆点端子的颜色（< 0 = 灰色展示点）
            public int ring;         // 图片上端子环的外径（px），运行时高亮环画在它外侧
            public int exit;         // 导线出线方向：2 = 按端子在器件上的位置自动，0 = 不指定，+1 向上，-1 向下
        }

        protected readonly List<TermDef> defs = new List<TermDef>();

        protected void DefPart(string id, int part, float px, float py, string display, string label = "",
            float lx = 0f, float ly = 0.28f, TextAnchor la = TextAnchor.MiddleCenter, float ls = 0.42f,
            bool light = false, string node = null, int ring = 30, int exit = 2, Color? labelCol = null)
        {
            defs.Add(new TermDef
            {
                id = id, node = node ?? id, display = display, part = part, px = px, py = py,
                label = label, labelOffset = new Vector2(lx, ly), labelAnchor = la,
                labelScale = ls, lightLabel = light, labelCol = labelCol, dotColor = -1, ring = ring, exit = exit
            });
        }

        protected void DefDot(string id, string anchorId, float dx, float dy, string display, string label, float lx, float ly, int color, float ls = 0.5f)
        {
            defs.Add(new TermDef
            {
                id = id, node = id, display = display, part = -1, anchor = anchorId, offset = new Vector2(dx, dy),
                label = label, labelOffset = new Vector2(lx, ly), labelAnchor = TextAnchor.MiddleCenter,
                labelScale = ls, lightLabel = false, labelCol = null, dotColor = color, ring = 0, exit = 0
            });
        }

        // =====================================================================
        //  接线答案：按「电气网络」校验，而不是逐根比对固定线对
        //  - AddNet：必须直接连通的一组端子（主回路、PE 等），带默认颜色；AddNetPair 给个别线对另指定颜色
        //  - AddCtrl / AddSwitch：控制回路。触点、线圈两个端子没有极性，所以每个触点允许正接或反接，
        //    校验时取错误最少的那种朝向。
        // =====================================================================
        protected class Net
        {
            public int color;
            public List<string> terms = new List<string>();
            public Dictionary<string, int> pairColor;   // 个别线对另有颜色
        }
        protected class Sw
        {
            public string a, b;
            public int n0, n1;
        }

        protected readonly List<Net> nets = new List<Net>();          // 固定网络
        protected readonly List<Net> ctrlNets = new List<Net>();      // 控制回路原理图节点（固定部分）
        protected readonly List<Sw> switches = new List<Sw>();        // 可翻转的触点 / 线圈
        protected int requiredCount;

        protected void AddNet(int color, params string[] ts)
        {
            var n = new Net { color = color };
            n.terms.AddRange(ts);
            nets.Add(n);
        }

        protected void AddNetPair(int netIndex, string a, string b, int color)
        {
            var n = nets[netIndex];
            if (n.pairColor == null) n.pairColor = new Dictionary<string, int>();
            n.pairColor[PairKey(a, b)] = color;
        }

        protected void AddCtrl(int color, params string[] ts)
        {
            var n = new Net { color = color };
            n.terms.AddRange(ts);
            ctrlNets.Add(n);
        }

        protected void AddSwitch(string a, string b, int n0, int n1)
        {
            switches.Add(new Sw { a = a, b = b, n0 = n0, n1 = n1 });
        }

        protected static string PairKey(string a, string b)
        {
            return string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;
        }

        // 某种触点朝向下，把全部网络接通所需的最少导线数
        protected int CountRequired(int mask)
        {
            var nodeOf = new Dictionary<string, int>();
            BuildNodeMap(mask, nodeOf);
            var size = new int[nets.Count + ctrlNets.Count];
            foreach (var kv in nodeOf) size[kv.Value]++;
            int total = 0;
            for (int i = 0; i < size.Length; i++) total += Mathf.Max(0, size[i] - 1);
            return total;
        }

        // 逻辑端子 → 网络编号：0 .. nets.Count-1 是固定网络，之后依次是控制回路各节点
        protected void BuildNodeMap(int mask, Dictionary<string, int> nodeOf)
        {
            nodeOf.Clear();
            for (int i = 0; i < nets.Count; i++)
            {
                var ts = nets[i].terms;
                for (int j = 0; j < ts.Count; j++) nodeOf[ts[j]] = i;
            }
            int offset = nets.Count;
            for (int i = 0; i < ctrlNets.Count; i++)
            {
                var ts = ctrlNets[i].terms;
                for (int j = 0; j < ts.Count; j++) nodeOf[ts[j]] = offset + i;
            }
            for (int i = 0; i < switches.Count; i++)
            {
                var s = switches[i];
                bool flip = (mask & (1 << i)) != 0;
                nodeOf[s.a] = offset + (flip ? s.n1 : s.n0);
                nodeOf[s.b] = offset + (flip ? s.n0 : s.n1);
            }
        }
    }
}
