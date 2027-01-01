# Shalimar CRM showcase

Build a public, responsive CRM demo on Shalimar and Tailwind. Seed data is fictional;
edits remain in the visitor's browser. No database, login, email sending, or shared
server writes are implied. Real Shalimar page contracts and typed mutation validation
exercise the framework. Reset restores the deterministic seed.

## Shared contract

The authoritative model is `samples/Shalimar.Crm/Contracts.cs`, not a second
handwritten TypeScript model. All entity/owner IDs are Guid, optional relationship
IDs are Guid?, dates are DateOnly, websites are Uri. Closed choices use real C#
enums with the verified ShalimarEnumConverter so both generated directions remain
finite unions. Labels are distinct presentation data. CrmSnapshot.Options supplies
typed values/labels and deal-stage closure/probability metadata from C#.

Business rules use actual FluentValidation AbstractValidator<T>, RuleFor and
RuleForEach expressions. The thin mutation adapter translates library-produced
property paths into escaped JSON Pointers; applications do not write those paths.
Guid.Empty marks a new root record. Successful normalization assigns a new ID but
does not store anything server-side. The browser commits only typed successes.

Page routes: DashboardProps `/`, ContactsProps `/contacts`, CompaniesProps
`/companies`, PipelineProps `/pipeline`, TasksProps `/tasks`, ReportsProps `/reports`,
SettingsProps `/settings`. Each wraps CrmSnapshot Data. Real typed mutations are
saveContact, saveCompany, saveDeal and saveTask; the C# registrations and generated
MutationContracts define inputs, outputs and paths.

## Frontend ownership / interface

Root owns scaffolding, Client/{store,ui,forms,AppShell,main,root,pages,styles} and
deployment/integration. Page author owns Client/views/*.tsx and Features/*/route.tsx.
Backend author owns Program.cs, Contracts.cs, SeedData.cs, Validators.cs and backend tests.

`useCrm()` from `../store` inside views returns `{ data, saveContact, saveCompany,
saveDeal, saveTask, removeContact, removeCompany, removeDeal, removeTask, resetDemo,
notify }`. Save functions return Promise<boolean>, update persistent state only on
typed success, and display errors centrally. Remove functions return boolean and
guard relationships. notify(message) shows an accessible toast.

`useEditor()` from `../forms` returns `{ editContact(contact?), editCompany(company?),
editDeal(deal?), editTask(task?), showContact(contact), showCompany(company) }`.
Detail panels have editable notes and related data. Top-level app provider owns dialogs.

`ui.tsx` exports Button (variant primary/secondary/ghost/danger), Badge (tone
emerald/blue/amber/rose/slate), Avatar ({name,size?,color?}), EmptyState({title,
description,action?}), PageHeading({eyebrow?,title,description?,actions?}),
formatMoney(number,compact?), formatDate(string), exportCsv(filename,headers,rows).
Views may use lucide-react directly. Prefer semantic tables/forms, functional controls,
keyboard access, explicit empty states. Local filter/sort/export controls must work.

## Visual direction

Product name **Shalimar CRM**, workspace **Acme Studio**. Quiet professional editorial
style: warm white canvas #f6f7f9, white surfaces, ink #17221e, emerald #146c52 with
pale mint accents. 232px sidebar, generous content spacing, thin gray rules, restrained
shadows, 12px radius cards, small uppercase labels, crisp 13–14px body, 30px headings.
Sidebar grouped WORKSPACE/INSIGHTS, workspace switch/detail, bottom live-demo card.
Top bar breadcrumb, global search, notifications, avatar. No fake buttons. Mobile
navigation drawer, no body overflow, table horizontal scrolling inside boundaries.

Dashboard: KPI cards computed from deals/contacts/tasks, SVG revenue chart with period
control, deal-stage summary, prioritized tasks, activity feed. Contacts: search/status/
owner filters, sortable table, details and create/edit/delete/export. Companies: cards
or table, search, details and create/edit/delete. Pipeline: board/list switch, stage
filter, editable deals, accessible stage changes (not drag-only). Tasks: filters,
completion toggle, create/edit/delete. Reports: computed metrics, funnel, owner
performance, export. Settings: local workspace/user preferences and reset demo.

## Release gates

Build actual generated contracts, strict TypeScript, production .NET/Vite output.
Browser tests cover navigation, CRUD, validation, persistence/reset, pipeline, task
completion, export, mobile widths, keyboard dialogs, missing routes and error states.
Independent judges cover workflows/contracts, UX/accessibility, and delivery/quality.
Ship reviewed PR to main under standing user authorization. Publish to Fly.io once
account access is available. Never claim a public deployment from a local preview.
