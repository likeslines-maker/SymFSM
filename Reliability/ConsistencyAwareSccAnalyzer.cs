namespace SymFSM.Reliability;

/// <summary>
/// SCC-анализ с семантикой согласованности.
///   - FindConsistentScc — SCC, где средняя consistency ≥ threshold
///   - FindReliableScc   — SCC, где средняя reliability ≥ threshold
/// </summary>
public sealed class ConsistencyAwareSccAnalyzer
{
    private readonly ReliabilityGraph _graph;
    private readonly SccAnalyzer _scc;

    public ConsistencyAwareSccAnalyzer(ReliabilityGraph graph)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _scc = new SccAnalyzer(graph.Succ);
    }

    public SccAnalyzer Base => _scc;

    /// <summary>
    /// Найти SCC, где средняя согласованность узлов ≥ threshold.
    /// </summary>
    public IReadOnlyList<int> FindConsistentScc(double threshold)
    {
        return FilterSccByMetric(_graph.NodeConsistency, threshold);
    }

    /// <summary>
    /// Найти SCC, где средняя надёжность узлов ≥ threshold.
    /// </summary>
    public IReadOnlyList<int> FindReliableScc(double threshold)
    {
        return FilterSccByMetric(_graph.NodeReliability, threshold);
    }

    /// <summary>
    /// Найти SCC, где согласованность ≥ consistencyThreshold
    /// И надёжность ≥ reliabilityThreshold.
    /// </summary>
    public IReadOnlyList<int> FindReliableConsistentScc(
        double consistencyThreshold,
        double reliabilityThreshold)
    {
        var byConsistency = new HashSet<int>(FindConsistentScc(consistencyThreshold));
        var byReliability = new HashSet<int>(FindReliableScc(reliabilityThreshold));

        return byConsistency.Intersect(byReliability).ToList();
    }

    // --------------------------------------------------------

    private List<int> FilterSccByMetric(double[] metric, double threshold)
    {
        int n = _graph.NodeCount;
        int compCount = _scc.ComponentCount;

        var compSum = new double[compCount];
        var compSize = new int[compCount];

        for (int i = 0; i < n; i++)
        {
            int c = _scc.CompId[i];
            compSum[c] += metric[i];
            compSize[c]++;
        }

        var result = new List<int>();
        for (int c = 0; c < compCount; c++)
        {
            if (compSize[c] == 0) continue;
            double avg = compSum[c] / compSize[c];
            if (avg >= threshold)
                result.Add(c);
        }

        return result;
    }
}