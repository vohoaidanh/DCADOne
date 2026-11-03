# Core changes required by the UI

Code-level review of `src/Dcad.Core/Model`, `src/Dcad.Core/Library`, the command set and
`Dcad.App.Selection.SelectionSet` (2026-10-23) against the shell, Schematic and Harness specifications.
Every model, file-format and command change the UI needs is listed here **once**, with its ADR and the plan
step that implements it. All of them are done in **U1**, before any UI step, so no UI step has to wait for or
reopen the model (see [PLAN.md](PLAN.md)).

Nothing here breaks ADR 0001 (explicit connectivity) or ADR 0005 (immutable document, every change is a
command). **CR-04:** before the first release these changes are made directly to format 1, with no migrator; the
"v2" and "Migration" wording below describes the data change, not a version step.

Legend — Priority: **P0** needed by the shell / first Schematic steps, **P1** needed by later Schematic or
Harness steps, **P2** small additive change included in v2 to avoid a v3. All are implemented in U1.

## 1. Already sufficient (no change)

| Function | Existing data |
|---|---|
| Multi-symbol devices, place by function, pins shown per symbol | `SymbolInstance.SymbolId`, `PinSubset`, `Part.Symbols`, `SetSymbolPins` |
| Off-sheet ends, cross-references | `OffSheetAnchor`, `PinGraphicAnchor`; cross-references are derived |
| Splices, multi-instance grounds | built-in parts `dcad/splice`, `dcad/ground-point`, `Device.DynamicPinCount`, `DynamicLinkRule` |
| Wire attributes (Properties, Wire Tools) | `Wire`: Number, NumberLocked, CsaMm2, Color, WireTypePartId, SignalName, TwistGroup, ShieldGroup, CableId/CoreId, MarkerText, VariantExpr |
| Design tab by category / location / parent | `Part.Category`, `Device.Location`, `ParentId`, `Locations` |
| Colour table, two-colour swatches, localized colour names | `ColorTable` (`Rgb`, `Names`), `BASE/STRIPE` codes |
| Harness assignment, location rules | `HarnessConnector.HarnessId`, `Location.HarnessId`, `Wire.HarnessId` |
| Topology, real length ≠ drawn length, tolerance, protections | `TopologyNode.Position`, `Segment.LengthMm`, `ToleranceMm`, `Protections` |
| Splice on a segment | node `Kind = Splice` between two segments; splice device connector → node via `HarnessConnector.NodeId` |
| Route via, length override, end allowance, bundle factor | `Wire.RouteViaSegments`, `LengthOverrideMm`, `ProjectSettings.DefaultWireEndAllowanceMm`, `BundleFactor` |
| Connector tables: cavities, terminals, seals, plugs, face, view direction | `HarnessConnector.Cavities`, `ConnectorHousingData`, `TerminalData`, `SealData` |
| Multi-core cables, shield, outer diameter | `Cable`, `CableData` |
| Print language, tiling | `PrintSettings` |
| Release, locked numbers | `Revisions`, `Wire.NumberLocked` |
| Device dimensions for panel layout | `MechanicalData` |
| Plugin data preserved | `Ext` on Device, Wire, Cable, BusNetwork, Sheet, SymbolInstance, Harness, HarnessConnector, TopologyNode, Segment, Part; `ExtFiles` |

## 2. Model and format changes

### A — Schematic drawing (ADR 0017)

| ID | Pri | Today | Change | Migration | Needed by |
|---|---|---|---|---|---|
| CORE-A1 | P0 | `WireGraphic { Id, WireId, Start, End, Vertices }` | `+ Routing: WireRouting { Auto, Manual }`. Auto = `Vertices` empty, path computed when the scene is built (router in `Dcad.Canvas.Routing`, shared with PDF/DXF). | v1 graphics → `Manual` (look unchanged) | WR-03, WR-08, WR-10, WR-12 |
| CORE-A2 | P0 | `WireGraphic`, `SignalLabel`, `TextNote`, `CavityAssignment`, `SheetTemplate` have no `Ext` (inconsistent with ADR 0013) | `+ Ext: ValueDictionary<string,string>` on all five | none (empty not written) | WR-16, TX-02, FB-03 |
| CORE-A3 | P0 | `Sheet` has no kind | `+ Kind: SheetKind { Schematic, Overview, Cover, Contents, Graphic, Formboard }` (default Schematic); `+ HarnessId?` (required when Kind = Formboard, validated). `Title` keeps its name; the UI calls it Description. | default `Schematic` | PG-02, PG-14, PG-15, FB-01 |
| CORE-A4 | P1 | 04-domain-model lists `Sheet.Graphics`, code has only `Texts` | `+ Sheet.Graphics: ValueDictionary<SheetGraphicId, SheetGraphic>`; `SheetGraphic { Id, Primitive, AssetHash?, Ext }` (Image = rectangle + asset) | none | TX-05, TX-06, TX-07 |
| CORE-A5 | P1 | `TextNote { Text, Position, HeightMm }`, `SignalLabel { SignalName, Position, AttachedWireId }` | `TextNote + Rotation, HAlign {Left, Center, Right}, VAlign {Top, Middle, Baseline, Bottom}, Bold, Italic, Framed`; `SignalLabel + Rotation, HeightMm` | defaults = today's look | TX-02, TX-03, TX-04 |
| CORE-A6 | P0 | `SheetTemplate { Paper, Orientation, WidthMm, HeightMm, ZoneColumns, ZoneRows, TitleBlockFields }` | `+ Margins {Left, Top, Right, Bottom}`, `+ ZoneHeaders {Top, Bottom, Left, Right: bool}`, `+ FrameGraphics: ValueList<Primitive>`, `+ TitleBlock: { Origin, Cells: [{ X, Y, W, H, Caption, Source, TextHeight, HAlign, VAlign, ShrinkToFit }] }`, `+ CoverLayout?`, `+ ContentsArea?`. `Source` = literal text with `{variables}` (TB-06). | built-in templates regenerated; golden files updated once | TB-01…TB-10 |
| CORE-A7 | P0 | `ProjectMeta { Name, Description, Author, CreatedAt, FormatVersion }` | `+ Properties: ValueDictionary<string,string>` with well-known keys `company`, `customer`, `number`, `vehicle`, `approvedBy`, `logo` (asset hash) and free keys (`custom.<name>`) | none | PR-02, TB-06, TB-09 |

### B — Parts, library, representations (ADR 0018)

| ID | Pri | Today | Change | Migration | Needed by |
|---|---|---|---|---|---|
| CORE-B1 | P0 | each `Part` draws its own `Symbols` | Library **symbols**: `SymbolDef` files `symbols/<ns>/<id>.json` with their own pins `Pins: [{ Id, Position, Direction }]`. `Part + SymbolMaps: [{ Role, SymbolRef, PinMap: { symbolPin → LocalPinRef } }]`. Projects embed used symbols in `symbols/` (extends ADR 0012). Resolution: `Part.Symbols[role]` › `SymbolMaps[role]` › category default (`ProjectSettings.Drawing.DefaultSymbols`) › generator. | none: `Part.Symbols` keeps priority | SY-06…SY-11, SY-22, REP-03 |
| CORE-B2 | P1 | — | `Part + Artwork: ValueDictionary<string viewKind, RepresentationDef>`; `RepresentationDef { Graphics, Anchors: [{ Name, Point, Direction? }], SourceAsset? }`. View kinds: `harness.pictorial`, `panel.front`, plugin kinds. Existing `Symbols`, `Housing.FaceOutline`, `Mechanical` stay where they are (D-30). | none | FB-04, REP-02 |
| CORE-B3 | P1 | `SymbolDef { Id, Graphics, PinAnchors, IsPartial }` | `+ Anchors: [{ Name, Point, HAlign }]` with names `label.tag`, `label.description`, `label.part`, `xref`, `contacts` | none (defaults as today) | SY-12, SY-14, SY-16 |
| CORE-B4 | P1 | Line, Polyline, Arc, Circle, Rectangle, Text; no style; text cannot rotate / align | `Primitive + Style? { Stroke?: rgb, StrokeWidthMm?, Fill?: rgb, Dash? }`; `+ PathPrimitive(string Data)` (SVG path syntax, mm); `TextPrimitive + HAlign, VAlign, Rotation`. Text placeholders `{device.tag}` etc. are a convention (REP-06), not a field. | none | FB-04, TX-05, REP-06 |
| CORE-B5 | P1 | `PartCategory` closed enum (20 values) | `readonly record struct PartCategory(string Value)` with static constants for the 20 values; plugins add namespaced values (`dcad.panel/din-rail`). Verify the JSON converter writes names: if so the file text is unchanged. | none if names were written | REP-13 |
| CORE-B6 | P1 | no binary files in a project | `MyProject.dcad/assets/<sha256>.<ext>` + `ProjectDocument.Assets: { hash → { FileName, MediaType, License? } }`; only png / jpg / svg; size limit; read rules of 05 §3 | none | TB-09, TX-07, FB-04 |
| CORE-B7 | P2 | `Part.Attributes` untyped | Library metadata `attribute-defs.json` (key, type, unit, required, per category); part data unchanged | none | Part editor (M9) |

### C — Harness, topology, formboard (ADR 0017)

| ID | Pri | Today | Change | Migration | Needed by |
|---|---|---|---|---|---|
| CORE-C1 | P1 | `Protection(Kind) { PartId, Coverage, StartOffsetMm, EndOffsetMm }` in a list, no id | `+ Id: ProtectionId`, `+ Ext` | ids derived deterministically from (segment id, index) | HC-PROP-04, HR-COMP-05 |
| CORE-C2 | P1 | `NodeKind { Branch, Connector, Splice, Grommet, Fixing, Ground, Label }` | `+ Fixture` (board nail / fork) | none | FB-09 |
| CORE-C3 | P1 | — | `ProjectSettings + TableTemplates: { id → { Columns: [{ Key, Header: {lang → text}, WidthMm }], SortBy, SplitAfterRows, ShowEmpty, ShowHeader, ShowFace } }` with built-in "Compact", "Standard", "Full" | none | FB-02, M6 Excel, M7b charts |
| CORE-C4 | P1 | — | Formboard layout is **Ext** on the Formboard sheet: `Sheet.Ext["dcad.harness.formboard"]` = node positions, bend points + radius, table positions per connector, moved labels, connector orientations. Topology stays independent of drawings. (No record change; documented key.) | none | FB-01…FB-10 |
| CORE-C5 | P1 | only `Housing.CavityPlugPartId` | `CavityAssignment + PlugPartId?` (+ Ext from A2) | none | HC-TAB-02 |
| CORE-C6 | P2 | `VariantExpr` on Device, Wire, Cable, Harness only | `+ VariantExpr?` on `TopologyNode`, `Segment`, `Protection` (used from M10) | none | M10 |

### D — Project settings (ADR 0017)

| ID | Pri | Change | Needed by |
|---|---|---|---|
| CORE-D1 | P1 | `ProjectSettings + Drawing: { TagFormat ("{tag}" \| "-{tag}" \| "+{location}-{tag}"), CrossRefFormat ("{sheet}.{zone}" \| "/{sheet}.{zone}" \| "{sheet}/{zone}"), LabelTemplates: { viewKind → { "device" → "{device.tag}", "wire" → "{wire.number}" } }, DefaultSymbols: { category → [{ role, symbolRef }] } }`. These are project data because PDF and reports must match the screen on every machine. | D-23, D-24, REP-06, CORE-B1 |
| CORE-D2 | P2 | Display profiles (per-field colour, size, visibility per view kind): defaults in code (`DrawingStyle`), project profiles in `ExtFiles["dcad/display-profiles.json"]`. No record change. | FB-08 |

### E — Identity and extension (ADR 0016)

| ID | Pri | Today | Change | Needed by |
|---|---|---|---|---|
| CORE-E1 | P0 | `EntityRef(EntityKind, Guid)` with 6 kinds; App `SelectionSet` with typed sets (Devices, Wires, Symbols, Sheet); harness connectors keyed by (DeviceId, PortId); protections without id; DRC subjects as a third string format | `readonly record struct EntityRef(string Kind, Guid Id, string? Sub = null)` with kinds `device, wire, cable, harness, sheet, network, symbol, wire-graphic, label, text, sheet-graphic, node, segment, protection, harness-connector (Sub = port), cavity (Sub = "port/cavity")` and `ext:<pluginId>/<type>`. `ToString()` / `Parse()` is the DRC subject format. App `SelectionSet` = set of `EntityRef`; pruning through an entity-kind registry. Runtime only (never stored). | SH-24, SC-*, HC-*, REP-15 |
| CORE-E2 | P0 | Sdk has command / view / panel / tool / settings / property-editor contributions | New contracts (Sdk, additive): `IWorkspaceContribution`, `IRibbonContribution`, `IDocumentKind`, `INavigationTabContribution`, `IRepresentationProvider`, `IEntityKindContribution`; `ICommandContribution` gains a workspace scope. | REP-10…REP-15 |

## 3. New core commands

Every UI action is a command (ADR 0005). Existing commands are listed in `src/Dcad.Core/Commands/`. New ones:

| ID | Command | Purpose | Pri |
|---|---|---|---|
| CMD-MOVEITEMS | `MoveSheetItems(SheetId, EntityRefs, Delta)` | drag / move / align / nudge a mixed selection (symbols, labels, texts, graphics, manual wire vertices) as one step | P0 |
| CMD-UPDTEXT | `UpdateText`, `UpdateLabel` | edit text, size, alignment, rotation, style | P0 |
| CMD-UPDSHEET | `UpdateSheet(SheetId, Title?, Kind?, TemplateId?, TitleBlock?)` | page properties in one step | P0 |
| CMD-ROUTING | `SetWireRouting(WireGraphicId[], Routing, Vertices?)` | reset routing, manual reshape | P0 |
| CMD-CHGPART | `ChangeDevicePart(DeviceId, PartId, PinMap)` | change part with pin re-mapping; wires on dropped pins are reported, never deleted silently | P0 |
| CMD-SYMVAR | `SetSymbolVariant(SheetId, SymbolInstanceId, SymbolId)` | symbol variant (SY-22) | P0 |
| CMD-META | `UpdateMeta` extended with `Properties` | project properties | P0 |
| CMD-PASTE | `PasteItems(SheetId, ClipboardModel, Offset, TagPolicy)` | copy / paste / duplicate with new tags | P1 |
| CMD-DUPSHEET | `DuplicateSheet(SheetId, DevicePolicy)` | PG-07 | P1 |
| CMD-GRAPHIC | `AddSheetGraphic`, `UpdateSheetGraphic`, `RemoveSheetGraphic` | TX-05…TX-07 | P1 |
| CMD-ASSET | `AddAsset`, `RemoveUnusedAssets` | images, logos, SVG sources | P1 |
| CMD-TEMPLATE | `SetSheetTemplate` extended for frame / cells | TB-* | P1 |
| CMD-SPLITSEG | `SplitSegment(SegmentId, Ratio)`, `JoinNodes(NodeId, NodeId)` | Branch / join on topology | P1 |
| CMD-NODE | `UpdateNode(NodeId, Name?, Kind?, PartId?)` | Node Tools | P1 |
| CMD-PROT | `AddProtection`, `UpdateProtection`, `RemoveProtection` | needs CORE-C1 | P1 |
| CMD-CAVITY | `SetHousing(DeviceId, PortId, PartId?)`, `SetCavityAssignment(DeviceId, PortId, CavityId, Terminal?, Seal?, Plug?)` | connector table | P1 |
| CMD-ROUTEVIA | `SetRouteVia(WireId, SegmentId[])`, `MoveNodes(TopologyId, {NodeId → Point})` | route via, scale to length, straighten | P1 |
| CMD-INLINE | `InsertInlineConnector`, `SplitHarness`, `MergeHarnesses` | already planned in 06 §4 / M7 | P1 |
| CMD-HISTORY | Not a command: `DocumentStore.Undo(n)`, `Redo(n)`, `UndoSteps`, `RedoSteps` (no model or format change; added at the U2 gate, slice g4, not in U1) | History tab, SH-29: list the steps, go to one as a single change | P0 |

## 4. Format v2 sketch

```jsonc
// sheets/<id>.json
{ "formatVersion": 2, "kind": "schematic", "number": 2, "title": "Lights", "template": "A3-landscape",
  "wireGraphics": [ { "id": "…", "wire": "…", "routing": "auto", "start": {…}, "end": {…} } ],
  "texts":    [ { "id": "…", "text": "Note", "position": [120, 40], "heightMm": 2.5, "rotation": 0, "hAlign": "left" } ],
  "graphics": [ { "id": "…", "primitive": { "type": "rect", "corner1": [10,10], "corner2": [80,60], "style": { "dash": "dashdot" } } } ] }

// project.json
{ "meta": { "name": "Headlamp", "properties": { "company": "…", "number": "HL-2026-07", "logo": "3f9a…" } },
  "settings": { "drawing": { "tagFormat": "{tag}", "crossRefFormat": "{sheet}.{zone}" }, "tableTemplates": { … } },
  "assets": { "3f9a…": { "fileName": "logo.png", "mediaType": "image/png" } } }

// parts/<mfr>/<mpn>.json
{ "category": "relay",
  "symbolMaps": [ { "role": "coil", "symbol": "dcad.iec/relay-coil", "pins": { "A1": "X1.86", "A2": "X1.85" } } ],
  "artwork": { "harness.pictorial": { "graphics": [ { "type": "path", "data": "M0 0 …" } ],
               "anchors": [ { "name": "wireExit", "point": [18, 0], "direction": "right" } ], "sourceAsset": "3f9a…" } } }
```

Migration v1 → v2 changes data in only two places: wire graphics become `Manual` (A1) and protections get
deterministic ids (C1). Everything else is additive with defaults.

## 5. Documentation to fix in the same step (U1)

| Document | Says | Fix |
|---|---|---|
| 04-domain-model · Sheet | `Texts, Graphics` | describe `Graphics` as implemented (A4), `Kind`, `HarnessId` |
| 04-domain-model · SheetTemplates | `FrameGraphics` | full template model (A6) |
| 04-domain-model §9.6 · Ext | entity list | add WireGraphic, SignalLabel, TextNote, CavityAssignment, SheetTemplate, Protection |
| 05-file-format | v1 layout | v2 layout: `symbols/`, `assets/`, new fields, migration |
