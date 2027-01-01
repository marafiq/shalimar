# Independent validation repair browser review

## Current verdict — revised build and source C deployment

**PASS for the reviewed Chromium workflow and field-validation scope.** The revised local published build passed a fresh complete **55/55** suite in **4.4 minutes**. The subsequently deployed source C separately passed **13/13** field-validation cases in **1.1 minutes**. No remaining browser workflow blocker was observed. The public run is a focused 13-case replay, not a full 55 public run.

Deployed source: `217cc694f6065a65bf0d2b4f408d75ae2b3063f4`. Parent-provided immutable image digest: `sha256:4dbe2ad1a1173da546804e6a2ff6973222c5b42c77149b69fd39406491759622`. Independently fetched live entry: `main-Cz1Q6a8l.js`, SHA256 `997fd4f5d23fc46db2b83f645902e51b3ac6bcd387c225dd9f9b648d6d6eb977`. Backend hashes in `revision-preview-assets.json` distinguish the revised local build from source A even though its entry JavaScript is unchanged.

Current evidence:

- Local: `browser-revision.log`, `browser-revision-last-run.json`, `revision-preview-assets.json`; fresh `revision-screenshots/` and `revision-workbench-screenshots/`.
- Public: `public-field-validation-revision.log`, `public-field-validation-revision-last-run.json`, `public-entry-identity-revision.json`; fresh `public-revision-screenshots/desktop-inline-deal.png` and `mobile-inline-deal.png`, both independently viewed.

The public assertions verify all four required-form cases; persistent error text beneath and programmatically associated with each invalid control; first-error focus; retained drafts and partial correction; blank numeric values versus valid zero; optional Deal company; invalid-edit preservation; 320px layout; empty Close date 422 mapping; probability 101 and value 1.001 server errors; and corrected real 200 saves. No unhandled browser errors occurred. Desktop/mobile screenshots visibly show the persistent message beneath Name after native validation has been bypassed in favor of the structured response. This is not a comprehensive screen-reader, WCAG or cross-browser certification.

## Historical evidence — preserved, not the current deployment

Historical source-A verdict: **PASS for its published-preview browser workflow and field-validation scope.** A single complete run passed all 55 maintained cases in 4.5 minutes, including all 13 new field-validation cases. No remaining browser workflow blocker was observed. The deployed public site separately passed all 13 field-validation cases in 1.3 minutes.

The maintained public-release regression reproduced the user's New Deal issue: native validation remained enabled (`form.noValidate=false`) and the blank Name control received neither `aria-invalid` nor associated persistent inline feedback. The preserved RED run is `inline-red.log`, with trace and screenshot in `inline-red-results/`.

On the first repaired published preview (`main-Cz1Q6a8l.js`, exact hashes in `initial-preview-assets.json`), the focused run passed 18 of 19 tests in 1.3 minutes. Its sole failure was the known empty Deal Close date case: expected HTTP422 field validation, actual400. This expectation was not weakened. Raw evidence: `inline-green-initial.log` and `inline-green-initial-last-run.json`.

Passing focused scope: required fields on all four editors; real422 server email/phone/range/precision validation; persistent error text referenced by aria-describedby and placed beneath its control; aria-invalid and first-invalid-field focus; partial multi-error correction retaining other errors and draft; blank numeric drafts remain empty with no POST, and zero saves; optional Deal company saves null; failed edit preserves persisted original; corrected real200 saves; existing network/validation retry and concurrent/stale-write protection. At320px the Deal error remains associated and visible with contained layout. Desktop/mobile inline-error screenshots were visually inspected.

New maintained coverage is `samples/Shalimar.Crm/tests/field-validation.spec.ts` (13 cases). Existing email validation no longer accepts a native-only rejection; it requires real422 and focused associated inline feedback. The Deal-specific CRUD Company selector follows its corrected optional label. No production code, builds, or servers were changed by this reviewer.

These are Chromium workflow and field-feedback assertions, not a comprehensive screen-reader, WCAG, cross-browser or physical-device certification. Earlier workflow PASS reports lacked explicit inline/required-Deal coverage; this repair adds it rather than retroactively claiming those older tests covered the reported issue.


Final evidence: `browser-final.log`, `browser-final-last-run.json`, and `final-preview-assets.json`. The final runtime DLL hash is `3a488ff981525f50b8b23436a93592e061fff297807a60694c09bf8693dd0f19`; the entry remains `main-Cz1Q6a8l.js`. The previously failing empty-date case now returns422, binds its error to Close date, focuses that field, retains the blank draft, and saves successfully after correction. The expectation was unchanged between failing and passing runs. Full regression coverage also passed CRUD/relationships, browser-local storage and cross-tab preferences, navigation/history, mobile widths/dialogs, filters/CSV, grid selection/sorting, pointer/keyboard drag and stale-write protection, and exact report calculations.

Final screenshots are outside the repository in `screenshots/` and `workbench-screenshots/`. `desktop-inline-deal.png` and `mobile-inline-deal.png` show the persistent under-Name message. Test source identities are in `browser-test-source-sha256.txt`. Historical evidence was not overwritten.


## Public deployment verification

**PASS: 13/13 field-validation cases** at `https://shalimar-crm-marafiq.fly.dev`, in 1.3 minutes. Evidence: `public-field-validation.log`, `public-field-validation-last-run.json`, `public-entry-identity.json`, and desktop/mobile images in `public-screenshots/`. The live desktop and 320px mobile inline-error screenshots were independently viewed. The original blank New Deal regression, all four required-form cases, multi-error correction, numeric empty/zero handling, nullable Deal company, invalid-edit preservation, 320px layout, empty Close date, probability 101 and value 1.001 all passed against the deployed server with real validation/success responses and no unhandled browser errors.

Deployed source: `cb2caf273f15f5ab24e092004eba2d93669c7ea7`. Parent-provided immutable image digest: `sha256:914836130cf461ef1db02f1ee4460a158320df0acc9ca4777aea2b1773209515`. Independently fetched live entry `main-Cz1Q6a8l.js` SHA256: `997fd4f5d23fc46db2b83f645902e51b3ac6bcd387c225dd9f9b648d6d6eb977`; it matches the tested preview. This public result is a focused 13-case replay, not a claim that the complete 55-case suite was rerun over the public network.


## Adapter revision — separate replay

After subsequent review changes to the validation adapter and benchmark entry paths, the rebuilt local published preview passed a new complete run: **55/55 in 4.4 minutes**. Evidence is separate: `browser-revision.log`, `browser-revision-last-run.json`, `revision-preview-assets.json`, `revision-screenshots/`, and `revision-workbench-screenshots/`. The previous sourceA preview/public records above remain preserved and are not substituted for this revision.

Revision source HEAD at replay start: `909f284824e4daeeab56fdd0c9ac0581709dc1a9`. The published FluentValidation DLL SHA256 is `0fc4dcd4f689148f0ae8f71328d00177a4d3e85720e0c446a5fb5e7e8a5f3a8e`, and Runtime DLL SHA256 is `25959b80f23e4f01d2089587bfe29cd726ca6ffe59f0441b345bc52ab16464f0`. JavaScript remains `main-Cz1Q6a8l.js`; backend identities distinguish this replay from sourceA. All 13 field cases passed unchanged. Revision public replay subsequently passed; see the current verdict above.
