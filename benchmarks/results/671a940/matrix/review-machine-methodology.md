# Final independent benchmark — 671a940

Frozen target: `/workspace/scratch/judge-excellence-final`, commit 671a940. Baseline: e33ef83 raw data in `/workspace/scratch/judge-bench`. Intervening 7258bdd data are excluded from final acceptance; its overlapping 500-flat run is separately quarantined.

Reproduce sequentially, without concurrent builds/tests:
```sh
export PATH="$HOME/.dotnet:$HOME/.bun/bin:$HOME/.pwsh:$PATH"
cd /workspace/scratch/judge-excellence-final
dotnet build benchmarks/Shalimar.Compiler.Benchmarks -c Release
python /workspace/scratch/judge-final-bench/run.py
python /workspace/scratch/judge-final-bench/summarize.py
```
The runner skips existing results. Six cases: 10/100/500 routes, flat/shared-group; three distinct cold processes each and one warm process with 15 samples/category and 20 retained no-op samples. A PAUSE file stops at completed measurement boundaries. Summary.json records medians/ranges, allocations and before/after ratios. No population p95 claims.

Committed benchmark source and `benchmarks/README.md` define exact boundaries. Fixtures match baseline source character counts, use 318 metadata references, retain unchanged syntax trees/drivers, and contain 3N+2 named/constructed DTO declarations. Minimal handlers measure declaration compilation, not HTTP/serialization performance. Output-length comparison is a consistency check, not proof of semantics.

Cold means fresh process/JIT, not disk caches. Metadata references, parse/compilation creation, initial binding, generator and generated-C# validation are separate. Warm full runs reuse prebound compilation but create fresh drivers; three warmups precede 15 measurements. Edits exclude replacement parsing but include generator-demanded semantic work, with two warmups. Allocations use GC.GetTotalAllocatedBytes(true), include managed harness/driver work, and are not retained memory/RSS. No forced GC/JIT tuning.

Instrumentation differs slightly from baseline: Run retrieves GetRunResult once instead of repeatedly and validates final edited C# outside timed categories. This may affect tiny overhead/subsequent GC/JIT state; it cannot explain removed multi-second semantic work. Runs share the configured virtual environment but are not a randomized controlled experiment. Tiered JIT/scheduling produce variation; report ranges and do not claim every operation improved. Original 500-grouped warm baseline had only two observations/category; compare them with final n15 explicitly.

Environment/revision are in environment.json. Accepted final cases run serially after canonical verification, with other agents idle. No judge source edits or repeat of unchanged MSBuild hashing timings. Current build-lifecycle coverage comes from the canonical process tests.
