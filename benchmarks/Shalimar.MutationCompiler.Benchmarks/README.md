# Mutation compiler scaling

Fixtures and generated C# are validated before reporting measurements. Captured runs
and source identities are in [the mutation evidence directory](../results/mutations/README.md).

```sh
dotnet build benchmarks/Shalimar.MutationCompiler.Benchmarks -c Release
dotnet benchmarks/Shalimar.MutationCompiler.Benchmarks/bin/Release/net10.0/Shalimar.MutationCompiler.Benchmarks.dll 100 grouped 15 > mutation-compiler-100.json
```

Run 10/100/500 mutations, flat and shared-group declarations, serially after other builds/tests stop. Distinct request/item/success/error types share nested address and generic page shapes. The public MapMutation API is compiled; generated C# must compile and six artifacts including MutationCatalog.g.cs must exist.

Measures initial binding separately, fresh-driver warm generation, retained no-op, unrelated body edit, request DTO edit, response DTO edit and route edit. Edits retain preceding driver and unchanged syntax trees; replacement parsing is outside timing, demanded semantic analysis inside. Compare allocation and time scaling without claiming per-operation dependency caching. Raw samples retained; generated C# validated before/after edits. Whole MSBuild, HTTP/runtime and TypeScript compilation excluded.
