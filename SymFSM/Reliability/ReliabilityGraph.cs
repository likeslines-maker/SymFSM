namespace SymFSM.Reliability;

/// <summary>
/// Граф с семантикой надёжности.
///
/// Хранит:
///   - рёбра с атрибутами (WeightedEdge)
///   - структуру для SymFSM (int[][] Succ)
///   - надёжность узлов (NodeReliability)
///   - согласованность узлов (NodeConsistency)
///
/// Совместим с существующими анализаторами SymFSM:
///   - ReachabilityAnalyzer(graph.Succ)
///   - SccAnalyzer(graph.Succ)
///   - CtlModelChecker(graph.Succ)
///   - MultiTargetIndex(graph.Succ, targets)
///   - SccCondensation(graph.Succ)
/// </summary>
public sealed class ReliabilityGraph
{
    public int NodeCount { get; }
    public IReadOnlyList<WeightedEdge> Edges { get; }
    public int[][] Succ { get; }
    public double[] NodeReliability { get; }
    public double[] NodeConsistency { get; }

    private readonly Dictionary<int, List<int>> _supportNeighbors = new();
    private readonly Dictionary<int, List<int>> _contradictNeighbors = new();
    private readonly Dictionary<int, List<int>> _outgoingByObserver = new();

    public ReliabilityGraph(int n, IEnumerable<WeightedEdge> edges)
    {
        if (n <= 0) throw new ArgumentOutOfRangeException(nameof(n));
        if (edges == null) throw new ArgumentNullException(nameof(edges));

        NodeCount = n;
        Edges = edges.ToList();

        var succLists = new List<int>[n];
        for (int i = 0; i < n; i++) succLists[i] = new List<int>();

        NodeReliability = new double[n];
        NodeConsistency = new double[n];
        Array.Fill(NodeReliability, 1.0);
        Array.Fill(NodeConsistency, 1.0);

        foreach (var e in Edges)
        {
            if ((uint)e.From >= (uint)n)
                throw new ArgumentException($"Edge.From={e.From} out of range [0,{n})");
            if ((uint)e.To >= (uint)n)
                throw new ArgumentException($"Edge.To={e.To} out of range [0,{n})");

            succLists[e.From].Add(e.To);

            // Support-соседи (неориентированные)
            if (e.Type == RelationType.Support)
            {
                if (!_supportNeighbors.ContainsKey(e.From))
                    _supportNeighbors[e.From] = new List<int>();
                if (!_supportNeighbors.ContainsKey(e.To))
                    _supportNeighbors[e.To] = new List<int>();

                _supportNeighbors[e.From].Add(e.To);
                _supportNeighbors[e.To].Add(e.From);
            }

            // Contradict-соседи (неориентированные)
            if (e.Type == RelationType.Contradict || e.IsContradiction)
            {
                if (!_contradictNeighbors.ContainsKey(e.From))
                    _contradictNeighbors[e.From] = new List<int>();
                if (!_contradictNeighbors.ContainsKey(e.To))
                    _contradictNeighbors[e.To] = new List<int>();

                _contradictNeighbors[e.From].Add(e.To);
                _contradictNeighbors[e.To].Add(e.From);
            }

            // Исходящие по наблюдателю
            if (e.Observer >= 0)
            {
                if (!_outgoingByObserver.ContainsKey(e.Observer))
                    _outgoingByObserver[e.Observer] = new List<int>();
                _outgoingByObserver[e.Observer].Add(e.To);
            }
        }

        Succ = new int[n][];
        for (int i = 0; i < n; i++)
            Succ[i] = succLists[i].Distinct().ToArray();
    }

    public IReadOnlyList<int> SupportNeighbors(int u)
        => _supportNeighbors.TryGetValue(u, out var list) ? list : Array.Empty<int>();

    public IReadOnlyList<int> ContradictNeighbors(int u)
        => _contradictNeighbors.TryGetValue(u, out var list) ? list : Array.Empty<int>();

    public IReadOnlyList<int> OutgoingByObserver(int observer)
        => _outgoingByObserver.TryGetValue(observer, out var list) ? list : Array.Empty<int>();
}