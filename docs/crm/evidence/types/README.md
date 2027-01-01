# Type/API review evidence

These are preserved artifacts from the independent review, plus root's subsequent
canonical verification log. See [the review](../../reviews/types-and-api.md) for
scope, findings, exact counts, and the distinction between those runs.

- `crm-judge-*.log`: reviewer's original no-build runtime, generator, and CRM replays.
- `crm-framework-verify.log`: root's later fresh canonical build and verifier,
  inspected by the reviewer; 449 .NET unit tests, 86 TypeScript tests, and 23
  framework browser tests passed. This closes the original generator test-copy
  freshness concern. These browser tests are not CRM product-browser tests.
- `probe/Program.cs` and `Probe.csproj`: original scratch probe, linking real CRM
  source and loading built runtime/analyzer DLLs. No production source was copied
  into a substitute implementation.
- `probe/run.log`: 26 passing assertions and the observed `OverridePropertyName`
  configuration exception. `probe/source-identities.txt` identifies the original
  source and binaries; it is not an identity claim about later canonical builds.
- `probe/generated/`: C# output produced by the scratch analyzer build.
- `probe/edge-types.ts`: TypeScript extracted from that generated output.
- `probe/crm-types.g.ts`: the reviewed CRM generated TypeScript snapshot, verified
  against its recorded SHA-256 when archived.
- `probe/types.ts` and the empty `types.log`: 13 equality assertions and seven
  expected-error assertions; the original tsc command exited 0.

Original source files/logs retain historical absolute paths. No bin/obj directories
or dependencies are archived. `SHA256SUMS` covers the archived files.

## Replay from another checkout

From the repository root, first restore/build the current runtime and generator
using the normal repository workflow. The runtime probe then tests current linked
CRM sources and current Debug DLLs; it is not a reproduction of an old binary if
those sources changed. Run in a temporary directory to keep build output out of
this evidence archive:

```sh
export CRM_REVIEW_REPO="$PWD"
export CRM_REVIEW_TMP="$(mktemp -d)"
cp -R docs/crm/evidence/types/probe/. "$CRM_REVIEW_TMP/"
python3 - <<'PY'
import os
from pathlib import Path
folder = Path(os.environ['CRM_REVIEW_TMP'])
project = folder / 'Probe.csproj'
project.write_text(project.read_text().replace('/workspace/shalimar-crm', os.environ['CRM_REVIEW_REPO']))
# Static TS evidence replay uses the exact archived generated contracts.
types = folder / 'types.ts'
types.write_text(types.read_text().replace('/workspace/shalimar-crm/samples/Shalimar.Crm/Generated/shalimar-types.g', './crm-types.g'))
PY
dotnet run --project "$CRM_REVIEW_TMP/Probe.csproj"
bun node_modules/typescript/bin/tsc --strict --noEmit --skipLibCheck --target ES2022 --module ESNext "$CRM_REVIEW_TMP/types.ts"
```

The second command checks the archived type evidence. To check newly generated CRM
contracts instead, point that import at the current sample's Generated directory.
No performance benchmark was run or inferred from these correctness checks.
