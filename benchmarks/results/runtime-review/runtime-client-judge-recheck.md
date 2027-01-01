# Independent client fix recheck — CONDITIONAL (one confirmed query edge remains)

## Fixed and independently verified

Replayed cookie/query browser tests against a frozen copy of the newly generated production assets. **4/4 passed**: real cookie challenge/document/login/no-loop and cross-user freshness, decimal query string, large integer query string, repeated key values. Original query-coercion finding is resolved for these cases.

Command:
```
SHALIMAR_COOKIE_WEBROOT=/workspace/scratch/runtime-cookie-queryfixed-webroot \
  dotnet test tests/Shalimar.IntegrationPlaywrightTests --no-build --no-restore \
  --filter FullyQualifiedName~CookieAuthenticationTests --logger 'console;verbosity=normal' -m:1
```
Evidence: `/workspace/scratch/runtime-cookie-queryfixed-browser.log` (4 passed, 0 failed).
Tested bundle: `main-DThHhkzv.js`, SHA-256 `9c2af5fcece66ec1526218495334036183383d049dc55be9a63e5ebe4c4f34fa`.

## P2: clone/merge query preservation changes mixed-case repeated-key order

Current location: `src/Shalimar.Runtime/ts/src/search.ts`, `encode` grouping entries and identity-based `originals` lookup.

The actual TanStack router with `pages.routerOptions` codec turns an unchanged search:

```
/probe?q=1&Q=2&q=3
```

into:

```
/probe?q=1&q=3&Q=2
```

Both `router.buildLocation({to:'/probe',search:true})` and `search: prev => ({...prev})` reproduce this. The raw-query WeakMap entry does not survive TanStack's clone/merge. This is not just alternate URL spelling: ASP.NET query collection keys are case-insensitive and preserve occurrence order.

Executed actual .NET 10 framework `QueryHelpers.ParseQuery` result:

```
?q=1&Q=2&q=3 -> 1,2,3
?q=1&q=3&Q=2 -> 1,3,2
```

The preserved-search navigation can therefore change server array/first-value semantics without a caller changing search. Ordinary spelling changes such as `%61` to `a` and `%20` to `+` after clone do not independently constitute a semantic bug; mixed-case repeated names do.

Reproductions:
- `/workspace/scratch/runtime-codec-clone-probe.ts` (actual TanStack buildLocation and codec).
- `/workspace/scratch/query-values/Probe.csproj`, `/workspace/scratch/query-values/result.log` (actual ASP.NET query parser).
- Codec SHA-256 at confirmation: `333a207e69074b6e4c10c6e622e2476c858d881d332a7ee24f4eab918fbb99ab`.

A raw metadata mechanism for unchanged clones alone may not cover updates to an unrelated query key; values of retained mixed-case keys still need to retain server meaning or such ambiguity must be explicitly rejected.

## Late response/ownership assessment

An independent actual TanStack + createPageClient probe starts `/slow`, starts `/next` whose beforeLoad blocks before its page loader runs, then releases the obsolete response while the successor remains paused. It tested successful page, HTTP500, HTTP409 reload, and HTTP302 redirect. All four outcomes leave `/next` with `/next` props and produce no document navigation. Fetch intentionally ignores abort. Evidence: `/workspace/scratch/runtime-paused-navigation-probe.ts` and `.log`.

Notably the old loader signal is not necessarily aborted at the instant next beforeLoad begins (and was not ultimately aborted in the success/error cases). Correctness here also relies on TanStack's transaction ownership before commit/redirect; the probe verified the observed outcome rather than assuming every superseded signal is aborted.

The existing browser `SlowObsoleteNavigationCannotReplaceNewPage` waits for Playwright route.Fulfill completion, which is not proof the browser/client has processed a late response. Its assertions may observe the already-current Home before a late callback would run. The browser may also cancel the request before fulfillment. It is useful cancellation coverage but should not be described as proving every late-body processing case. A test-only fetch settle/abort marker followed by a browser wait and document-navigation count would strengthen it. The deterministic actual-router probe above separately verifies the paused-beforeLoad ownership case.

No runtime/template edits by judge. Existing authorized cookie test fixture/test files remain in the test project.
