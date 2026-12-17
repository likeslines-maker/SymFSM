namespace SymFSM;

/// <summary>
/// Fluent-builder и фабрики для типичных FSM-сценариев.
/// </summary>
public sealed class SymFsmBuilder
{
    private int _stateCount;
    private int _symbolCount;
    private readonly List<(int state, int symbol, int next)> _transitions = new();
    private int _maxDepth = 24;

    public SymFsmBuilder WithStates(int count) { _stateCount = count; return this; }
    public SymFsmBuilder WithSymbols(int count) { _symbolCount = count; return this; }
    public SymFsmBuilder WithMaxDepth(int depth) { _maxDepth = depth; return this; }

    public SymFsmBuilder Transition(int from, int symbol, int to)
    {
        _transitions.Add((from, symbol, to));
        return this;
    }

    public SymFsmEngine Build()
    {
        var fsm = new SymFsmEngine(_stateCount, _symbolCount);
        foreach (var (s, sym, n) in _transitions)
            fsm.AddTransition(s, sym, n);
        fsm.BuildJumpTables(_maxDepth);
        return fsm;
    }

    // ---------------------------------------------------------------
    // Factories
    // ---------------------------------------------------------------

    /// <summary>
    /// Случайный детерминированный FSM.
    /// Полезен для бенчмарков и smoke-тестов.
    /// </summary>
    public static SymFsmEngine Random(int stateCount, int symbolCount,
                                      int maxDepth = 24, int seed = 42)
    {
        var rng = new System.Random(seed);
        var fsm = new SymFsmEngine(stateCount, symbolCount);
        var table = new int[stateCount];

        for (int sym = 0; sym < symbolCount; sym++)
        {
            for (int s = 0; s < stateCount; s++)
                table[s] = rng.Next(stateCount);
            fsm.SetTransitionTable(sym, table);
        }

        fsm.BuildJumpTables(maxDepth);
        return fsm;
    }

    /// <summary>
    /// FSM для поиска подстроки (KMP-DFA).
    /// Алфавит: символы задаются как int 0..alphabetSize-1.
    ///
    /// Состояние 0 = начало, состояние pattern.Length = «найдено».
    /// </summary>
    public static SymFsmEngine SubstringSearch(int[] pattern, int alphabetSize,
                                               int maxDepth = 24)
    {
        int m = pattern.Length;
        int nStates = m + 1;
        var fsm = new SymFsmEngine(nStates, alphabetSize);

        // Строим KMP failure function
        var fail = new int[m + 1];
        for (int i = 1; i < m; i++)
        {
            int j = fail[i - 1];
            while (j > 0 && pattern[i] != pattern[j]) j = fail[j - 1];
            if (pattern[i] == pattern[j]) j++;
            fail[i] = j;
        }

        // Строим DFA переходы
        for (int state = 0; state <= m; state++)
        {
            for (int c = 0; c < alphabetSize; c++)
            {
                if (state == m)
                {
                    // «найдено» — петля или продолжение
                    int s = fail[m - 1];
                    while (s > 0 && c != pattern[s]) s = fail[s - 1];
                    fsm.AddTransition(state, c, c == pattern[s] ? s + 1 : s);
                }
                else
                {
                    int s = state;
                    while (s > 0 && c != pattern[s]) s = fail[s - 1];
                    fsm.AddTransition(state, c, c == pattern[s] ? s + 1 : s);
                }
            }
        }

        fsm.BuildJumpTables(maxDepth);
        return fsm;
    }

    /// <summary>
    /// FSM для подсчёта делимости числа на <paramref name="divisor"/>.
    /// Состояние = остаток от деления на divisor.
    /// Символ = очередная десятичная цифра (0..9).
    /// После прогона по цифрам числа: состояние = remainder.
    /// </summary>
    public static SymFsmEngine DivisibilityCheck(int divisor, int maxDepth = 24)
    {
        var fsm = new SymFsmEngine(divisor, 10);
        for (int state = 0; state < divisor; state++)
            for (int digit = 0; digit <= 9; digit++)
                fsm.AddTransition(state, digit, (state * 10 + digit) % divisor);
        fsm.BuildJumpTables(maxDepth);
        return fsm;
    }

    /// <summary>
    /// FSM для парсинга простого бинарного протокола.
    /// Состояния: IDLE(0) → HEADER(1) → PAYLOAD(2) → CHECKSUM(3) → DONE(4) → ERROR(5).
    /// Символы: 0=data byte, 1=start_byte(0xAA), 2=end_byte(0xFF), 3=bad_byte.
    /// </summary>
    public static SymFsmEngine BinaryProtocol(int maxDepth = 24)
    {
        const int IDLE = 0, HEADER = 1, PAYLOAD = 2, CHECKSUM = 3, DONE = 4, ERROR = 5;
        var fsm = new SymFsmEngine(6, 4);

        // IDLE
        fsm.AddTransition(IDLE, 0, IDLE);
        fsm.AddTransition(IDLE, 1, HEADER);   // start byte → header
        fsm.AddTransition(IDLE, 2, IDLE);
        fsm.AddTransition(IDLE, 3, ERROR);

        // HEADER
        fsm.AddTransition(HEADER, 0, PAYLOAD);
        fsm.AddTransition(HEADER, 1, HEADER);
        fsm.AddTransition(HEADER, 2, ERROR);
        fsm.AddTransition(HEADER, 3, ERROR);

        // PAYLOAD
        fsm.AddTransition(PAYLOAD, 0, PAYLOAD);
        fsm.AddTransition(PAYLOAD, 1, ERROR);
        fsm.AddTransition(PAYLOAD, 2, CHECKSUM); // end byte
        fsm.AddTransition(PAYLOAD, 3, ERROR);

        // CHECKSUM
        fsm.AddTransition(CHECKSUM, 0, DONE);
        fsm.AddTransition(CHECKSUM, 1, ERROR);
        fsm.AddTransition(CHECKSUM, 2, ERROR);
        fsm.AddTransition(CHECKSUM, 3, ERROR);

        // DONE
        fsm.AddTransition(DONE, 0, IDLE);
        fsm.AddTransition(DONE, 1, IDLE);
        fsm.AddTransition(DONE, 2, IDLE);
        fsm.AddTransition(DONE, 3, ERROR);

        // ERROR — петля
        for (int sym = 0; sym < 4; sym++)
            fsm.AddTransition(ERROR, sym, ERROR);

        fsm.BuildJumpTables(maxDepth);
        return fsm;
    }
}
