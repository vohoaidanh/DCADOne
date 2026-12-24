# Mockups M1 (assignment) and M3 (harness drawing): notes

**Superseded 2026-12-24 by the Harness Studio** (`studio.html`, `studio-proposal.md`): one page to build a harness while
seeing it. These mockups stay as the record of the earlier design and share their model (`m1-model.js`) with the Studio.

Open `m1-assignment.html` in a browser (it loads `m1-*.js` and `m1-assignment.css` beside it; fonts and icons come from
Google Fonts). Data: `samples/machine-24v.dcad` with the locations and cabinet A30 of [acceptance.md](../acceptance.md); it starts
with no harness (*Start again ▾ ▸ Finished example* gives W1, W2, W3, A30-W made, their drawings empty); port kinds chosen per device in `m1-data.js`. The harness of every end and wire is computed
by the rules of [derived-data.md](../2-design/derived-data.md) §2…§5 in `m1-model.js`, so the mockup shows what the rules
give. Nothing is saved; *Start again ▾* starts again; Ctrl+Z / Ctrl+Y undo and redo.

## What it covers

Workspace frame (ribbon tab Harness, Harnesses navigator, Properties), Assignment table (filter chips, search, group by
harness, multi-select with Shift / Ctrl, right-click, one harness cell per row), Wires table (pieces of runs), issues pane
with fixes, New harness, Default harness of locations, a cabinet's wiring harness, Insert inline connector (new or existing
bulkhead), Remove inline connector with the side-by-side question, editing a wire's number, colour, size.
Not in M1: split, merge, the schematic side (M5), charts, topology.

## The agent's run as a harness engineer (2026-12-24)

Start: 10 wires between harnesses, 3 unassigned, as worked out by hand from the rules beforehand.

| # | Found | Kind | Done |
|---|---|---|---|
| 1 | The start relay K1 inside A30 is wired to the starter and to the battery fuse outside the cabinet; the rules put those wires in the cabinet wiring A30-W and flagged nothing; the fuses inside A30 fed from F1 were *unassigned* (two locations disagree) | design gap | New rule and check D-H46 (wall wires); in the mockup the issues pane groups them *Through the wall of A30 to W1 / W2 / W3* with *Through a bulkhead…* / *Through a gland* |
| 2 | For wires between the cabinet wiring and an outside harness the dialog proposed a new connector, though A30 has bulkhead X10 | friction | The cabinet's bulkhead is proposed first |
| 3 | The cavity count was typed by hand next to a 12-way housing | friction | The count is the housing's; the smallest housing that holds the wires is proposed; *n used · m spare* |
| 4 | No signal names when ordering cavities | friction | Signal column in the cavity table |
| 5 | The harness cell showed a coloured tag and a drop-down saying "(proposal)": twice the same, and unclear | friction | One drop-down: `W2 · proposed` (italic), `W2` (by hand, bold), `- unassigned` (orange) |
| 6 | Table too wide (the reason column hidden), tool bar on three lines | layout | Device column dropped (the end's tag has it), reasons shortened with the full text on hover, one-line tool bar, group-by as an icon |
| 7 | *Existing* without a connector chosen broke the dialog | bug | Fixed |
| 8 | The navigator's counts `1 · 7` said nothing | friction | Column header *ends · wires* |

Checked to work: insert X20 for the 7 wires W2 ⇄ W3 (14 pieces, one undo step, the pieces' labels `W2-28` / `W3-28`);
remove X20 after changing one piece's colour (asked, the chosen side kept); undo restores X20 and its pieces; X10 for the 9
wall wires to W2; *Through a gland* for the rest; multi-select and right-click *Set harness*.

## Left for the owner

- D-H46 (wall wires) is a design change: confirm or change it.
- The relay K1 is modelled with a plug-in socket (a `Connector` port) and K3 with screw terminals (`Terminal`); a real
  project decides per part.
- Does the Assignment table need the wires of each end inline (expandable rows), or is Properties enough?

## M3 - the harness drawing (2026-12-24)

Same page, same model (`m3-topology.js`): a tab *W1 / W2 / W3 drawing* per harness with a topology; clicking a harness in the
navigator opens its drawing. Left: *Not placed* (connectors of the harness, studs and ground points it reaches, cabinet
entries of its wall wires), *Unassigned* connectors (drop one to put it in this harness), the harness's wires with cut length
or the reason for no path. Canvas: tools Select (V) and Segment (S), *Draft*, fit (F), remove (Del); wheel zoom, drag to pan;
drop an end on a node, on a segment (splits it) or on empty space (a new node). Segment labels `800 Ø6.8 · 6` (length, bundle
diameter, wires); draft lengths dashed and orange until typed. A wire clicked in the list shows its path.

The agent's run:

| # | Found | Done |
|---|---|---|
| 1 | Draft on W3: a trunk and one branch per end, all 13 wires routed at once, cut lengths shown | works as designed (TP-02) |
| 2 | Inserting X20 in the Assignment tab put X20.F in W3's *Not placed*; its 7 wires showed *X20.F not placed*; dropping X20.F on the trunk split the 500 mm segment into 250 + 250 and routed them | works: M1 and M3 are one model |
| 3 | Typing 14 draft lengths one by one with double clicks was slow | one click on a label types it; Enter goes to the next draft length; the hint counts what is left (TP-06 changed) |
| 4 | The Escape key broke the tool (a script error when no input had focus) | fixed |
| 5 | Switching drawing tabs kept the previous harness in Properties | the drawing's harness is selected |
| 6 | Length labels too wide for their text | fixed |

Not in M3 yet: protections, clips, *Route via*, the harness drawing on a plot frame (M4), splices (the trial drawing has
none).

### Drawing look, after the owner's review (2026-12-24: "xấu quá, tham khảo Siemens Capital, SKYCAD")

Redrawn in the way 2D harness drawings are drawn in Capital and the other harness tools (Zuken E3.formboard, Altium,
PTC Creo): white sheet with a faint dot grid; bundles as dark tubes whose width follows the bundle diameter; connectors as
housing pictures at the branch ends, turned along the branch, with mating face and latch, tag in bold and the device below;
lengths as dimension lines parallel to the branch with arrows and extension lines (draft lengths orange with "?"); breakouts
as filled dots; an inline connector as two mated halves on the bundle; studs and ground points as ring terminals; a cabinet
entry as the cabinet wall (hatched) with its gland; bundle diameter and wire count in small grey text, switchable, like the
dimensions. No public SKYCAD material was found; the owner is asked for a picture of it.

### Shape and connector tables (owner 2026-12-24: change the shape and the branch directions, tables at the ends)

Built: drag a node = its branch turns in 15° steps about where it hangs (Alt free); Shift+drag = the whole branch moves;
R / Shift+R and two tool-bar buttons turn the selected branch 15°; double-click a bundle = a bend (drag it, double-click to
remove), drawing only; connector tables at every connector end (cavity, wire, colour swatch, mm², far end), dashed leader,
placed clear of each other, dragged by the title; a toggle for tables beside the ones for dimensions and bundle data; zoom to
fit includes the tables; the hint is now a thin prompt line at the bottom of the canvas instead of a box over the drawing.
Checked: E1's branch turned 45° in three steps (three undo steps), a bend on Y2's segment left its cut length unchanged
(1 950 mm), 7 tables with no overlap. Model: `Segment.Bends`, `Topology.Tables` (domain-model §4); topology.md TP-06a, TP-06b.

### From the schematic to the harness, on the drawing side (owner 2026-12-24: "chưa thấy rõ workflow các bước tạo harness mà chỉ thấy mặc định có sẵn W1, W2")

The mockup now starts where the schematic ends: no harness. The workspace opens on a **Start** tab: the steps (Schematic ✓ ·
Make harnesses · Connectors in them · Lay out · Lengths · Between harnesses · Drawings) with a count each, a step shown done
only when the ones before it are; a **Next** list built from the data, one button per item; the harness cards with their
progress; *Where the connectors are* (places, connector counts, the harness each proposes, editable). **New harness** is one
dialog and one undo step: kind (harness / cabinet wiring), tag and name proposed, the locations it takes with their connector
and wire counts, *Draft it now*; the footer counts what would come (*W2 gets 10 connectors and 26 wires*). Each drawing has a
**step bar** (Connectors · On the drawing · Lengths · Wires routed · Other harnesses; a click goes to what is left; L types
the draft lengths one after the other), an **empty-drawing card** (*Draft the drawing* / *Draw bundles myself*), *Add
connectors* folded by place with *Add all* (the place gets this harness as default) and **+** per connector, and the harness's
own **wires to other harnesses** with their fixes.

The agent's run (cabinet wiring, then Engine bay, Cabin, Chassis + Roof, all from *Next*; then X20 for W2 ⇄ W3, X10 for the
wall wires to W2, glands for the rest; 9 undo steps):

| # | Found | Kind | Done |
|---|---|---|---|
| 1 | The Engine bay (studs, 14 wires, one connector) was missing from *Next* | friction | Places count their wires too |
| 2 | The draft put B1.X1 in W2 *by hand* while it was there only through its wires; making W3 for the Chassis later left it in W2 | bug | The draft leaves such ends in *Not placed* (TP-02) |
| 3 | W2 made before the cabinet wiring took K1, K2, X10.IN inside A30 onto its drawing; they left when A30-W was made, open branches behind | order | Cabinet wiring first in *Next*; the draft leaves connectors inside a cabinet with no wiring (TP-02) |
| 4 | Draft on a drawing that has bundles made a second, separate trunk for X20.F | bug | It hangs the end on the existing drawing as a branch |
| 5 | Later steps showed ✓ while an earlier one was open | clarity | Done only after the steps before it |
| 6 | *Add connectors* listed 15 connectors of other places on every drawing | noise | Folded by place |
| 7 | Undo of New harness left it selected (script error) | bug | Fixed |

Result: the same harnesses as the example (7 wires W2 ⇄ W3, 9 + 5 + 1 wall wires), every drawing one connected bundle,
W3 13 / 13 wires routed after X20.F was hung on.

### The schematic side (owner 2026-12-24: "hiện tại schematic là như nào ... không hiểu sợi nào nối với sợi nào")

The *Schematic* button of the title bar shows the four pages of machine-24v (`m0-schematic.js`, taken from the sample's sheet
files: where each symbol is, which pins each wire drawing joins, off-page ends). Simplified: a symbol is a box with the pins
wired on that page, at its place on the real page; the page is zoomed to what is drawn. *Colour by harness*: a wire in its
harness's colour, red dashed between two harnesses, grey dashed in none; a wire split by an inline connector is drawn in two
colours with the connector's mark between; the small square on a connector pin is that connector's harness. Hover a wire: its
pieces (`W2-42 → W3-42`). Click a wire: Properties shows **its way through the harnesses** - A1 X1 pin 8 → W2-42 (colour, size,
cut length) → X20.M cavity 6 / X20.F cavity 6 → W3-42 → E1 X1 pin 1, each piece with *show on the W2 / W3 drawing*. Click a
device: its connectors with a harness drop-down (the same command as the Assignment table) and its wires. In the Harness
workspace a wire's Properties show the same way and *Show on the schematic*. (`m5-schematic.js`, a first look at M5.)

### The demo machine (owner 2026-12-24: "làm lại sơ đồ schematic từ tủ main box ra ngoài các thiết bị, đi qua giắc trên vách tủ và một số trường hợp khác")

The pages generated from machine-24v did not read. The mockup now has its own small machine (`m1-data.js`, pages in
`m0-schematic.js` drawn by hand as a schematic): page 1 *Power supply and starting*, page 2 *Work lights*. The main box A30 is
drawn as a thick box with fuses F1, F2 and relays K1, K2 (coil and contact) inside; the places outside (Engine bay, Cabin,
Chassis, Roof) are framed and named, each with its harness once one is set. Cases on the pages:

| Case | Where |
|---|---|
| Wiring inside the box only (A30-W) | 5, 8, 13 |
| Through the wall connector X10 (inside half IN in A30-W, outside half OUT in the harness outside; one number, two pieces) | 10, 11, 12, 14, 15, 16 |
| Through X10 and then an inline connector X20 between two harnesses (three pieces: A30-W, W2, W3) | 17, 18, 21 |
| Through a gland, the wire kept whole (flagged until *Through a gland*, D-H46) | 4, 9 |
| A stud with several ring terminals (B+ stud X1, one harness) | 2, 3, 4 |
| A ground point shared by two harnesses (GP1: W1's 6, 7; W2's 12, 16, 21) | GP1 |
| A splice (SP1, the lamp grounds) | 19, 20, 21 |
| An inline connector whose halves lie in two places (X20.M chassis, X20.F roof: `portLoc`) | X20 |

Run on it: cabinet wiring, Engine bay, Cabin + Chassis, Roof from *Next*; *Through a gland* for 4 and 9; every drawing
drafted with every end placed and every wire routed; no script error. *Finished example* gives the same harnesses.

### Owner's run on the demo machine (2026-12-24): "Engine bay and cabin harness" came out a mess

| Seen | Cause | Done |
|---|---|---|
| S2.X1, S3.X1 on the drawing with no wire | Their wires end at X10.OUT (the outside half of the wall connector, on the box), which was in no harness | New harness and the drawing say where the harness's wires stop outside it (*X10.OUT · in no harness · wires 10, 11, …*), with *take it in* / *Put X10.OUT in W1*; Next lists it |
| Wires from everywhere pulled in | GP1 lies in the Engine bay, so the ground wires from X10 / X20 went to the harness of the Engine bay by location until the harness holding X10.OUT exists | Same warning; they move by themselves once that harness is made |
| Wires 4 and 9 through one gland | One cabinet entry per cabinet | One entry per gland (`entryKey`, the wire's gland from the schematic) |
| (would also be) a harness of places that share no wire | - | *W1 would be N separate pieces* in New harness and Next (`piecesOf`) |
| E1.X1 (roof lamp) could be added to W1 (Engine bay) | *Add connectors* offered every connector in no harness, from any place, unmarked | The list shows first the connectors **wired to** the harness (a wire of theirs reaches what it holds, or its own wires stop at them), then the rest folded as *Not wired to W1*, each marked, with *New harness for Roof…*; adding or dropping one warns *a separate piece*; the drawing shows *W1 is 2 pieces*. Allowed still: assignment is per connector by hand (D-H08), the engineer may have a reason |
