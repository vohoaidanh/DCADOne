# Area: topology

Layer 3 of the harness design ([README](../README.md)). Status: **approved at G3, 2026-12-25** (D-H78); changed 2026-12-26 (D-H88, D-H90, D-H91, D-H100). Model: [domain-model.md](../2-design/domain-model.md) §4; [HADR-0005](../adr/HADR-0005-harness-topology-optional.md).

## Purpose

Lay out a harness that has a topology: nodes and segments with typed lengths, ends placed on nodes, a draft made by dcad,
and the drawing kept apart from the lengths (D-H05).

## Requirements met

HR-02, HR-36 (entry nodes, with [cabinets.md](cabinets.md)), HR-60…HR-62, HR-176.

## How EPLAN and Capital do it, and what dcad chooses

| | Capital | EPLAN Harness proD | dcad |
|---|---|---|---|
| Where the layout comes from | 2D harness design drawn by the engineer, or from 3D | Routed in 3D, the nailboard derived | Drawn in 2D by the engineer, or a draft by dcad |
| Lengths | Segment lengths, drawing may be scaled to them | From 3D | Typed numbers; the drawing is not to scale (D-H05) |
| Ends | Components dragged onto bundle ends | From 3D | Dragged from a *Not placed* list onto nodes |

## Behaviour

*In the Harness Studio (D-H48):* the Studio is the topology document. Parts not on the drawing are in the *Parts* list; Quick start stands
for *Draft topology*; tools are picked or dragged from the tray (D-H58, D-H69). Where an item below says it another way, this paragraph holds.

**TP-01 The page.** The Studio (`harness.studio`) is the one place for a harness's drawing: the harnesses, their parts and wires at the left, the drawing on its sheet, the selection at the right. A part that is wired to
the harness and not on it is offered under *Parts*, wires with no path say why (*X20.F not on the drawing*). A harness with no topology shows its wire table instead and offers *Add topology*.

**TP-02 Draft topology.** *Generate* and *Add all* make it: a trunk with a branch for each device, the ends of one device at one point, splices in the trunk, every length the project's default (500 mm), shown
*to check* until typed. *W3 with 14 ends: 14 branches in one step.* An end that lies inside a cabinet with no wiring harness yet is left out: it goes where that harness takes it.

**TP-03 Draw segments (`SG`).** Click a node or an empty point (a new node), click the next point, type the length (`800`
Enter; Enter alone takes the last typed length); go on from there until Esc. Snaps to nodes; typed points as in the drawing
kit (`@200,0`).

**TP-04 Split a segment.** Click on a segment with the split tool: a branch node there; the two lengths split in the ratio of
the drawn positions, rounded to 5 mm, their sum kept; both editable.

**TP-05 Place an end.** Drag from *Not placed* onto a node: a connector end on a node end (a node with one segment) or any
node; splices, rings and wire ends on any node. Placing a connector end assigns it to the harness (domain-model §5). Several
ends may share a node. Dragging an end off returns it to *Not placed*.

**TP-06 Move and edit.** Dragging nodes changes the drawing only; a segment's length is typed by **one click on its label**
(or in Properties), with an optional tolerance; with several bundles selected one number goes to all of them, and *These lengths are right* takes the draft's as typed (D-H90). **Enter goes on to the next length still from the draft**, so a draft is
filled in from the keyboard; the hint says how many are left (*11 lengths still from the draft*). 
**Deleting takes only the thing itself** (D-H85). A node between two segments: they become one, the sum of their lengths, with the items, bends and
protections of both where they were. A node of three or more cannot go: it says so. A part: back to *Not placed*, its segment stays with a free
end, which takes the part again when it is put back. A segment: only that one; parts at its ends stay on the drawing, wires through it lose
their path (shown at once). An inline connector whose halves are both here: out, its wires and segments joined.

**TP-06a Shape and direction** (D-H57). Dragging a part, a breakout or a bundle makes its branch longer or shorter, in any
direction: the bundle it hangs from follows the pointer, what hangs beyond keeps its shape. It clicks onto the 45° directions and in
line with the next nodes. Shift+drag turns the branch about where it hangs, in steps of 15°, its drawn length kept; Alt+drag moves
one breakout alone. While dragging the hint says that the length stays as typed: only the drawing changes. *Turn* (R / Shift+R, or the
tool bar) turns the selected branch 15° about where it hangs. The *Bend* tool puts a corner on a bundle (dragged like a
node, removed by a double click); bends are drawing only. *A branch drawn the wrong way: select its first segment, R three
times: 45°, one step each.*

**TP-06b Tables at the ends** (D-H80). Each connector, stud and ground point shows its table beside it on the drawing, a splice or a gland when
asked: cavity or stud, wire, colour (with a swatch), size, terminal or ring, the pin at the other end (`S3.X1:1`, D-H102), one row per wire of this harness; a dashed leader, through
no other table, joins it to the part. dcad puts it beyond the connector's label
and moves it outward until it overlaps no other table; dragged by its title it stays where it was put (`Topology.Tables`).
Shown or hidden for the whole drawing (*Tables*, T) or one by one (*Table* in the small bar of the part, its row at the left, its right click); zoom to fit takes the tables in. The printed harness drawing places its own tables
(HD-03).

**TP-06c Tails** (D-H88). The wires of an end without a housing are drawn as they are: a stem at the end of the branch, a tail for each wire with its terminal - ring, push-on, fork, one-way connector -, then on
the same line the pin, the number and the columns chosen for the tables (colour, size, what it lands on, where to). That line is a row of its table: a click takes the wire (CN-15), a double click opens the end. All
ports of one device stand under its name. With its table off, a tail keeps pin and number. *Tail light H: 1 45A, 2 2D on its bolt, 3 43A, 4 44A, 5 46A.*

**TP-11 The layout** (D-H91, derived-data §12d). *Generate*, *Add all* on a harness with its first part only, and *Tidy* lay the harness out: nothing on anything else, names, tails and tables counted; the parts of one
location together; the trunk folded into rows, every second one running back, as many as make the letters largest on its paper and sheets. A small harness keeps room for its lengths to be read. Fewer than five
parts added to a drawing are put where they belong and nothing else moves. A connector table of more than 24 rows stands in columns side by side; a line of a marked wire leaves it on the side of its row.

**TP-07 Node kinds and items.** A node is a Branch, Connector, Splice, Ground or Entry; the kind follows what is put on it. Clips, cable
ties, grommets and labels are items on a segment, at so many mm from its end (D-H65): they do not split it. Parts are chosen in
Properties.

**TP-08 What the canvas shows.** Segment labels `800 · Ø 9.4 · 14` (length, bundle diameter, wire count, routing area);
connector callouts (tag, housing); splices as dots with their tag; protections as bands ([protection.md](protection.md));
entry nodes with the cabinet's tag. Selecting a wire shows its path; selecting a segment lists its wires.

**TP-09 Both ways.** A wire, end or device selected here is selected on the schematic and back (shared selection, HR-85).

**TP-10 Remove topology.** *Remove topology* asks whether to keep each wire's computed length as its own, then removes nodes,
segments and ends' nodes in one step (HADR-0005); a kept length becomes `OwnLengthMm`.

**Not in v1:** arranging the drawing to the lengths (the old *Scale to length*): the owner prints lengths as numbers (D-H05);
the 1:1 board is an add-on (D-H06).

## Screens

The Studio; Properties sections of a point and a bundle.

## Data and commands

| Command (alias) | Core | Change |
|---|---|---|
| `SEGMENT` (SG) | `AddNode`, `AddSegment` (exist) | - |
| `SPLITSEG` | `SplitSegment` | MC-29 |
| `PLACE` / drag | `PlaceConnectorOnNode` (exists), `PlaceOnNode` | MC-29 |
| `DRAFT` | `DraftTopology` | MC-29 |
| `ADDTOPOLOGY`, `REMOVETOPOLOGY` | `AddTopology`, `RemoveTopology` | MC-20 |
| (length) | `SetSegmentLength` (exists) | - |

Painters: `Dcad.Canvas/Rendering/Harness` (MC-51); tools in the module (architecture §2).

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| TP-02 | W3, 14 ends, no nodes | draft | 14 ends placed; every length 500 and marked *to check* |
| TP-03 | empty topology | click, click, `800` Enter | two nodes, one segment of 800 mm |
| TP-04 | segment 1 000 mm | split at 30 % | 300 + 700 |
| TP-05 | Y1.X1 unassigned | drag onto a node end of W3 | Y1.X1 in W3 by hand, on that node |
| TP-06 | node N4 between segments of 200 and 300 mm, conduit on both, a clip at 50 mm of the second | delete N4 | one segment of 500 mm, conduit on it, the clip at 250 mm; every wire keeps its path and cut length |
| TP-06 | N2 where four segments meet | delete N2 | refused, with the reason |
| TP-06 | connector S2 at the end of a segment | delete S2, put it back | the segment stays with a free end; S2 is on it again, the topology as before |
| TP-10 | W3 with lengths | remove topology, keep lengths | every wire of W3 has its last cut length as `OwnLengthMm` |
| TP-11 | the three harnesses of the reference machine, 1 to 4 sheets of A3 | lay out | no name, tail or table on another or outside its sheet; the same twice |
| TP-11 | W2 with typed lengths and bends | *Tidy* | lengths, wires and cut lengths unchanged, one step |
| TP-06 | five bundles selected | 150 | five lengths of 150 mm, one step |

## Open questions

None.
