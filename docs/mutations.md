# Typed mutation contracts

A Shalimar mutation is a POST with generated input, success, and domain-rejection
contracts. The endpoint owns binding and checks the deployment, antiforgery token,
JSON structure, conversion, and optional business validation before application
endpoint filters or its handler. Authentication and authorization remain ordinary
ASP.NET middleware policies.

## Declare the operation once

```csharp
builder.Services.AddShalimar<AppContextModel>(options => { /* context factory */ });
builder.Services.AddScoped<IMutationValidator<CreateOrder>, CreateOrderValidator>();
var app = builder.Build();
app.UseShalimar();
app.UseAuthentication();
app.UseAuthorization();
app.MapShalimarMutationTokenEndpoint();
app.MapMutation<CreateOrder, OrderCreated, OrderRejected>(
    "createOrder", "/orders/{account}",
    async (request, http, cancellationToken) =>
    {
        var service = http.RequestServices.GetRequiredService<OrderService>();
        return await service.CreateAsync(request, http.User, cancellationToken);
    }).RequireAuthorization();
```

The handler returns `ValueTask<MutationResult<TSuccess,TError>>`. Use
`MutationResult<TSuccess,TError>.Success(value)` or `.Rejected(error)`; neither
payload root may be null. There is no arbitrary `IResult` escape hatch. The fixed
response profile serializes the declared payload type, just as pages serialize
their declared props type.

Operation names and routes must be constant, unconditional declarations. Supported
groups, parameters, and constraints use the existing route compiler. Mutations do
not become page routes. Keep endpoint conventions in the registration chain; vary
access through authorization policies.

Named ASP.NET endpoint filters, filter factories, and cache conventions are supported,
including route groups; mutation output caching remains disabled. Registration results
may not escape through arbitrary decorators, casts, returned builders, assignments,
or retained aliases. These forms could change routing after analysis, so they produce
diagnostics instead of guessed contracts. Ordinary parenthesized registration chains
remain supported. The runtime independently enforces POST before invoking filters.

The compiler emits `MutationContracts`, executable `mutationPaths`, and a C#
assembly catalog containing immutable input schemas. The runtime uses the catalog
from the host's `ApplicationName` assembly and verifies operation, route, and CLR
types before execution. Declare registrations in that application compilation;
discovery across separately compiled endpoint libraries is not implemented.
Unsupported contracts produce diagnostics and suppress all generated artifacts.

## Input is a separate direction

Input contracts describe writable or constructor-bound fields rather than response
getters. They support nested/recursive DTOs, closed generics, nullable values,
arrays, verified collection factories, dictionaries, enums, built-in scalar
representations, and supported tagged polymorphism. Input and output declarations
have independent identities.

The profile fixes camelCase, case-sensitive names, unknown/duplicate-property
rejection, required constructor parameters, nullable annotation enforcement, and
out-of-order polymorphic metadata. Ambient ASP.NET JSON settings cannot change it.
Constructor parameters bind CLR member names, even with `JsonPropertyName`.
Read/write ignore and number-handling attributes have separate semantics.

Generated structural validation closes the serializer's collection/generic
nullability gap: `[null]` is rejected for `List<string>`. It also checks declared
requiredness, nested fields, and tagged shapes. System.Text.Json then checks CLR
conversion, scalar formats, and numeric ranges. Syntactically valid values that cannot bind
(for example an empty DateOnly, invalid GUID, fractional integer, or out-of-range
number) return HTTP 422 `validation` with a sanitized `conversion` error. When
its serializer path uniquely matches the submitted JSON, the error uses that
field's JSON Pointer, including array indexes and escaped property names. Missing,
ambiguous, or over-budget path resolution produces a root error (`path: ""`),
which forms must show in their error summary. Exception messages and submitted
values are never included. Malformed JSON remains HTTP 400 `invalid` with code
`malformed_json`; structural validation remains unchanged. TypeScript `number` and `string`
do not encode every CLR range or format.

Built-in string-enum converters accept more input spellings than they emit,
including case-insensitive names and comma combinations. Their input type is
`string | number` when integer values are allowed; STJ validates the value.
Output contracts retain their canonical enum literals.

Use `[JsonConverter(typeof(ShalimarEnumConverter<TEnum>))]` for a closed domain.
The compiler emits exact declared-name unions in both directions and uses the same
literals in the generated runtime input schema. The strict converter rejects numeric
fallback, case folding, whitespace, and comma combinations. Flags, aliases, empty
enums, and custom JSON member names are unsupported and suppress all artifacts.

**Omission and null are different.** A non-required setter may be omitted and retain
its constructor/initializer default, including null. Use C# `required`,
`JsonRequired`, or a required constructor parameter when a field must be supplied.
The schema validates submitted JSON; it cannot prove invariants in arbitrary
constructor/setter code. Business validation owns those invariants.

Arbitrary converters, unsupported construction/populate semantics, extension data,
and unverified metadata fail closed. Tagged dictionaries require an abstract base
and a discriminator assignable to the dictionary value type; otherwise TypeScript
cannot express the reserved-key rule without admitting invalid values.

## Business validation and resource bounds

For FluentValidation, prefer `ShalimarValidator<TRequest>` from the
[`Shalimar.FluentValidation` package](fluent-validation.md). Declare
`RuleFor`/`RuleForEach` expressions and register the validator as scoped
`IMutationValidator<TRequest>`. The adapter derives field paths from the fixed
JSON contract; applications do not handwrite path strings for those rules.

Register a scoped `IMutationValidator<TRequest>` for additional rules. Its async
`ValidateAsync(request, http, cancellationToken)` returns
`IReadOnlyList<MutationValidationError>`, with `path`, `code`, and `message`.
Paths are JSON Pointers, such as `/lines/0/quantity`; escape `~` as `~0` and `/` as
`~1` in names or dictionary keys. The empty path denotes the root.

Structural validation is mandatory; business validation is optional. No client
validator or FluentValidation translation is implied. Validators should be
side-effect free: rejection prevents the handler, not actions already performed
by a validator or upstream middleware.

The default body limit is 1 MiB and depth limit is 64, including chunked requests.
Configure them through `AddShalimarMutations(options => ...)`. Cancellation reaches
body reads, validation, the handler, serialization, and response writing.

## Call through generated types and paths

```ts
import { createMutationClient } from '@shalimar/runtime'
import type { MutationContracts } from '@generated/shalimar-types.g'
import { mutationPaths } from '@generated/shalimar-paths.g'

const mutations = createMutationClient<MutationContracts>(mutationPaths)
const outcome = await mutations.execute('createOrder', {
    params: { account: 'personal' },
    input: { /* compiler-checked request */ },
    signal: controller.signal,
})
if (outcome.kind === 'success') {
    // Refresh or navigate explicitly when the application wants to.
}
```

Each call takes `params`, including `{}` for parameterless operations. For
`UsePathBase("/portal")`, pass `{ basePath: '/portal' }`. `tokenPath` overrides the
application-relative token route. The client reads the original page's deployment
version by default; a custom integration can supply `assetVersion`. It never
silently upgrades that version after a deployment.

Bind one client per browsing context. Token GETs are serialized within that client
to prevent competing first-use antiforgery cookies; POSTs remain independent and
may complete in any order. Separate tabs or clients can still change shared
cookies/identity, in which case an affected invocation is safely blocked.

The client obtains a fresh ASP.NET identity-bound antiforgery token for each call
from `/_shalimar/mutation-token`. That GET sets/stores the cookie and returns an
opaque request token plus current deployment version. All mutations, including
anonymous ones, require a valid token and cookie. Token and mutation responses
are private and uncached.

POSTs use `application/vnd.shalimar.mutation.v1+json` for both `Accept` and
`Content-Type`, with `X-Shalimar-Version` and `X-Shalimar-CSRF`. The client uses
same-origin credentials, `no-store`, and manual redirects.

## A lost response is not a rollback

The client returns a discriminated outcome:

| Kind | Meaning |
| --- | --- |
| `success` | A matching HTTP 200 envelope supplied `data`. |
| `rejected` | A matching HTTP 409 domain envelope supplied `error`. |
| `validation` | A matching HTTP 422 envelope supplied structured `errors`. |
| `incompatible` | Token/endpoint reported an incompatible deployment before this invocation's handler. |
| `blocked` | A recognized protocol gate rejected the request before the handler. |
| `not-dispatched` | The POST was not sent: cancellation, input/configuration, or token failure. |
| `unknown` | POST dispatch started, but a trustworthy outcome was not obtained. |

Each envelope is checked for protocol, operation identity, status, and deployment.
Non-protocol authentication failures, redirects, malformed responses, and server
errors after dispatch remain `unknown`, with a reason/status where available.
Cancellation after dispatch is also `unknown`: the server may already have
committed. Concurrent calls keep independent results and signals.

The client never retries, follows a mutation redirect, navigates to the POST URL,
or replays after version mismatch. Applications must reconcile uncertain writes
using authoritative state before deciding whether another submission is appropriate.
This foundation does not provide exactly-once delivery, transactions, idempotency
keys, optimistic updates, uploads, or offline replay.

Endpoint filters run only after the gate. They must invoke `next` once and return
its original typed result; result substitution and double invocation fail closed.
Middleware and handlers remain trusted application code. Complete response
serialization precedes output, so serialization failure cannot publish a partial
success; it also cannot undo an earlier application write.

The starter calculates a quote using a nested request and server business validation;
it does not persist an order. Browser tests additionally exercise authenticated
side effects and connection loss after a recorded write.
