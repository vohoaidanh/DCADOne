# Harness - derived data

Layer 2 of the harness design ([README](../README.md)). What dcad **computes** from the stored data of
[domain-model.md](domain-model.md): never saved, always the same for the same project (deterministic, ordered), cached per
document snapshot (`Dcad.Engine.DerivedModel`, [architecture.md](architecture.md)). Each rule has its decision and a case.
Status: **draft 2026-12-23; waits for G2.**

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
| 3 | The device's location has a default harness (`Location.HarnessId`) | *from location chassis* |
| 4 | All its wires have one harness from their other ends (D-H43); worked out after §3, once, so it never loops | *from its wires* |
| 5 | None | *unassigned* |

Steps 2, 3 and 4 only **propose**: changing a device's location or cabinet changes them, an end set by hand stays (D-H08,
D-H26, workflow §13). Ports of kind `Stud`, `Terminal`, `Blade`, `Solder` and ground points have no harness (D-H29). The
harness of a splice, a wire end and a `FlyingLead` end comes from their wires (§3).

## 3. The harness of a wire

First match wins (D-H29 with step 3b of D-H34). **Wall wires** (D-H46): when one end lies inside a cabinet and the other
outside (a bulkhead's outside port counts as outside), the inside end decides nothing by proposal - neither the cabinet's
harness nor the cabinet's location, only a harness put by hand on its housing - and step 3b does not apply; the wire is
flagged until it is split at a bulkhead or put in a harness by hand (*through a gland*).

| Step | Rule | Result |
|---|---|---|
| 0 | The wire is a core of a cable: the cable's harness (§4) | that harness, or *between harnesses* |
| 1 | `Wire.HarnessId` put by hand | that harness (a check warns if a housing at its ends says otherwise) |
| 2 | Its ends that are connector ends (their harness by steps 1-3 of §2, never step 4, so the two rules do not feed each other) or splices (below) give **one** harness | that harness |
| 3 | They give **two** harnesses | *between harnesses* W1 / W2, fix: insert an inline connector (HR-15, HR-20) |
| 3b | Both ends lie in one cabinet that has a harness | the cabinet's harness |
| 4 | The locations of its ends' devices have one default harness between them | that harness |
| 5 | - | *unassigned* |

**Splices** (and `FlyingLead` ends, which join leads by a splice) take part in step 2: a splice's harness is the one
harness its other wires have; the rule runs until nothing
changes (a chain of splices is followed). Wires of two harnesses in one splice: the splice is *between harnesses*, an
error (D-H31). A **wire end** follows its one wire.

*Cases.* Ground wire of lamp E1: E1's housing in W1, the other end on ground point GP1 (says nothing) → W1 (step 2).
ECU A1 (its X2 in W2, cabin) to valve Y1 (its X1 in W3, rear) → between harnesses (step 3). F3:2 → XT2:4, both inside A30, A30-W belongs to A30 → A30-W (step 3b).
Battery + to starter, two studs, both in `engine`, `engine → W3` → W3 (step 4).

## 4. The harness of a cable

`Cable.HarnessId` by hand; else the cores' ends give one harness (steps 2…4 of §3 over all cores) → that harness; two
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
| Ring on a stud or ground point | the ring's `NodeId` |
| An end on a device inside a cabinet that has an `Entry` node on this topology | that entry node; the length from it to the end is the end's `InsideLengthMm` (D-H33) |
| Anything else | none: the wire has *no path* (a check) |

## 8. Paths

In the topology of the wire's harness: the segments in `RouteViaSegments` when they form one connected path between the
two end nodes; else the shortest path by `LengthMm` (Dijkstra; equal lengths: the lower segment id first, so the result
never changes between runs). No path when an end has no node or the graph is cut. A cable's sheath takes one path between
its two sheath end nodes; from there each core runs as a wire to its own end (a 7-core cable from XT2 fanning out to Y1 and
Y2).

## 9. Lengths

| Harness | Cut length of a wire |
|---|---|
| With a topology | `LengthOverrideMm` if set; else Σ segments of the path + `InsideLengthMm` of each end + allowance of each end (`AllowanceMm`, else the project's) + `ServiceLoopMm` |
| Without one | `LengthOverrideMm`; empty = "measured on site" (D-H11) |

Rounded up to the project's step (5 mm by default). Lengths are stored in mm and typed and shown in the project's
display units (inch, CR-24), through Core `Quantities`, as every length in dcad. A cable: the same over its path, or its own `LengthOverrideMm`; its
cores are cut from it and have no length of their own. The splice list gives a splice's distance from the nearest
connector along the path (D-H31).

## 10. Bundles

Per segment: the wires and cables whose path uses it; a cable counts once by its outer diameter on its sheath's path, its
cores count as wires only beyond the sheath's ends.
Diameter `D = k · √(Σ dᵢ²)` with `dᵢ` the outer diameter (wire type part, else a table by size; cable part) and `k` the
project's bundle factor. Shown on the segment (`Ø 9.4 · 14 wires`, HR-66) and used to propose protections and glands.

## 11. Production data of an end

Strip length: the wire end's own, else the terminal's. Terminal and seal: the cavity's (a housing), the ring's (a stud),
the cavity's ferrule (a terminal block). Proposals (HR-53): terminals the housing's cavity accepts whose size range holds the
wire's size; seals the terminal accepts whose diameter range holds the wire's outer diameter; *Auto-fill* writes those with
one choice.

## 12. Variants

Every derived item can be computed for one configuration (D-H40): an entity whose option expression is false is left out
(the project's `VariantExpression`, as the net builder does today). With no configuration chosen, all entities count and
each row carries its expression.

## 13. What is computed where

| Data | Where | Why |
|---|---|---|
| Runs (§5) | Core `WireRuns` | the validator needs them |
| Location, cabinet, slot ends (§1, §6) | Core | commands and the schematic module need them without the harness module |
| Harness of ends, wires, cables, splices (§2…§4) | Engine `Harness.HarnessAssignment` | per snapshot, used by tables, checks, the schematic's *Colour by harness* |
| Nodes, paths, lengths, bundles (§7…§10) | Engine `Harness.HarnessRoutes` | per harness, computed only for the harness asked for |
| Rows of the shop tables | Engine `Reports` | as the other reports (D-102) |
