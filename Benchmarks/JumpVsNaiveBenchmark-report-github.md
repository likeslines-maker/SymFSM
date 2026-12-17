```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26200.8524/25H2/2025Update/HudsonValley2)
11th Gen Intel Core i5-11400F 2.60GHz (Max: 2.59GHz), 1 CPU, 12 logical and 6 physical cores
.NET SDK 10.0.102
  [Host] : .NET 8.0.24 (8.0.24, 8.0.2426.7010), X64 RyuJIT x86-64-v4 [AttachedDebugger]

Runtime=.NET 8.0  IterationCount=10  WarmupCount=3  

```
| Method                  | NSteps | StateCount | Mean | Error | Min | Max |
|------------------------ |------- |----------- |-----:|------:|----:|----:|
| &#39;SymFSM.Jump  O(log N)&#39; | 64     | 1000       |   NA |    NA |  NA |  NA |

Benchmarks with issues:
  JumpVsNaiveBenchmark.'SymFSM.Jump  O(log N)': Job-EAGOBN(Runtime=.NET 8.0, IterationCount=10, WarmupCount=3) [NSteps=64, StateCount=1000]
