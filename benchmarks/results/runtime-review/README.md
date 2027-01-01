# Runtime review evidence

The final verdict is `runtime-client-judge-final.md`. Earlier report/recheck files
record findings that were corrected, not outstanding failures. The final report
also corrects an early standalone-probe environment distinction: use `NODE_ENV=test`
for Bun router probes to select the client coordinator. Permanent `bun test`
regressions already use that mode. Real Chromium findings were unaffected.

- `runtime-final-verify.log`: canonical build, 291 .NET tests, 29 initial TypeScript
  tests, fresh packages/template, and 18 browser tests.
- `runtime-final-ts-tests.log`: all 33 TypeScript tests after adding independent
  paused-navigation regression cases.
- `runtime-mounted-unit.log`: final 36 TypeScript tests, including mounted URLs.
- `runtime-mounted-integration.log`: final fresh packaging/build/browser pass after
  the mounted-URL correction; 18 browser tests.
- `runtime-cookie-final-browser.log`: independent four-case Chromium replay on the
  final bundle. These overlap the browser suite; they are not additional unique tests.
- `server-review.md`: independent source review and allocation-optimization review.

The final code changes are committed separately from these evidence files. See
`docs/runtime-quality.md` and the runtime benchmark comparison for scope and limits.
