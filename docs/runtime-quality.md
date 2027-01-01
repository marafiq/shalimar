# Runtime foundation review

The reviewed foundation connects generated C# contracts to immediate browser page
navigation. It uses the same authenticated ASP.NET GET endpoint for HTML and JSON,
one declared-type serializer, a generated application-context contract, and one
versioned envelope. Mutations, deferred data, streaming, SSE, and React server-side
rendering remain outside this scope. See [the protocol](runtime-protocol.md).

## Independent review

Three independent reviewers covered different failure modes:

- **Server quality and maintainability:** reviewed the context compiler and runtime,
  including the pooled-buffer optimization. Accepted the separation of startup
  assets, negotiation, serialization, rendering, context creation, and cache policy.
  The review was read-only; repository tests supply the execution evidence.
- **Client correctness:** inspected the exact pinned TanStack implementation and
  ran independent router and real-browser probes. Verified cookie-authentication
  redirects, login/logout across two users, query fidelity, and obsolete navigation
  outcomes. Found query bugs that were fixed before acceptance.
- **Performance:** built and validated both revisions, then ran six serial warm
  benchmark processes during a coordinated quiet window. Archived the raw samples,
  source identities, environment, comparator behavior, and observed ranges.

[Archived review records](../benchmarks/results/runtime-review/) retain the findings,
corrections, and independent probe results.

The reviews caught and corrected substantive issues:

1. A context-factory overload could reinterpret string props as a title. The new
   `RenderPage` API is distinct and returns `IResult`; the explicit-context API
   remains unambiguous.
2. A middleware catch intercepted application exception handlers. It was removed;
   tests exercise an outer application handler and preserved private cache headers.
3. Default router query coercion changed decimal strings, large integers, and
   repeated keys. The page client now supplies a query codec with explicit raw
   metadata and ordered entries. Tests cover router cloning, history changes,
   `search: true`, updates, and mixed-case repeated keys that ASP.NET combines.
4. A rejected obsolete fetch could bypass request-ownership checks. Network
   rejection, JSON parsing, successful results, redirects, and deployment reloads
   are now checked before reaching the router.
5. The router's internal URL omitted a deployment base path. Loaders now use
   `publicHref`; actual-router tests verify mounted bootstrap, requests, and
   document redirects without dropping or duplicating the prefix.

## Measured performance

The allocation optimization serializes into a framework-pooled UTF-8 pipe before
writing any response bytes. HTML writes a small escaped prefix and suffix around
those bytes, avoiding large UTF-16 payload/document copies. Both pipe ends are
completed on success, cancellation, and failure. This preserves serialization
atomicity; network delivery can still fail after some bytes have been sent.

At 256 KiB, the controlled comparison measured JSON allocations falling from
1.05 MB to 0.27 MB per operation and HTML from 2.90 MB to 0.80 MB. Large HTML
process medians improved in all three pairs. Small-page timing and large JSON
timing were mixed; the unchanged serializer comparator also drifted substantially.
There is no blanket latency or throughput claim.

These measurements cover server result execution with in-memory response streams,
not HTTP transport, authentication, database work, browser time, concurrent load,
or retained pool memory. See the [comparison](../benchmarks/Shalimar.Runtime.Benchmarks/COMPARISON.md)
and [raw evidence](../benchmarks/results/runtime-comparison/).

## Regression gates

The canonical verifier exercises strict TypeScript/API checks, transport and actual
router tests, C# runtime/compiler/build tests, fresh NuGet packing, template creation,
generated contracts, Vite production builds, and Chromium navigation.

Delivery validation passed **291 .NET tests, 36 TypeScript/router tests, and 18
browser tests**. The canonical run passed all .NET suites and the initial browser
suite; the final mounted-URL correction passed the complete 36-test TypeScript
suite, source/API type checks, and a fresh pack/template/build/browser pipeline.
The client judge separately replayed four real cookie/query browser cases against
the final bundle. Logs are retained with the review records.

Server cases include authentication before handler/context execution, two-user
output-cache isolation, ambient serializer configuration, PathBase/query identity,
hostile bootstrap strings, startup manifest failures, version changes, and late
serialization/write cancellation. Large-buffer tests verify unchanged HTML/JSON
payloads and failure cleanup.

Client cases include a single bootstrap consumption, query and history navigation,
fresh props/context/title commits, HTTP error boundaries, document redirect/reload
handoff, and obsolete success/error/redirect outcomes. Real cookie-authentication
tests use a dedicated host and production client assets rather than authentication
shortcuts in the starter application.

When changing the protocol, serializer profile, router dependency, query codec,
cache policy, or buffering strategy, rerun the corresponding behavioral gates.
Timing claims require controlled measurements; shared-host timing thresholds are
not used as unit-test assertions.
