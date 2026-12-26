# Harness - derived data

Layer 2 of the harness design ([README](../README.md)). What dcad **computes** from the stored data of
[domain-model.md](domain-model.md): never saved, always the same for the same project (deterministic, ordered), cached per
document snapshot (`Dcad.Engine.DerivedModel`, [architecture.md](architecture.md)). Each rule has its decision and a case.
Status: **approved at G2, 2026-12-25** (D-H68). Changed 2026-12-26 (D-H87…D-H101).

## 1. A device's location and cabinet

- **Cabinet** of a device: its `ParentId` chain up to the first device that is put in nothing; a device plugged into a slot
  is in its holder's cabinet. None when it is put in nothing.
- **Location**: the device's own `Location`, else its cabinet's, else its holder's (D-H11, HR-30).

*K1 is put in A30, A30 is in `chassis`: K1's location is `chassis`, its cabinet A30.*

## 2. The harness of an end

For the harness end of a port of kind `Connector` (a device connector, a half of an inline or bulkhead connector), first
match wins:

| Step | Rule | Shown as |
|---|---|---|
| 1 | `HarnessId` put by hand (or by placing it on a topology) | *by hand* |
| 2 | The device is in a cabinet whose harness is set (`Harness.CabinetId`), and the port is not a bulkhead's `Outside` port | *from cabinet A30* |
| 3 | All its wires have one harness from their other ends (D-H43); worked out after §3, once, so it never loops | *from its wires* |
| 4 | None | *unassigned* |

Steps 2 and 3 only **propose**: changing a device's cabinet changes them, an end set by hand stays (D-H08,
D-H26, workflow §13). Ports of kind `Stud`, `Terminal`, `Blade`, `Solder` and ground points have no harness (D-H29). A device with no part has the kind its functions' type says, or the one said in its Properties (CR-54 of docs/ui): a battery drawn before its part is chosen has studs. The
harness of a splice, a wire end and a `FlyingLead` end comes from their wires (§3).

## 3. The harness of a wire

First match wins (D-H29 with step 3b of D-H34). **Wall wires** (D-H46): when one end lies inside a cabinet and the other
outside (a bulkhead's outside port counts as outside), the inside end decides nothing by proposal - neither the cabinet's
harness nor the cabinet's location, only a harness put by hand on its housing - and step 3b does not apply; the wire goes
through the wall by a gland of the outside harness (step 3a, D-H47, D-H64) and nothing is flagged; an inline or bulkhead connector is
put in when the engineer wants one.

| Step | Rule | Result |
|---|---|---|
| 0 | The wire is a core of a cable: the cable's harness (§4) | that harness, or *between harnesses* |
| 1 | `Wire.HarnessId` put by hand | that harness (a check warns if a housing at its ends says otherwise) |
| 2 | Its ends that are connector ends (their harness by steps 1 and 2 of §2, never step 3, so the two rules do not feed each other) or splices (below) give **one** harness | that harness |
| 3 | They give **two** harnesses | *between harnesses* W1 / W2, fix: insert an inline connector (HR-15, HR-20) |
| 3a | **One** harness holds both its devices: some end of each lies on that harness's topology (for a wall wire: the cabinet's wall). Asked of the devices, not of this wire's own ends, whose place asks for its harness (D-H97). Two such harnesses: *to choose* | that harness (D-H47) |
| 3b | Both ends lie in one cabinet that has a harness | the cabinet's harness |
| 4 | - | *unassigned* |

**Splices** (and `FlyingLead` ends, which join leads by a splice) take part in step 2: a splice's harness is the one
harness its other wires have; the rule runs until nothing
changes (a chain of splices is followed). Wires of two harnesses in one splice: the splice is *between harnesses*, an
error (D-H31). A **wire end** follows its one wire.

*Cases.* Ground wire of lamp E1: E1's housing in W1, the other end on ground point GP1 (says nothing) → W1 (step 2).
ECU A1 (its X2 in W2, cabin) to valve Y1 (its X1 in W3, rear) → between harnesses (step 3). F3:2 → XT2:4, both inside A30, A30-W belongs to A30 → A30-W (step 3b).
Battery + to starter, two studs, both devices on W1's drawing → W1 (step 3a). The ground bolt of tail light H to the frame: H's leads are on W1, so is the ground → W1.

## 4. The harness of a cable

`Cable.HarnessId` by hand; else the cores' ends give one harness (steps 2 to 3b of §3 over all cores) → that harness; two
harnesses → *between harnesses*, fixed by an inline connector that splits the cable (D-H32, D-H35).

## 5. Runs

A **run** is the set of wires joined through the two points of functions of type `dcad/inline-connector` (inline
connectors with no part, bulkhead connectors whose part has such functions), where **each side of the cavity holds exactly
one wire** (D-H42). Where wires branch at a cavity (two wires crimped into X20:F.3), the run stops there and each wire beyond
is a run of its own. A wire that passes no such connector is a run of one. Pieces are ordered from the run's first end (the end A of the piece whose end A is not on an inline
connector). Runs are what `WIRE_NUMBER_DUPLICATE` accepts (HADR-0002); they are computed in Core (`WireRuns`), because the
validator needs them.

*1023 from relay K3 inside cabinet A30, through bulkhead X10 and inline connector X20, to lamp E1: pieces `A30-W-1023`
(K3:87 → X10:IN.3), `W2-1023` (X10:OUT.3 → X20:M.3) and `W3-1023` (X20:F.3 → E1:1), one run.*

Uses: one number per run, the system test table (D-H41), a net's route across harnesses, the network report's stub lengths.

## 6. Where a wire really ends (slots)

A wire drawn to a pin of a device plugged into a slot (D-H23, HADR-0004) ends, on the harness, at:

1. the holder's slot pin in the same position as the device's pin (`SlotDef.Pins`), then
2. if the holder's part joins that slot pin by a `Short` internal link to exactly one pin of a connector port, that
   connector pin (a bought fuse box: the wire is in the box's connector X1), else the slot pin itself (a fuse holder with
   screw terminals: the wire is on the slot's terminal).

*F3 plugged into slot 3 of A20; F3:2 → slot pin 3.2 → A20 X1:5. The wire F3:2 → K1:30 is, on the harness, X1:5 → K1:30.*
Connector charts, the assignment, paths and tests use this end; the schematic keeps showing F3:2.

## 7. Where an end lies on a topology

| End | Node |
|---|---|
| Connector, splice, wire end | its `NodeId` |
| An end without a housing (stud, tab, screw, ground point) | its direct terminal's `NodeId`, else the node where other ends of that device lie on this topology (HADR-0009) |
| An end on a device inside a cabinet that has `Entry` nodes on this topology | the entry node the engineer put the wire through (`EntryNodeId`), else the one with the shortest path (equal: the lower id); the length from it to the end is the end's `InsideLengthMm` (D-H33, D-H64) |
| Anything else | none: the wire has *no path* (a check) |

## 8. Paths

In the topology of the wire's harness: the shortest path by `LengthMm` (Dijkstra; equal lengths: the lower segment id first, so the result
never changes between runs). No path when an end has no node or the graph is cut. A cable's sheath takes one path between
its two sheath end nodes; from there each core runs as a wire to its own end (a 7-core cable from XT2 fanning out to Y1 and
Y2).

## 9. Lengths

| Harness | Cut length of a wire |
|---|---|
| With a topology | `LengthOverrideMm` if set (marked); else Σ segments of the path + the length inside a cabinet (the end's own, else the entry's) + allowance of each end (`AllowanceMm`, else the project's) + `ServiceLoopMm` |
| Without one | `OwnLengthMm`; empty = "measured on site" (D-H11) |

**What is not known stays with the number** (D-H90): a length comes with the reasons it is open - a bundle still the draft's, a cabinet nobody said the way into. It prints `1100 ?`, `1100 + A30 ?`; a sum
of open lengths is open. *4 from X1 to F1 inside A30: `1100 + A30 ?` until 450 is typed at the wall, then `1550`.*

Rounded up to the project's step (5 mm by default). Lengths are stored in mm and typed and shown in the project's
display units (inch, CR-24), through Core `Quantities`, as every length in dcad. A cable: the same over its path, or its own `OwnLengthMm`; its
cores are cut from it and have no length of their own. The splice list gives a splice's distance from the nearest
connector along the path (D-H31).

## 10. Bundles

Per segment: the wires and cables whose path uses it; a cable counts once by its outer diameter on its sheath's path, its
cores count as wires only beyond the sheath's ends.
Diameter `D = k · √(Σ dᵢ²)` with `dᵢ` the outer diameter (wire type part, else a table by size; cable part) and `k` the
project's bundle factor. Shown on the segment (`Ø 9.4 · 14 wires`, HR-66) and used to propose protections and glands.

## 11. Production data of an end

Strip length: the wire end's own, else the terminal's. Terminal and seal: the cavity's (a housing), else the direct terminal's. Proposals (HR-53): terminals the housing's cavity accepts whose size range holds the
wire's size (copper); seals the terminal accepts whose diameter range holds the wire's **outer diameter** (its insulation, D-H61); *Auto-fill* writes those with
one choice.

## 12. Variants

Not in v1 (D-H67): every entity counts, whatever its option expression. The net builder's configuration stays as it is.

## 12a. What a harness still needs, and the next step

`HarnessNeeds.Of(harness)` is the one place that says what is missing: parts wired to it and not on it, draft lengths, wires with no
path, lengths inside a cabinet not said, letters too small for the paper, housings / terminals / seals to choose, ends without a housing among them (and which of them have exactly one choice), what does not fit, wires between
harnesses. The list of harnesses, *To do*, the *Next* button, the Properties of a part and NOT FOR PRODUCTION on the sheet read it and
work out nothing themselves (D-H61, HR-139, HR-148, HR-160). *Next* is its first entry in this order: put the first part, add the wired
parts, type the lengths, fill in what has one choice, choose the rest, what does not fit, print.

## 12b. Where dcad puts things by itself

| Thing | Rule | Decision |
|---|---|---|
| Splice | the breakout its wires reach with the least wire, then 100 mm into the bundle most of them take, never a bundle with another splice at that end; at most half the bundle | D-H61 |
| A label's words | its own; else the connector or stud within 250 mm along its bundle; else the harness's tag and part number | D-H61 |
| Ends of a protection | its offsets; else 30 mm short of a connector or ring, 0 elsewhere; nothing is left out when under 20 mm would stay covered | D-H61 |
| The side that leaves at a cut | never the side at the cabinet; else the one with fewer parts; the engineer may swap | D-H58 |

Splices are **placed** by a command (stored node); the rest is computed. The numbers are project settings (D-H74).

## 12c. Which harnesses the schematic proposes

`Quick start` (D-H49, D-H64, D-H91), the same result for the same project, in this order:

1. the wiring inside each cabinet: a harness with no drawing;
2. from each cabinet's wall, one per group of parts that hang together outside it; from each outside half of a wall connector and each half of an inline connector: along the wires through connectors,
   splices and **every port of a device** (the ground bolt of a lamp whose leads are reached); ground points are taken, not followed; walls and mating halves end it;
3. what is left: each group of parts that still hang together, from the connector with the most wires. A machine with no cabinet and no inline connector gets its harnesses here.

## 12d. Where the parts of a harness are drawn

`Placing.Layout` serves *Generate*, *Add all* and *Tidy* (D-H91): the trunk straight from where the harness starts (the wall, else its largest connector); after it the parts, those of one location together, the
locations in the order of the project's list; the ends of one device at one point; splices by §12b. Branches go up or down, whichever needs less room; nothing lies on anything else, names and tables counted.
The trunk is folded into the number of rows that gives the largest letters on the harness's paper, shared over its `Sheets`. *Tidy* keeps the topology: only `Position` and `Bends` change.

## 13. What is computed where

| Data | Where | Why |
|---|---|---|
| Runs (§5) | Core `WireRuns` | the validator needs them |
| Location, cabinet, slot ends (§1, §6) | Core | commands and the schematic module need them without the harness module |
| Harness of ends, wires, cables, splices (§2…§4) | Engine `Harness.HarnessAssignment` | per snapshot, used by tables, checks, the schematic's *Colour by harness* |
| Nodes, paths, lengths, bundles (§7…§10) | Engine `Harness.HarnessRoutes` | per harness, computed only for the harness asked for |
| What is missing, the next step (§12a) | Engine `Harness.HarnessNeeds` | one answer for the list, *To do*, *Next*, Properties and the sheet |
| Placing rules (§12b), the plan of a cut, the effect of a branch point | Engine `Harness.Placing` | commands stay plain edits; the page shows the same plan before it is done |
| The lines of marked wires, where connector tables stand | Canvas `Rendering/Harness` | only drawing: from the tables' places, never stored |
| Rows of the shop tables | Engine `Reports` | as the other reports (D-102) |
