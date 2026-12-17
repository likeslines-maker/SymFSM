namespace SymFSM.Reliability;

/// <summary>
/// Counterfactual-анализ графа:
///   - "что если убрать наблюдателя X?"
///   - "что если убрать ребро Y?"
///   - "что если убрать узел Z?"
///
/// Каждый counterfactual — это построение графа-без-чего-то + пересчёт.
/// Для эффективности результаты кешируются.
/// </summary>
public sealed class CounterfactualAnalyzer
{
    private readonly ReliabilityGraph _graph;
    private readonly Dictionary<string, bool[]> _cache = new();

    public CounterfactualAnalyzer(ReliabilityGraph graph)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
    }

    /// <summary>Достижимо ли b из a без рёбер наблюдателя observer.</summary>
    public bool ReachWithout(int a, int b, int observer)
    {
        var edgesWithout = _graph.Edges
            .Where(e => e.Observer != observer)
            .ToList();

        return ReachInReducedGraph(a, b, edgesWithout);
    }

    /// <summary>Достижимо ли b из a без указанных рёбер.</summary>
    public bool ReachWithoutEdges(int a, int b, IEnumerable<WeightedEdge> removed)
    {
        var removedSet = new HashSet<WeightedEdge>(removed);
        var edgesWithout = _graph.Edges.Where(e => !removedSet.Contains(e)).ToList();

        return ReachInReducedGraph(a, b, edgesWithout);
    }

    /// <summary>Достижимо ли b из a без указанных узлов.</summary>
    public bool ReachWithoutNodes(int a, int b, IEnumerable<int> removedNodes)
    {
        var removed = new HashSet<int>(removedNodes);
        var edgesWithout = _graph.Edges
            .Where(e => !removed.Contains(e.From) && !removed.Contains(e.To))
            .ToList();

        return ReachInReducedGraph(a, b, edgesWithout);
    }

    /// <summary>
    /// Какие наблюдатели критичны для достижимости b из a.
    /// Если убрать наблюдателя и b становится недостижимо — он критичен.
    /// </summary>
    public IEnumerable<int> CriticalObserversFor(int a, int b)
    {
        var observers = _graph.Edges
            .Where(e => e.Observer >= 0)
            .Select(e => e.Observer)
            .Distinct();

        foreach (var obs in observers)
        {
            if (!ReachWithout(a, b, obs))
                yield return obs;
        }
    }

    // --------------------------------------------------------

    private bool ReachInReducedGraph(int a, int b, List<WeightedEdge> edges)
    {
        var reduced = new ReliabilityGraph(_graph.NodeCount, edges);
        var analyzer = new ReachabilityAnalyzer(reduced.Succ);

        var target = new bool[_graph.NodeCount];
        if ((uint)b < (uint)target.Length)
            target[b] = true;

        var reach = analyzer.ReverseReachable(target);
        return (uint)a < (uint)reach.Length && reach[a];
    }
}