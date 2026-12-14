using UnityEngine;

namespace ClimbPole2
{
    public enum Gear { Harness, Rope, Clasp }

    public class StepDef
    {
        public string Phase;
        public string Title;
        public string Hint;
        public StepDef(string phase, string title, string hint)
        {
            Phase = phase; Title = title; Hint = hint;
        }
    }

    public static class GameDefs
    {
        public const float PoleX = -0.86f;
        public const float ActorX = -0.55f;
        public const float FloorY = 0f;
        public const float ClimbTarget = 2.0f;
        public const float ActorHeight = 1.72f;

        public static readonly Color Panel = Hex("#0A1720EE");
        public static readonly Color PanelSoft = Hex("#102532F2");
        public static readonly Color Row = Hex("#122A38");
        public static readonly Color Accent = Hex("#2BB3C0");
        public static readonly Color Accent2 = Hex("#F2994A");
        public static readonly Color Good = Hex("#2FBF71");
        public static readonly Color Warn = Hex("#F2C94C");
        public static readonly Color Bad = Hex("#E2574C");
        public static readonly Color Text = Hex("#EAF2FA");
        public static readonly Color Muted = Hex("#8FA6BD");
        public static readonly Color Dim = Hex("#4E6577");
        public static readonly Color Ink = Hex("#0B1A22");

        public static Color Hex(string s)
        {
            Color c;
            return ColorUtility.TryParseHtmlString(s, out c) ? c : Color.white;
        }

        public static StepDef[] Steps()
        {
            return new[]
            {
                new StepDef("阶段一 · 防护检查", "检查安全带",
                    "点击右侧“安全带”，再依次检查胸前的 D 形环、腰带和腿带"),
                new StepDef("阶段二 · 登杆准备", "安全绳冲击试验",
                    "点击“安全绳”系到电杆上，长按按钮 2 秒完成冲击试验"),
                new StepDef("阶段二 · 登杆准备", "脚扣冲击试验",
                    "点击“脚扣”穿到双脚，长按按钮 2 秒完成冲击试验"),
                new StepDef("阶段三 · 登杆作业", "登杆至 2 米",
                    "左右脚交替点击上杆；上升途中脚扣不可交叉，到达 2 米高度"),
                new StepDef("阶段三 · 登杆作业", "悬挂安全绳",
                    "选择一个高于腰部的挂点，做到“高挂低用”"),
                new StepDef("阶段三 · 登杆作业", "杆上作业",
                    "保持三点接触，用左 / 右按钮修正平衡，坚持 8 秒"),
                new StepDef("阶段四 · 下杆收尾", "下杆与收尾",
                    "点击“下杆”回到地面，再把安全带、安全绳、脚扣依次拆除")
            };
        }
    }
}
