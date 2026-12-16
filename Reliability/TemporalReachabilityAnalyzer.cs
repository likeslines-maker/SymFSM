namespace SymFSM.Reliability;

/// <summary>
/// Temporal reachability: достижимость с учётом времени на рёбрах.
///   - ReachWithinTime(a, b, maxTime)
///   - EarliestArrival(a, b)
/// </summary>
public sealed class TemporalReachabilityAnalyzer
{
    private readonly ReliabilityGraph _graph;

    public TemporalReachabilityAnalyzer(ReliabilityGraph graph)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
    }

    /// <summary>
    /// Достижимо ли b из a за время ≤ maxTime.
    /// Время ребра = e.Time.
    /// </summary>
    public bool ReachWithinTime(int a, int b, int maxTime)
    {
        var dist = EarliestArrivalDistances(a);

        return (uint)b < (uint)dist.Length && dist[b] >= 0 && dist[b] <= maxTime;
    }

    /// <summary>
    /// Кратчайшее время из a в b. -1 если недостижимо.
    /// </summary>
    public int EarliestArrival(int a, int b)
    {
        var dist = EarliestArrivalDistances(a);
        return (uint)b < (uint)dist.Length ? dist[b] : -1;
    }

    /// <summary>
    /// Времена прибытия из a во все узлы.
    /// Dijkstra по времени.
    /// </summary>
    public int[] EarliestArrivalDistances(int a)
    {
        int n = _graph.NodeCount;
        if ((uint)a >= (uint)n)
            throw new ArgumentOutOfRangeException(nameof(a));

        var dist = new int[n];
        Array.Fill(dist, -1);
        dist[a] = 0;

        var pq = new PriorityQueue<int, int>();
        pq.Enqueue(a, 0);

        var edgesByFrom = BuildEdgesByFrom();

        while (pq.Count > 0)
        {
            var u = pq.Dequeue();

            if (!edgesByFrom.TryGetValue(u, out var edges)) continue;

            foreach (var e in edges)
            {
                int nextTime = dist[u] + e.Time;
                if (dist[e.To] == -1 || nextTime < dist[e.To])
                {
                    dist[e.To] = nextTime;
                    pq.Enqueue(e.To, nextTime);
                }
            }
        }

        return dist;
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