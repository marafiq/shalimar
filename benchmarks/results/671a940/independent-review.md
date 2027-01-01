# Independent final compiler verdict

Reviewed and benchmarked **671a940**, compared with **e33ef83**, in a clean detached checkout. The judge made no source edits. Interim 7258bdd results and the CPU-overlapped run are excluded.

**Acceptance: all three review areas meet the review gates for the documented compiler profile. No concrete outstanding acceptance blocker was found.**

| Area | Independent verdict |
|---|---|
| Speed | Accepted. Excellent cached-edit responsiveness and substantially improved scaling on the measured 10–500-route workloads. Full contract edits still require meaningful compiler work. |
| Maintainability | Accepted as excellent for the current scope: focused phases, per-compilation caches, explicit wire semantics, clear extension rules and differential regression tests. |
| Engineering quality | High quality and accepted within the published response-JSON/static-route surface. Correctness-driven failure handling, adversarial cache regressions and real interoperability/build/browser tests support this judgment. |

## Measurements

Release; .NET SDK 10.0.101/runtime 10.0.1; Roslyn 4.12.0; Debian 13 x86_64; virtual AMD EPYC 9V74, 5 visible CPUs, 4-core cgroup quota, 16 GiB limit. Default console GC/tiered JIT, no forced collections. All final measurements ran serially after verification with other agents idle. Time ranges show scheduling/JIT variation; no population-p95 claim is made.

The same six fixtures contain 6-field props and 5-field items per route, distinct Page<ItemN> constructions, shared Address and recursive Tree, collections/dictionaries, nullable values and Guid/date-time fields: 3N+2 reachable named declarations. Flat cases have one endpoint file per route; grouped cases share a local MapGroup in one method. Source character counts, 318 references and generated file lengths match the original baseline. All sampled runs have no generator errors and five artifacts; input and final generated C# diagnostics are checked.

**Warm timings, milliseconds:** median [observed min–max], 15 samples per full/edit category, 20 no-ops. Three full-run and two edit warmups. Fresh drivers reuse a prebound compilation. Retained edits replace one syntax tree and keep the previous driver/all unchanged trees; replacement parsing is excluded, generator-demanded semantic work is included.

| Shape/routes | Full generation | No-op | Unrelated body edit | DTO edit | Route edit |
|---|---:|---:|---:|---:|---:|
| flat 10 | 27.052 [18.650–114.907] | 0.024 [0.018–4.087] | 0.207 [0.154–0.815] | 60.158 [30.459–95.177] | 53.711 [32.715–63.862] |
| flat 100 | 247.120 [108.985–649.227] | 0.017 [0.014–3.099] | 0.118 [0.102–0.328] | 260.098 [138.649–527.163] | 156.827 [109.167–399.046] |
| flat 500 | 588.004 [258.178–1579.805] | 0.015 [0.011–3.326] | 0.121 [0.102–0.433] | 819.848 [538.251–1115.837] | 760.841 [503.839–1086.350] |
| grouped 10 | 24.158 [18.521–81.254] | 0.028 [0.019–17.984] | 0.192 [0.141–1.110] | 76.529 [38.614–182.583] | 74.497 [57.222–161.165] |
| grouped 100 | 265.292 [177.935–413.862] | 0.020 [0.016–4.352] | 0.157 [0.109–0.631] | 247.562 [158.370–466.919] | 190.981 [113.630–372.497] |
| grouped 500 | 447.124 [237.920–1514.771] | 0.029 [0.023–8.069] | 0.107 [0.088–0.390] | 710.300 [495.395–1213.173] | 616.622 [403.020–928.938] |

**Managed allocated MB per operation:** median, decimal MB; allocation deltas include driver/harness work and are not retained memory or RSS.

| Shape/routes | Full | No-op | Unrelated | DTO | Route | Generated characters |
|---|---:|---:|---:|---:|---:|---:|
| flat 10 | 1.266 | 0.006 | 0.016 | 2.090 | 1.981 | 18,083 |
| flat 100 | 11.772 | 0.006 | 0.018 | 18.421 | 17.053 | 172,163 |
| flat 500 | 55.489 | 0.006 | 0.027 | 88.050 | 85.280 | 862,963 |
| grouped 10 | 1.231 | 0.006 | 0.015 | 2.037 | 1.951 | 18,873 |
| grouped 100 | 10.981 | 0.006 | 0.015 | 17.095 | 16.595 | 180,063 |
| grouped 500 | 51.583 | 0.006 | 0.015 | 83.552 | 81.765 | 902,463 |

Generated size covers five C# sources including four TypeScript transport wrappers. Minimal handlers measure contract declaration compilation, not HTTP serving or runtime serialization.

**Original baseline comparison:** before→after warm medians in milliseconds. The original 500-grouped baseline had only two observations, so those individual values are shown instead of treating it as a reliable baseline percentile.

| Shape/routes | Full before→after | Unrelated before→after | DTO before→after | Route before→after |
|---|---:|---:|---:|---:|
| flat 10 | 54.54→27.05 | 107.87→0.21 | 53.47→60.16 | 38.88→53.71 |
| flat 100 | 200.71→247.12 | 323.70→0.12 | 193.03→260.10 | 155.77→156.83 |
| flat 500 | 469.35→588.00 | 706.58→0.12 | 827.87→819.85 | 764.35→760.84 |
| grouped 10 | 163.59→24.16 | 83.41→0.19 | 42.02→76.53 | 33.78→74.50 |
| grouped 100 | 438.86→265.29 | 466.75→0.16 | 465.61→247.56 | 383.78→190.98 |
| grouped 500 | 7628.61/9215.89 (n=2)→447.12 | 7425.88/7611.65 (n=2)→0.11 | 8775.08/8825.72 (n=2)→710.30 | 8782.93/8892.76 (n=2)→616.62 |

The prior multi-second shared-group bottleneck and wholesale work on unrelated body edits are removed. Not every small/relevant-edit median improved; some observed medians were higher. Those results remain visible and motivated the controlled comparison below. The strong conclusion rests on removed algorithmic work, consistently reduced allocations and the large-case difference, not selective fastest samples.

**Cold-process phase separation, milliseconds:** median [min–max], three independent processes per final case. Cold means process/JIT cold, not cleared filesystem caches. Initial semantic binding and output validation are outside generator timing.

| Shape/routes | Metadata refs | Parse/create | Initial binding | First generator | Output validation |
|---|---:|---:|---:|---:|---:|
| flat 10 | 88.481 [72.517–96.569] | 150.021 [130.213–175.345] | 2523.083 [2431.717–3816.523] | 331.092 [219.310–384.647] | 420.793 [419.260–445.291] |
| flat 100 | 109.718 [67.527–128.997] | 253.278 [187.663–260.039] | 2342.927 [2269.562–4098.533] | 907.369 [571.559–940.913] | 1299.179 [1230.777–1646.076] |
| flat 500 | 93.457 [89.979–114.901] | 446.730 [248.475–487.096] | 4471.286 [4145.812–4631.033] | 2139.186 [2002.777–3260.943] | 3596.215 [2900.037–3967.842] |
| grouped 10 | 91.906 [90.959–121.367] | 141.703 [121.349–163.400] | 1865.165 [1569.956–1906.652] | 262.929 [175.727–270.905] | 361.451 [317.860–401.263] |
| grouped 100 | 92.406 [92.014–215.220] | 153.470 [141.153–174.573] | 2139.317 [1645.726–2835.877] | 399.847 [355.311–635.914] | 1277.051 [1273.343–1451.665] |
| grouped 500 | 98.634 [82.886–411.655] | 326.875 [218.441–363.046] | 4497.548 [3845.633–5146.251] | 2068.006 [1783.751–2702.300] | 5524.482 [5288.891–5829.050] |

The original 500-grouped first-generator observations were 11.31 and 17.53 seconds; current cold timing is shown above with binding separately accounted for. These are generator-path timings, not total build times. The committed harness retrieves GetRunResult once instead of repeatedly and checks final edited C# outside timing; tiny overhead and later GC/JIT state therefore differ slightly from the original harness. Before/after runs share environment configuration but are not a randomized controlled experiment.

## Controlled flat-500 regression check

The same scratch full-only executable ran both generator versions in separate copied output directories. Every file, including Runtime, was byte-identical except the generator DLL; Runtime source was unchanged. Setup, initial binding/validation, three warmups and 15 measured fresh-driver runs were preserved. This isolates the questioned full-generation metric without repeating edit categories.

| Default-runtime order | Revision | p50 [min–max], ms | Allocated MB |
|---|---|---:|---:|
| 1 | e33ef83 | 285.82 [224.24–1897.30] | 105.73 |
| 2 | 671a940 | 588.64 [270.94–1119.31] | 58.70 |
| 3 | 671a940 | 315.78 [210.14–954.25] | 55.39 |
| 4 | e33ef83 | 517.39 [222.92–1035.72] | 107.49 |

The old/new pair and reverse pair changed ordering; samples also descended markedly within processes. One additional, explicitly separate optimized-JIT control used `DOTNET_TieredCompilation=0`, with all other files/settings identical and 15 observations per revision:

| Revision | p50 [min–max], ms | Allocated MB |
|---|---:|---:|
| e33ef83 | 398.26 [357.61–659.48] | 107.54 |
| 671a940 | 424.57 [294.50–644.17] | 58.86 |

That control's new median was 6.6% higher, with broadly overlapping ranges and about 45% fewer allocated bytes. It does not replace or normalize the default-runtime matrix. These bounded measurements do not establish a consistent 25% algorithm slowdown or prove exact parity. A single tracked-step probe with tiering disabled attributed 27.6 ms to input projection and 499.1 ms to semantic contract compilation out of 540.1 ms for the driver. Projection therefore has a real full-run cost, about 5% in that probe, that buys the cached-edit behavior. I accept this documented tradeoff; possible modest full-run overhead remains visible, and no numerical user SLA is assumed. Raw paired samples, copied-file verification and probe source/data are in `/workspace/scratch/judge-flat-control/`.

## Engineering review

The demonstrated weaknesses have been addressed directly:

- `ContractInput` compares declarations/registration scopes, compiler/parse options, reference identity and paths (`ContractInput.cs:23-63`). It retains captured local functions, preserves malformed syntax in full and tracks directives relative to retained tokens (`:74-147`). Weak tree keys avoid a global symbol cache. Relevant declaration changes still deliberately rebuild all contracts.
- Cached files and diagnostics follow separate publication paths. Replaced primary/additional diagnostic trees trigger analysis against the current compilation (`ShalimarGenerator.cs:24-50`). Differential tests compare fresh/retained output, current tree identities, spans and mapped #line positions.
- Receiver analysis is shared within one compilation (`RouteCompilationSession.cs:8-26`, `RouteContractCompiler.cs:64-106`, `:165-216`). The segment trie prunes disjoint route pairs; exact intersection/precedence checks remain authoritative (`RouteConflictIndex.cs:22-107`). Inputs with quadratically many genuine conflicts can still require quadratic work.
- Explicit wire nodes replace string-based manipulation of nullable/collection/union types, with separate TypeScript emission (`WireType.cs:4-39`, `TypeScriptWireEmitter.cs:8-48`). Classification caches are local and preserve nullable generic distinctions. This is a purpose-built wire model, not a universal TypeScript AST.
- Route analysis/emission are separated; parameter kind/type/client validation metadata is centralized (`RouteParameterRules.cs:4-30`). Language-specific validation remains explicit and parity-tested. Cancellation reaches semantic queries and long traversal/index/emission loops without being converted into successful partial output.
- README/CLAUDE/support documentation now distinguish delivered contracts from roadmap features. `docs/compiler-architecture.md` explains cache ownership, invalidation, support and extension rules. The compiler grew from 957 to 1,474 lines across focused files; the extra structure makes responsibilities and invariants clearer.

Adversarial review exposed captured-local-function and stationary-directive invalidation errors before acceptance. Both are fixed in 671a940 and protected by regressions. Coverage now includes 40 incremental cases, a 148-shape route corpus checked against exhaustive conflict detection in multiple orders, candidate-count tests, replaced metadata/aliases, current diagnostic mapping and cancellation recovery. These protect the new mechanisms rather than relying only on snapshots.

Validation: the judge independently built the benchmark/dependencies in Release with zero warnings/errors and ran all reported compiler-validated fixtures. The inspected final canonical verifier log records 230 passing unit cases (193 generator, 11 MSBuild tasks, 6 runtime, 7 analyzer, 13 Vite) and 6 browser cases, with fresh NuGet/template, .NET/Vite/strict-TypeScript integration. The implementation agent ran that workflow before benchmarking; the judge inspected its log and did not rerun it concurrently. Passing tests support the bounded verdict, not a proof of universal correctness.

## Limits and remaining work

- Incrementality is conservative, not per-DTO dependency tracking. Registration-scope, declaration, reference and directive edits may rebuild all contracts; cached errors can require full diagnostic refresh. Body placement and project size affect edit cost.
- Real contract edits still allocate tens of MB at 500 routes. Cold semantic binding and overall dotnet/MSBuild startup remain material. Fast cached generation does not make every full build instantaneous.
- No exhaustive guarantee covers every CLR serializer, route customization, language version, IDE workspace or OS. Custom global serializer profiles, unsupported converters/routes and nested runtime validation remain outside the documented contract. No production-traffic or long-duration IDE-soak certification is claimed.
- Publication is not a transaction across arbitrary filesystem failures. The existing fail-closed build-freshness contract remains; unchanged MSBuild implementations passed current process regressions. Fingerprint timings were not repeated.
- Future extensions must preserve differential cache and real serializer/router tests. Broader model combinations or new source dependencies need new tests. Cancellation propagation was reviewed/tested, but no numerical cancellation-latency claim is made.

No concrete outstanding blocker was found against the supported compiler surface and review gates after the corrected freeze. Acceptance does not extend to the entire framework roadmap or imply universal excellence. Confidence is high in the removed invalidation/scaling mechanisms and measured fixture results, moderate in portable timings and broad maintainability judgments.

## Reproducibility and scope

Final raw observations, summary.json, environment.json and methodology: `/workspace/scratch/judge-final-bench/`. Frozen benchmark source: `/workspace/scratch/judge-excellence-final/benchmarks/Shalimar.Compiler.Benchmarks/`; commands in the artifact README and committed `benchmarks/README.md`. Original baseline: `/workspace/scratch/judge-bench/`. Canonical verification log: `/workspace/scratch/compiler-excellence-verify-final.log`. Source citations above are under `src/Shalimar.SourceGenerator/` at 671a940.

Acceptance covers the documented compiler contract and tested scale. It is an independent engineering judgment with the stated measurements and limitations, not a guarantee for every application, host or future extension.

- [Primary summary JSON](/workspace/scratch/judge-final-bench/summary.json) and [methodology/raw-data index](/workspace/scratch/judge-final-bench/README.md)
- [Default paired controls](/workspace/scratch/judge-flat-control/summary.json), [optimized-JIT control](/workspace/scratch/judge-flat-control/no-tiering-summary.json), [phase probe](/workspace/scratch/judge-flat-control/phase-probe.json), and [copied-file verification](/workspace/scratch/judge-flat-control/copy-verification.json)
- [Final canonical verifier log](/workspace/scratch/compiler-excellence-verify-final.log)
