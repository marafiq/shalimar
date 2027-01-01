# Mutation foundation evidence

Start with the [final independent verdict](FINAL-REVIEW.md) for separate speed,
maintainability, and code-quality judgments, or the
[release quality record](../../../docs/mutation-quality.md) for verification totals.
Final production source is `d4b8645`; later commits contain documentation/evidence.
The three runtime process pairs and `compiler-final-grouped-500.json` measure that
source. The full compiler matrix is the earlier baseline, as labeled below.

The initial implementation and benchmark harnesses are committed at `4acfdec`.
`commit.txt`, `source-sha256.txt`, binary hashes in each JSON file, and
`dotnet-info.txt` identify measured sources and environment. Later optimization
measurements record their own identities; do not treat an earlier result as a
measurement of a later revision.

Runtime samples measure in-process registered endpoint execution, including real
antiforgery validation, strict JSON decoding, generated structural validation, and
compact typed response serialization. They exclude network, routing/authorization
middleware, and token acquisition. The ASP.NET controls have fewer guarantees:
serializer nullable annotations do not validate generic/collection elements.
Schema-only samples use an already parsed document. All allocations are allocated
bytes, not retained memory or peak RSS. Timing summaries are medians of batch means,
not individual-request percentiles. See the harness READMEs for reproducible commands.

Compiler samples cover flat/grouped registrations at 10, 100, and 500 mutations,
fresh generation, retained no-op, unrelated edits, and contract/route edits.
They validate generated C# and preserve raw samples. Whole MSBuild and TypeScript
compilation are excluded.

`reviews/` preserves independent scoped judgments and their executed evidence.
The original reports distinguish source inspection from tests they ran; their
scratch paths are historical. `reviews/probes/*.txt` archives original scratch
source with those paths preserved. Maintained regressions live in the repository's
runtime, compiler, TypeScript, and browser test projects. The shipping verdict and
verification totals are summarized in the mutation quality document.
