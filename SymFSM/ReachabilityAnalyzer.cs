namespace SymFSM;

/// <summary>
/// Анализ достижимости для НЕдетерминированных графов переходов
/// (у состояния несколько преемников). Дополняет SymFsmEngine.
/// </summary>
public sealed class ReachabilityAnalyzer
{
    private readonly int[][] _succ;
    private readonly int[] _predFlat;   // CSR-представление обратных рёбер
    private readonly int[] _predOff;
    public int StateCount => _succ.Length;

    public ReachabilityAnalyzer(int[][] successors)
    {
        _succ = successors ?? throw new ArgumentNullException(nameof(successors));
        int n = successors.Length;

        var deg = new int[n + 1];
        for (int u = 0; u < n; u++)
            foreach (int v in successors[u]) deg[v + 1]++;
        for (int i = 0; i < n; i++) deg[i + 1] += deg[i];

        _predOff = deg;
        _predFlat = new int[deg[n]];
        var cur = (int[])deg.Clone();
        for (int u = 0; u < n; u++)
            foreach (int v in successors[u]) _predFlat[cur[v]++] = u;
    }

    /// <summary>
    /// Множество состояний, из которых ДОСТИЖИМ хотя бы один target.
    /// Один обратный BFS — O(V+E). Затем любой запрос — O(1).
    /// </summary>
    public bool[] ReverseReachable(ReadOnlySpan<bool> target)
    {
        int n = StateCount;
        var r = new bool[n];
        var q = new Queue<int>();
        for (int i = 0; i < n; i++) if (target[i]) { r[i] = true; q.Enqueue(i); }
        while (q.Count > 0)
        {
            int v = q.Dequeue();
            for (int p = _predOff[v]; p < _predOff[v + 1]; p++)
            {
                int u = _predFlat[p];
                if (!r[u]) { r[u] = true; q.Enqueue(u); }
            }
        }
        return r;
    }

    /// <summary>Прямой BFS из start до первого target. O(V+E) на запрос (baseline).</summary>
    public bool ForwardReaches(int start, ReadOnlySpan<bool> target, int[] visited, int stamp)
    {
        var q = new Queue<int>();
        q.Enqueue(start); visited[start] = stamp;
        while (q.Count > 0)
        {
            int u = q.Dequeue();
            if (target[u]) return true;
            foreach (int v in _succ[u])
                if (visited[v] != stamp) { visited[v] = stamp; q.Enqueue(v); }
        }
        return false;
    }


    

    /// <summary>
    /// Кратчайшее расстояние ОТ каждого состояния ДО ближайшего target (BFS, рёбра=1).
    /// Один проход O(V+E). dist[u] = -1 если target недостижим из u.
    /// </summary>
    public int[] ReverseDistance(ReadOnlySpan<bool> target)
    {
        int n = StateCount;
        var dist = new int[n];
        Array.Fill(dist, -1);
        var q = new Queue<int>();
        for (int i = 0; i < n; i++) if (target[i]) { dist[i] = 0; q.Enqueue(i); }
        while (q.Count > 0)
        {
            int v = q.Dequeue();
            for (int p = _predOff[v]; p < _predOff[v + 1]; p++)
            {
                int u = _predFlat[p];
                if (dist[u] == -1) { dist[u] = dist[v] + 1; q.Enqueue(u); }
            }
        }
        return dist;
    }
}
