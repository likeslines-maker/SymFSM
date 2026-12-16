namespace SymFSM.Reliability;

/// <summary>
/// CTL-верификация с надёжностью.
/// Расширяет SymFSM.CtlModelChecker семантикой R и consistency.
///
/// Базовые CTL-операторы делегируются .Base.
/// </summary>
public sealed class ReliabilityCtlModelChecker
{
    private readonly ReliabilityGraph _graph;

    /// <summary>Базовый SymFSM CTL (булевы операторы).</summary>
    public CtlModelChecker Base { get; }

    public ReliabilityCtlModelChecker(ReliabilityGraph graph)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        Base = new CtlModelChecker(graph.Succ);
    }

    // --------------------------------------------------------
    // Базовые CTL (делегируются)
    // --------------------------------------------------------

    public bool[] EF(bool[] p) => Base.EF(p);
    public bool[] AG(bool[] p) => Base.AG(p);
    public bool[] EG(bool[] p) => Base.EG(p);
    public bool[] AF(bool[] p) => Base.AF(p);
    public bool[] EU(bool[] p, bool[] q) => Base.EU(p, q);
    public bool[] AU(bool[] p, bool[] q) => Base.AU(p, q);
    public bool[] EX(bool[] p) => Base.EX(p);
    public bool[] AX(bool[] p) => Base.AX(p);

    // --------------------------------------------------------
    // Reliability-weighted CTL
    // --------------------------------------------------------

    /// <summary>
    /// AG над множеством с надёжностью ≥ threshold.
    /// Состояния с reliability[i] &lt; threshold считаются «плохими».
    /// AG(reliable) = всегда в множестве надёжных.
    /// </summary>
    public bool[] AG(double[] reliability, double threshold)
    {
        var set = Threshold(reliability, threshold);
        return Base.AG(set);
    }

    /// <summary>
    /// AF над множеством с consistency ≥ threshold.
    /// AF(consistent) = неизбежно достигаем consistency.
    /// </summary>
    public bool[] AF(double[] consistency, double threshold)
    {
        var set = Threshold(consistency, threshold);
        return Base.AF(set);
    }

    /// <summary>
    /// EG над множеством с safety ≥ threshold.
    /// EG(safe) = существует бесконечный безопасный путь.
    /// </summary>
    public bool[] EG(double[] safety, double threshold)
    {
        var set = Threshold(safety, threshold);
        return Base.EG(set);
    }

    /// <summary>
    /// EU над двумя множествами с надёжностью.
    /// E[p U q] = существует путь, где p (reliability ≥ t) держится до q.
    /// </summary>
    public bool[] EU(double[] p, double[] q, double threshold)
    {
        var pSet = Threshold(p, threshold);
        var qSet = Threshold(q, threshold);
        return Base.EU(pSet, qSet);
    }

    // --------------------------------------------------------

    private static bool[] Threshold(double[] values, double threshold)
    {
        var result = new bool[values.Length];
        for (int i = 0; i < values.Length; i++)
            result[i] = values[i] >= threshold;
        return result;
    }
}