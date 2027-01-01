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
| Canonical framework verifier | 480 .NET unit tests, 86 TypeScript tests, 24 fresh-template production browser tests passed |
| Fresh packages and application layout | New package restore, generated contracts, runtime delivery marker and layout/manifest checks passed |
| CRM production build | Release publish, strict TypeScript and invalid-field-name compile checks passed |
| CRM analytics | 21 tests passed |
| Complete CRM browser suite | All 55 tests passed in one run, including all 13 new field-validation cases |
| Independent judges | Architecture/package, code/types and browser-workflow reviews all passed their stated scopes |

[Framework output](evidence/framework-final.log), [CRM build](evidence/crm-final.log),
[analytics](evidence/analytics-final.log), [architecture review](architecture-review.md),
[browser output](evidence/browser-final.log), [workflow review](workflows-review.md),
[code review](quality-review.md),
[reviewed source hashes](evidence/reviewed-source.json) and
[published assemblies/assets](evidence/final-preview-assets.json) identify the checks.

The [original failing browser regression](evidence/inline-red.log) and
[first repair's remaining date failure](evidence/inline-green-initial.log) are
preserved. The latter failed because a typed DateOnly conversion still returned
400; it directly led to the runtime correction. Earlier reviews remain historical
records and do not establish that these missing acceptance cases had passed.

Verified inline feedback: [desktop](screenshots/desktop-inline-deal.png) and
[320px mobile viewport](screenshots/mobile-inline-deal.png).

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

Deployment and public verification are pending completion of the local gates.
