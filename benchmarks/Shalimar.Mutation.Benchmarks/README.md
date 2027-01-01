# Mutation request pipeline benchmark

Build once in Release, validate, then measure in a coordinated quiet window.
Captured runs and their source identities are in [the mutation evidence directory](../results/mutations/README.md).

```sh
dotnet build benchmarks/Shalimar.Mutation.Benchmarks -c Release
dotnet benchmarks/Shalimar.Mutation.Benchmarks/bin/Release/net10.0/Shalimar.Mutation.Benchmarks.dll validate
dotnet benchmarks/Shalimar.Mutation.Benchmarks/bin/Release/net10.0/Shalimar.Mutation.Benchmarks.dll warm 15 100 > mutation-warm.json
```

Inputs are exactly 1/32/256 KiB UTF-8 JSON, primarily repeated nested line objects with addresses and tag arrays; padding fills less than one line. Line/node counts are recorded. Responses are compact and deterministic so large response copies do not hide request-validation costs.

The mutation case invokes its registered endpoint RequestDelegate and generated schema. Two controls use public ASP.NET ReadFromJsonAsync/WriteAsJsonAsync: one uses the same strict input options, the other also validates the genuine antiforgery token. Input options cover camelCase/case-sensitivity, unknown/duplicate properties, constructor requirements and nullable annotations; generated structural checks add guarantees beyond those controls. All three create fresh scope, DefaultHttpContext and streams; response JSON equality is checked outside timing.

Real tokens are generated before timing, but validation remains measured where applicable. Delegate invocation excludes middleware routing/authorization, HTTP transport and browser work. This is not HTTP latency or an isolated validator time. Controls do not promise equivalent validation/security guarantees.

Raw batch timing, process-wide allocated bytes, response bytes and median/min/max per-operation batch means are emitted with environment and binary hashes. Default: 100 warmups per case, then 15 rotating batches of 100 operations. Allocations include setup/incidental process work, not retained memory or peak RSS. No forced GC, tuning, SLA or timing threshold. Preserve source identity beside raw results.

Additional isolated controls: public schema.Validate on a pre-parsed immutable JsonElement (parsing excluded); strict STJ deserialization from a fresh read-only input stream; and STJ serialization of the preconstructed equivalent compact result into a fresh output stream. These omit HttpContext/scopes/protocol/token checks. Schema and deserialize-only cases report zero output bytes. Their summed timings are not asserted to equal pipeline timing because parsing, buffering, setup, JIT and allocation interactions differ.

Data-protection keys are ephemeral and application-local; both security-aware cases validate genuine antiforgery tokens with the same provider. Key setup and initial generated-catalog loading are outside warm timing. This is not a cold-request/catalog-initialization benchmark. The 1/32/256 KiB fixtures contain 5/208/1669 line objects and 61/2294/18365 JSON nodes respectively.
