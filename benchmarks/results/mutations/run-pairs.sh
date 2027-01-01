#!/usr/bin/env bash
set -euo pipefail
export PATH="$HOME/.dotnet:$HOME/.bun/bin:$HOME/.pwsh:$PATH"
result_root=/workspace/shalimar-mutations/benchmarks/results/mutations
for pair in 1 2 3; do
  dotnet /workspace/scratch/mutation-benchmark-baseline/bin/Shalimar.Mutation.Benchmarks.dll warm 15 100 > "$result_root/runtime-baseline-pair$pair.json"
  dotnet /workspace/scratch/mutation-benchmark-optimized/bin/Shalimar.Mutation.Benchmarks.dll warm 15 100 > "$result_root/runtime-optimized-pair$pair.json"
done
