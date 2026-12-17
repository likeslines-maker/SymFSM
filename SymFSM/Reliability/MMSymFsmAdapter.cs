namespace SymFSM.Reliability;

/// <summary>
/// Единый адаптер: собирает все reliability-анализаторы в одном объекте.
/// Служит точкой входа для пользователей библиотеки.
///
/// Пример использования:
///
///   var graph = new ReliabilityGraph(n, edges);
///   var adapter = new MMSymFsmAdapter(graph);
///
///   bool r = adapter.Reachability.ReachWithReliability(0, 3, 0.8);
///   bool c = adapter.Reachability.ReachWithoutContradiction(0, 3);
///   var critics = adapter.Reachability.CriticalObservers(3);
///
///   bool[] safe = adapter.Ctl.AG(graph.NodeReliability, 0.9);
///
///   bool cf = adapter.Counterfactual.ReachWithout(0, 3, observer: 2);
///
///   bool within = adapter.Temporal.ReachWithinTime(0, 3, maxTime: 25);
///
///   var scc = adapter.Scc.FindConsistentScc(0.9);
///
///   var path = adapter.Provenance.GetPath(0, 3);
/// </summary>
public sealed class MMSymFsmAdapter
{
    public ReliabilityGraph Graph { get; }
    public WeightedReachabilityAnalyzer Reachability { get; }
    public ReliabilityCtlModelChecker Ctl { get; }
    public CounterfactualAnalyzer Counterfactual { get; }
    public TemporalReachabilityAnalyzer Temporal { get; }
    public ConsistencyAwareSccAnalyzer Scc { get; }
    public ProvenanceReachabilityAnalyzer Provenance { get; }

    public MMSymFsmAdapter(ReliabilityGraph graph)
    {
        Graph = graph ?? throw new ArgumentNullException(nameof(graph));

        Reachability = new WeightedReachabilityAnalyzer(graph);
        Ctl = new ReliabilityCtlModelChecker(graph);
        Counterfactual = new CounterfactualAnalyzer(graph);
        Temporal = new TemporalReachabilityAnalyzer(graph);
        Scc = new ConsistencyAwareSccAnalyzer(graph);
        Provenance = new ProvenanceReachabilityAnalyzer(graph);
    }

    /// <summary>
    /// Быстрый доступ к базовому SymFSM-анализатору.
    /// </summary>
    public ReachabilityAnalyzer Structural => Reachability.Base;

    /// <summary>
    /// Быстрый доступ к базовому CTL-чекеру.
    /// </summary>
    public CtlModelChecker StructuralCtl => Ctl.Base;

    /// <summary>
    /// Быстрый доступ к базовому SCC.
    /// </summary>
    public SccAnalyzer StructuralScc => Scc.Base;
}