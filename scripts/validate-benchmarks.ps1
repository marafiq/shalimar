#!/usr/bin/env pwsh
# Exercise real production fixture hosts without collecting performance timings.
param([switch]$NoBuild)
$ErrorActionPreference = "Stop"
$RepoRoot = Join-Path $PSScriptRoot ".."
foreach ($name in @("Shalimar.Runtime.Benchmarks", "Shalimar.Mutation.Benchmarks")) {
    $project = Join-Path $RepoRoot "benchmarks/$name/$name.csproj"
    $arguments = @("run", "--project", $project, "--configuration", "Release")
    if ($NoBuild) { $arguments += "--no-build" }
    $arguments += @("--", "validate")
    Write-Host "Validating production benchmark fixtures: $name (no timings)" -ForegroundColor Cyan
    dotnet @arguments
    if ($LASTEXITCODE -ne 0) { throw "Benchmark fixture validation failed: $name" }
}
