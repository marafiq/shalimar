# Feature ownership and inline validation repair

The reported defects were real. CRM screens and forms lived in a separate
`Client` application, and native browser validation intercepted invalid submits.
When server validation did run, the store flattened field errors into one message.
Earlier reviews tested workflows but missed these architecture and invalid-form
requirements. The implementation and release process were responsible for that gap.

This repair restores feature ownership across the framework conventions, starter
template and CRM. Screens, forms, C# contracts, validators and normalization live
under their feature. Shared bootstrap, shell, transport and generic UI stay in
`Shared`; there is no `Client` directory or relocated shared screen/form collection.

Real FluentValidation rules now use the reusable `Shalimar.FluentValidation`
package. Forms retain structured field errors, display them below controls with
accessible associations, focus the first invalid field and preserve drafts.
Empty numeric input stays empty; a deal's company remains optional. Invalid typed
scalar values return sanitized field validation errors instead of a generic 400.
Malformed JSON still returns 400, and rejected inputs never reach the handler.

## Verification

| Gate | Result |
| --- | --- |
| Canonical framework verifier | 493 .NET unit tests, 86 TypeScript tests, 24 fresh-template production browser tests passed |
| Production benchmark fixtures | Page and mutation hosts passed correctness checks; no timing claims |
| Fresh packages and application layout | New package restore, generated contracts, runtime delivery marker and layout/manifest checks passed |
| CRM production build | Release publish, strict TypeScript and invalid-field-name compile checks passed |
| CRM analytics | 21 tests passed |
| Complete CRM browser suite | All 55 tests passed in one run, including all 13 new field-validation cases |
| Independent judges | Architecture/package, code/types and browser-workflow reviews all passed their stated scopes |

[Framework output](evidence/framework-revision.log), [CRM build](evidence/crm-revision.log),
[analytics](evidence/analytics-final.log), [architecture review](architecture-review.md),
[browser output](evidence/browser-revision.log), [workflow review](workflows-review.md),
[code review](quality-review.md),
[reviewed source hashes](evidence/reviewed-source-revision.json) and
[published assemblies/assets](evidence/revision-preview-assets.json) identify the checks.

The [original failing browser regression](evidence/inline-red.log) and
[first repair's remaining date failure](evidence/inline-green-initial.log) are
preserved. The latter failed because a typed DateOnly conversion still returned
400; it directly led to the runtime correction. Earlier reviews remain historical
records and do not establish that these missing acceptance cases had passed.

Verified inline feedback: [desktop](screenshots/desktop-inline-deal.png) and
[320px mobile viewport](screenshots/mobile-inline-deal.png).

## Additional review corrections

GitHub review found two more defects before merge; the earlier scoped verdicts
had missed them. Both benchmark hosts still produced legacy manifests and failed
at startup. Their manifests now follow the Shared convention, and the canonical
verifier executes both production fixture hosts without collecting timings.
The [runtime](evidence/benchmark-runtime-red.log) and
[mutation](evidence/benchmark-mutation-red.log) failures and
[corrected preflight](evidence/benchmark-preflight-green.log) are preserved.

The adapter also omitted `$values` in tagged collection pointers. It now follows
declared serializer metadata and the submitted runtime instance. Actual serialized
JSON tests cover tagged/plain/root/nested collections and derived member names;
ambiguous renamed members and dictionary indexes fail explicitly. Successful
requests skip mapping work, and invalid collection traversal is cached with
cancellation and disposal checks. See the [original failure](evidence/tagged-collections-red.log)
and [25 passing adapter tests](evidence/tagged-collections-final.log).

## Vision and remaining work

The original goal remains a .NET-owned reactive application with generated browser
integrations and no separately maintained SPA or Node.js production service.
Production already ran on .NET; this repair corrects application organization and
validation delivery. Build/development tooling still uses Vite, Bun and Node.

Generated FluentValidation-to-Zod schemas/defaults, mutation hooks with automatic
invalidation, deferred/lazy/streamed data and typed SSE subscriptions remain
unfinished. This repair does not claim the entire vision is complete. The server
adapter's supported paths and limits are documented in
[FluentValidation integration](../../fluent-validation.md).

The CRM remains a fictional static-data showcase with browser-local edits.
Its lazy Reports chunk remains about 515.6 KB minified. Browser checks cover
Chromium desktop/mobile viewport behavior, not universal accessibility, physical
devices, cross-browser performance or multi-user persistence.

## Public release

Live: **https://shalimar-crm-marafiq.fly.dev/**.

The image was built from a clean archive of reviewed application commit
`cb2caf273f15f5ab24e092004eba2d93669c7ea7`, pushed and deployed by immutable digest
`sha256:914836130cf461ef1db02f1ee4460a158320df0acc9ca4777aea2b1773209515`.
Subsequent changes in this PR record delivery evidence and update documentation.
The final image runs as UID 1654 with `dotnet Shalimar.Crm.dll`; an executed image
check confirmed no Node or Bun executable. One Fly machine remains in `iad` with
the existing automatic stop/start behavior.

All **13 public field-validation cases passed**, including the original blank
New Deal field, empty typed date, correction, focus, draft preservation and all
four editors. Separately, HTTPS checks passed seven HTML routes, seven page-data
routes, health, 404 recovery and five hashed assets. All five asset hashes match
the verified production preview. This is a public replay of the validation suite;
the complete 55-case suite ran against the local production publish.

[Release identity](evidence/release-identity.json), [image check](evidence/image-runtime-check.log),
[build](evidence/docker-build.log), [rollout](evidence/fly-deploy.log),
[public browser results](evidence/public-field-validation.log) and
[public route/asset checks](evidence/public-delivery.json) record the delivered artifact.
Public inline-error captures: [desktop](screenshots/public-desktop-inline-deal.png)
and [mobile](screenshots/public-mobile-inline-deal.png).

The build used the same temporary CA-secret mounts documented in the prior
deployment record. TLS verification remained enabled; the CA bundle was not
embedded in the runtime image.
