# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

Shalimar is a .NET 10 + React framework. ASP.NET serves the HTML shell, production assets, and navigation data through the same component endpoints; React renders the UI in the browser. The contract compiler derives TypeScript JSON types, application context, URL helpers, and route metadata from C# declarations. It also compiles typed mutation inputs, results, paths, and runtime validation schemas. It does not generate React components, hooks, Zod schemas, forms, or subscriptions.

Application domains must use meaningful C# types: enums for closed choices,
Guid for identifiers, DateOnly for dates, and Uri for URLs. Use the strict
ShalimarEnumConverter when generated contracts must remain finite in both directions.
Business validation uses FluentValidation RuleFor/RuleForEach expressions; do not
replace property references with handwritten field-name strings or recreate a
string-based validation DSL. Client domain types come from generated contracts.

## Architecture and release requirements

The application is owned by .NET; React supplies its browser UI. Node.js must not
be a production service or runtime dependency. Vite/Bun build and development
tooling does not change that hosting boundary.

Do not create a `Client` application directory in the template or samples.
Feature screens, forms, details, domain contracts and validators belong under
their `Features/<Feature>/` directory. Routes must load their feature's UI there,
not wrap a centralized parallel application. `Shared` is for genuinely shared
bootstrap, transport, shell, generic UI and demo persistence infrastructure;
do not relocate an application-wide `views` or `forms` collection into it.

Keep structured validation errors through to the field that owns them. Forms
must show persistent, accessible inline messages, focus the first invalid field,
preserve drafts, and support correction. Native browser blocking or a single
generic alert is not sufficient validation UX. C# rules remain authoritative;
do not duplicate business validation in handwritten browser schemas.

Release reviews must explicitly verify architecture conformity and invalid form
interactions, in addition to contracts, successful CRUD and build results.
Run `bash scripts/verify-architecture.sh` as part of repository verification.
Document unimplemented vision capabilities as unfinished; a working showcase
does not establish that the whole framework vision is complete.

Read [the support profile](docs/contracts.md) and [compiler architecture](docs/compiler-architecture.md) before extending contract behavior. Unsupported contracts must fail explicitly and suppress every artifact.

Read [the page protocol](docs/runtime-protocol.md) before changing rendering or navigation. Maintain one serializer for HTML/bootstrap and JSON, declared generic types, the normal ASP.NET authorization pipeline, cancellation, and isolation between users and navigations.

## Commands

```bash
# Restore dependencies
./scripts/restore.ps1

# Full integration setup: pack → clean → install template → create IntegrationApp → build → verify
./scripts/integration.ps1

# Quick iteration (skip packing, reuse existing artifacts)
./scripts/integration.ps1 -SkipPack

# Run all tests
./scripts/test.ps1

# Run only Playwright E2E tests
./scripts/test.ps1 -Integration

# Run only unit tests
./scripts/test.ps1 -Unit

# Run IntegrationApp manually
cd src/Shalimar.IntegrationApp && dotnet run

# Pack all NuGet packages to artifacts/
./scripts/pack.ps1
```

## Architecture

```
Roslyn Source Generator
         │
         ├──► C#: Routes.g.cs
         │
         └──► TypeScript (embedded, extracted by MSBuild):
              ├── shalimar-routes.g.ts
              ├── shalimar-route-defs.g.ts
              ├── shalimar-types.g.ts
              └── shalimar-paths.g.ts
```

**Build-time generation:**
- `dotnet build` → Roslyn generates C# routes + TypeScript files in `Generated/`
- `bun run build` → TanStack Router plugin generates `routeTree.gen.ts` + Vite outputs hashed assets to `wwwroot/dist/`

## Project Structure

| Project | Purpose | Target |
|---------|---------|--------|
| `Shalimar.Runtime` | Unified runtime: ASP.NET Core extensions + TypeScript source | net10.0 |
| `Shalimar.FluentValidation` | FluentValidation rules mapped to structured mutation field errors | net10.0 |
| `Shalimar.SourceGenerator` | Roslyn code generation | netstandard2.0 |
| `Shalimar.MSBuildTasks` | Build-time TypeScript extraction | netstandard2.0 |
| `Shalimar.RoslynAnalyzer` | Compile-time diagnostics | netstandard2.0 |
| `Shalimar.Vite` | Vite dev server integration | net10.0 |
| `Shalimar.Templates` | `dotnet new shalimar` template | NuGet template |
| `Shalimar.IntegrationApp` | Test app created from template (gitignored) | net10.0 |

**Roslyn Components (netstandard2.0):** SourceGenerator, RoslynAnalyzer, MSBuildTasks must target netstandard2.0 with LangVersion 12 for Roslyn compatibility.

## Testing

**Unit tests:** xUnit contract compilation/execution, strict TypeScript, serializer parity, route matching, incremental-driver, and build-lifecycle tests
```bash
dotnet test --filter "Category!=Integration"
```

**E2E tests:** Playwright tests validate IntegrationApp
```bash
dotnet test tests/Shalimar.IntegrationPlaywrightTests --filter "Category=Integration"
```

**Key E2E validations:**
- `Shell_Contains_Context` - context in inert `__SHALIMAR_PAGE__` bootstrap
- `Shell_Contains_Version` - deployment identity in the page envelope
- `Shell_Has_Hashed_Assets` - `/dist/assets/` in HTML
- `Home_Renders` - `<h1>Welcome` visible
- `No_Console_Errors` - Zero browser console errors
- Page navigation - fresh parameter/query/history data, committed context/title,
  deployment reloads, redirect handoff, and obsolete-response rejection

**Prerequisites:** Run `./scripts/integration.ps1` before Playwright tests to create IntegrationApp.

## Delivery Model

All packages delivered via single NuGet template:
```
Shalimar.Templates.nupkg
├── Shalimar.Runtime (dependency)
├── Shalimar.FluentValidation (dependency)
├── Shalimar.SourceGenerator (dependency)
├── Shalimar.MSBuildTasks (dependency)
├── Shalimar.RoslynAnalyzer (dependency)
├── Shalimar.Vite (dependency)
└── Shared/runtime/ (TypeScript source bundled by Vite)
```

End user installation:
```bash
dotnet new install Shalimar.Templates
dotnet new shalimar -n MyApp
cd MyApp
dotnet run
```

## Version sources

- `global.json`: .NET SDK 10.0.101, with `latestPatch` roll-forward.
- `Directory.Build.props`: C# 14 by default; Roslyn/MSBuild components use C# 12 and netstandard2.0.
- `Directory.Packages.props`: centrally managed NuGet versions, including Roslyn 4.12.0 and Playwright 1.57.0.
- Root `package.json`: TypeScript 5.9.3, TanStack React Router 1.172.1, virtual-file-routes 1.162.1.
- Template `package.json`: the same exact router pins; React `^19.0.0`, Vite `^6.0.0`, TypeScript `^5.7.0` and other entries remain ranges.
- `bun.lock`: resolved repository dependency versions. Template installations resolve their declared ranges independently.

Do not describe ranged dependencies as pinned releases or copy stale resolved versions into guidance. Update router parity tests alongside router dependency changes.

## Troubleshooting

| Problem | Fix |
|---------|-----|
| Old NuGet packages cached | Delete `~/.nuget/packages/shalimar*` |
| Generated TypeScript missing | Check `dotnet build` output for errors |
| routeTree.gen.ts missing | Run `bun run build` in IntegrationApp |
| Playwright tests fail | Run `./scripts/integration.ps1` first |
