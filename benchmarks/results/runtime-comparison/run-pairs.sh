#!/usr/bin/env bash
set -euo pipefail
export PATH="$HOME/.dotnet:$HOME/.bun/bin:$HOME/.pwsh:$PATH"
benchmark_root=/workspace/scratch/runtime-benchmark-comparison
for pair in 1 2 3; do
  for revision in baseline optimized; do
    dotnet "$benchmark_root/$revision/Shalimar.Runtime.Benchmarks.dll" warm 15 100 > "$benchmark_root/$revision-$pair.json"
  done
done
