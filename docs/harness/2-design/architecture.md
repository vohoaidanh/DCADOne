# Harness - architecture

Layer 2 of the harness design ([README](../README.md)). Where the harness lives in dcad's code, how it meets the schematic,
how add-ons read it, and what it must cost. The project's architecture (`docs/03-architecture.md`, ADRs 0005, 0008, 0013,
0016) holds; what is new is decided in [HADR-0007](../adr/HADR-0007-harness-module-and-sdk-view.md). Status: **draft
2026-12-23; waits for G2.**

## 1. The layers

The dependency direction stays: Core ← Engine ← Sdk / Canvas ← Canvas.Avalonia ← modules ← App. Modules never reference
each other (architecture test); they meet through Core data, Engine results, the Sdk and commands by name.

| Project | Harness content |
|---|---|
| `Dcad.Core` | The model ([domain-model.md](domain-model.md)); commands in `Commands/Harnesses`, `Commands/Wires`, `Commands/Cables`; invariants; `WireRuns`, a device's cabinet and location, the real end through slots (`HarnessEnds`), `ConnectionDevices.WireEnd` |
| `Dcad.Engine` | `Harness/`: `HarnessAssignment` (harness of every end, wire, cable, splice, with its reason), `HarnessRoutes` (nodes, paths, lengths, bundles, per harness), proposals (housing, terminal, seal, protection, gland); `Reports/`: the shop tables' rows |
| `Dcad.Plugins.DrcHarness` (new, built-in) | The harness checks `HARN*` / `PHYS*` as `IDrcRule`s, texts in its own `DrcStrings` resx |
| `Dcad.Canvas` | `Rendering/Harness/`: stateless painters of a topology (nodes, segments, ends, bundle labels, protections, dimensions) and of the harness drawing; hit testing through the existing spatial index |
| `Dcad.Sdk` | `Harness/`: a read-only view of a harness for add-ons (§5); entity kinds for selection already exist (`node`, `segment`, `protection`, `harness-connector`, `cavity`) |
| `Dcad.Modules.Harness` (new) | The harness workspace: documents, navigator, ribbon, property sections, dialogs, topology tools |
| `Dcad.Modules.Schematic` | Its own harness-facing pieces only: *Colour by harness*, the inline mark symbol, the second-wire question (exists), a plugged device's texts |
| `Dcad.App` | `Plugins/BundledModules.cs` names the new module and plugin, nothing else |

## 2. The Harness module

Built like the Schematic and Library modules (ADR 0016, CR-11 D-67…D-71: plain C# below, one view model per region, one
action table).

| Piece | Content |
|---|---|
| Workspace | `harness`, its ribbon tabs (from `docs/ui/harness/harness.md`, re-decided in layer 3) |
| Left panel | three lists: Harnesses ▸ connectors / rings / splices / glands / cables, Parts, Wires of the open harness (AS-00, D-H56); cabinets ▸ devices |
| Document kinds | `harness.topology` (one per harness, a canvas), `harness.assignment`, `harness.charts` (per harness), `harness.wires` (per harness; the table of a harness with no topology), `harness.cables`, `harness.studs`, `harness.overview`, `harness.slots` (per holder) |
| Property sections | harness, node, segment, protection, harness end, ring, cavity (Sdk `IPropertySectionContribution`, CR-12 / CR-25) |
| Topology tools | State machines like the Library's draw tools (`IDrawTool` style), over the Canvas interaction state: segment, split, place end, move node, route via, add protection. A topology is a graph, not free drawing, so it does not use the `Dcad.Drawing` kit (ADR 0022), only its snap and typed points where they fit |
| Commands | Each ribbon item is a typed command with values (CR-30) and a help text (CR-29); hotkeys per scope (CR-05) |

**Meeting the schematic.** The schematic runs the harness's commands by name (*Assign to harness*, *Insert inline
connector*, *Plug into*), the Harness module selects through `IUiSelection` and reveals through `IUiHost.RevealSelection`,
so a wire picked on the topology shows on its page and back (HR-85); both can be open side by side (shell docking).

## 3. Derived data and caching

`DerivedModel.For(document, catalog)` (per snapshot, as today) gets `HarnessAssignment` (whole project, made on first use)
and `HarnessRoutes(harnessId)` (made on first use per harness). An edit makes a new snapshot; what is derived from it is
made again only when asked. Core's `WireRuns` is cached per snapshot like `DeviceFunctions.All`. Never cached on an object
that outlives its snapshot (the rule of S3 a for the catalog).

## 4. Checks

`Dcad.Plugins.DrcHarness` holds HR-91 / HR-92 as rules, each with a fix where one exists (insert inline connector, auto-fill
terminals, add a ring). Its issues name entities by `EntityRef`, so a click shows them on the schematic or the topology
(HR-90). Rules read only Engine results, never compute assignment or paths themselves.

## 5. Add-ons (D-H06, HR-124)

`Dcad.Sdk.Harness.HarnessView.Of(document, catalog, harnessId)` gives an immutable view: the harness; its nodes with their
drawn positions, segments with lengths and protections; its ends with housing, cavities, terminals, seals and node; its
wires and cables with path, cut length and ends; bundle diameters. A 1:1 formboard add-on needs nothing else; it adds its
own document kind and outputs through the existing contributions. A test add-on proves it (like `SamplePluginTests`).
Its extension data on harness objects is kept when it is not installed (ADR 0013, HR-126).

## 6. Performance (HR-123, numbers to be agreed at G1)

| Measure (vehicle-sized: 3 000 wires, 10 harnesses, 400 ends) | Budget |
|---|---|
| `HarnessAssignment` for the project | ≤ 20 ms |
| `HarnessRoutes` for one harness (300 wires, 150 nodes) | ≤ 30 ms |
| An edit shown in an open topology or table | ≤ 100 ms |
| A harness drawing made and drawn | ≤ 1 s |
| `WireRuns` + the changed validator rule | ≤ 10 ms |

Measured by a test like `VehicleSizedProjectTests`, run alone (timing tests are never run in parallel).

## 7. Tests

| Where | How |
|---|---|
| Core, Engine | Test-first (project rule): every command, invariant and derived rule of layer 2 has its case from these documents |
| DrcHarness | One test class per rule |
| Module | View model tests; the owner's scenarios through `WholeAppRun` in en and vi (as S9) |
| Files | Golden files of `samples/machine-24v.dcad` with its harnesses |
| Architecture | Modules do not reference each other; the real end has one function; readers of `Wire.Number` listed (HADR-0002); no literal user strings (D-106) |
