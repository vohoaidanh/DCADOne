# 06 — Connectivity & Harness Engine

> **Its harness parts are replaced by [docs/harness](harness/README.md) (2026-12-26, D-H03, D-H100):** assignment by location, routing with forced routes and the harness algorithms
> here are not to be built. What it says of connectivity and nets holds.

All algorithms live in `Dcad.Engine`, operate on an immutable `ProjectDocument` snapshot,
and are deterministic (same input → same output, including ordering).

Sections 1-4 are implemented (M3): `Dcad.Engine.Connectivity.NetBuilder`, `Dcad.Engine.DerivedModel`,
`Dcad.Engine.Numbering.WireNumberer` (applied via `Dcad.Core.Commands.Wires.RenumberWires`) and
`Dcad.Engine.CrossReferences.CrossReferenceBuilder`. The DRC framework (section 8) is
`Dcad.Sdk.Drc.IDrcRule`/`DrcRunner`/`DrcIssue`; the basic rules are `Dcad.Plugins.DrcBasic`. Sections
5-7 (routing, bundle diameter, reports) and `HARN`/`PHYS` rules are M7.

## 1. Net building

Input: devices, parts, wires, active configuration (optional).

1. Collect connection points: every `PinRef` of every device (including dynamic pins).
2. Union-find:
   - union(`wire.A`, `wire.B`) for each wire present in the configuration;
   - union(a, b) for each part `InternalLink` with `Kind = Short` (splices, ground points, inline connectors, multi-pin grounds).
3. Each set with ≥ 1 wire is a `Net`. Net id = hash of the sorted member keys (stable across runs).
4. Signal name resolution (first match wins): explicit `wire.SignalName` (conflicts → DRC issue),
   `SignalLabel` attached to a member, pin name of a `Power`/`Ground` pin, else `N{n}`.

Complexity O(P α(P)); must handle 50k pins in < 20 ms.

## 2. Wire numbering

- Schemes: `Sequential` (start, prefix), `PerSheet` (`{sheet}{nn}`), `BySignal` (`{signal}-{n}`).
- Renumber only wires with `NumberLocked = false`, ordered by (sheet number, position of first
  graphic left→right, top→bottom), then by id for wires without graphics.
- Numbering is an explicit, undoable command — never automatic on every edit.

## 3. Cross-references

- Device with symbols on several sheets → each symbol shows the others' `sheet.zone`
  (zone = column number + row letter from the sheet zone grid).
- Relay-style devices: coil symbol lists contact locations, contacts list coil location
  (determined by which pins each `SymbolInstance` shows + `InternalLink.Kind`).
- Off-sheet wire ends show target `sheet.zone`.

## 4. Harness assignment

For each wire, resolve each end to a **harness connector** (`HarnessConnector` of the end's
device port). Harness of a connector: explicit `HarnessId` → else
`Locations[device.Location].HarnessId` → else unassigned.

Wire harness:
1. `wire.HarnessId` set → use it.
2. Both ends' connectors in the same harness H → H.
3. One end assigned, other unassigned → that harness (warning: other connector unassigned).
4. Ends in different harnesses → `CrossHarness` + DRC issue + **suggested fix**
   "Insert inline connector between H1 and H2".
5. Neither assigned → `Unassigned`.

### Insert inline connector (command)
Given a cross-harness wire W (A in H1, B in H2) and an inline device X (existing or new,
`dcad/inline-connector`):
1. Allocate the next free pin index i on X (or user-chosen).
2. Replace W by W' (A → X.M.i) and W'' (X.F.i → B); copy attributes; numbers `W.Number` + `a`/`b`
   (configurable). W's graphics move to W'; the inline symbol is shown only if the user wants it.
3. X.M connector → H1, X.F connector → H2.
One transaction, fully undoable. "Merge harnesses" performs the inverse.

## 5. Routing and lengths

Per harness topology (graph: nodes, segments with `LengthMm`):
1. Each harness connector needs a `NodeId`; otherwise its wires are `Unrouted` (DRC).
2. Path = `RouteViaSegments` if given and connected, else Dijkstra shortest path by length
   (ties broken by segment id for determinism).
3. Wire length = Σ segment lengths + end allowance at each end (`DefaultWireEndAllowanceMm`),
   or `LengthOverrideMm`.
4. Cut lengths rounded **up** to a configurable step (default 5 mm).

## 6. Bundle diameter

Per segment: `D = BundleFactor × sqrt(Σ dᵢ²)`, `dᵢ` = outer diameter of wire i
(from `WireTypePartId`, else a default table by CSA). Report D and wire count per segment.

## 7. Reports (Engine produces rows; plugins render to Excel/PDF/CSV)

| Report | Row |
|---|---|
| Wire list (from-to) | Number, signal, CSA, color, type, from (tag.port.pin / cavity), to, harness, length, terminals |
| Connector table | Per harness connector: cavity → wire number, CSA, color, terminal, seal, far-end tag.pin |
| BOM (per harness) | Housings, terminals, seals (counts), wire metres per type/CSA/color, protections (m), splices |
| Cut list (CSV) | Wire number, CSA, color, cut length, terminal A, terminal B |
| Device list | Tag, description, part, location, parent |
| Splice sheet | Splice id, harness, wires, distance to nearest connector along the route |
| Test table | Per harness: for each net, connector cavities that must be connected (continuity) |
| Wire markers | Wire number/marker text, both ends, harness |
| ECU pinout | Per ECU connector: pin, channel name/kind, signal, wire, CSA, color, far end |
| I/O list | Per ECU/controller: channel, configured kind, signal, load device, load current, rating, status |
| Network report | Per bus: members, terminations, harnesses crossed, estimated stub lengths (from routes) |

Layout and print rules for these reports: [13-shop-documents.md](13-shop-documents.md).

## 8. DRC rules v1

| Id | Severity | Rule |
|---|---|---|
| `CONN001` | Warning | Pin with `Function ≠ NotConnected` has no wire |
| `CONN002` | Warning | More than one wire on a non-splice/non-ground pin (suggest splice) |
| `CONN003` | Error | Wire references a missing pin (integrity check) |
| `DATA001` | Error | Duplicate device tag / wire number |
| `DATA002` | Info | Device not placed on any sheet |
| `DATA003` | Warning | Wire color code not in project `ColorTable` |
| `DATA004` | Warning | Device location code not in project `Locations` |
| `DATA005` | Info | Embedded part has a newer revision in its source library |
| `DATA007` | Info | A device has no location; harness work splits wires by location (CR-23) |
| `DATA006` | Warning | A piece of a device is drawn twice: a role placed by two symbols, or a pin shown by two symbols (MD-06, `Dcad.Engine.Devices.DeviceFunctions`) |
| `DATA008` | Info | A device has no part yet (drawn from symbols, ADR 0023 §3); splices, ground points and inline connectors never have one (P7) |
| `DATA009` | Warning | The device's part has a function the device lacks (the part changed after the device took it); Change part or Update parts repairs it (P7) |
| `DATA010` | Info | A page's plot frame prints fields that have no value, the page's or the project's; one per page, the day of a sign-off only once somebody signed (CR-46) |
| `ELEC001` | Warning | Wire CSA below `RecommendedCsaMm2` of either pin |
| `ELEC002` | Warning | Signal name conflict within one net |
| `ELEC003` | Warning | Load current exceeds ECU output channel rating (device function `loadCurrent` / load part) |
| `ELEC004` | Warning | Channel kind mismatch (e.g. low-side output driving a load whose other end is ground) |
| `ELEC005` | Warning | Wire CSA below the rating of the protecting fuse (fuse found upstream in the net path); the rating is the fuse block's value on the device's function, else the part's pins (P7) |
| `BUS001` | Warning | CAN network without exactly two 120 Ω terminations |
| `BUS002` | Warning | CAN_H / CAN_L not routed as twisted pair or cable pair |
| `BUS003` | Info | Network member pin not in any defined network |
| `HARN001` | Warning | Wire not assigned to a harness |
| `HARN002` | Error | Cross-harness wire without inline connector |
| `HARN003` | Warning | Harness connector without housing |
| `HARN004` | Warning | Harness connector not placed on a topology node |
| `PHYS001` | Warning | Terminal CSA range excludes wire CSA |
| `PHYS002` | Warning | Seal diameter range excludes wire outer diameter |

Each rule is an `IDrcRule` in `Dcad.Plugins.DrcBasic` with its own unit tests.
