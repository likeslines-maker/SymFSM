namespace SymFSM;

/// <summary>
/// Генераторы дискретных моделей для верификации:
/// kill-chain, инфраструктура отказов, attack-graph, mission product-space.
/// Все методы безопасны (без stackalloc в циклах) и пригодны для больших N.
/// </summary>
public static class DefenseModels
{
    // ---------------------------------------------------------------
    //  Случайный многозначный граф (succ[][]).
    // ---------------------------------------------------------------
    public static int[][] RandDigraph(int n, int outDeg, int seed)
    {
        var r = new Random(seed);
        var s = new int[n][];
        for (int i = 0; i < n; i++)
        {
            int k = 1 + r.Next(outDeg);
            var arr = new int[k];
            for (int j = 0; j < k; j++) arr[j] = r.Next(n);
            s[i] = arr;
        }
        return s;
    }

    // ---------------------------------------------------------------
    //  Kill chain: слои РЛС→КП→ПУ→Ракета→Цель с резервированием.
    //  Возвращает граф, множество "поражение цели" и границы слоёв.
    // ---------------------------------------------------------------
    public static (int[][] succ, bool[] kill, int[] layerStart)
        KillChain(int radars, int kp, int launchers, int missiles, int targets, int seed)
    {
        var r = new Random(seed);
        int[] sizes = { radars, kp, launchers, missiles, targets };
        int n = 0; foreach (var s in sizes) n += s;
        var start = new int[6];
        for (int i = 0; i < 5; i++) start[i + 1] = start[i] + sizes[i];

        var lists = new List<int>[n];
        for (int i = 0; i < n; i++) lists[i] = new List<int>();
        for (int L = 0; L < 4; L++)
            for (int u = start[L]; u < start[L + 1]; u++)
            {
                int links = 1 + r.Next(3);
                for (int k = 0; k < links; k++)
                    lists[u].Add(start[L + 1] + r.Next(sizes[L + 1]));
            }

        var succ = new int[n][];
        for (int i = 0; i < n; i++) succ[i] = Dedup(lists[i]);
        var kill = new bool[n];
        for (int t = start[4]; t < start[5]; t++) kill[t] = true;
        return (succ, kill, start);
    }

    // ---------------------------------------------------------------
    //  Инфраструктура: подстанция→связь→РЛС→наведение→критич.актив.
    // ---------------------------------------------------------------
    public static (int[][] succ, int critical, int[] layerStart, string[] names)
        Infrastructure(int seed)
    {
        var r = new Random(seed);
        int[] sizes = { 2000, 1500, 1000, 500, 1 };
        string[] names = { "подстанция", "центр связи", "РЛС", "система наведения", "критический актив" };
        int n = 0; foreach (var s in sizes) n += s;
        var start = new int[6];
        for (int i = 0; i < 5; i++) start[i + 1] = start[i] + sizes[i];

        var lists = new List<int>[n];
        for (int i = 0; i < n; i++) lists[i] = new List<int>();
        for (int L = 0; L < 4; L++)
            for (int u = start[L]; u < start[L + 1]; u++)
                for (int k = 0, links = 1 + r.Next(3); k < links; k++)
                    lists[u].Add(start[L + 1] + r.Next(sizes[L + 1]));

        var succ = new int[n][];
        for (int i = 0; i < n; i++) succ[i] = Dedup(lists[i]);
        return (succ, start[4], start, names);
    }

    // ---------------------------------------------------------------
    //  BloodHound-подобный граф привилегий:
    //  User→Workstation→Server→High-Value→Domain Admin + латераль.
    // ---------------------------------------------------------------
    public static (int[][] succ, bool[] domainAdmin, int[] layerStart, string[] names)
        AttackGraph(int users, int ws, int servers, int seed)
    {
        var r = new Random(seed);
        int[] sizes = { users, ws, servers, 50, 1 };
        string[] names = { "User", "Workstation", "Server", "High-Value", "DomainAdmin" };
        int n = 0; foreach (var s in sizes) n += s;
        var start = new int[6];
        for (int i = 0; i < 5; i++) start[i + 1] = start[i] + sizes[i];

        var lists = new List<int>[n];
        for (int i = 0; i < n; i++) lists[i] = new List<int>();
        for (int L = 0; L < 4; L++)
            for (int u = start[L]; u < start[L + 1]; u++)
            {
                int links = 1 + r.Next(3);
                for (int k = 0; k < links; k++)
                {
                    if (r.Next(100) < 85) lists[u].Add(start[L + 1] + r.Next(sizes[L + 1]));
                    else lists[u].Add(start[L] + r.Next(sizes[L]));
                }
            }

        var succ = new int[n][];
        for (int i = 0; i < n; i++) succ[i] = Dedup(lists[i]);
        var da = new bool[n]; da[start[4]] = true;
        return (succ, da, start, names);
    }

    // ---------------------------------------------------------------
    //  Mission product-space: позиция(W×H) × топливо(0..F) × боекомплект(0..K).
    //  Reach(A,B,K): дойти до цели, тратя топливо на шаг и боекомплект на
    //  прорыв охраняемых клеток. БЕЗ stackalloc в цикле — фикс переполнения.
    // ---------------------------------------------------------------
    public sealed class MissionSpace
    {
        public int[][] Succ { get; }
        public bool[] MissionDone { get; }
        public int W { get; }
        public int H { get; }
        public int F { get; }
        public int K { get; }
        private readonly int _fk1;       // (F+1)*(K+1)
        private readonly int _k1;        // (K+1)

        public MissionSpace(int[][] succ, bool[] done, int w, int h, int f, int k)
        { Succ = succ; MissionDone = done; W = w; H = h; F = f; K = k; _k1 = k + 1; _fk1 = (f + 1) * (k + 1); }

        public int Encode(int loc, int fuel, int ammo) => loc * _fk1 + fuel * _k1 + ammo;
        public int EncodeXY(int x, int y, int fuel, int ammo) => Encode(y * W + x, fuel, ammo);
    }

    public static MissionSpace MissionProduct(int W, int H, int F, int K, int seed)
    {
        var r = new Random(seed);
        int cells = W * H;
        var guarded = new bool[cells];
        var goal = new bool[cells];
        int gx = W - 1, gy = H - 1;
        goal[gy * W + gx] = true;
        for (int i = 0; i < cells / 6; i++) guarded[r.Next(cells)] = true;
        guarded[gy * W + gx] = false;

        int k1 = K + 1, fk1 = (F + 1) * (K + 1);
        int N = cells * fk1;
        int Enc(int loc, int fuel, int ammo) => loc * fk1 + fuel * k1 + ammo;

        var succ = new int[N][];
        var done = new bool[N];

        // буфер соседей — ВНЕ цикла (фикс StackOverflow)
        var nb = new int[4];

        for (int loc = 0; loc < cells; loc++)
        {
            int x = loc % W, y = loc / W;
            int m = 0;
            if (x > 0) nb[m++] = loc - 1;
            if (x < W - 1) nb[m++] = loc + 1;
            if (y > 0) nb[m++] = loc - W;
            if (y < H - 1) nb[m++] = loc + W;

            for (int fuel = 0; fuel <= F; fuel++)
                for (int ammo = 0; ammo <= K; ammo++)
                {
                    int cur = Enc(loc, fuel, ammo);
                    if (goal[loc]) { done[cur] = true; succ[cur] = new[] { cur }; continue; }

                    if (fuel == 0) { succ[cur] = new[] { cur }; continue; }

                    var outs = new List<int>(4);
                    for (int i = 0; i < m; i++)
                    {
                        int nl = nb[i];
                        if (guarded[nl]) { if (ammo > 0) outs.Add(Enc(nl, fuel - 1, ammo - 1)); }
                        else outs.Add(Enc(nl, fuel - 1, ammo));
                    }
                    succ[cur] = outs.Count == 0 ? new[] { cur } : outs.ToArray();
                }
        }
        return new MissionSpace(succ, done, W, H, F, K);
    }

    // ---------------------------------------------------------------
    private static int[] Dedup(List<int> list)
    {
        if (list.Count <= 1) return list.ToArray();
        var seen = new HashSet<int>(list.Count);
        var res = new List<int>(list.Count);
        foreach (int v in list) if (seen.Add(v)) res.Add(v);
        return res.ToArray();
    }
}
