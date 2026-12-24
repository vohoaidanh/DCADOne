# Mockup M1 - assignment: notes

Open `m1-assignment.html` in a browser (it loads `m1-*.js` and `m1-assignment.css` beside it; fonts and icons come from
Google Fonts). Data: `samples/machine-24v.dcad` with the locations, cabinet A30 and harnesses W1, W2, W3, A30-W of
[acceptance.md](../acceptance.md); port kinds chosen per device in `m1-data.js`. The harness of every end and wire is computed
by the rules of [derived-data.md](../2-design/derived-data.md) §2…§5 in `m1-model.js`, so the mockup shows what the rules
give. Nothing is saved; *Reset mockup* starts again; Ctrl+Z / Ctrl+Y undo and redo.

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
