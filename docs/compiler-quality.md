# Contract compiler quality record

The independent reviewer accepted **speed, maintainability and engineering quality**
for compiler revision **671a940**, compared with **e33ef83**, within the documented
[contract profile](contracts.md). No concrete outstanding acceptance blocker was found.
The [complete independent review](../benchmarks/results/671a940/independent-review.md)
preserves the findings, limitations, full matrix and controlled comparisons.

## What changed

- Unrelated executable-body edits reuse successful contract artifacts. Declaration,
  registration, reference and compiler-option changes invalidate conservatively.
  Directive ordering and current diagnostic locations have explicit regressions.
- Shared route receivers are analyzed once per compilation. A segment trie prunes
  disjoint conflicts while exact intersection checks retain correctness.
- Structured wire types replace string-based type transformations. Semantic analysis,
  route emission and TypeScript emission have distinct responsibilities and cancellation.
- Forty retained-driver differential cases and a 148-shape route corpus guard the
  new mechanisms. [Architecture and extension rules](compiler-architecture.md) describe
  cache ownership, invalidation, support boundaries and required tests.

## Measurements

Release, .NET 10.0.1 / SDK 10.0.101, Roslyn 4.12, Debian 13, four-core CPU quota and
16 GiB memory on a shared virtual host. These are generator-path timings, excluding
initial source parsing/binding and full build startup. Each 500-route fixture has
1,502 reachable named/constructed declarations, including recursive and generic DTOs.

| 500 shared-group routes | Previous observations (two runs) | Final median (15 runs) |
|---|---:|---:|
| Full warm generation | 7.63 / 9.22 s | 447 ms |
| Unrelated body edit | 7.43 / 7.61 s | 0.107 ms |
| DTO edit | 8.78 / 8.83 s | 710 ms |
| Route edit | 8.78 / 8.89 s | 617 ms |

Final full-generation allocation was 51.6 MB; unrelated edits allocated about 15 KB.
Actual DTO/route edits still rebuild the contract set and allocate roughly 82–84 MB.
Cold grouped generation was 1.78–2.70 s, with initial C# binding measured separately.
All final fixtures compiled and produced the expected five artifacts.

Not every observed median improved. The flat-500 full-generation matrix measured
588 ms versus the earlier 469 ms. Same-executable old/new/new/old controls reversed
ordering between pairs. An additional optimized-JIT control measured 398 ms old and
425 ms new, with overlapping ranges and approximately 45% fewer allocated bytes.
A single phase probe measured 27.6 ms for input projection. The reviewer accepted
this documented full-run cost in exchange for cached edits; the result is not a claim
that every operation is faster. Raw samples and conditions are in the
[evidence archive](../benchmarks/results/671a940/README.md).

## Verification

`bash scripts/verify.sh` passed on 671a940:

- 230 unit tests: 193 generator, 11 MSBuild tasks, 6 runtime, 7 analyzer and 13 Vite.
- Six browser tests.
- Fresh NuGet packing, template installation/application creation, .NET build,
  Vite build and strict TypeScript compilation.

The independent judge separately built and exercised all benchmark fixtures and
inspected the canonical verifier log. Timing thresholds are intentionally absent from
shared-host unit tests; structural cache and candidate-count assertions guard regressions.
Acceptance covers the published compiler surface and tested scale, not the entire
framework roadmap or every serializer, route customization, platform or future extension.
