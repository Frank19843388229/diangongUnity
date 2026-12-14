namespace ClimbPole
{
    /// <summary>All wearable / deployable equipment used by the drill.</summary>
    public enum Gear
    {
        Helmet,
        Gloves,
        Shoes,
        Belt,
        FootClasp,
        FallArrester,
        SafetyRope,
        Fence,
        Sign
    }

    public enum ImpactKind
    {
        WrapStrap,
        SafetyRope,
        FootClasp
    }

    public enum AdjustKind
    {
        WaistBelt,
        ChestBuckle,
        LegStrap
    }

    public enum ButtonStyle
    {
        Primary,
        Success,
        Ghost,
        Danger
    }

    /// <summary>Static helper for Chinese display names.</summary>
    public static class Names
    {
        public static string Of(Gear g)
        {
            switch (g)
            {
                case Gear.Helmet: return "安全帽";
                case Gear.Gloves: return "绝缘手套";
                case Gear.Shoes: return "绝缘鞋";
                case Gear.Belt: return "安全带";
                case Gear.FootClasp: return "脚扣";
                case Gear.FallArrester: return "防坠器";
                case Gear.SafetyRope: return "安全绳";
                case Gear.Fence: return "围栏";
                case Gear.Sign: return "警示牌";
            }
            return g.ToString();
        }
    }
}
