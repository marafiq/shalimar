# Independent mutation schema allocation-change review

Verdict: ACCEPT the reviewed runtime optimization for scoped correctness and resource behavior. No concrete blocker found. This is not final performance acceptance or a new certification of all compiler conventions/client behavior.

Reviewed diff: baseline 4acfdec to frozen working-tree MutationInputSchema.cs and MutationRuntime.cs in /workspace/shalimar-mutations. The runtime was independently rebuilt Release (zero warnings/errors), then copied into an isolated scratch probe. Exact source and tested DLL hashes are in source-hashes.txt. No production source edits were made.

Artifacts: Program.cs, Boundaries.cs, Probe.csproj, lib/ copied DLLs, actual emitted obj/generated/MutationCatalog.g.cs, results.json. Run `dotnet run --project Probe.csproj -c Release` from this folder. The copied analyzer binary is the same compiler binary used in the preceding resource recheck; it generates actual TaggedUnion and wide-object schemas. Later compiler route-convention changes are outside this runtime-only probe.

Independent results:

- Actual generated recursive schema at depths 4/8/12/16/20/24, child before discriminator, second tagged subtype selected: all valid, all successfully deserialize with fixed input options, no cancellation deadline exceeded. Five validation observations per depth retained in raw JSON. Concurrent repository verification makes these observations unsuitable for performance acceptance; no speed claim is made here.
- Null/unknown/missing discriminator, conflicting and identical duplicate discriminators, and null non-nullable root node all rejected.
- 394 additional boundary assertions passed. Generated 63-, 64-, and 65-field request records were submitted in reverse property order; every field was independently omitted and duplicated. Missing and duplicate paths/codes remained exact, valid inputs passed, and empty inputs retained the 64-error cap.
- Public validation results exactly matched internal ValidateParsed for strictly parsed nonduplicate boundary inputs, including valid/invalid wide objects and array/map error paths.
- Duplicate inputs remained rejected by public Validate, including maps, unknown JSON (`Any`), empty property names, and escaped `/`/`~` names. Strict JsonDocument parsing rejected the same duplicate payloads before the internal fast path could be used.
- Pre-cancelled validation threw; later validations use fresh state.

Source conclusions:

1. Compact tracking is limited to at most 64 declared properties, so its indices are 0–63. Larger declarations use an exact ordinal name set, avoiding bit-wrap aliasing. Known compact fields and dynamic/unknown names are tracked independently.
2. Required-member checks use the same generated indices/names as property lookup. Presence is distinct from successful value validation, preserving errors for invalid supplied values without inventing missing errors.
3. Path push/pop is balanced through ordinary traversal and union attempts. JSON Pointer text is materialized only for errors, with `~` -> `~0`, `/` -> `~1`, numeric array indices, and empty-name segments preserved. Exceptional traversal exits the entire call; no mutable path is shared across requests.
4. Nullable unions with one compatible JSON kind recurse once; tagged dispatch still selects a single variant before child traversal. The earlier exponential recursive-input blocker remains resolved.
5. The sole production ValidateParsed call follows JsonDocument.Parse with AllowDuplicateProperties=false (MutationRuntime.cs:75/80). Public Validate retains duplicate checking. Keep this precondition if future callers are added.

Limits: this review does not prove arbitrary hand-authored schema graphs safe, nor generalize to unbounded application output, malicious application code, or every serializer customization. Broader endpoint authorization, antiforgery, typed outcome, cancellation, and after-commit uncertainty judgments remain as previously reviewed. The reported full runtime suite was not independently rerun here; this report covers independent source inspection and the scratch probes above.

## Final POST-method guard addendum

ACCEPTED. The subsequent MutationRuntime.Prepare guard rejects non-POST methods with HTTP405, Allow:POST, and unsupported_method before protocol negotiation, CSRF, body parsing, validation, application filters, and handler invocation. Only cancellation and the immutable asset snapshot lookup precede it. This is defense in depth against mutated endpoint HTTP-method metadata; it does not substitute for the separate compiler convention analysis.

Independent execution: ChangedEndpointMethodMetadataCannotTurnMutationIntoGet passed (1/1). Its real HTTP GET carries a valid body/token/version against endpoint metadata changed to GET and verifies both application-filter and handler execution counters remain zero, plus private response headers and the405 envelope. Full current runtime suite then passed79/79, zero failures/skips, using the just-built test output. No timing acceptance is inferred from these concurrent test runs.

Evidence: post-guard-test.log, final-runtime-tests.log, post-guard-hashes.txt. These source hashes identify the later guard change and supplement the earlier optimization source-hashes.txt.
