namespace SymFSM;

/// <summary>
/// Индекс достижимости для НАБОРА целевых состояний (недетерм. граф).
/// Для каждой цели b — битовый столбец «какие A достигают b».
/// Память = K * ceil(N/64) * 8 байт. Запрос Reach(A, targetIdx) = O(1).
/// </summary>
public sealed class MultiTargetIndex
{
    private readonly int _n;
    private readonly int _words;
    private readonly ulong[] _bits;         // [targetIdx * _words + word]
    public int[] Targets { get; }
    public long IndexBytes => (long)_bits.Length * 8;

    public MultiTargetIndex(int[][] succ, int[] targets)
    {
        _n = succ.Length;
        Targets = targets;
        _words = (_n + 63) >> 6;
        _bits = new ulong[(long)targets.Length * _words];

        // CSR обратных рёбер
        var off = new int[_n + 1];
        for (int u = 0; u < _n; u++) foreach (int v in succ[u]) off[v + 1]++;
        for (int i = 0; i < _n; i++) off[i + 1] += off[i];
        var pred = new int[off[_n]]; var cur = (int[])off.Clone();
        for (int u = 0; u < _n; u++) foreach (int v in succ[u]) pred[cur[v]++] = u;

        var q = new Queue<int>();
        var vis = new bool[_n];
        for (int t = 0; t < targets.Length; t++)
        {
            Array.Clear(vis, 0, _n);
            long b = (long)t * _words;
            q.Clear(); q.Enqueue(targets[t]); vis[targets[t]] = true;
            _bits[b + (targets[t] >> 6)] |= 1UL << (targets[t] & 63);
            while (q.Count > 0)
            {
                int v = q.Dequeue();
                for (int p = off[v]; p < off[v + 1]; p++)
                {
                    int u = pred[p];
                    if (!vis[u]) { vis[u] = true; _bits[b + (u >> 6)] |= 1UL << (u & 63); q.Enqueue(u); }
                }
            }
        }
    }

    /// <summary>Достигает ли A целевое состояние с индексом targetIdx. O(1).</summary>
    public bool Reach(int a, int targetIdx)
        => (_bits[(long)targetIdx * _words + (a >> 6)] & (1UL << (a & 63))) != 0;
}
