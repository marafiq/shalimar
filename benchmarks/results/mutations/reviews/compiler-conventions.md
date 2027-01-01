# Mutation convention compiler independent re-review — PASS after fixes

Review scope: changes after `4acfdec` in `/workspace/shalimar-mutations`, specifically endpoint/group filters and CacheOutput, exact framework method identity, retained-group caches, detached metadata/alias handling. No production edits. Tests run in `/workspace/scratch/judge-mutations` with copied current production compiler files.

Initial reviewed hashes:

- RouteContractCompiler.cs: `37d7da17aef6c3629e15ed8f23ea467ddbefcb851e4c91164f20116cf474fc16`
- MutationContractCompiler.cs: `78affe086307fc80992d1ce76a018afe367f70628614a91281ec780f95dcfe84`
- MutationConventionTests.cs: `c63a838af9f73197a6504755a8f11956b6441d673cd540104354036743d33668`

Source review confirms the additional convention allowlist checks both declaring assembly and type; arbitrary namespace/type lookalikes are not admitted. Separate page and mutation group resolution caches prevent mutation support from widening existing page conventions. Detached group filter/cache chains reject unknown conventions, WithMetadata/WithOrder, and non-statement result escapes.

Independent probes supplement the fourteen supplied regressions with generic `AddEndpointFilter<Filter>()`, filter-factory/cache combinations on endpoints and nested retained groups, metadata after detached cache conventions, aliases after detached cache/filter combinations, and parenthesized endpoint metadata/alias chains.

Executable probe: `/workspace/scratch/judge-mutations/tests/Shalimar.SourceGenerator.Tests/JudgeMutationConventionTests.cs`.
Initial execution log: `/workspace/scratch/judge-mutations-conventions.log`.

```sh
cd /workspace/scratch/judge-mutations
export PATH="$HOME/.dotnet:$HOME/.bun/bin:$HOME/.pwsh:$PATH"
dotnet test tests/Shalimar.SourceGenerator.Tests --no-restore \
  --filter 'FullyQualifiedName~MutationConventionTests' \
  --logger 'console;verbosity=normal'
```

## Confirmed P2: parenthesized endpoint result bypasses convention validation

Initial run: **21 cases, 18 passed, 3 failed**. All legitimate convention and supplied tests passed. Three independent negative cases instead produced **zero diagnostics and six artifacts**:

```csharp
(registration).WithMetadata(new HttpMethodMetadata(new[] { "GET" }));
(registration.AddEndpointFilter((context,next) => next(context)))
    .WithMetadata(new HttpMethodMetadata(new[] { "GET" }));
var alias = (registration.AddEndpointFilter((context,next) => next(context)));
alias.WithMetadata(new HttpMethodMetadata(new[] { "GET" }));
```

Here `registration` stands for an actual inline `app.MapMutation<Request,Success,Failure>(...)` expression, not a variable. See executable fixture for complete source. `MutationContractCompiler.TryCompileMutation` climbed only an immediate member-access/invocation chain; a ParenthesizedExpressionSyntax stopped that climb, and the retained-local check also missed the wrapped initializer. Therefore forbidden metadata and escaped builders were silently admitted. This is a diagnostic/fail-closed boundary defect, not a claim of remotely exploitable behavior.

Author and parent were notified with the failing output. Bounded cast and argument-escape fixtures were added to the same isolated project: `/workspace/scratch/judge-mutations/tests/Shalimar.SourceGenerator.Tests/JudgeMutationConventionEscapeTests.cs`. Additional log: `/workspace/scratch/judge-mutations-convention-escapes.log`.

Additional initial-snapshot probes confirmed three more zero-diagnostic/six-artifact escapes: cast-wrapped endpoint receiver followed by metadata, cast-wrapped endpoint initializer assigned to an alias, and passing the registration result to an arbitrary `Wrapper.Decorate` helper that adds metadata. All three valid C# fixtures failed expected rejection. The fourth group-cast fixture initially failed C# compilation because the judge omitted the RouteGroupBuilder namespace; that fixture defect was corrected and is not a product finding.

## Final scoped verdict: PASS after fixes

Final independent replay: **37 passed, 0 failed**, 23.4976 seconds. This includes 25 supplied convention/result-flow regressions and 12 independently authored cases. All six originally confirmed endpoint bypasses now produce diagnostics and zero artifacts. The corrected group-cast rejection probe passes. Generic endpoint filters, filter factories, CacheOutput combinations, inline/retained/detached/nested groups, harmless parenthesized chains, void expression-bodied registrations, and unused local registration results pass their expected positive checks. Namespace/type lookalikes and malicious detached metadata/alias chains reject.

The fix climbs transparent parentheses before examining endpoint/group convention chains, then requires a closed result-flow boundary: standalone statement, proven void method/local-function expression body, or unused local. Casts, arguments, returns and assignment escapes are rejected. The exact framework declaring-type/assembly allowlist and distinct mutation/page group caches remain intact.

An intermediate replay encountered the author's two ISymbol/ReturnsVoid compilation errors and one shadowed-local error. That run established no behavioral results. After the author corrected those errors, the final source built successfully and all 37 tests ran and passed; no judge production fixes were made.

Final replay command is the command above with filter `FullyQualifiedName~MutationConvention`. Final log: `/workspace/scratch/judge-mutations-conventions-final.log`.

Final SHA-256 digests, identical between isolated tested files and the shared source after replay:

| Reviewed file | SHA-256 |
| --- | --- |
| src/Shalimar.SourceGenerator/RouteContractCompiler.cs | 04f76c536e963b388ce795954c3bccfed278e50057a125e213022f284bf3cd85 |
| src/Shalimar.SourceGenerator/MutationContractCompiler.cs | 411dd5494995162033cef8a9e9a1681050d9403dcc37528f212624de9f8d102e |
| tests/Shalimar.SourceGenerator.Tests/MutationConventionTests.cs | e8e6bbd095e13a2760f7cf21de72e9b159bec99a6d6a3012529a7946dc284355 |

No unresolved blocker remains in this bounded compiler-convention re-review. Positive cases assert generation and generated-C# compilation; negative cases assert diagnostic plus complete artifact suppression. These tests do not independently execute endpoint filters, output caching, the POST guard, or runtime schema performance; those belong to the runtime/resource reviews. Input-direction semantics were unchanged by this convention patch and are covered by the earlier separate compiler report.
