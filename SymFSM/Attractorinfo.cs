namespace SymFSM;

/// <summary>
/// Информация об аттракторе (цикле) для состояния.
/// Упакована в один long: 20 бит — representative, 20 бит — cycleLength, 24 бит — stepsToCycle.
/// </summary>
public readonly struct AttractorInfo
{
    /// <summary>Минимальный (канонический) элемент цикла.</summary>
    public int Representative { get; }
    /// <summary>Длина цикла (период).</summary>
    public int CycleLength { get; }
    /// <summary>Число шагов от исходного состояния до входа в цикл.</summary>
    public int StepsToCycle { get; }

    public AttractorInfo(int representative, int cycleLength, int stepsToCycle)
    {
        Representative = representative;
        CycleLength = cycleLength;
        StepsToCycle = stepsToCycle;
    }

    // layout: [63..40] stepsToCycle(24) | [39..20] cycleLength(20) | [19..0] representative(20)
    public long Pack() =>
        ((long)(StepsToCycle & 0xFFFFFF) << 40) |
        ((long)(CycleLength & 0xFFFFF) << 20) |
         (long)(Representative & 0xFFFFF);

    public static AttractorInfo Unpack(long v) => new(
        representative: (int)(v & 0xFFFFF),
        cycleLength: (int)((v >> 20) & 0xFFFFF),
        stepsToCycle: (int)((v >> 40) & 0xFFFFFF));

    public override string ToString() =>
        $"rep={Representative}, cycle={CycleLength}, stepsTo={StepsToCycle}";
}
