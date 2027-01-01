# Independent CRM delivery and maintainability review

**PASS for shipping source ac482e4, reviewed persistence/concurrency behavior, demo/API honesty, clean publication and the corrected final container. Public Fly deployment remains BLOCKED by missing authenticated account access.**

Original reviewed source: 114f04b023fb5aa2538311018a4d0b5690729b61. Latest reviewed correction: ac482e475b320d08a6298824f607760334085601 (see addendum). This reviewer did not author or edit production implementation. It authored maintained concurrency tests, inspected source and independently probed preview/container behavior. Other reviewers' executions are attributed below.

## Resolved persistence defect

The original preview allowed an inline pipeline stage save and form save of the same deal concurrently. Holding the first successful response, saving a newer name, then releasing the first response reverted the persisted name. Original red reproduction is preserved under `docs/crm/evidence/delivery/original-race.*`.

The corrected store excludes concurrent saves by record key and requires the captured source snapshot before dispatch and commit. All callers supply their original entity, or null for create. Guards release in finally; reset/cross-tab epochs invalidate old responses, and relationships are rechecked before commit.

This reviewer authored `samples/Shalimar.Crm/tests/concurrency.spec.ts`. The independent browser reviewer executed it to avoid duplicate parallel runs: 3/3 passed. It verifies held-stage exclusion, stale-form retry rejection without another request, reopened edits preserving the stage through reload, and guard release after network and real validation failures. A test-only Stage selector was corrected before the successful rerun. Passing status and reviewed source hashes are archived alongside the red reproduction. The defect no longer blocks acceptance.

## Source quality and API honesty

Client entity types derive from generated C# contracts. Public mutation endpoints validate and normalize without shared persistence, emails or account creation. Browser-local/fictional-data claims match implementation. Storage writes precede state commits; failed persistence does not falsely commit an edit. Stored enum/identity/relationship checks and authoritative options/team/date metadata limit corrupt-state effects. Forms retain failed drafts, disable submission/ordinary closing during saves and require explicit retry. CSV output quotes values and guards formula prefixes; inspected company details render websites as text.

The demo's organization is understandable; keep persistence/concurrency centralized as it grows. This is not a database-backed CRM or conflict-free multi-tab collaboration system. No outstanding concrete defect remains in this assigned scope.

The independent browser reviewer reports final targeted PASS 6/6 on `main-CKhVffzt.js`/`main-BOwDImio.css`, including focus restoration, 320/390 widths, desktop menu visibility and assets. Evidence: `docs/crm/evidence/browser-targeted.log` and `docs/crm/reviews/workflows.md`. Source inspection confirms dialog close/opener restoration uses layout-effect cleanup before removal and checks opener connectivity. This reviewer does not relabel that execution as its own.

## Clean publication and final container

`docs/crm/evidence/production-build.log` completes Vite generation followed by successful .NET publish into `artifacts/crm`. The script removed stale `--no-build` publication, and the project explicitly includes `.vite/manifest.json`. This reviewer independently read the published manifest and fetched the published page plus linked `main-CKhVffzt.js`/`main-BOwDImio.css`, both 200. Root reports the running directory was copied wholly from published output without manual manifest repair. Evidence: `docs/crm/evidence/delivery/clean-publish-assets.json`.

Prior verified Docker image (before the storage-listener correction): `sha256:ef5b39969935836f723c7561af979d54b67614bf7d95778ea235a0ebec768cc8`, confirmed in `docs/crm/evidence/container-build.log`. Independent inspection of `shalimar-crm-final` at 127.0.0.1:3002 verified:

- Running non-root UID/GID 1654 (`app`) and included Vite manifest.
- Nineteen successful GET checks: health, all seven pages, JavaScript/CSS/seven fonts, antiforgery-token endpoint and a fresh page after mutation probes.
- Real typed contact mutation: 200/success with edited name.
- Invalid enum input: 422/validation; missing CSRF: 400/invalid. Expected protocol media type and no-store headers were present.
- Subsequent page retained the original contact, confirming no shared server record persistence.

Raw evidence and rerunnable probe: `docs/crm/evidence/delivery/container-final.json` and `inspect-container.py`. Cookies and antiforgery tokens are not logged. Earlier baseline checks remain separately archived.

Deployment source uses separate server/client build stages, Bun 1.5.0 compatible with the lockfile, non-root execution, port 8080, HTTPS enforcement and `/health`. Single-machine/Data Protection key-ring limits are documented. Session-only environment CA configuration used during building is not committed account access or public deployment evidence.

Root reports canonical verification passed 449 .NET, 86 TypeScript and 23 framework-browser tests. This reviewer inspected the successful tail of `/workspace/scratch/crm-framework-verify.log`, without rerunning that verifier.

## External deployment limit

Fly CLI login expired without user sign-in. Local publication and container success do not establish public deployment. No public Fly health/page/mutation result has been observed; this report does not claim rollout. Authenticated deployment and public verification remain outstanding. Missing account access is an external blocker, not an inferred application defect.

## Storage-listener correction: ac482e4

PR review identified a real additional defect: a contact save in another tab triggered the unfiltered preference storage listener, reparsed unchanged preferences into a new object, and reset an unsaved Settings draft. The earlier review did not certify this case. Independent browser RED evidence records the draft reverting from Unsaved to Persisted after a real contact mutation: `docs/crm/evidence/browser-preferences-red.log` and its screenshot/error context.

This reviewer independently inspected the minimal correction: the storage handler now requires this window's localStorage and the preference key (or null for storage clearing). Unrelated record writes cannot trigger preference replacement. Actual preference writes, storage clearing, same-window notifications and listener cleanup remain supported.

The independent browser reviewer executed the maintained two-tab regression and the complete settings/storage file on ac482e4: **5/5 PASS**, including preservation of the draft, synchronization of actual preference changes, and clear-to-default behavior. Log: `docs/crm/evidence/browser-preferences-green.log`. The source defect is cleared.

`docs/crm/evidence/production-build-storage.log` records a successful clean rebuild/publish producing `main-CHeDlH1A.js` and `main-C2KSIkuT.css`. Reported browser artifact SHA-256: JS `6df45f435cb5ded153e67ffa95b22c51d21e4ca9c9476357b2765c9e901e110a`; CSS `abadcdbc6b05dde95923b7c8dea4cd17f863f404eebac977209534448402edb5`.

The fresh build initially encountered environment disk exhaustion before compilation. Disposable build-cache cleanup recovered space; the subsequent build succeeded, as recorded in `docs/crm/evidence/container-build-storage.log`. Earlier container evidence remains unchanged as prior evidence. Corrected-image acceptance is recorded below; Fly access remains unavailable.

## Corrected final container: acceptance renewed

Independent verification passed for source ac482e475b320d08a6298824f607760334085601 and image `sha256:add2cb5bd59a4ebe58c352e54f4ca4e0d6ee4a3926480aa74c88c5bec431fc7f`, running in owned container `shalimar-crm-final` at 127.0.0.1:3002.

The prepared probe passed **19 GET checks and all three mutation checks**: typed success, invalid-enum rejection and missing-CSRF rejection. Runtime UID/GID is 1654; the manifest and all referenced assets are present. A fresh page retains the unchanged server seed after the successful demo mutation. Raw evidence: `docs/crm/evidence/delivery/container-storage-final.json`; rerun with `inspect-container-storage.py`. The original `container-final.json` remains prior-image evidence.

This reviewer verified the container's JavaScript/CSS hashes exactly match the latest passing browser-run hashes listed above. Corrected clean-publish assets served on 3000 also match; see `clean-publish-storage-assets.json`. Latest settings coverage passed 5/5 with the actual two-tab regression demonstrated RED before correction and GREEN afterward. The workflow reviewer records 32 maintained cases verified across relevant runs; this does not claim a fresh single 32-case execution.

**Final scoped verdict: PASS for source and local delivery.** No concrete code/container blocker remains in this review's assigned scope. Authenticated Fly deployment and public verification remain outstanding; public deployment is still neither observed nor claimed.
