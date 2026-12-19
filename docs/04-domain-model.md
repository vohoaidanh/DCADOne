# 04 — Domain Model

The model has two halves:

- **Library** — *types* of things (a relay part number, a connector housing). Shared by projects.
- **Project** — *instances* in one vehicle design (relay K3 in the engine-bay fuse box).

Naming follows VEC (VDA 4968) where reasonable so a later VEC/KBL mapping is close to 1:1.

```
Library                                 Project
───────                                 ───────
Part ─┬─ PortDef ── PinDef              Device ──► Part
      ├─ InternalLink                     ├─ HarnessConnector ──► Part (housing)
      └─ SymbolDef                        │      └─ CavityAssignment ──► Terminal, Seal
ConnectorHousing ── CavityDef           Wire ── PinRef(A), PinRef(B)
Terminal, Seal, WireType                Sheet ─┬─ SymbolInstance ──► Device
                                               ├─ WireGraphic ──► Wire
                                               └─ Label / Text / Graphic
                                        Harness ──► Topology ─┬─ Node
                                                              └─ Segment
                                        Option, Configuration (variants)
                         derived ►      Net, CrossReference, WireRoute, DrcIssue
```

## 1. Identity

| Kind | Type | Example | Notes |
|---|---|---|---|
| Entity id | `readonly record struct DeviceId(Guid Value)` etc. | `0192f7c4-…` | Guid v7, immutable, never shown to users |
| Part id | `PartId(string)` | `bosch/0332019150` | `manufacturer/mpn`, lowercase manufacturer slug |
| Human tag | `string` | `K3`, `A10`, `W1`, `1023` | Unique within its kind; editable |

## 2. Library

### Part (ADR 0023 §2)
A part is a product: its pins and the function blocks it is made of, with their values. It has **no drawing** - each of
its functions is drawn by its block's symbol.

| Field | Type | Req | Notes |
|---|---|---|---|
| `Id` | PartId | ✓ | |
| `Manufacturer` | string | ✓ | Display name |
| `Mpn` | string | ✓ | Manufacturer part number |
| `Description` | string | | |
| `Group` | ProductGroupId | ✓ | The product group (library data): the part's kind, tag prefix and technical-data fields |
| `TagPrefix` | string? | | Overrides the group's prefix |
| `Properties` | map string→string | | Technical data by property id, numbers in their quantity's base unit (CR-19) |
| `FreeProperties` | list AttributeDef | | The part's own field definitions |
| `ShownTexts`, `TextStyles` | | | Texts a placed symbol shows and how they look (CR-19, CR-21) |
| `ConnectionPoints` | list PortDef | | Ports and their pins, the maker's names |
| `InternalLinks` | list InternalLink | | Bridges the blocks do not give (a block's own links come from its type) |
| `Functions` | list PartFunction | | The part's function templates. Read them only through `PartFunctions.Of`: a part with none whose group has one block and whose pin count equals the block's points has that one function (the one-block rule) |
| `Housing`, `Terminal`, `Seal`, `WireType`, `Cable` | | | Kind-specific data (below) |
| `Provenance` | {source, file?, importedAt?, license?} | | |
| `Completeness` | enum `Stub, Partial, Complete, Verified` | | Computed by a validator, stored as hint |
| `Revision` | int | ✓ | +1 on every saved change (used for update detection, ADR 0012) |
| `SourceLibrary` | string? | | Library id the part was copied from (project copies only) |
| `Mechanical` | MechanicalData? | | Optional dimensions/mounting (§9.5); used by future panel/PDU layout |
| `Ext` | map string→JSON | | Plugin extension data (ADR 0013) |

### PartFunction
| Field | Type | Notes |
|---|---|---|
| `Id` | string | `coil`, `contact`, `ch3` - unique in the part |
| `Type` | FunctionTypeId | The function block |
| `Name` | string | The maker's name of the piece or channel (`OUT_LS_02`) |
| `Points` | map point name → LocalPinRef | The block's points to the part's pins |
| `Values` | map string→string | The block's technical-data fields (`coilVoltage`) |
| `Alternatives` | list FunctionTypeId | Other blocks with the same points the piece may be configured as (an ECU channel) |
| `Symbol` | SymbolRef? | The symbol that draws it; null = the block's first symbol (`SymbolResolver.SymbolOf`) |

### FunctionDefinition (function type, ADR 0023 §8) and ProductGroup
Library data (`library/functions/<ns>.json`, `library/product-groups.json`; `library/symbol-groups.json` only arranges symbols in lists, CR-40, and is never copied); a project keeps copies of the ones it uses
(`LocalFunctionTypes`). A **function type** is a block: `Points` (named, some `Optional`; or dynamic with `MinPoints`),
`Links` between points, technical-data `Properties`, `Main` (a coil), `Io` (the I/O channel kind, ADR 0015), `ShortAll`
(a splice). Read types only through `FunctionTypes`. A **product group** gives a part its `Kind`, `TagPrefix`, fields and
the `Functions` a new part starts with; groups nest, read through `ProductGroups`.

### PortDef
| Field | Type | Notes |
|---|---|---|
| `Id` | string | `X1`, `P` (default single port) |
| `Kind` | enum `Connector, Stud, Blade, Solder, FlyingLead` | |
| `Pins` | list PinDef | Ordered |
| `MatingPartIds` | list PartId | Harness-side housings that mate with this port |

### PinDef
| Field | Type | Notes |
|---|---|---|
| `Id` | string | `1`, `23`, `87a`, `A1` — unique in port |
| `Name` | string | Pin name, e.g. `INJ1`, `KL30` |
| `Role` | enum `Power, Ground, Signal, CanH, CanL, LinBus, Shield, NotConnected, Other` | What the pin carries |
| `Direction` | enum `In, Out, Bidir, Passive` | |
| `MaxCurrentA` | double? | |
| `RecommendedCsaMm2` | double? | Default cross-section for new wires |

### InternalLink
| Field | Type | Notes |
|---|---|---|
| `A`, `B` | LocalPinRef {PortId, PinId} | |
| `Kind` | enum `Short, Fuse, Coil, ContactNO, ContactNC, Load, Other` | **Only `Short` merges nets.** Others document behavior for cross-refs/symbols/calcs |

### ConnectorHousing (a Part with Category = ConnectorHousing)
Extra fields: `Cavities: list CavityDef {Id, CompatibleTerminalIds, Position? (mm, face coords), Size?}`,
`Gender: Male|Female`, `Sealed: bool`, `MatingHousingIds: list PartId`,
`FaceOutline?` (list Primitive), `FaceViewDirection: WireSide|MatingSide` (which side the face
geometry describes), `CavityPlugPartId?` (plug for unused cavities in sealed housings).
Without face geometry, shop documents draw a simple grid from the cavity count.

### Terminal / Seal / WireType
| Part | Extra fields |
|---|---|
| Terminal | `Kind` (`Pin, Socket, Blade, Ring, Fork, Ferrule, Other`), `CsaMinMm2`, `CsaMaxMm2`, `InsulationDiaMinMm?`, `InsulationDiaMaxMm?`, `StripLengthMm?`, `StudSize?` (ring/fork), `CompatibleSealIds` |
| Seal | `WireDiaMinMm`, `WireDiaMaxMm` |
| WireType | `CsaMm2`, `Awg?`, `OuterDiaMm`, `Standard` (`ISO6722`, `SAE_J1128`…), `Designation` (`FLRY-B`, `TXL`…), `TempClass?` |

Wire size is always stored as `CsaMm2`; AWG is a display option via a conversion table.

### SymbolDef
| Field | Type | Notes |
|---|---|---|
| `Id` | string | `main`, `coil`, `contact` |
| `Graphics` | list Primitive | Line, Polyline, Arc, Circle, Rect, Text (mm, symbol-local coords) |
| `PinAnchors` | list {LocalPinRef, Point, Direction} | Where wires attach, outward direction |
| `Anchors` | list {Name, Point, HAlign} | Where the texts that go with the symbol are placed (`label.tag`, `label.description`, `label.part`, `xref`, `contacts`) |
| `IsPartial` | bool | Shows only some pins (multi-symbol devices) |

**Auto-generated symbol** (`ISymbolGenerator`): rectangle titled with tag/description, pins
listed on left/right in port order, 5 mm pin pitch (configurable). Used for a part with no functions.

### LibrarySymbol (ADR 0018, ADR 0023)
A drawing of one function block, shared by every part; it knows nothing about parts. `Id` (`SymbolRef`, `namespace/id`),
`Description`, `Names`, `Function` (the block it draws; its pin ids are the block's point names), `Keywords`, `Palette`,
`Graphics`, `Pins` ({Id, Position, Outward}), `Anchors`, `Revision`, `SourceLibrary`. `SymbolResolver` turns a placed
function and its library symbol into a `SymbolDef`. Symbols are edited in the symbol editor (`library.symbol`) only.

## 3. Project

### ProjectDocument (root)
`Meta {Name, Description, Author, CreatedAt, FormatVersion}`, `Settings`, `Locations`, `ColorTable`,
`Devices`, `Wires`, `Cables`, `Networks`, `Sheets`, `SheetTemplates`, `Harnesses`, `Topologies`, `Options`, `Configurations`,
`Revisions`, `LocalParts` (custom parts + embedded copies of library parts, ADR 0012), `LocalSymbols` (embedded
copies of the library symbols those parts use, ADR 0018), `ExtFiles`
(plugin-owned collections stored under `ext/`, ADR 0013: path `pluginId/name.json` → JSON).

Part embedding (ADR 0012): after every successful command, each part the document references
(device part, connector housing, cavity terminal/seal, wire type, cable part, node part, protection
part) that is neither local nor built in is copied from the command's part catalog into `LocalParts`
(`UsedParts.Embed`), and every library symbol a local part maps to into `LocalSymbols`. Existing local copies are
never replaced; updates from a library are explicit.

### ProjectSettings
| Field | Default |
|---|---|
| `ColorPreset` | `iec60757` (initial content of `ColorTable`; presets: `iec60757`, `jis`, `sae-words`) |
| `WireNumbering` | `{Scheme: Sequential, Start: 1, Prefix: ""}` — never automatic; locked on Release |
| `WireSizeDisplay` | `mm2` (`awg` optional) |
| `DefaultSegmentToleranceMm` | 10 |
| `Print` | `{Language: "en", Paper: A3, TileOverlapMm: 10}` — independent of UI language |
| `DefaultWireEndAllowanceMm` | 30 |
| `BundleFactor` | 1.25 |
| `SheetDefaults` | `{Size: A3, Orientation: Landscape, ZoneColumns: 8, ZoneRows: 6}` |

### Device
| Field | Type | Req | Notes |
|---|---|---|---|
| `Id` | DeviceId | ✓ | |
| `Tag` | string | ✓ | Unique. Prefix letters per IEC 81346 (A, K, F, S, E, M, B, G, X, W) — recommended, not enforced |
| `Parts` | list `{PartId, Quantity}` | | Empty for a splice, ground point, inline connector or temporary device (ADR 0023 §3: devices with no part, made of `Functions`) |
| `Description` | string | | |
| `Location` | string | | Code from project `Locations`, e.g. `engine_bay`; drives harness rules. Unknown codes → DRC `DATA004` |
| `ParentId` | DeviceId? | | E.g. relay inside a fuse box |
| `VariantExpr` | string? | | Empty = all configurations |
| `PinNotes` | map PinKey→string | | |
| `HarnessConnectors` | list HarnessConnector | | Auto-created from `MatingPartIds` |
| `Ext` | map string→JSON | | Plugin extension data (ADR 0013); same field exists on every entity below |

### HarnessConnector (harness side of a device port, or one half of an inline connector)
| Field | Type | Notes |
|---|---|---|
| `PortId` | string | Device port it mates with. **Identity = (device, port)**; there is no separate id (implemented in M1) |
| `Tag` | string | Default `{DeviceTag}.{PortId}` e.g. `A10.X1` |
| `HousingPartId` | PartId? | Null = not chosen yet (DRC warning in harness stage) |
| `HarnessId` | HarnessId? | Explicit assignment; otherwise resolved by rules |
| `NodeId` | NodeId? | Position on the topology |
| `Cavities` | map PinId → {CavityId, TerminalPartId?, SealPartId?} | Default: cavity id = pin id |

### PinRef
`{DeviceId, PortId, PinId}` — the only way to reference a connection point.

### Wire
| Field | Type | Req | Notes |
|---|---|---|---|
| `Id` | WireId | ✓ | |
| `Number` | string | ✓ | Display number, unique; auto-numbered unless `NumberLocked` |
| `NumberLocked` | bool | | |
| `A`, `B` | PinRef | ✓ | A ≠ B |
| `CsaMm2` | double | ✓ | |
| `Color` | string | ✓ | Color code(s), e.g. `RD`, `YE/GN` |
| `WireTypePartId` | PartId? | | |
| `SignalName` | string? | | Overrides net-derived name |
| `HarnessId` | HarnessId? | | Manual override of harness assignment |
| `TwistGroup` | string? | | Wires with the same value form a twisted pair/group |
| `ShieldGroup` | string? | | Simple shield grouping when no `Cable` part is used |
| `CableId`, `CoreId` | CableId?, string? | | Wire is a core of a multi-core cable (§9.3) |
| `RouteViaSegments` | list SegmentId | | Forced routing (optional) |
| `LengthOverrideMm` | double? | | |
| `MarkerText` | string? | | Wire marker label text; default = wire number |
| `VariantExpr` | string? | | |

### Sheet
| Field | Type | Notes |
|---|---|---|
| `Id`, `Number` (int, order), `Title` | | |
| `Size`, `Orientation`, `TitleBlock` (map field→value) | | |
| `Symbols` | list SymbolInstance | |
| `WireGraphics` | list WireGraphic | |
| `Labels` | list SignalLabel | Net/signal labels |
| `Texts`, `Graphics` | list | Free annotation (not electrical) |

### SymbolInstance
`{Id, DeviceId, Function? (the device function it draws; null = the device's generated box), Symbol?, Position, Rotation (0/90/180/270), Mirrored}`
(ADR 0023 §3: a symbol shows the pins of the function it draws; there is no pin subset.)

### WireGraphic
`{Id, WireId, StartAnchor, EndAnchor, Routing (Auto | Manual), Vertices (list Point), Ext}` where an anchor is either
`PinAnchor {SymbolInstanceId, LocalPinRef}` or `OffSheet {Position, Direction}`. An Auto drawing stores no vertices: its
path is computed when it is drawn (ADR 0017).
A wire whose pins are on two sheets has one WireGraphic per sheet, each ending in an `OffSheet`
anchor; cross-reference text is generated, not stored.

### Harness / Topology
| Entity | Fields |
|---|---|
| Harness | `Id, Tag (W1), Name, PartNumber?, TopologyId, VariantExpr?` |
| Topology | `Id, Nodes, Segments` (v1: one topology per harness) |
| Node | `Id, Name, Kind (Connector, Branch, Splice, Grommet, Fixing, Ground, Label), Position (formboard mm), PartId? (clip, grommet, label)` |
| Segment | `Id, NodeA, NodeB, LengthMm, ToleranceMm?, Protections (list {PartId?, Kind: Tape/Conduit/Sleeve, Coverage (e.g. 50 % overlap), StartOffsetMm?, EndOffsetMm?})` |

`LengthMm` is the real length; node `Position` is only the drawing. They are independent
(formboards are often not to scale). **Scale to length** recomputes positions from lengths.

### Variants
- `Option {Code, Description}`; `Configuration {Name, OptionCodes}`.
- `VariantExpr` grammar: `expr := term ('|' term)*; term := factor ('&' factor)*; factor := '!' factor | '(' expr ')' | CODE`.
- Empty/null expression = always present. Engine filters entities per configuration.

## 4. Derived model (Engine output, never persisted)

`Net` and `CrossReference` are implemented (M3) as `Dcad.Engine.Connectivity.Net` and
`Dcad.Engine.CrossReferences.DeviceCrossReference`/`OffSheetCrossReference`, both reachable from
`Dcad.Engine.DerivedModel.For(document, catalog)` (cached per snapshot). `HarnessAssignment`,
`WireRoute` and `SegmentBundle` are M7.

| Item | Content |
|---|---|
| `Net` | Id (stable hash of sorted members), member PinRefs, wires, resolved signal name |
| `CrossReference` | Per device: (sheet, zone) of its symbol instances; for off-sheet wires: target sheet/zone |
| `HarnessAssignment` | Wire → harness (or `Unassigned` / `CrossHarness` with reason) |
| `WireRoute` | Wire → segment path, computed length |
| `SegmentBundle` | Segment → wires, estimated diameter |
| `DrcIssue` | RuleId, Severity, message key + args, entity refs |

## 5. Invariants (enforced by `DocumentValidator`; a command is rejected if it introduces a new violation)

The complete, tested list of codes lives in `src/Dcad.Core/Validation/DocumentValidator.cs`; the items below are the core ones.

1. Device tags unique; wire numbers unique; harness tags unique.
2. `Wire.A`/`B` reference an existing device + port + pin of its part (or dynamic pin of splice/ground/inline).
3. `SymbolInstance.DeviceId` exists; deleting a device deletes its symbol instances and wires (one transaction).
4. `WireGraphic.WireId` exists; deleting a wire deletes its graphics.
5. A `PinAnchor` pin belongs to the symbol instance's device and is shown by that symbol.
6. `Device.ParentId` has no cycles.
7. `Segment` nodes exist in the same topology; `LengthMm > 0`.
8. `VariantExpr` parses and references defined option codes.

**Not invariants (DRC warnings instead):** unconnected pins, two wires on one pin, missing housing,
wire not in any harness, CSA vs fuse rating, terminal/seal compatibility.

## 6. Connection devices (no built-in parts)

ADR 0023 §3 (P6 c2): there are no built-in parts. These are devices with no part, made of built-in function blocks
(`Core.Model.ConnectionDevices` makes them):

| Device | Functions |
|---|---|
| Splice | `dcad/splice`, one per place drawn; points `1..n` on `P.k`; all of the device is one node |
| Ground point | `dcad/ground-point`, one per place drawn (usually one point each); all of the device is one node |
| Inline connector | `dcad/inline-connector`, one per mated cavity: point `1` on `M.n`, point `2` on `F.n`, linked `Short` |
| Temporary device | one `dcad/black-box` function `box` with points `1..n` on `P.n` |

## 7. Project-level collections

| Collection | Fields | Notes |
|---|---|---|
| `Locations` | `{Code, Name, HarnessId?}` | Pick-list for `Device.Location`. `HarnessId` is the assignment rule for connectors of devices in this location (replaces the former `LocationHarnessRules` setting) |
| `ColorTable` | `{Code, Name (per language), Rgb}` | Wire colors are codes from this table; two-color wires `BASE/STRIPE`. Unknown code → DRC `DATA003` |
| `SheetTemplates` | `{Id, Paper, Orientation, FrameGraphics, ZoneColumns, ZoneRows, TitleBlockFields}` | Defaults: ISO 5457 frame/zones, ISO 7200 title block; A4/A3/A2/A1 |
| `Revisions` | `{Rev, Date, Author, Description, ReleasedHarnessIds}` | **Release** command appends one and locks wire numbers |

## 8. Modeling patterns (how users draw common things)

| Situation | Model |
|---|---|
| Ground symbol at many places | One `dcad/ground-point` device (e.g. GP101) with **many symbol instances**, each showing a new dynamic pin |
| Splice | `dcad/splice` device; its harness connector has no housing and is placed on a `Splice` node |
| Ring terminal on a stud (battery, ground) | Port kind `Stud`; harness connector without housing; terminal kind `Ring` per cavity/pin |
| Relay in a fuse/relay box | Relay device with `ParentId` = box device; box ports carry the harness connectors |
| Same signal to many loads | Separate physical wires (or via a splice) — never implicit connections by name |

DRC `HARN003` (missing housing) ignores ports of kind `Stud`, `Solder`, `FlyingLead` and splice/ground parts.

## 9. ECU I/O, cables, networks, mechanics, extension data

### 9.1 ECU channels (ADR 0015, ADR 0023 §8)
A channel is a device function whose block (function type) has `io` - one of `DigitalIn, AnalogInVoltage,
AnalogInCurrent, AnalogInResistive, FrequencyIn, HighSideOut, LowSideOut, HalfBridgeOut, PwmOut, AnalogOut, SensorSupply,
SensorGround, PowerIn, GroundIn, Can, CanFd, Lin, Ethernet, Other`. A pin carries no I/O data.
- **Kind**: the device function's `Type` - the part function's block or one of its `Alternatives` (configurable channels,
  e.g. one pin usable as DI or AI). Invariant: any other type is rejected.
- **Name and limits**: the part function's `Name` (vendor channel name, e.g. `OUT_HS_03`) and `Values`
  (`maxCurrent`, `peakCurrent`, `pwmMaxFrequency`, `rangeMin`, `rangeMax`, in base units).
- **The I/O list**: the device function's `Signal`, `Load` (DeviceId), `Notes` and `Values.loadCurrent`; the load current
  defaults from the load part when not given. Edited with `SetFunction`.
- Read channels only through Core `DeviceIo` (`Of`, `At`, `HasChannels`; `DeviceChannel`).

### 9.2 (removed: `IoAssignment` - the I/O list is the device functions' own data, §9.1)

### 9.3 Cable (project entity)
| Field | Notes |
|---|---|
| `Id`, `Tag` (`W12` / `C1`), `CablePartId` | Part with category `Cable`: cores (id, color, CSA), shield, twisted pairs, outer diameter |
| `Cores` | core id → WireId (a core is an ordinary `Wire` with `CableId`/`CoreId`) |
| `ShieldTermination` | `{PinRef? A, PinRef? B}` |
| `HarnessId?`, `VariantExpr?` | |
Bundle diameter uses the cable outer diameter instead of individual cores.

### 9.4 BusNetwork (project entity, ADR 0015)
`{Id, Name (CAN1), Kind (Can, CanFd, Lin, Ethernet), BitrateKbps, DataBitrateKbps?, Members (list PinRef pairs, e.g. CAN_H/CAN_L per node), Terminations (list {DeviceId or built-in terminator, ResistanceOhm}), MaxStubLengthMm?}`.
Members are normally inferred from nets connected to `Can`/`Lin` channels and confirmed by the user.

### 9.5 MechanicalData (optional on Part)
`{WidthMm, HeightMm, DepthMm, Mounting (Din35, Screw, Panel, Clip, None), FrontView (list Primitive)?, MountingHoles?, CutoutShape?}`.

### 9.6 Extension data (ADR 0013)
Every entity has `Ext`: map `<pluginId>.<type>` → JSON value with `schemaVersion`. Unknown keys are preserved.
In the model the value is stored as compact JSON text. Entities with `Ext`: Device, HarnessConnector, Wire,
Cable, BusNetwork, Sheet, SymbolInstance, Harness, TopologyNode, Segment, Part. Plugin-owned collections:
`ProjectDocument.ExtFiles` (validated by `ExtensionKeys.IsValidFilePath`).
