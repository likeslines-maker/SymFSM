namespace SymFSM.Reliability;

/// <summary>
/// Provenance-aware reachability:
/// не только "достижимо ли", но и "через какие наблюдатели".
/// </summary>
public sealed class ProvenanceReachabilityAnalyzer
{
    private readonly ReliabilityGraph _graph;

    public ProvenanceReachabilityAnalyzer(ReliabilityGraph graph)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
    }

    /// <summary>
    /// BFS-путь из a в b с информацией о рёбрах.
    /// Возвращает null, если пути нет.
    /// </summary>
    public IReadOnlyList<WeightedEdge>? GetPath(int a, int b)
    {
        int n = _graph.NodeCount;
        if ((uint)a >= (uint)n || (uint)b >= (uint)n)
            throw new ArgumentOutOfRangeException();

        var edgesByFrom = BuildEdgesByFrom();
        var visited = new bool[n];
        var parentEdge = new WeightedEdge?[n];

        var q = new Queue<int>();
        q.Enqueue(a);
        visited[a] = true;

        while (q.Count > 0)
        {
            var u = q.Dequeue();
            if (u == b) break;

            if (!edgesByFrom.TryGetValue(u, out var edges)) continue;

            foreach (var e in edges)
            {
                if (visited[e.To]) continue;
                visited[e.To] = true;
                parentEdge[e.To] = e;
                q.Enqueue(e.To);
            }
        }

        if (!visited[b]) return null;

        // Восстанавливаем путь
        var path = new List<WeightedEdge>();
        int cur = b;
        while (cur != a)
        {
            var e = parentEdge[cur];
            if (e == null) return null;
            path.Add(e);
            cur = e.From;
        }
        path.Reverse();
        return path;
    }

    /// <summary>
    /// Наблюдатели, через которых проходит путь из a в b.
    /// </summary>
    public IEnumerable<int> PathObservers(int a, int b)
    {
        var path = GetPath(a, b);
        if (path == null) yield break;

        var seen = new HashSet<int>();
        foreach (var e in path)
        {
            if (e.Observer >= 0 && seen.Add(e.Observer))
                yield return e.Observer;
        }
    }

    // --------------------------------------------------------

    private Dictionary<int, List<WeightedEdge>> BuildEdgesByFrom()
    {
        var result = new Dictionary<int, List<WeightedEdge>>();
        foreach (var e in _graph.Edges)
        {
            if (!result.ContainsKey(e.From))
                result[e.From] = new List<WeightedEdge>();
            result[e.From].Add(e);
        }
        return result;
    }
}