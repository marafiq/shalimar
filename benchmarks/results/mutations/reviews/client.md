# Independent mutation client judgment — PASS (scoped)

Reviewed current `/workspace/shalimar-mutations/src/Shalimar.Runtime/ts/src/mutations.ts` read-only. Exact source SHA-256:

`967c97211b30e34939af9737b7b740acba5019044e89cc3e1b6764b09041718c`

No remaining concrete blocker found in the mutation client concerns reviewed: no automatic replay/navigation, conservative post-dispatch cancellation/network outcomes, per-call outcomes/concurrency, deployment and identity token handling, and same-origin/basepath validation. This is not a verdict on the complete input compiler, runtime catalog, or final packaged integration workflow.

## Original findings resolved

1. **Initial concurrent antiforgery cookie race: fixed.** Rebuilt the actual current MutationTransport as a browser module and reran the independent Chromium + ASP.NET antiforgery reproduction with an initially empty cookie jar. The token endpoint uses real GetAndStoreTokens; the write endpoint uses real ValidateRequestAsync. Token responses are deliberately delayed (bounded at one second) to exercise initial cookie issuance. Before: success + invalid_csrf400, one write. Now:

```
OUTCOMES=[{"kind":"success","data":{"ok":true}},{"kind":"success","data":{"ok":true}}]
WRITES=2
```

Evidence: `/workspace/scratch/mutation-cookie-race/fixed-result.log`; source fixture `Program.cs` and `Probe.csproj`. Fixed client browser bundle SHA-256: `d202d7045c0690724d377b8bc4b0b58a360f7010aca19ae0020e9cf456380d0f`. This browser fixture exercises the real antiforgery primitives used by runtime, not a generated-catalog mutation endpoint; it isolates the cookie race correctly.

2. **Path normalization/configuration acceptance: fixed.** Replayed exact independent cases. `/../write` and `/%2e%2e/write` under basePath `/portal` now yield not-dispatched/input with zero network calls. basePath `/portal/..` and tokenPath `token` fail construction before requests. Evidence: `/workspace/scratch/mutation-judge-fixed-url.log`, script `/workspace/scratch/mutation-url-probe.ts`.

## Regression evidence and review

Independently ran:

```
bun test src/Shalimar.Runtime/ts/tests/mutations.test.ts
```

**50 passed, 0 failed, 79 assertions**. Log: `/workspace/scratch/mutation-judge-fixed-tests.log`.

The token queue retains only acquisition sequencing, not tokens, user payloads, or results. Each invocation obtains a fresh token and keeps its own signal. A queued cancellation returns immediately; its eventual queue turn skips acquisition. The queue releases before POST completion, preserving independent writes and reverse-order results. Existing response checks and post-dispatch unknown-outcome behavior remain intact.

The documented singleton-per-browsing-context rule matches the fix's scope. Separate clients/tabs can still change shared cookies or identity; a safe invalid_csrf block under those external changes is an explicit boundary, not a guarantee that every concurrent cross-tab write succeeds. No retry was introduced to hide such failures.

The earlier report `/workspace/scratch/mutation-client-judge-initial.md` is superseded for these two findings. No production source edited by this judge. Final packaged browser tests and complete compiler/runtime checks remain the parent reviewers' verification scope.
