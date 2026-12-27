namespace K3301
{
    public partial class K3301SitePowerLevel
    {
        /// <summary>DebugState() 的阶段内细节（自动化测试用）。</summary>
        string DebugStageState()
        {
            switch (stage)
            {
                case K33Stage.Wire: return DebugWire();
                case K33Stage.Test: return DebugTest();
                case K33Stage.Power: return DebugPower();
                case K33Stage.Finish: return DebugFinish();
                default: return "";
            }
        }
    }
}
