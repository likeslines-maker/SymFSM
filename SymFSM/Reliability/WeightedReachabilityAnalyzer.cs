namespace SymFSM.Reliability;

/// <summary>
/// Reachability-анализатор с надёжностью.
/// Расширяет SymFSM.ReachabilityAnalyzer семантикой R(edge) и consistency.
///
/// Базовые запросы делегируются .Base (ReachabilityAnalyzer),
/// чтобы не ломать существующий код.
/// </summary>
public sealed class WeightedReachabilityAnalyzer
{
    private readonly ReliabilityGraph _graph;

    /// <summary>Базовый SymFSM-анализатор (структурная достижимость).</summary>
    public ReachabilityAnalyzer Base { get; }

    public WeightedReachabilityAnalyzer(ReliabilityGraph graph)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        Base = new ReachabilityAnalyzer(graph.Succ);
    }

    // --------------------------------------------------------
    // Структурные запросы (делегируются Base)
    // --------------------------------------------------------

    public bool[] ReverseReachable(ReadOnlySpan<bool> target)
        => Base.ReverseReachable(target);

    public int[] ReverseDistance(ReadOnlySpan<bool> target)
        => Base.ReverseDistance(target);

    // --------------------------------------------------------
    // Weighted reachability
    // --------------------------------------------------------

    /// <summary>
    /// Достижимо ли b из a с надёжностью пути ≥ minReliability.
    ///
    /// Надёжность пути = min(R(edge)) по всем рёбрам пути.
    /// Использует модифицированный Dijkstra (max-min вместо min-sum).
    /// </summary>
    public bool ReachWithReliability(int a, int b, double minReliability)
        => BestPathReliability(a, b) >= minReliability;

    /// <summary>
    /// Максимальная надёжность пути из a в b.
    /// R(path) = min(R(e_i)) по всем рёбрам.
    /// Возвращает 0, если пути нет.
    /// </summary>
    public double BestPathReliability(int a, int b)
    {
        int n = _graph.NodeCount;
        if ((uint)a >= (uint)n || (uint)b >= (uint)n)
            throw new ArgumentOutOfRangeException();

        // Max-min Dijkstra
        var best = new double[n];
        Array.Fill(best, 0.0);
        best[a] = 1.0;

        var pq = new PriorityQueue<int, double>();
        pq.Enqueue(a, -1.0);  // max-heap через отрицание

        // Для эффективности: релаксация по рёбрам
        var edgesByFrom = BuildEdgesByFrom();

        while (pq.Count > 0)
        {
            var u = pq.Dequeue();
            if (u == b) return best[b];

            if (!edgesByFrom.TryGetValue(u, out var edges)) continue;

            foreach (var e in edges)
            {
                double candidate = Math.Min(best[u], e.Reliability);
                if (candidate > best[e.To])
                {
                    best[e.To] = candidate;
                    pq.Enqueue(e.To, -candidate);
                }
            }
        }

        return best[b];
    }

    /// <summary>
    /// Средняя надёжность пути (по всем рёбрам).
    /// Использует произведение R(e_i) как вероятность независимых событий.
    /// </summary>
    public double AveragePathReliability(int a, int b)
    {
        int n = _graph.NodeCount;
        if ((uint)a >= (uint)n || (uint)b >= (uint)n)
            throw new ArgumentOutOfRangeException();

        // Max-product Dijkstra
        var best = new double[n];
        Array.Fill(best, 0.0);
        best[a] = 1.0;

        var pq = new PriorityQueue<int, double>();
        pq.Enqueue(a, -1.0);

        var edgesByFrom = BuildEdgesByFrom();

        while (pq.Count > 0)
        {
            var u = pq.Dequeue();
            if (u == b) return best[b];

            if (!edgesByFrom.TryGetValue(u, out var edges)) continue;

            foreach (var e in edges)
            {
                double candidate = best[u] * e.Reliability;
                if (candidate > best[e.To])
                {
                    best[e.To] = candidate;
                    pq.Enqueue(e.To, -candidate);
                }
            }
        }

        return best[b];
    }

    /// <summary>
    /// Достижимо ли b из a без противоречий.
    /// Путь не должен содержать Contradict-рёбер.
    /// </summary>
    public bool ReachWithoutContradiction(int a, int b)
    {
        int n = _graph.NodeCount;
        if ((uint)a >= (uint)n || (uint)b >= (uint)n)
            throw new ArgumentOutOfRangeException();

        var visited = new bool[n];
        var q = new Queue<int>();
        q.Enqueue(a);
        visited[a] = true;

        var edgesByFrom = BuildEdgesByFrom();

        while (q.Count > 0)
        {
            var u = q.Dequeue();
            if (u == b) return true;

            if (!edgesByFrom.TryGetValue(u, out var edges)) continue;

            foreach (var e in edges)
            {
                if (e.IsContradiction || e.Type == RelationType.Contradict)
                    continue;

                if (!visited[e.To])
                {
                    visited[e.To] = true;
                    q.Enqueue(e.To);
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Наблюдатели, критические для достижимости b.
    /// Если убрать все рёбра наблюдателя — b станет недостижимо.
    /// </summary>
    public IEnumerable<int> CriticalObservers(int target)
    {
        // Собираем всех наблюдателей, у которых есть хотя бы одно ребро
        var observers = _graph.Edges
            .Where(e => e.Observer >= 0)
            .Select(e => e.Observer)
            .Distinct()
            .ToList();

        var reachWithTarget = Base.ReverseReachable(BuildTargetMask(target));

        foreach (var obs in observers)
        {
            // Строим граф без рёбер этого наблюдателя
            var edgesWithout = _graph.Edges
                .Where(e => e.Observer != obs)
                .ToList();

            var graphWithout = new ReliabilityGraph(_graph.NodeCount, edgesWithout);
            var analyzer = new ReachabilityAnalyzer(graphWithout.Succ);
            var reach = analyzer.ReverseReachable(BuildTargetMask(target));

            // Если target стал недостижим из хотя бы одного узла, который раньше мог
            for (int i = 0; i < reachWithTarget.Length; i++)
            {
                if (reachWithTarget[i] && !reach[i])
                {
                    yield return obs;
                    break;
                }
            }
        }
    }

    // --------------------------------------------------------
    // Helpers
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

    private bool[] BuildTargetMask(int target)
    {
        var mask = new bool[_graph.NodeCount];
        if ((uint)target < (uint)mask.Length)
            mask[target] = true;
        return mask;
    }
}