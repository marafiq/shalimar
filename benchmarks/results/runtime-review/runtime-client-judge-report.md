# Independent client/browser review — FAIL pending query fix

Scope: current foundation client transport/router behavior in `/workspace/shalimar-runtime`. Read-only runtime/template review; added only authorized test host, browser tests, and test-project Runtime/framework references. No runtime fixes made by judge.

## P1: default query serialization changes server meaning on initial load

Location: `src/Shalimar.Templates/templates/shalimar/Client/main.tsx:6` (router uses default TanStack query parser/stringifier), interacting with `src/Shalimar.Runtime/ts/src/pages.tsx:36` (loader passes normalized location.href) and bootstrap URL comparison in `page-transport.ts`.

An ordinary document request supplies correct server props and bootstrap, but TanStack JSON-coerces query values before the loader. The client rejects its bootstrap as a URL mismatch and fetches a different query. Verified in actual Chromium against Kestrel and the production Vite bundle:

| Initial query | Expected rendered server value | Actual rendered value |
|---|---|---|
| `q=1.0` | `Ada|1.0` | `Ada|1` |
| `q=123456789012345678901` | `Ada|123456789012345678901` | `Ada|123456789012345680000` |
| `q=a&q=b` | `Ada|a,b` | `Ada|["a","b"]` |

All three requests started with valid initial server documents. Logs show subsequent unsolicited page-data fetches using altered queries (including JSON-array encoding for repeated keys). This is data/identifier corruption and altered server handler input, not merely equivalent URL spelling. It also violates initial bootstrap consumption/no duplicate fetch for supported deep links.

Executable evidence: `CookieAuthenticationTests.DeepLinkPreservesServerQueryAndConsumesBootstrap` (three theory rows). All three failed against the frozen production bundle. `/workspace/scratch/runtime-client-query-probe.ts` separately reproduces the decimal case with the exact actual TanStack router and `createPageClient`, without browser mocks of router behavior.

## Passed independent real authentication verification

`CookieAuthenticationTests.RealCookieChallengeHandsOffToDocumentThenCommitsFreshIdentity` passed with real CookieAuthentication and real browser fetch behavior (no intercepted/fabricated redirects):

- Anonymous client navigation hits protected `/examples/one` and receives a cookie challenge.
- Manual fetch opaque redirect causes document request to the original `/examples/one`, then the browser follows `/login`. Exactly one initial page-data request; no page-data fetch of the login HTML and no redirect loop.
- Form login as Ada gives fresh bootstrap props/context without page refetch; subsequent client navigation uses Ada props/context.
- Cookie logout and login as Grace in the same browser yields Grace props/context for the same route; the previous user's payload is not reused.
- No browser page errors.

The test-only `CookiePageHost` reuses the packaged app's production JS and exact `homeProps`, `exampleProps`, and context field shapes. Auth was not injected into the starter template. Request logging distinguishes page-data and document traffic. Tests use a frozen copied webroot to avoid integration-build cleanup races.

## Transport and dependency review

Independently ran 14 transport tests: 14 passed. Reviewed actual TanStack core 1.173.1 source: current transaction guards precede commit and redirect following; route preload:false prevents page loaders in preload lanes; blocking reload prevents background publication; gcTime0 drops departing cached matches. Current transport includes ownership after fetch rejection and JSON parsing; root's additional pre-aborted request ownership improvement was observed later but was not part of that initial 14-test run. No further concrete ownership failure was established.

Browser race coverage elsewhere currently demonstrates canceled late reload response handling. Route interception completion alone does not prove that an uncancelable late response was processed, so the controlled-promise transport tests remain important. This report does not claim exhaustive all-stage browser race verification.

## Commands and results

```
bun test src/Shalimar.Runtime/ts/tests
# 14 passed
SHALIMAR_COOKIE_WEBROOT=/workspace/scratch/runtime-cookie-webroot \
  dotnet test tests/Shalimar.IntegrationPlaywrightTests --no-restore \
  --filter FullyQualifiedName~CookieAuthenticationTests \
  --logger 'console;verbosity=normal' -m:1
# 4 tests: auth passed, 3 query regressions failed
```

Evidence: `/workspace/scratch/runtime-cookie-browser.log`; failure screenshots/HTML in repository `tests/TestResults/playwright/DeepLinkPreservesServerQueryAndConsumesBootstrap*`.

Frozen tested bundle: `/workspace/scratch/runtime-cookie-webroot/dist/assets/main-BqfCjQ-o.js`
SHA-256: `f09ff0b0b40c3786ed1bec2c6bd6e60e139436dfa10d65cd9188dfbfb51addb5`.
Router initialization source SHA-256 at finding: `1b4cf47e1f090853f7415b898aa21fd188c7c834697cb2fc25d657cfae0952fe`.
