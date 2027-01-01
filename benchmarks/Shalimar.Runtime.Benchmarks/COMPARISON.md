# Controlled runtime allocation and timing comparison

**Verdict:** the optimization substantially reduces warm allocated bytes for medium/large pages. Large HTML timing improves consistently in these three process pairs. Timing evidence does not support a blanket speedup: 1 KiB pooled medians are slightly worse, large JSON regresses in one pair, and the unchanged STJ comparator varies substantially.

## Method and identity

- Baseline source: `5346df6`; optimized source: `423071d33f55bdca8d376fcdfed2de83f10f7ea6` (pooled UTF-8 envelope buffering and split HTML output).
- Preserved the complete baseline binary directory before rebuilding. Baseline runtime and benchmark SHA-256 exactly match the original raw result; all archived baseline runtime source hashes match commit 5346df6. No baseline reconstruction was needed.
- Identical benchmark source/csproj; rebuilt optimized Release binary. Each copied revision passed validation before timing. Output sizes and protocol checks match at all sizes; warm rendering still works after manifest deletion.
- Run order: baseline 1, optimized 1, baseline 2, optimized 2, baseline 3, optimized 3. Each is a separate process running `warm 15 100`: 100 warmups per case, 15 batches of 100 operations, rotating case order within payload size. Coordinated serial quiet window; no repository builds/tests during timing.
- These are server-only result execution and allocation measurements, not HTTP latency/throughput. Startup suite was not repeated because the startup algorithm did not change.

## Paired evidence

Timing columns pool 45 batch means per revision (15 in each of 3 processes); ranges are observed batch-mean min–max, **not per-request percentiles**. Allocation values are medians across those 45 batches.

| Props | Case | Baseline µs/op median [range] | Optimized µs/op median [range] | Alloc B/op baseline→optimized | Reduction |
|---|---|---:|---:|---:|---:|
| 1 KiB | json | 18.5 [9.3–68.4] | 20.6 [10.0–78.7] | 5,968→5,136 | 13.9% |
| 32 KiB | json | 99.5 [46.1–2553.1] | 60.5 [28.7–1917.3] | 135,448→37,256 | 72.5% |
| 256 KiB | json | 631.4 [291.5–2803.6] | 413.8 [208.4–2138.9] | 1,053,491→266,769 | 74.7% |
| 1 KiB | html | 24.2 [11.9–180.1] | 28.3 [12.6–62.4] | 13,360→11,152 | 16.5% |
| 32 KiB | html | 193.2 [92.7–422.5] | 77.6 [44.0–996.5] | 364,520→107,312 | 70.6% |
| 256 KiB | html | 2155.8 [1334.1–6610.0] | 1052.5 [405.1–3194.2] | 2,896,236→795,736 | 72.5% |
| 1 KiB | STJ comparator | 3.9 [2.9–52.3] | 3.9 [2.9–27.2] | 1,880→1,880 | 0.0% |
| 32 KiB | STJ comparator | 56.8 [23.8–252.2] | 52.5 [25.1–2970.3] | 99,616→99,616 | 0.0% |
| 256 KiB | STJ comparator | 516.5 [164.8–2665.6] | 812.6 [336.5–4932.3] | 788,166→787,986 | 0.0% |

Three process medians are retained rather than hidden behind the pooled median:

| Props | Case | Baseline process medians µs/op | Optimized process medians µs/op | Paired time reductions |
|---|---|---|---|---|
| 1 KiB | page_json_server_only | 29.6, 18.0, 14.1 | 18.4, 33.4, 16.2 | 38.0, -85.6, -14.8% |
| 32 KiB | page_json_server_only | 77.2, 75.0, 130.0 | 46.6, 114.6, 51.8 | 39.6, -52.8, 60.2% |
| 256 KiB | page_json_server_only | 544.6, 978.5, 535.6 | 660.0, 358.0, 361.6 | -21.2, 63.4, 32.5% |
| 1 KiB | page_html_server_only | 58.4, 36.2, 17.3 | 24.5, 41.8, 18.8 | 58.1, -15.6, -8.5% |
| 32 KiB | page_html_server_only | 157.1, 176.1, 293.3 | 69.7, 161.7, 71.0 | 55.6, 8.2, 75.8% |
| 256 KiB | page_html_server_only | 2316.8, 3027.1, 1996.1 | 1232.0, 964.7, 951.6 | 46.8, 68.1, 52.3% |
| 1 KiB | direct_stj_envelope_to_stream | 8.8, 4.2, 3.6 | 3.9, 4.0, 3.6 | 55.5, 3.9, 0.9% |
| 32 KiB | direct_stj_envelope_to_stream | 65.1, 46.1, 73.7 | 46.9, 92.6, 46.6 | 28.0, -101.0, 36.7% |
| 256 KiB | direct_stj_envelope_to_stream | 462.3, 699.3, 394.3 | 812.6, 856.0, 740.0 | -75.7, -22.4, -87.7% |

At 256 KiB, warm HTML allocation falls from 2.90 MB to 0.80 MB/op; JSON falls from 1.05 MB to 0.27 MB/op. These gains are much larger than incidental background-allocation variation. At 1 KiB allocations fall modestly, but no reliable latency improvement is established.

The 256 KiB HTML paired process medians improve in all three pairs, by roughly 47–68%. Large JSON has mixed paired timing despite a lower pooled median. The unchanged 256 KiB direct-STJ comparator is slower in the optimized process group (pooled 516→813µs); it is an explicit warning against interpreting all median differences as isolated runtime effects. Scheduling, tiered JIT, GC and interactions with other benchmark cases remain possible contributors. The control is not used to manufacture an adjusted speedup.

The pool is warmed in these runs. Lower allocated bytes do not establish lower retained memory/peak RSS, pool behavior under concurrent load, cold-rent costs or production throughput. Profile those separately if making capacity claims. HTML improvement is credible for this measured shape; universal performance claims are not.

## Environment and artifacts

- .NET 10.0.1, Debian GNU/Linux 13 (trixie), X64; model name	: AMD EPYC 9V74 80-Core Processor; available CPUs=4; cgroup CPU=`400000 100000`; memory limit=17179869184 bytes.
- Workstation GC; tiered compilation/PGO overrides unset. Same environment fields verified across the six runs.
- baseline runtime SHA-256: `7B946EC78B3322F0683B7D51766825B5CBA47390A1DAE9E022206B2188E90224`.
- baseline benchmark SHA-256: `8C5862FD0FC86E93BD609A2E7B812F4DEAADECE66943CFE08E030FCB4A906D49`.
- optimized runtime SHA-256: `309E877396F63450BC971A551C45F91A093E4274F61C50CDBA5EDF133786C36E`.
- optimized benchmark SHA-256: `8D0FB6328CCAEA4455BB0E978544A5C5A4F5206206853C2AC55C850EF3EB6985`.
- [Archived evidence](../results/runtime-comparison/).
- `baseline-1.json` through `baseline-3.json`, `optimized-1.json` through `optimized-3.json`: raw samples and complete environment/validation records.
- `comparison-summary.json`: aggregate and per-process statistics. `run-pairs.sh`: exact serial invocation order. `baseline-source-check.json`, `harness-sources.sha256`, commit files and runtime/harness diffs: identity evidence.
- Preserved runnable binary trees remain in the measurement workspace; they are not
  committed. Rebuild the listed revisions using the unchanged harness to reproduce.
  Validation JSON and build logs are archived. No runtime changes were made by the judge.
