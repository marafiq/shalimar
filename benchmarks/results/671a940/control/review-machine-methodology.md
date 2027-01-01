# Controlled 500-flat full-generation comparison

Purpose: investigate the 469→588 ms median difference between historical baseline and final default-runtime matrix. Results do not replace that matrix.

The scratch harness copies committed671a940 Program.cs/Fixture.cs, adding only a full-only argument that skips the later no-op/edit loops. Setup, initial binding, first generator run, generated-C# validation, three fresh-driver warmups and15 measured fresh-driver runs are preserved. Both revisions run this identical compiled executable. All output files are byte-identical except Shalimar.SourceGenerator.dll; copy-verification.json records this and shared Runtime/benchmark hashes. Runtime source diff e33ef83..671a940 is empty. Fixtures245090 source characters,318 references and generated lengths are checked.

Default-runtime order: e33ef83,671a940,671a940,e33ef83;15 measured full runs per process. Raw files0-* through3-* and summary.json preserve every observation, including descending/nonstationary samples. Follow-up no-tiering-* files use the identical executable/settings with the sole environment change DOTNET_TieredCompilation=0, one old process then one new process,15 measurements each. This explicitly labeled optimized-JIT control separates a potential steady algorithm cost from short-run tiering; it does not represent default-runtime performance or erase default observations.

Default runner: `python /workspace/scratch/judge-flat-control/run.py`. Example no-tiering command:
```
DOTNET_TieredCompilation=0 /home/agent/.dotnet/dotnet /workspace/scratch/judge-flat-control/e33ef83/Shalimar.Compiler.Benchmarks.dll 500 flat 15 warm full-only
```
Repeat with671a940 directory. Build scratch harness Release if reproducing from source. Keep all processes serial and no concurrent builds/tests. No production source files were edited.
