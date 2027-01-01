# Independent architecture/package review — PASS (scoped revision)

The revised frozen source passes this architecture and package-delivery review. No unresolved blocker remains in this scope. This is not acceptance of the complete original framework vision, the separate CRM invalid-form/browser review, performance claims, or public deployment.

Reviewed `/workspace/shalimar`, branch `fix/feature-owned-validation`: explicit CLAUDE.md no-Client requirement, feature ownership, Shared bootstrap, release guards, reusable FluentValidation package wiring and limits, and corrected benchmark fixture startup coverage. The judge made no production edits and ran no framework builds, packaging commands or browser lane. Root executed the canonical verifier; the judge independently inspected its results, fresh generated application, package archives and live host process.

## Revision execution and package evidence

`framework-revision.log` completes with `Verify complete` at line 514. It records 493 passing .NET unit tests: Runtime 109, FluentValidation 25, SourceGenerator 304, RoslynAnalyzer 7, MSBuildTasks 11, Vite 14 and CRM 23; the TypeScript suite passed 86 tests. These are root's canonical results, not independently repeated suites.

The same run validates both production benchmark hosts (lines 243 and 290), freshly packs packages, creates the actual dotnet-new application (418), checks its layout before and after build (421 and 473), and passes all 24 production integration browser cases (504). No stale-package-only or source-template-only result is substituted for this delivery evidence.

Independent package/application inspection is recorded in `package-architecture-revision-observation.json`:

- No Client path in the template package and no Client directory in the fresh application.
- Feature-owned HomeProps, ExampleProps, QuoteContracts and QuoteForm present in both package and application.
- Generated routes use Shared/root.tsx; the built manifest contains Shared/main.tsx with no Client entry.
- Fresh application's FluentValidation assembly hash exactly matches the newly packed adapter assembly.
- Adapter package declares Runtime 1.0.0-local, FluentValidation 11.11.0 and Microsoft.AspNetCore.App; the new application references the adapter package.

While the revised integration run was active, PID 25353 was `dotnet exec .../Shalimar.IntegrationApp.dll`; `ss -ltnp` identified it as port 5099's owner. Its log explicitly reports Production. No Vite/Node application server was observed. Node tooling was browser/workspace tooling. Process/listener evidence is in the revision observation JSON; host evidence is `integration-host-revision-observation.txt`. The canonical runner subsequently stopped its owned application.

## Architecture and independent guards

Runtime development entry and production manifest lookup, generated root, Vite entry/proxy, TypeScript roots and template conventions agree on Shared. The runtime has no fallback accepting a legacy-only Client manifest. The actual-host legacy rejection regression is in the passing Runtime suite.

Template routes, quote form/validator/contracts, HomeProps and ExampleProps live in Features. CRM models, validators, normalization, screens, forms and details are feature-owned. Shared retains bootstrap, shell, transport, generic fields/editor composition and demo persistence. It does not contain the former application-wide views/forms implementation collection.

Ten independent disposable guard fixtures passed (`check-layout-guards.py`, `layout-guard-results.json`), rerun after feature DTO paths became required: valid source/unbuilt/built layouts accept; Client directory, legacy generated root, legacy-only or mixed manifests, nested Client directory, Shared/views and Shared/forms.tsx reject. The actual source architecture guard also passed. These targeted guard executions supplement the real fresh-template checks; they do not prove all possible architectural violations are automatically detectable.

## Missed benchmark scope and correction

The prior architecture acceptance missed both benchmark production fixture manifests. They still selected Client/main.tsx and their actual hosts failed startup. `benchmark-runtime-red.log` and `benchmark-mutation-red.log` preserve that real failure. The former canonical suite did not exercise those fixtures, so its earlier PASS could not establish their compatibility. That was a coverage omission, not stale historical output.

Both active Program.cs fixtures now declare Shared/main.tsx. `scripts/validate-benchmarks.ps1` runs both Release fixtures in validate mode, checks native exit status and throws on failure. `scripts/test.ps1` invokes the gate in its unit lane, which the canonical verifier executes. Both implementations start real Production hosts, exercise representative fixture payloads and skip measurement loops in validate mode. The revised canonical log confirms both ran successfully with empty timing arrays. These results prove fixture startup/functional compatibility only; no performance numbers are newly certified.

An independent audit of active src, samples, scripts, benchmarks and tests found no remaining positive Client entry configuration. Remaining strings in those locations are rejection checks. Archived CRM reviews and evidence probes retain Client references for their expressly identified prior commits/images; their historical results do not establish present-source compatibility.

## Reusable adapter and documented limits

Shalimar.FluentValidation is a separate net10 package in the solution, pack list and canonical test lane. The template uses its PackageReference and feature-owned QuoteValidator; CRM uses its project reference and feature validators. Scoped IMutationValidator<T> registration remains the integration point. Fresh package restore/build and production validation passed.

The adapter runs real asynchronous FluentValidation rules, keeps path/code/message, maps serializer member names to escaped JSON Pointers and propagates cancellation. Revised mapping follows registered polymorphic instances, adds $values for discriminator-bearing enumerable envelopes, caches traversal and disposes enumerators. The revised canonical suite passes 25 adapter tests. The separate quality judge owns deeper semantic/adversarial acceptance of this mapping correction; this review confirms package delivery and documentation alignment, not exhaustive correctness for arbitrary FluentValidation rules.

Documentation explicitly states unresolved overrides and dictionary enumeration indexes fail rather than invent keys; undeclared subtype fallback remains unsupported. Arbitrary rule translation to JavaScript, generated Zod/defaults, deferred/streamed data, automatic mutation hooks/cache invalidation and SSE are not claimed complete. The README separates implemented foundations from unfinished original-vision capabilities.

## Reviewed identities

Package and complete source identities are captured in `package-architecture-revision-observation.json`. Reviewed source hashes:

| File | SHA-256 |
| --- | --- |
| scripts/assert-application-layout.ps1 | 7f0471e455ef858b24abf43cf34e7ebf26da9fc8a2577f1e6d422c07ae1026ba |
| scripts/verify-architecture.sh | 8e82a574cae36bd4a30cf0def9e97cd8e470cfd367985e29347ec6fc67212a0c |
| scripts/validate-benchmarks.ps1 | 2d97c964ff900d2efe7689e09e89a52085b62154a78fddca08a494e80d990c39 |
| scripts/test.ps1 | 78372bda9422255e8302e7d2c428e06bbe1c0c956d783ff5389aee2a6bf6cf37 |
| benchmarks/Shalimar.Runtime.Benchmarks/Program.cs | d1a0cfd71a03a1dd5cd92e5bd2a03d25bbfa33dcf73cefe7b395c60dc4bcad3a |
| benchmarks/Shalimar.Mutation.Benchmarks/Program.cs | 21c89b90daa2a9d5ef8f8105c86e1520ced2c1be9e564d4da369609632b7896f |
| src/Shalimar.Runtime/ShalimarAssets.cs | c1b47d5e10ce3335ae5a23c20fb766a8e1ce99692583033d1c1bee67a45bd074 |
| src/Shalimar.FluentValidation/ShalimarValidator.cs | 968cf3f38138b56b15118367bd0a1a1313a1dd6549f62bbd7cb166617c8d9bfb |
| docs/fluent-validation.md | 894141aae4c2a8454f46640e6616938be3e2d8893ff3af0d3341e0520a5a0e16 |

Fresh package SHA-256:

- Shalimar.FluentValidation: `119d543f5e16d7dc991135e2b880e1ba6418428150d2e6a4640e853d71f4eca6`
- Shalimar.Templates: `1ed7c20d29a39b44906cd5a85096e3f86b57434a179ad0733aa8db96b89e08b1`
