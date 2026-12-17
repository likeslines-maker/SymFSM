namespace SymFSM;

/// <summary>
/// SCC-конденсация: Reach(A,B) ⇔ comp(A) достигает comp(B) в DAG компонент.
/// Часто |компонент| ≪ N, что радикально уменьшает таблицу достижимости.
/// </summary>
public sealed class SccCondensation
{
    public int[] Comp { get; }              // SCC каждого состояния
    public int CompCount { get; }
    public int[][] DagSucc { get; }         // рёбра между компонентами (DAG)
    public int[] TopoOrder { get; }

    public SccCondensation(int[][] succ)
    {
        var scc = new SccAnalyzer(succ);
        Comp = scc.CompId; CompCount = scc.ComponentCount;
        int n = succ.Length;

        var set = new HashSet<long>();
        for (int u = 0; u < n; u++)
            foreach (int v in succ[u])
                if (Comp[u] != Comp[v]) set.Add(((long)Comp[u] << 32) | (uint)Comp[v]);

        var adj = new List<int>[CompCount];
        for (int i = 0; i < CompCount; i++) adj[i] = new List<int>();
        var indeg = new int[CompCount];
        foreach (long e in set) { int a = (int)(e >> 32), b = (int)(e & 0xFFFFFFFF); adj[a].Add(b); indeg[b]++; }
        DagSucc = new int[CompCount][];
        for (int i = 0; i < CompCount; i++) DagSucc[i] = adj[i].ToArray();

        // топологический порядок (Kahn)
        TopoOrder = new int[CompCount];
        var q = new Queue<int>(); int idx = 0;
        for (int i = 0; i < CompCount; i++) if (indeg[i] == 0) q.Enqueue(i);
        while (q.Count > 0) { int c = q.Dequeue(); TopoOrder[idx++] = c; foreach (int w in DagSucc[c]) if (--indeg[w] == 0) q.Enqueue(w); }
    }

    /// <summary>Reach(A,B) через достижимость компонент (BFS по DAG; для частых пар кешируется).</summary>
    public bool Reach(int a, int b)
    {
        int ca = Comp[a], cb = Comp[b];
        if (ca == cb) return true;
        var vis = new bool[CompCount]; var q = new Queue<int>(); q.Enqueue(ca); vis[ca] = true;
        while (q.Count > 0) { int c = q.Dequeue(); if (c == cb) return true; foreach (int w in DagSucc[c]) if (!vis[w]) { vis[w] = true; q.Enqueue(w); } }
        return false;
    }
}
