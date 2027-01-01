# Independent CRM type and API review

**Verdict: PASS for the corrected type/validation foundation.** No blocking type, converter, or current-CRM validator defect was found. This is not a product UX, deployment, or load-test verdict. Subsequent fresh canonical verification closed the test-binary freshness concern described below.

Reviewed the working tree based on `c61c9ec371c98d7acf782f90e603db5fb8632f2a`, including its uncommitted CRM and strict-enum changes. The reviewer did not author or modify production code. Read `CLAUDE.md`, the contract, mutation, and compiler architecture profiles, and the CRM implementation brief.

## What the correction establishes

- `Contracts.cs:10`–`15` uses meaningful CLR types: Guid identities, nullable Guid relationships, DateOnly dates, Uri websites, and actual enums. Required constructor members remain required even when their values can be null. Guid.Empty as the new-record sentinel is explicit; normalization assigns an ID without pretending to persist a record.
- `ShalimarEnumConverter.cs:13` provides a deliberately closed wire contract. It accepts exact declared names, rejects numeric/case/whitespace/combination alternatives and undefined output values, and checks invalid enum definitions. Generic static immutable lookup tables avoid per-value reflection. The compiler recognizes the precise framework converter shape, validates the definition, and shares literal unions with the input schema and output model. It does not infer an arbitrary converter's behavior.
- Actual generated CRM output contains finite input **and** output unions for contact status, deal stage, task kind, and priority; the metadata values retain their corresponding enum types. No `string` or `number` escape hatch appears on those fields. `FollowUp` is the wire value; `Follow-up` is a presentation label.
- `Validators.cs:12` is an actual `AbstractValidator<T>` adapter. Concrete validators use FluentValidation `RuleFor`/`RuleForEach` expressions, ordinary library constraints, and typed `Must` predicates. Rules are not a homemade string-based validation DSL. The adapter awaits library validation and preserves error codes/messages while mapping paths to JSON names.
- Mandatory generated structural validation precedes business validation. This is relevant to normalization: a null Role/Notes or a null Tags element cannot reach `.Trim()` through the typed mutation pipeline. Guid/DateOnly syntax remains STJ's responsibility; Uri construction alone does not prove HTTP suitability, so the website validator checks scheme, absolute form, credentials, and length.
- Options and labels come from C#. Stage closed/won/default-probability metadata is generated as server data. The initially duplicated new-deal `probability: 20` was raised during review; `Client/forms.tsx:23` now reads Lead's server metadata. That final small change was source-inspected.

## Independent evidence

Replayed existing tests, rather than relying solely on author-reported counts:

| Replay | Result | Evidence |
| --- | --- | --- |
| Runtime `StrictEnumTests` | 13 passed | [log](../evidence/types/crm-judge-runtime.log) |
| Generator `StrictEnumContractTests` | 16 passed | [log](../evidence/types/crm-judge-generator.log) |
| CRM tests | 23 passed | [log](../evidence/types/crm-judge-crm.log) |

The CRM replay includes five actual HTTP mutation rejection cases with antiforgery setup and assertions that the handler never ran. The generator replay includes real serializer/generated-schema parity, strict TypeScript negative cases, rejection of flags/aliases/empty/custom-name enums, atomic artifact suppression, incorrect generic converter types, and a source lookalike.

**Original binary freshness boundary (subsequently closed):** these replays used `--no-build --no-restore`. Runtime DLLs in all three test directories match the current runtime DLL. The generator DLL copied into its test output (`4da321…`) predates and differs from the current source-project DLL (`df4177…`). Do not describe the 16-case replay as an exact-final-binary rerun. The independent scratch build below explicitly used the latest source-project analyzer DLL. Root subsequently ran a fresh canonical rebuild and verifier. I inspected the [archived canonical log](../evidence/types/crm-framework-verify.log): **449 .NET unit tests passed**, including **303 generator tests** and **23 CRM tests**, plus **86 TypeScript tests** and **23 framework browser tests**. The log records the generator/test builds and ends with `Verify complete`. This closes the stale test-copy concern; it does not retroactively change which binaries my original no-build replay used. The canonical run was executed by root, not by this reviewer, and its framework browser tests are not CRM product-browser coverage.

Built and ran the [independent scratch probe](../evidence/types/probe/Probe.csproj), linking the actual CRM Contracts/Validators/SeedData sources and referencing the current runtime DLL and generator analyzer. **26 independent assertions passed**, covering:

- ulong enum extremes, Unicode and keyword member names, nullable property-level converters, dictionary conversion, and undefined/numeric rejection;
- freshly generated schema acceptance of actual strict serializer output and rejection of numeric enum values;
- seven missing required members, six non-null members set to null, null array elements, and an explicitly null optional relationship;
- nested child validators and array indexes with escaped `JsonPropertyName` values;
- preservation of FluentValidation error codes, async rule execution, and cancellation propagation.

[run.log](../evidence/types/probe/run.log) records each assertion and the adapter-boundary probe. Independently compiled [types.ts](../evidence/types/probe/types.ts) against the actual CRM `.g.ts` and the scratch generator's fresh output: **13 type-equality assertions and seven `@ts-expect-error` cases passed**. This checks finite choices, input/success parity, typed metadata, non-null owner/tags, required-but-nullable relationships, unusual enum names, and property converters. [types.log](../evidence/types/probe/types.log) is empty and tsc exited 0.

Original commands, from `/workspace/shalimar-crm` with the SDK/Bun directories on PATH (historical scratch paths retained). The [evidence README](../evidence/types/README.md) explains replaying the archived probe from another checkout:

```sh
dotnet test tests/Shalimar.Runtime.Tests/Shalimar.Runtime.Tests.csproj --no-build --no-restore --filter FullyQualifiedName~StrictEnumTests
dotnet test tests/Shalimar.SourceGenerator.Tests/Shalimar.SourceGenerator.Tests.csproj --no-build --no-restore --filter FullyQualifiedName~StrictEnumContractTests
dotnet test tests/Shalimar.Crm.Tests/Shalimar.Crm.Tests.csproj --no-build --no-restore
dotnet run --project /workspace/scratch/crm-type-probe/Probe.csproj
bun node_modules/typescript/bin/tsc --strict --noEmit --skipLibCheck --target ES2022 --module ESNext /workspace/scratch/crm-type-probe/types.ts
```

## Limits and non-blocking findings

**Low severity — sample adapter is not a universal FluentValidation path adapter.** `Validators.cs:90`–`104` expects CLR property segments and numeric collection indexes. An independent rule `RuleFor(x => x.Name).NotEmpty().OverridePropertyName("customName")` produces an `InvalidOperationException` at line 94 instead of a mutation validation response. Ordinary nested properties, child validators, JSON-renamed properties, and array indexes passed. No current CRM rule uses property overrides. The sample README now documents this limitation explicitly; arbitrary overridden names and dictionary/root-collection paths need a separate mapping policy and tests before claiming general support.

**Documented type boundary — enum dictionary keys remain string-indexed in TypeScript.** Runtime key conversion is strict, but the generated dictionary is `Record<string, …>`, so TypeScript cannot reject arbitrary keys. This is documented in `docs/contracts.md`, is not used by CRM entities, and does not undermine their finite enum-valued fields.

**Documented scalar/business boundary.** Guid, DateOnly and Uri remain strings in TypeScript, not branded format-checked types. Decimal remains a JavaScript number. TypeScript acceptance is not business-rule or scalar-format validation. The sample correctly relies on server validation. Server validators intentionally do not claim authoritative ownership/relationship membership against a database: the demo has browser-local mutable records and no shared persistence. A production CRM would need that separate policy.

## Maintainability and performance assessment

The type correction is cohesive and maintainable: the strict-enum helper extends the existing wire model, diagnostics, and directional compilers rather than adding another TypeScript string-rewriting path. The explicit annotation has some boilerplate but gives a clear opt-in contract and rejects ambiguous flags/aliases instead of hiding widened semantics. Using the same entity shape for save input and success is acceptable for this public demo; a persisted application should revisit writable versus server-owned fields.

No speed claim is made. Code inspection finds bounded enum-definition work and cached frozen lookups on the warm converter path. The adapter performs reflection/path allocation only for failures, with work proportional to the reported paths. Validators are scoped and their rule graphs are rebuilt per resolved request; option labels are also reflected again by `CrmOptions.Create()` when snapshots are constructed. Those are plausible future allocation targets, not demonstrated shipping blockers for this small demo. Caching options would require immutable data or safe copies because the exposed arrays are mutable. No load, Native AOT, or trimming behavior was measured here.

## Reviewed identities

Original source/binary manifest: [source-identities.txt](../evidence/types/probe/source-identities.txt). Raw logs, probe sources, generated output, and replay guidance are preserved in [the evidence directory](../evidence/types/README.md). The table below identifies the original independent run, not later rebuilt binaries.

| File | SHA-256 |
| --- | --- |
| `src/Shalimar.Runtime/ShalimarEnumConverter.cs` | `00b2e2579a26b4a4226698e7dd5122528e191a391e2dd2f81eb87e122692404e` |
| `src/Shalimar.SourceGenerator/StrictEnumContracts.cs` | `4b336f080dae72b7e80a6ad87b01ff598a7eb925bd07fe20627fbdbda6074f36` |
| `src/Shalimar.SourceGenerator/TypeContractCompiler.cs` | `6c2995fe6dbad653ce9e5b7d3b53f09bf5da66976132d0b9d12a155693ee223a` |
| `src/Shalimar.SourceGenerator/InputTypeContractCompiler.cs` | `d5846f1c85bb7dfe5b9c408f68ed02baeb46afadd2d6cc9448b2a69914abe0ed` |
| `samples/Shalimar.Crm/Contracts.cs` | `3c935387cfd92c91149c0146e672152c3d50fabddba50dcfae31a4243ba25692` |
| `samples/Shalimar.Crm/Validators.cs` | `ac42972ee6c978c387f7b5949da6480da3739573942365ce516fe1709a876d30` |
| `samples/Shalimar.Crm/Generated/shalimar-types.g.ts` | `a992d25c9efaa520b3f356293d496a8855f3e89c5e611a7607ec829d4a511d80` |
| Current runtime DLL used by scratch probe | `7a3ff1a2ed274254db99e4bb34d2082b4e5e40b1fcab0dc15bf05d82d05728b7` |
| Current analyzer DLL used by scratch probe | `df41773173c807856654be6c219dc7eb513eca0762a267f357523b90552aacba` |
| Analyzer DLL in no-build generator test output | `4da3212531fbad40c0b0968da6b27e4866cabfad8ca61cd3a3c9a061b77d03f1` |
