# Independent client judgment — PASS for reviewed blockers at 67adcfe

Reviewed commit `67adcfe0bb049ac16b1683f6eed2456668d2d64c`.

The remaining mixed-case repeated-query ordering blocker is fixed. Independently reran the exact actual-TanStack reproduction:

- `?q=1&Q=2&q=3` remains unchanged through direct object copy, `router.buildLocation(search:true)`, and updater `previous => ({...previous})`.
- Updating an unrelated key preserves existing order: `?q=1&Q=2&q=3&added=yes`.
- Encoded spelling/interleaving example `?q=%61&x=a%20b&q=2` also survives these operations.

Evidence: `/workspace/scratch/runtime-codec-clone-fixed.log`, produced by `/workspace/scratch/runtime-codec-clone-probe.ts` against the actual installed router and committed codec. Codec SHA-256: `7796936723248ccf81b41834c16439b8ddef7411b4e0c3ca4ff8172f13495886`.

The earlier independently executed fixed-assets browser run passed 4/4: real cookie authentication document handoff/no login-as-props/no loops, logout/relogin and fresh cross-user context+props, decimal strings, huge numeric strings, and repeated query values. Evidence: `/workspace/scratch/runtime-cookie-queryfixed-browser.log`. That browser run used the previous query-fix bundle; final canonical assets are being rebuilt by the parent agent. No claim is made that this earlier bundle contains the final symbol/order patch.

The strengthened `SlowObsoleteNavigationCannotReplaceNewPage` now waits for a browser-observed fetch finally marker, then checks document-navigation count and final context/title/URL. This addresses the earlier test finishing merely when Playwright fulfilled a route. It proves settlement/cancellation of the old fetch; it does not by itself exercise every delayed JSON-body stage. Existing controlled-promise transport tests cover body-stage ownership.

Separately, my actual-TanStack paused-beforeLoad reproduction passed obsolete page success, HTTP500, HTTP409 and HTTP302 outcomes even when mocked fetch ignored abort. None caused document navigation; the latest `/next` props committed. The corrected standalone probe runs with NODE_ENV=test so the pinned package uses its client coordinator; all four old signals were aborted when successor beforeLoad began. Earlier standalone runs without NODE_ENV=test selected the package server conditional and their signal observations are superseded. The permanent Bun regressions automatically run in test mode and passed all four cases. Evidence: `/workspace/scratch/runtime-paused-navigation-probe.log`.

No further concrete client blocker found in the reviewed scope. This supersedes the query blockers in `runtime-client-judge-report.md` and `runtime-client-judge-recheck.md`. No implementation edits by judge; only authorized cookie test infrastructure and scratch reproductions.


## Mounted public URL follow-up

Independently exercised the publicHref fix with actual client coordinator (`NODE_ENV=test bun /workspace/scratch/runtime-mounted-judge-probe.ts`). Bootstrap at `/mounted/probe` causes no fetch. Subsequent request uses `/mounted/probe?q=1.0`; HTTP200 commits that URL's props. Both HTTP302 and HTTP409 request document navigation to exactly `/mounted/probe?q=1.0`, without stripping or duplicating the mount. All three cases passed. Evidence: `/workspace/scratch/runtime-mounted-judge-probe.log`.

The obsolete-response regressions are now permanent at `src/Shalimar.Runtime/ts/tests/router-races.test.ts` (commit `1529a93`); independent run: 4 passed / 32 assertions, log `/workspace/scratch/runtime-router-races-tests.log`.

## Final fresh-assets independent browser replay — PASS

The final production assets containing the ordered-query and mounted-publicHref fixes were copied into `/workspace/scratch/runtime-cookie-final-webroot` after Vite/TypeScript completed. Independently reran `CookieAuthenticationTests` using `SHALIMAR_COOKIE_WEBROOT` and `dotnet test --no-build --no-restore`: **4 passed, 0 failed**. This includes actual cookie challenge/login/logout/cross-user freshness plus all three previously failing query regressions. Log: `/workspace/scratch/runtime-cookie-final-browser.log`.

Final tested bundle `main-L5zXUzjL.js` SHA-256:
`d0c301cedcd90fc06ebc8bf2eb5be46a2ee950d34033a2852fc341673bd98314`.

Runtime source hashes at final replay:
```
5dbce90bfdc9ec13a54da714f7b1fe56693e59f459b0f6da277a75207d3606ae  pages.tsx
c63e79ea7b60a33bf12718d417f31f10c615071ffe874056a25c3c94ba6ecc3c  page-transport.ts
7796936723248ccf81b41834c16439b8ddef7411b4e0c3ca4ff8172f13495886  search.ts
```

Final scoped verdict: **PASS**. The original query coercion and mixed-case ordering blockers are closed, mounted document fallback was independently exercised, and final actual cookie/browser behavior passed. No remaining concrete client blocker identified in this review.
