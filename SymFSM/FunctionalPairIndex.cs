namespace SymFSM;

/// <summary>
/// Точный Reach(A,B)/Distance(A,B) для ФУНКЦИОНАЛЬНОГО графа (один преемник).
/// Матрица N×N НЕ нужна: rho-структура (хвост→цикл) полностью определяет
/// достижимость. Память O(N), запрос O(log N).
/// </summary>
public sealed class FunctionalPairIndex
{
    private readonly SymFsmEngine _e;
    private readonly int _n;
    private readonly int[] _cyclePos;       // позиция узла в его цикле (или -1)
    public long IndexBytes { get; }

    public FunctionalPairIndex(SymFsmEngine engine)
    {
        _e = engine; _n = engine.StateCount;
        _cyclePos = new int[_n];
        Array.Fill(_cyclePos, -1);
        for (int s = 0; s < _n; s++)
        {
            var info = _e.GetAttractor(s, 0);
            if (info.StepsToCycle != 0 || _cyclePos[s] != -1) continue;
            int cur = s, pos = 0;
            do { _cyclePos[cur] = pos++; cur = _e.Step(cur, 0); } while (cur != s);
        }
        IndexBytes = (long)_n * (8 + 4);    // attractor-мета движка + cyclePos
    }

    /// <summary>Достижимо ли B из A. O(log N).</summary>
    public bool Reach(int a, int b)
    {
        if (a == b) return true;
        var ia = _e.GetAttractor(a, 0);
        var ib = _e.GetAttractor(b, 0);
        if (ia.Representative != ib.Representative) return false;
        if (ib.StepsToCycle == 0) return true;             // B на общем цикле — войдём и обойдём
        int d = ia.StepsToCycle - ib.StepsToCycle;         // B на хвосте — должен быть «впереди»
        return d >= 0 && _e.Jump(a, d, 0) == b;
    }

    /// <summary>Distance(A,B) или -1. O(log N).</summary>
    public long Distance(int a, int b)
    {
        if (a == b) return 0;
        var ia = _e.GetAttractor(a, 0);
        var ib = _e.GetAttractor(b, 0);
        if (ia.Representative != ib.Representative) return -1;
        if (ib.StepsToCycle == 0)
        {
            int entry = _e.Jump(a, ia.StepsToCycle, 0);
            int len = ia.CycleLength;
            int off = (_cyclePos[b] - _cyclePos[entry] + len) % len;
            return (long)ia.StepsToCycle + off;
        }
        long d = (long)ia.StepsToCycle - ib.StepsToCycle;
        return d >= 0 && _e.Jump(a, d, 0) == b ? d : -1;
    }
}
