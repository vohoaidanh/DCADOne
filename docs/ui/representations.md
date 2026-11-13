# Representations, symbol library and module contracts

One device, many drawings. Device K1 exists once in the `ProjectDocument`; every kind of drawing places its
own *placement object* that points to K1 and draws it with a *representation* of K1's part for that kind of
drawing. Renaming K1 anywhere updates every drawing; deleting a symbol never deletes the device.

Model changes referenced here are specified in [core-changes.md](core-changes.md) (CORE-B*, CORE-D1,
CORE-E*). Plan steps: REP-01…REP-07 in **U3.2** (schematic) and **U4.1 / U4.8** (harness kinds),
REP-10…REP-15 in **U2.1**, REP-16 in **U2.5**.

## 1. View kinds

### REP-01 View kinds
Every kind of drawing has a namespaced id (`viewKind`); plugins add their own.

| viewKind | Used for | Scale | Graphics come from | Placement object | Module |
|---|---|---|---|---|---|
| `schematic` | schematic pages | symbolic | `Part.Symbols` › symbol library via `Part.SymbolMaps` › category default › generator | `SymbolInstance` on a `Sheet` | Schematic |
| `overview` | overview / block pages (Deferred generator, D-37) | symbolic | generated block: tag, description, ports (no pins) | `SymbolInstance` on a sheet of kind Overview | Schematic |
| `harness.topology` | topology document | approximate | `Part.Artwork["harness.pictorial"]` of the housing › generated outline | `HarnessConnector.NodeId` | Harness |
| `harness.formboard` | formboard drawing | 1:1 or annotated | as topology + connector tables | node positions in the formboard sheet Ext (CORE-C4) | Harness |
| `connector.face` | connector tables, charts | true geometry | `Housing.FaceOutline` + cavity positions › generated grid | none (drawn per connector) | Harness |
| `panel.front` | panel / fuse-box layout (M13) | true size | `Part.Artwork["panel.front"]` › box from `Mechanical` | plugin entity in `ExtFiles` | Layout plugin |
| `panel.drilling` | drilling / cut-out drawing (M13) | true size | `Mechanical.MountingHoles`, `Cutout` | as above | Layout plugin |

### REP-02 Display matrix
How each object appears in each view kind ("—" = not shown). This table is the renderer specification.

| Object | schematic | overview | harness.topology / formboard | connector.face | panel.front |
|---|---|---|---|---|---|
| Ordinary device (relay, lamp) | one or more symbols by function; tag, pin numbers, cross-references | one block: tag + description | — (only its connectors) | — | true-size outline, tag |
| ECU with many connectors | several partial symbols (pin groups / I/O channels) | one block with ports X1…Xn | each connector is its own branch end | one face per connector | true-size outline |
| Pin | connection point, number + name | — | — | cavity at its real position | — |
| Wire | orthogonal path; number / CSA / colour | — | inside the bundle; shown when selected | a row of the cavity table | — (duct routing in M13) |
| Device port | hidden, or a connector frame around its pins | small box on the block | housing at the node | face | port position |
| Splice | dot + tag | — | × on the segment at its position | — | — |
| Ground point | ground symbol, several instances | — | ground node / eyelet | — | ground stud |
| Multi-core cable | cable marker around the cores (Ext) | — | one item with its outer Ø in the bundle | cores in the table | — |
| Fuse / relay box | each fuse / relay its own symbol, parent = box | one block | the box connectors | faces | box + socket positions |

## 2. Symbol library and resolution

### REP-03 Resolution chain
> **Changed by [ADR 0020](../adr/0020-part-driven-drawing-one-symbol-path.md) (Proposed, CR-09, built in S2c a):** for
> `schematic` only steps 2 and 4 remain (no `Part.Symbols`, no category defaults); for the other view kinds step 1 is
> `Part.Artwork[kind]` (with `Housing` / `Mechanical` until U4.8), then the generator.

When a device is drawn in a view kind, the representation is taken from the first source that exists:

1. the part's own representation for that view kind (`Part.Symbols` for `schematic`, `Part.Artwork[kind]`
   for others);
2. the library symbol the part maps to (`Part.SymbolMaps`, CORE-B1) — `schematic` only;
3. the category default (`ProjectSettings.Drawing.DefaultSymbols`, e.g. Lamp → `dcad.iec/lamp`; only
   two-pin categories whose pins are interchangeable, a relay or a battery needs a map, step 2);
4. the generator registered for the view kind (`DefaultSymbolGenerator` v2 for `schematic`; outline
   generators for the others). Step 4 always succeeds, so every part can be drawn everywhere, including the
   temporary parts `dcad/generic-*`.

### REP-04 Symbol library and pin maps
A small library of IEC 60617 symbols drawn by the project (SY-06…SY-11, about 25 symbols) in
`library/symbols/dcad.iec/<id>.json`. A part maps its pins to the symbol's pins:

```
part relay-5p-iso280
  schematic:
    coil     → symbol dcad.iec/relay-coil            A1 ← X1.86   A2 ← X1.85
    contact  → symbol dcad.iec/contact-changeover    11 ← X1.30   14 ← X1.87   12 ← X1.87a
  connector.face   → from the mating housing
  panel.front      → Mechanical 28 × 28 × 25, Clip
```

Changing to another relay only changes the map. A part may still carry its own symbols (ECUs, fuse boxes).

### REP-05 Generators
Each view kind has a generator that never fails: schematic box with pins by side (SY-07), overview block,
housing outline with cavity squares, true-size box from `Mechanical` marked "no artwork". Generators are pure
functions in `Dcad.Canvas` (or in the plugin for plugin kinds).

## 3. Texts and display rules

### REP-06 Label templates
Texts that go with a representation (tag, description, pin numbers, part number) are **templates** with
placeholders, never fixed text inside the artwork: `{device.tag}`, `{device.description}`, `{part.mpn}`,
`{pin.id}`, `{pin.name}`, `{connector.tag}`, `{housing.mpn}`, `{wire.number}`, `{wire.csa}`, `{wire.color}`,
`{signal}`. Templates per view kind live in `ProjectSettings.Drawing.LabelTemplates` (CORE-D1); a
`TextPrimitive` whose text contains `{…}` is resolved by the scene builder. Unknown placeholders render as
`?{name}` in red on screen and as empty text in print.

### REP-07 Display profiles
Per view kind, a profile gives each field its colour, height, weight and visibility (e.g. connector name
orange 3.5 mm bold, part number green 2.5 mm, segment length dark red 3.5 mm bold). Built-in profiles:
*Screen*, *Print colour*, *Print black & white* (black text, colour codes always printed next to swatches),
*Formboard 1:1* (heavier lines, larger text). Defaults live in code (`DrawingStyle`); project profiles in
`ExtFiles["dcad/display-profiles.json"]` (CORE-D2).

## 4. Built-in modules

### REP-10 Modules
Schematic and Harness are **built-in modules** (`Dcad.Modules.Schematic`, `Dcad.Modules.Harness`) written
only against `Dcad.Sdk` contracts — the same way `Dcad.Sdk.Canvas` uses only the public API of `Dcad.Canvas`.
When both run through the contracts, the Layout module (`Dcad.Plugins.Panel`, M13) can plug in without shell
changes. New architecture test: `Dcad.Modules.*` reference `Dcad.Sdk` (and Core / Engine / Canvas), never
`Dcad.App`.

```
Core      Device · Part · Pin · Wire · Cable · Sheet · Harness · Topology · Representation · SymbolLibrary · Ext
Engine    NetBuilder · DerivedModel · Numbering · CrossRefs · DRC · Routing · Bundle Ø · derived-data providers
Sdk       IDcadPlugin · commands · views · panels · tools · settings · property editors
          + IWorkspaceContribution · IRibbonContribution · IDocumentKind · INavigationTabContribution
          + IRepresentationProvider · IEntityKindContribution
Modules   Dcad.Modules.Schematic · Dcad.Modules.Harness · (plugins) Panel, Automation, DrcBasic, Excel, Pdf, Dxf
App       shell: ribbon host · left column · document tabs · Output · status bar · selection · command input
```

## 5. Module contracts

### REP-11 `IWorkspaceContribution`
Id (`schematic`, `harness`, `dcad.panel/layout`), localized name, icon, order, the document kinds it owns, the
navigation tabs it shows, its quick-tool-strip tools per document kind, and the default split of the left
column. The shell builds the workspace selector (SH-04) from these.

### REP-12 `IRibbonContribution`
The ribbon is **data**: tabs (id, label key, order, workspace or `*` for all), groups (id, label key, order),
items (command id, icon key, size Large / Small / Combo, label key, KeyTip, visibility rule). Contextual tabs
declare the entity kinds that show them (`wire`, `symbol`, `segment`…). A contribution may add a group to an
existing tab. Validation at start-up: every item references a registered command; every label key exists in
en and vi; duplicate ids are errors (as in `PluginRegistry.Build`). A combo item whose value and options are the
contribution's own (the CSA for new wires) is backed by an `IRibbonChoices` the contribution returns from
`Choices(itemId, host)` - current text, options, `Choose`, `Changed` - called behind the host's fault barrier.

### REP-13 `IDocumentKind`
Creates, opens and closes one kind of document (canvas or grid), provides its icon, its Project-tab node, its
tool-strip tools and the status-bar fields it shows. Examples: schematic page, Devices table, topology,
formboard, connector table, panel layout.

### REP-14 `INavigationTabContribution` and `IRepresentationProvider`
A navigation tab = id, label, icon, order, workspace, a tree / list view model with filter, drag source and
context menu. A representation provider = a `viewKind`, its generator (REP-05) and its render items for the
Canvas. Part categories (CORE-B5) and view kinds are namespaced strings so plugins can add them.

### REP-15 `IEntityKindContribution`
A plugin entity kind (`ext:dcad.panel/rail`) with: how to find it in the document (`ExtFiles`), a display
name, its Properties sections, its context menu and how to prune it from the selection. This makes plugin
entities selectable, cross-probable and reportable through `EntityRef` (CORE-E1).

### REP-16 Built-in modules in practice
- **U2.5**: everything that exists in the M5 Schematic UI (sheet view, Devices and Wires tables, tools, DRC
  panel, properties) is re-registered through these contracts with no behaviour change.
- **U4.1**: the Harness module is created the same way.
- Conventions: ids are namespaced (`schematic.wire`, `harness.segment`, `dcad.panel.place`); Ext keys of a
  module start with its id (`dcad.harness.*`, `dcad.panel.*`); a project that contains data of a missing
  module shows it in the Project tab as "Data of a module that is not installed: dcad.panel" and keeps it
  (ADR 0013).
