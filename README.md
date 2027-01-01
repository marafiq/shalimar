# Shalimar

> React components, C# contracts, and a .NET production host.

---

## What is Shalimar?

The vision is a .NET-owned reactive application: C# defines contracts, validation,
data loading, mutations, invalidation and subscriptions; generated browser
integrations connect those definitions to React UI. Applications should not need
a separately maintained SPA or a Node.js production service. The roadmap below
remains part of that vision, even where implementation is unfinished.

Shalimar is a .NET 10 + React framework that derives client contracts from C# endpoint declarations and JSON DTOs. Its Roslyn compiler generates TypeScript wire types, URL helpers, and route metadata. You write the React components; .NET serves initial HTML, fresh navigation data, and typed mutations through standard ASP.NET endpoints. Shared client validation and deferred data loading remain roadmap goals.

Applications are organized by feature. Each feature owns its C# contracts and
validators together with its React screen and forms. There is no separate
`Client` application directory. `Shared` holds the small browser bootstrap and
genuinely cross-feature infrastructure; .NET remains the production host.

Explore the [CRM showcase](samples/Shalimar.Crm/README.md): seven Tailwind pages,
typed C# domains, generated mutation contracts, and FluentValidation rules, with
fictional data and browser-local edits. [Try the live CRM](https://shalimar-crm-marafiq.fly.dev/)
or build it with `bash scripts/build-crm.sh`.
The [verification record](docs/crm/verification.md) includes screenshots, independent
reviews, test results, and deployment status.
The [initial Fly.io delivery record](docs/crm/deployment/README.md) documents the first public deployment.
The latest [architecture and validation repair](docs/crm/repair/README.md) records
the feature layout, inline form behavior, three reviews and verified Fly release.

---

## Getting Started

```bash
dotnet new shalimar -n MyApp
cd MyApp
dotnet run
```

Use the application URL printed by ASP.NET. For development HMR, run the Vite dev server with `bun run dev` alongside the .NET application.

---

## Zero-step restore/build/test (framework repo)

This repo is designed to support TDD for **every component** (Runtime, SourceGenerator, RoslynAnalyzer, MSBuildTasks, Vite) with unit tests, plus an end-to-end **template → IntegrationApp → Playwright** pipeline.

### Canonical workflow (do not reinvent)

- **Bootstrap once per machine** (installs `pwsh`, the `.NET SDK` pinned by `global.json`, and `bun` into user-local folders):

```bash
bash ./scripts/bootstrap.sh
export PATH="$HOME/.pwsh:$HOME/.dotnet:$HOME/.bun/bin:$PATH"
```

- **Then every time** (single source of truth for restore/build/test/integration/E2E):

### One command (Linux/macOS)

```bash
bash ./scripts/verify.sh
```

### One command (PowerShell)

```powershell
./scripts/verify.ps1 -VerifyTsPropagation
```

What it does:
- **restore**: `dotnet restore` + `bun install`
- **build**: `dotnet build`
- **unit tests**: runs each unit test project under `tests/` (excludes Playwright by design)
- **benchmark fixture checks**: starts the production page/mutation benchmark hosts and checks their outputs without collecting timings
- **integration pipeline**: pack local NuGets → `dotnet new shalimar` → build IntegrationApp → run Playwright

Playwright artifacts:
- **always**: `tests/TestResults/playwright/<TestName>/{console.log,page-errors.log}`
- **on failure**: `failure.png`, `failure.html`, `exception.txt`

Override root via `SHALIMAR_TEST_ARTIFACTS`.

### Proof that runtime TypeScript is delivered via the template (no manual copying into the generated app)

`verify` includes an explicit proof step:
- It temporarily appends a unique marker comment to `src/Shalimar.Runtime/ts/src/index.ts`
- Packs the template
- Runs `dotnet new shalimar`
- Verifies the marker exists in the generated app at `Shared/runtime/index.ts`
- Restores the original `index.ts` (no repo changes left behind)

---

## Two developer experiences

### Framework developers (local NuGet workflow)

- Build and pack local packages:

```bash
pwsh ./scripts/pack.ps1 -Version 1.0.0-local
```

- Use the local `artifacts/` folder as a package source (the integration pipeline generates an app-local `nuget.config` that points at `artifacts/`).

### End consumers (`dotnet new shalimar`)

- Install the template (from NuGet, or from a local `.nupkg` during development) and create an app:

```bash
dotnet new install Shalimar.Templates
dotnet new shalimar -n MyApp
```

---

## IntegrationApp dev loop (HMR)

For framework development, the ideal local loop is:
- keep the app running in **Development**
- keep Vite running with **HMR**
- iterate on framework packages, then re-run `scripts/integration.ps1 -SkipPack` (or `scripts/verify` if you want a full reset).

---

## Contract compiler

The implemented contract compiler generates deterministic C# and TypeScript routes
and JSON wire types from semantic C# declarations, including complex DTO graphs.
Unsupported or ambiguous contracts fail the build instead of producing guessed output.
See [the supported contract surface and verification model](docs/contracts.md).

## Implemented foundation

- C# and TypeScript URL helpers with encoded, typed route arguments.
- JSON wire contracts for supported nested, recursive, generic, and polymorphic DTOs.
- Explicit diagnostics for unsupported contracts; no partial contract publication.
- A versioned page protocol with generated context types, authenticated navigation,
  safe document bootstrap, cancellation, and deployment mismatch handling.
- Typed mutations with separate input contracts, generated structural validation,
  antiforgery protection, and explicit uncertain-outcome handling without replay.
- A reusable [FluentValidation integration](docs/fluent-validation.md) preserving
  typed rule failures as field errors through the starter and CRM forms.
- Vite development integration and fingerprinted production assets served by .NET.
- Template packaging, contract compiler tests, and a browser integration pipeline.

See [the page protocol](docs/runtime-protocol.md) for registration, middleware order,
wire behavior, and its supported boundaries. See [typed mutations](docs/mutations.md)
for request contracts, server validation, and safe write transport, and
[mutation quality evidence](docs/mutation-quality.md) for verification and independent reviews.

## Generated artifacts

For `MapGet("/posts/{id:int}", ...).AsComponent<PostProps>()`, the public helpers
are `Shalimar.Generated.Routes.PostProps(id)` and `paths.postProps({ id })`.
The props contract is available as `ComponentProps['postProps']`.

```text
Roslyn Source Generator
├── Routes.g.cs
├── MutationCatalog.g.cs (when mutations are declared)
└── TypeScript embedded in generated C#, extracted by MSBuild:
    ├── shalimar-types.g.ts
    ├── shalimar-paths.g.ts
    ├── shalimar-route-defs.g.ts
    └── shalimar-routes.g.ts
```

TanStack's build tooling separately produces `routeTree.gen.ts`. React components
and application code remain handwritten. See [compiler architecture](docs/compiler-architecture.md)
for incremental processing, analysis caches, and extension rules.

## Roadmap

The broader vision includes server-defined deferred/lazy/streamed data,
FluentValidation-to-Zod schemas and form defaults, mutation hooks with automatic
cache invalidation, and typed SSE subscriptions. These APIs and generated artifacts are
not implemented by the current compiler. Immediate page data uses the runtime
navigation protocol. The HTML shell is not React server-side rendering.

---

## Why the name "Shalimar"?

Named after **Shalimar Gardens** in Lahore.

---

## Status

Under active development. Targeting .NET 10.
