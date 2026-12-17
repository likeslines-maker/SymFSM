# SymFSM
SymFSM — ultra-fast .NET library for analyzing finite automata and transition graphs. Binary lifting gives O(log N) jumps, plus O(1) reachability, attractor, and CTL model-checking indexes. Supports functional and nondeterministic systems, Aho-Corasick, and defense models.


# SymFSM

**A high-performance library for discrete-system analysis — finite-state machines and transition graphs.**

SymFSM replaces `O(N)` sequential stepping with `O(log N)` lookups in precomputed tables (*binary lifting*), and adds precomputed indices for reachability, attractors (cycles), SCC decomposition and full CTL model checking.

> Core idea: build a hierarchy of jump tables `up[k][s] = F^(2^k)(s)` once, then answer "where is state `s` after `N` steps?" in `O(log N)` — even for `N = 10¹²`.

---

## Table of Contents

1. [Why SymFSM](#why-symfsm)
2. [Performance characteristics](#performance-characteristics)
3. [Installation](#installation)
4. [Core concepts](#core-concepts)
5. [Quick start](#quick-start)
6. [API Wiki](#api-wiki)
   - [SymFsmEngine](#symfsmengine)
   - [SymFsmBuilder](#symfsmbuilder)
   - [AttractorInfo](#attractorinfo)
   - [FunctionalPairIndex](#functionalpairindex)
   - [ReachabilityAnalyzer](#reachabilityanalyzer)
   - [SccAnalyzer](#sccanalyzer)
   - [SccCondensation](#scccondensation)
   - [MultiTargetIndex](#multitargetindex)
   - [CtlModelChecker](#ctlmodelchecker)
   - [AhoCorasickBuilder](#ahocorasickbuilder)
   - [DefenseModels & MissionSpace](#defensemodels--missionspace)
   - [Reliability extension](#reliability-extension)
7. [Choosing the right tool](#choosing-the-right-tool)
8. [Applications](#applications)
9. [Limitations & constraints](#limitations--constraints) ⚠️ **read this**
10. [Memory & cost model](#memory--cost-model)

---

## Why SymFSM

SymFSM handles two fundamentally different kinds of systems:

| System kind | Definition | Tools |
|---|---|---|
| **Functional graph** | every state has **exactly one** successor per symbol: `F: state → state` (DFA on a fixed symbol, KMP, simulation steps) | `SymFsmEngine` (jump tables), `FunctionalPairIndex` |
| **Non-deterministic / Kripke graph** | a state has **many** successors: `succ[state] = [...]` (protocols, CFGs, attack graphs) | `ReachabilityAnalyzer`, `SccAnalyzer`, `SccCondensation`, `MultiTargetIndex`, `CtlModelChecker` |

**SymFSM pays off when:**
- you need `Fᴺ` for large `N` (millions/billions of steps) → `O(log N)` jumps;
- you issue **many** reachability / attractor queries → one `O(V+E)` precompute, then `O(1)` answers;
- you need formal verification (CTL: safety, inevitability, invariants).

**It does *not* pay off when:**
- you run a single query on a small graph (plain BFS is just as good);
- the workload has no repeated transitions.

---

## Performance characteristics

| Operation | Complexity | Notes |
|---|---|---|
| `SymFsmEngine.Jump(s, N, sym)` | `O(log N)` | zero-allocation; `N` effectively unbounded (falls back to attractor mod-cycle) |
| `SymFsmEngine.Step` | `O(1)` | single transition, no jump tables required |
| `BuildJumpTables(maxDepth)` | `O(maxDepth · N)` per symbol | one-time precompute |
| `GetAttractor` | `O(1)` | precomputed during `BuildJumpTables` |
| `FunctionalPairIndex.Reach / Distance` | `O(log N)` | `O(N)` memory instead of an `N×N` matrix |
| `ReverseReachable / ReverseDistance / EF / AG / …` | `O(V+E)` | one pass, then `O(1)` lookups |
| `MultiTargetIndex.Reach` | `O(1)` | bitset column per target |
| `SccAnalyzer` (iterative Tarjan) | `O(V+E)` | no recursion → safe for huge graphs |
| `JumpBatch` | `O(len · log N)` | SIMD-friendly layout, see ⚠️ caveat |

**Headline numbers (illustrative, 1 symbol):**
- `Jump` over `10¹²` steps resolves in microseconds vs. hours of naive stepping.
- `FunctionalPairIndex` for 1,000,000 states uses ≈ **12 MB** instead of a **125 TB** dense reachability matrix.

---

## Installation

The library is a .NET 8 project (`net8.0`, nullable + implicit usings enabled). Reference it from your project:

```bash
dotnet add package SymFSM
```


```xml
<ItemGroup>
  <ProjectReference Include="..\SymFSM\SymFSM.csproj" />
</ItemGroup>
```

```csharp
using SymFSM;                 // core
using SymFSM.Reliability;     // optional reliability-weighted extension
```

---

## Core concepts

### Functional graph & the rho (ρ) structure
If `F: state → state`, every trajectory looks like the Greek letter **ρ**: a **tail** of length `μ` (`StepsToCycle`) that flows into a **cycle** of length `λ` (`CycleLength`). This structure fully determines both reachability and `Fᴺ`.

### Jump tables (binary lifting)
`up[k][s] = F^(2^k)(s)`, built as `up[0] = base`, `up[k] = up[k-1] ∘ up[k-1]`. `Fᴺ` is computed by decomposing `N` into powers of two.

### Attractor
For a state `s`: `Representative` (the minimum element of its cycle = cycle id), `CycleLength` (the period `λ`), `StepsToCycle` (steps `μ` until entering the cycle). One `O(N)` pass computes it for all states.

### Reverse reachability
To answer "is *bad* reachable from A?" for **all** A at once, run one reverse BFS from the `bad` set → `canReach[A]`, then each answer is `O(1)`.

### CTL fixpoint
Each temporal operator (`EF`, `AG`, `EG`, …) is a single `O(V+E)` set computation over states.

---

## Quick start

```csharp
using SymFSM;

// 1) Functional FSM: 0→1→2→3→3 (3 is absorbing)
var e = new SymFsmBuilder()
    .WithStates(4).WithSymbols(1).WithMaxDepth(20)
    .Transition(0, 0, 1)
    .Transition(1, 0, 2)
    .Transition(2, 0, 3)
    .Transition(3, 0, 3)
    .Build();                        // jump tables already built

int s = e.Jump(startState: 0, nSteps: 1_000_000_000_000L, symbol: 0); // == 3, instant
AttractorInfo a = e.GetAttractor(0, 0);   // rep=3, cycle=1, stepsTo=3

// 2) Exact Reach/Distance for any pair (functional graph)
var idx = new FunctionalPairIndex(e);
bool r  = idx.Reach(0, 3);           // true
long d  = idx.Distance(0, 3);        // 3

// 3) Non-deterministic reachability
int[][] succ = { new[]{1,2}, new[]{3}, new[]{3}, new[]{3} };
var ra = new ReachabilityAnalyzer(succ);
var bad = new bool[4]; bad[3] = true;
bool[] canReachBad = ra.ReverseReachable(bad);   // [T,T,T,T]
int[]  dist        = ra.ReverseDistance(bad);    // [2,1,1,0]
```

---

# API Wiki

## SymFsmEngine

The main engine for **functional** automata (one successor per symbol). Each symbol has its own transition table and its own jump tables.

### Construction
```csharp
SymFsmEngine(int stateCount, int symbolCount)
```
- `stateCount` — number of states `[0 … stateCount-1]`;
- `symbolCount` — number of input symbols `[0 … symbolCount-1]`.
- All transitions default to `-1` (unset).

### Defining transitions

| Method | Description |
|---|---|
| `void AddTransition(int state, int symbol, int nextState)` | Set a single transition. Resets `IsBuilt`. |
| `void SetTransitionTable(int symbol, ReadOnlySpan<int> table)` | Set an entire symbol table at once (`table.Length == stateCount`). Faster than element-by-element. |

```csharp
var e = new SymFsmEngine(stateCount: 4, symbolCount: 1);
e.AddTransition(0, 0, 1);                       // element-wise
int[] table = { 1, 2, 3, 3 };
e.SetTransitionTable(0, table);                 // whole-table (overwrites)
```

### Building jump tables
```csharp
void BuildJumpTables(int maxDepth = 24)
```
Precomputes `up[k][s] = F^(2^k)(s)` for `k = 0..maxDepth` **and** the attractor metadata for every state/symbol. Must be called before `Jump` / `GetAttractor` / `JumpBatch`.

- `maxDepth` ∈ **[1, 62]**. It defines the "cheap" depth: `maxDepth=20` ≈ 1M steps, `maxDepth=24` ≈ 16.7M steps. For `N > 2^maxDepth`, `Jump` falls back to the attractor (`remaining %= cycleLength`), so `Jump` is effectively unbounded.
- **Requires that every transition for every symbol is set** (no `-1`), otherwise `InvalidOperationException`.
- Memory per symbol: `(maxDepth+1) · stateCount · 4` bytes — **the main memory knob**.

```csharp
e.BuildJumpTables(maxDepth: 20);
```

### Core queries

| Method | Complexity | Description |
|---|---|---|
| `int Jump(int startState, long nSteps, int symbol)` | `O(log nSteps)` | `F^nSteps(startState)`. Zero-allocation. Unbounded `nSteps`. |
| `int RunNaive(int startState, long nSteps, int symbol)` | `O(nSteps)` | Step-by-step baseline (benchmark/reference). |
| `int RunSequence(int startState, ReadOnlySpan<int> symbols)` | `O(len)` | Run a sequence of **different** symbols (regex/parser). |
| `int Step(int state, int symbol)` | `O(1)` | One step; does not need jump tables. |
| `void JumpBatch(ReadOnlySpan<int> starts, long nSteps, int symbol, Span<int> results)` | `O(len·log n)` | Batch jump for many start states. ⚠️ see caveat. |
| `AttractorInfo GetAttractor(int state, int symbol)` | `O(1)` | Attractor info for a state. |

```csharp
int after1M   = e.Jump(0, 1_000_000, 0);
int afterHuge = e.Jump(0, 1_000_000_000_000L, 0);   // instant
int oneStep   = e.Step(0, 0);

int[] starts  = { 0, 1, 2, 3 };
int[] results = new int[4];
e.JumpBatch(starts, nSteps: 4096, symbol: 0, results);

int finalState = e.RunSequence(0, new[] { 1, 0, 1, 1, 0 });  // mixed symbols
```

> ⚠️ **`JumpBatch` does *not* fall back to the attractor.** Internally it `break`s once `k > maxDepth`, so if `nSteps > 2^maxDepth` the extra steps are silently dropped and results are wrong. Use `JumpBatch` only when `nSteps ≤ 2^maxDepth`, or size `maxDepth` accordingly. `Jump` (the scalar version) does handle arbitrary `nSteps` correctly.

### Symmetry canonicalization
```csharp
int[] CanonicalizeStates(IReadOnlyList<int[]> symmetryGroup)
```
Collapses symmetry-equivalent states into a dense range `[0, K)` and returns `canonicalId[s]`. Each permutation array must have length `stateCount`.

```csharp
var group = new List<int[]> {
    new[] {0,1,2,3},   // identity
    new[] {1,0,3,2},   // swap pairs
};
int[] canon = e.CanonicalizeStates(group);   // canon[0]==canon[1], canon[2]==canon[3]
```

### Info & statistics

| Member | Description |
|---|---|
| `int StateCount` | Number of states |
| `int SymbolCount` | Number of symbols |
| `bool IsBuilt` | Whether jump tables are built |
| `long JumpTableBytes(int symbol)` | Jump-table size for a symbol (bytes) |
| `double TotalJumpTableMB()` | Total jump-table size (MB) |
| `void PrintInfo()` | Print a summary to the console |

---

## SymFsmBuilder

A fluent builder plus factories for common automata. Always returns an **already-built** engine (`BuildJumpTables` has been called).

### Fluent API
`WithStates(int)`, `WithSymbols(int)`, `WithMaxDepth(int)` (default 24), `Transition(from, symbol, to)`, `SymFsmEngine Build()`.

### Factories

| Factory | Purpose |
|---|---|
| `Random(int stateCount, int symbolCount, int maxDepth=24, int seed=42)` | Deterministic random FSM (benchmarks / smoke tests). |
| `SubstringSearch(int[] pattern, int alphabetSize, int maxDepth=24)` | KMP-DFA substring matcher. State `pattern.Length` = "found". |
| `DivisibilityCheck(int divisor, int maxDepth=24)` | Remainder automaton: state = remainder, symbol = decimal digit (0..9). |
| `BinaryProtocol(int maxDepth=24)` | Demo protocol automaton: IDLE→HEADER→PAYLOAD→CHECKSUM→DONE/ERROR. |

```csharp
// Substring search for "ABC" over a 256-char alphabet
var kmp = SymFsmBuilder.SubstringSearch(
    "ABC".Select(c => (int)c).ToArray(), alphabetSize: 256);
int st = kmp.RunSequence(0, "xxABCyy".Select(c => (int)c).ToArray());
bool found = st == 3;    // pattern length

// Divisibility by 7
var div7 = SymFsmBuilder.DivisibilityCheck(7);
int rem = div7.RunSequence(0, new[] {1,2,3});   // 123 % 7
bool divisible = rem == 0;
```

---

## AttractorInfo

A `readonly struct` describing one state's attractor, packable into a single `long`.

**Bit layout:** `[63..40] stepsToCycle (24 bits) | [39..20] cycleLength (20 bits) | [19..0] representative (20 bits)`.

| Member | Type | Description |
|---|---|---|
| `Representative` | `int` get | Minimum (canonical) cycle element — the attractor id |
| `CycleLength` | `int` get | Cycle period `λ` |
| `StepsToCycle` | `int` get | Steps `μ` before entering the cycle |
| `AttractorInfo(int representative, int cycleLength, int stepsToCycle)` | ctor | |
| `long Pack()` | method | Pack into a `long` |
| `static AttractorInfo Unpack(long v)` | method | Unpack from a `long` |
| `string ToString()` | method | `"rep=…, cycle=…, stepsTo=…"` |

```csharp
var info = new AttractorInfo(representative: 42, cycleLength: 3, stepsToCycle: 10);
long packed = info.Pack();
AttractorInfo back = AttractorInfo.Unpack(packed);   // rep=42, cycle=3, stepsTo=10
```

> ⚠️ **Hard limits** (see [Limitations](#limitations--constraints)): `Representative`, `CycleLength` ≤ `2²⁰−1` ≈ **1,048,575**; `StepsToCycle` ≤ `2²⁴−1` ≈ **16,777,215**. Larger values silently corrupt because the fields are masked.

---

## FunctionalPairIndex

**Exact** `Reach(A,B)` / `Distance(A,B)` for a **functional** graph, for **any** pair — without an `N×N` matrix. `O(N)` memory, `O(log N)` per query. Built on the rho structure (tail → cycle). Uses **symbol 0** of the engine.

```csharp
FunctionalPairIndex(SymFsmEngine engine)   // engine must be .BuildJumpTables()-ed
```

| Member | Complexity | Description |
|---|---|---|
| `long IndexBytes` get | — | Index size = `N · (8 + 4)` bytes |
| `bool Reach(int a, int b)` | `O(log N)` | Is `b` reachable from `a`? |
| `long Distance(int a, int b)` | `O(log N)` | Steps from `a` to `b`, or `-1` |

```csharp
var e   = SymFsmBuilder.Random(1_000_000, 1, maxDepth: 20);
var idx = new FunctionalPairIndex(e);

bool reachable = idx.Reach(5, 99999);
long steps     = idx.Distance(5, 99999);   // -1 if unreachable
Console.WriteLine($"index: {idx.IndexBytes / 1048576.0:F1} MB");
```

> Works **only** for functional systems (single successor) and only on **symbol 0**. For non-deterministic graphs use `MultiTargetIndex` / `SccCondensation`.

---

## ReachabilityAnalyzer

Reachability for **non-deterministic** graphs (`succ[u]` = array of successors). Internally builds a CSR representation of reverse edges.

```csharp
ReachabilityAnalyzer(int[][] successors)
```

| Member | Complexity | Description |
|---|---|---|
| `int StateCount` get | — | Number of states |
| `bool[] ReverseReachable(ReadOnlySpan<bool> target)` | `O(V+E)` | For each `u`: can at least one target be reached from `u`? **Main verification method.** |
| `int[] ReverseDistance(ReadOnlySpan<bool> target)` | `O(V+E)` | Shortest hop count to the nearest target (`-1` if unreachable). |
| `bool ForwardReaches(int start, ReadOnlySpan<bool> target, int[] visited, int stamp)` | `O(V+E)` per query | Forward BFS baseline; `visited`/`stamp` is a reusable buffer. |

```csharp
var ra = new ReachabilityAnalyzer(succ);
var bad = new bool[succ.Length]; bad[ERROR] = true;

bool[] canReach = ra.ReverseReachable(bad);   // precompute once
int[]  dist     = ra.ReverseDistance(bad);
bool fromStart  = canReach[START];            // O(1) afterwards
```

---

## SccAnalyzer

Strongly-connected-component decomposition (iterative Tarjan, no recursion). In a non-deterministic graph a **recurrent class = SCC** — the analogue of an attractor.

```csharp
SccAnalyzer(int[][] succ)
```

| Member | Type | Description |
|---|---|---|
| `CompId` | `int[]` | SCC id for each state |
| `CompSize` | `int[]` | Size of each SCC |
| `Cyclic` | `bool[]` | `true` if a state is in a recurrent class (cycle / self-loop) |
| `ComponentCount` | `int` | Number of components |
| `CyclicComponents` | `int` | Number of recurrent components |
| `static bool[] FindDeadlocks(int[][] succ)` | — | States with no successors = deadlocks |

```csharp
var scc = new SccAnalyzer(succ);
Console.WriteLine($"components: {scc.ComponentCount}, cyclic: {scc.CyclicComponents}");
bool[] deadlocks = SccAnalyzer.FindDeadlocks(succ);
```

---

## SccCondensation

Condenses a non-deterministic graph: `Reach(A,B) ⇔ comp(A)` reaches `comp(B)` in the DAG of components. When cycles are common, `|components| ≪ N`.

```csharp
SccCondensation(int[][] succ)
```

| Member | Description |
|---|---|
| `int[] Comp` | SCC of each state |
| `int CompCount` | Number of components |
| `int[][] DagSucc` | Edges between components (DAG) |
| `int[] TopoOrder` | Topological order of components |
| `bool Reach(int a, int b)` | Reach via component reachability (BFS over the DAG) |

```csharp
var cond = new SccCondensation(succ);
Console.WriteLine($"{succ.Length} states -> {cond.CompCount} components");
bool r = cond.Reach(10, 9999);
```

> `Reach` runs a fresh BFS over the DAG each call (`O(components + dagEdges)`). Good for RBAC (role→role), call graphs with recursion, systems with many cycles.

---

## MultiTargetIndex

Reachability index for a **fixed set of targets** in a **non-deterministic** graph. For each target it stores a bit column "which `A` reach it". Memory = `K · ceil(N/64) · 8` bytes, query `O(1)`.

```csharp
MultiTargetIndex(int[][] succ, int[] targets)   // runs targets.Length reverse BFS
```

| Member | Description |
|---|---|
| `int[] Targets` get | The target states |
| `long IndexBytes` get | Index size (bytes) |
| `bool Reach(int a, int targetIdx)` | `O(1)`: does `a` reach `targets[targetIdx]`? (`targetIdx` indexes the `targets` array) |

```csharp
int[] hubs = { 100, 5000, 99999 };
var mti = new MultiTargetIndex(succ, hubs);
bool aReachesHub0 = mti.Reach(a: 42, targetIdx: 0);
```

> Ideal when there is a limited, frequently-queried set of destinations (logistics hubs, popular social-network nodes, critical assets).

---

## CtlModelChecker

Full **CTL algebra** (symbolic model checking). Every operator returns a `bool[]` — the set of states where the formula holds. Each operator is `O(V+E)`.

```csharp
CtlModelChecker(int[][] succ)
```

| Method | Formula | Meaning |
|---|---|---|
| `Not(p)` | ¬p | Negation |
| `And(a,b)` / `Or(a,b)` | a∧b / a∨b | Boolean combinators |
| `EX(p)` | EX p | Some successor is in p |
| `AX(p)` | AX p | All successors are in p (and there is at least one) |
| `EF(p)` | EF p | Some path leads into p (= reverse-reachable) |
| `AG(p)` | AG p | p holds on all paths forever (= ¬EF¬p) — **invariant** |
| `EG(p)` | EG p | There is an infinite path staying in p |
| `AF(p)` | AF p | On all paths p eventually holds (= ¬EG¬p) — **inevitability** |
| `EU(p,q)` | E[p U q] | Some path where p holds until q |
| `AU(p,q)` | A[p U q] | All paths where p holds until q |
| `static int Count(bool[] s)` | — | Number of set states |
| `int N` get | — | Number of states |

```csharp
var ctl = new CtlModelChecker(succ);

bool[] crash = new bool[ctl.N]; crash[CRASH] = true;
bool[] done  = new bool[ctl.N]; done[DONE]   = true;

bool[] canCrash   = ctl.EF(crash);            // states from which a crash is reachable
bool[] alwaysSafe = ctl.AG(ctl.Not(crash));   // safety invariant
bool[] alwaysDone = ctl.AF(done);             // mission inevitably completes

// nested formula: AG(EF reset) — self-recoverability
bool[] reset = new bool[ctl.N]; reset[0] = true;
bool[] recoverable = ctl.AG(ctl.EF(reset));
```

---

## AhoCorasickBuilder

Builds a multi-pattern Aho–Corasick DFA, returned as an `AhoCorasickAutomaton` wrapping a `SymFsmEngine` (one `goto` table per alphabet symbol).

```csharp
static AhoCorasickAutomaton Build(IEnumerable<int[]> patterns, int alphabet, int maxDepth = 16)
```
- `patterns` — list of patterns (each an array of symbols `0..alphabet-1`);
- `alphabet` — alphabet size;
- returns `AhoCorasickAutomaton`:
  - `SymFsmEngine Engine` — the built automaton; `Engine.Step(node, ch)` is the `goto` transition; node count = `Engine.StateCount`;
  - `int[][] Outputs` — matched pattern ids per node (failure-link outputs included).

```csharp
var patterns = new List<int[]> { new[]{1,2,3}, new[]{2,3,4} };
var ac = AhoCorasickBuilder.Build(patterns, alphabet: 10, maxDepth: 2);

int state = 0;
foreach (int ch in inputStream)
{
    state = ac.Engine.Step(state, ch);
    foreach (int patternId in ac.Outputs[state])
        Console.WriteLine($"matched pattern #{patternId}");
}
```

> For IDS / streaming classification keep `maxDepth` small (jump tables are usually not needed there) to save memory.

---

## DefenseModels & MissionSpace

Static generators of ready-made discrete models for verification (defense / cybersecurity / infrastructure). All methods are safe on large `N` (no `stackalloc` inside loops).

| Method | Returns | Purpose |
|---|---|---|
| `int[][] RandDigraph(int n, int outDeg, int seed)` | graph | Random multi-successor graph (1..outDeg edges per node) |
| `(int[][] succ, bool[] kill, int[] layerStart) KillChain(int radars, int kp, int launchers, int missiles, int targets, int seed)` | kill chain | Layers Radar→CP→Launcher→Missile→Target; `kill` = target hit; `layerStart` = layer boundaries |
| `(int[][] succ, int critical, int[] layerStart, string[] names) Infrastructure(int seed)` | infrastructure | Substation→comms→radar→guidance→critical asset |
| `(int[][] succ, bool[] domainAdmin, int[] layerStart, string[] names) AttackGraph(int users, int ws, int servers, int seed)` | attack graph | User→Workstation→Server→High-Value→DomainAdmin + lateral movement |
| `MissionSpace MissionProduct(int W, int H, int F, int K, int seed)` | product space | Grid W×H × fuel 0..F × ammo 0..K |

### MissionSpace

| Member | Description |
|---|---|
| `int[][] Succ` | Transition graph of the product space |
| `bool[] MissionDone` | "mission accomplished" states (goal reached) |
| `int W, H, F, K` | Grid size, fuel and ammo limits |
| `int Encode(int loc, int fuel, int ammo)` | Encode a state from linear position |
| `int EncodeXY(int x, int y, int fuel, int ammo)` | Encode a state from coordinates |

```csharp
var mp  = DefenseModels.MissionProduct(W:32, H:32, F:64, K:8, seed:4);
var ra  = new ReachabilityAnalyzer(mp.Succ);
bool[] feasible = ra.ReverseReachable(mp.MissionDone);
int[]  minMoves = ra.ReverseDistance(mp.MissionDone);

int start = mp.EncodeXY(0, 0, fuel:50, ammo:3);
Console.WriteLine(feasible[start]
    ? $"mission FEASIBLE in {minMoves[start]} moves"
    : "mission INFEASIBLE with these resources");
```

---

## Reliability extension

Namespace `SymFSM.Reliability` adds a **weighted / provenance / temporal** layer on top of the structural core. Build a `ReliabilityGraph` from `WeightedEdge`s, then use `MMSymFsmAdapter` as a single entry point.

### WeightedEdge
```csharp
public sealed class WeightedEdge
{
    public int From, To;
    public double Reliability = 1.0;   // R ∈ [0,1]
    public double Consistency = 1.0;   // ∈ [0,1]
    public int Time;                   // edge travel time
    public int Observer = -1;          // source id
    public RelationType Type = RelationType.Cause;   // Cause/Support/Record/Contradict
    public bool IsContradiction;
}
```

### ReliabilityGraph
```csharp
ReliabilityGraph(int n, IEnumerable<WeightedEdge> edges)
```
Exposes `int[][] Succ`, `double[] NodeReliability`, `double[] NodeConsistency`, plus support/contradict neighbor lookups. It is directly compatible with all structural analyzers (`new ReachabilityAnalyzer(graph.Succ)`, etc.).

### MMSymFsmAdapter — one-stop entry point

| Property | Type | Highlights |
|---|---|---|
| `Reachability` | `WeightedReachabilityAnalyzer` | `ReachWithReliability`, `BestPathReliability` (max-min Dijkstra), `AveragePathReliability` (max-product), `ReachWithoutContradiction`, `CriticalObservers` |
| `Ctl` | `ReliabilityCtlModelChecker` | base CTL + threshold overloads: `AG(reliability, t)`, `AF(consistency, t)`, `EG(safety, t)`, `EU(p,q,t)` |
| `Counterfactual` | `CounterfactualAnalyzer` | `ReachWithout(a,b,observer)`, `ReachWithoutEdges`, `ReachWithoutNodes`, `CriticalObserversFor` |
| `Temporal` | `TemporalReachabilityAnalyzer` | `ReachWithinTime`, `EarliestArrival`, `EarliestArrivalDistances` (Dijkstra over `Time`) |
| `Scc` | `ConsistencyAwareSccAnalyzer` | `FindConsistentScc(t)`, `FindReliableScc(t)`, `FindReliableConsistentScc(ct, rt)` |
| `Provenance` | `ProvenanceReachabilityAnalyzer` | `GetPath(a,b)`, `PathObservers(a,b)` |

```csharp
var graph   = new ReliabilityGraph(n, edges);
var adapter = new MMSymFsmAdapter(graph);

bool r      = adapter.Reachability.ReachWithReliability(0, 3, minReliability: 0.8);
bool noContr= adapter.Reachability.ReachWithoutContradiction(0, 3);
bool[] safe = adapter.Ctl.AG(graph.NodeReliability, threshold: 0.9);
bool cf     = adapter.Counterfactual.ReachWithout(0, 3, observer: 2);
bool inTime = adapter.Temporal.ReachWithinTime(0, 3, maxTime: 25);
var scc     = adapter.Scc.FindConsistentScc(0.9);
var path    = adapter.Provenance.GetPath(0, 3);
```

> Note: the reliability layer uses dictionary-backed `edgesByFrom` builders and per-call graph rebuilds (e.g. counterfactual, `CriticalObservers`). These are convenient but **not** `O(log N)` — they are `O(V+E)` (or worse) **per query** and allocate. Use them for analysis, not hot loops.

---

## Choosing the right tool

| Task structure | Query | Class |
|---|---|---|
| Functional, need `Fᴺ` | Future | `SymFsmEngine.Jump` |
| Functional, cycles/regimes | Attractor | `SymFsmEngine.GetAttractor` |
| Functional, `Reach(A,B)` any pair | Reach/Distance | `FunctionalPairIndex` |
| Non-det., reach a bad/target set | Reach/Distance | `ReachabilityAnalyzer` |
| Non-det., recurrent classes / deadlocks | SCC | `SccAnalyzer` |
| Non-det., fixed set of destinations | Reach | `MultiTargetIndex` |
| Non-det., arbitrary pairs, many cycles | Reach | `SccCondensation` |
| Any, temporal properties | EF/AG/AF/EG/EU | `CtlModelChecker` |
| Multi-pattern search | classification | `AhoCorasickBuilder` |
| Common automata quickly | — | `SymFsmBuilder` factories |
| Ready-made defense models | — | `DefenseModels` |
| Weighted / temporal / provenance | — | `SymFSM.Reliability` |

---

## Applications

- **Regex / DFA engines** — run a DFA to enormous depth; check accept-state reachability (`SymFsmEngine.Jump` + `FunctionalPairIndex`).
- **IDS / IPS (Snort/Suricata-style)** — classify traffic against many signatures and test alert reachability (`AhoCorasickBuilder` + `ReachabilityAnalyzer`).
- **Network protocols (TCP/TLS/QUIC/HTTP2/MQTT/OPC-UA)** — "can we reach ERROR?", "is connection establishment guaranteed?" (`ReachabilityAnalyzer` + `CtlModelChecker.AF`).
- **Formal verification / model checking (Peterson, Bakery, Dining Philosophers)** — bad-state unreachability, deadlocks, invariants.
- **PLC / SCADA** — deadlock/livelock detection and hazard unreachability via attractor classification.
- **Binary analysis / CFG / compilers (LLVM, malware, exploits)** — reach payload/UB/RCE blocks, find dead code; `SccCondensation` for recursion/cycles.
- **Discrete simulation (Conway's Life, cellular automata)** — state at generation `t+N`, oscillator/period detection.
- **Workflow / BPM** — loops, dead ends, unreachable statuses; `AF(closed)`.
- **IAM / RBAC / Active Directory** — "can a user become Domain Admin?" (`DefenseModels.AttackGraph` + `ReachabilityAnalyzer`), arbitrary role→role via `SccCondensation`.
- **Smart contracts / blockchain (EVM)** — reentrancy/loss-of-funds reachability; `ApplyBlockᴺ` evolution via `Jump`.
- **Game AI / NPC FSM** — behavior after 10⁶ ticks for millions of NPCs (`JumpBatch`), behavioral-loop detection.
- **Robotics / warehouses** — collision reachability, joint lock, fleet deadlock (`ReachabilityAnalyzer` + `SccAnalyzer`).
- **UAV / drone swarms / air defense** — crash reachability, guaranteed landing, safe loiter (`CtlModelChecker.EF/AF/EG`).
- **Defense: kill chain / EW / air defense** — "can an effect at X lead to a target kill?", fault propagation (`DefenseModels.KillChain/Infrastructure`).
- **Resource-bounded missions — Reach(A,B,K)** — feasibility given fuel/ammo (`DefenseModels.MissionProduct`).
- **Sensors / target tracking (radar fusion)** — track-loss ratio, stable track regimes, TRACK↔LOST cycles.
- **Reachability-as-a-Service** — billions of queries on one index; mix Reach/Distance/Attractor/Future per request.
- **Databases / graphs (social, call graphs, bioinformatics)** — connectivity, protein→protein paths (`MultiTargetIndex` / `SccCondensation`).
- **Digital twins (smart grid, rail, factories)** — cascade-failure reachability and "no cascade" invariants.
- **Logistics routing** — deterministic next-hop delivery reachability (`FunctionalPairIndex`).

---

## Limitations & constraints

⚠️ **Read before using at scale — SymFSM cannot handle arbitrary sizes.**

### 1. State-count ceiling of ≈ 1,048,575 for attractor-based features
`AttractorInfo` packs `Representative` and `CycleLength` into **20 bits each** (mask `0xFFFFF`). The representative is a **state id** (the min element of the cycle). Therefore:

- **Any feature that relies on the attractor is only correct for `stateCount ≤ 2²⁰−1 = 1,048,575`.** This includes `GetAttractor`, `FunctionalPairIndex`, `RaasIndex`, and `Jump` when `nSteps > 2^maxDepth` (the fallback reads the packed cycle length).
- With more than ~1.05M states, `Representative`/`CycleLength` are silently truncated → **wrong reachability/attractor results, no exception thrown**.
- `CycleLength` likewise cannot exceed ~1.05M. `StepsToCycle` is 24-bit, capped at **16,777,215**.

> The documentation's `Random(4_000_000, …)` RaaS example exceeds this ceiling. For > 1M states you must widen the bit layout in `AttractorInfo` (and the engine's packing) before relying on attractors/`FunctionalPairIndex`. Plain `Jump` with `nSteps ≤ 2^maxDepth` and `Step`/`RunSequence` do **not** touch the attractor and remain valid at larger `N`.

### 2. `JumpBatch` ignores the attractor fallback
`JumpBatch` stops at `k > maxDepth` and does **not** apply the mod-cycle correction. If `nSteps > 2^maxDepth`, results are wrong. Keep `nSteps ≤ 2^maxDepth` or raise `maxDepth`. The scalar `Jump` is unaffected.

### 3. `maxDepth` range and memory
- `maxDepth` must be in **[1, 62]** (`BuildJumpTables` throws otherwise).
- Jump-table memory is `(maxDepth+1) · stateCount · 4` bytes **per symbol**. Example: 1M states, 1 symbol, `maxDepth=24` → ~100 MB; the same with `symbolCount=256` (e.g. Aho–Corasick over bytes) → ~25 GB. **Keep `maxDepth` small** (even `1`) when you only need reachability/attractors or streaming `Step`.

### 4. `BuildJumpTables` requires fully-specified transitions
Every transition for every symbol must be set (no `-1`), or `InvalidOperationException` is thrown per missing `(symbol, state)`.

### 5. `FunctionalPairIndex` / `RaasIndex` restrictions
- Functional graphs only (exactly one successor).
- They use **symbol 0** exclusively.
- They inherit the ≈1.05M state ceiling from `AttractorInfo`.

### 6. `int`-indexed state space
State ids are `int`, so the absolute hard ceiling of the non-attractor parts is `int.MaxValue` states, but array allocations (`_base`, jump tables, CSR, bitsets) will hit RAM limits far sooner. `MultiTargetIndex` memory is `K · ceil(N/64) · 8` bytes — large `K` × large `N` grows fast.

### 7. Reliability layer is not the fast path
`SymFSM.Reliability` analyzers (counterfactual, critical-observer, temporal) **rebuild graphs and dictionaries per query** (`O(V+E)` or more, with allocations). They are for offline analysis, not microsecond-scale serving.

### 8. Reverse-reachability targets are static per precompute
Each new `bad`/target set is a fresh `ReverseReachable` (`O(V+E)`). For frequently-changing targets prefer `MultiTargetIndex` (precompute the fixed set once).

---

## Memory & cost model

| Structure | Memory | Build | Query |
|---|---|---|---|
| `SymFsmEngine` jump tables (per symbol) | `(maxDepth+1) · N · 4` bytes | `O(maxDepth · N)` | `Jump` `O(log N)`, `Step` `O(1)` |
| Attractor metadata (per symbol) | `N · 8` bytes | included in build | `O(1)` |
| `FunctionalPairIndex` | `N · 12` bytes | `O(N)` | `O(log N)` |
| `ReachabilityAnalyzer` (CSR reverse edges) | `O(V + E)` | `O(V+E)` | `O(1)` after one `O(V+E)` pass |
| `MultiTargetIndex` | `K · ceil(N/64) · 8` bytes | `O(K·(V+E))` | `O(1)` |
| `SccAnalyzer` / `SccCondensation` | `O(V + E)` | `O(V+E)` | `Reach` `O(comp + dagEdges)` |
| `CtlModelChecker` | `O(V + E)` | `O(V+E)` per operator | — |

**Rules of thumb**
1. `maxDepth` is the master memory dial — use `1` when you only need reachability/attractors.
2. Precompute `ReverseReachable`/`EF`/`AG` once, then answer in `O(1)`.
3. Stay under ~1.05M states for any attractor-dependent feature, or widen `AttractorInfo` first.
4. Prefer `SetTransitionTable` over per-element `AddTransition` for bulk loading.

---

## Used in production

SymFSM powers [SymSentinel](https://principium.pro/ru/symsentinel/) — a local antivirus and attack analyzer for Windows — where the library delivers high analysis speed through precomputed reachability indexes.

---

## Also used in SymFSM — Computable Thinking

SymFSM also powers [SymFSM](https://principium.pro/ru/symfsm-2/), a Windows application that adds structured reasoning to LLMs. Instead of generating an answer immediately, it builds a cognitive map of the task, runs multiple thinking strategies, checks logical connectivity and goal reachability using SymFSM's automata and reachability indexes, repairs broken reasoning paths, and only then lets the LLM produce the final answer — improving GPQA Main accuracy from 62.95% to 77.90% in the published benchmark.
