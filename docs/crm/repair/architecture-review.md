# Independent architecture/package review — PASS (scoped)

The frozen repair satisfies the reviewed architecture and package-delivery requirements. No unresolved blocker remains in this scope. This is not a declaration that the broader framework vision is complete, nor a substitute for the separate invalid-form interaction review.

Reviewed `/workspace/shalimar` on `fix/feature-owned-validation`: CLAUDE.md requirements, Shared bootstrap migration, feature ownership, release guards, reusable FluentValidation adapter, packaging and documented limits. The judge made no production edits, ran no framework build/test/packaging commands, and used no browser lane. Canonical execution below belongs to root; the judge independently inspected its log, generated app, package archives and live host process.

## Architecture and hosting

Runtime development entry, production manifest lookup, generated virtual root, Vite proxy convention, template stub, TypeScript roots and Vite entry agree on Shared/main.tsx and Shared/root.tsx. Production runtime has no fallback for a legacy-only Client manifest. The actual-host legacy manifest rejection regression is included in the final unfiltered Runtime suite, which passed all 109 cases.

Template routes, quote form/validator/contracts, HomeProps and ExampleProps are owned by Features directories. CRM routes import feature-local screens; models, validators, normalization, forms and details live in the corresponding features. Shared provides bootstrap, shell, transport, generic field/editor composition and demo persistence, rather than relocated screen/form implementations.

Two observed issues were resolved before final packaging: an empty CRM Client directory, and template HomeProps/ExampleProps remaining at application root. Both DTOs moved to their features; the fresh-app guard now requires those paths and feature-owned QuoteContracts. All are present in the final generated application.

Production serving was observed directly: PID 16718 was `dotnet exec .../Shalimar.IntegrationApp.dll`, and `ss -ltnp` identified it as port 5099's owner. Its log reports Production. No Vite/Node application server was observed; Node tooling was Playwright and workspace infrastructure. The CRM container's final image is ASP.NET with a dotnet entrypoint; Node/Bun occur in build stages. No container image was independently built here.

## Guards and actual fresh template

Ten independent disposable-fixture checks passed, rerun after feature-contract paths were added:

- Valid unbuilt/built Shared layouts and clean repository layout accepted.
- Client directory, legacy generated root, and legacy-only/mixed Shared-Client manifests rejected.
- Nested Client directory and centralized Shared/views or Shared/forms.tsx rejected.

Evidence: `check-layout-guards.py` and `layout-guard-results.json` in this directory. The actual source guard passed (`architecture-source-current.log`). Synthetic fixtures are not substituted for packaging evidence.

Root's canonical `framework-final.log` completed with `Verify complete` at line 422. It records actual dotnet-new success (325–326), fresh layout assertion (329), post-build assertion (381), and **24/24 production integration browser tests** (412). The runner starts a Production dotnet application and stops its owned process afterward.

Independent read-only inspection of the fresh app and packages confirmed:

- No Client directory in the app and no Client path in the template nupkg.
- Feature-owned HomeProps, ExampleProps, QuoteContracts and QuoteForm present.
- Actual generated route root is Shared/root.tsx.
- Built manifest contains the application entry Shared/main.tsx, with no Client entry.

Package digests, nuspecs, app/project/manifest observations and process evidence are in `package-architecture-observation.json`. Host log excerpts are in `integration-host-observation.txt`.

## Reusable FluentValidation package

Shalimar.FluentValidation is a separate net10.0 package included in the solution, pack list and canonical unit-test list. CRM uses its project reference; the fresh template uses its PackageReference and derives QuoteValidator from ShalimarValidator<T>. Scoped IMutationValidator<T> registration remains the integration point.

The freshly produced nupkg declares Shalimar.Runtime 1.0.0-local and FluentValidation 11.11.0 dependencies plus Microsoft.AspNetCore.App. Fresh template restore/build and production validation tests succeeded with this package wiring, beyond source-project compilation alone.

The adapter executes real RuleFor/RuleForEach rules, preserves path/code/message, derives JSON names from fixed serializer metadata, maps nested/indexed collection paths and included/inherited members, escapes JSON Pointer segments, and forwards cancellation. All 12 adapter tests passed in the canonical run. Unresolvable CLR overrides and dictionary enumeration indexes explicitly fail instead of inventing keys.

`docs/fluent-validation.md` explains limits: derived-only polymorphic paths are not inferred from runtime instances; overrides must resolve as CLR paths; arbitrary rule translation to JavaScript, generated Zod and form defaults are not supplied. README explicitly distinguishes implemented foundations from the original vision and unfinished deferred/streamed data, automatic mutation hooks/cache invalidation and SSE. This reusable server adapter does not establish those broader generation capabilities.

## Evidence scope

Root's final canonical run passed Runtime 109, FluentValidation 12, SourceGenerator 304, RoslynAnalyzer 7, MSBuildTasks 11, Vite 14, CRM HTTP/domain 23 and integration browser 24 tests. These are the canonical runner's results, not independently repeated suites. This review accepts architecture and package delivery only; CRM invalid-form UX and full framework vision completion are not asserted here.

Final reviewed hashes:

| File | SHA-256 |
| --- | --- |
| scripts/assert-application-layout.ps1 | 7f0471e455ef858b24abf43cf34e7ebf26da9fc8a2577f1e6d422c07ae1026ba |
| scripts/verify-architecture.sh | 8e82a574cae36bd4a30cf0def9e97cd8e470cfd367985e29347ec6fc67212a0c |
| src/Shalimar.Runtime/ShalimarAssets.cs | c1b47d5e10ce3335ae5a23c20fb766a8e1ce99692583033d1c1bee67a45bd074 |
| src/Shalimar.FluentValidation/ShalimarValidator.cs | d2a4c2f47529c716108e8e29f1bc3b1efe12cacfe361412cd8aff6d3c2537edd |
| docs/fluent-validation.md | 7ce4f3aec1190355b7aaf25458f28e1ca166b6832d9e54f06f8d9e18066aa81d |
