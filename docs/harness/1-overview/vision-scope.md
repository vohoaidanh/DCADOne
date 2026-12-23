# Harness - vision and scope

Layer 1 of the harness design ([README](../README.md)). Status: **written 2026-12-23 after the owner's answers; waits for G1**
together with `workflow.md` and `requirements.md`.

## 1. The problem

Small and mid-size vehicle builders and harness shops (off-highway machines, special vehicles, bus bodies) draw the
schematic in one place, then the formboard drawing in a CAD program and the cut list in a spreadsheet, by hand. When a
wire changes on the schematic, the drawing and the list fall out of step and nobody notices. Capital Harness, EPLAN
Harness proD and E3 solve this, but they are expensive and heavy for such a shop.

**dcad's answer:** the harness is made from the same data as the schematic, in the same project, so the two are never out
of step, and it gives the shop floor what it needs to build the harness.

## 2. The principle: one model, two ways in (D-H04)

Devices, their connectors and the wires between them exist **once** in a project. The schematic draws them; the harness
gives them a harness, a place on the harness, cavities, terminals, lengths. Both views edit the same data, so there is
nothing to synchronise and nothing to compare.

- Usually the schematic comes first and the harness is made from it.
- A harness may also be made **directly**: connectors and wires added in the harness view (an extension harness from a
  sensor, a repair harness, a customer's wire list). They are ordinary devices and wires of the project, shown in the
  Devices and Wires tables; a device may later be drawn on a schematic page and its wires are already there.
- "A wire drawn on no schematic page" is a notice the project may turn off, never an error.
- There is no separate "harness schematic" document.

Capital and EPLAN keep the logical design and the harness as two data sets and synchronise them; dcad does not, because
the drift between two copies is the problem it exists to solve. This rests on the project's device-centric model
(`docs/adr/0001`) and ADR 0023 (a device needs no drawing and no part).

## 3. Users

| Who | What they need |
|---|---|
| **Harness design engineer** (primary; usually the one who drew the schematic) | Split into harnesses, choose housings and terminals, lay out branches and lengths, check, release, print. Moves between schematic and harness all the time: a selection on one side shows on the other, both can be open side by side |
| Shop-floor worker (reads prints only) | Prints on A3: the harness drawing with lengths written as numbers, connector charts, cut list; measuring is done by hand on the board |
| Purchasing / stores | A bill of materials they can order from; later, the company's own part codes (§5) |

## 4. Scope of version 1

**In v1**

1. Harnesses; devices, connectors and wires assigned to them, mainly by mounting location, with manual exceptions.
2. Inline connectors where a wire passes from one harness to another, proposed by dcad.
3. The harness side of each connector: housing, cavities, terminals, seals, plugs for empty cavities, with compatibility hints.
4. Connectors and wires added directly in the harness view (§2).
5. A 2D topology per harness: nodes, segments, splices, clips, grommets. **A length is a number** typed on the segment; the
   drawing is not to scale (D-H05).
6. Wire paths over the topology, cut lengths, bundle diameter per segment.
7. Protections on segments: tape, conduit, heat-shrink, with a size suggested from the bundle.
8. Checks: a cavity with no terminal, an incompatible terminal or seal, a wire with no path, a connector not placed, …
9. The harness drawing on a plot frame, printed on A3 (or A4), with lengths written as dimensions.
10. Tables and files for the shop: connector charts, cut list (CSV for cutting machines), splice list, continuity test
    table, bill of materials.
11. Release of a harness with the project's existing revision mechanism.
12. Selection shown on both sides (schematic ⇄ harness).

**Later, by decision**

| Item | Why later | Note |
|---|---|---|
| Company part codes: one internal code for several interchangeable maker parts | Needs its own management screens; it is for the whole project, not the harness only | Q-H03; discussed separately |
| Variants (a harness with or without fog lamps) | Not needed for the first harnesses | |
| Importing a wire list from a file | Direct entry (§2) covers the first cases | |
| Multi-core cables, twisted and shielded pairs | Owner 2026-12-23: not now | CAN pairs are plain wires in v1 |
| Tiled printing of a full-size board on A3 sheets | Owner: A3 prints are enough for now | |
| Cost and production time | | |

**As an add-on, not in the core**

- **The 1:1 formboard** (full-size board drawing for a plotter). The owner plans it as an add-on (D-H06). The core must
  therefore keep and expose through the Sdk everything such an add-on reads: harnesses, topology (nodes with their drawn
  positions, segments with lengths), connectors with housings and cavities, wire paths, protections. This is a requirement
  on the core (layer 2), not a feature of it.

**Out of scope**

- 3D routing and a model of the vehicle body.
- A multi-user server database.

## 5. How success is judged

1. The three harnesses of the trial drawing `samples/machine-24v.dcad` are made from its schematic up to the shop prints.
2. An extension harness (two connectors, a few wires) is made directly, with no schematic page.
3. A wire changed on the schematic changes every harness table and drawing at once, with no synchronising step.
4. A small shop builds a harness from the A3 prints without correcting them by hand.
5. A vehicle-sized project (about 3 000 wires) stays smooth to work in.
6. An add-on can read the whole harness through the Sdk (proved by a test add-on, as `SamplePluginTests` does for plugins).

## 6. Decisions and questions

D-H04, D-H05, D-H06 in [decisions.md](../decisions.md); Q-H03 in [open-questions.md](../open-questions.md).
