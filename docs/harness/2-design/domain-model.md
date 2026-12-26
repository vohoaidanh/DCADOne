# Harness - domain model

Layer 2 of the harness design ([README](../README.md)). What the harness **stores**: the concepts, their data, and the rules
that always hold. What is **computed** from them (a wire's harness, runs, paths, lengths, bundles) is in
[derived-data.md](derived-data.md); the project files in [file-format.md](file-format.md); the list of changes to today's code
in [model-changes.md](model-changes.md). Words as in the [glossary](glossary.md). Status: **approved at G2, 2026-12-25** (D-H68). Changed 2026-12-26 (D-H87…D-H101).

## 1. Principles

1. **One model** (D-H04). Devices, pins and wires are the project's own (`docs/04-domain-model.md`); the harness adds data
   *to* them and a few things of its own. Nothing is copied, so nothing is synchronised.
2. **Stored only what a person decided.** A wire's harness, its path, its length, a segment's wire count are computed
   ([derived-data.md](derived-data.md)); a choice made by hand (a harness put on a wire, a route forced) is stored and wins.
3. **Every change is a command** (`IDocumentCommand`, one undo step) and every rule that must always hold is in
   `DocumentValidator` (project rule, ADR 0005). A harness rule that a user may break for a while (an unassigned wire, a
   cavity with no terminal) is shown while working (derived-data §12a), never an invariant.
4. **The project's rules hold**: device-centric connectivity (wires reference pins, never geometry, ADR 0001), devices with
   no part made of their functions (ADR 0023 §3), extension data kept (ADR 0013), format version 1 changed in place (CR-04).

## 2. The concepts at a glance

```
Project
├─ Harness W1 ── Topology? (nodes, segments with lengths, protections)        harnesses/<id>.json
│     └─ belongs to a cabinet? (a device)
├─ Device K3, X10, A30 …                                                        devices.json
│     ├─ Parts (main part first; a relay and its own socket = two parts, D-H14)
│     ├─ Parent = the cabinet it is put in (D-H11)
│     ├─ PlugIn = the slot of a holder it is plugged into (D-H23)
│     └─ HarnessEnds by port: the harness side of each port
│           ├─ housing / splice sleeve, harness (by hand), node on a topology
│           ├─ Cavities by pin: cavity number, terminal, seal (D-H15)
│           └─ Direct: terminals without a housing - rings in stacking order, push-ons, forks (HADR-0009)
├─ Wire 1023: A, B pins; colour, size, type; harness by hand; production data per end   wires.json
├─ Cable W10: cable part, cores → wires, shield ends, harness by hand             cables.json
└─ Locations: code, name; their order is the order along a harness's trunk        project.json
```

A harness holds no list of its wires or connectors: membership is computed from the ends (D-H29), so it can never be wrong.

## 3. Harness

| Field | Type | Today | Meaning |
|---|---|---|---|
| `Id` | HarnessId | yes | Stable id; names the file |
| `Tag` | string | yes | `W1`; unique among harnesses |
| `Name` | string | yes | `Chassis harness` |
| `PartNumber` | string? | yes | The harness's part number, printed on drawing and labels (D-H10) |
| `TopologyId` | TopologyId? | **required today** | **Optional**: null = a harness with no topology (D-H25); added or removed later |
| `CabinetId` | DeviceId? | new | The cabinet the harness belongs to (cabinet wiring, D-H25); drives step 3b (D-H34) |
| `Color` | string? | new | Colour code used by *Colour by harness* (HR-16); a default from a palette when empty |
| `VariantExpr` | string? | yes | Option expression; kept, not used by the harness in v1 (D-H67) |
| `Ext` | map | yes | Extension data (ADR 0013) |

A harness's **revision** comes after v1 (D-H52): then it is the `Rev` of the newest project revision row that lists it in
`ReleasedHarnessIds` (CR-48 / CR-52), and that row keeps its fingerprint. Nothing of it is stored in v1.

## 4. Topology

Kept as today (`Topology`, `TopologyNode`, `Segment`, `Protection`), one per harness, stored in the harness's file.

| Item | Fields (today) | Changes |
|---|---|---|
| Node | `Id, Name, Kind, Position, PartId?, Ext` | A node is where a harness branches or something ends: `Branch`, `Connector`, `Splice`, `Ground` and new **`Entry`** (where wires enter a cabinet: gland, grommet, D-H33) with new fields `CabinetId` and `InsideLengthMm?` (for every wire through it with none of its own, D-H90); a wire end is a device placed on a node like a splice (§8). `Grommet`, `Fixing` and `Label` go: what only sits on a bundle is a segment's item (below) |
| Segment | `Id, NodeA, NodeB, LengthMm, ToleranceMm?, Protections, Ext` | New `Bends` (list of points): where the drawn bundle bends between its nodes; drawing only, the length does not change. `LengthMm` is the real length, `Position`s are only the drawing (D-H05). New `IsDraft` (bool): the length is still the draft's, not typed. New `Items` (list `SegmentItem`): what sits on the bundle |
| Segment item (new) | `Id, Group (a product group of the library: clip, tie, grommet, label, …), PositionMm (from NodeA), PartId?, Text? (a label's own words), Ext` | A clip or a label does not cut the bundle, so it never adds a length to type (D-H65). A split of the segment gives each item to its half; joining two halves gives them back |
| Topology | `Id, Nodes, Segments` | New `Tables` (end → point): where a connector table sits on the topology drawing once moved by hand; empty = placed by dcad beside its connector. New `TableShown` (end → yes / no): only the ends that differ from the rule - connectors and the ends without a housing have a table, splices and glands none (D-H60, D-H80, D-H88). New `Measures`: list of `{ Id, A, B, LengthMm }`, distances taken on the machine between two ends or points (HR-136) |
| Harness | - | New `Display` (`HarnessDisplay { Hidden, Columns }`, D-H82): the names of what its drawing does not show and the columns that differ from the default, and `Sheets`, on how many sheets of its paper it is drawn (1); a name dcad does not know is kept. `ProjectSettings.HarnessDisplay`: the same for a harness with none of its own |
| Protection | `Kind, PartId?, Coverage?, StartOffsetMm?, EndOffsetMm?` | New `Id` and `Ext`: it is chosen, changed and taken off by itself. `Kind` becomes `Group`, a product group of the library (tape, conduit, sleeve, heat-shrink, what a company adds): the kinds are data (D-H97, ADR 0023). An empty offset is no longer 0 but the project's rule: 30 mm short of a connector or a ring, 0 elsewhere (D-H61) |

What sits on a node is stored on the thing that sits there (a harness end's `NodeId`, a ring terminal's `NodeId`), never
as a list on the node, so moving a connector is one field.

## 5. Harness ends (today `HarnessConnector`)

The harness side of one **port** of a device (`Device.HarnessConnectors`, keyed by port id). Today one is made for every
port of the device's parts; it will also be made for the ports of connection devices (splice, ground point, inline
connector, wire end), which have none today. The code keeps the name `HarnessConnector`; this design calls it
a **harness end**, because it also stands for a splice, a stud or a terminal block.

| Field | Type | Today | Meaning |
|---|---|---|---|
| `PortId` | string | yes | Identity = (device, port) |
| `Tag` | string | yes | `A10.X1` by default |
| `HousingPartId` | PartId? | yes | **The part the shop fits at this end**: a housing (connector), a splice sleeve (splice), none (stud, terminal block: their terminals are per cavity or ring) |
| `HarnessId` | HarnessId? | yes | Put **by hand**. Empty = computed ([derived-data.md §2](derived-data.md)). Always empty where wires land without a housing: such a port belongs to no harness (D-H29) |
| `NodeId` | NodeId? | yes | Where it lies on a topology. Placing a connector's end on a node of W1 also puts W1 in `HarnessId` (placing assigns, workflow §3); a splice or wire end takes the node only (its harness is computed) |
| `Cavities` | map pin → CavityAssignment | yes | Inside a housing only: `CavityId` (named like the pin, a number or a letter, D-H15), `TerminalPartId?`, `SealPartId?` |
| `Direct` | list DirectTerminal | new | Where there is no housing (§6) |
| `Ext` | map | yes | |

**Which ends take a harness**, by the port's kind (`PortKind`):

| Port kind | Example | Harness | Terminals |
|---|---|---|---|
| `Connector` | ECU X1, each half of an inline or bulkhead connector (D-H19) | by hand or proposed | per cavity, in the housing |
| `FlyingLead` | lamp E3's two bare leads | computed from its wires; the end holds the splice part that joins the leads to the harness's wires (D-H29) | the splice |
| splice, wire end (connection devices) | S1, DE1 | computed from their wires (D-H31), never by hand | the splice sleeve |
| `Stud`, ground point | battery +, GP1 | none (D-H29); its terminals have their wires' harness | rings (§6) |
| `Terminal` (new), `Blade`, `Solder` | terminal block XT2, the tabs of a relay or a switch, a soldered pin | none, as a stud | ferrule or fork, push-on, bare end (§6) |

Empty cavities of a sealed
housing take the housing's cavity plug; this is computed (BOM, chart), not stored (HR-54).

A **bulkhead connector** is a device whose part has two connector ports (inside, outside) and one function of type
`dcad/inline-connector` per pin pair; each port has its own harness end, so each side has its housing, harness and
chart (D-H19). An **inline connector** with no part (ADR 0023 §3) is the same with ports `M` and `F`.

## 6. Terminals without a housing

`DirectTerminal` ([HADR-0009](../adr/HADR-0009-terminals-without-a-housing.md)): one terminal that lands on the device itself. On a stud the list is the stack, first = against the stud.

| Field | Type | Meaning |
|---|---|---|
| `Id` | string | Stable within the end (`1`, `2`, …) |
| `Pin` | string | The pin of the port it lands on |
| `Wires` | list WireId | The wires crimped into it: one, or several of one harness (D-H30) |
| `TerminalPartId` | PartId? | Ring, push-on, fork, one-way connector, ferrule; its size against `ContactSize` (§10) |
| `NodeId` | NodeId? | Where it lies on its harness's topology; empty = where the other ends of that device lie on it (derived-data §7) |

Putting a device on a harness's drawing gives each of its wires of that harness a terminal at that node; a wire added later follows by itself. A terminal's harness is
that of its wires (they must agree: a check). A wire no terminal lists has one of its own, proposed. The limit of a stud is its part's `MaxTerminals` (§10) or, with no part,
the device's value `maxTerminals`.

## 7. Wires

`Wire` keeps its fields (`Number`, `A`, `B`, `CsaMm2`, `Color`, `WireTypePartId`, `HarnessId` by hand, `TwistGroup`,
`ShieldGroup`, `CableId` / `CoreId`, `MarkerText`, `VariantExpr`). New and
changed:

| Field | Type | Meaning |
|---|---|---|
| `EndA`, `EndB` | WireEndData? | Production data of one end: `StripLengthMm?` (else the terminal's), `AllowanceMm?` (else the project's), `InsideLengthMm?` (from a cabinet's entry node to this end, D-H33; empty = the entry's own, else not known: derived-data §9), `EntryNodeId?` (the gland it goes through, when the engineer put it there; else computed, derived-data §7, D-H64) |
| `ServiceLoopMm` | double? | Extra length (D-H10) |
| `OwnLengthMm` | double? | New: the length of a wire whose harness has **no** topology; may be empty ("measured on site", D-H11). Read in that case only |
| `LengthOverrideMm` | double? | Today's field: a cut length typed over the computed one, read only where the harness **has** a topology, always marked where it shows (D-H90) |
| `RouteViaSegments` | list | Today's field, kept in the file and not read in v1 (D-H90) |
| `TwistGroup` | string? | Today's field; a pair the shop twists, a note only (D-H36) |
| `Number` | string | Unique **among runs**: the pieces of one run share it (D-H37, HADR-0002) |

## 8. Connection devices the harness adds

Devices with no part made of built-in function blocks (`ConnectionDevices`, ADR 0023 §3), as splices and inline
connectors are today:

| Device | Function type | Points | Made by |
|---|---|---|---|
| Wire end (dead end) | `dcad/wire-end` (new) | one point `P.1` | *Spare wire* on a cavity; tag `DE1`, `DE2`… from the project's tag rule (D-H38, HADR-0003) |
| Inline connector | `dcad/inline-connector` | `M.n` ↔ `F.n` per cavity | *Insert inline connector* (HADR-0001); drawn on the schematic as a small inline mark (a built-in symbol) until a full connector symbol replaces it |
| Splice | `dcad/splice` | `P.1`…`P.n` | as today; on the harness its harness end holds the sleeve part and the node |

## 9. Cables

`Cable` keeps `Id, Tag, CablePartId, Cores (core → wire), HarnessId?` (by hand), `VariantExpr`, `Ext`. **`ShieldA` /
`ShieldB` go**: the shield (drain wire) is a core `SH` of the cable part and so a wire, with its terminal, ring and length;
grounded = its core ends on a pin or stud, free = on a wire end (D-H44).
New: `OwnLengthMm?` (a cable that runs alone in a harness with no topology: one length, D-H24) and `EndA`, `EndB`
(`CableEndData`): `SheathStripMm?` (sheath removed at that end, else the cable part's), `EntryNodeId?` (as on a wire) and `SheathEndNodeId?` (the node where
the sheath ends and the cores fan out to their own ends; empty = the node where all cores of that side meet). A cable split by an
inline connector becomes two cables, one per harness, with tags proposed as `W10.1`, `W10.2`; a shield that goes through
is split like any core, one that ends there is grounded or left free by where its `SH` core ends (D-H35, D-H44, HADR-0001).

## 10. Devices, cabinets, slots

| Field | Type | Today | Meaning |
|---|---|---|---|
| `Device.ParentId` | DeviceId? | yes | The **cabinet** a device is put in (D-H11, HR-30): from now on the field means "put in" (cabinet, box, enclosure); a cabinet is any device other devices are put in. A device's location and cabinet as used by the harness are computed ([derived-data.md §1](derived-data.md)) |
| `Device.PlugIn` | SlotRef? | new | `{ HolderId, SlotId }`: the slot of a holder this device is plugged into (D-H23, HADR-0004). A plugged device is in its holder's cabinet; it has no `ParentId` of its own |
| `Device.BuiltIn` | bool? | new | The shop builds it into the harness (a diode, a resistor, an inline fuse holder, D-H92); empty = what its product group says. Its ends lie in a bundle like a splice's |
| `Device.ContactSize` | string? | new | What wires land on at a device with no part: `M8`, `tab 6.3` (beside `Device.Connection`, CR-54) |

Library data the harness needs (`docs/04-domain-model.md` §2):

| Part data | Today | New |
|---|---|---|
| `PortDef.MatingPartIds` | yes | - (proposes the housing, HR-51) |
| `PortKind.Terminal` | - | Screw or spring terminals (terminal blocks): a wire with a ferrule, no housing, no harness |
| `PortDef.Side` | - | `Inside` / `Outside` for a bulkhead part's ports, so the outside half does not take the cabinet's harness |
| `PortDef.ContactSize`, `PortDef.MaxTerminals` | - | What a terminal lands on - thread, tab, screw - and how many a stud takes (D-H16, D-H88); not known is said |
| Second part of a relay = its socket | parts of a device exist | No new data: its port of kind `Connector` is the housing of the relay's port, cavities by pin name (D-H96) |
| `Part.Slots` | - | `SlotDef { Id, Pins (holder pins, in the order of the plugged device's pins), Accepts (product groups) }` |
| `ConnectorHousingData`, `TerminalData`, `SealData`, `CableData`, `WireTypeData` | yes | `CableData.TwistedPairs` stays (bought pairs); splice sleeve data `SpliceData { CsaMaxMm2, WiresMax }` (HR-92) |
| Protection, gland data | - | `ProtectionData { DiaMinMm, DiaMaxMm }`, its kind = its product group; a group under `harness/protection` or `harness/fixing` says how it is counted (length, tape, pieces) and `builtIn` for components; (conduit, sleeve, heat-shrink; tape has none), `GlandData { ClampMinMm, ClampMaxMm, Thread }` - to propose sizes (HR-44, HR-70) |
| Connector pin function | `dcad/terminal` (one point) | A connector part has one per pin, so each pin is drawn alone or in groups (D-H12); the library area checks the bundled connector parts |

## 11. The harness drawing

A harness with a topology has one page of kind `Formboard` naming it (`Sheet.HarnessId`, exists), made and deleted with it (D-H77). Its
plot frame is the paper and the title block (D-H71). What it shows is made from the data each time (topology, dimensions, tables); only
what somebody decided about a table is stored: a new list `Sheet.Placements` of `{ Report (the report's id, or `notes`), Shown, X?, Y?,
FromRight?, FromBottom?, Columns?, Ext }`, one entry a table at most, mm from the nearer sides of the drawing area. No entry: the bill of
materials and the notes are shown, other reports are not; no X and Y: dcad finds the place. Where the harness lies on the sheet is
computed. Notes are the page's existing texts. Pages for tables that have no room are made when printing. Details:
`3-areas/harness-drawing.md`.

## 12. Invariants (DocumentValidator)

Kept: harness tags unique; a harness's topology exists when it names one; a topology belongs to one harness; segment
nodes in the topology, `LengthMm > 0`; an end with a harness by hand lies on that harness's topology; references exist
(`*_MISSING` codes). New or changed:

| Code | Rule |
|---|---|
| `WIRE_NUMBER_DUPLICATE` (changed) | Two wires share a number only when they are pieces of one run (HADR-0002) |
| `HARNESS_CABINET_MISSING` | `CabinetId` names an existing device |
| `HARNESS_END_HARNESS_NOT_ALLOWED` | An end without a housing has no `HarnessId`; a splice end has none by hand |
| `DIRECT_WIRE_MISSING`, `DIRECT_WIRE_NOT_ON_PIN` | The wires of a direct terminal exist and end on its pin; a wire is in one of them only |
| `NODE_CABINET_MISSING` | An `Entry` node's cabinet exists |
| `SEGMENT_ITEM_OUTSIDE` | A segment item's `PositionMm` lies on its segment (0 … `LengthMm`); shortening a segment moves the item to its end |
| `WIRE_ENTRY_MISSING` | A wire's or cable's `EntryNodeId` names an `Entry` node of an existing topology |
| `DEVICE_SLOT_MISSING`, `SLOT_TAKEN` | `PlugIn` names a holder device and one of its part's slots; one device per slot |
| `WIRE_END_ONE_WIRE` | A wire end device has exactly one wire |
| `WIRE_CORE_HARNESS` | A core of a cable has no harness by hand: the cable's counts (derived-data §3 step 0) |
| `END_NODE_MISSING` (widened) | Any end's or direct terminal's `NodeId` names a node of an existing topology (whether it is the topology of its computed harness is a check) |

**Not invariants** (the user may leave them for a while): what is missing or does not fit - unassigned wire, wire or cable between
harnesses, end not placed, wire with no path, missing or unfitting housing, terminal, seal - is `HarnessNeeds` (derived-data §12a). Design
rules (too many rings, protection too small, the shop's weekly mistakes) are an add-on after v1 (D-H66).

## 13. What the pages keep that is not the model

Marked wires, the open harness, the tabs and the zoom are the page's state: not in the project, no undo step (D-H52). What a harness's
drawing shows and the columns of its tables are the harness's own and are stored (§4, D-H82). The datum of lengths is a rule, not
data: centre of a breakout, back of a housing, centre of a ring or splice (D-H61).
