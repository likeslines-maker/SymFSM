using System.Runtime.CompilerServices;

namespace SymFSM;

/// <summary>
/// Геометрический движок конечных автоматов с бинарными jump-таблицами.
///
/// Ключевая идея (Архипов, Зябин — Хабр 2026):
///   Вместо O(N) последовательных переходов — O(log N) lookup-ов
///   в предвычисленных таблицах степеней 2.
///
///   JumpTable[k][s] = состояние через 2^k шагов из s.
///
///   Для произвольного N раскладываем в двоичную форму и делаем
///   log2(N) прыжков — каждый O(1).
///
/// Дополнительно:
///   - ZeroAllocation: методы не выделяют heap-память (GC-free)
///   - AttractorMeta: упакованная информация о циклах (packed int64)
///   - BatchJump: SIMD-ready векторизованный прыжок для массивов
/// </summary>
public sealed class SymFsmEngine
{
    // ---------------------------------------------------------------
    // Fields
    // ---------------------------------------------------------------

    private readonly int _stateCount;
    private readonly int _symbolCount;

    // _base[sym * _stateCount + state] = nextState
    private readonly int[] _base;

    // _jump[sym][level][state] = state after 2^level steps under sym
    // _jump[sym] allocated lazily per symbol
    private readonly int[][]? _jump;        // [sym][level * _stateCount + state]
    private readonly int[] _maxDepth;      // per symbol

    // _attractorMeta[sym * _stateCount + state] = packed AttractorInfo
    private readonly long[] _attractorMeta;

    private bool _built;

    // ---------------------------------------------------------------
    // Constructor
    // ---------------------------------------------------------------

    /// <param name="stateCount">Число состояний (0 … stateCount-1).</param>
    /// <param name="symbolCount">Число входных символов (0 … symbolCount-1).</param>
    public SymFsmEngine(int stateCount, int symbolCount)
    {
        if (stateCount <= 0) throw new ArgumentOutOfRangeException(nameof(stateCount));
        if (symbolCount <= 0) throw new ArgumentOutOfRangeException(nameof(symbolCount));

        _stateCount = stateCount;
        _symbolCount = symbolCount;
        _base = new int[symbolCount * stateCount];
        _jump = new int[symbolCount][];
        _maxDepth = new int[symbolCount];
        _attractorMeta = new long[symbolCount * stateCount];

        // По умолчанию все переходы: -1 (не заданы)
        Array.Fill(_base, -1);
    }

    // ---------------------------------------------------------------
    // Build transitions
    // ---------------------------------------------------------------

    /// <summary>Задать один переход: из <paramref name="state"/> по символу <paramref name="symbol"/> → <paramref name="nextState"/>.</summary>
    public void AddTransition(int state, int symbol, int nextState)
    {
        ValidateState(state);
        ValidateSymbol(symbol);
        ValidateState(nextState);
        _base[symbol * _stateCount + state] = nextState;
        _built = false;
    }

    /// <summary>
    /// Задать таблицу переходов целиком для символа.
    /// <paramref name="table"/> должен иметь длину stateCount.
    /// </summary>
    public void SetTransitionTable(int symbol, ReadOnlySpan<int> table)
    {
        ValidateSymbol(symbol);
        if (table.Length != _stateCount)
            throw new ArgumentException($"table.Length must be {_stateCount}");
        table.CopyTo(_base.AsSpan(symbol * _stateCount, _stateCount));
        _built = false;
    }

    // ---------------------------------------------------------------
    // Build jump tables  —  ключевой шаг
    // ---------------------------------------------------------------

    /// <summary>
    /// Предвычислить бинарную иерархию jump-таблиц для всех символов.
    ///
    /// JumpTable[k][s] = f^(2^k)(s)
    /// Строится как: J[0] = base, J[k] = J[k-1] ∘ J[k-1]
    ///
    /// После вызова Jump(s, N, sym) работает за O(log N) вместо O(N).
    ///
    /// <param name="maxDepth">
    ///   Максимальная степень. maxDepth=20 → покрывает до 2^20 ≈ 1M шагов.
    ///   maxDepth=30 → до 2^30 ≈ 1B шагов.
    /// </param>
    /// </summary>
    public void BuildJumpTables(int maxDepth = 24)
    {
        if (maxDepth < 1 || maxDepth > 62)
            throw new ArgumentOutOfRangeException(nameof(maxDepth));

        for (int sym = 0; sym < _symbolCount; sym++)
        {
            ValidateTransitionsComplete(sym);
            BuildSymbol(sym, maxDepth);
        }
        _built = true;
    }

    private void BuildSymbol(int sym, int maxDepth)
    {
        int n = _stateCount;
        int levels = maxDepth + 1;          // 0 .. maxDepth

        // Один плоский массив: [level * n + state]
        var tables = new int[levels * n];
        _jump![sym] = tables;
        _maxDepth[sym] = maxDepth;

        // Level 0 = base transitions
        ReadOnlySpan<int> baseSpan = _base.AsSpan(sym * n, n);
        baseSpan.CopyTo(tables.AsSpan(0, n));

        // Level k = level (k-1) composed with itself
        for (int k = 1; k < levels; k++)
        {
            var prev = tables.AsSpan((k - 1) * n, n);
            var curr = tables.AsSpan(k * n, n);
            // curr[s] = prev[prev[s]]
            for (int s = 0; s < n; s++)
                curr[s] = prev[prev[s]];
        }

        // Вычислить аттракторы
        ComputeAttractors(sym, tables, maxDepth);
    }

    // ---------------------------------------------------------------
    // Attractor detection
    // ---------------------------------------------------------------

    
    private void ComputeAttractors(int sym, int[] tables, int maxDepth)
    {
        int n = _stateCount;
        ReadOnlySpan<int> F = tables.AsSpan(0, n);   // базовая функция для символа

        var rep = new int[n];   // min-элемент цикла
        var clen = new int[n];   // длина цикла
        var steps = new int[n];   // шагов до входа в цикл
        var color = new byte[n];  // 0=white, 1=gray(в текущем пути), 2=done
        var posInPath = new int[n];
        var path = new List<int>(256);

        for (int start = 0; start < n; start++)
        {
            if (color[start] != 0) continue;
            path.Clear();
            int u = start;
            while (color[u] == 0)
            {
                color[u] = 1;
                posInPath[u] = path.Count;
                path.Add(u);
                u = F[u];
            }

            if (color[u] == 1)
            {
                // нашли НОВЫЙ цикл внутри текущего пути: path[idx..end]
                int idx = posInPath[u];
                int len = path.Count - idx;
                int min = int.MaxValue;
                for (int j = idx; j < path.Count; j++) if (path[j] < min) min = path[j];

                for (int j = idx; j < path.Count; j++)
                {
                    int nd = path[j];
                    rep[nd] = min; clen[nd] = len; steps[nd] = 0; color[nd] = 2;
                }
                for (int j = idx - 1; j >= 0; j--)
                {
                    int nd = path[j];
                    rep[nd] = min; clen[nd] = len; steps[nd] = steps[path[j + 1]] + 1; color[nd] = 2;
                }
            }
            else
            {
                // путь влился в уже обработанную область — наследуем атрибуты
                int r = rep[u], l = clen[u];
                for (int j = path.Count - 1; j >= 0; j--)
                {
                    int nd = path[j];
                    int nxt = (j + 1 < path.Count) ? path[j + 1] : u;
                    rep[nd] = r; clen[nd] = l; steps[nd] = steps[nxt] + 1; color[nd] = 2;
                }
            }
        }

        int metaBase = sym * n;
        for (int s = 0; s < n; s++)
            _attractorMeta[metaBase + s] = new AttractorInfo(rep[s], clen[s], steps[s]).Pack();
    }

    // ---------------------------------------------------------------
    // Core API
    // ---------------------------------------------------------------

    /// <summary>
    /// Вычислить состояние через <paramref name="nSteps"/> переходов по символу <paramref name="symbol"/>.
    ///
    /// Сложность: O(log nSteps) — каждый шаг это один array lookup.
    /// Для сравнения: наивный FSM делает O(nSteps) переходов.
    ///
    /// Zero-allocation: heap не затрагивается.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Jump(int startState, long nSteps, int symbol)
    {
        EnsureBuilt();
        var tables = _jump![symbol]!;
        int n = _stateCount;
        int state = startState;
        long remaining = nSteps;
        int k = 0;

        while (remaining > 0)
        {
            if ((remaining & 1L) != 0)
                state = tables[k * n + state];
            remaining >>= 1;
            k++;
            if (k > _maxDepth[symbol])
            {
                // Шагов больше покрытия — используем аттрактор (mod cycle)
                var attr = AttractorInfo.Unpack(_attractorMeta[symbol * n + state]);
                if (attr.CycleLength > 0)
                    remaining %= attr.CycleLength;
                k = _maxDepth[symbol];
            }
        }
        return state;
    }

    /// <summary>
    /// Наивный прогон: один шаг за раз. O(nSteps).
    /// Используется для сравнения в бенчмарке.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int RunNaive(int startState, long nSteps, int symbol)
    {
        int state = startState;
        ReadOnlySpan<int> baseSpan = _base.AsSpan(symbol * _stateCount, _stateCount);
        for (long i = 0; i < nSteps; i++)
            state = baseSpan[state];
        return state;
    }

    /// <summary>
    /// Наивный прогон по последовательности символов (для regex/парсеров).
    /// </summary>
    public int RunSequence(int startState, ReadOnlySpan<int> symbols)
    {
        int state = startState;
        for (int i = 0; i < symbols.Length; i++)
            state = _base[symbols[i] * _stateCount + state];
        return state;
    }

    /// <summary>
    /// Батч-прыжок для массива стартовых состояний. SIMD-friendly layout.
    /// Все состояния прыгают на одно и то же количество шагов по одному символу.
    /// </summary>
    public void JumpBatch(ReadOnlySpan<int> startStates, long nSteps, int symbol,
                          Span<int> results)
    {
        EnsureBuilt();
        if (results.Length < startStates.Length)
            throw new ArgumentException("results too short");

        var tables = _jump![symbol]!;
        int n = _stateCount;

        // Инициализация
        startStates.CopyTo(results);

        long remaining = nSteps;
        int k = 0;
        while (remaining > 0)
        {
            if ((remaining & 1L) != 0)
            {
                int offset = k * n;
                for (int i = 0; i < startStates.Length; i++)
                    results[i] = tables[offset + results[i]];
            }
            remaining >>= 1;
            k++;
            if (k > _maxDepth[symbol]) break;
        }
    }

    /// <summary>Получить информацию об аттракторе для состояния.</summary>
    public AttractorInfo GetAttractor(int state, int symbol)
    {
        EnsureBuilt();
        return AttractorInfo.Unpack(_attractorMeta[symbol * _stateCount + state]);
    }

    /// <summary>Один шаг FSM (без jump-таблиц, O(1)).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Step(int state, int symbol) =>
        _base[symbol * _stateCount + state];

    // ---------------------------------------------------------------
    // Symmetry canonicalization
    // ---------------------------------------------------------------

    /// <summary>
    /// Symmetry Purge: канонизация состояний по группе симметрий.
    ///
    /// Для каждого состояния s применяем все перестановки g ∈ group
    /// и берём лексикографически минимальный результат.
    /// Эквивалентные состояния схлопываются в один канонический класс.
    ///
    /// Возвращает массив canonicalId[s] ∈ [0, nCanonical).
    /// </summary>
    public int[] CanonicalizeStates(IReadOnlyList<int[]> symmetryGroup)
    {
        int n = _stateCount;
        var canonical = new int[n];
        for (int s = 0; s < n; s++) canonical[s] = s;

        foreach (var perm in symmetryGroup)
        {
            if (perm.Length != n)
                throw new ArgumentException("Permutation length mismatch");
            for (int s = 0; s < n; s++)
            {
                int permuted = perm[s];
                if (permuted < canonical[s])
                    canonical[s] = permuted;
            }
        }

        // Переиндексация: уникальные значения → плотный диапазон [0, K)
        var unique = new SortedSet<int>(canonical);
        var remap = new Dictionary<int, int>(unique.Count);
        int idx = 0;
        foreach (int v in unique) remap[v] = idx++;

        var result = new int[n];
        for (int s = 0; s < n; s++) result[s] = remap[canonical[s]];
        return result;
    }

    // ---------------------------------------------------------------
    // Info / stats
    // ---------------------------------------------------------------

    public int StateCount => _stateCount;
    public int SymbolCount => _symbolCount;
    public bool IsBuilt => _built;

    /// <summary>Размер jump-таблиц в байтах для одного символа.</summary>
    public long JumpTableBytes(int symbol)
    {
        EnsureBuilt();
        return (long)(_maxDepth[symbol] + 1) * _stateCount * sizeof(int);
    }

    /// <summary>Суммарный размер всех jump-таблиц (MB).</summary>
    public double TotalJumpTableMB()
    {
        EnsureBuilt();
        long total = 0;
        for (int sym = 0; sym < _symbolCount; sym++)
            total += JumpTableBytes(sym);
        return total / 1_000_000.0;
    }

    public void PrintInfo()
    {
        Console.WriteLine($"SymFsmEngine: states={_stateCount}, symbols={_symbolCount}, built={_built}");
        if (!_built) return;
        for (int sym = 0; sym < _symbolCount; sym++)
            Console.WriteLine($"  sym={sym}: maxDepth={_maxDepth[sym]}, " +
                              $"jumpTable={JumpTableBytes(sym) / 1024.0:F1} KB");
        Console.WriteLine($"  Total jump tables: {TotalJumpTableMB():F2} MB");
    }

    // ---------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void EnsureBuilt()
    {
        if (!_built) throw new InvalidOperationException("Call BuildJumpTables() first");
    }

    private void ValidateState(int s)
    {
        if ((uint)s >= (uint)_stateCount)
            throw new ArgumentOutOfRangeException($"state={s}, stateCount={_stateCount}");
    }

    private void ValidateSymbol(int sym)
    {
        if ((uint)sym >= (uint)_symbolCount)
            throw new ArgumentOutOfRangeException($"symbol={sym}, symbolCount={_symbolCount}");
    }

    private void ValidateTransitionsComplete(int sym)
    {
        var span = _base.AsSpan(sym * _stateCount, _stateCount);
        for (int s = 0; s < _stateCount; s++)
            if (span[s] < 0)
                throw new InvalidOperationException(
                    $"Symbol {sym}: transition from state {s} not set");
    }
}
