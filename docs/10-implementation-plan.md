# 10 — Implementation Plan (for the coding agent)

Read [11-agent-guide.md](11-agent-guide.md) first. Work **milestone by milestone, task by task**.
Each task ends with green CI and a PR-sized commit. Do not start a milestone before the previous
one's exit criteria are met. If a task reveals a design flaw, stop and propose an ADR change.

Legend: **Deliverables** = what must exist. **Done when** = acceptance criteria (all must pass).

---

## M0 — Repository bootstrap  ✅ done 2026-10-18

**Goal:** an empty but correctly structured, buildable, tested, licensed solution on 3 OS.

| Task | Deliverables | Done when |
|---|---|---|
| M0-T1 Local dev environment | Project-local .NET 10 SDK in `.dotnet/` (git-ignored) installed by `scripts/install-sdk.ps1` / `.sh` (official `dotnet-install` script, version from `global.json`); `scripts/env.ps1` / `env.sh` set `DOTNET_ROOT`, `PATH`, `DOTNET_CLI_TELEMETRY_OPTOUT=1` for the current shell only; local tool manifest `.config/dotnet-tools.json`; NuGet uses the default user cache. README "Getting started" documents it. Record git/gh versions in open-questions (V1); git ≥ 2.41 recommended. | Fresh clone: install script + env script → `dotnet --version` matches `global.json` without any machine-wide .NET install |
| M0-T2 Verify pending packages | Update `08-tech-stack.md` §2 with versions + licenses of CommunityToolkit.Mvvm, xUnit, Verify, Avalonia.Headless, architecture-test lib, JsonSchema.Net | Every package license is on the allowlist; otherwise propose an alternative |
| M0-T3 Solution skeleton (test projects other than architecture/UI-smoke are created together with the first code they test, from M1 on) | `dcad.slnx`, all projects from [09-open-source.md](09-open-source.md) §2 (empty), `global.json`, `Directory.Build.props` (net10.0, `Nullable=enable`, `TreatWarningsAsErrors=true`, `LangVersion=latest`, analyzers), `Directory.Packages.props`, `.editorconfig` with MPL header template, `.gitattributes` (LF for json/md/cs), `.gitignore` | `dotnet build` and `dotnet test` succeed |
| M0-T4 Architecture tests | `tests/Dcad.Architecture.Tests` enforcing the table in [03-architecture.md](03-architecture.md) §2 by reading `.csproj` files (no library; also enforces approved/banned packages) | A deliberately wrong reference makes the test fail (verify once, then revert) — verified |
| M0-T5 Repo docs | `LICENSE` (MPL-2.0 full text), `README.md` (vision, status, build steps), `CONTRIBUTING.md` (short, DCO, Conventional Commits), `CODE_OF_CONDUCT.md` (Contributor Covenant), `SECURITY.md` | Files present; README builds instructions work on a clean clone |
| M0-T6 CI | `.github/workflows/ci.yml`: matrix windows/ubuntu/macos; restore, build, test, `dotnet format --verify-no-changes` | Workflow file valid; passes locally via `dotnet` commands |
| M0-T7 App hello window | `Dcad.App` opens an Avalonia 12 window with menu bar and empty dock layout (Dock.Avalonia) | App starts on the dev machine; headless smoke test opens/closes main window |

**Exit:** clean build + tests on all CI OS; app launches.

---

## M1 — Core domain model & commands  ✅ done 2026-10-18 (289 tests, Dcad.Core line coverage 98 %, branch 97 %)

**Goal:** the complete immutable model from [04-domain-model.md](04-domain-model.md) with
command/undo infrastructure. No UI, no IO.

| Task | Deliverables | Done when |
|---|---|---|
| M1-T1 Ids & primitives | Typed ids (record structs over Guid v7), `PartId`, `Point2`, `Rect2`, `PinRef`, `LocalPinRef`, enums | Equality/ordering/parse/format unit tests |
| M1-T2 Library model | `Part`, `PortDef`, `PinDef`, `InternalLink`, `CavityDef`, `SymbolDef`, `Primitive` types, housing/terminal/seal/wire-type data | Construction + validation tests (`PartValidator` computes `Completeness`) |
| M1-T3 Project model | `ProjectDocument`, `ProjectSettings`, `Device`, `HarnessConnector`, `Wire`, `Sheet`, `SymbolInstance`, `WireGraphic`, `SignalLabel`, `Harness`, `Topology`, `Node`, `Segment`, `Option`, `Configuration` — all immutable records with immutable collections | Tests for `with`-style updates and structural equality |
| M1-T4 Part resolution | `IPartCatalog` (lookup by `PartId`) + in-memory implementation; built-in parts (`dcad/splice`, `dcad/ground-point`, `dcad/inline-connector`, `dcad/generic-*`) with dynamic pins | Dynamic pin enumeration tests |
| M1-T5 Command infrastructure | `IDocumentCommand`, `CommandResult`, `Transaction`, `DocumentStore` (current snapshot, undo/redo stacks, `DocumentChanged` with `ChangeSet`) | Undo/redo tests incl. transactions; ChangeSet contents asserted |
| M1-T6 Device commands | `AddDevice`, `UpdateDevice`, `RenameDeviceTag`, `DeleteDevice` (cascades symbols, wires, graphics), auto-create `HarnessConnector`s from `MatingPartIds` | Invariants 1, 3, 6 tested (success + failure cases) |
| M1-T7 Wire commands | `AddWire`, `UpdateWire`, `DeleteWire`, `ReconnectWireEnd` | Invariants 2, 4 tested; A≠B; pins must exist |
| M1-T8 Sheet commands | `AddSheet`, `RenameSheet`, `ReorderSheets`, `DeleteSheet`, `PlaceSymbol`, `MoveSymbols`, `RotateSymbols`, `RemoveSymbol`, `AddWireGraphic`, `UpdateWireGraphic`, `AddLabel`, `AddText` | Invariant 5 tested |
| M1-T9 Harness/topology commands | `AddHarness`, `AssignConnectorToHarness`, `AddNode`, `MoveNode`, `AddSegment`, `SetSegmentLength`, `PlaceConnectorOnNode`, delete counterparts | Invariant 7 tested |
| M1-T10 Variant expressions | Parser + evaluator per grammar; `SetVariantExpr` commands | Parser tests (precedence, errors with position), invariant 8 |
| M1-T11 Project collections | `Locations`, `ColorTable` (presets `iec60757`, `jis`, `sae-words`), `SheetTemplates` (ISO 5457/7200 defaults, A4–A1), `Revisions`; CRUD commands | Preset content tests; renaming a location code updates devices in one transaction |
| M1-T12 ECU I/O, cables, networks, mechanics, ext data | `IoChannel`, `IoAssignment`, `Cable` (+ `Cable` part category), `BusNetwork`, `MechanicalData`, `Ext` maps on all entities per [04-domain-model.md](04-domain-model.md) §9; commands (assign I/O, create cable from part, add network member/termination) | Invariants: cable cores are wires of that cable; I/O assignment pin exists and kind ∈ Kind/AltKinds |

**Exit:** ≥ 90 % line coverage on Dcad.Core; all invariants have failing-case tests.

---

## M2 — Project file IO  ✅ done 2026-10-18 (IO line coverage 98.7 %, branch 94.2 %)

Notes: built-in parts stay in code (`BuiltInParts`, Core needs them); `library/` holds 23 generic sample
parts (`dcad.base`, CC-BY-SA 4.0). Parts are embedded by every command (`UsedParts.Embed`), not only by
`AddDevice`. `Ext` was added to HarnessConnector, SymbolInstance, TopologyNode and Segment, and
`ProjectDocument.ExtFiles` holds `ext/` collections (ADR 0013). Golden files (sample, library) are
rewritten only with `DCAD_UPDATE_GOLDEN=1`.

| Task | Deliverables | Done when |
|---|---|---|
| M2-T1 DTOs + mapping | `Dcad.IO.Project` DTOs mirroring [05-file-format.md](05-file-format.md); mapping to/from Core | Round-trip property tests (random documents → save → load → equal) |
| M2-T2 Deterministic writer | `System.Text.Json` with custom ordering, LF, 2-space indent, rounding, null omission; atomic folder write | Saving twice yields byte-identical files; interrupted write leaves previous version intact (simulated) |
| M2-T3 Reader + validation | Reader with clear error messages (file, JSON path); JSON Schemas in `schemas/v1`; schema tests | Invalid samples produce specific errors; valid samples pass |
| M2-T4 Migrations framework | `IMigration`, runner, refusal of newer versions | Test with a fake v0→v1 migration |
| M2-T5 Library store | Load parts from library roots in priority order (project > user > bundled); bundled `library/` with built-ins + ~10 sample automotive parts (relay 5-pin, ATO fuse, lamp, switch, 2/4/12-way housings, terminals, seals, FLRY-B wire types, a generic 48-pin body controller with typed I/O channels incl. CAN, a 2-core twisted CAN cable, a 120 Ω terminator) — data from public datasheets or generic/fictional, CC-BY-SA | Priority override test; sample parts validate `Complete` |
| M2-T6 Sample project | `samples/headlamp.dcad` (battery, fuse box, fuse, relay, switch, 2 lamps, ground, ~12 wires, 2 sheets, 2 harnesses with topology) built via commands in a test, then saved | Sample loads in tests; used as golden input later |
| M2-T7 Embedded parts | Using a library part copies it into project `parts/` with `SourceLibrary` + `Revision` (ADR 0012); resolution order project-first | Project opens with library roots removed |
| M2-T8 Save safety | Per-file atomic replace; copy previous version to `.backup/` (keep K); generated project `.gitignore`; load-time reference check offering restore from backup | Simulated crash mid-save → project loads or restores cleanly |
| M2-T9 Extension data round-trip | `ext` maps and `ext/<plugin-id>/` folders preserved when no plugin claims them; warning list of missing plugins | Project with unknown ext data loads, saves, diff shows no loss |

---

## M3 — Engine: connectivity, numbering, cross-refs, DRC framework  done 2026-10-18 (Dcad.Engine coverage 92.4% line / 81.8% branch; Dcad.Sdk 85% / 75%; Dcad.Plugins.DrcBasic 86.7% / 69%)

| Task | Deliverables | Done when |
|---|---|---|
| M3-T1 Net builder | Union-find per [06-harness-engine.md](06-harness-engine.md) §1, configuration filter, stable net ids, signal naming | Tests: splice merges, inline connector merges, fuse does not merge, conflicts detected; 50k-pin benchmark < 20 ms (BenchmarkDotNet or simple stopwatch test marked `[Trait("Category","Perf")]`) |
| M3-T2 Derived model cache | `DerivedModel` computed lazily per snapshot | Same snapshot → same instance; new snapshot → recompute |
| M3-T3 Wire numbering | Schemes + `RenumberWires` command respecting locks | Ordering tests incl. wires without graphics |
| M3-T4 Cross-references | Zone computation, device symbol cross-refs, off-sheet targets | Tests on sample project |
| M3-T5 DRC framework | `IDrcRule`, `DrcRunner`, `DrcIssue` with message keys; in `Dcad.Sdk` | Runner aggregates and sorts issues deterministically |
| M3-T6 Basic rules | `Dcad.Plugins.DrcBasic`: `CONN001-003`, `DATA001-005`, `ELEC001-005`, `BUS001-003` (network membership inference from nets connected to `Can`/`Lin` channels is part of this task) | One positive + one negative test per rule |

Notes: nets (Dcad.Engine.Connectivity.NetBuilder), the derived-model cache (Dcad.Engine.DerivedModel), wire numbering (Dcad.Engine.Numbering.WireNumberer + Dcad.Core.Commands.Wires.RenumberWires) and cross-references (Dcad.Engine.CrossReferences.CrossReferenceBuilder) are implemented. The DRC framework (IDrcRule/DrcRunner/DrcIssue) lives in Dcad.Sdk.Drc; the 16 basic rules are in Dcad.Plugins.DrcBasic. The 50k-pin/20 ms net-builder budget holds for the union-find step itself; the full Build call (signal-name resolution + hashing per net) was measured and relaxed - see open-questions.md (D6).


---

## M4 — Canvas core (Skia, no Avalonia)

Follow ADR 0006 strictly: **Renderer is stateless; InteractionState holds no drawing code.**

| Task | Deliverables | Done when |
|---|---|---|
| M4-T1 Viewport | World↔screen transforms, zoom at cursor, pan, fit-to-rect | Math tests incl. round-trip precision |
| M4-T2 Spatial index | R-tree (insert, remove, query rect, nearest) | Tests vs brute force on random data; 100k items query < 1 ms |
| M4-T3 Render items & scene builder | `RenderItem` kinds (line, polyline, arc, circle, rect, text, symbol ref, pin marker, wire, label, off-sheet marker); `SceneBuilder` full + incremental (from `ChangeSet`) | Incremental result equals full rebuild (property test) |
| M4-T4 Symbol generation | `ISymbolGenerator` default implementation (auto rectangle symbols, pin subsets) | Snapshot tests of generated geometry |
| M4-T5 Renderer | Draw scene to `SKCanvas` with layers (base, overlay), LOD rules, sheet frame + zone grid + title block | PNG snapshot tests (Verify) of sample sheets; PDF via `SKDocument` produces a valid file |
| M4-T6 Interaction state & snapping | `InteractionState`, `SnapEngine` (grid, pin, endpoint, midpoint) | Unit tests for snap priority and tolerance in screen pixels |
| M4-T7 Tools | `ITool` + `SelectTool` (click, window, crossing), `PlaceSymbolTool`, `WireTool` (pin→vertices→pin / off-sheet), `MoveTool` (rubber-band wires) producing commands | Tool tests driven by synthetic input events asserting resulting commands |
| M4-T8 Benchmark | Scene with 10k primitives: full render time, overlay-only render time | Report numbers in PR; overlay redraw < 4 ms on dev machine |
| M4-T9 Canvas contribution interfaces | `IToolContribution`, `IRenderItemProvider` in Sdk; built-in tools/render items registered through them | Architecture test: built-in tools have no private hooks |

---

## M5 — App shell and schematic editing (first usable app)  ✅ done 2026-10-22

| Task | Deliverables | Done when |
|---|---|---|
| M5-T1 Canvas host | `Dcad.Canvas.Avalonia.CadCanvasControl` (custom draw op + Skia lease isolated in one class), input forwarding, cursor, DPI | Pan/zoom smooth on sample; headless test renders non-empty frame |
| M5-T2 Shell | Dock layout: project tree, document tabs, properties, command line, messages; status bar toggles; light/dark; `en`/`vi` resources; layout persistence | All panels open/close; language switch at runtime or restart |
| M5-T3 Project lifecycle | New/Open/Save/Save As/recent files; dirty tracking; unsaved-changes prompt | Manual test checklist + view-model tests |
| M5-T4 Command system | Command registry, aliases, command line parsing & prompts, toolbar/menu binding to same commands | View-model tests for alias resolution and prompt flow |
| M5-T5 Device manager grid | Grid adapter over ProDataGrid (ADR 0008); edit tag/description/part/location/parent; paste rows from clipboard (TSV) | Edits go through commands (undo works) |
| M5-T6 New device dialog & part picker | Choose part from library (search by MPN/description/category) or create temporary part | Creates device with harness connectors |
| M5-T7 Schematic editing | Place device symbols (drag from tree or `PD`), wire tool, move/rotate/mirror/delete, labels, text, multi-sheet, off-sheet wires, splice insertion (`SP`), second-wire prompt; wire tool orthogonal auto-route between clicks (07-ui-ux §5); status-bar GRID/SNAP/ORTHO + F3/F7/F8 wired to the canvas (`SnapEngine.SnapToGrid`/`SnapToObjects`, `WireTool.Ortho`/`MoveTool.Ortho`) — done 2026-10-22 (`HeadlampScenarioTests`; locations, wire properties and harnesses are not built by the scenario: M5-T8/M7) | Scenario test: build the headlamp sample from scratch via UI view-models |
| M5-T8 Properties panel | Shows/edits selected device/wire/symbol/sheet; multi-select common fields — done 2026-10-22 (`PropertiesViewModel`) | Edits are undoable |
| M5-T9 Selection sync | Selection by entity id across tree, grids, all sheet canvases — done 2026-10-22 (`Selection.SelectionModel`) | Selecting in one view highlights in others |
| M5-T10 DRC panel | Run DRC, list issues, click to zoom to entity — done 2026-10-22 (`DrcPanelViewModel`, `DrcPanelTests`) | Works on sample with injected errors |
| M5-T11 Cross-sheet wiring | Pending off-sheet wire flow and pin picker per [07-ui-ux.md](07-ui-ux.md) §6; multi-instance ground symbols — done 2026-10-22 (`CrossSheetWiringTests`) | Scenario test: wire between two sheets, cross-refs shown on both |
| M5-T12 Autosave & recovery | Autosave timer to `.autosave/`, crash-recovery prompt, undo limit setting — done 2026-10-22 (`AutosaveRecoveryTests`) | Kill-process test restores autosaved state |
| M5-T13 UI contribution interfaces | `IViewContribution`, `IPropertyEditorContribution`, `IPanelContribution`, `ISettingsPage`, `ICommandContribution`; Sheet, Devices, Wires views registered through them — done 2026-10-22 (`SamplePluginTests`; Wires view read-only until M6-T1) | A sample test plugin adds a view + panel + command without App changes |

**Exit (alpha 0.1):** a user can draw the headlamp sample, save, reopen, run DRC.

---

## M5b — Workbench shell and Schematic UI (UI plan U0–U3)

The user interface is specified in [ui/](ui/README.md) (HTML mockups = layout, MD = behaviour) and built
in the order of [ui/PLAN.md](ui/PLAN.md): U0 decisions and ADRs → U1 core model, format v2 and commands →
U2 module contracts and the Capital-style shell (ribbon, left column, Output) → U3 Schematic workspace in
vertical slices U3.1…U3.11. Each step has a gate; accepted steps are frozen (changes only through a change
request in [ui/decisions.md](ui/decisions.md)). The user interface of M7 / M7b is step U4 of the same plan;
the Layout (panel) workspace of M13 is U5.

Per [CR-07](ui/decisions.md#4-change-requests), the **Schematic Solidification phase (Steps S1–S4)** pulls
Phase M6 (Tables, Outputs, Reports: Excel/CSV BOM, Wire List, Multi-page PDF print/export) and Phase M9
(Schematic scope: Part Creator / Connector Wizard GUI, Symbols Palette, on-demand Generic Parts) to run
**immediately BEFORE M7 (Harness)**. The owner's gate rule: Schematic must be completely solid and production-ready
end-to-end before Harness engineering begins.

---

## Schematic Solidification (Steps S1–S4, CR-07)

| Step | Deliverables | Done when |
|---|---|---|
| **S1 IEC Symbols** | Expand `library/symbols/dcad.iec/` from 33 to 45 items (+12: alternator, starter-motor, mosfet-n, mosfet-p, transistor-npn, transistor-pnp, diode-zener, sensor-temperature, sensor-pressure, hall-sensor, potentiometer, emergency-stop) | `LibrarySymbolsTests` green for all 45 symbols; geometry on 2.5 mm grid, 5 mm pin pitch |
| **S2 Symbol-First Flow** | Dedicated `Symbols` tab in left column; click symbol to place immediately with auto tag and default generic template; on-demand parameterized local generic parts (e.g. 20A fuse, 4.7k resistor); `Assign Commercial Part` workflow via Properties and context menu | User can sketch circuit from pure symbols without selecting catalog part upfront; Change Part maps commercial part later |
| **S3 Part Creator GUI** | In-app Part Creator and Connector Wizard dialog (`NEWPART`); define part MPN, manufacturer, pin count/matrix, category and symbol mapping without editing raw JSON files | Creating a 12-pin connector or generic part saves valid part into project / library and arms it for placement |
| **S4 Outputs & Reports (M6)** | (1) Wire-up `File ▸ Print` (`Ctrl+P`) and `Export PDF` dialog for multi-page vector drawings with IEC frame and ISO 7200 title block; (2) `Dcad.Plugins.Excel` export of BOM (Bill of Materials) and Wire List (From-To) to `.xlsx` and `.csv`; (3) Wire list grid bulk editing | Multi-page PDF generated with zero raster degradation; BOM and Wire List exported to Excel and validated against golden samples |

---

## M6 — Tables and outputs

| Task | Deliverables | Done when |
|---|---|---|
| M6-T1 Wire list grid | Bulk edit CSA/color/harness/number lock | Undoable bulk edits |
| M6-T2 Report rows | Engine report builders (wire list, device list, BOM-lite) | Golden tests on sample project |
| M6-T3 Excel plugin | `Dcad.Plugins.Excel`: export reports; import devices/wires with column-mapping dialog (saved mappings) | Round-trip export→import of devices on sample |
| M6-T4 PDF plugin | Multi-page PDF of all sheets with title blocks; clickable cross-refs if feasible | PDF opens in standard viewers; page count/size asserted |
| M6-T5 CLI | `dcad-cli drc <project>`, `dcad-cli export pdf|xlsx <project> -o <path>` (executable is `dcad-cli`: `dcad`/`Dcad` would collide with the GUI on case-insensitive file systems), exit codes | CLI tests on sample |
| M6-T6 Release & revisions | **Release** command: append revision, lock wire numbers, stamp title blocks; warning banner when editing released items | Released numbers never change on RENUMBER |
| M6-T7 Print settings | Print language independent of UI language, paper/template selection | PDF in `vi` while UI is `en` |
| M6-T8 ECU pinout & I/O list | ECU pinout grid, I/O list grid (live rating check), Networks grid; Excel import/export of pinouts and I/O lists (column mapping); reports from [06-harness-engine.md](06-harness-engine.md) §7 | Round-trip Excel → project → Excel on a 120-pin sample ECU |
| M6-T9 Engine optimization & flow analysis | (1) `WireNumberer`: pre-index graphic anchors ($O(G + W)$) — complexity done early (M3 review, 2026-10-21: 5k wires 571 → 32 ms); the absolute 3k-wire budget below is still open; (2) `NetBuilder`: zero-allocation hashing & flat CSR grouping per [net-builder-optimization.md](net-builder-optimization.md) (tighten to < 20 ms); (3) Power flow direction analysis for advanced fuse protection and load sizing. | 50k-pin NetBuilder < 20 ms; wire numbering on 3k wires < 5 ms |

**Exit (alpha 0.2).**

---

## M7 — Harness

| Task | Deliverables | Done when |
|---|---|---|
| M7-T1 Harness assignment | Resolver per [06-harness-engine.md](06-harness-engine.md) §4; location rules UI in project settings | Unit tests for all 5 cases |
| M7-T2 Inline connector commands | Insert inline connector / merge harnesses | Undo restores exact original document |
| M7-T3 Topology editor | Harness document: canvas for nodes/segments (add, move, connect, set length), place connectors on nodes | Commands + tool tests |
| M7-T4 Routing & lengths | Dijkstra, forced routes, allowances, rounding | Tests incl. disconnected graph → `Unrouted` |
| M7-T5 Bundle diameter | Per segment calculation; default OD table by CSA | Tests with known values |
| M7-T6 Harness DRC | `HARN001-004`, `PHYS001-002` | Positive/negative tests |
| M7-T7 Harness reports | Connector tables, harness BOM, cut list CSV | Golden tests |
| M7-T8 Formboard drawing | Auto layout from topology positions, segment length dimensions, connector tables placed on sheet, PDF export | Snapshot test of sample harness |
| M7-T9 Harness Wizard & assignment grid | Wizard proposing harnesses from locations; assignment grid; context-menu assign on schematic | Wizard on sample yields W1/W2 + rules in one undo step |
| M7-T10 Color by harness | Schematic view mode coloring wires by harness; unassigned red; cross-harness dashed | Snapshot test |
| M7-T11 Topology helpers | Unplaced connectors panel, `Generate draft topology`, `Scale to length`, split segment to branch, fixing nodes with parts | Command/tool tests |
| M7-T12 Cross-probing | Selection sync between schematic, harness canvas and tables | View-model tests |
| M7-T13 Split / merge harness | Commands per [12-harness-workflow.md](12-harness-workflow.md) | Undo restores original exactly |
| M7-T14 Terminal auto-fill | Suggest/auto-fill terminals and seals from CSA + compatibility | Only unique valid options are auto-filled |

**Exit:** after M7b (below).

---

## M7b — Shop floor documents ([13-shop-documents.md](13-shop-documents.md))

| Task | Deliverables | Done when |
|---|---|---|
| M7b-T1 Face views | Housing face rendering from cavity positions; fallback grid; view-direction label | Snapshot tests (with and without geometry) |
| M7b-T2 Connector charts | Per-connector chart pages (face + cavity table + plugs for empty cavities) | Golden PDF/PNG tests |
| M7b-T3 Formboard details | Bundle width ∝ diameter, tolerances, protections with offsets, fixings, labels, BOM/notes/revision tables | Snapshot test |
| M7b-T4 Tiled 1:1 printing | Split a 1:1 formboard over A3/A4 pages with overlap + registration marks | Page count/geometry tests |
| M7b-T5 Station documents | Cut list (with strip lengths), splice sheet, test table (from-to per net), wire marker/label CSV | Golden tests on sample |

**Exit M7 + M7b (beta 0.5):** sample bus harness produces correct wire list, connector charts, BOM,
cut list, splice sheet, test table and formboard PDF (1:1 tiled and dimensioned).

---

## M8 — DXF/DWG

| Task | Deliverables | Done when |
|---|---|---|
| M8-T1 DXF/DWG underlay | `Dcad.Plugins.Dxf` reads via ACadSharp → read-only underlay render items on a sheet (layers toggle) | Golden tests with sample DXF/DWG files (self-made, license-clean) |
| M8-T2 DXF export | Sheets/formboards to DXF (lines, arcs, text, blocks for symbols) | Re-import via ACadSharp equals source geometry within tolerance |
| M8-T3 Symbol import from DXF | Convert DXF block → `SymbolDef` (user maps pin points) | Imported symbol usable in a part |

---

## M9 — Library editor

| Task | Deliverables | Done when |
|---|---|---|
| M9-T1 Part editor | Form for part fields, port/pin grid, internal links, mating parts | Saves valid part JSON |
| M9-T2 Connector wizard | Generate N-pin port and housing cavities from a grid (rows × cols, naming pattern) | Tests for naming patterns |
| M9-T3 Symbol editor (basic) | Draw primitives, place pin anchors, preview | Symbol round-trips through JSON |
| M9-T4 Housing face editor | Place cavities on a face outline (grid helper), set view direction, cavity plug | Face geometry round-trips; used by M7b-T1 |
| M9-T5 Library sources & index | Library Manager panel, sources (folder/network/git working copy), SQLite search index (ADR 0011) | Index rebuild tests (add/change/remove/source removed) |
| M9-T6 Packages | `.dcadlib` export/import with zip-slip protection, size limits, schema validation; license check blocks restricted parts | Malicious zip test rejected |
| M9-T7 Update & promote | **Update from library** diff dialog (pins added/removed/renamed; affected wires listed), **Promote to library** | Wires on removed pins reported, never silently deleted |
| M9-T8 Community index (later) | Download packages from `index.json` with SHA-256 verification | Tampered package rejected |

---

## Later milestones (not planned in detail yet)

- **M10 Variants UI** — option/config manager, configuration filter in views and reports.
- **M11 KBL/VEC** — export first (harness → KBL 2.4), then import.
- **M12 Plugins stage 2** — load plugins from folder at startup (ADR 0007), plugin manager UI,
  `plugin.json` validation, SDK 1.0 stability promise ([15-extensibility.md](15-extensibility.md)).
- **M13 Panel layout pack** (`Dcad.Plugins.Panel`, built only on the public SDK) — enclosures, DIN rails,
  ducts, device placement from `Part.Mechanical`, door cut-outs/drilling DXF, duct routing via topology
  engine; first target: automotive fuse/relay boxes and vehicle electrical cabinets.

**v2 (after 1.0, not automotive-only):**
- **M16 Logical connections in core** — second wiring mode: connections + potential rails, physical wire
  generation by connection sequence (ADR 0014). Must not change v1 projects.
- **M17 Industrial automation pack** (`Dcad.Plugins.Automation`) — IEC 81346 multi-level tags, industrial
  PLC racks/cards, I/O overview pages, terminal strips and diagrams, cable plans, AutomationML/CSV I/O exchange.
- **M14 Vendor library importers** (ADR 0010).
- **M15 Release pipeline** — Velopack packages for 3 OS, auto-update.

## Release map

| Version | After | Audience |
|---|---|---|
| 0.1 alpha | M5 | Maintainer, early testers |
| 0.2 alpha | M6 | Testers (schematic + reports) |
| 0.5 beta | M7 + M7b | Harness shops trying it on real jobs |
| 0.8 beta | M8–M9 | Wider audience |
| 1.0 | Stabilization, docs, format freeze | Public |
