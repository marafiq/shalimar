# Independent workbench code and behavior review

**Verdict: PASS within the CRM demo workbench scope.** No outstanding correctness or maintainability blocker was identified in the reviewed Contacts, Pipeline and Reports changes. This accepts the supported interactions and typed integration described below; it does not certify universal quality, performance or external deployment.

Reviewed production source: `7e390508e4888ad154742fd36606ee372a9cc2e9`, compared with base `dacab53`. This reviewer inspected source and evidence without implementing production code, building .NET, restarting a server or running a competing browser lane. Browser execution was performed by the independent workflow reviewer; mathematical fixtures and the network chunk probe were performed by the independent analytics reviewer. Their raw evidence was inspected before this verdict.

## Review gates and findings

| Gate | Verdict and concrete basis |
| --- | --- |
| Preserve authoritative contracts and validation | PASS. Existing generated `Contact`, `Deal`, `TeamMember` and snapshot aliases supply the new features. No C# contracts, server validators or store mutation semantics changed. Library-specific table/chart state is presentation state, not a replacement DTO or validation schema. |
| Prevent stale or overlapping stage writes | PASS. `Pipeline.tsx:72` excludes overlapping moves synchronously with a ref, resolves destinations against generated option metadata, passes the captured original object to `saveDeal`, and releases the guard in `finally`. `PipelineBoard.tsx:123` captures the store entity at drag start and retains it through drop. It never refreshes that identity to bypass the store's expected-snapshot check. Failed writes do not optimistically move cards. |
| Make enhanced controls usable through supported input paths | PASS for observed Chromium behavior. Real pointer and keyboard moves send typed POSTs, retain server-provided default probability and survive reload. Keyboard focus returns to the moved handle. Escape sends no extra POST; failed requests leave the original stage intact and allow retry. A real second-tab stage change survives an active stale drag without an overwriting POST. The native stage selector remains available. |
| Preserve table identity, selection and export meaning | PASS. `Contacts.tsx:285` uses contact IDs rather than row indices. The sorted pre-pagination model supplies all matching export rows; selected export filters that same model. Filtering resets selection/page context, and stale selections are pruned. Browser cases verify cross-page selection, sort/visibility changes, page-only selection and exact CSV identities. The standalone-company search regression was fixed and verified below. |
| Keep analytics mathematically explicit and testable | PASS. `report-model.ts:19` is a pure projection of the generated snapshot. Owner/date filters precede all aggregates; metadata identifies won/closed stages, and weighted forecasts include open deals only. Zero denominators remain unavailable rather than becoming a misleading zero. Ledger stage filtering is explicitly local to the ledger. Hand-calculated fixtures and real-browser table/CSV checks corroborate these definitions. |
| Keep responsibilities understandable | PASS for this bounded feature set. Table controls, drag mechanics, mutation orchestration, pure analytics and chart presentation are separated. Actual TanStack Table, dnd-kit, Radix and Recharts components own the corresponding interactions. Charts expose textual data tables, while report copy identifies snapshot projections rather than historical accounting or guaranteed revenue. |

Source entry points: [Contacts](../../../samples/Shalimar.Crm/Client/views/Contacts.tsx), [Pipeline mutation orchestration](../../../samples/Shalimar.Crm/Client/views/Pipeline.tsx), [drag board](../../../samples/Shalimar.Crm/Client/views/PipelineBoard.tsx), [analytics](../../../samples/Shalimar.Crm/Client/views/report-model.ts), [Reports](../../../samples/Shalimar.Crm/Client/views/Reports.tsx), [chart presentation](../../../samples/Shalimar.Crm/Client/views/report-ui.tsx).

## Defects found and closed

**Standalone-company search:** the table and CSV displayed `Independent`, but the new search index used an empty string for a null company. Root raised the inconsistency; this reviewer confirmed the exact source mismatch. The workflow reviewer reproduced it after a successful real contact creation. The corrected search now uses the same fallback for null and unresolved company references. The maintained regression proves create → visible Independent → search match → CSV Company value. [RED evidence](evidence/browser-independent-red.log), [GREEN evidence](evidence/browser-release.log).

**Early DateOnly years:** the analytics reviewer independently exposed JavaScript `Date.UTC` mapping years 0–99 into 1900–1999. Root's explicit UTC full-year setter preserves the intended year. This reviewer inspected that correction; the independent suite now covers years 0001, 0004, 0099 and 9999 as well as ordinary quarter/year boundaries. [Analytics findings and evidence](contracts-analytics.md).

## Verification evidence

- [Broad browser run](evidence/browser.log): 38/41 passed. Three failures were ambiguous test status selectors matching both Suspense loading and the saved-data warning; the warning existed. Corrected selectors did not require an application fix.
- [Targeted replay](evidence/browser-targeted.log): 9/9 passed, including the three warning cases, loaded 320/390px layouts and exact Reports math. Initial placeholder-only captures were replaced with loaded feature captures.
- [Final source replay](evidence/browser-release.log): 2/2 passed in 24 seconds on `7e39050`, covering standalone contact search/export and loaded desktop/mobile/all-report-tab visual capture. This is passing evidence across scoped runs for the 42 maintained browser cases, not a claim of one final all-green 42-case run.
- [Independent analytics output](evidence/analytics-final.log): 21 tests and 102 assertions passed. Coverage includes owner/window consistency, sparse months, metadata-driven classification, open-only weighting, zero-dollar wins, missing denominators, date boundaries and input non-mutation.
- [Final bundle identities](evidence/final-bundle.json) bind the last replay to `main-BGmlSSDc.js`, `Contacts-Dl5Kt9AH.js` and `Reports-DSkTi08c.js`. [Workflow report](workflows.md) retains the distinct earlier bundle scopes and detailed interaction evidence.

The loaded Pipeline screenshot was also inspected directly during this review: real cards, stage controls and intentionally contained horizontal board scrolling were present, rather than a loading placeholder. Broader visual and keyboard evidence belongs to the workflow review.

## Remaining limits

This is a browser-local CRM demonstration. Existing persistence and concurrency guards do not establish a multi-user server transaction model. This review does not re-certify framework authorization, mutation internals, deployment, Docker or Fly access. No public deployment success is implied.

The feature wrappers defer Contacts, Pipeline and Reports imports with React lazy/Suspense. The independent network probe observed no feature chunks on Overview and Reports loading only on navigation; that probe's recorded assets precede the calendar-only correction. The measured Reports artifact was approximately 515 KB minified / 147 KB locally gzipped, above Vite's warning threshold. Deferral does not remove transfer or parse cost. No rendering-latency, throughput, huge-dataset, cross-engine, physical-touch or complete screen-reader certification was performed.

Repeated filtering in analytics and board rendering is straightforward at the demonstrated dataset size. If product scope grows to large histories, measure before changing aggregation or introducing virtualization. Generated contract types remain the source of domain truth; future optimization should preserve that boundary and the maintained stale-write, selection, date and CSV regressions.
