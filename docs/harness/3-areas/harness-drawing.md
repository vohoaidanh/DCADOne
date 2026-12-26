# Area: harness drawing

Layer 3 of the harness design ([README](../README.md)). Status: **approved at G3, 2026-12-25** (D-H78); changed 2026-12-26 (D-H88, D-H91). Model: [domain-model.md](../2-design/domain-model.md) §11 (`Sheet.Placements`).

## Purpose

The shop's main print: one harness on an A3 (or A4) plot frame, its topology with lengths written as dimensions (not to
scale, D-H05), connector callouts, protections, splices, the BOM and notes, the title block with part number and revision.

## Requirements met

HR-100, HR-142, HR-143, HR-180, HR-182; HR-105 (revision on the drawing) is after v1 (D-H52); HR-108 (tiled printing) is later.

## How EPLAN and Capital do it, and what dcad chooses

Capital makes formboard drawings from the harness design with tables placed on them and kept live; EPLAN Harness proD
derives the nailboard from 3D. dcad makes the drawing from data each time; only where things sit is stored, so the drawing
can never disagree with the harness.

## Behaviour

*In the Harness Studio (S6, S19):* the sheet stands on the page while the harness is built; *Print* (P) shows it from the data: the drawing as on the page
(bundles, lengths, connector tables, protections), the bill of materials, notes, the title block with its revision history; a sheet with lengths not
typed, parts not chosen or errors carries NOT FOR PRODUCTION with the reasons. Print / PDF from the same view.

**HD-01 The harness's sheet.** Made with the harness (D-H77): a page of kind `Formboard` naming it, on the project's harness plot frame
(A3 landscape to begin with, `NewProjectDefaults`), with the harness in the free room, the bill of materials and the notes. It is the
page the Studio works on, and it is in the project's list of pages like any other, so *Export* and `dcad-cli` print it too.

**HD-02 The topology view.** Drawn from the topology's node positions, scaled to fit its placement (or a typed scale), never
from lengths. Each segment shows its length as a dimension text (`800`, with tolerance if any); connector ends show a callout:
tag, housing part number, and the device; ends without a housing their tails (TP-06c); splices a dot with tag; protections a band with kind and part; clips and grommets
their symbol; entry nodes the cabinet tag; the view side of each connector is on its chart, not here.

**HD-03 Tables.** Superseded by HD-10: tables are inserted and moved in the Studio. Connector tables stand beside their connectors
(TP-06b) and move with them.

**HD-04 Title block.** The harness's tag, name, part number and revision are frame fields (`{harness.tag}`,
`{harness.partNumber}`, `{harness.revision}`) through `FrameFields` (CR-46), filled from the page's harness.

**HD-05 Following the data.** Any edit redraws what it touches: a new wire changes the BOM and a callout; a length changes its
dimension. Nothing is stored that could be stale; a placement whose harness no longer has its subject (a chart of a removed
end) is shown empty with its name.

**HD-06 Printing.** Through the existing PDF and print (`PdfExporter`, Output tab), the plot frame's paper; the drawing is
light as every print (`DrawingStyle`).

**HD-08 Show** (D-H69; the *View* menu since D-H81). One list of what the drawing can show: tables of connectors and rings (and their columns; *Tables* in the bar too, D-H80), lines of
marked wires, lengths, diameter and number of wires, protection, clips and grommets, labels; *Everything*, *Only the harness*. It
belongs to the harness that is open (D-H82): stored with it, an undo step, printed as it is shown; the menu's name and the prints window say
how many are hidden. **Settings** of the harness (its button at the right, *Harness ▸ Settings*, its right click) has all of it in one window:
*General*, *On the drawing*, *Tables at the ends* (which parts, which columns), *Sheet* (paper, tables, title block); *Same for every harness*.

**HD-09 Paper and title block** (D-H71). *Output ▸ Paper* shows the paper of the harness (*A3*); its list has every plot frame format, A4 to A0,
with the height the letters of the connector tables come out at (*A4 letters 0.9 mm, small*). The plot frame and the title block are
the project's (`PlotFrame`, `RevisionTitleBlock.For`): a company's own frame is used here too, and nothing of it is copied. The
harness is scaled to fill the drawing area, never above 0.36 mm a unit; the sheet then stands still until the harness no longer fits.
The bill of materials goes beside or under it, whichever draws it larger, else on the next page. *F* goes between the harness and the
whole sheet. Double click on the title block opens the project's fields. dcad ships frames for A4, A3 and A2; A1 and A0 are to be added
to the library. *W2 on A3: letters 1.6 mm, on A2 2.3 mm.*

**HD-10 Tables on the sheet** (D-H73, D-H75, in place of HD-03's *Place table* in v1). Bill of materials and notes stand on a new sheet.
*Table* (I) in the tools shows the whole sheet and its choices; the outline of the table follows the pointer and a click puts it there, or
*Where there is room*. A click selects a table, a drag moves it (its edges click onto the frame and the other tables), *+* and *-* set its
columns, Del or a right click takes it off; one undo step each. Tables not moved stand beside the harness or under it, whichever draws
it larger, the notes left of the title block. None lies on another; where there is no room it says so, and the table prints on its own page.
The harness stands still while no table touches what is drawn of it (an empty corner between branches may be used), else it is fitted into the
largest free room. Stored per harness: table id, mm from the nearer sides, columns. The list is data an add-on adds to.
*W2 on A3: the wire list dragged into the top right corner; on A2 it is in that corner still.*

**HD-07 Marked wires** (D-H52, D-H55). Tick wires in the *Wires* list or in the Properties of a connector (*Wires*), *Mark its wires*
on a part, or mark a wire on the schematic. Each marked wire is one thin line of right angles from its row in the table at one end
to its row in the table at the other, with a dot at both and its number on it; both rows are tinted. Lines keep off the tables and
the names of the parts, have few bends and never lie on each other while there is room. Green, unless another colour is chosen for all of
them, one for each, or for one wire. A gland, a stud, a ground point or a splice shows a small table of its marked wires (at, wire,
colour, to), so a line always ends in a row; with the tables hidden (T) the ones with a marked wire stay. Nothing else of the
drawing changes. H hides or shows the lines. The mark is on the wire's number, so it shows on every harness of the run. *Print the
marked wires*: this drawing and a table (from, to, colour, size, cut length with `?` while a length is a draft, signal, the other
harnesses). The harness sheet leaves the lines out (D-H60). Marks are the page's state: not in the project, no undo step. The line says which pins, not which way: the way along
the bundles is a click on the wire in the list. *Wires 18 and 20 marked in W3: the sheet for adding the rear work light.*

**HD-11 Several sheets** (D-H91, HR-182). A harness too large for its paper goes over two to six sheets of it, cut between two rows of its trunk; each has the frame, the title block with its page
(*2 / 3*), the notes, and at the edge a mark where the bundle goes on (*sheet 3*). They stand one under the other on the page, so one works on the whole harness as before; the bill of materials gets a page of its
own. *Output ▸ On n sheets* says what the letters become. Under 1.8 mm *To do* says it - *Letters 0.9 mm on A3: too small to read* - with the ways out: the next paper, one sheet more, *Connector tables on their
own page*. dcad changes none of it by itself. What is not on the drawing prints on the page after it, connector tables as other tables (D-H73). *Frame harness of the telehandler, 53 ends: A3 0.9 mm, three
sheets 1.8, four 2.3; A1 2.3.*

**HD-12 Millimetres where the drawing is not to scale** (D-H91, HR-180). A clip, a grommet, a label has its distance beside it with an arrow to the end it is taken from, the nearer one (*← 137*); a protection
where it starts or stops, when that is not the rule. They go with *Lengths* in *Show*. Note 3 says the rule: 30 mm short of a connector or a ring, the rest of the bundle covered.

## Screens

The Studio (the sheet, *Table* tools, the paper list), the prints window (OU-00), harness fields in the title block editor's field
list.

## Data and commands

| Command | Core | Change |
|---|---|---|
| (made with the harness) `PAPER <format>` | `AddTopology`, `ChangePageFrame` (exists) | MC-12 |
| `INSERTTABLE <report>` (I), drag, columns, Del | `SetSheetTable` | MC-12 |

Painters: Canvas `Rendering/Harness` (topology view, dimensions, callouts), tables drawn like the generated pages (F6). Rows:
Engine `Reports` (MC-44).

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| HD-01 | W3 made by *Generate* | open its page | a `Formboard` page on A3 with the harness, the bill of materials and the notes; the title block shows W3 |
| HD-10 | W2 on A3 | put the wire list in the top right corner, then A2 | it is in that corner; nothing lies on another; undo twice restores |
| HD-10 | W2 on A4, all four tables on | (layout) | what has no room is named and prints on its own page |
| HD-02 | segment of 800 drawn 3 cm long | (draw) | the dimension reads 800 |
| HD-05 | the drawing open | add a wire to W3 | BOM count and callout update; no other step |
| HD-11 | the frame harness of the reference machine on A3 | 3 sheets | nothing on anything else, nothing outside its sheet, the trunk goes on *sheet 2* and *sheet 3*; one undo |
| HD-12 | a clip at 137 mm, conduit from 213 mm | print | `← 137`, `← 213`; conduit left to the rule: no number |
| HD-06 | the page | export PDF | one A3 page, light |
| HD-07 | W3 with 5 wires | mark 18 and 20 | two green lines: X20.F cavity 2 to E2.X1 cavity 1, E2.X1 cavity 2 to SP1; none crosses a table; the printed table has two rows; the project is unchanged |

## Open questions

None.
