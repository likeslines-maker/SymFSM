namespace SymFSM;

/// <summary>
/// Недетерминированный аналог attractor-режима: SCC-разложение.
/// Рекуррентные классы (циклы поведения) = нетривиальные SCC или self-loop.
/// Итеративный Тарьян, O(V+E), без рекурсии (для больших графов).
/// </summary>
public sealed class SccAnalyzer
{
    public int[] CompId { get; }       // номер SCC для каждого состояния
    public int[] CompSize { get; }     // размер каждой SCC
    public bool[] Cyclic { get; }      // состояние в рекуррентном классе (цикл/self-loop)
    public int ComponentCount { get; }
    public int CyclicComponents { get; }

    public SccAnalyzer(int[][] succ)
    {
        int n = succ.Length;
        CompId = new int[n];
        var index = new int[n];
        var low = new int[n];
        var onStack = new bool[n];
        var stack = new int[n]; int sp = 0;
        var callNode = new int[n];
        var callIt = new int[n];
        for (int i = 0; i < n; i++) { index[i] = -1; CompId[i] = -1; }

        int idx = 0, comp = 0;
        for (int s0 = 0; s0 < n; s0++)
        {
            if (index[s0] != -1) continue;
            int top = 0;
            callNode[0] = s0; callIt[0] = 0;
            index[s0] = low[s0] = idx++;
            stack[sp++] = s0; onStack[s0] = true;

            while (top >= 0)
            {
                int v = callNode[top];
                if (callIt[top] < succ[v].Length)
                {
                    int w = succ[v][callIt[top]++];
                    if (index[w] == -1)
                    {
                        index[w] = low[w] = idx++;
                        stack[sp++] = w; onStack[w] = true;
                        callNode[++top] = w; callIt[top] = 0;
                    }
                    else if (onStack[w] && index[w] < low[v]) low[v] = index[w];
                }
                else
                {
                    if (low[v] == index[v])
                    {
                        int w;
                        do { w = stack[--sp]; onStack[w] = false; CompId[w] = comp; } while (w != v);
                        comp++;
                    }
                    int child = v; top--;
                    if (top >= 0) { int p = callNode[top]; if (low[child] < low[p]) low[p] = low[child]; }
                }
            }
        }

        ComponentCount = comp;
        CompSize = new int[comp];
        for (int i = 0; i < n; i++) CompSize[CompId[i]]++;

        Cyclic = new bool[n];
        var cyc = new bool[comp];
        for (int i = 0; i < n; i++)
        {
            if (CompSize[CompId[i]] > 1) { Cyclic[i] = true; cyc[CompId[i]] = true; }
            else foreach (int w in succ[i]) if (w == i) { Cyclic[i] = true; cyc[CompId[i]] = true; break; }
        }
        int cc = 0; for (int c = 0; c < comp; c++) if (cyc[c]) cc++;
        CyclicComponents = cc;
    }

    /// <summary>Состояния без преемников и не в цикле = deadlock (тупик).</summary>
    public static bool[] FindDeadlocks(int[][] succ)
    {
        var dead = new bool[succ.Length];
        for (int i = 0; i < succ.Length; i++) if (succ[i].Length == 0) dead[i] = true;
        return dead;
    }
}
