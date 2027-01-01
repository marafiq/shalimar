# Compiler performance measurements

For page rendering, see the [runtime harness](Shalimar.Runtime.Benchmarks/README.md)
and [controlled allocation/timing comparison](Shalimar.Runtime.Benchmarks/COMPARISON.md).

Build once, then measure serially without concurrent tests or builds:

```sh
dotnet build benchmarks/Shalimar.Compiler.Benchmarks -c Release
dotnet benchmarks/Shalimar.Compiler.Benchmarks/bin/Release/net10.0/Shalimar.Compiler.Benchmarks.dll 500 grouped 15 > grouped-500.json
dotnet benchmarks/Shalimar.Compiler.Benchmarks/bin/Release/net10.0/Shalimar.Compiler.Benchmarks.dll 500 flat 15 > flat-500.json
```

Arguments: route count, `flat` or `grouped`, measured samples (default 15), and
`cold` or `warm` (default warm). Use 10, 100 and 500 routes to check scaling. A
`cold` invocation measures one process/JIT-cold run; repeat in separate processes.
Filesystem caches are not cleared. The program emits raw JSON observations, not
an unqualified speed score. Record the commit, SDK, OS, CPU quota and memory limit
with results. Compare medians and observed ranges; these small samples do not
establish population tail latency or hardware-independent SLAs.

The fixture matches the original independent review: each route has six-field
props, a closed generic page of five-field item records, shared address and
recursive tree types, collections, dictionaries and nullable elements. Flat
routes use separate endpoint files. Grouped routes share one local `MapGroup` in
one method. Both have `3N+2` reachable named declarations.

Metadata loading, parsing/compilation creation, initial semantic binding,
generation and generated-C# validation are timed separately. Warm fresh-driver
runs reuse a prebound compilation. Edit runs retain the preceding generator
driver and every unchanged syntax tree, replace one tree, then measure generation.
Replacement parsing is outside timing; semantic binding demanded by the generator
is inside. Edits change an unrelated getter, a DTO field or a route literal. Three
full-run and two edit warmups precede measurements. True no-op runs reuse the exact
same compilation. Initial and final edited generated C# are compiler-checked;
every measured result must have no generator errors and all five artifacts.

Allocation deltas use `GC.GetTotalAllocatedBytes(true)` across threads. They include
harness/driver work and measure allocated bytes, not retained memory or peak RSS.
No GC/JIT tuning or forced collection is applied. Whole `dotnet build` latency,
MSBuild freshness hashing, TypeScript compilation, HTTP execution and serializer
performance are outside this benchmark.

CI protects structural performance with retained-driver cache tests and route
index candidate-count tests. Timing thresholds belong on a controlled performance
runner; shared-host timings must not become flaky unit-test assertions.
