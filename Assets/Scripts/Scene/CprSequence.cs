using UnityEngine;

/// <summary>
/// 心肺复苏分步流程（高压 / 低压触电关卡共用，不含任何 UI）。
/// 判断意识（轻拍双肩呼唤 → 挥臂呼救）→ 判断呼吸脉搏 → 胸外按压 30 次（100–120 次/分）
/// → 开放气道（清理口腔异物 → 仰头举颏）→ 人工呼吸 2 次，共 CycleCount 个循环（30 : 2）。
/// 各步骤入口都校验当前步骤，乱序点击不会跳步。
/// </summary>
public sealed class CprSequence
{
    public enum Step { Judge, CallHelp, Pulse, Compress, Airway, Breathe, Done }

    /// <summary>实训循环数：课堂用时考虑默认 2 个循环（真实操作为 5 个），改这一个数即可调整难度。</summary>
    public const int CycleCount = 2;
    public const int CompressionsPerCycle = 30;
    public const int BreathsPerCycle = 2;

    /// <summary>规格 100–120 次/分，取中值 110 作为目标频率。</summary>
    public const float TargetBpm = 110f;
    /// <summary>容差 ±15 → 95–125 次/分视为达标。</summary>
    public const float ToleranceBpm = 15f;
    /// <summary>按压间隔超过该值视为节奏中断，重新计拍。</summary>
    public const float RhythmBreakSeconds = 1.8f;
    /// <summary>判断呼吸脉搏（一听二看三感受 + 触摸颈动脉）的用秒数。</summary>
    public const float PulseCheckSeconds = 3f;
    /// <summary>规范吹气时长下限（秒）：不足 1 秒胸廓通常抬不起来，本次不计入。</summary>
    public const float BreathMinSeconds = 1f;
    /// <summary>规范吹气时长上限（秒）：超过 2 秒吹气过猛，易致胃胀气。</summary>
    public const float BreathMaxSeconds = 2f;
    /// <summary>按住超过这个时长强制松口（防止一直按着不放）。</summary>
    public const float BreathHoldCap = 2.6f;

    public Step Current { get; private set; } = Step.Judge;
    /// <summary>当前第几个循环，从 1 起。</summary>
    public int Cycle { get; private set; } = 1;
    /// <summary>本循环已计入的达标按压次数。</summary>
    public int Compressions { get; private set; }
    /// <summary>本循环已吹气次数。</summary>
    public int Breaths { get; private set; }
    public bool AirwayCleared { get; private set; }
    /// <summary>全程实际点击按压的总次数（含频率不达标的）。</summary>
    public int TotalCompressions { get; private set; }
    /// <summary>全程频率达标的按压次数。</summary>
    public int InBandCompressions { get; private set; }
    /// <summary>全程实际吹气次数（含时长不规范的）。</summary>
    public int TotalBreaths { get; private set; }
    /// <summary>全程吹气时长规范（1—2 秒）的次数。</summary>
    public int GoodBreaths { get; private set; }

    readonly float[] intervals = new float[4];
    int intervalCount, intervalCursor;
    float lastAt = -1f;

    /// <summary>一次按压的判定结果。</summary>
    public struct Compression
    {
        /// <summary>本次频率达标，已计入 30 次。</summary>
        public bool counted;
        /// <summary>本次是起始拍或节奏中断后的首拍，没有间隔可比。</summary>
        public bool first;
        /// <summary>本次按压使本循环 30 次完成，流程已转到开放气道。</summary>
        public bool cycleDone;
        public int bpm;
        public bool inBand;
    }

    /// <summary>当前按压频率（次/分）：最近几次间隔的滚动平均；节奏中断后返回 0。</summary>
    public float CurrentBpm
    {
        get
        {
            if (lastAt < 0f || intervalCount == 0) return 0f;
            if (Time.unscaledTime - lastAt > RhythmBreakSeconds) return 0f;
            float sum = 0f;
            for (int i = 0; i < intervalCount; i++) sum += intervals[i];
            return sum <= 0.0001f ? 0f : 60f * intervalCount / sum;
        }
    }

    public bool InBand
    {
        get { return intervalCount > 0 && Mathf.Abs(CurrentBpm - TargetBpm) <= ToleranceBpm; }
    }

    public bool Complete
    {
        get { return Current == Step.Done; }
    }

    public int InBandPercent
    {
        get { return TotalCompressions <= 0 ? 0 : Mathf.RoundToInt(100f * InBandCompressions / TotalCompressions); }
    }

    /// <summary>吹气时长规范率（%），用于结果页与规范度评分。</summary>
    public int BreathPercent
    {
        get { return TotalBreaths <= 0 ? 0 : Mathf.RoundToInt(100f * GoodBreaths / TotalBreaths); }
    }

    public void Reset()
    {
        Current = Step.Judge;
        Cycle = 1;
        Compressions = 0;
        Breaths = 0;
        AirwayCleared = false;
        TotalCompressions = 0;
        InBandCompressions = 0;
        TotalBreaths = 0;
        GoodBreaths = 0;
        ResetRate();
    }

    void ResetRate()
    {
        intervalCount = 0;
        intervalCursor = 0;
        lastAt = -1f;
        for (int i = 0; i < intervals.Length; i++) intervals[i] = 0f;
    }

    // ------------------------------------------------------------------ 各步骤入口

    /// <summary>轻拍双肩、大声呼唤 → 伤者无反应，进入呼救。</summary>
    public bool TapAndCall()
    {
        if (Current != Step.Judge) return false;
        Current = Step.CallHelp;
        return true;
    }

    /// <summary>挥动手臂呼救 → 进入判断呼吸脉搏。</summary>
    public bool CallForHelp()
    {
        if (Current != Step.CallHelp) return false;
        Current = Step.Pulse;
        return true;
    }

    /// <summary>判断呼吸脉搏结束：无呼吸、无颈动脉搏动 → 进入胸外按压。</summary>
    public bool PulseChecked()
    {
        if (Current != Step.Pulse) return false;
        BeginCycle();
        return true;
    }

    /// <summary>开放气道第一步：头偏向一侧，清理口腔异物。</summary>
    public bool ClearAirway()
    {
        if (Current != Step.Airway || AirwayCleared) return false;
        AirwayCleared = true;
        return true;
    }

    /// <summary>开放气道第二步：仰头举颏 → 进入人工呼吸。</summary>
    public bool TiltHead()
    {
        if (Current != Step.Airway || !AirwayCleared) return false;
        Current = Step.Breathe;
        Breaths = 0;
        return true;
    }

    /// <summary>一次吹气的判定结果。</summary>
    public struct Breath
    {
        /// <summary>本次计入 2 次吹气（时长达到 1 秒）。</summary>
        public bool counted;
        /// <summary>吹气不足 1 秒，胸廓未抬起，本次不计入、需要重吹。</summary>
        public bool tooShort;
        /// <summary>吹气超过 2 秒，已计入但判为不规范。</summary>
        public bool tooLong;
        /// <summary>实际按住时长（秒）。</summary>
        public float heldSeconds;
        /// <summary>本次吹气使本循环 2 次完成，流程已转到下一循环或全部完成。</summary>
        public bool cycleDone;
    }

    /// <summary>按住吹气后松手：按按住时长判定本次吹气是否规范、是否计入 2 次。</summary>
    public Breath RegisterBreath(float heldSeconds)
    {
        var r = new Breath { heldSeconds = heldSeconds };
        if (Current != Step.Breathe) return r;

        // 时间太短：气没进去，不计入，让学员重吹
        if (heldSeconds < BreathMinSeconds)
        {
            r.tooShort = true;
            return r;
        }

        r.counted = true;
        r.tooLong = heldSeconds > BreathMaxSeconds;
        TotalBreaths++;
        if (!r.tooLong) GoodBreaths++;
        Breaths++;

        if (Breaths < BreathsPerCycle) return r;

        r.cycleDone = true;
        if (Cycle >= CycleCount)
        {
            Current = Step.Done;
            return r;
        }
        Cycle++;
        BeginCycle();
        return r;
    }

    void BeginCycle()
    {
        Compressions = 0;
        AirwayCleared = false;
        ResetRate();
        Current = Step.Compress;
    }

    /// <summary>记录一次按压：只有频率落在达标区间的按压才计入 30 次。</summary>
    public Compression RegisterCompression(float now)
    {
        var r = new Compression();
        if (Current != Step.Compress) return r;

        float interval = lastAt < 0f ? -1f : now - lastAt;
        r.first = interval < 0f || interval > RhythmBreakSeconds;
        if (r.first)
        {
            intervalCount = 0;
            intervalCursor = 0;
        }
        else
        {
            intervals[intervalCursor] = interval;
            intervalCursor = (intervalCursor + 1) % intervals.Length;
            if (intervalCount < intervals.Length) intervalCount++;
        }
        lastAt = now;

        TotalCompressions++;
        r.inBand = InBand;
        r.bpm = Mathf.RoundToInt(CurrentBpm);
        if (r.inBand)
        {
            Compressions++;
            InBandCompressions++;
            r.counted = true;
        }

        if (Compressions >= CompressionsPerCycle)
        {
            r.cycleDone = true;
            Current = Step.Airway;
        }
        return r;
    }
}
