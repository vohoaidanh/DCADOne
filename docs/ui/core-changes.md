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
| CORE-B7 | P2 | `Part.Attributes` untyped | Library metadata `attribute-defs.json` (key, type, unit, required, per category); part data unchanged. Content and step: section F | none | Part editor (S4, PE-09) |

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

### F — Library sources, templates, editing, outputs (ADR 0019, CR-08)

Built in the S steps of [PLAN.md](PLAN.md), each directly in format 1 (CR-04). The documents to change in the same
commit: [04-domain-model.md](../04-domain-model.md) §2, [05-file-format.md](../05-file-format.md) §7,
[14-library-sharing.md](../14-library-sharing.md), `schemas/v1`.

| ID | Step | Today | Change | Needed by |
|---|---|---|---|---|
| CORE-F1 | S2b | `LibrarySymbol { Id, Description, Graphics, Pins, Anchors, Revision, SourceLibrary }` | `+ Names: ValueDictionary<string, string>` (language code `^[a-z]{2}$` → name; JSON `names`), `+ Category: PartCategory?` (`category`), `+ Keywords: ValueList<string>` (`keywords`), `+ Palette: bool = true` (`palette`, written only when false). Empty values are not written. `SymbolValidator`: `SYMBOL_NAME_LANGUAGE_INVALID`, `SYMBOL_CATEGORY_INVALID`. | SF-01, SF-02, SD-07 |
| CORE-F2 | S2b | parts for symbol-first are built in code (`GenericPartFactory`) | `Part + Template: PartTemplate?` (`template`), `PartTemplate { DefaultFor: ValueList<SymbolRef> (defaultFor), ValueAttribute: string? (valueAttribute), Unit: string? (unit), Presets: ValueList<string> (presets), PinRating: bool (pinRating) }`; `Part + DerivedFrom: PartId?` (`derivedFrom`). `PartValidator`: `PART_TEMPLATE_SYMBOL_UNMAPPED` (a `DefaultFor` symbol no `SymbolMap` of the part names), `PART_TEMPLATE_PRESET_INVALID` (a preset fails SF-04's syntax), `PART_TEMPLATE_UNIT_WITHOUT_ATTRIBUTE`, `PART_TEMPLATE_PINRATING_UNIT` (`PinRating` with a unit other than `A`), `PART_DERIVED_IS_TEMPLATE` (both set). `DerivedFrom` may name a part the project lacks. New static class `Dcad.Core.Library.PartTemplates` (SF-05). `GenericPartFactory` is deleted. | SF-03…SF-08 |
| CORE-F3 | S2b | the tag prefix comes from the category only | `Part + TagPrefix: string?` (`tagPrefix`, `^[A-Z]{1,3}$`, else `PART_TAG_PREFIX_INVALID`) | SF-09, PE-04 |
| CORE-F4 | S4 (parts), S5 (symbols), S6 (pin map) | only `AddLocalPart` | commands CMD-LOCALPART, CMD-LOCALSYM (§3.1); `Dcad.Core.Library.PartDiff.Compare(Part old, Part new)` (S6) | PE-02, SD-09, LB-30, LB-35 |
| CORE-F5 | S3 | `BundledLibrary.Load` once at start; one read-only catalog | Sdk `Dcad.Sdk.Library.ILibraryService` (LB-02) and `IUiHost.Library`; App `Parts.LibraryService` with one live catalog object; `AppSettings + LibrarySources: [{ Path, Enabled, ReadOnly }]`, `FavoriteParts: [PartId]`, `FavoriteSymbols: [SymbolRef]`, `LibraryManager: { PartsShown, LeftWidth, DetailsWidth, DetailsOpen, ColumnWidths }`, `LastPartTarget`, `LastSymbolNamespace`, `PlaceRemainingSymbols`. No project data. Built in S3 a: `IPartCatalog.Revision` (default: the catalog) and `Core.Library.LivePartCatalog` - caches of derived data key on the revision, not the catalog object. | LB-01…LB-12 |
| CORE-F6 | S4 (`HasOwnSearch` in S3) | Undo, Redo and Save act on the project only | Sdk `IEditHistory`, `ISaveableDocument` (PE-02): the shell routes Undo / Redo / Save to the active document that implements them and asks before closing a dirty one; `INavigationTabContribution + HasOwnSearch: bool = false` | PE-02, SD-01, LB-10 |
| CORE-F8 | S2c | a symbol stays on the device it was placed for | Core command `JoinSymbolToDevice(SymbolInstanceId Symbol, DeviceId Target, string? Role)`: moves the symbol to a free matching piece of the target, its wire ends by symbol pin, pin notes and I/O assignments; deletes the old device when nothing is left on it; failures `JOIN_NO_FREE`, `JOIN_PIN_MISSING`, `JOIN_SAME_DEVICE`, `JOIN_LOCKED`. No model or format change. | MD-03 |
| CORE-F9 | S2c | a role is drawn from `Part.Symbols`, `SymbolMaps`, category defaults or the generator; `defaultFor` is in `PartTemplate` | ADR 0020: remove `Part.Symbols` (Core, `PartFileDto`, `part.schema.json`, `PART_SYMBOL_DUPLICATE` for symbols, `PART_SYMBOL_ANCHOR_DUPLICATE`), `DrawingSettings.DefaultSymbols` / `StandardDefaultSymbols`, `DefaultSymbol`, `DefaultSymbolDto`, `project.schema.json` `defaultSymbols`, `SETTINGS_DEFAULT_SYMBOL_DUPLICATE`; `SymbolResolver` = maps, else generator. `Part + DefaultFor: ValueList<SymbolRef>` (`defaultFor`), removed from `PartTemplate`; `PART_TEMPLATE_SYMBOL_UNMAPPED` → `PART_DEFAULT_SYMBOL_UNMAPPED`. `ChangeDevicePart + RoleMap: ValueDictionary<string, string>`, `+ Split: ValueList<string>`, helper `PartMatch.Suggest` (MD-10). `LibrarySymbolPin + Optional: bool` (`optional`), `Primitive + Pin: string?` (`pin`); `SYMBOL_ALL_PINS_OPTIONAL`, `SYMBOL_PRIMITIVE_PIN_UNKNOWN` (MD-12). Same commit: 04-domain-model §2, 05-file-format, ADR 0018 note. | MD-10…MD-12 |
| CORE-F10 | S2c | a symbol instance draws a role of its part or the generated box | ADR 0021: `SymbolInstance + Library: SymbolRef?` (`library`), `+ Binding: ValueDictionary<string, LocalPinRef>` (`binding`); `LibrarySymbolPin + IoKind: IoKind?` (`ioKind`); `SymbolResolver.ForInstance` / `ShownPins` (the only place that decides a drawing); validator `SYMBOL_INSTANCE_MIXED`, `_SYMBOL_MISSING`, `_MAP_INCOMPLETE`, `_PIN_MISSING`, `_PIN_TWICE`; command `BindSymbolPins`; `UsedParts.Embed` embeds bound symbols; DRC ELEC006. Same commit: 05-file-format §sheets, `sheet.schema.json`, `symbol.schema.json`. | MD-14 |
| CORE-F7 | S8 | `PdfExporter.Export` writes one sheet; no report rows | `PdfExporter.Export(Stream, ProjectDocument, IReadOnlyList<SheetId>, PdfOptions)`; Engine `Dcad.Engine.Reports.ReportBuilder` / `ReportTable` (RP-03); Sdk `Dcad.Sdk.Reports.IReportRenderer`, `IPluginRegistry.ReportRenderers` (RP-05; built S8 d with `ReportText` and `CsvReportRenderer`, D-102) | RP-01…RP-08 |
| CORE-B7 | S4 (was M9) | `Part.Attributes` untyped | `attribute-defs.json` with the content of PE-09; the key `RatedCurrentA` becomes `ratedCurrentA` (D-45) | PE-09 |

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

| CMD-LOCALPART | `AddLocalPart(Part)` (exists), `UpdateLocalPart(Part, PinMap?, DropWires)`, `RemoveLocalPart(PartId)` | part editor saving to the project, Update from library, purge (§3.1) | S4 / S6 (CR-11: `RemoveLocalPart` and `UpdateLocalPart` without the pin map - same pins, links and maps, else `PART_PINS_CHANGED` - built in S3 d) |
| CMD-LOCALSYM | `AddLocalSymbol(LibrarySymbol)`, `UpdateLocalSymbol(LibrarySymbol, RenamedPins?)`, `RemoveLocalSymbol(SymbolRef)` | symbol editor saving to the project (§3.1) | S5 |

### 3.1 Local library commands (CMD-LOCALPART, CMD-LOCALSYM)

All derive from `DocumentCommand`; the validator runs as for every command. Error codes are `CommandErrors`.

| Command | Preconditions (rejected with) | Effect | Undo text |
|---|---|---|---|
| `UpdateLocalPart(Part part, ValueDictionary<LocalPinRef, LocalPinRef>? pinMap = null, bool dropWires = false)` | `LocalParts` has `part.Id` (`PART_NOT_FOUND`); `PartValidator` reports no error (`PART_INVALID`, the first error's text); every pin of the old part that a wire, cavity assignment, I/O assignment, bus member or shield of a device of this part uses and the new part lacks is a key of `pinMap` whose value is a pin of the new part, or `dropWires` is true (`PART_PIN_IN_USE`, naming up to 5 `tag.port.pin`) | `LocalParts[part.Id] = part`; every device of the part is re-pinned exactly as `ChangeDevicePart` does with the map `pinMap` ∪ identity on kept pins (wires, drawings, notes, I/O, bus members, shields, harness connectors and cavities); with `dropWires`, wires on dropped pins are deleted with their drawings; a placed symbol whose role the new part lacks is drawn by the generator (as `ChangeDevicePart`) | `Update part {id}` |
| `RemoveLocalPart(PartId id)` | exists (`PART_NOT_FOUND`); no device has it (`PART_IN_USE`, naming up to 5 tags) | removed from `LocalParts` | `Remove part {id}` |
| `AddLocalSymbol(LibrarySymbol symbol)` | not in `LocalSymbols` (`SYMBOL_EXISTS`); `SymbolValidator` reports no error (`SYMBOL_INVALID`) | added | `Add symbol {id}` |
| `UpdateLocalSymbol(LibrarySymbol symbol, ValueDictionary<string, string>? renamedPins = null)` | exists (`SYMBOL_NOT_FOUND`); valid (`SYMBOL_INVALID`); after applying `renamedPins` to their keys, every `SymbolMap` of a local part that names the symbol names every pin of the new symbol and only those (`SYMBOL_PIN_MAPPED`, naming the part and the pin) | `LocalSymbols[id] = symbol`; the symbol-pin keys of those maps are renamed | `Update symbol {id}` |
| `RemoveLocalSymbol(SymbolRef id)` | exists; no local part maps it (`SYMBOL_IN_USE`, naming up to 5 parts) | removed | `Remove symbol {id}` |

Tests: one success test and one test per rejection for each (`LocalPartCommandsTests`, `LocalSymbolCommandsTests`),
plus `UpdateLocalPart` against `ChangeDevicePart` on the same pin map (equal documents).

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
