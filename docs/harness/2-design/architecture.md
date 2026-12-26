# Harness - architecture

Layer 2 of the harness design ([README](../README.md)). Where the harness lives in dcad's code, how it meets the schematic,
how add-ons read it, and what it must cost. The project's architecture (`docs/03-architecture.md`, ADRs 0005, 0008, 0013,
0016) holds; what is new is decided in [HADR-0007](../adr/HADR-0007-harness-module-and-sdk-view.md). Status: **approved at G2, 2026-12-25** (D-H68).

## 1. The layers

The dependency direction stays: Core ← Engine ← Sdk / Canvas ← Canvas.Avalonia ← modules ← App. Modules never reference
each other (architecture test); they meet through Core data, Engine results, the Sdk and commands by name.

| Project | Harness content |
|---|---|
| `Dcad.Core` | The model ([domain-model.md](domain-model.md)); commands in `Commands/Harnesses`, `Commands/Wires`, `Commands/Cables`; invariants; `WireRuns`, a device's cabinet and location, the real end through slots (`HarnessEnds`), `ConnectionDevices.WireEnd` |
| `Dcad.Engine` | `Harness/`: `HarnessAssignment` (harness of every end, wire, cable, splice, with its reason), `HarnessRoutes` (nodes, paths, lengths, bundles, per harness), `HarnessNeeds` (what is missing, the next step), `Placing` (where splices go, the plan of a cut, the effect of a branch point), proposals (whole harnesses for Quick start, housing, terminal, seal, protection, gland); `Reports/`: the shop tables' rows |
| An add-on for design rules, after v1 (D-H66) | `IDrcRule`s over `DrcContext.Derived`; not part of v1 |
| `Dcad.Canvas` | `Rendering/Harness/`: stateless painters of a topology (nodes, segments, ends, bundle labels, protections, dimensions), of the connector tables, of the lines of marked wires with their router, of a housing's face, a terminal and a bundle's section from the part's data (LB-07), and of the harness drawing; one painter for the page and the print, so what prints carries nothing of the page (D-H60); hit testing through the existing spatial index |
| `Dcad.Sdk` | `Harness/`: a read-only view of a harness for add-ons (§5) and what an add-on adds to the Studio (HADR-0008); entity kinds for selection already exist (`node`, `segment`, `protection`, `harness-connector`, `cavity`) |
| `Dcad.Modules.Harness` (new) | The harness workspace: documents, navigator, ribbon, property sections, dialogs, topology tools |
| `Dcad.Modules.Schematic` | Its own harness-facing pieces only: *Colour by harness*, the inline mark symbol, the second-wire question (exists), a plugged device's texts |
| `Dcad.App` | `Plugins/BundledModules.cs` names the new module and plugin, nothing else |

## 2. The Harness module

Built like the Schematic and Library modules (ADR 0016, CR-11 D-67…D-71: plain C# below, one view model per region, one
action table).

| Piece | Content |
|---|---|
| Workspace | `harness`; one table of commands (D-H81, [features.md](../features.md)): each has one home in a ribbon tab - Home, Insert, Harness, Wiring, View, Output -, and the tools on the drawing (D-H58), the bar, the small bar and the right button are short cuts to the same commands. **Where a command stands is data, not code** (D-H84): one layout file of the module names, by command id, the content of the ribbon, the bar, the tray, the small bars, the context menus and the keys; the ribbon part is made by the generator the Schematic uses. No view holds a button of its own for a command (architecture test) |
| Left panel | three lists: Harnesses ▸ connectors / rings / splices / glands / cables, Parts, Wires of the open harness (AS-00, D-H56); cabinets ▸ devices |
| Document kinds | **`harness.studio`** (one for the project: the harness opened in it is chosen on the left, D-H48, D-H56), `harness.overview` (D-H54); as views to check and to edit in bulk: `harness.assignment`, `harness.charts` (per harness), `harness.wires` (per harness; the table of a harness with no topology), `harness.cables`, `harness.studs`, `harness.slots` (per holder) |
| Property sections | harness, node, segment, protection, harness end, ring, cavity (Sdk `IPropertySectionContribution`, CR-12 / CR-25); the right column and the Properties window of the Studio are both made of them (HADR-0008 §2) |
| Topology tools | State machines like the Library's draw tools (`IDrawTool` style), over the Canvas interaction state: select and drag, draw a bundle, cut, inline connector, bend, measure, protections, clip, grommet, label (HADR-0008 §1). A topology is a graph, not free drawing, so it does not use the `Dcad.Drawing` kit (ADR 0022), only its snap and typed points where they fit |
| Commands | Each ribbon item is a typed command with values (CR-30) and a help text (CR-29); hotkeys per scope (CR-05) |

**Meeting the schematic.** The schematic runs the harness's commands by name (*Assign to harness*, *Insert inline
connector*, *Plug into*), the Harness module selects through `IUiSelection` and reveals through `IUiHost.RevealSelection`,
so a wire picked on the topology shows on its page and back (HR-85); both can be open side by side (shell docking).

## 3. Derived data and caching

`DerivedModel.For(document, catalog)` (per snapshot, as today) gets `HarnessAssignment` (whole project, made on first use)
and `HarnessRoutes(harnessId)` (made on first use per harness). An edit makes a new snapshot; what is derived from it is
made again only when asked. Core's `WireRuns` is cached per snapshot like `DeviceFunctions.All`. Never cached on an object
that outlives its snapshot (the rule of S3 a for the catalog).

## 4. What is missing, and design rules (D-H66)

What a harness still needs and what does not fit is `HarnessNeeds` (derived-data §12a): the pages show it where the work is, with
the way out beside it; it is not a list of warnings and not DRC. **Design rules are an add-on after v1.** The core is ready for it: a rule
is an `IDrcRule`, its `DrcContext` already carries the document, the catalog and `DerivedModel`, where the assignment, routes and needs of
every harness are; its issues name entities by `EntityRef`, so a click shows them. The rules thought of are kept in
[checks.md](../3-areas/checks.md) as that add-on's first task.

## 5. Add-ons (D-H06, HR-124)

`Dcad.Sdk.Harness.HarnessView.Of(document, catalog, harnessId)` gives an immutable view: the harness; its nodes with their
drawn positions, segments with lengths and protections; its ends with housing, cavities, terminals, seals and node; its
wires and cables with path, cut length and ends; bundle diameters. A 1:1 formboard add-on needs nothing else; it adds its
own document kind and outputs through the existing contributions. A test add-on proves it (like `SamplePluginTests`).
Its extension data on harness objects is kept when it is not installed (ADR 0013, HR-126).

What an add-on may add to the Studio - a tool, a page of Properties, a picture, a table column, a check - is in
[HADR-0008](../adr/HADR-0008-harness-studio-and-what-add-ons-add.md).

## 6. Performance (HR-123, Q-H07)

| Measure (vehicle-sized: 3 000 wires, 10 harnesses, 400 ends) | Budget |
|---|---|
| `HarnessAssignment` for the project | ≤ 20 ms |
| `HarnessRoutes` for one harness (300 wires, 150 nodes) | ≤ 30 ms |
| An edit shown in an open topology or table | ≤ 100 ms |
| A harness drawing made and drawn | ≤ 1 s |
| `WireRuns` + the changed validator rule | ≤ 10 ms |
| Dragging a branch with 13 marked wires (the mockup needs about 70 ms a frame) | ≤ 16 ms a frame |

Measured by a test like `VehicleSizedProjectTests`, run alone (timing tests are never run in parallel).

## 7. Tests

| Where | How |
|---|---|
| Core, Engine | Test-first (project rule): every command, invariant and derived rule of layer 2 has its case from these documents |
| Module | View model tests; the owner's scenarios through `WholeAppRun` in en and vi (as S9) |
| Files | Golden files of `samples/machine-24v.dcad` with its harnesses |
| Architecture | Modules do not reference each other; the real end has one function; readers of `Wire.Number` listed (HADR-0002); no literal user strings (D-106) |
