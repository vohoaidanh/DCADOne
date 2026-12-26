# Harness - changes to today's code

Layer 2 of the harness design ([README](../README.md)). Every change that [domain-model.md](domain-model.md),
[derived-data.md](derived-data.md), [file-format.md](file-format.md) and [architecture.md](architecture.md) make to the code
as it is on 2026-12-23, numbered `MC-nn`; **Step** says where each is built ([plan.md](../plan.md)). "Today" was read from `src/` on that date.
Status: **approved at G2, 2026-12-25** (D-H68). Changed 2026-12-26 (D-H87…D-H101).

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

| Id | Change | From | Step |
|---|---|---|---|
| MC-01 | `Harness.TopologyId` optional; `CabinetId`, `Color`; validator: topology exists when named | HADR-0005 | [H0a](../steps/H0a.md) |
| MC-02 | `NodeKind.Entry` + `TopologyNode.CabinetId`, `InsideLengthMm`; `NODE_CABINET_MISSING`; `NodeKind.Grommet`, `Fixing`, `Label` go | D-H33, D-H65 | [H0a](../steps/H0a.md) |
| MC-02a | `Segment.Bends`, `IsDraft`, `Items` (`SegmentItem`); `SEGMENT_ITEM_OUTSIDE`; `SegmentEdits`: the one place that splits and joins segments, and shares and gathers their items, offsets and bends; `Protection.Id`, `Ext`; kinds of protections and items as product groups in place of `ProtectionKind`; `Topology.Measures` | D-H57, D-H61, D-H65, D-H85, D-H97 | [H0a](../steps/H0a.md) |
| MC-02c | What a harness shows: `Topology.Tables`, `TableShown`; `Harness.Display` (hidden, columns, sheets), `ProjectSettings.HarnessDisplay`; commands `SetHarnessDisplay`, `SameDisplayForAll` | D-H60, D-H80, D-H82 | [H0a](../steps/H0a.md) |
| MC-02b | `ProjectSettings.Harness` (length step, draft length, spare wire, the three numbers of D-H61). End allowance, bundle factor and segment tolerance exist already (`DefaultWireEndAllowanceMm` 30, `BundleFactor` 1.25, `DefaultSegmentToleranceMm` 10) ; the allowance of a new project becomes 50, a stored one stays | D-H74 | [H0c](../steps/H0c.md) |
| MC-03 | Harness ends for connection devices (splice, ground point, inline connector, wire end) | domain-model §5 | [H0b](../steps/H0b.md) |
| MC-04 | `DirectTerminal` and `HarnessConnector.Direct` (ends without a housing); their invariants; `DeleteWire`, `ReconnectWireEnd`, `DeleteDevice` and part changes keep them in step (a wire that leaves takes its place in the terminal along; an empty terminal goes); `Device.ContactSize` | HADR-0009 | [H3e](../steps/H3e.md) |
| MC-05 | `Wire.EndA` / `EndB` (`WireEndData`), `Wire.ServiceLoopMm`, `Wire.OwnLengthMm`; `Cable.OwnLengthMm`, `Cable.EndA` / `EndB` (`CableEndData`), both with `EntryNodeId` (`WIRE_ENTRY_MISSING`); `CableData.SheathStripMm` | domain-model §7, §9 | [H0b](../steps/H0b.md) |
| MC-06 | `WireRuns` (union-find over inline-connector functions, cached per snapshot); `WIRE_NUMBER_DUPLICATE` per run; `WIRE_RUN_NUMBER_MIXED` | HADR-0002 | [H1a](../steps/H1a.md) |
| MC-07 | `dcad/wire-end` function type; `ConnectionDevices.WireEnd`; `WIRE_END_ONE_WIRE` | HADR-0003 | [H3c](../steps/H3c.md) |
| MC-08 | `Device.PlugIn` (`SlotRef`); `Part.Slots` (`SlotDef`); `DEVICE_SLOT_MISSING`, `SLOT_TAKEN`; `HarnessEnds.RealEnd` through slots | HADR-0004 | [H3c](../steps/H3c.md) |
| MC-08a | `HarnessEnds.RealEnd(wire, end)`: the one question where a wire really ends. The pin as drawn at first; MC-08 answers through slots. Everything of the harness asks it from the start (derived-data §6) | review 2026-12-26 | [H0b](../steps/H0b.md) |
| MC-09 | `PortKind.Terminal`; `PortDef.Side`, `MaxTerminals`, `ContactSize`; `SpliceData` | domain-model §5, §10 | [H0b](../steps/H0b.md) |
| MC-10 | Device cabinet and location as used by the harness (`DeviceCabinets`) | derived-data §1 | [H0c](../steps/H0c.md) |
| MC-11 | `WIRE_CORE_HARNESS`; `HARNESS_END_HARNESS_NOT_ALLOWED`; `END_NODE_MISSING` widened; placing an end on a node assigns it | domain-model §5, §12 | [H0c](../steps/H0c.md) |
| MC-12 | `Sheet.Placements` (`SheetTable`) of the harness's page; `AddTopology` makes that page and `RemoveTopology` / `DeleteHarness` ask about it; `SetSheetTable` (on, off, place, columns); `ProtectionData`, `GlandData` in parts | domain-model §10, §11, D-H77 | [H0b](../steps/H0b.md) stored; [H8b](../steps/H8b.md) sheet tables |
| MC-14 | Shield as core `SH`: `CableCoreDef` kind shield; `Cable.ShieldA` / `ShieldB` removed (Core, IO, schema; 15 code lines today) | D-H44 | [H0b](../steps/H0b.md) |
| MC-13 (after v1, D-H52) | `Revision.HarnessFingerprints`; IO `ProjectFingerprint.OfHarness`; `RELEASE` lists harnesses | domain-model §3, outputs OU-03 | - |

**Core - commands** (each one transaction, test-first)

| Id | Change | From | Step |
|---|---|---|---|
| MC-20 | `UpdateHarness` (tag, name, part number, cabinet, colour); `AddTopology` / `RemoveTopology` (keep lengths) | HR-01, HR-02 | [H2a](../steps/H2a.md) |
| MC-21 | `InsertInlineConnector` (wires and cables, several at once, halves assigned) / `RemoveInlineConnector` (join with chosen values); *Delete* on an inline connector joins | HADR-0001 | [H1b](../steps/H1b.md) |
| MC-22 | `SetWireHarness`, `SetCableHarness`, `AssignEnds` (many ends at once) | HR-11, HR-13 | [H2d](../steps/H2d.md) |
| MC-23 | `SplitHarness` / `MergeHarnesses` (a stud on both becomes one node); `CutHarness` at a place on a segment: wires into runs, the far side to a new harness or a service break, one step | HR-05, HR-137, HR-153 | [H2g](../steps/H2g.md) |
| MC-24 | `SetRunNumber`, `LockRun`; runs stop at branches (D-H42); `RenumberWires` numbers runs; `ReconnectWireEnd` renumbers a piece that leaves its run; paste numbers runs | HADR-0002 | [H1a](../steps/H1a.md) |
| MC-25 | `AddSpareWire` (wire + wire end) | HADR-0003 | [H3c](../steps/H3c.md) |
| MC-26 | `PlugInto` (one, a run), `Unplug` | HADR-0004 | [H3c](../steps/H3c.md) |
| MC-27 | Edits of terminals without a housing: `ShareTerminal`, `OwnTerminal`, `MoveTerminal`, `SetDirectTerminal` (many at once), `SetContactSize` | HADR-0009 | [H3e](../steps/H3e.md) |
| MC-28 | Cavity edits: `SetHousing`, `SetCavity` (number, terminal, seal), `AutoFillCavities`, `BridgeCavities` | HR-50…HR-55 | [H3a](../steps/H3a.md) |
| MC-29 | Topology edits: `SplitSegment`, `AddProtection` / `UpdateProtection` / `RemoveProtection`, `PlaceOnNode` for splices, rings, wire ends; `DraftTopology`; `SetSegmentLength` for many, `AcceptLengths`; `MoveBranch` (a node with what hangs beyond it), `TurnBranch`, `Tidy`; `DeleteNode` joins its two segments (`SegmentEdits`) and is refused at three, `DeleteSegment` takes no other, taking an end off leaves its node (D-H85); `PutOnSegment` / `SlideOnHarness` / `TakeOffSegment` for items, `SlideSplice` (the total length stays) | HR-60…HR-71, HR-140, HR-150, HR-157…HR-159 | [H2a](../steps/H2a.md) draft; [H2c](../steps/H2c.md) edits; [H2f](../steps/H2f.md) lengths; [H5](../steps/H5.md) protection, items |
| MC-29a | `BranchAt` (a wire's end to another point of its signal, through free cavities, dropping the pieces it no longer needs), `SpliceBefore`, `RemoveSplice` (two wires into one); each redraws its wires on their pages in the same step; the effect of a choice is worked out in Engine without changing the document | HR-144…HR-146, D-H53 | [H3b](../steps/H3b.md) |
| MC-29b | `PutThroughEntry` (wires and cables through a gland of the harness), `AddEntry` | HR-36, D-H64 | [H2e](../steps/H2e.md) |
| MC-30 | `PutInCabinet` (many devices), `PutInCable` / `TakeOutOfCable` | HR-30, HR-41 | [P2](../steps/P2.md) cabinets; [H4](../steps/H4.md) cables |
| MC-31 | Paste (`SheetClipboard`) clears on the copies: ends' harness by hand and node, rings, `PlugIn`, `RouteViaSegments`, `InsideLengthMm`; keeps housings, terminals, seals | review 2026-12-24 B3 | [H2d](../steps/H2d.md) |
| MC-32 | Deletes keep references whole: `DeleteHarness` asks to delete its harness drawing pages (today it leaves them: `SHEET_HARNESS_MISSING`, an existing fault) and keeps revision rows as history; `DeleteDevice` of a cabinet clears `Harness.CabinetId` and entry nodes' cabinet; of a holder unplugs its devices; it says how many | review 2026-12-24 A3, A4 | [H0c](../steps/H0c.md) |

**Engine**

| Id | Change | From | Step |
|---|---|---|---|
| MC-40 | `Harness.HarnessAssignment` in `DerivedModel` | derived-data §2…§4 | [H2a](../steps/H2a.md) |
| MC-41 | `Harness.HarnessRoutes`: nodes of ends, paths, lengths, bundles | derived-data §7…§10 | [H2a](../steps/H2a.md) |
| MC-41a | `Harness.HarnessNeeds` and `Harness.Placing` | derived-data §12a, §12b | [H2f](../steps/H2f.md) |
| MC-41b | Quick start: whole harnesses from the schematic, one group per connected part beyond a cabinet's wall, cut at inline connectors, then every group left (derived-data §12c) | HR-130, D-H49, D-H64, D-H91 | [H2a](../steps/H2a.md) |
| MC-42 | Proposals: housing, terminal, seal (by the insulation's diameter), protection size, gland size | derived-data §11, HR-44, HR-70 | [H3a](../steps/H3a.md) housing, terminal, seal; [H4](../steps/H4.md) gland; [H5](../steps/H5.md) protection |
| MC-43 | Net builder: plugged pins join their slot pins; wire ends join nothing | HADR-0003, HADR-0004 | [H3c](../steps/H3c.md) |
| MC-44 | Reports (each also a table on the sheet, D-H77): connector chart, cut list (+ CSV), splice list, test table per harness and system test table, cable and core tables, stud table, wire list, BOM per harness, markers and labels, overview, slot overview | HR-101…HR-109 | [H8a](../steps/H8a.md) bill of materials, cut list; [H8d](../steps/H8d.md) the others |

**Other projects**

| Id | Change | From | Step |
|---|---|---|---|
| MC-50 (after v1, D-H66) | An add-on with the design rules of HR-92; v1 only proves with a test rule that it reads `HarnessRoutes` and `HarnessNeeds` from `DrcContext.Derived` | HADR-0007 | - |
| MC-53b | The Harness module's commands and `HarnessLayout` (data: ribbon, bar, tray, small bars, context menus, keys, by command id); one renderer per surface, all over the shell's command registry; tests: every id exists, every command is in one tab, no button outside the layout | D-H81, D-H84 | [H2a](../steps/H2a.md) |
| MC-51 | `Dcad.Canvas` `Rendering/Harness` painters: topology, connector tables and their placing, marked wires and their router, a housing's face, terminals by kind, a bundle's section; `SheetLayout` (pure: tables and harness on a sheet, none on another) and the sheet's tables; the plot frame is drawn by the existing `Rendering/Frames` | architecture §1, LB-07 | [H2b](../steps/H2b.md) topology, tables and tails at the ends, plain sheet; [H8a](../steps/H8a.md) several sheets; [H3a](../steps/H3a.md) faces of parts; [H8b](../steps/H8b.md) tables on the sheet; [H8c](../steps/H8c.md) marked wires, overview |
| MC-52 | `Dcad.Sdk.Harness.HarnessView` + a test add-on | HADR-0007, HR-124 | [H2b](../steps/H2b.md) the view and its test add-on; [H9a](../steps/H9a.md) complete |
| MC-52a | Sdk `Harness`: `IHarnessTool`, `IPartPicture`, `IConnectorTableColumn` | HADR-0008 | [H2b](../steps/H2b.md) column; [H2c](../steps/H2c.md) tool; [H3a](../steps/H3a.md) picture |
| MC-53 | `Dcad.Modules.Harness`: the Studio, the overview, the page *Tables*, the prints window (OU-00) | architecture §2 | [H2a](../steps/H2a.md) workspace, left panel; [H2b](../steps/H2b.md) drawing page; [H8d](../steps/H8d.md) page *Tables*; [H8b](../steps/H8b.md) prints window; [H8c](../steps/H8c.md) overview |
| MC-53a | Shell: the Properties window can stay open beside the drawing (*in place*), over the same contributions; a CR of `docs/ui/decisions.md` before it is built | HADR-0008 §2 | [P5](../steps/P5.md) |
| MC-54 | Schematic module: *Colour by harness*, inline mark symbol, plugged device texts, commands of the harness in its menus | HR-16, HR-24, HR-32 | [H1b](../steps/H1b.md) inline mark; [H2d](../steps/H2d.md) colour by harness; [H3c](../steps/H3c.md) plugged devices |
| MC-55 | IO: mappers, DTOs and `schemas/v1` for every new field | file-format | every step |
| MC-56 | Library: bulkhead, stud, holder and splice sleeve parts with the new data; connector parts with one `dcad/terminal` per pin; an inline mark symbol; plot frames A1 and A0 landscape (HD-09) | domain-model §10 | [P6](../steps/P6.md) connector families; [H1b](../steps/H1b.md) inline mark symbol; [H2b](../steps/H2b.md) plot frames A1, A0; [H2e](../steps/H2e.md) bulkhead parts; [H3e](../steps/H3e.md) ring, push-on, fork parts; [H3b](../steps/H3b.md) splice sleeve parts, built-in components; [H3c](../steps/H3c.md) holder parts; [H5](../steps/H5.md) protections, glands |
| MC-57 | Docs: the superseded sources have their first line since 2026-12-26; `docs/04-domain-model.md` §5 item 1 points to HADR-0002 | README | [H0c](../steps/H0c.md) |
| MC-59 | Edits on the schematic take harness data along: `JoinSymbolToDevice`, `SymbolMove`, `ChangeDevicePart` move the cavity, terminal and place of a pin with it; refused only when two land in one cavity (today `JOIN_HARNESS_DATA`, `CHANGE_PART_SPLIT_HARNESS` refuse always) | D-H96 | [H0c](../steps/H0c.md) |
| MC-61 | `Placing.Layout` (derived-data §12d), one for `DraftTopology`, *Add all* and `Tidy`; `ShareRows` over several sheets | D-H91 | [H2b](../steps/H2b.md) layout; [H8a](../steps/H8a.md) several sheets |
| MC-62 | Shell: the open workspace decides ribbon tabs, left panel, keys and command scopes; the button in the title bar (SH-04, SH-24); a CR of `docs/ui/decisions.md` first | D-H94 | [P7](../steps/P7.md) |
| MC-63 | `Dcad.Sdk.Avalonia`: canvas host, table page, settings form, taken out of the Schematic module, which then uses them; an architecture test that no module has its own | D-H94, CR-49 item 1 | [P4](../steps/P4.md) |
| MC-64 | Library: part sections for housings (ways, names, sealed, terminals, plug), terminals, seals, plugs, cables (cores); the same columns in the CSV; `RememberMating` writes a chosen housing to the part in the user's library | D-H95 | [P8](../steps/P8.md) |
| MC-65 | `Device.BuiltIn`, `builtIn` of a product group; its place in a bundle, its rows in the bill of materials | D-H92 | [H3b](../steps/H3b.md) |
| MC-66 | `ReportBuilder` a list an add-on adds to (`IReportContribution`), dcad's own registered the same way (CR-49 item 2) | D-H98 | [H8a](../steps/H8a.md) |
| MC-67 | Add-ons from a folder: `plugin.json`, one load context each, Settings ▸ Add-ons | D-H98, ADR 0007 | [H9a](../steps/H9a.md) |
| MC-68 | `defaults.json` and `tables/<id>.json` of a library; new projects and reports read them; today's `NewProjectDefaults` of the machine are taken over once | D-H99 | [H9c](../steps/H9c.md) |
| MC-69 | `HarnessEnds` for a device whose second part is its socket: the socket's cavities by the relay's pin names | D-H96 | [H3c](../steps/H3c.md) |

## 3. Order constraints

`check-docs.mjs` holds the plan to these.

| Before | After | Why |
|---|---|---|
| MC-06 | MC-21 | inserting a connector needs the number rule |
| MC-03 | MC-21, MC-25 | ends of connection devices |
| MC-01, MC-10 | MC-40 | the cabinet steps of the assignment |
| MC-08a | MC-40, MC-41 | who asks where a wire ends asks one function from the start |
| MC-08 | MC-43 | slots before their nets |
| MC-40 | MC-41, MC-54 | the harness of a wire before its path and its colour |
| MC-02a | MC-29, MC-51 | segments before they are edited and drawn |
| MC-41 | MC-41a | paths before what is missing |
| MC-62 | MC-53 | the shell shows a second workspace before there is one |
| MC-63 | MC-53 | the kit before the module that uses it |
| MC-61 | MC-51 | where things stand before they are drawn |
| MC-53a | MC-53 | the window that stays open before the Studio's windows |

MC-54: its inline mark comes before MC-40 (it needs no assignment); the order holds for *Colour by harness*. MC-55 goes with each model change in the same
commit: format and golden files never lag the model.
