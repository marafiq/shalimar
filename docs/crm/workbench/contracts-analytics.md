# Independent contracts and analytics review

**Verdict: PASS for typed analytics and the observed lazy-loading boundary.** One date-range defect was found and fixed by root. The maintained independent suite passes on the fixed source. This review does not replace the product interaction/accessibility judge, canonical verification, or a performance benchmark.

Reviewed `feat/crm-workbench` against `dacab53`. The reviewer authored only tests and evidence/documentation; no production code, .NET build, preview restart, or commit.

## Contract invariants

The tracked diff against the base contains no C# contract changes. Client entity types continue to come from generated `ComponentProps` through the store's aliases. The report helper imports those types only; chart props use `ReturnType<typeof buildReport>`. These are projections of the existing contract, not replacement DTO declarations.

Contacts uses `ColumnDef<Contact>` and `contact.id` for row identity. Pipeline derives its `Stage` from snapshot option metadata, resolves drag target IDs against those options, and passes `Deal['stage']` through the existing typed save path. It uses server-provided default probability, rather than deriving an enum from an arbitrary DOM string. Report owner/window filters are applied before aggregating; the ledger stage filter is explicitly local to the ledger. Existing string representations of Guid/DateOnly and JavaScript number precision remain unchanged.

## Independent mathematical checks

Maintained test: [report-model.test.ts](../../../samples/Shalimar.Crm/tests/report-model.test.ts).

Run from the repository root:

```sh
bun test samples/Shalimar.Crm/tests/report-model.test.ts
```

**21 tests, 102 assertions passed** with Bun 1.5.0. [Final raw output](evidence/analytics-final.log). The fixture is hand-authored against the generated type and does not import the demo seed or reproduce the implementation's aggregation algorithm.

Coverage includes all four inclusive quarter windows and adjacent excluded dates; leap day and annual endpoints; sparse month ordering across years; minimum/early DateOnly years; maximum year 9999; all-owner and each-owner totals across headlines, trends, stages, team rows and industries; open-only probability weighting; won/lost count denominators; zero-dollar wins versus missing denominators; empty owner/window cases; strict overdue and low-confidence thresholds; metadata-driven classification; and non-mutation of input data.

A concrete fixture has two wins worth 100 and 400, two losses worth 500 and 1,000, and three open opportunities worth 200 at 25%, 300 at 80%, and 100 at 50%. Independently expected outcomes are revenue **500**, win rate **2/4 = 50%**, average won value **250**, open value **600**, and weighted open value **340**. Deliberately unusual probabilities on closed deals prove they do not contaminate open forecasts. A 9,999-value win outside the window proves filters precede all aggregates.

**Resolved defect:** initial `Date.UTC(year, ...)` calculations silently mapped years 0–99 to 1900–1999. With `today = '0099-02-01'`, the quarter became 1999 and excluded a valid `0099-02-28` deal. Root replaced this with an explicit UTC full-year setter. Tests now cover 0001, leap year 0004, 0099, and 9999 endpoints. [Initial failure output](evidence/analytics-initial.log) is retained. That first log also contains a test-only assumption about ICU month-label punctuation; the maintained assertion now checks the month/year without dictating locale punctuation.

These are current-record close-date projections, not historical revenue recognition, cohort conversion, or a historical forecast. The report labels disclose that boundary. Invalid raw local-storage data is not revalidated by this pure helper; it consumes the existing typed/validated snapshot. It does not claim exact decimal arithmetic beyond the framework's documented JavaScript number representation.

## Libraries and route loading

Direct dependency declarations, lock resolutions, and installed package manifests agree:

| Library | Exact version |
| --- | --- |
| TanStack React Table | 8.21.3 |
| dnd-kit core / utilities | 6.3.1 / 3.2.2 |
| Recharts | 3.11.3 |
| Radix Tabs / Dropdown Menu | 1.2.8 / 2.3.3 |
| React / React DOM | 19.2.3 |

The library peer ranges admit the current React major. This is a pinned working integration, not a claim about every version combination. Reports uses Recharts typed derived data and Radix tabs; no additional handwritten domain schema is introduced.

A fresh, isolated Chromium context opened the actual production Overview at port 3000 and then followed the Reports link. **No Contacts, Pipeline, or Reports feature chunk was requested on Overview.** Reports navigation requested its chunk plus two shared chunks, while Contacts and Pipeline remained unfetched. No page errors occurred. [Raw requests and sizes](evidence/chunks-initial.json); [probe source](evidence/chunk-probe.cjs). The source has the historical checkout path at the top and can be adjusted for another checkout.

This browser observation used the production build **before the calendar-only correction**; it proves the lazy-loading integration for those recorded asset IDs, not a browser replay of a later rebuild. Root owns subsequent production rebuilding and browser gates.

| Observed JS artifact | Minified bytes | Locally gzip-compressed bytes |
| --- | ---: | ---: |
| Main entry | 380,511 | 117,571 |
| Contacts | 145,908 | 45,748 |
| Pipeline | 58,932 | 19,353 |
| Reports | 515,451 | 147,288 |

**Reports exceeds Vite's 500 KB chunk warning threshold.** Lazy loading moves that cost off Overview; it does not remove the parse/transfer cost when Reports opens. Navigation also fetched a 32,715-byte shared chunk (11,335 gzip) and a 65-byte shared module (78 gzip). These are file/compression sizes, not measured HTTP transfer bytes, total route payload, rendering latency, or throughput. No claim of universally fast loading is justified. Charts also expose textual data tables; accessibility behavior remains the separate judge's responsibility.

## Maintainability and performance limits

Separating a pure projection from charts makes financial definitions testable without mounting React. Metadata-based classification keeps presentation labels separate from domain semantics. The helper is straightforward, but repeatedly filters deals per stage/month/owner and performs company lookups while grouping industries. This is acceptable for the bounded demo workload; broad all-date data with many distinct months could warrant a single-pass aggregation after measurement. No speculative optimization or speed threshold is proposed here.

[Source and lock identities](evidence/analytics-identities.txt) identify the final tested helper/test sources. The archived network evidence identifies its separate observed production asset hashes. No production implementation was changed by this reviewer.
