# Independent mutation compiler review — PASS after fixes

Production snapshot from `/workspace/shalimar-mutations` was copied into isolated `/workspace/scratch/judge-mutations`; production was not edited. Read `docs/mutations.md`, particularly omission versus explicit null semantics. Reviewed directional constructor/member handling, discovery and emitted catalog, polymorphic schemas, and incremental ContractInput projection.

## P2: output enum literals reused as input constraints

`src/Shalimar.SourceGenerator/TypeContractCompiler.cs:330` (`StringEnumValues`, return at line 346) emits canonical output-name literals in both directions. With `[JsonConverter(typeof(JsonStringEnumConverter<State>))] enum State { Draft, Published }` and `record Request(State State)`, actual fixed `ShalimarMutationProtocol.InputJsonOptions` deserialization accepts:

- `{"state":"draft"}`
- `{"state":"0"}`
- `{"state":"Draft, Published"}`

Generated schema rejects all three at `/state` with code `type`. All three independent comparisons failed: direct=`ok`, generated-schema gate=validation errors; generator success in all fixtures. This is a supported built-in converter's directional semantic mismatch. Parent and implementer agreed to preserve output literals but broaden input to string|number, leaving spellings/combinations/ranges to STJ, consistent with documented scalar format validation.

Evidence: `/workspace/scratch/judge-mutations-input.log`. Executable probe: `/workspace/scratch/judge-mutations/tests/Shalimar.SourceGenerator.Tests/JudgeMutationInputTests.cs`.

## P2: inaccessible generic arguments escape catalog validation

`src/Shalimar.SourceGenerator/MutationContractCompiler.cs:52` checks only the root named type and its containing types. It does not inspect generic arguments or array element types. The independently executed fixture uses public `Box<T>` and a private `Registrations.Hidden` record. Within `Registrations.Map`, registering `MapMutation<Box<Hidden>,Success,Failure>` is valid C#. Generator produces zero diagnostics and emits artifacts. Generated catalog subsequently fails with `MutationCatalog.g.cs(12,68): error CS0122: 'Registrations.Hidden' is inaccessible due to its protection level`.

This violates the explicit diagnostic/zero-artifact unsupported-contract guarantee, though ordinary C# compilation still prevents deployment. Expected `AssertRejected()` fails on empty diagnostics. Evidence: `/workspace/scratch/judge-mutations-catalog.log`; executable fixture in the same judge test file. Array-element and file-local catalog-root rejection probes were added for the fix replay.

## Scope

Constructor handling separates required constructor arguments, optional parameters, writable members, and computed getters. Requiredness is independent of nullability; omitting an ordinary nonnullable setter is intentionally permitted and is not reported as a bug. Unsupported nullability overrides and populate/extension semantics explicitly diagnose. Reported mutation errors set the common failed flag before artifact emission. Incremental projection retains constructor signatures/defaults, attributes, annotations, marker-containing registration bodies and captured group mutation bodies; unrelated implementation bodies are intentionally omitted.

No full verifier rerun was started alongside the parent's full pipeline. These findings use the production harness and actual fixed serializer. Original findings above are preserved as historical evidence; the final replay and scoped verdict follow below.

## Frozen-source re-review: PASS

Both reported defects are addressed in the copied frozen source. Independent fix replay passed **7/7 cases**, zero failures, 30.2315 seconds:

- Three original enum parity comparisons now return `ok` through both fixed STJ and the generated schema gate.
- Private generic arguments, private array elements and file-local roots now produce explicit diagnostics and zero artifacts.
- A retained-driver valid → unsupported `object` input → valid test confirms complete artifact suppression and recovery without restarting the generator driver.

`TypeContractCompiler.StringEnumValues` now returns `string | number` only for input; output retains canonical literals. Invalid spellings/combinations/ranges remain STJ's responsibility. `MutationContractCompiler.CatalogTypeAccessible` recursively checks array elements, constructed generic arguments and containing types using Roslyn assembly-scope accessibility, with explicit file-local rejection before publication.

Replay command:

```sh
cd /workspace/scratch/judge-mutations
export PATH="$HOME/.dotnet:$HOME/.bun/bin:$HOME/.pwsh:$PATH"
dotnet test tests/Shalimar.SourceGenerator.Tests --no-restore \
  --filter 'FullyQualifiedName~JudgeMutation|FullyQualifiedName~MutationIncrementalTests' \
  --logger 'console;verbosity=normal'
```

The isolated snapshot did not contain the later-added production MutationIncrementalTests file; seven independent judge cases were discovered and executed. The report does not count the author's separate 48-case run as independently executed.

Replay log: `/workspace/scratch/judge-mutations-replay.log`. Additional judge source: `/workspace/scratch/judge-mutations/tests/Shalimar.SourceGenerator.Tests/JudgeMutationIncrementalTests.cs`.

Reviewed SHA-256 digests (matching the shared frozen source after replay):

| File | SHA-256 |
| --- | --- |
| TypeContractCompiler.cs | 0afbb3878fe5e5c22c8600ac452ff3186c1ce0a21251b0c171eda9e2f592993b |
| InputTypeContractCompiler.cs | 67af56d6ccb41da440dd9016170a9bd6f4a7819de6e113198400f7f3484c0914 |
| MutationContractCompiler.cs | bb7e2d528ba27aab815811523015ee4e3f6936d663b360799c334b721eba30f3 |
| ContractInput.cs | 39eb07258019f313fecde79d4b3b0a2a8ede0795b35b5ed1d5cec91feba2b11f |
| ShalimarGenerator.cs | 5395189213fd2a6a8d4c685ec676bc84b7f3cb2447c18dedf34e44470d6144f0 |
| Runtime/MutationInputSchema.cs | 4894f1b9ca9faaf49fe2f90d2655db62ecaf6465196e1b3c3964029cb773e989 |

No unresolved blocker remains from this compiler review. This scoped PASS does not claim universal CLR serializer coverage, full routing/browser transport coverage, or independently rerun the complete verifier. Recursive tagged-union dispatch was reviewed in source; its dedicated complexity proof belongs to the independent quality judge. No shared-checkout production edits were made.
