namespace SymFSM;

/// <summary>
/// Построение DFA Aho-Corasick (multi-pattern) как SymFsmEngine.
/// Каждый символ алфавита = отдельная таблица переходов goto().
/// </summary>
public static class AhoCorasickBuilder
{
    public static AhoCorasickAutomaton Build(
        IEnumerable<int[]> patterns,
        int alphabet,
        int maxDepth = 16)
    {
        var patternList = patterns.ToList();

        var next = new List<int[]>();
        var fail = new List<int>();
        var outputs = new List<List<int>>();

        int NewNode()
        {
            var a = new int[alphabet];
            Array.Fill(a, -1);

            next.Add(a);
            fail.Add(0);
            outputs.Add(new List<int>());

            return next.Count - 1;
        }

        NewNode();

        for (int patternId = 0; patternId < patternList.Count; patternId++)
        {
            var p = patternList[patternId];

            int u = 0;

            foreach (int c in p)
            {
                if (next[u][c] == -1)
                    next[u][c] = NewNode();

                u = next[u][c];
            }

            outputs[u].Add(patternId);
        }

        var q = new Queue<int>();

        for (int c = 0; c < alphabet; c++)
        {
            if (next[0][c] == -1)
            {
                next[0][c] = 0;
            }
            else
            {
                fail[next[0][c]] = 0;
                q.Enqueue(next[0][c]);
            }
        }

        while (q.Count > 0)
        {
            int u = q.Dequeue();

            for (int c = 0; c < alphabet; c++)
            {
                int v = next[u][c];

                if (v == -1)
                {
                    next[u][c] = next[fail[u]][c];
                }
                else
                {
                    fail[v] = next[fail[u]][c];

                    // Patterns inherited through failure link.
                    outputs[v].AddRange(outputs[fail[v]]);

                    q.Enqueue(v);
                }
            }
        }

        int n = next.Count;

        var fsm = new SymFsmEngine(n, alphabet);

        var col = new int[n];

        for (int c = 0; c < alphabet; c++)
        {
            for (int u = 0; u < n; u++)
                col[u] = next[u][c];

            fsm.SetTransitionTable(c, col);
        }

        fsm.BuildJumpTables(maxDepth);

        return new AhoCorasickAutomaton(
            fsm,
            outputs.Select(x => x.ToArray()).ToArray());
    }
}

public sealed class AhoCorasickAutomaton
{
    public SymFsmEngine Engine { get; }
    public int[][] Outputs { get; }

    public AhoCorasickAutomaton(
        SymFsmEngine engine,
        int[][] outputs)
    {
        Engine = engine;
        Outputs = outputs;
    }
}
