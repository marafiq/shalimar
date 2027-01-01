# Mutation compiler baseline scaling

Measured source: `4acfdec`. This is baseline evidence, not an exact-final-source claim after subsequent named-convention changes. Six serial Release processes: 10/100/500 mutations, flat and grouped, 15 samples per full-generation/edit stage, 20 retained no-ops. Generated C# compiled before measurements and after every edit family; all six artifacts including MutationCatalog.g.cs were checked.

| Mutations | Shape | Stage | Median ms [min–max] | Median allocated bytes |
|---:|---|---|---:|---:|
| 10 | flat | fresh_driver_prebound_warm | 136.890 [66.558–273.207] | 2,259,552 |
| 10 | flat | retained_noop | 0.022 [0.020–6.061] | 6,712 |
| 10 | flat | unrelated_edit | 0.253 [0.167–1.659] | 16,232 |
| 10 | flat | request_dto_edit | 98.040 [50.080–201.709] | 3,240,744 |
| 10 | flat | response_dto_edit | 59.086 [43.391–86.863] | 3,214,312 |
| 10 | flat | route_edit | 117.295 [74.601–173.325] | 3,202,984 |
| 10 | grouped | fresh_driver_prebound_warm | 84.254 [26.826–153.224] | 2,231,392 |
| 10 | grouped | retained_noop | 0.023 [0.020–5.304] | 6,712 |
| 10 | grouped | unrelated_edit | 0.167 [0.138–2.047] | 16,008 |
| 10 | grouped | request_dto_edit | 208.418 [85.521–531.071] | 3,208,136 |
| 10 | grouped | response_dto_edit | 75.096 [62.284–272.761] | 3,180,448 |
| 10 | grouped | route_edit | 60.366 [34.872–135.960] | 3,218,968 |
| 100 | flat | fresh_driver_prebound_warm | 399.008 [281.424–941.966] | 21,968,176 |
| 100 | flat | retained_noop | 0.019 [0.016–5.665] | 6,712 |
| 100 | flat | unrelated_edit | 0.189 [0.121–1.352] | 18,816 |
| 100 | flat | request_dto_edit | 388.938 [262.376–682.490] | 29,428,696 |
| 100 | flat | response_dto_edit | 290.609 [180.239–446.821] | 29,179,424 |
| 100 | flat | route_edit | 300.164 [208.599–444.360] | 28,978,320 |
| 100 | grouped | fresh_driver_prebound_warm | 316.447 [249.356–631.086] | 21,026,920 |
| 100 | grouped | retained_noop | 0.019 [0.017–3.450] | 6,712 |
| 100 | grouped | unrelated_edit | 0.272 [0.120–0.975] | 16,008 |
| 100 | grouped | request_dto_edit | 340.112 [209.703–576.522] | 28,594,032 |
| 100 | grouped | response_dto_edit | 248.854 [162.407–574.019] | 28,263,992 |
| 100 | grouped | route_edit | 230.015 [130.669–440.912] | 28,648,832 |
| 500 | flat | fresh_driver_prebound_warm | 643.615 [477.085–1481.471] | 104,900,952 |
| 500 | flat | retained_noop | 0.015 [0.010–4.555] | 6,712 |
| 500 | flat | unrelated_edit | 0.167 [0.116–1.245] | 28,208 |
| 500 | flat | request_dto_edit | 1544.756 [1134.909–1907.076] | 145,377,072 |
| 500 | flat | response_dto_edit | 1634.378 [1133.905–2160.407] | 145,219,640 |
| 500 | flat | route_edit | 1412.320 [1071.694–1743.299] | 143,969,112 |
| 500 | grouped | fresh_driver_prebound_warm | 562.229 [413.007–1584.611] | 99,105,248 |
| 500 | grouped | retained_noop | 0.016 [0.011–3.472] | 6,712 |
| 500 | grouped | unrelated_edit | 0.133 [0.111–0.947] | 16,008 |
| 500 | grouped | request_dto_edit | 1274.410 [930.197–1674.975] | 141,732,144 |
| 500 | grouped | response_dto_edit | 1234.498 [909.011–1698.693] | 140,797,888 |
| 500 | grouped | route_edit | 1430.764 [1141.313–2062.722] | 142,882,264 |

Retained no-op and unrelated-body edits demonstrate useful reuse; request/response/route contract edits regenerate the entire set. At 500 flat mutations, contract-edit medians are about 1.4–1.6 seconds and allocate about 144–145 MB. This is a noticeable edit-time cost, not a per-mutation incremental compiler. Allocation growth from 100 to 500 is approximately linear in these fixtures; noisy timing is not a hardware-independent complexity proof.

Grouped declarations do not exhibit a catastrophic group-resolution scaling cliff here. Distinct request/item/success/error types share nested address and generic-page shapes. The 500-mutation artifacts total about 2.13 million characters, making output size material.

Replacement parsing/compilation setup is outside edit timing; demanded semantic work is inside. Neither whole dotnet build nor TypeScript compilation is measured. Raw samples, generated sizes, environment and binary hashes: compiler-{flat,grouped}-{10,100,500}.json. Aggregates: compiler-summary.json.

No blanket compiler rewrite is recommended. Preserve no-op/unrelated-edit reuse. Finer dependency tracking is a future architectural optimization if large applications need lower edit latency; whole-set regeneration currently favors correctness across cross-file DTO/metadata changes.
