# Harness - workflow

Layer 1 of the harness design ([README](../README.md)). How a harness engineer works, from start to end, and what a change
does. It follows [vision-scope.md](vision-scope.md) and the decisions D-H04...D-H25; words as in the
[glossary](../2-design/glossary.md). Status: **approved at G1, 2026-12-25** (D-H51; with D-H52…D-H62: D-H63); draft 2026-12-23 (D-H26...D-H41), the Studio added at G1 (D-H48).

The steps are an order that usually works, not a wizard: every step can be done again at any time, in any order (the connector
charts of step 4 before or after the layout of step 6, or in turns, D-H26), and every table and drawing follows the data at
once (D-H04). Each step lists what the engineer does and what dcad does for them.

## 0. Three ways to start

| Start | When | First step |
|---|---|---|
| **A. From the schematic** | The usual case: the circuits are drawn | 1 |
| **B. Directly** | An extension or repair harness, a customer's wire list | 2, adding connectors and wires in the harness view (§11) |
| **C. Both** | A harness from the schematic, with a few wires added in the harness view | 1, then 2 |

## 1. Prepare the schematic

Done while drawing, by the same engineer; nothing here is drawn only for the harness.

1. **Mounting locations** on devices (`chassis`, `cabin`, `engine`). Optional: a location only proposes a harness (D-H08).
2. **Cabinets and boxes.** A cabinet is a device; devices inside it are put in it (*Put in cabinet ▸ A30*, or dragged onto
   it in the Devices navigator) and take its location. A bought fuse / relay box is a device made from its part, with slots.
3. **Plugged devices.** A fuse is drawn in its circuit and *plugged into* a slot of its box (one at a time, a run at once,
   or asked when placed); its symbol shows `A20/3` and the real pin (D-H23). A relay and its own socket are one device (D-H14).
4. **Connectors between harnesses and through cabinet walls** (inline, bulkhead) are drawn where they help; their pins may
   be drawn one by one or in groups on any page, with cross-references to the rest (D-H12). Inline connectors may also be
   left to step 3.
5. **Wires** as now. A second wire to a pin asks *Splice / Two wires in this cavity / Cancel* (D-H21). Pins on two pages
   are joined by an off-page wire (D-H22).
6. **Cables.** Wires become cores of a cable by a cable mark drawn across them, or *Put in cable ▸ W10*; dcad proposes the
   cores by colour or number (D-H24).

## 2. Make the harnesses

The engineer makes the harnesses; dcad does not make them from locations or cabinets (D-H08, D-H26).

- *New harness*: tag (W1), name, part number, whether it has a topology, the cabinet it belongs to if any (D-H25).
- Optionally, what the next step proposes from: a location may be given a **default harness** (`chassis → W1`); a harness that
  belongs to a cabinet takes the wires that lie wholly inside it.
- **In the Harness Studio (D-H48)** steps 2, 3 and 6 are one page: Quick start proposes whole harnesses from the schematic (D-H49), or the engineer drops parts on a harness's drawing - placing is assigning (D-H47) - and types the lengths. Earlier design, kept for the table: one dialog (topology.md TP-01a): *New harness* ▸ kind, tag, name, the locations it takes, *draft its
  drawing now*. A cabinet's wiring is best made first, so the harnesses outside do not take what lies inside the cabinet. The
  Harness workspace opens on a Start page that shows these steps for the project and what is left to do, with a button each.

## 3. Assign

A harness holds what the shop makes into it; devices, studs, ground points and terminal blocks belong to none (D-H29).
**Assigning means assigning harness-side housings.** The **Assignment** table lists every connector of the project that
takes one (a device connector, each side of an inline or bulkhead connector), with its device, location, cabinet and harness;
two connectors of one device may go to two harnesses.

1. dcad proposes only from what the engineer set in step 2: a connector of a device inside a cabinet that has a harness
   gets that harness (not the outside half of a bulkhead connector), an end in a location with a default harness gets that
   harness, a wire wholly inside a cabinet goes to the cabinet's harness. Everything else shows as *unassigned* until
   assigned by hand.
2. The engineer assigns ends: in the table (one cell, or several rows at once), from the schematic (select devices ▸
   *Assign to harness ▸ W1*), or in a harness's topology by placing the connector on it (step 6).
3. A wire's harness follows from its ends, in this order (D-H29): put by hand; else the harness of the housing its ends are
   in (an end on a stud, a ground point or a terminal block says nothing); housings of two harnesses make a wire between
   harnesses (next item); both ends inside one cabinet that has a harness take that harness (D-H34); no end in a housing
   (stud to stud) takes a location's default harness, else stays unassigned.
4. **Wires between two harnesses** are listed with a fix: insert an inline connector (an existing one or a new one, its
   free pins proposed), or put the wire in one of the two harnesses by hand. The wire becomes two pieces, one per harness,
   that keep one number: a **run** (D-H09, D-H37). A cable is split the same way (D-H35).
5. *Split harness* (choose connectors or segments) and *Merge harnesses* re-assign in one step, proposing inline
   connectors to insert or remove.
6. *Colour by harness* on the schematic shows the result; an unassigned wire is drawn in the warning colour.

## 4. The ends: connector charts

One chart per connector end of a harness: one row per cavity - cavity, wire, colour, size, terminal, seal, far end.

1. **Housing**: proposed from the mating parts of the device's connector; chosen once per kind of connector, offered again
   for the next device of the same part.
2. **Cavities** are numbered like the pins; a different numbering is typed (D-H15).
3. **Terminals and seals**: proposed from the housing and the wire size; *Auto-fill* sets every cavity that has exactly
   one valid choice; what is left is marked.
4. **Empty cavities** of a sealed housing get a cavity plug. A **spare wire** goes from a cavity to a **wire end** (dead end)
   that dcad tags itself; the wire end is placed on the topology where the folded end lies (D-H17, D-H38).
5. **Two wires in one cavity** (a bridge, a double crimp) need a terminal that takes both (D-H13).
6. Other ends: ring terminals on a stud or ground point, ferrules on a terminal block, splices. A stud is shared by
   harnesses: its table lists its ring terminals in stacking order, each with its harness and wires; whether wires of one
   harness share a ring terminal is decided per stud (D-H30); more than the stud takes is an error (D-H16).
7. *Bridge* on chosen cavities makes the jumper wires (D-H22).
8. A device whose connector sits at the end of its flying leads is like any other; bare flying leads are joined to the
   harness by a splice (D-H29).
9. A splice belongs to the harness of its wires, never assigned by itself; wires of two harnesses in one splice are an
   error (D-H31).

Each chart shows its **view side** ("viewed from the wire side"); a bulkhead connector has a chart for each side (D-H19).

## 5. Cables

- A cable is assigned as a whole; its cores follow it (D-H32). A cable that passes an inline or bulkhead connector is split
  into one piece per harness; its shield goes on through a cavity or ends on each side, as the engineer chooses (D-H35).
  A cable with ends in two harnesses and no connector between them is an error whose fix inserts one.
- A **twisted pair bought as a cable** is a cable. A pair **the shop twists** is a twist group of ordinary wires: a note
  printed with the wires, no other data (D-H36).
- A cable gets its cable part: cores, colours or numbers, outer diameter, shield. The shield's end is chosen: grounded at
  one end, both, or left free.
- A cable runs alone in a harness with no topology (one length for the whole cable, a strip length at each end) or along the
  segments of a harness that has one, counted in the bundle by its outer diameter.
- Where a cable or loose wires leave a cabinet, a **cable gland** is placed; its size is proposed from the outer diameter.

## 6. Lay out the harness (a harness with a topology)

1. *Draft topology*: dcad makes a trunk with one branch per connector end of the harness; the engineer reshapes it. Or
   the engineer draws it: segment by segment, a click splits a segment into a breakout.
2. **Lengths are numbers** typed on the segments; the drawing is not to scale (D-H05).
3. Connector ends are dragged from the *Not placed* list onto node ends; splices, clips, grommets and glands are placed on
   nodes.
4. dcad finds every wire's path (shortest by length; *Route via* forces one), and shows per segment the wire count and the
   bundle diameter (`Ø 9.4 · 14 wires`). Selecting a wire shows its path; selecting on the schematic shows it here, and back.
5. Where wires enter a cabinet (through a gland or grommet) the topology ends at an **entry node**; each wire or cable
   through it has a length inside the cabinet, which may be empty (D-H33).
6. Cut length = the segments of its path + the length inside a cabinet + the end allowance at each end (+ service loop),
   rounded up to the project step.

**A harness with no topology** (cabinet wiring, wires pulled one by one) skips this step: its table has a length per wire
and per cable, which may stay empty ("measured on site", D-H11). A topology can be added later.

## 7. Protect and fix

Select segments ▸ *Add protection*: tape, conduit, braided sleeve, heat-shrink; size proposed from the bundle diameter;
start and end offsets if it does not cover the whole segment. Clips and grommets are parts on nodes.

## 8. Check

The harness checks run with the project's DRC: unassigned wires, wires between harnesses, connector ends not placed,
wires with no path, cavities with no terminal, an incompatible terminal or seal, too many ring terminals on a stud, a
protection too small for its bundle, and the mistakes a shop meets every week: a ring terminal's hole not matching the
stud (M6 on M8), a splice over its total cross-section or wire count, a cut length shorter than the strip lengths and
allowances, a housing that does not mate with the device's connector, a terminal not fitting the cavity, one cavity used
twice; the project's own checks still run (a fuse rating above what its wire carries is ELEC005, CAN wires not twisted
BUS002). A click on an issue shows it on the schematic or the topology.

## 9. Documents

- **Harness drawing** on an A3 (or A4) plot frame: the topology with lengths as dimensions, connector callouts, protections,
  splices, BOM, notes, title block. Tables can be moved; their content follows the data.
- **Tables and files**: connector charts, cut list (CSV for cutting machines), splice list, continuity test table, cable
  and core tables, bill of materials, wire markers and harness labels; for a harness with no topology, its wire table and
  cut list. A harness's continuity test ends at the cavities of its inline connectors; a **system test table** follows each
  run across harnesses. Markers print the wire number, or number + harness if the project says so (D-H41).
- Every row shows its **option expression** (`FOG`), and outputs can be made for one configuration (D-H40).
- **Overview of the harnesses** (D-H54), the first page the engineer and the shop look at: from each cabinet outwards, what
  leaves it, the harness, the places and parts it goes to, the next harness. To repair the front work light, find `E1`:
  *A30 › X10 › W2 › X20 › W3 › E1*, and wire 17 *K1:87 › X10 cavity 6 › X20 cavity 1 › E1:1* - where to measure.
- **Marked wires** (D-H52): the wires the engineer picks as thin lines from pin to pin between the connector tables (D-H55), with
  their table, for a rework.
- Printed and exported with the project's outputs (PDF, CSV, Excel).

## 10. Rework a harness; release

Example: the rear work light E2 is added to machines already built. The engineer marks wires 18 and 20 (*Mark wires*), prints
W3's sheet of marked wires, and the worker sees from which pin to which pin each goes, and its cut length (D-H52, D-H55).

Releasing a harness, its revision and what changed since then come after v1 (D-H52).

## 11. A harness made directly (start B)

Example: an extension harness for pressure sensor B7, from a 3-pin header on the machine to the sensor's M12.

1. *New harness* W7, with a topology.
2. In W7: *Add connector* twice (X71 from a part; B7 from the sensor's part, or a device with no part), then *Add wire*
   three times, cavity to cavity (or paste a wire list into the wire table).
3. Steps 4...10 as usual.

X71, B7 and the three wires are ordinary devices and wires of the project: they are in the Devices and Wires tables, and
may be drawn on a schematic page later. "Drawn on no page" is a notice that can be turned off (D-H04).

## 12. Example: the chassis cabinet A30

Inside A30: relay K1, fuse F3, terminal block XT2, bulkhead connector X10 (12 pins, plugs on both sides). Outside: sensor
B5 (M12), lamp E3, and the valves Y1...Y3 4 m away, reached by cable W10 (7 cores) through a PG16 gland.

| Step | What happens |
|---|---|
| 1 | K1, F3, XT2, X10 put in A30. F3:2 → X10:1 inside; X10:1 outside → B5:1. Cores of W10 from XT2 to Y1...Y3, marked as cable W10 |
| 2 | The engineer makes *A30-W cabinet wiring* (no topology, belongs to A30) and *W1 chassis* (topology); W10's cores go where the engineer says: W1, or a harness W5 of their own |
| 3 | The wires wholly inside A30 go to A30-W by themselves; X10 outside, B5, E3 are assigned to W1 by hand (or by `chassis → W1`) |
| 4 | Charts: X10 inside and X10 outside (two housings), B5's M12 mate, XT2 with ferrules |
| 5 | W10 gets its cable part, a gland PG16 on A30 |
| 6 | W1: trunk from A30 to B5 and E3, lengths typed; A30 wiring: lengths per wire, some empty |
| 8...10 | Checks, the W1 drawing, A30's wire table and cut list, the overview page (A30 ⇄ W1 through X10, W10 through PG16) |

## 13. When something changes

Nothing is synchronised: every change is to the one model, so the tables and drawings follow it at once.

| Change | What happens |
|---|---|
| A wire is added on the schematic | Its harness follows from its ends; it gets a path if both ends are on the topology, else it is listed as having none |
| A wire is deleted | It leaves its harness, its path and its cavities; a cavity left empty is marked if the housing is sealed |
| A wire's colour, size or type changes | The same value everywhere; a terminal that no longer fits is marked (D-H18) |
| A device's location changes, or it is put in another cabinet | An end whose harness came from a default harness or a cabinet is proposed again; an end assigned by hand stays. New wires between harnesses are listed with their fix |
| A fuse moves to another slot | Its wires end at the new slot on the harness; the schematic does not change (D-H23) |
| A device's part changes (another connector) | The chart compares old and new cavities; wires on pins that are gone are marked |
| A segment's length changes | Cut lengths, the drawing's dimensions and the tables follow |
| A harness is split or merged | Ends are re-assigned in one step; inline connectors are proposed (step 3) |
| A signal branches at another point (*Branch at…*) | The wire's end moves there in one step; pieces it no longer needs go and free their cavities; the schematic is drawn after the real wires; the net stays (D-H53) |
| A device is deleted | Its connector ends go; the housings on them leave their harness; its wires go with it as on the schematic |
| A wire end moves to another pin | It moves to the matching cavity; the old cavity is left empty, the new one asks for a terminal |
| A harness is deleted | Its wires and housings become unassigned; nothing else is deleted |
| An inline connector is removed | Its two wire pieces are joined into one again, in one step; values that differ between the pieces (colour, size, route, …) are asked side by side first (D-H27, D-H39) |
| A cable passes a new inline connector | The cable is split into a piece per harness; the engineer says whether the shield goes through (D-H35) |
| A cable's cores are changed | The wires follow their new cores; colours or numbers from the cable part are proposed again |

Each change is one undo step, from wherever it was made.
