# Contract compiler

Shalimar compiles `.AsComponent<TProps>()` declarations into a single contract set:
C# URL helpers, TypeScript wire types, TypeScript URL helpers, route definitions,
and TanStack virtual routes. A route or type error suppresses the entire set.
The build fails rather than substituting `/`, inventing a type name, or emitting `any`.

## Compilation model

1. Resolve the actual Shalimar extension method symbol (unrelated methods named
   `AsComponent` are ignored).
2. Resolve the endpoint receiver and constant ASP.NET route/group declarations.
3. Construct component contracts and check client-route/name conflicts.
4. Walk the complete reachable props graph using Roslyn symbols and JSON metadata.
5. Emit deterministic artifacts only when every contract is valid.
6. Extract the complete artifact set from this generator's output directory.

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

## Serialization profile

The contract describes **response JSON** under Shalimar's default
`System.Text.Json` profile: camelCase property names, public readable properties,
fields explicitly marked `JsonInclude`, default built-in converters, and supported
per-member attributes. It does not describe the CLR's in-memory representation or
promise that TypeScript can prove a runtime object obeys nullable annotations.
Request deserialization requirements are a separate concern.

Supported shapes include primitives, nullable value/reference types, nested and
recursive classes/records/structs, inherited members, closed generics, one-dimensional
arrays, generic collections, string-keyed and supported built-in-key dictionaries,
GUID/date/time/URI/version strings, base64 byte buffers, enums, JSON values, and
explicitly tagged polymorphic hierarchies. JSON names, ignores, supported number
handling, and supported enum converters affect the emitted wire shape.

Numeric enums include unnamed numeric values. String enum converters include
integer fallback; flags may serialize combinations and therefore require a broader
string type. Dictionaries have string JSON keys regardless of CLR key type.

`long`, `ulong`, and `decimal` use JSON numbers by default. JavaScript `number`
cannot preserve every CLR value. Use a string-valued wire DTO or supported
`JsonNumberHandling.WriteAsString` for exact identifiers and monetary values.
Generated TypeScript does not silently promise lossless numeric transport.

Arbitrary converters, unknown `object`/`dynamic` shapes, open generics, multidimensional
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
component helper names fail with `SHALIMAR102`. Constraint-overloaded routes that
collapse to the same client route are rejected. This supported grammar is deliberate;
additional ASP.NET routing constructs need behavioral parity tests before admission.

Arbitrary endpoint conventions that mutate the route or response after registration
cannot be inferred by this compiler. Likewise, generated client navigation metadata
does not implement a data-fetch/navigation protocol by itself.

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

These checks establish tested behavior for the published surface, not a claim of
universal support for every CLR serializer or every ASP.NET routing customization.
