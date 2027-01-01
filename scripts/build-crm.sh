#!/usr/bin/env bash
set -euo pipefail
repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo_root"
bash scripts/verify-architecture.sh
bun install --frozen-lockfile
dotnet build samples/Shalimar.Crm -c Release
(cd samples/Shalimar.Crm && bun install --frozen-lockfile && bun run build && bun x tsc -p tests/tsconfig.fields.json)
dotnet publish samples/Shalimar.Crm -c Release -o artifacts/crm
