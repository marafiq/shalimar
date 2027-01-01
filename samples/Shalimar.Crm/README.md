# Shalimar CRM

A fictional CRM workspace built with Shalimar, React, and Tailwind CSS.
Explore overview analytics, contacts, companies, deal boards, tasks, reports, and
local preferences. Create/edit records, follow relationships, change deal stages,
complete tasks, filter/sort tables, search globally, export CSV, and reset the demo.

The sales workbench adds multi-column sorting, configurable contact columns,
selection across pages and scoped CSV exports; pointer/keyboard Kanban moves with
validated persistence; and interactive revenue, pipeline and team analytics.

| Library | Purpose |
| --- | --- |
| TanStack Table | Controlled contact sorting, visibility, selection and pagination |
| Radix UI | Accessible column menus and keyboard-navigable report tabs |
| dnd-kit | Pointer and keyboard deal movement, drop targets and announcements |
| Recharts | Revenue outlook, industry mix, stage values and team comparisons |

Versions are pinned in package.json and bun.lock. Contacts, Pipeline and Reports
load their component libraries on demand; Overview does not download these feature
chunks. Contact filter changes clear selection; selected exports include selected
matching records across pages, with an explicit off-page count. The stage dropdown
remains available alongside dragging. Failed or stale moves never commit locally.

Reports share one typed projection of the generated snapshot. Period/owner filters
apply to metrics, charts, tables and report export. The ledger's stage filter is
an independent drilldown. Charts include readable data alternatives; weighted open
value uses recorded probabilities and is not guaranteed revenue or historical
conversion data.

C# is the source of truth. The sample uses Guid IDs, DateOnly dates, Uri websites,
strict enums, generated page/mutation contracts, and real FluentValidation rules.
The browser consumes generated types and C# option metadata. Arbitrary enum names
and numeric fallback are rejected before business handlers run.

All seed data is fictional. The server validates and normalizes edits without a
database or shared persistence. Successful edits are saved in that visitor's local
browser storage. No emails are sent and no real accounts are created. Reset in
Settings restores the seed. The reference date is fixed so due dates and reports
stay reproducible. Dates are calendar dates, and all amounts are USD.

## Validation rules and adapter scope

Business rules use FluentValidation's typed property expressions, for example:

```csharp
RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
```

The reusable `Shalimar.FluentValidation` package supplies `ShalimarValidator<T>`.
It maps FluentValidation property paths through serializer metadata into structured
JSON Pointer errors. See [its supported paths and limits](../../docs/fluent-validation.md).

Screens, forms, domain contracts, validators and normalization live together under
`Features/<Feature>/`. `Shared` holds bootstrap, shell, transport, generic UI and
demo persistence infrastructure; there is no separate `Client` application.

Forms preserve server field errors, display persistent messages below their
controls and focus the first invalid field. Correction clears that field's errors
without clearing unrelated errors or losing the draft. Browser validation does not
intercept submission. Blank numeric drafts stay blank instead of becoming zero;
the deal company is optional, matching its C# contract. C# business rules remain
authoritative; browser helpers bind input and display errors.

## Build and run

From the repository root, with .NET SDK from global.json, Bun 1.5.0, and Node 22:

```sh
bash scripts/build-crm.sh
cd artifacts/crm
ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS=http://0.0.0.0:3000 dotnet Shalimar.Crm.dll
```

Open localhost:3000 on the machine running the application. Generated files are
recreated by the C# build; do not hand-edit or duplicate the TypeScript contracts.

For client development, build C# once, run `bun run dev` in this directory, and run
the C# host with ASPNETCORE_ENVIRONMENT=Development. Vite uses port 5173; the ASP.NET
host remains the browser entry point.

## Verification

```sh
dotnet test tests/Shalimar.Crm.Tests
bun test samples/Shalimar.Crm/tests/report-model.test.ts
cd samples/Shalimar.Crm/tests
bun install --frozen-lockfile
bun x playwright install chromium
CRM_BASE_URL=http://127.0.0.1:3000 bun run test
```

Browser tests use fresh contexts and real production mutation requests. The full
framework verifier remains `bash scripts/verify.sh`. Review records are under
`docs/crm/reviews` at the repository root.
The component-library expansion has its own reviews and measured bundle evidence
under `docs/crm/workbench`.

## Fly.io

Public demo: **https://shalimar-crm-marafiq.fly.dev/**. The deployed workbench uses
fictional seed data and browser-local edits. [Current deployment verification](../../docs/crm/repair/README.md)
records the image identity and public checks.

Run from the repository root. The Dockerfile builds both the .NET application and
its Vite assets, runs as the runtime image's non-root user, and exposes port 8080.
The public service forces HTTPS and checks `/health`. No volumes or database are
required. Run one demo machine; multiple instances require a shared ASP.NET Data Protection key ring. Machines may stop when idle and start automatically on a request.

```sh
fly auth login
fly apps create shalimar-crm-marafiq
fly deploy . --config samples/Shalimar.Crm/fly.toml --ha=false
```

The build context is the repository root (`.`); Fly resolves `build.dockerfile`
relative to the configuration file, beside `fly.toml`.
The app name in fly.toml must belong to your Fly organization. If using a different
name, change that one setting before deploying. Keep credentials in Fly/your local
credential store or FLY_API_TOKEN; never commit tokens. Changing machines can mint
new antiforgery keys; a stale token is rejected safely and no mutation is replayed.
