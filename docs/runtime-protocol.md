# Page data and navigation

Shalimar serves initial documents and client navigation through the same ASP.NET
GET endpoint. Routing, authentication, authorization, endpoint filters, and the
handler run for both representations. There is no second data endpoint with a
different access policy. React renders in the browser; the HTML shell is not React
server-side rendering.

## Server registration

```csharp
builder.Services.AddShalimar<ApplicationContext>(options =>
{
    options.ContextFactory = (services, http) => new ApplicationContext(
        http.User.Identity?.Name);
});

var app = builder.Build();
app.UseExceptionHandler("/error"); // Application-owned error handling, if configured.
app.UseShalimar();
app.UseAuthentication();          // When authentication services are configured.
app.UseAuthorization();           // When authorization services are configured.
app.UseOutputCache();             // Optional; component responses remain uncached.

app.MapGet("/", (HttpContext http) =>
    http.RenderPage(new HomeProps("Welcome"), "Home"))
    .AsComponent<HomeProps>();
```

Register one context type per service collection. The compiler generates its
`ApplicationContext` TypeScript alias using the same JSON wire rules as props.
`ContextFactory` receives the current request's service provider and authenticated
`HttpContext`. For asynchronous work, configure `ContextFactoryAsync` instead;
it returns `ValueTask<TContext>` and receives `RequestAborted`. The factories are
mutually exclusive. Context and props roots must be non-null.

`RenderPage(props, title)` uses the configured factory. The explicit-context API,
`RenderComponent(context, props, title)`, remains available. The renderer checks
that the generic context type exactly matches registration and the generic props
type exactly matches `AsComponent<TProps>()`. It serializes those declared types,
so a runtime subclass cannot silently change the declared wire shape.

Call `UseShalimar` before explicit authentication, authorization, and output-cache
middleware. It establishes routing and cache headers even when a later middleware
short-circuits a page request. Do not rely on Minimal API's automatic middleware
insertion for this order. Application exception handlers remain responsible for
errors. Cancellation propagates through the context factory, serialization, and
response writing.

## Application layout and hosting

The .NET application owns startup, endpoint declarations, validation, generated
contracts, and production hosting. Feature views and forms live beside their C#
features under `Features/<Feature>/`; there is no `Client` application directory.
`Shared/main.tsx` only mounts the router, `Shared/root.tsx` provides its root,
and `Shared/pages.ts` and `Shared/mutations.ts` bind generated contracts to the
framework transports. Framework TypeScript is delivered in `Shared/runtime/`.

Vite uses `Shared/main.tsx` as its sole application entry and the generated virtual
route tree uses `Shared/root.tsx`. Development asset routing and the production
manifest resolver use these same conventions. A legacy `Client/main.tsx` manifest
does not receive a compatibility fallback: migrate the entry and rebuild assets.
The integration verifier checks the fresh `dotnet new` result before building and
checks the compiled manifest afterward. Node/Bun is build tooling; production
runs the ASP.NET application and serves its compiled static assets.

## Client registration

Bind one page client to the generated contracts:

```ts
// Shared/pages.ts
import { createPageClient } from '@shalimar/runtime'
import type { ComponentProps, ApplicationContext } from '@generated/shalimar-types.g'
export const pages = createPageClient<ComponentProps, ApplicationContext>()
```

Include `pages.routerOptions` when constructing the TanStack router:

```ts
const router = createRouter({ ...pages.routerOptions, routeTree })
```

For an ASP.NET application mounted with `UsePathBase("/mounted")`, configure the
same prefix in TanStack. Route declarations remain application-relative:

```ts
const router = createRouter({ ...pages.routerOptions, routeTree, basepath: '/mounted' })
```

Page loaders use TanStack's `location.publicHref`, preserving `/mounted` in
bootstrap matching, fetches, and document redirects. The internal `location.href`
omits this deployment prefix and must not be used for page transport.

These options preserve server query strings, including numeric-looking values and
repeated keys. TanStack's default JSON query codec changes those values and is not
compatible with this page protocol. New search objects accept scalar values and
arrays of scalar values; nested query objects require an explicit application encoding.

Wrap the root route's `<Outlet />` in `<pages.Provider>`. Each component route
uses the matching generated component key:

```tsx
export const Route = createFileRoute('/')({
    ...pages.route('homeProps'),
    component: Home,
})

function Home() {
    const { props } = Route.useLoaderData()
    const context = pages.useContext()
    return <h1>{props.message}</h1>
}
```

The route helper supplies a blocking, query-aware loader. Preloading and retention
of departed page data are disabled. The initial bootstrap is consumed once, only
for its matching component and URL. Later navigation and history visits obtain
fresh data from the server. The context provider reads committed route data, so
props, context, and document title follow the same accepted response. It has no
fallback to an old global context and throws when used without a committed page.

Requests carry the router's abort signal and an ownership generation. Responses,
JSON parsing failures, network errors, and document-navigation fallbacks are
checked against that ownership before reaching the router. An obsolete response
must not replace a newer page or redirect its document. The runtime uses the pinned
TanStack Router behavior; update the navigation and race tests when changing that
dependency.

## Wire representation

The navigation client requests the current URL with:

```http
Accept: application/vnd.shalimar.page.v1+json
X-Shalimar-Version: <initial document's assetVersion>
```

A successful page response contains:

```json
{
  "protocol": 1,
  "kind": "page",
  "component": "homeProps",
  "url": "/?view=summary",
  "title": "Home",
  "assetVersion": "deployment identity",
  "context": { "userName": "Ada" },
  "props": { "message": "Welcome" }
}
```

`component` is the selected endpoint's generated `ComponentProps` key. `url`
includes the encoded path base, path, and query, but no fragment or host. The
client verifies it against the requested local URL. Absolute and protocol-relative
destinations are not accepted as page-data URLs.

The initial document embeds the same envelope in an inert
`<script id="__SHALIMAR_PAGE__" type="application/json">` element. Both forms use
one fixed, read-only System.Text.Json profile: camelCase names, default HTML-safe
escaping, and the supported contract attributes. Ambient ASP.NET JSON options do
not change page serialization. The complete envelope is serialized before response
bytes are written; serialization failures cannot publish a successful partial page.
The title and asset attributes are separately HTML-escaped.

Explicit unsupported page protocol versions receive HTTP 406. A navigation from
an older deployment receives HTTP 409 with `{"protocol":1,"kind":"reload"}`.
The client then performs a document navigation to the requested local URL.
Authentication failures, forbidden responses, missing routes, and server errors
retain their HTTP status; they are not converted to successful page envelopes.

HTTP redirects remain normal redirects. The client uses manual fetch redirects;
when a browser reports an opaque redirect, it performs a document navigation to
the original requested URL. The browser then follows the ordinary redirect chain,
including authentication redirects. The client never interprets a login HTML page
as component props or attempts to read an inaccessible `Location` header.

## Deployment identity and caching

Asset state is initialized once during host startup. Production startup requires
a valid Vite manifest with `Shared/main.tsx`; missing or malformed manifests fail
startup. The snapshot includes imported styles and has no per-request manifest
reads. The default version combines the application/runtime build identities and
manifest contents. `options.AssetVersion` can supply an explicit deployment identity;
use a new, visible-ASCII value whenever deployed client contracts or assets change.

Page responses use `Cache-Control: private, no-store` and add `Accept` and
`X-Shalimar-Version` to `Vary` without removing existing entries. Component endpoint
metadata disables ASP.NET output caching. Do not override these policies for
personalized pages. There is no process-global page or user-context cache.

## Boundaries

This protocol covers immediate page props and context. Typed writes use the separate
[mutation protocol](mutations.md). Page transport does not implement
deferred/lazy/streamed props, SSE, offline persistence, or nested runtime
DTO validation. The client checks the envelope, component identity, URL, and
deployment version; the generated wire types and declared server serialization
establish the payload contract. Nullable annotations do not validate arbitrary
runtime values. Continue to enforce access and business rules on the server.

## Updating an existing application

Replace reads from `window.__SHALIMAR_PROPS__`, `window.__SHALIMAR_CONTEXT__`, and
`window.__SHALIMAR_VERSION__` with the page client and committed route data. The
inert bootstrap replaces those executable globals. Configure deployment identity
once through `ShalimarOptions.AssetVersion`; `RenderComponent` no longer accepts a
per-response version. Render through `RenderPage` or `RenderComponent` instead of
calling `ShellRenderer` directly. Its previous custom serializer entry point is
removed so HTML and navigation cannot disagree about the wire contract.
