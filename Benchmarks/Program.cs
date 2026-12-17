using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using SymFSM;

BenchmarkRunner.Run(
[
    typeof(SymFSM.Benchmarks.JumpVsNaiveBenchmark),
    typeof(SymFSM.Benchmarks.BatchBenchmark),
    typeof(SymFSM.Benchmarks.AttractorBenchmark),
    typeof(SymFSM.Benchmarks.ScalabilityBenchmark),
]);

namespace SymFSM.Benchmarks
{

    // ============================================================
    //  Benchmark 1: Jump vs Naive — основное сравнение
    // ============================================================
    [MemoryDiagnoser]
    [SimpleJob(RuntimeMoniker.Net80, warmupCount: 3, iterationCount: 10)]
    public class JumpVsNaiveBenchmark
    {
        private SymFsmEngine _fsm = null!;
        private int _startState;

        [Params(64, 4_096, 262_144, 16_777_216)]
        public long NSteps { get; set; }

        [Params(1_000, 15_576)]
        public int StateCount { get; set; }

        [GlobalSetup]
        public void Setup()
        {
            _fsm = SymFsmBuilder.Random(StateCount, symbolCount: 4, maxDepth: 26, seed: 42);
            _startState = 0;
        }

        [Benchmark(Baseline = false, Description = "SymFSM.Jump  O(log N)")]
        public int SymFsmJump() => _fsm.Jump(_startState, NSteps, symbol: 0);

        [Benchmark(Baseline = true, Description = "Naive FSM    O(N)")]
        public int NaiveFsm() => _fsm.RunNaive(_startState, NSteps, symbol: 0);
    }

    // ============================================================
    //  Benchmark 2: Batch jump
    // ============================================================
    [MemoryDiagnoser]
    [SimpleJob(RuntimeMoniker.Net80, warmupCount: 3, iterationCount: 10)]
    public class BatchBenchmark
    {
        private SymFsmEngine _fsm = null!;
        private int[] _starts = null!;
        private int[] _results = null!;
        private const long Steps = 4096;
        private const int BatchSize = 1_000_000;

        [GlobalSetup]
        public void Setup()
        {
            _fsm = SymFsmBuilder.Random(15_576, symbolCount: 4, maxDepth: 24, seed: 42);
            var rng = new Random(1);
            _starts = new int[BatchSize];
            _results = new int[BatchSize];
            for (int i = 0; i < BatchSize; i++)
                _starts[i] = rng.Next(15_576);
        }

        [Benchmark(Description = "SymFSM.JumpBatch  (vectorised)")]
        public void JumpBatch() =>
            _fsm.JumpBatch(_starts, Steps, symbol: 0, _results);

        [Benchmark(Description = "Loop of Jump      (scalar)")]
        public void LoopJump()
        {
            for (int i = 0; i < BatchSize; i++)
                _results[i] = _fsm.Jump(_starts[i], Steps, symbol: 0);
        }

        [Benchmark(Baseline = true, Description = "Loop of Naive     (baseline)")]
        public void LoopNaive()
        {
            for (int i = 0; i < BatchSize; i++)
                _results[i] = _fsm.RunNaive(_starts[i], Steps, symbol: 0);
        }
    }

    // ============================================================
    //  Benchmark 3: Attractor lookup
    // ============================================================
    [MemoryDiagnoser]
    [SimpleJob(RuntimeMoniker.Net80, warmupCount: 3, iterationCount: 10)]
    public class AttractorBenchmark
    {
        private SymFsmEngine _fsm = null!;
        private int[] _states = null!;
        private const int N = 100_000;

        [GlobalSetup]
        public void Setup()
        {
            _fsm = SymFsmBuilder.Random(15_576, symbolCount: 4, maxDepth: 24, seed: 42);
            var rng = new Random(2);
            _states = new int[N];
            for (int i = 0; i < N; i++) _states[i] = rng.Next(15_576);
        }

        [Benchmark(Baseline = false, Description = "GetAttractor (packed lookup O(1))")]
        public void AttractorLookup()
        {
            for (int i = 0; i < _states.Length; i++)
            {
                _ = _fsm.GetAttractor(_states[i], 0);
            }
        }

        [Benchmark(Baseline = true, Description = "Naive attractor (iterate O(cycle))")]
        public void NaiveAttractor()
        {
            for (int i = 0; i < _states.Length; i++)
            {
                int s = _states[i];
                int slow = s, fast = s;
                do
                {
                    slow = _fsm.Step(slow, 0);
                    fast = _fsm.Step(_fsm.Step(fast, 0), 0);
                } while (slow != fast);
            }
        }
    }

    // ============================================================
    //  Benchmark 4: Scalability по StateCount
    // ============================================================
    [MemoryDiagnoser]
    [SimpleJob(RuntimeMoniker.Net80, warmupCount: 2, iterationCount: 8)]
    public class ScalabilityBenchmark
    {
        private SymFsmEngine _fsm = null!;

        [Params(1_000, 10_000, 100_000, 1_000_000)]
        public int StateCount { get; set; }

        private const long Steps = 1_000_000;

        [GlobalSetup]
        public void Setup() =>
            _fsm = SymFsmBuilder.Random(StateCount, symbolCount: 2, maxDepth: 24, seed: 7);

        [Benchmark(Description = "Jump O(log N)")]
        public int Jump() => _fsm.Jump(0, Steps, symbol: 0);

        [Benchmark(Baseline = true, Description = "Naive O(N)")]
        public int Naive() => _fsm.RunNaive(0, Steps, symbol: 0);
    }

} // namespace SymFSM.Benchmarks