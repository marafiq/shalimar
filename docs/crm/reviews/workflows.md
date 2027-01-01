# Independent CRM workflow review

Verdict: **PASS for the executed browser workflow scope.** All reported workflow blockers, including the subsequent cross-tab Settings draft-loss finding, are fixed and verified. The latest production build (`ac482e4`) passed the five settings/storage tests. The preceding production builds passed the broad workflow suite with focused concurrency and keyboard/mobile rechecks as detailed below. All 32 maintained cases have passing executed evidence, but the entire suite was not rerun against the latest bundle. This is a browser workflow verdict, not a deployment approval.

The reviewer owns `samples/Shalimar.Crm/tests/` and this report. Production code was inspected read-only; builds and server restarts were performed by the parent. The concurrency suite was independently authored by the delivery reviewer and executed in the same browser lane.

## Executed coverage

| Area | Executed behavior | Result |
|---|---|---|
| Contacts | Create via real typed mutation; details; edit/status; route changes and reload; isolation in a second context; delete and reload | Pass |
| Companies, deals and tasks | Full linked lifecycle: company creation/edit, related contact/deal/task creation/edit, task priority/type filtering and completion, details relationships, guarded deletion, dependant cleanup | Pass |
| Pipeline | Accessible stage change, active/closed filters, board/list switching, reload persistence | Pass |
| Search, sorting and export | Composed contact search/status/owner filters; name sort reversal; filtered CSV headers/content; global search to linked details | Pass |
| Preferences and reset | Save/reload, discard, reset/cancel, seed restoration, preference preservation; cross-tab CRM writes preserve drafts, preference changes sync, storage clear restores preference defaults | Pass |
| Damaged storage | Malformed JSON, unknown contact enum and broken relationship fall back to seed with visible warning and usable editor | Pass |
| Validation and recovery | Native invalid email blocks POST; real server phone validation retains draft; corrected retry succeeds; aborted save remains unsaved and explicit retry succeeds | Pass |
| Concurrent saves | Held stage response blocks overlapping edit; stale retry sends no second POST; reopened editor preserves stage; guard releases after network and validation failures | Pass, 3/3 targeted recheck |
| Routes/history | Direct routes, app navigation, browser back/forward, unknown-route recovery | Pass |
| Mobile layout | All seven views at 320px and 390px have no body overflow; editor save remains reachable | Pass |
| Keyboard dialogs | Background controls remain outside Tab/Shift+Tab sequence; Escape closes | Pass, including Escape and opener focus restoration after fix |
| Production assets/visuals | CSS/scripts/fonts load; mobile navigation button hidden on desktop; desktop dashboard/contacts/pipeline/reports/settings and mobile dashboard/drawer/editor captured | Pass |

All cases use Chromium with a fresh context. Successful saves exercise actual typed POSTs and assert the success envelope; no successful workflow is simulated through localStorage. Corruption cases intentionally alter browser storage. Network-failure cases abort a request. Race cases hold a real server response.

## Runs and source identity

Run from `samples/Shalimar.Crm/tests` with `CRM_BASE_URL=http://127.0.0.1:3000 bun run test`.

- Initial preview: 18 passed, 7 failed, 1 interrupted, 2 not run. This identified mobile overflow and font 404, plus harness corrections described below. The run stopped when canonical package cleanup removed the running preview's files.
- Stable preview in `/workspace/shalimar-crm-preview`: **28 passed, 3 failed in 6.4 minutes**. Two failures were the confirmed focus-restoration defects; one was an outdated exact-label selector in the concurrency test.
- Corrected concurrency file: `bun run test concurrency.spec.ts --reporter=list --output=/workspace/scratch/crm-review/concurrency-recheck` — **3 passed in 17.7 seconds**. Held-stage case 7.7s, network recovery 4.0s, validation recovery 3.0s.
- Final focused recheck: `bun run test keyboard-mobile.spec.ts visuals-search.spec.ts --reporter=list --output=/workspace/shalimar-crm/docs/crm/evidence/browser-targeted` — **6 passed in 1.9 minutes**, exit 0. Raw output is preserved in [browser-targeted.log](../evidence/browser-targeted.log). `CRM_SCREENSHOT_DIR` selected the durable screenshot folder; by default the test uses `testInfo.outputPath('screenshots')`.

All 32 maintained cases now have passing executed evidence across the broad run and focused rechecks. This does not claim all 32 were run against the latest bundle.

Stable-preview bundle: `main-DrEi3EJJ.js`, SHA-256 `7b0e17ade1b780aba64350bad230a5ea4f161692c1c7b0581b39e1d5ce9365bf`; stylesheet `main-DoEPf83D.css`, SHA-256 `fb974459452d2406e9d23caff4820cdff040cd36426a4481c159adcbe5045e40`. Repository baseline HEAD was `c61c9ec371c98d7acf782f90e603db5fb8632f2a`; the CRM implementation was uncommitted, so bundle digests identify what was executed more precisely than HEAD.

Focus/responsive recheck build: `main-CKhVffzt.js`, SHA-256 `7b6d98de9b028ff0a292f1289e8f64eb62a51f30ff7596b2b20b92d52c010fc9`; `main-BOwDImio.css`, SHA-256 `07224678b79e43f0d9157017e825f60d38fc87fee54906c0355f7a231c7550c7`. This is the clean published output copied to the stable preview directory by the parent. Production source is committed as `114f04b023fb5aa2538311018a4d0b5690729b61`.

## Findings and disposition

1. **Medium — mobile page overflow, fixed and verified.** `/contacts` at width 320 had `document.documentElement.scrollWidth === 749`; width 390 also failed. The absolute visually hidden Actions label escaped the table scroll wrapper. The positioned table header fix in `Client/styles.css:862` passed both viewport cases across all seven routes.
2. **Low — production font 404, fixed and verified.** CSS initially requested `/assets/inter-latin-wght-normal-Dx4kXJAl.woff2`; Chromium and curl received 404. Build-only `/dist/` base in `vite.config.ts:9` fixes asset references. The production artifact test recorded no failed CSS/script/font requests after correction.
3. **Medium — editor and drawer lose opener focus, fixed and verified.** Open New contact or Open navigation with keyboard, traverse controls, press Escape: the dialog disappears, but the opener remains inactive for the entire 10-second assertion window. The source originally closed native dialogs in passive unmount cleanup (`Modal` in `Client/forms.tsx`, drawer effect in `Client/AppShell.tsx`). Shared layout-effect cleanup and explicit opener restoration in `Client/forms.tsx:53`, used by the drawer in `Client/AppShell.tsx:106`, passed both final keyboard tests. Drawer routing/history after reopening also passes.
4. **Concurrent deal overwrite, independently verified fixed.** Delivery reviewer supplied the original finding and maintained regression. The final recheck proves busy exclusion, stale snapshot rejection, preserved stage after reopen/reload, and guard release after both failure types.

The deleted-preview asset 404 was a **test-coordination failure**, not an application finding: canonical packing cleans repo `artifacts/`, which contained the initial running preview. The stable preview moved outside that cleanup tree.

Harness corrections were not application failures: select controls use combobox accessible names because exact native label text includes option text; native dialog Tab may temporarily reach browser chrome (`activeElement === body`) without focusing background controls; server-controlled checkbox completion uses click plus awaiting the actual POST rather than synchronous `check()` state; overall timeout increased during concurrent CPU-heavy verification. The initial contact lifecycle completed all assertions but crossed its old 45-second limit during teardown.

## Artifacts and limits

- Broad HTML report: `samples/Shalimar.Crm/tests/playwright-report/index.html`.
- Broad failure traces: `samples/Shalimar.Crm/tests/test-results/`.
- Initial evidence: `/workspace/scratch/crm-review/initial/`.
- Prior broad/concurrency execution summaries: [browser-prior-run-summaries.json](../evidence/browser-prior-run-summaries.json), explicitly labeled as summaries rather than raw logs. The concurrency and final-focused `.last-run` records are preserved; no large traces are included in durable evidence.
- Durable raw browser output: [browser-targeted.log](../evidence/browser-targeted.log); build identity: [browser-targeted-build.json](../evidence/browser-targeted-build.json).
- Final desktop images: [dashboard](../screenshots/desktop-dashboard.png), [contacts](../screenshots/desktop-contacts.png), [pipeline](../screenshots/desktop-pipeline.png), [reports](../screenshots/desktop-reports.png), [settings](../screenshots/desktop-settings.png).
- Final mobile images: [dashboard](../screenshots/mobile-dashboard.png), [navigation](../screenshots/mobile-navigation.png), [editor](../screenshots/mobile-editor.png). Copies remain under `/workspace/scratch/crm-review/` for local inspection.

Visual inspection found coherent desktop spacing, readable forms, a contained mobile drawer and reachable editor actions. This is not a full accessibility audit, cross-browser/device test, pixel comparison, or coverage of every report calculation, dashboard period/export control, notification/help action, storage-quota failure or other multi-tab conflicts. Reports/dashboard were rendered and visually inspected; numerical aggregates were not independently recomputed by this suite. Public deployment, Docker and Fly verification are outside this report.

## PR review follow-up: cross-tab preferences

**P2 reproduced, fixed and independently verified.** In production commit `114f04b`, `Client/store.tsx:550` attached the preference refresh callback to every storage event. A record save in another tab reparsed saved preferences into a new object; the Settings effect then replaced an unsaved draft.

The maintained regression first saves actual preferences in tab A, edits a new unsaved workspace name, then creates a contact through a real typed mutation in tab B of the same browser context. Tab A must show the changed count (`21 contacts · 8 companies`) before its draft is checked. On unchanged `main-CKhVffzt.js`, the expected `Unsaved workspace draft` became `Persisted cross-tab workspace`, consistently across the 10-second assertion window. **RED: 1 failed in 41.6 seconds**, exit 1. [Raw failing log](../evidence/browser-preferences-red.log) and the screenshot/error context are preserved under `evidence/browser-preferences-red/`; no large trace was captured.

The test additionally requires genuine preference changes from tab B to synchronize into tab A, then checks that `localStorage.clear()` restores preference defaults. All these assertions passed on the fixed preview. An earlier attempt could not launch because Docker cache exhausted disk space; it was an infrastructure failure and was not counted as RED. The successful reproduction overwrote that attempt's log after cleanup.


**GREEN: settings suite 5/5 passed in 15.9 seconds**, exit 0; the new two-tab case passed in 2.7 seconds. Command: `bun run test settings-storage.spec.ts --reporter=list --trace=off --output=/workspace/shalimar-crm/docs/crm/evidence/browser-preferences-green`. [Raw passing log](../evidence/browser-preferences-green.log) and the passed `.last-run` record are preserved. The correction filters actual localStorage events to the preference key or `key === null`; unrelated CRM storage events no longer replace preferences. The real preference-event and clear-event assertions verify that synchronization remains functional.

Latest production source: `ac482e475b320d08a6298824f607760334085601`. Latest script `main-CHeDlH1A.js`, SHA-256 `6df45f435cb5ded153e67ffa95b22c51d21e4ca9c9476357b2765c9e901e110a`; stylesheet `main-C2KSIkuT.css`, SHA-256 `abadcdbc6b05dde95923b7c8dea4cd17f863f404eebac977209534448402edb5`. [RED/GREEN build metadata](../evidence/browser-preferences-build.json) distinguishes the unchanged failing bundle from the fixed passing bundle. The screenshots remain from the preceding focus/responsive recheck bundle; they were not recaptured for the preference-event-only change.
