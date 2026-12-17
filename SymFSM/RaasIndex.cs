using SymFSM;

namespace SymFSM.Raas;

/// <summary>
/// СЕРВИСНЫЙ слой Reachability-as-a-Service поверх SymFsmEngine.
/// Семантика запросов для ФУНКЦИОНАЛЬНОГО графа (один преемник):
///   B достижимо из A  <=>  B лежит на rho-траектории A.
///   Используем attractor-метаданные движка + разметку позиций в циклах.
///   Reach/Distance отвечают за O(log N) через jump-таблицы.
/// </summary>
public sealed class RaasIndex
{
    private readonly SymFsmEngine _e;
    private readonly int _n;
    private readonly int[] _cyclePos;     // позиция узла в его цикле (или -1)
    public double BuildMs { get; }
    public long IndexBytes { get; }

    public RaasIndex(SymFsmEngine engine)
    {
        _e = engine; _n = engine.StateCount;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        _cyclePos = new int[_n];
        Array.Fill(_cyclePos, -1);
        // разметка позиций внутри каждого цикла (по одному обходу на цикл)
        for (int s = 0; s < _n; s++)
        {
            var info = _e.GetAttractor(s, 0);
            if (info.StepsToCycle != 0 || _cyclePos[s] != -1) continue;
            int cur = s, pos = 0;
            do { _cyclePos[cur] = pos++; cur = _e.Step(cur, 0); }
            while (cur != s);
        }
        sw.Stop();
        BuildMs = sw.Elapsed.TotalMilliseconds;
        // индекс = attractor-мета движка (8 байт/сост.) + cyclePos (4 байта/сост.)
        IndexBytes = (long)_n * (8 + 4);
    }

    /// <summary>Reach(A,B): O(log N).</summary>
    public bool Reach(int a, int b)
    {
        if (a == b) return true;
        var ia = _e.GetAttractor(a, 0);
        var ib = _e.GetAttractor(b, 0);
        if (ia.Representative != ib.Representative) return false;   // разные аттракторы
        if (ib.StepsToCycle == 0) return true;                      // B на общем цикле
        int d = ia.StepsToCycle - ib.StepsToCycle;                  // B на хвосте — должен быть выше A
        if (d < 0) return false;
        return _e.Jump(a, d, 0) == b;
    }

    /// <summary>Distance(A,B): число шагов или -1. O(log N).</summary>
    public long Distance(int a, int b)
    {
        if (a == b) return 0;
        var ia = _e.GetAttractor(a, 0);
        var ib = _e.GetAttractor(b, 0);
        if (ia.Representative != ib.Representative) return -1;
        if (ib.StepsToCycle == 0)
        {
            int entry = _e.Jump(a, ia.StepsToCycle, 0);             // точка входа A в цикл
            int len = ia.CycleLength;
            int off = (_cyclePos[b] - _cyclePos[entry] + len) % len;
            return (long)ia.StepsToCycle + off;
        }
        long d = (long)ia.StepsToCycle - ib.StepsToCycle;
        if (d < 0) return -1;
        return _e.Jump(a, d, 0) == b ? d : -1;
    }

    /// <summary>Future(A,N) — делегируется движку (jump O(log N)).</summary>
    public int Future(int a, long n) => _e.Jump(a, n, 0);

    /// <summary>Attractor(A) — делегируется движку (O(1)).</summary>
    public AttractorInfo Attractor(int a) => _e.GetAttractor(a, 0);

    // ---- baseline-аналоги для честного сравнения ----
    public bool ReachNaive(int a, int b)
    {
        var ia = _e.GetAttractor(a, 0);
        long bound = (long)ia.StepsToCycle + ia.CycleLength;
        int cur = a;
        for (long i = 0; i <= bound; i++) { if (cur == b) return true; cur = _e.Step(cur, 0); }
        return false;
    }
    public long DistanceNaive(int a, int b)
    {
        var ia = _e.GetAttractor(a, 0);
        long bound = (long)ia.StepsToCycle + ia.CycleLength;
        int cur = a;
        for (long i = 0; i <= bound; i++) { if (cur == b) return i; cur = _e.Step(cur, 0); }
        return -1;
    }
}
