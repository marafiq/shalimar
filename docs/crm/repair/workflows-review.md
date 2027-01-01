# Independent validation repair browser review

Verdict: **PASS for the final published-preview browser workflow and field-validation scope.** A single complete run passed all 55 maintained cases in 4.5 minutes, including all 13 new field-validation cases. No remaining browser workflow blocker was observed. Public post-deployment replay remains pending deployment.

The maintained public-release regression reproduced the user's New Deal issue: native validation remained enabled (`form.noValidate=false`) and the blank Name control received neither `aria-invalid` nor associated persistent inline feedback. The preserved RED run is `inline-red.log`, with trace and screenshot in `inline-red-results/`.

On the first repaired published preview (`main-Cz1Q6a8l.js`, exact hashes in `initial-preview-assets.json`), the focused run passed 18 of 19 tests in 1.3 minutes. Its sole failure was the known empty Deal Close date case: expected HTTP422 field validation, actual400. This expectation was not weakened. Raw evidence: `inline-green-initial.log` and `inline-green-initial-last-run.json`.

Passing focused scope: required fields on all four editors; real422 server email/phone/range/precision validation; persistent error text referenced by aria-describedby and placed beneath its control; aria-invalid and first-invalid-field focus; partial multi-error correction retaining other errors and draft; blank numeric drafts remain empty with no POST, and zero saves; optional Deal company saves null; failed edit preserves persisted original; corrected real200 saves; existing network/validation retry and concurrent/stale-write protection. At320px the Deal error remains associated and visible with contained layout. Desktop/mobile inline-error screenshots were visually inspected.

New maintained coverage is `samples/Shalimar.Crm/tests/field-validation.spec.ts` (13 cases). Existing email validation no longer accepts a native-only rejection; it requires real422 and focused associated inline feedback. The Deal-specific CRUD Company selector follows its corrected optional label. No production code, builds, or servers were changed by this reviewer.

These are Chromium workflow and field-feedback assertions, not a comprehensive screen-reader, WCAG, cross-browser or physical-device certification. Earlier workflow PASS reports lacked explicit inline/required-Deal coverage; this repair adds it rather than retroactively claiming those older tests covered the reported issue.


Final evidence: `browser-final.log`, `browser-final-last-run.json`, and `final-preview-assets.json`. The final runtime DLL hash is `3a488ff981525f50b8b23436a93592e061fff297807a60694c09bf8693dd0f19`; the entry remains `main-Cz1Q6a8l.js`. The previously failing empty-date case now returns422, binds its error to Close date, focuses that field, retains the blank draft, and saves successfully after correction. The expectation was unchanged between failing and passing runs. Full regression coverage also passed CRUD/relationships, browser-local storage and cross-tab preferences, navigation/history, mobile widths/dialogs, filters/CSV, grid selection/sorting, pointer/keyboard drag and stale-write protection, and exact report calculations.

Final screenshots are outside the repository in `screenshots/` and `workbench-screenshots/`. `desktop-inline-deal.png` and `mobile-inline-deal.png` show the persistent under-Name message. Test source identities are in `browser-test-source-sha256.txt`. Historical evidence was not overwritten.
