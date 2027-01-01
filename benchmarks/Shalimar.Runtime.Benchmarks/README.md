# Runtime page benchmark

This console harness uses the public runtime API. Build once in Release; run measurements **serially**, with no concurrent builds, tests or benchmark processes:

```sh
export PATH="$HOME/.dotnet:$HOME/.bun/bin:$HOME/.pwsh:$PATH"
dotnet build benchmarks/Shalimar.Runtime.Benchmarks -c Release
app=benchmarks/Shalimar.Runtime.Benchmarks/bin/Release/net10.0/Shalimar.Runtime.Benchmarks.dll
# Correctness/preflight only; no timing observations:
dotnet "$app" validate > validation.json
# 15 samples per response case; each sample batches 100 operations:
dotnet "$app" warm 15 100 > warm.json
# Repeated application startup inside one process (first sample separately identifiable):
dotnet "$app" startup 15 > startup.json
# One host creation/start per fresh process; repeat serially for a distribution:
for sample in $(seq 1 15); do dotnet "$app" cold-start > "cold-start-$sample.json"; done
```

Default mode is `validate`, so an accidental invocation does not start a timing run. Record `git rev-parse HEAD`, `git status --short`, `dotnet --info`, invocation and any active workload with the result files. When sources are uncommitted, archive their diff or hashes too. JSON includes runtime/benchmark assembly SHA-256 identities, runtime/OS/CPU model, available processor count, Linux cgroup CPU quota/memory limit, GC mode and tiered-compilation environment overrides. Null override values mean runtime defaults. No GC or JIT knobs are changed; the console executable's recorded GC mode may differ from a deployed web application.

## What is measured

`host_create_build` includes WebApplication builder, dependency registrations and Build. `host_start_including_manifest_version` measures public StartAsync: the production hosted service reads the small fixture Vite manifest, parses entry/import CSS metadata and derives the default version; Kestrel/host startup is also included. It is **not an isolated manifest-parser time**. Each startup sample creates a fresh application. The first sample includes process/JIT-cold framework work; later samples are in-process warm. `cold-start` launches one host in a new process but excludes process launch and fixture creation. Filesystem caches are never cleared.

Warm response fixtures contain exactly 1,024, 32,768 and 262,144 UTF-8 bytes of serialized props (`{"data":"..."}`). Payloads are ASCII strings: representative payload-size scaling, not a general DTO/escaping benchmark. Context, title, URL and endpoint metadata are fixed. Default startup-derived asset version is used. Fixture allocation, first JSON reflection metadata creation and correctness checks are outside response timing.

`page_json_server_only` and `page_html_server_only` create/dispose an async DI scope, DefaultHttpContext, request headers and growable MemoryStream per operation, call explicit `RenderComponent<Context, Props>`, then execute its IResult. They include envelope serialization, protocol/header handling, HTML rendering where applicable, copying/encoding into the response stream and basic successful-response checks. Endpoint metadata is precreated and reused. They **exclude HTTP transport, request parsing/routing, middleware, authorization, compression, context-factory work, browser work and network latency**. They must not be presented as end-to-end HTTP response times or throughput.

`direct_stj_envelope_to_stream` serializes an equivalent typed envelope using a fixed camelCase/default-converter, read-only System.Text.Json profile into a new growable MemoryStream. Structural JSON equality against the actual runtime response is checked before measurement. This comparator includes output allocation/stream growth but excludes scope, HTTP context, protocol negotiation, headers, runtime buffering/copying and HTML construction. The gap is the extra work of the measured runtime path, not solely serializer overhead; HTML and JSON output sizes differ.

The manifest file is deleted after the warm host starts. All response validation and measurements then use the initialized snapshot. Successful responses demonstrate independence from reopening that manifest file; they do not prove zero filesystem syscalls everywhere in the process.

Each case receives 100 warmup operations. Within each size, sample order rotates JSON/HTML/comparator. Tiered JIT, scheduling and GC remain observable rather than tuned away. Raw batch observations and median/min/max **per-operation batch means** are emitted. These are not individual-request percentiles or tail-latency estimates. Allocation deltas use process-wide `GC.GetTotalAllocatedBytes(true)` and therefore include incidental host/background allocations; they are allocated bytes, not retained heap or peak RSS. Output bytes measure actual serialized response length. No network bytes are inferred.

Use raw samples to identify instability. Repeat separate processes when comparing revisions, on the same quiet host and invocation. Avoid universal speed grades, arbitrary pass/fail timing thresholds, or treating this shared-host microbenchmark as an SLA. Retain correctness validation, exact source identity and environment beside any performance interpretation.
