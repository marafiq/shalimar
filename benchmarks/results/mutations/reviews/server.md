# Independent mutation server resource recheck

Verdict: ACCEPT the correction of the recursive tagged-input resource blocker. No outstanding concrete server correctness blocker identified in the reviewed scope. This does not certify the unfinished browser integration, overall endpoint performance, or every possible CLR request shape.

Reviewed working tree: /workspace/shalimar-mutations, based on 3b862b1f104d7f9c3b9c7222ce5bf5efc5d52ba0. Changes were uncommitted when reviewed; source and tested binary SHA-256 identities are recorded in source-hashes.txt. No production edits were made.

The probe uses the actual Release source-generator DLL as an analyzer, compiles a fresh application with MapMutation<Request,Success,Failure>, retrieves its emitted MutationCatalogAttribute, and executes that generated catalog's input schema. It does not hand-construct TaggedUnion. Generated source is preserved in obj/generated; copied compiler/runtime DLLs are in lib. The emitted catalog contains TaggedUnion. Program.cs and Probe.csproj reproduce the test using dotnet run -c Release.

Fixture: abstract record Node with two tagged record subtypes A and B, each containing nullable Node Child. Request has required non-null Node. Every nested JSON object places child before $type and chooses B, previously the expensive second branch. Valid leaves are null. Five validation observations per depth; JSON parse and DTO deserialization excluded from timed intervals. Each depth uses a two-second cancellation deadline. Every valid input also successfully deserializes with the fixed input serializer. This is a bounded correctness/resource probe during other repository verification, not an isolated latency benchmark or p95 claim.

Results:

| Depth | Bytes (including request wrapper) | Validation range, five observations |
|---|---:|---:|
| 20 | 453 | 0.0668–0.0911 ms |
| 24 | 541 | 0.0938–0.2912 ms |

The first depth-4 observation included first-use/JIT cost (8.7088 ms); all raw observations remain in results.json. The original manually constructed equivalent Union probe exceeded three seconds at depth 20. These fixtures differ by a nine-byte root wrapper and use different processes/runtime phases, so the measurements are evidence that the pathological repeated traversal is removed, not a controlled speedup ratio.

Six negative cases rejected: null discriminator, unknown discriminator, missing discriminator, duplicate conflicting discriminator, duplicate identical discriminator, and null non-nullable root node. Error paths/codes are preserved in results.json. A nullable child remains accepted as intended. Runtime request parsing independently rejects duplicate JSON members before schema validation; the probe additionally verifies the public schema validator fails duplicates on an ordinary JsonDocument.

Source reasoning: TaggedUnion selects a single precompiled tag-map branch before traversing payload; invalid tags stop immediately. Ordinary nullable unions select compatible JSON kinds. Object/map traversal checks duplicate keys while checking structure; required-member presence uses its seen-set. Thus a late discriminator no longer causes each alternative to recursively validate the same child.

Broader reviewed server gates remain coherent: ordinary authorization precedes the endpoint; protocol/version/CSRF/size/structure/deserialization/business-validation precede application endpoint filters and handler invocation; typed outcome identity and invocation guard prevent ordinary filter substitution or double invocation; cancellation propagates; responses buffer serialization before publication; no automatic replay occurs. Cancellation, response loss, handler exceptions, and result serialization failures can still follow committed side effects, so client outcome-unknown semantics remain necessary. Server unit coverage was reported by its author; this recheck did not rerun the full server suite.

Remaining limits: no general proof for arbitrary hand-authored/cyclic schema objects, malicious application filters, arbitrary constructors/validators, deployment configurations, or unbounded output payloads. The accepted guarantee concerns compiler-generated schemas under the documented input profile and resource limits. Final speed judgment belongs to the isolated performance measurements.
