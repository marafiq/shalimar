# Mutation foundation: verification and quality

Production source is fixed at `d4b8645`. Subsequent delivery commits contain
documentation and captured evidence. The implementation and earlier benchmark
baseline are at `4acfdec`; allocation and registration-analysis corrections followed it.

## Executed release verification

`bash scripts/verify.sh` completed successfully on the frozen production source.
It restored dependencies, built the solution, checked TypeScript, ran unit tests,
packed fresh NuGet packages, installed the template, generated a new application,
verified runtime TypeScript propagation, compiled C#/Vite/generated TypeScript,
and ran production browser tests.

| Suite | Passed |
| --- | ---: |
| Runtime | 79 |
| Source generator | 287 |
| Roslyn analyzer | 7 |
| MSBuild tasks | 11 |
| Vite integration | 13 |
| TypeScript transport/router | 86 |
| Production Playwright | 23 |

That is **397 .NET unit tests, 86 TypeScript tests, and 23 browser tests**.
The [complete verifier log](../benchmarks/results/mutations/final-verification.log)
is preserved. Earlier development runs are not substituted for this clean run.

## Independent judgments

The implementation authors did not judge their own changes. Independent reviewers
examined client, compiler, and server behavior, reported concrete defects, and
replayed the corrections. A separate reviewer owns performance measurements.

| Scope | Acceptance evidence |
| --- | --- |
| Browser transport | [Client report](../benchmarks/results/mutations/reviews/client.md): 50 transport tests and real Chromium/ASP.NET first-cookie concurrency reproduction. |
| Input compiler | [Contract report](../benchmarks/results/mutations/reviews/compiler.md): seven independent enum, accessibility, and incremental recovery checks. |
| Compiler conventions/result flow | [Convention report](../benchmarks/results/mutations/reviews/compiler-conventions.md): 37 checks, including six reproduced escape cases now rejected without artifacts. |
| Runtime structure/resources | [Optimized server report](../benchmarks/results/mutations/reviews/server-optimized.md): generated recursive graphs, 394 boundary assertions, and all 79 runtime tests. |
| Speed, maintainability, code quality | [Final independent verdict](../benchmarks/results/mutations/FINAL-REVIEW.md): separate PASS judgments within the documented scope, three paired runtime comparisons, and final-source compiler confirmation. |

GitHub's automatic code review also completed without findings on production
commit `d4b8645`. This was a code review, not a separate security scan. GitHub
returned no Actions runs or commit statuses for it; the executed local verifier
and its evidence are the release checks recorded here.

Review corrections include:

- Tagged recursive inputs select their discriminator branch before descending,
  eliminating repeated subtree traversal when metadata appears last.
- Token acquisition is serialized within one client to prevent competing initial
  antiforgery cookies. POSTs remain independent.
- URL validation rejects normalization that escapes the configured mount.
- Input string-enum conversion differs correctly from output literals. Inaccessible
  generic arguments, array elements, and file-local catalog types fail before emission.
- Supported ASP.NET filter/cache conventions are recognized semantically. Endpoint
  results cannot escape checks through hidden metadata, aliases, casts, arguments,
  or returned builders. The runtime independently enforces POST.

## Maintainability choices

Input/output analysis shares the wire representation and TypeScript emitter, with
separate direction-specific names, caches, member rules, and serializer profiles.
Mutations reuse route parsing, parameter rules, semantic sessions, and conflict
indexing while remaining separate from the page route tree.

The generated catalog owns immutable schemas. Each validation owns its mutable
path/presence state; user inputs and results are not cached. Required-property
order stays deterministic. Up to 64 declared fields use an indexed presence mask,
with an exact set fallback for wider objects and arbitrary map keys. Tests exercise
63, 64, and 65 fields individually. Public validation detects duplicates; the internal
fast path is restricted to the runtime's duplicate-rejecting JSON parser.

ASP.NET provides authentication, authorization, and antiforgery. The framework
does not invent token security or transaction semantics. Closed typed outcomes,
pre-handler gates, independent calls, and explicit uncertain outcomes keep execution
semantics visible. See [supported contracts and API boundaries](mutations.md).

## Measurement scope

The [runtime harness](../benchmarks/Shalimar.Mutation.Benchmarks/README.md) uses
exact 1/32/256 KiB nested inputs with 61/2,294/18,365 JSON nodes. It compares registered
endpoint execution with strict ASP.NET JSON processing, including a control that
validates the same real antiforgery token. Schema-only, deserialization, and response
serialization controls separate major costs. Responses are compact and equal.

Measurements exclude HTTP transport, routing/authorization middleware, token GETs,
and initial catalog construction. Allocations are allocated bytes, not retained
memory or peak RSS. Timing summaries are medians of batch means, not request p95s.
The ASP.NET controls lack generated generic/collection structural guarantees;
their smaller cost is not an equivalent-security comparison.

The [compiler harness](../benchmarks/Shalimar.MutationCompiler.Benchmarks/README.md)
preserves a 10/100/500 flat/grouped baseline matrix. It separates initial binding,
generation, retained no-op, unrelated edits, and contract/route edits; generated C#
is checked. Replacement parsing, whole MSBuild, TypeScript compilation, and runtime
execution are excluded. Contract edits still regenerate the set; per-DTO dependency
tracking is not claimed.

Raw samples, source/binary identities, environment, and independent reports are
preserved in [the evidence directory](../benchmarks/results/mutations/README.md).

## Measured runtime improvement

Three alternating baseline/optimized process pairs each recorded 15 batches of
100 operations per case after warmup. No other builds or tests ran during timing.
The environment was .NET 10.0.1 on Debian 13, with a four-core quota, 16 GiB limit,
and default workstation GC/tiering. These are observations on a shared virtual host.

At 256 KiB, pooled medians across the 45 batch means were:

| Case | Baseline | Optimized |
| --- | ---: | ---: |
| Mutation pipeline time | 9.27 ms | 6.06 ms |
| Mutation pipeline allocation | 6.54 MB/op | 2.55 MB/op |
| Public structural validation time, pre-parsed JSON | 3.77 ms | 1.02 ms |
| Public structural validation allocation | 4.59 MB/op | 0.60 MB/op |
| Strict ASP.NET + antiforgery control time | 3.03 ms | 2.94 ms |
| Strict ASP.NET + antiforgery allocation | 1.45 MB/op | 1.45 MB/op |

Pipeline allocation fell approximately **61%**, and public structural-validation
allocation approximately **87%**. Each paired pipeline median improved at every
tested size: 25–40% at 1 KiB, 24–49% at 32 KiB, and 26–40% at 256 KiB. The unchanged
control also drifted, so these measurements are not a blanket latency guarantee.
The additional structural validation and buffering still cost more than direct
ASP.NET processing. The optimization moves immutable index construction to catalog
initialization; cold startup and retained memory were not measured.

## Final compiler confirmation

The final source was measured with 500 grouped mutations and 15 samples. Generated
C# passed before and after each edit family; output sizes matched the baseline at
2,146,092 characters. Medians were:

| Operation | Time | Allocated bytes |
| --- | ---: | ---: |
| Fresh driver, prebound warm compilation | 521 ms | 99.3 MB |
| Retained no-op | 0.015 ms | 6.7 KB |
| Unrelated edit | 0.126 ms | 16.0 KB |
| Contract/route edits | 1.16–1.54 s | 140–143 MB |

The final grouped path shows no material new allocation cliff. Contract edits
still regenerate the complete set. The route-edit median increased from 1.43 to
1.54 seconds with overlapping ranges; this single nonpaired compiler repeat does
not establish an isolated speedup or regression. A retained no-op outlier reached
22 ms, so the medians are not tail-latency guarantees. The complete 10/100/500
flat/grouped matrix remains explicitly baseline evidence at `4acfdec`.

The [independent final report](../benchmarks/results/mutations/FINAL-REVIEW.md)
records raw ranges, controls, identities, and separate acceptance judgments for
speed, maintainability, and code quality. No mandatory rewrite or unresolved
blocking finding remains within those reviewed scopes.
