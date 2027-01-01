# Initial runtime measurements

These measurements describe the frozen implementation reviewed on 2027-01-01, not a hardware-independent performance promise. Release build and validation passed; runs were serial during a coordinated window without repository tests/builds. Shared-host scheduling and tiered JIT/GC still produced broad ranges. No timing pass/fail threshold is applied.

Command: `dotnet .../Shalimar.Runtime.Benchmarks.dll warm 15 100`; 15 batches of 100 operations per case after 100 warmups. Values are median **batch means** (observed min–max), not request percentiles. Props are ASCII; each size is exact serialized props bytes.

| Props | Case | µs/op median (range) | Allocated bytes/op median | Output bytes |
|---|---|---:|---:|---:|
| 1 KiB | page_json_server_only | 27.1 (13.5–68.6) | 5,968 | 1,284 |
| 1 KiB | page_html_server_only | 33.8 (14.2–96.5) | 13,360 | 1,786 |
| 1 KiB | direct_stj_envelope_to_stream | 4.6 (3.1–12.1) | 1,880 | 1,284 |
| 32 KiB | page_json_server_only | 98.2 (78.4–177.5) | 135,448 | 33,028 |
| 32 KiB | page_html_server_only | 184.5 (138.9–315.7) | 364,520 | 33,530 |
| 32 KiB | direct_stj_envelope_to_stream | 66.4 (52.6–133.7) | 99,616 | 33,028 |
| 256 KiB | page_json_server_only | 630.3 (284.3–1637.2) | 1,053,426 | 262,404 |
| 256 KiB | page_html_server_only | 1765.8 (932.7–4724.8) | 2,896,235 | 262,906 |
| 256 KiB | direct_stj_envelope_to_stream | 427.0 (238.6–1164.6) | 788,141 | 262,404 |

The JSON server-only path adds scope/context/headers, protocol validation and response copying to envelope serialization. At 256 KiB it allocated about 1.05 MB/op versus 0.79 MB/op for direct STJ. HTML allocated about 2.90 MB/op and its median was 1.77 ms, compared with JSON 0.63 ms. HTML buffering, string creation and response encoding are a useful profiling target before throughput claims; this benchmark does not isolate each allocation source. Direct STJ itself uses a new growing stream. It is not an allocation-free serializer baseline.

For 1 KiB props the measured server-only medians were tens of microseconds, but the large observed ranges and omitted HTTP/middleware/authorization work prevent an end-to-end latency or throughput claim. The result is usable baseline evidence, not grounds to call the runtime universally fast. No prior-runtime comparison was made.

## Startup

Host create/build and StartAsync are separate measurements. StartAsync includes production manifest loading/default version derivation **and host/Kestrel startup**. Fresh-process cases exclude process launch. The filesystem cache was not cleared. Warm-in-process statistics below exclude sample 0; its raw observation is retained.

| Stage | Process state | Samples | ms median (range) | Allocated bytes median |
|---|---|---:|---:|---:|
| host_create_build | fresh process | 15 | 166.09 (93.69–347.12) | 407,160 |
| host_create_build | subsequent hosts, same process | 14 | 5.04 (1.95–69.38) | 253,336 |
| host_start_including_manifest_version | fresh process | 15 | 143.16 (93.58–367.27) | 267,472 |
| host_start_including_manifest_version | subsequent hosts, same process | 14 | 5.13 (1.59–34.85) | 91,960 |

Warm rendering succeeded after deleting the manifest after startup, including equivalent JSON envelopes embedded in HTML. This confirms the measured responses do not need to reopen that file; it is not a syscall trace proving absence of every filesystem access.

## Environment and evidence

- .NET 10.0.1; Debian GNU/Linux 13 (trixie); X64; model name	: AMD EPYC 9V74 80-Core Processor
- 4 available processors; cgroup cpu.max `400000 100000` (four CPU equivalents); memory limit `17179869184` bytes (16 GiB).
- Server GC: `false`. Tiered compilation/PGO overrides unset; runtime defaults. Console GC mode can differ from a deployed web host.
- Runtime assembly SHA-256: `7B946EC78B3322F0683B7D51766825B5CBA47390A1DAE9E022206B2188E90224`.
- Benchmark assembly SHA-256: `8C5862FD0FC86E93BD609A2E7B812F4DEAADECE66943CFE08E030FCB4A906D49`.
- Raw JSON, source identities/archive, SDK information, build log and validation:
  [initial runtime evidence](../results/runtime-initial/).
- `warm.json` contains every raw batch; `startup.json` contains all 15 in-process starts; `cold-start-1.json` through `cold-start-15.json` retain fresh-process observations.
- `source.diff`, `sources.tar.gz`, `source-sha256.txt` and `source-sha256-after.txt` identify the uncommitted sources used. `commit.txt` records the base commit; commit identity alone does not identify the runtime changes.

See README.md for exact boundaries, reproduction commands and limitations. Allocations are process-wide allocated bytes, not retained memory. Byte counts exclude HTTP framing/network overhead.
