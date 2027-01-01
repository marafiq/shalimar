# Reviewed compiler evidence: 671a940

The independent reviewer accepted speed, maintainability and engineering quality
within the documented compiler profile. See [the complete verdict](independent-review.md)
and [the concise quality record](../../../docs/compiler-quality.md).

- `matrix/`: final raw JSON observations, summary and environment for six fixtures.
- `baseline-e33ef83/`: original baseline observations used in the comparison.
- `control/`: same-executable old/new/new/old controls, optimized-JIT control,
  copied-file verification, and a bounded phase probe. The exact scratch harness
  variants are archived as `.cs.txt` to avoid compiling duplicate entry points.
- `verification.log`: successful canonical verification of the reviewed source.

The original review and methodology files retain absolute paths identifying the
review machine. The data are copied here unchanged. Use the committed
[benchmark instructions](../../README.md) and project to reproduce the main matrix.
The control harness uses the same fixture source and a full-only run mode; only the
generator DLL differs between its old/new output directories. The separate optimized
control explicitly sets `DOTNET_TieredCompilation=0`.

Raw results are observations on a shared virtual host, not portable latency promises.
Keep sample sequences, ranges, JIT settings and phase boundaries when comparing runs.
Interim revision 7258bdd and its CPU-overlapped run are not included in this evidence.
