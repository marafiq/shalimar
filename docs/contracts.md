# Contract compiler

Shalimar compiles `.AsComponent<TProps>()` declarations into a single contract set:
C# URL helpers, TypeScript wire types, TypeScript URL helpers, route definitions,
and TanStack virtual routes. A route or type error suppresses the entire set.
The build fails rather than substituting `/`, inventing a type name, or emitting `any`.

The profile below describes component routes and response serialization.
`MapMutation<Request,Success,Error>` joins the same atomic artifact set with separate
[input contracts, generated runtime schemas, and mutation URL builders](mutations.md).

## Compilation model

1. Resolve the actual Shalimar extension method symbol (unrelated methods named
   `AsComponent` are ignored).
2. Resolve the endpoint receiver and constant ASP.NET route/group declarations.
3. Construct component contracts and check client-route/name conflicts.
4. Walk the complete reachable props and configured application-context graphs using Roslyn symbols and JSON metadata.
5. Emit deterministic artifacts only when every contract is valid.
6. Bind extraction to a successful compilation fingerprint, then publish the complete
   artifact set from this generator's output directory.

Incremental processing compares a projection of declarations and complete registration
scopes. Changes to relevant declarations conservatively recompile the whole contract
set; unrelated executable-body edits can reuse successful artifacts. Directives,
compiler/parse options, and metadata references remain inputs. Diagnostics attached to
replaced source trees are recomputed against the current compilation. See
[compiler architecture](compiler-architecture.md) for the exact cache and extension boundaries.

Generated declarations use collision-safe, encoded fully qualified CLR identities.
Constructed generics receive distinct declarations. Recursive references reuse the
same declaration; unbounded expanding generic graphs produce a diagnostic.
Generated names are implementation identifiers. The stable `ComponentProps` map
provides consumer access without depending on encoding details:

```ts
import type { ComponentProps } from './Generated/shalimar-types.g'
type HomeProps = ComponentProps['homeProps']
```

Map keys match the generated URL helper keys (the props name with its first character
lowercased). The starter template consumes this map instead of duplicating its props
shape in TypeScript.

`AddShalimar<TContext>()` also generates a stable `ApplicationContext` alias through
the same wire compiler, including nested, generic, nullable, and attributed members.
Only the actual Shalimar registration symbol participates. Conflicting context types
produce `SHALIMAR104` and suppress every artifact. With no registration in the current
compilation, the alias is `never`; a library cannot invent the consuming application's
context. Register the context in the application compilation that emits client contracts.
The runtime permits one registration per service collection.

## Serialization profile

The contract describes **response JSON** under Shalimar's default
`System.Text.Json` profile: camelCase property names, public readable properties,
fields explicitly marked `JsonInclude`, default built-in converters, and supported
per-member attributes. It does not describe the CLR's in-memory representation or
promise that TypeScript can prove a runtime object obeys nullable annotations.
Request deserialization uses the separate fixed [mutation input profile](mutations.md).

Supported shapes include primitives, nullable value/reference types, nested and
recursive classes/records/structs, inherited members, closed generics, one-dimensional
arrays, generic collections, string-keyed and supported built-in-key dictionaries,
GUID/date/time/URI/version strings, base64 byte buffers, enums, JSON values, and
explicitly tagged polymorphic hierarchies. JSON names, ignores, supported number
handling, and supported enum converters affect the emitted wire shape.

Tagged enumerable hierarchies include the serializer's discriminator/`$values`
envelope, while untagged concrete base values remain arrays. Tagged dictionaries
include discriminator values in their index signature. Dictionary data can itself use
the discriminator key: after JSON parsing that property's type is the dictionary
value type or tag, rather than an unconditional literal discriminator. This models
actual JSON behavior without claiming a stronger narrowing guarantee.

Numeric enums include unnamed numeric values. String enum converters include
integer fallback; flags may serialize combinations and therefore require a broader
string type. Dictionaries have string JSON keys regardless of CLR key type.

For a finite domain, use the framework-owned strict converter:

```csharp
[JsonConverter(typeof(ShalimarEnumConverter<DealStage>))]
public enum DealStage { Lead, Qualified, Proposal, Negotiation, Won, Lost }
```

It accepts and emits only exact declared CLR names. Both generated input and output
types are finite literal unions, with no `string` or `number` fallback. Unknown
names, numeric tokens, case variants, whitespace, and comma combinations are rejected.
Flags, aliases, empty enums, and `JsonStringEnumMemberName` attributes fail compilation;
the converter also rejects these definitions when used outside generated contracts.
Undefined enum values cannot be serialized. Nullable members, collections, property
attributes, and dictionary keys use the same strict conversion. Dictionary index
signatures remain string keyed; runtime key validation enforces the declared names.
This converter is an explicit verified contract, not arbitrary converter inference.

`long`, `ulong`, and `decimal` use JSON numbers by default. JavaScript `number`
cannot preserve every CLR value. Use a string-valued wire DTO or supported
`JsonNumberHandling.WriteAsString` for exact identifiers and monetary values.
Generated TypeScript does not silently promise lossless numeric transport.

Arbitrary converters (including custom subclasses of `JsonConverterAttribute`), unknown `object`/`dynamic` shapes, open generics, multidimensional
arrays, non-generic collections, and unsupported serialization metadata fail with
`SHALIMAR103`. A custom converter must eventually supply an explicit verified wire
contract; inspecting arbitrary converter code is not a sound substitute.
Custom global serializer options/resolvers are outside this profile. Do not replace
the runtime serializer profile while continuing to rely on these declarations.

`RenderComponent` checks its generic props type against the endpoint's declared
props type and rejects a null root. It does not validate every nested runtime value
or intercept arbitrary custom `IResult` responses. Use the framework rendering path
for component responses.

## Routing

Component endpoints use `MapGet` with compile-time constant patterns. Inline groups
and statically resolvable, non-reassigned local groups are supported. Explicit
`WithJsxFile` metadata selects a project-relative TSX module; otherwise the convention
is `Features/<Props name without Props>/route.tsx`.

Whole-segment parameters, terminal optional/defaulted parameters, and catch-all
parameters produce encoded C# and TypeScript URL helpers. Supported constraints
include `int`, `long`, `bool`, `guid`, `double`, `float`, `decimal`, and `alpha`.
TypeScript long route arguments use `bigint`; decimal route arguments use decimal
strings so URL construction does not first round through JavaScript numbers.

Runtime route expressions, unresolved builder indirection, complex segments, and
unverified constraints fail with `SHALIMAR101`. Conflicting client-route shapes or
component helper names fail with `SHALIMAR102`. A segment trie narrows candidate pairs; exact intersection still checks
client path patterns with optional/default and catch-all segments included. Constraints
cannot narrow client matching because TanStack does not evaluate ASP.NET constraints.

Overlapping routes are accepted only for tested precedence categories: equal segment
counts, identical unconstrained prefixes, and a final literal versus parameter/catch-all,
or a required parameter versus catch-all. For example, `/users/new` alongside
`/users/{id}` and `/users/{id}` alongside `/users/{**rest}` are supported. Other
intersections, including constrained alternatives and optional-versus-required pairs,
fail explicitly. Disjoint patterns remain supported. Additional precedence categories
need actual ASP.NET and TanStack matching tests before admission. Explicit
`WithOrder` on component endpoints or groups is rejected, including order zero: the
client router cannot express ASP.NET endpoint ordering, so precedence proofs apply
only to the default ordering.

Double-star helper arguments must not begin with `/`. Both C# and TypeScript reject
such inputs so a local root catch-all cannot become a protocol-relative external URL.
The route parity tests use pinned TanStack React Router 1.172.1 and virtual-file-routes
1.162.1, also selected by the template.

Arbitrary endpoint conventions that mutate the route or response after registration
cannot be inferred by this compiler. Likewise, generated client navigation metadata
does not implement a data-fetch/navigation protocol by itself.

## Build freshness

Contract extraction requires `EmitCompilerGeneratedFiles=true`. A fingerprint covers
compiler source, references, analyzers, configuration files, project inputs and relevant
compiler settings. Changed inputs or missing generated outputs invalidate the completion
marker and force compilation; failed compilation cannot establish a new marker.
Standalone extraction requires a marker matching the current inputs. An unchanged build
can reuse valid artifacts without rewriting their timestamps.

Process-level MSBuild regressions cover disabled emission and recovery, invalid builds
followed by explicit extraction, missing output repair, no-op builds and rebuilds. This
is a build freshness guarantee, not a transaction across arbitrary filesystem failures.

## Verification

Run the repository's canonical workflow:

```sh
bash scripts/bootstrap.sh
export PATH="$HOME/.dotnet:$HOME/.bun/bin:$HOME/.pwsh:$PATH"
bash scripts/verify.sh
```

Generator tests compile real ASP.NET declarations, compile generated C#, compile
TypeScript in strict mode, execute URL helpers in both languages, and compare actual
`System.Text.Json` fixtures with generated contracts. Negative cases require both an
error diagnostic and zero generated artifacts. Extraction tests reject incomplete,
duplicate, and out-of-directory outputs. The integration pipeline packages the
framework, creates an app from the template, builds its assets, and runs browser tests.

Retained-driver tests cover source projection and current diagnostic locations.
A generated bounded route corpus compares trie conflict results with exhaustive
intersection in multiple insertion orders. Session tests cover shared groups,
shadowed locals, escapes/reassignment, and cancellation.

These checks establish tested behavior for the published surface, not a claim of
universal support for every CLR serializer or every ASP.NET routing customization.
