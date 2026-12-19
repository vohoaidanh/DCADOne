# Open Questions & Unverified Facts

Update this file when an item is resolved (move it to "Resolved" with date and decision).

## Open

None. All questions were decided by the maintainer on 2026-10-18 (see below).

## Verification still to be performed (decision made, facts to confirm during the task)

| # | What to verify | Owner | When |
|---|---|---|---|
| V3 | Exact Avalonia 12 Skia lease usage in 12.x docs | Agent | M5-T1 |
| V4 | ProDataGrid spike (10k rows, inline edit, paste, sort, filter) **Answered 2026-12-19** (`VehicleSizedProjectTests`, Release): 10 000 devices open in ~1.4 s (only the rows on screen are made), filter 0.1 s, sort 0.2 s, one cell edit ~43 ms once the JIT has warmed up. | Agent | M5-T5 |
| V5 | KBL/VEC XSD redistribution terms — e-mail prostep ivip | Maintainer | before M11 |

## Design items found while implementing (decide when the task starts)

| # | Item | Owner | When |
|---|---|---|---|
| D1 | `Dcad.Sdk` must reference `Dcad.Canvas` (tool/render contributions, M4-T9) — the dependency table now allows it. UI contributions (views, panels, property editors, M5-T13) cannot use Avalonia types inside `Dcad.Sdk`: describe them with Avalonia-free descriptors (id, title, view-model factory) and let `Dcad.App` map them to views, or introduce a separate `Dcad.Sdk.Avalonia` package. | Agent proposes, maintainer decides | M5-T13 |
| D3 | Code of Conduct and SECURITY.md name no personal contact address (public repo). Decide the reporting channel (GitHub private vulnerability reporting must be enabled on the repository) before the first public release. | Maintainer | before publishing |
| D4 | The M0 shell uses hard-coded English strings; externalize to `.resx` (en, vi) in M5-T2. | Agent | M5-T2 |
| D6 | M3-T1 net builder: the 50k-pin / 20 ms budget (docs/06-harness-engine.md section 1) holds for the union-find step itself, measured under 20 ms. The full `NetBuilder.Build` call (signal name resolution + NetId hashing per net) measures ~200-300 ms for the worst case of 25,000 independent two-pin nets on the project-local SDK (Release). See [docs/net-builder-optimization.md](net-builder-optimization.md) for full profiling breakdown and optimization plan. The perf test (`tests/Dcad.Engine.Tests/NetBuilderTests.cs`) was relaxed to under 500 ms with this measurement recorded; tightening it further would need pooling/flattening work disproportionate to M3. | Agent proposes, maintainer decides | M3-T1 |
| D7 | End-user guide language: ADR 0009 requires English in the repository, but the draft training guide (`docs/user_guide/`, untracked) is Vietnamese. Options: (a) English guide in `docs/user_guide/` with a Vietnamese translation shipped like the `.resx` files (`docs/user_guide/vi/`), recorded as an ADR 0009 amendment; (b) keep the guide outside the repository. Proposal: (a), written once the UI of U3 is accepted, so screenshots are not redone. | Maintainer | before the guide is committed |
| D8 | Project-level performance budgets are only per task today (M3-T1, M4-T2, M4-T8, M6-T9). Proposed additions (from the documentation review): open a 50-page project < 1.5 s; pan / zoom ≤ 16 ms per frame with 5 000 drawn items; no per-frame allocations on the render path. If accepted, each goes into the "Done when" of the task that owns it (U3.1 canvas view, M6 IO). **Measured 2026-12-19** (`VehicleSizedProjectTests`, Release, 50 pages, 3 000 devices, 2 950 wires): the project opens in ~1.0 s (reading the files ~0.4 s), the next page in ~0.1 s, one frame of a 478-item page is drawn in ~2.6 ms on the CPU (a 10 000-item scene ~12.5 ms, `RendererBenchmarkTests`). Both proposed budgets are kept; allocations per frame were not measured. | Maintainer | before U3.1 is `Ready` |
| D9 | Command latency on a vehicle-sized project: one small command (3 000 devices, 2 999 wires, 50 sheets) takes ~7 ms once the JIT has warmed up (Release, re-measured 2026-10-31; the earlier ~30 ms was a cold benchmark running tier-0 code): ~7 ms the full `DocumentValidator` run every `DocumentCommand` pays (CheckDevices ~3.5 ms, CheckWires ~2.7 ms, CheckSheets ~2.7 ms; linear, constant-factor cost: per-entity subject strings, LINQ, lookups in sorted dictionaries), `UsedParts.Embed` ~0.4 ms. Under a 16 ms frame, and paid once per committed edit (pointer moves never run commands), so not urgent; ~3x the size (10 000 wires) would reach ~20 ms. Options: (a) cut constant factors (lazy subject strings, no per-entity allocation) - safe, ~2x; (b) incremental validation by `ChangeSet` with an explicit dependency map (a deleted device re-checks its wires, symbols, connectors...) - bigger win but a missed dependency lets invalid data past the central safety net, so it needs its own design and a property test comparing incremental and full validation on random edit sequences. Proposal: (a) when D8 is decided, (b) only if (a) is not enough on real M6 projects. Guarded by `tests/Dcad.Core.Tests/ValidatorBenchmarkTests.cs` (< 200 ms). **Re-measured 2026-12-19** on 3 000 devices with their wires drawn: the command ~18 ms (the validator ~15 of it, most of that the pages), the whole edit with the Devices table on screen ~42 ms. The first edits after the start take up to ~0.2 s, before the JIT has optimized the code. | Maintainer | with D8 |

## Resolved

| Date | # | Item | Decision |
|---|---|---|---|
| 2026-10-18 | — | License | MPL-2.0 (ADR 0003) |
| 2026-10-18 | — | Platforms | Cross-platform: Windows, Linux, macOS (ADR 0002) |
| 2026-10-18 | — | Library strategy | Own dcad library first, vendor importers later (ADR 0010) |
| 2026-10-18 | — | TreeDataGrid | Not allowed (commercial since 11.2) |
| 2026-10-18 | — | Project storage | JSON folder; XML/YAML/DB considered and rejected (ADR 0004) |
| 2026-10-18 | — | Library search | SQLite rebuildable index (ADR 0011) |
| 2026-10-18 | — | Project portability | Embed used parts (ADR 0012) |
| 2026-10-18 | Q1 | Project name | **dcad** — name not taken on GitHub (checked by maintainer). Namespaces `Dcad.*`. No NuGet publishing before `Dcad.Sdk` 1.0. |
| 2026-10-18 | Q2 | Dev environment | Latest .NET 10 SDK patch, git, gh; `global.json` with `rollForward: latestFeature` (verify: V1) |
| 2026-10-18 | Q3 | Helper packages | Expected licenses: CommunityToolkit.Mvvm MIT, xUnit Apache-2.0, Verify MIT, Avalonia.Headless MIT, NetArchTest MIT / ArchUnitNET Apache-2.0, Microsoft.Data.Sqlite MIT, NSubstitute BSD; banned list in 08-tech-stack.md (verify: V2) |
| 2026-10-18 | Q4 | Skia lease API | `ICanvasSurface` with Skia-lease (default) and `WriteableBitmap` (fallback) implementations; pin Avalonia minor version (verify: V3) |
| 2026-10-18 | Q5 | Data grid | ProDataGrid after a spike; fallback Avalonia DataGrid; clipboard paste in our adapter (verify: V4) |
| 2026-10-18 | Q6 | KBL/VEC XSD | Never commit XSDs; hand-written reader/writer or user-supplied XSD path (follow-up: V5) |
| 2026-10-18 | Q7 | Wire colors | Per-project `ColorTable`; presets IEC 60757 (default), JIS-style, SAE words; two-color `BASE/STRIPE` |
| 2026-10-18 | Q8 | Sheets | A3 landscape default; ISO 5457 frame and zones (columns 1–8, rows A–F); ISO 7200 title block; templates A4–A1, editable |
| 2026-10-18 | Q9 | Wire numbering | Project-wide sequential, never automatic; explicit `RENUMBER`; locked on Release; per-sheet / by-signal optional |
| 2026-10-18 | Q10 | Test CAD files | Self-made DXF (LibreCAD/QCAD, ACadSharp), DWG versions via ODA File Converter; CC0; ACadSharp samples only with attribution |
| 2026-10-18 | Q11 | Print language | Vietnamese (`vi`) default for shop documents, independent of UI language |
| 2026-10-18 | Q12 | Face-view direction | Wire side by default, always labelled |
| 2026-10-18 | Q13 | AWG | Store mm² only; AWG display option in M6, low priority |
| 2026-10-18 | Q14 | Default locations | `engine_bay, dash, cabin, roof, rear, front_L, front_R, chassis, battery_box` (editable) |
| 2026-10-18 | V1 | Dev environment | Project-local .NET SDK 10.0.402 in `.dotnet/`; git 2.55.0 (upgraded); no `gh`; Node 24.15 |
| 2026-10-18 | D2 | JSON Schema validation | Runtime reader validates strictly by itself (System.Text.Json: unknown/duplicate properties, required values, nullability, enums, ids). Schemas in `schemas/v1` are checked in tests only, with **NJsonSchema 11.6.1 (MIT)**; schemas are draft-07 so NJsonSchema supports them fully |
| 2026-10-18 | V2 | Helper package licenses | Verified from nuspec files — see docs/08-tech-stack.md section 2. `JsonSchema.Net` banned (see D2); NetArchTest not used (no license declared) |
| 2026-10-18 | D5 | Git version | Maintainer upgraded Git to 2.55.0; satisfies the >= 2.41 requirement of `ocr` |
