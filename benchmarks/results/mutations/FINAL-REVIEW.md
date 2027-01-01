# Independent mutation performance and quality verdict

Final production source: **d4b8645c0dd06853acdd113656d17fd68abb4940**. Baseline: **4acfdec**. Only benchmark/evidence files were changed by this judge.

## Separate verdicts

- **Speed — PASS for the measured improvement and supported workload.** All three paired pipeline medians improve at each size; warm pipeline allocation falls 41% at 1 KiB and 61% at 32/256 KiB. The final compiler retains cheap no-op/unrelated-edit reuse without a new material allocation/scaling regression in the changed grouped path. This is not an HTTP SLA or a claim of universal speed.
- **Maintainability — PASS within the documented design.** The schema is immutable/shared, traversal state is local to each call, and cached property indexes shift repeated work out of the request path. Lazy JSON Pointer formatting and the 64-field bitmap have explicit fallback behavior. The internal already-parsed entry point is narrowly justified by strict JSON parsing; public Validate retains duplicate checking. Keep that invariant and its regressions intact.
- **Code quality — PASS within this review scope.** No additional blocking issue was found in the final diff. The explicit POST guard and bounded semantic convention/result-flow checks tighten the contract rather than bypass it. Final Release harness builds, response/schema validation, and generated-C# checks pass. Root reports the clean canonical run on this exact production source passed 397 .NET unit tests, 86 TypeScript tests and 23 production-browser tests; those full suites were not independently rerun by this performance judge.

No further mandatory performance rewrite is recommended before shipping the documented surface. Remaining request buffering/parsing and whole-contract compiler regeneration are real costs to track, not hidden wins.

## Runtime evidence

Three serial alternating process pairs: baseline1/optimized1, baseline2/optimized2, baseline3/optimized3. Each process runs 15 batches of 100 operations per case after 100 warmups. Each size contains real nested lines/addresses/tags: 1/32/256 KiB corresponds to 5/208/1669 lines and 61/2294/18365 JSON nodes. Responses are compact (155/157/158 bytes).

The controls use the fixed public input serializer profile and equivalent result JSON. The security-aware control also validates genuine antiforgery tokens. Setup/scopes/streams are consistent for the pipeline controls. The actual mutation endpoint includes generated structural validation, protocol/version checks and result execution; controls do not claim identical validation guarantees.

Pooled columns below summarize 45 **per-operation batch means** per revision. Min–max are observed batch-mean ranges, not request percentiles. Allocations are process-wide allocated bytes, not retained memory.

| Body | Case | Baseline µs/op median [range] | Final µs/op median [range] | Allocated bytes/op baseline→final | Allocation reduction |
|---|---|---:|---:|---:|---:|
| 1 KiB | mutation_pipeline | 475.1 [239.4–3141.7] | 276.0 [173.6–3531.9] | 30,536→17,880 | 41.4% |
| 1 KiB | aspnet_fixed_json | 79.0 [32.6–308.7] | 61.2 [31.4–266.3] | 10,152→10,152 | 0.0% |
| 1 KiB | aspnet_fixed_json_with_antiforgery | 210.0 [113.7–3064.0] | 163.3 [108.0–396.6] | 13,648→13,648 | 0.0% |
| 1 KiB | schema_only_preparsed | 69.3 [28.0–281.7] | 22.0 [14.6–61.0] | 14,848→2,192 | 85.2% |
| 1 KiB | deserialize_only | 42.9 [18.1–336.3] | 29.2 [17.7–78.7] | 5,784→5,784 | 0.0% |
| 1 KiB | serialize_result_only | 3.3 [2.1–47.8] | 2.7 [1.7–66.2] | 848→848 | 0.0% |
| 32 KiB | mutation_pipeline | 1343.9 [715.0–4866.7] | 802.6 [476.0–4012.3] | 801,163→313,437 | 60.9% |
| 32 KiB | aspnet_fixed_json | 448.7 [264.9–3266.1] | 544.0 [238.1–1774.3] | 184,770→184,783 | -0.0% |
| 32 KiB | aspnet_fixed_json_with_antiforgery | 579.5 [316.7–2425.4] | 554.1 [261.7–1849.5] | 188,271→188,271 | 0.0% |
| 32 KiB | schema_only_preparsed | 583.8 [368.4–2427.3] | 145.0 [89.2–2347.9] | 562,984→75,272 | 86.6% |
| 32 KiB | deserialize_only | 372.3 [210.8–1371.5] | 376.0 [209.4–884.8] | 180,136→180,136 | 0.0% |
| 32 KiB | serialize_result_only | 0.9 [0.7–12.9] | 1.0 [0.7–5.4] | 848→848 | 0.0% |
| 256 KiB | mutation_pipeline | 9273.7 [7455.9–13586.1] | 6061.4 [4842.0–7568.9] | 6,543,927→2,554,937 | 61.0% |
| 256 KiB | aspnet_fixed_json | 2921.2 [2169.0–10851.4] | 2709.1 [1956.2–3813.2] | 1,442,354→1,442,354 | 0.0% |
| 256 KiB | aspnet_fixed_json_with_antiforgery | 3027.3 [2476.0–6894.3] | 2938.9 [2134.7–4731.4] | 1,445,882→1,445,882 | 0.0% |
| 256 KiB | schema_only_preparsed | 3774.4 [3022.4–6630.0] | 1018.9 [780.7–1403.8] | 4,590,435→601,232 | 86.9% |
| 256 KiB | deserialize_only | 2639.6 [2123.3–4566.6] | 2495.3 [1773.7–4806.8] | 1,436,120→1,436,120 | 0.0% |
| 256 KiB | serialize_result_only | 0.9 [0.7–10.6] | 0.8 [0.7–12.5] | 848→848 | 0.0% |

At 256 KiB, pipeline median time falls **9.27→6.06 ms** and allocation **6.54→2.55 MB/op**. Public schema-only validation falls **3.77→1.02 ms** and **4.59→0.60 MB/op**. The strict ASP.NET+CSRF control stays near **3.03→2.94 ms** and **1.45 MB/op**. Thus the original schema-allocation bottleneck was materially reduced, with a stable large-body control supporting a real timing improvement. The final pipeline still costs about twice that control median and allocates about 1.11 MB more; stronger validation and buffering are not free.

All three paired pipeline medians improve at each size: 1 KiB by 25–40%, 32 KiB by 24–49%, and 256 KiB by 26–40%. Small-case controls fluctuate, so do not attribute every timing difference solely to this patch. Raw per-process medians and paired deltas are retained in runtime-comparison-summary.json.

Public schema-only runs use pre-parsed JSON and public duplicate checking. The full pipeline uses the internal strict-parsed entry point; these are deliberately distinguished. Cold catalog/index construction, retained-memory costs, concurrent load, HTTP routing/authorization/transport, malformed-input latency, and more varied DTO shapes are outside these measurements. Cached indexes add startup/retained state; reduced warm allocation does not prove reduced peak RSS.

## Compiler confirmation

The full 10/100/500 flat/grouped matrix remains explicitly **4acfdec baseline evidence** in compiler-baseline-report.md. Final named-convention/cache/result-flow changes affect the grouped analysis path, so the final-source 500-grouped workload was repeated with 15 samples. Generated artifact sizes are identical to baseline (2,146,092 total characters); generated C# passes before and after every edit family.

| Stage | Baseline ms median [range] | Final ms median [range] | Allocated bytes baseline→final |
|---|---:|---:|---:|
| fresh_driver_prebound_warm | 562.229 [413.007–1584.611] | 520.902 [428.753–2111.534] | 99,105,248→99,317,672 |
| retained_noop | 0.016 [0.011–3.472] | 0.015 [0.012–22.158] | 6,712→6,712 |
| unrelated_edit | 0.133 [0.111–0.947] | 0.126 [0.105–0.286] | 16,008→16,008 |
| request_dto_edit | 1274.410 [930.197–1674.975] | 1164.479 [921.775–1744.526] | 141,732,144→141,744,576 |
| response_dto_edit | 1234.498 [909.011–1698.693] | 1227.724 [915.064–1772.679] | 140,797,888→140,494,840 |
| route_edit | 1430.764 [1141.313–2062.722] | 1543.729 [901.477–2168.683] | 142,882,264→143,010,328 |

Final 500-grouped fresh generation is about **521 ms/99.3 MB**. Contract edits remain **1.16–1.54 s/~140–143 MB**, consistent with documented whole-set regeneration. Retained no-op median is **0.015 ms/6.7 KB**; unrelated edit **0.126 ms/16.0 KB**. A no-op outlier reached 22 ms, reinforcing that medians are not tail-latency promises. No material new allocation cliff is visible. The route-edit median moves upward amid overlapping ranges; one nonpaired compiler repeat does not establish an isolated regression or speedup.

The baseline allocation matrix grows approximately linearly over these fixture sizes. Finer DTO dependency tracking could reduce large-project edit cost later, but a broad compiler rewrite is not supported by these results. Preserve the tested reuse and cross-file invalidation correctness.

## Identity, environment and reproducibility

- .NET 10.0.1 / SDK 10.0.101, Debian 13 x64, AMD EPYC 9V74; four available CPUs and cgroup cpu.max `400000 100000`; 16 GiB cgroup memory limit. Workstation GC; runtime tiering defaults, no tuning or forced GC.
- The coordinated window had no repository builds/tests except the initial serial harness builds and validation, which finished before timing. Shared-host scheduling/GC noise remains visible in ranges.
- Baseline binaries were preserved before rebuilding. Baseline source/assembly identities remain in runtime-baseline.json and its raw pair files; optimized identities appear in each optimized pair and final compiler JSON. Harness C# source did not change between revisions.
- Final source digests were checked after measurement: final-source-check.txt contains successful matches. final-source.diff is empty. All raw observations, environment, binary hashes, validation results and final build logs are retained in this directory.
- Runtime raw files: runtime-{baseline,optimized}-pair{1,2,3}.json; aggregate: runtime-comparison-summary.json. Compiler raw matrix: compiler-{flat,grouped}-{10,100,500}.json; final confirmation: compiler-final-grouped-500.json; aggregates: compiler-summary.json and compiler-final-comparison.json.
- Reproduction commands are in the two benchmark READMEs. Warm runtime uses `warm 15 100`; final compiler uses `500 grouped 15 warm`. Full baseline matrix is not silently relabeled as final-source evidence.
