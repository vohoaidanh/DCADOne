# Harness - changes to today's code

Layer 2 of the harness design ([README](../README.md)). Every change that [domain-model.md](domain-model.md),
[derived-data.md](derived-data.md), [file-format.md](file-format.md) and [architecture.md](architecture.md) make to the code
as it is on 2026-12-23, numbered `MC-nn` so that `plan.md` can order them. "Today" was read from `src/` on that date.
Status: **approved at G2, 2026-12-25** (D-H68).

## 1. What exists today

| Piece | Where | State |
|---|---|---|
| `Harness`, `Topology`, `TopologyNode`, `Segment`, `Protection`, `NodeKind` | Core `Model/` | Complete for a harness with a topology; topology required |
| `HarnessConnector` (per port), `CavityAssignment` | Core `Model/` | Made for every port of a device's parts (`DocumentEdits.SyncHarnessConnectors`); kept through part changes |
| `Wire.HarnessId`, `TwistGroup`, `ShieldGroup`, `CableId` / `CoreId`, `RouteViaSegments`, `LengthOverrideMm`, `MarkerText`, `VariantExpr` | Core `Wire` | Stored; `TWIST` and `SHIELD` set the groups from the schematic; paste keeps them |
| `Cable` with cores, shield ends, harness | Core `Cable` | Stored; no UI beyond the schematic marks |
| `DefaultWireEndAllowanceMm`, `BundleFactor`, `DefaultSegmentToleranceMm` | Core `ProjectSettings` | Stored; nothing reads them yet |
| `Location.HarnessId` | Core `Location` | Stored; no screen edits it yet (the Locations dialog of CR-23 shows code and name) |
| `Revision.ReleasedHarnessIds` | Core `Revision` | Stored |
| `SheetKind.Formboard`, `Sheet.HarnessId` | Core `Sheet` | Stored; nothing draws it |
| Commands | Core `Commands/Harnesses` | `AddHarness`, `DeleteHarness`, `AssignConnectorToHarness`, `AddNode`, `DeleteNode`, `MoveNode`, `AddSegment`, `DeleteSegment`, `SetSegmentLength`, `PlaceConnectorOnNode` |
| Connection devices | Core `ConnectionDevices` | Splice, ground point, inline connector (`M` / `F`); no harness end made for them |
| Library data | Core `Library/` | Housings (cavities, mating, sealed, plug, view side), terminals (kinds, size ranges, stud size), seals, wire types, cables (cores, shield, outer diameter, bought twisted pairs), `PortDef.MatingPartIds`, `dcad/terminal` |
| Files | IO `HarnessMapper`, DTOs, `schemas/v1/harness.schema.json` | Harness + topology per file |
| Engine, DRC, module, Sdk | - | Nothing harness-specific (no `HARN` / `PHYS` rule, no routing) |

## 2. Changes

**Core - model and invariants**

| Id | Change | From |
|---|---|---|
| MC-01 | `Harness.TopologyId` optional; `CabinetId`, `Color`; validator: topology exists when named | HADR-0005 |
| MC-02 | `NodeKind.Entry` + `TopologyNode.CabinetId`; `NODE_CABINET_MISSING`; `NodeKind.Grommet`, `Fixing`, `Label` go | D-H33, D-H65 |
| MC-02a | `Segment.Bends`, `IsDraft`, `Items` (`SegmentItem`); `Topology.Tables`, `HiddenTables`; `SEGMENT_ITEM_OUTSIDE`; splitting and joining a segment shares and gathers items, offsets and bends (one place: `SegmentEdits`) | D-H57, D-H60, D-H61, D-H65 |
| MC-02b | `ProjectSettings.Harness` (length step, draft length, spare wire, the three numbers of D-H61, table columns). End allowance, bundle factor and segment tolerance exist already (`DefaultWireEndAllowanceMm` 30, `BundleFactor` 1.25, `DefaultSegmentToleranceMm` 10) ; the allowance of a new project becomes 50, a stored one stays | D-H74 |
| MC-03 | Harness ends for connection devices (splice, ground point, inline connector, wire end) | domain-model §5 |
| MC-04 | `RingTerminal` and `HarnessConnector.Rings`; ring invariants; `DeleteWire`, `ReconnectWireEnd`, `DeleteDevice` and part changes keep rings in step (a wire that leaves a stud leaves its ring; an empty ring goes) | HADR-0006 |
| MC-05 | `Wire.EndA` / `EndB` (`WireEndData`), `Wire.ServiceLoopMm`; `Cable.LengthOverrideMm`, `Cable.EndA` / `EndB` (`CableEndData`), both with `EntryNodeId` (`WIRE_ENTRY_MISSING`); `CableData.SheathStripMm` | domain-model §7, §9 |
| MC-06 | `WireRuns` (union-find over inline-connector functions, cached per snapshot); `WIRE_NUMBER_DUPLICATE` per run; `WIRE_RUN_NUMBER_MIXED` | HADR-0002 |
| MC-07 | `dcad/wire-end` function type; `ConnectionDevices.WireEnd`; `WIRE_END_ONE_WIRE` | HADR-0003 |
| MC-08 | `Device.PlugIn` (`SlotRef`); `Part.Slots` (`SlotDef`); `DEVICE_SLOT_MISSING`, `SLOT_TAKEN`; `HarnessEnds.RealEnd` | HADR-0004 |
| MC-09 | `PortKind.Terminal`; `PortDef.Side`, `MaxRings`, `StudSize`; `SpliceData` | domain-model §5, §10 |
| MC-10 | Device cabinet and location as used by the harness (`DeviceCabinets`) | derived-data §1 |
| MC-11 | `WIRE_CORE_HARNESS`; `HARNESS_END_HARNESS_NOT_ALLOWED`; `END_NODE_MISSING` widened; placing an end on a node assigns it | domain-model §5, §12 |
| MC-12 | `Sheet.Placements` (`SheetTable`) of the harness's page; `AddTopology` makes that page and `RemoveTopology` / `DeleteHarness` ask about it; `SetSheetTable` (on, off, place, columns); `ProtectionData`, `GlandData` in parts | domain-model §10, §11, D-H77 |
| MC-14 | Shield as core `SH`: `CableCoreDef` kind shield; `Cable.ShieldA` / `ShieldB` removed (Core, IO, schema; 15 code lines today) | D-H44 |
| MC-13 (after v1, D-H52) | `Revision.HarnessFingerprints`; IO `ProjectFingerprint.OfHarness`; `RELEASE` lists harnesses | domain-model §3, outputs OU-03 |

**Core - commands** (each one transaction, test-first)

| Id | Change | From |
|---|---|---|
| MC-20 | `UpdateHarness` (tag, name, part number, cabinet, colour); `AddTopology` / `RemoveTopology` (keep lengths) | HR-01, HR-02 |
| MC-21 | `InsertInlineConnector` (wires and cables, several at once, halves assigned) / `RemoveInlineConnector` (join with chosen values); *Delete* on an inline connector joins | HADR-0001 |
| MC-22 | `SetWireHarness`, `SetCableHarness`, `AssignEnds` (many ends at once) | HR-10…HR-13 |
| MC-23 | `SplitHarness` / `MergeHarnesses` (a stud on both becomes one node); `CutHarness` at a place on a segment: wires into runs, the far side to a new harness or a service break, one step | HR-05, HR-137, HR-153 |
| MC-24 | `SetRunNumber`, `LockRun`; runs stop at branches (D-H42); `RenumberWires` numbers runs; `ReconnectWireEnd` renumbers a piece that leaves its run; paste numbers runs | HADR-0002 |
| MC-25 | `AddSpareWire` (wire + wire end) | HADR-0003 |
| MC-26 | `PlugInto` (one, a run), `Unplug` | HADR-0004 |
| MC-27 | Ring edits: `ShareRing`, `OwnRing`, `MoveRing`, `SetRingTerminal` | HADR-0006 |
| MC-28 | Cavity edits: `SetHousing`, `SetCavity` (number, terminal, seal), `AutoFillCavities`, `BridgeCavities` | HR-50…HR-55 |
| MC-29 | Topology edits: `SplitSegment`, `SetRouteVia`, `AddProtection` / `UpdateProtection` / `RemoveProtection`, `PlaceOnNode` for splices, rings, wire ends; `DraftTopology`; `MoveBranch` (a node with what hangs beyond it), `TurnBranch`, `Tidy`; `PutOnSegment` / `SlideOnHarness` / `TakeOffSegment` for items, `SlideSplice` (the total length stays) | HR-60…HR-71, HR-140, HR-150, HR-157…HR-159 |
| MC-29a | `BranchAt` (a wire's end to another point of its signal, through free cavities, dropping the pieces it no longer needs), `SpliceBefore`, `RemoveSplice` (two wires into one); each redraws its wires on their pages in the same step; the effect of a choice is worked out in Engine without changing the document | HR-144…HR-146, D-H53 |
| MC-29b | `PutThroughEntry` (wires and cables through a gland of the harness), `AddEntry` | HR-36, D-H64 |
| MC-30 | `PutInCabinet` (many devices), `PutInCable` / `TakeOutOfCable` | HR-30, HR-41 |
| MC-31 | Paste (`SheetClipboard`) clears on the copies: ends' harness by hand and node, rings, `PlugIn`, `RouteViaSegments`, `InsideLengthMm`; keeps housings, terminals, seals | review 2026-12-24 B3 |
| MC-32 | Deletes keep references whole: `DeleteHarness` asks to delete its harness drawing pages (today it leaves them: `SHEET_HARNESS_MISSING`, an existing fault) and keeps revision rows as history; `DeleteDevice` of a cabinet clears `Harness.CabinetId` and entry nodes' cabinet; of a holder unplugs its devices; it says how many | review 2026-12-24 A3, A4 |

**Engine**

| Id | Change | From |
|---|---|---|
| MC-40 | `Harness.HarnessAssignment` in `DerivedModel` | derived-data §2…§4 |
| MC-41 | `Harness.HarnessRoutes`: nodes of ends, paths, lengths, bundles | derived-data §7…§10 |
| MC-41a | `Harness.HarnessNeeds` and `Harness.Placing` | derived-data §12a, §12b |
| MC-41b | Quick start: whole harnesses from the schematic, one group per connected part beyond a cabinet's wall, cut at inline connectors | HR-130, D-H49, D-H64 |
| MC-42 | Proposals: housing, terminal, seal (by the insulation's diameter), protection size, gland size | derived-data §11, HR-44, HR-70 |
| MC-43 | Net builder: plugged pins join their slot pins; wire ends join nothing | HADR-0003, HADR-0004 |
| MC-44 | Reports (each also a table on the sheet, D-H77): connector chart, cut list (+ CSV), splice list, test table per harness and system test table, cable and core tables, stud table, wire list, BOM per harness, markers and labels, overview, slot overview | HR-101…HR-109 |

**Other projects**

| Id | Change | From |
|---|---|---|
| MC-50 (after v1, D-H66) | An add-on with the design rules of HR-92; v1 only proves with a test rule that it reads `HarnessRoutes` and `HarnessNeeds` from `DrcContext.Derived` | HADR-0007 |
| MC-51 | `Dcad.Canvas` `Rendering/Harness` painters: topology, connector tables and their placing, marked wires and their router, a housing's face, terminals by kind, a bundle's section; `SheetLayout` (pure: tables and harness on a sheet, none on another) and the sheet's tables; the plot frame is drawn by the existing `Rendering/Frames` | architecture §1, LB-07 |
| MC-52 | `Dcad.Sdk.Harness.HarnessView` + a test add-on | HADR-0007, HR-124 |
| MC-52a | Sdk `Harness`: `IHarnessTool`, `IPartPicture`, `IConnectorTableColumn` | HADR-0008 |
| MC-53 | `Dcad.Modules.Harness`: the Studio, the overview, the tables, the prints window (OU-00) | architecture §2 |
| MC-53a | Shell: the Properties window can stay open beside the drawing (*in place*), over the same contributions; a CR of `docs/ui/decisions.md` before it is built | HADR-0008 §2 |
| MC-54 | Schematic module: *Colour by harness*, inline mark symbol, plugged device texts, commands of the harness in its menus | HR-16, HR-24, HR-32 |
| MC-55 | IO: mappers, DTOs and `schemas/v1` for every new field | file-format |
| MC-56 | Library: bulkhead, stud, holder and splice sleeve parts with the new data; connector parts with one `dcad/terminal` per pin; an inline mark symbol; plot frames A1 and A0 landscape (HD-09) | domain-model §10 |
| MC-57 | Docs: the superseded sources get their first line; `docs/04-domain-model.md` §5 item 1 points to HADR-0002 | README |

## 3. Order constraints

- MC-06 before MC-21 (inserting needs the number rule); MC-03 before MC-21, MC-25 (ends of connection devices).
- MC-01, MC-10 before MC-40 (cabinet steps); MC-40 before MC-41, MC-54.
- MC-08 before MC-43, then MC-40 (real ends).
- MC-02a before MC-29 and MC-51; MC-41 before MC-41a; MC-53a before the Studio's windows (MC-53).
- MC-55 goes with each model change in the same commit (format and golden files never lag the model).
