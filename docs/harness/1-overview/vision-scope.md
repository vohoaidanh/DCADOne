# Harness - vision and scope

Layer 1 of the harness design ([README](../README.md)). Status: **approved at G1, 2026-12-25** (D-H51; with D-H52…D-H62: D-H63); with `workflow.md` and `requirements.md`; written 2026-12-23 (D-H08…D-H41),
updated for the Harness Studio (D-H47…D-H50) at G1.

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
- A harness made **directly**, with no schematic, is not in v1 (D-H70): drawing the few wires of an extension or repair harness on a
  page is as quick. The model allows it, so an add-on may bring it.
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

0. **The Harness Studio** (D-H48): one page where a harness is built while it is seen - Quick start proposes whole harnesses
   from the schematic (D-H49), or parts are dropped one by one and placing is assigning (D-H47); parts picked on the
   schematic over the page; the checklist with a fix on each line (ui/studio-proposal.md).
1. Harnesses (D-H25): what the shop makes and delivers as one item, with or without a topology; cabinet wiring is a harness
   with none. A harness is assigned per connector by *Generate*, a drag or from the schematic (D-H08, D-H100); a wire may be put in a
   harness by hand; harnesses can be split and merged.
2. Inline connectors where a wire passes from one harness to another, proposed by dcad; the wire keeps its number on both
   sides (D-H09). Bulkhead connectors through a cabinet wall, a housing on each side (D-H19).
3. The harness side of each connector: housing, cavities (numbered like the pins, changeable), terminals, seals, cavity
   plugs, with compatibility hints. Ends without a housing: rings, push-ons, forks, one-way connectors, ferrules (D-H88); splices; components built
   into the harness (D-H92); two wires in one cavity; spare wires ending on a wire end (D-H38); devices with flying leads (D-H10, D-H13, D-H15...D-H17).
3a. Cabinets and boxes built from a few blocks: devices belong to a cabinet; a holder has slots that devices are plugged
   into (fuse boxes, D-H23); a relay and its own socket are one device (D-H14); cable glands and grommets on the way.
3b. Multi-core cables, bought twisted pairs (shielded or not) included, split at inline connectors like wires (D-H24, D-H35);
   a pair the shop twists is a twist group of ordinary wires, a note only (D-H36).
4. **Wires as things**: selected where they are seen, found by what they are, changed one or many (D-H89). (Connectors and wires added in the harness view: after v1, D-H70.)
5. A 2D topology for a harness that has one: nodes, segments, splices, clips, grommets; branches turned and moved, bends,
   *Tidy* (D-H51). **A length is a number** typed on the segment, pasted as a column or worked out from distances measured on
   the machine; the drawing is not to scale (D-H05). Without a topology a wire or cable has a length of its own, which may be empty (D-H11).
6. Wire paths over the topology, cut lengths, bundle diameter per segment.
6a. A harness of a real size: laid out by dcad without anything on anything else, over several sheets when the paper is small (D-H91).
7. Protections on segments: tape, conduit, heat-shrink, with a size suggested from the bundle.
8. Checks: a cavity with no terminal, an incompatible terminal or seal, a wire with no path, a connector not placed, …
9. The harness drawing on a plot frame, shared with the schematic, on the paper chosen for it (A4 to A0), with lengths written as dimensions (D-H71).
10. Tables and files for the shop: connector charts with their view side, cut list (CSV for cutting machines), splice list,
    continuity test table, cable and core tables, bill of materials, wire markers and harness labels; an overview from
    the cabinets outwards, where a part or a wire is found with its way (D-H54); the part number of each harness (D-H10).
11. **Marked wires**: any wires the engineer picks drawn as thin lines from pin to pin between the connector tables, and printed, for the people who
    rework a harness (D-H52). **Where a shared signal branches** is chosen: at a pin, a stud or a splice (D-H53).
12. Selection shown on both sides (schematic ⇄ harness). On the schematic: a second wire to a pin asks splice or two wires in
    the cavity (D-H21); pins of one connector may be drawn apart on several pages (D-H12) and bridged across pages (D-H22).

**Later, by decision**

| Item | Why later | Note |
|---|---|---|
| Company part codes: one internal code for several interchangeable maker parts | Needs its own management screens; it is for the whole project, not the harness only | Q-H03; discussed separately |
| Versions of a harness: release, its revision, what changed since, wires taken out | The stored data may still change (D-H52) | Marked wires (§4, 11) serve a rework until then |
| Variants (a harness with or without fog lamps), option columns, outputs for one configuration | A harness is made from what is wired on the schematic (D-H67) | The option expressions already in the model are kept |
| Design rules of a harness (rings on a stud, gland and protection ranges, the shop's weekly mistakes) | Not settled yet; an add-on when they are (D-H66) | The core gives a rule everything it needs; what is missing or does not fit is shown while working |
| A harness with no schematic: connectors and wires added in the harness view, a wire list pasted or imported | Drawing them on a schematic page is as quick (D-H70) | An add-on may bring a customer's wire list from Excel |
| A harness proposed from a location, the assignment table, changes since the engineer looked | *Generate*, the list of harnesses and *To do* serve (D-H100) | |
| Tiled printing of a full-size board on A3 sheets | Owner: A3 prints are enough for now | |
| Cost and production time | | |
| The Studio's proposals N1, N3…N10: reuse of harnesses and branches, clip rule, bend radius check, strip and crimp data, cutting-machine export, compare with a revision on the drawing, variants, weight and cost, a command box | After v1 unless the owner says (D-H51) | ui/studio-proposal.md §11 |

**As an add-on, not in the core**

- **The 1:1 formboard** (full-size board drawing for a plotter). The owner plans it as an add-on (D-H06). The core must
  therefore keep and expose through the Sdk everything such an add-on reads: harnesses, topology (nodes with their drawn
  positions, segments with lengths), connectors with housings and cavities, wire paths, protections. This is a requirement
  on the core (layer 2), not a feature of it.

**Out of scope**

- 3D routing and a model of the vehicle body.
- A multi-user server database.

## 5. How success is judged

1. The harnesses of the two trial drawings - `samples/machine-24v.dcad` (three on the machine and the wiring of its cabinet)
   and the demo machine of the mockups (main box, wall connector, glands, inline connector, a shielded cable, studs, a shared
   ground point, a splice) - are made from their schematics up to the shop prints (D-H51).
2. The frame harness of the reference machine ([reference-machine.md](../reference-machine.md): 77 wires, 53 ends) goes from its schematic to paper with the wires, cut lengths and parts of the maker's own lists (D-H87).
3. A wire changed on the schematic changes every harness table and drawing at once, with no synchronising step.
4. A small shop builds a harness from the A3 prints without correcting them by hand.
5. A vehicle-sized project (about 3 000 wires) stays smooth to work in.
6. An add-on can read the whole harness through the Sdk (proved by a test add-on, as `SamplePluginTests` does for plugins).
7. **Few operations** (owner 2026-12-24): operations, page switches, time and steps to a finished harness are measured on the
   demo machine; the mockup's figure - the whole machine production-ready in 15 operations, 2 tab switches, 0 dialogs - is
   the mark the product must not exceed (it counted the releases, now after v1: to be measured again without them).

## 6. Decisions and questions

All in [decisions.md](../decisions.md); the words in [glossary.md](../2-design/glossary.md); Q-H03 in [open-questions.md](../open-questions.md).
