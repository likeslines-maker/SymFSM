namespace SymFSM;

/// <summary>
/// Символьный model checking (CTL) для системы переходов succ[][].
/// Каждый оператор возвращает множество состояний (bool[]), где формула истинна.
///   EX p, EF p, EG p, AX p, AF p, AG p, E[p U q], A[p U q].
/// EF p = ReverseReachable(p). Всё считается за O(V+E) на оператор.
/// </summary>
public sealed class CtlModelChecker
{
    private readonly int _n;
    private readonly int[][] _succ;
    private readonly int[] _predFlat, _predOff;
    public int N => _n;

    public CtlModelChecker(int[][] succ)
    {
        _succ = succ; _n = succ.Length;
        var off = new int[_n + 1];
        for (int u = 0; u < _n; u++) foreach (int v in succ[u]) off[v + 1]++;
        for (int i = 0; i < _n; i++) off[i + 1] += off[i];
        _predOff = off;
        _predFlat = new int[off[_n]];
        var cur = (int[])off.Clone();
        for (int u = 0; u < _n; u++) foreach (int v in succ[u]) _predFlat[cur[v]++] = u;
    }

    public bool[] Not(bool[] p) { var r = new bool[_n]; for (int i = 0; i < _n; i++) r[i] = !p[i]; return r; }
    public bool[] And(bool[] a, bool[] b) { var r = new bool[_n]; for (int i = 0; i < _n; i++) r[i] = a[i] && b[i]; return r; }
    public bool[] Or(bool[] a, bool[] b) { var r = new bool[_n]; for (int i = 0; i < _n; i++) r[i] = a[i] || b[i]; return r; }

    /// <summary>EX p — существует переход в состояние из p.</summary>
    public bool[] EX(bool[] p)
    {
        var r = new bool[_n];
        for (int u = 0; u < _n; u++) foreach (int v in _succ[u]) if (p[v]) { r[u] = true; break; }
        return r;
    }

    /// <summary>AX p — все переходы ведут в p (и есть хотя бы один).</summary>
    public bool[] AX(bool[] p)
    {
        var r = new bool[_n];
        for (int u = 0; u < _n; u++)
        {
            if (_succ[u].Length == 0) { r[u] = false; continue; }
            bool all = true; foreach (int v in _succ[u]) if (!p[v]) { all = false; break; }
            r[u] = all;
        }
        return r;
    }

    /// <summary>EF p — существует путь, ведущий в p (обратная достижимость).</summary>
    public bool[] EF(bool[] p)
    {
        var r = (bool[])p.Clone();
        var q = new Queue<int>();
        for (int i = 0; i < _n; i++) if (r[i]) q.Enqueue(i);
        while (q.Count > 0)
        {
            int v = q.Dequeue();
            for (int pp = _predOff[v]; pp < _predOff[v + 1]; pp++)
            { int u = _predFlat[pp]; if (!r[u]) { r[u] = true; q.Enqueue(u); } }
        }
        return r;
    }

    /// <summary>AG p — на всех путях p всегда выполнено = ¬EF(¬p).</summary>
    public bool[] AG(bool[] p) => Not(EF(Not(p)));

    /// <summary>
    /// EG p — существует бесконечный путь, целиком лежащий в p.
    /// Наибольшее Z⊆p, где у каждого состояния есть преемник в Z (greatest fixpoint).
    /// Реализация: итеративное удаление тупиков (в индуцированном подграфе) за O(V+E).
    /// </summary>
    public bool[] EG(bool[] p)
    {
        var inSet = (bool[])p.Clone();
        var outdeg = new int[_n];
        var q = new Queue<int>();
        for (int u = 0; u < _n; u++)
        {
            if (!p[u]) continue;
            int d = 0; foreach (int v in _succ[u]) if (p[v]) d++;
            outdeg[u] = d;
            if (d == 0) q.Enqueue(u);
        }
        while (q.Count > 0)
        {
            int u = q.Dequeue();
            if (!inSet[u]) continue;
            inSet[u] = false;
            for (int pp = _predOff[u]; pp < _predOff[u + 1]; pp++)
            { int w = _predFlat[pp]; if (inSet[w] && p[w] && --outdeg[w] == 0) q.Enqueue(w); }
        }
        return inSet;
    }

    /// <summary>AF p — на всех путях рано или поздно p = ¬EG(¬p).</summary>
    public bool[] AF(bool[] p) => Not(EG(Not(p)));

    /// <summary>E[p U q] — существует путь, где p держится до достижения q.</summary>
    public bool[] EU(bool[] p, bool[] q)
    {
        var r = (bool[])q.Clone();
        var queue = new Queue<int>();
        for (int i = 0; i < _n; i++) if (r[i]) queue.Enqueue(i);
        while (queue.Count > 0)
        {
            int v = queue.Dequeue();
            for (int pp = _predOff[v]; pp < _predOff[v + 1]; pp++)
            { int u = _predFlat[pp]; if (!r[u] && p[u]) { r[u] = true; queue.Enqueue(u); } }
        }
        return r;
    }

    /// <summary>A[p U q] = ¬( E[¬q U (¬p ∧ ¬q)] ∨ EG ¬q ).</summary>
    public bool[] AU(bool[] p, bool[] q)
    {
        var nq = Not(q); var np = Not(p);
        return Not(Or(EU(nq, And(np, nq)), EG(nq)));
    }

    public static int Count(bool[] s) { int c = 0; foreach (var b in s) if (b) c++; return c; }
}
