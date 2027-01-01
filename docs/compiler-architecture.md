# Compiler architecture and extension rules

The compiler publishes one coherent artifact set for the supported profile in
[contracts.md](contracts.md). Unsupported input produces diagnostics and no artifacts.
This is a contract compiler, not a general interpreter of C# serializer or endpoint code.

## Incremental input projection

`ContractInput` derives a comparable source shape before semantic contract analysis.
It retains declaration tokens, attributes, initializers, constants, imports, and complete
registration scopes containing an `AsComponent`, `AddShalimar`, or `MapMutation` invocation. Unrelated method, accessor,
and expression-body implementations are omitted from the shape. Local functions inside
retained registration scopes remain intact: they may capture or mutate route receivers.

A shape change recompiles the whole contract set. This deliberately covers cross-file
DTOs, base types, constants, and shared declarations; it is not per-DTO dependency tracking.
An unrelated executable-body edit can reuse successful artifacts. Comments and formatting
usually do not alter the token shape, but directive text, absolute offsets, and position
relative to retained tokens are recorded even inside omitted bodies. Relative position
matters when whitespace moves a declaration across a directive at an unchanged offset.
Malformed syntax uses the complete source text so parser recovery
cannot hide a change.

Equality also includes tree paths and parse options, compilation options and assembly
name, and metadata reference identity. A file path alone does not identify a reference's
contents or aliases. Tree shapes are cached with weak syntax-tree keys within the owning
generator pipeline. There is no process-global cache of compilations or semantic symbols.

Successful generated files have no diagnostic locations to remap. Error reporting also
observes the current compilation. If a stored diagnostic points to a replaced source tree,
contract analysis runs again against current trees before reporting it. Moving an error
with an otherwise irrelevant edit must never leave its location attached to old source.

## Semantic analysis sessions

`RouteCompilationSession` owns semantic models and resolvers for one compilation.
Application-context registration analysis reuses these semantic models and compiles
its root with the same `TypeContractCompiler` used for props. It introduces no separate
serialization model or process-global cache.
Each resolver indexes identifier occurrences once per syntax tree, then lazily binds
uses by spelling and symbol. Successful and failed local receiver analyses are cached
separately for groups and endpoints. Repeated uses of a shared `MapGroup` do not rescan
and rebind its whole file. Same-named locals in different scopes remain distinct.

The session is a sequential analysis context, not a shared concurrent or global service.
Cancellation reaches syntax scans, semantic queries, recursive receiver resolution,
route intersection, indexing, type graph analysis, and emission. Cancellation is allowed
to propagate; it must not be converted into a contract diagnostic or partial publication.

## Conflict indexing and precedence

`RouteConflictIndex` is a segment trie. Literal edges compare case-insensitively, and
parameter edges represent client wildcards. Terminal optional/defaulted parameters have
both omitted and present alternatives. A terminal catch-all accepts every suffix from its
node. Candidate IDs are deduplicated and sorted by insertion order before reporting.

The trie prunes candidates, including disjoint literals after parameter prefixes.
`RouteCompatibility` still performs exact language-intersection checks and applies the
narrow precedence exceptions documented in the routing support profile. ASP.NET
constraints cannot narrow the client language because TanStack does not enforce them.
No overlapping candidate may be omitted merely to improve performance. Work can still
be quadratic when the input genuinely has quadratically many conflicting route pairs.

The index test generates every valid shape up to three segments over two literals plus a
case variant, required parameters, and terminal optional/default/catch-all parameters.
Forward, reverse, and seeded shuffled insertion orders must produce the same ordered
conflicts as exhaustive comparison. Separate tests prove pruning for distinct literal
suffixes both before and after parameter segments.

## Wire model and emission

`TypeContractCompiler` resolves Roslyn symbols and supported System.Text.Json metadata
into structured `WireType` nodes: primitives, references, literals, arrays, maps, unions,
intersections, objects, properties, and named declarations. Nullable and number-handling
operations transform that model. `TypeScriptWireEmitter` controls TypeScript spelling,
quoting, grouping, and declaration output. Do not infer semantics by rewriting emitted
TypeScript strings.

Separate compiler instances describe input and output directions under their fixed
serializer profiles. `InputTypeContractCompiler` owns construction, writable/constructor
members, presence, and input attribute semantics. Both directions share the wire model
and emitter, while names and symbol caches remain separate. Mutation request/result roots
join the same all-or-nothing publication; mutation routes do not enter page trees.

`MutationContractEmitter` lowers input graphs into immutable C# schemas as well as
TypeScript. The application-owned catalog binds operation names/routes/CLR types to
schemas. Runtime JSON validation precedes STJ conversion. Tagged unions retain explicit
discriminator metadata so late metadata selects one branch before recursive descent;
speculatively validating every variant can make small recursive inputs exponentially
costly. The graph cannot prove arbitrary constructor/setter behavior or business invariants.

Neither direction executes arbitrary converters or guarantees numeric precision beyond
JavaScript's representation. Unsupported metadata fails explicitly. See
[mutation contracts](mutations.md) for presence, conversion, and supported boundaries.

`RouteContractEmitter` consumes resolved route contracts without semantic-model queries.
`RouteParameterRules` centralizes admitted parameter kinds, generated C#/TypeScript types,
and client rejection predicates. Server default parsing and language-specific validation
remain explicit code and require parity tests when a rule changes.

## Extending the compiler

1. Define the wire or route behavior and its unsupported boundary before adding syntax.
2. Add a semantic model representation and actionable rejection diagnostics. Preserve
   all-or-nothing generation and deterministic ordering.
3. For wire changes, test actual System.Text.Json output, generated C# and strict
   TypeScript, including nullability, escaping, recursion, and unsupported metadata.
4. For routing changes, compare generated helpers and actual ASP.NET/TanStack selection.
   Expand exhaustive trie equivalence when the supported route grammar changes.
5. For incremental changes, use retained-driver edits covering cross-file declarations,
   registration scopes, directives, options, references, unrelated bodies, and moved errors.
6. For build changes, exercise stale-output rejection, failed builds, repair, and no-op
   timestamps through the real MSBuild targets. Source-generator cache tests cannot prove
   filesystem freshness.

Use the repository verification scripts before delivery. Performance claims need measured
workloads, including shared-group and unrelated-edit cases; the incremental-generator
interface alone is not evidence of low edit latency.
