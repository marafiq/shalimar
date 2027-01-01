# CRM workbench

This release extends the seeded CRM with a sales workbench while retaining its generated C# contracts, typed mutations, and FluentValidation rules. Records remain visitor-local; these features do not introduce shared persistence, authentication, or message delivery.

| Workspace | Integration | Behavior |
| --- | --- | --- |
| Contacts | TanStack Table, Radix Dropdown Menu | Multi-column sorting, visible columns, pagination, cross-page selection and selected matching-row CSV export |
| Pipeline | dnd-kit | Pointer and keyboard stage movement, announcements, focus restoration, typed saves, stale-record protection and failed-save recovery |
| Reports | Recharts, Radix Tabs | Revenue, pipeline and team views; close-date and owner filters; accessible data tables; CSV and editable opportunity ledger |

Contacts, Pipeline and Reports load their feature code on demand. Reports still carries a roughly 515.6 KB minified chart chunk (147.3 KB locally gzipped); lazy loading keeps that cost off Overview but does not eliminate it. The charts describe the current record snapshot, not historical conversion or a guaranteed forecast.

## Independent review and verification

- [Contracts and analytics verdict](contracts-analytics.md): 21 independent tests, 102 assertions; generated type continuity and observed route loading.
- [Workflow and accessibility verdict](workflows.md): browser cases, exact run boundaries, regression evidence and loaded mobile/desktop captures.
- [Source quality verdict](quality.md): typed integration, concurrency behavior, selection semantics and maintainability.
- [Final production build](evidence/production-release.log): Vite, strict TypeScript and .NET publish.

The review found and corrected early calendar-year handling and standalone-contact search. Initial failures are preserved with the successful follow-up evidence. The browser report distinguishes the broad run from targeted reruns; it does not claim one uninterrupted green run. This frontend release did not rerun the framework-wide suites or build a new Docker image.

## Screenshots

- [Contacts](screenshots/desktop-contacts.png)
- [Pipeline](screenshots/desktop-pipeline.png)
- [Reports](screenshots/desktop-reports.png)
- [Mobile contacts](screenshots/mobile-contacts.png)
- [Mobile pipeline](screenshots/mobile-pipeline.png)
- [320 px revenue](screenshots/mobile-320-reports-revenue.png), [pipeline](screenshots/mobile-320-reports-pipeline.png), and [team](screenshots/mobile-320-reports-team.png)

The production publish is available in the Cloud personal preview. Fly.io deployment remains pending account access; this review does not represent a public Fly.io deployment.
