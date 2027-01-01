# Independent workbench workflow review

Verdict: **PASS for the reviewed workflow and responsive browser scope.** All 42 maintained cases have passing evidence across the broad and targeted runs below. The additional real-browser search regression failed before the fix and passed after it. No remaining workflow blocker was observed. The reviewer changed test/evidence files only and did not implement or build the production features.

## Executed evidence

| Run | Published entry | Result | Evidence |
|---|---|---|---|
| Broad regression + workbench | `main-DJ-N5gHt.js` | 38 passed, 3 failed, 41 total (3.4m) | [Raw log](evidence/browser.log), [last-run JSON](evidence/browser-initial-last-run.json) |
| Corrected selectors, loaded layouts, Reports and screenshots | `main-QgDS8tkC.js` / `Reports-Cx-fWIbw.js` | 9 passed (1.4m) | [Raw log](evidence/browser-targeted.log), [last-run JSON](evidence/browser-targeted-last-run.json), [asset SHA-256 identities](evidence/targeted-bundle.json) |
| Final standalone search + loaded visual replay | `main-BGmlSSDc.js` / `Contacts-Dl5Kt9AH.js` | 2 passed (24.0s) | [GREEN log](evidence/browser-release.log), [last-run JSON](evidence/browser-release-last-run.json), [final asset SHA-256 identities](evidence/final-bundle.json) |
| Standalone contact search, before fix | `main-QgDS8tkC.js` | 1 expected failure after successful real create | [RED log](evidence/browser-independent-red.log), [last-run JSON](evidence/browser-independent-red-last-run.json) |

The three broad failures were test-selector ambiguity: the generic status locator matched both `Loading contacts…` and the expected saved-data warning. Warning text existed. Narrowing the locator to that warning resolved all three cases without an application change. The targeted run covered malformed JSON, unknown enum and broken relationship fallback; all seven loaded workspace views at 320/390px; the existing visual capture; all new workbench views; and both exact Reports tests. The added standalone-contact case brings the maintained suite to 42. This is evidence across scoped runs, not a claim that a single final 42-case run was green. The final refresh only restored the missing Independent search fallback; its isolated regression and loaded feature visuals passed. All eight retained images are from that final refresh.

Initial desktop Contacts/Pipeline and mobile Reports captures sampled React Suspense placeholders. Those images were discarded and replaced after exact feature headings plus Columns/Move/Revenue controls were visible. The final workbench capture also used keyboard activation of every Report tab at both 320 and 390px and opened chart data tables.

## Behavioral coverage

| Area | Verified behavior |
|---|---|
| Contacts | Default 25 rows per page keeps all 20 seeds visible; Company then Shift-Name sorting changes actual order and exposes sort priority; keyboard Radix checkbox hides/restores Company and returns focus. |
| Selection and CSV | Aisha and Maya selected on different pages remain selected through sorting/column changes; selected CSV contains exactly those identities in sorted order; ordinary CSV includes all 20 matching records independent of page; select-page respects page scope; filtering clears selection and narrows ordinary export. |
| Pipeline | Pointer and keyboard cross-stage moves send a real typed POST, apply server stage probability, and survive reload. Keyboard focus returns to the moved handle. Escape sends no extra POST. An aborted POST leaves the original stage intact and explicit retry succeeds. A second-tab update during an active drag survives; the dragging tab sends no stale write. Existing dropdown and in-flight/stale-form concurrency cases also passed. |
| Reports | Arrow/Home/End tab keyboard behavior, selected states and accessible data tables; quarter/year/all-date and owner filters; exact table and downloaded CSV arithmetic; real stage edit recomputes report values; no closed deals displays unavailable win rate instead of 0%. |
| Existing workflows | CRUD and relationship lifecycle, filters, navigation/history, validation, failure recovery, browser-local persistence/isolation/reset, settings cross-tab synchronization, keyboard dialogs and drawer, global search. |

Expected report numbers were independently derived from the C# seed records, not the application's report helpers. Quarter April–June 2026 has four wins totaling $91,300 and three open deals weighted at $137,750. All dates has five wins totaling $133,300, open face value $528,500 and weighted open $287,675 across 20 records. Alex has quarter won revenue $24,000 and open value $58,000 weighted at $49,300; all-date won revenue is $66,000. Tests assert exact CSV values, including a real Won→Lead update yielding Alex open $82,000 and weighted $54,100 with no closed deals.

## Finding and verification

**P2 — standalone contact search regression, fixed and verified RED→GREEN.** A new Rowan Vale contact with email `rowan.vale@example.test` was saved through the real editor. The server returned HTTP 200, success, and `companyId: null`. Its visible company was Independent. Searching exactly Independent removed that record. The new maintained test also requires its filtered CSV row to contain `Company: Independent`, preventing a display/search/export mismatch. The same unchanged regression passed on committed production source `7e390508e4888ad154742fd36606ee372a9cc2e9`, proving filtered row visibility and exact CSV company label. The original failure is retained rather than overwritten.

The calendar-year 0–99 helper defect and legend contrast correction were identified by other reviewers/parent. The targeted browser run includes the corrected calendar/legend bundle, while ordinary 2026 seed arithmetic does not independently exercise ancient dates; refer to the separate analytics evidence for that boundary.

## Visual review

Loaded desktop Contacts, Pipeline and Reports were inspected. The table preserves clear headers, selection affordances and pagination. Pipeline uses an intentionally horizontally scrollable board, with readable cards and native stage fallback. Report labels, legends and chart/table hierarchy are coherent. At 320/390px, filters and tabs wrap without page-body overflow; data tables and board retain contained horizontal scrolling. These checks do not claim every column is visible simultaneously on mobile.

Eight durable screenshots from the final `main-BGmlSSDc.js` bundle retain the feature views; additional regression and 390px tab images remain local in ignored output:

- [Desktop Contacts](screenshots/desktop-contacts.png), [Pipeline](screenshots/desktop-pipeline.png), [Reports](screenshots/desktop-reports.png).
- [Mobile Contacts](screenshots/mobile-contacts.png), [Pipeline](screenshots/mobile-pipeline.png).
- [320px Revenue](screenshots/mobile-320-reports-revenue.png), [Pipeline mix](screenshots/mobile-320-reports-pipeline.png), [Team performance](screenshots/mobile-320-reports-team.png).

## Scope limits

Execution used one Chromium worker against the parent's published Release server at `http://127.0.0.1:3000`, not a Vite dev server. Successful tests assert no unhandled browser errors. This review does not certify other browser engines, physical touch-device drag ergonomics, a full screen-reader audit, external deployment, or Docker/Fly delivery. Large traces/reports stay ignored; raw logs, final run summaries and bundle hashes are retained. Earlier foundation reports remain unchanged and retain their own bundle scopes.
