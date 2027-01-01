#!/usr/bin/env pwsh
# Executed against the actual dotnet-new output, not just the template source tree.
param(
    [Parameter(Mandatory)][string]$ApplicationPath,
    [switch]$Built
)
$ErrorActionPreference = "Stop"
if (Test-Path (Join-Path $ApplicationPath "Client")) {
    throw "Application architecture violation: Client directory is forbidden; feature code belongs in Features."
}
foreach ($file in @("Shared/main.tsx", "Shared/root.tsx", "Shared/pages.ts", "Shared/mutations.ts", "Shared/runtime/index.ts", "Features/Home/route.tsx", "Features/Home/HomeProps.cs", "Features/Example/route.tsx", "Features/Example/ExampleProps.cs", "Features/Example/QuoteContracts.cs", "Features/Example/QuoteForm.tsx")) {
    if (-not (Test-Path (Join-Path $ApplicationPath $file) -PathType Leaf)) {
        throw "Missing feature-owned application convention: $file"
    }
}
$routes = Get-Content (Join-Path $ApplicationPath "Generated/shalimar-routes.g.ts") -Raw
if (-not $routes.Contains("rootRoute('Shared/root.tsx'")) {
    throw "Generated routes must use Shared/root.tsx."
}
if ($Built) {
    $manifest = Get-Content (Join-Path $ApplicationPath "wwwroot/dist/.vite/manifest.json") -Raw | ConvertFrom-Json -AsHashtable
    if (-not $manifest.ContainsKey("Shared/main.tsx") -or -not $manifest["Shared/main.tsx"].file) {
        throw "Production manifest must expose Shared/main.tsx."
    }
    if ($manifest.ContainsKey("Client/main.tsx")) {
        throw "Production manifest contains a forbidden legacy Client entry."
    }
}
Write-Host "  Verified feature-owned layout with Shared bootstrap" -ForegroundColor Green
