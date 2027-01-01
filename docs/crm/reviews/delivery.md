# Independent CRM delivery and maintainability review

**PASS for shipping reviewed source, persistence/concurrency behavior, demo/API honesty, clean publication and final container. Public Fly deployment is BLOCKED by missing authenticated account access.**

Reviewed source: 114f04b023fb5aa2538311018a4d0b5690729b61. This reviewer did not author or edit production implementation. It authored maintained concurrency tests, inspected source and independently probed preview/container behavior. Other reviewers' executions are attributed below.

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

Final Docker image: `sha256:ef5b39969935836f723c7561af979d54b67614bf7d95778ea235a0ebec768cc8`, confirmed in `docs/crm/evidence/container-build.log`. Independent inspection of `shalimar-crm-final` at 127.0.0.1:3002 verified:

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
