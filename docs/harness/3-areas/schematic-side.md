# Area: schematic side

Layer 3 of the harness design ([README](../README.md)). Status: **approved at G3, 2026-12-25** (D-H78); changed 2026-12-26 (D-H96, D-H100). What the **Schematic module** gains for the harness; it runs the harness's commands by name and
reads Engine results, never the Harness module ([architecture.md](../2-design/architecture.md) §1, HADR-0007).

## Purpose

Let the engineer do harness work from the schematic and see its result there: colour by harness, assign, insert inline
connectors, cables, plugged devices, the second-wire question, connector pins drawn apart.

## Requirements met

HR-11, HR-16, HR-24, HR-41 (mark), HR-32 (texts), HR-83…HR-86.

## How EPLAN and Capital do it, and what dcad chooses

Capital Logic shows harness membership on the logic diagram and draws inline connectors as connector symbols; EPLAN shows
plugs and cable definition lines on the schematic. dcad colours wires by harness on demand, draws a small mark for an
inline connector that has no symbol (HADR-0001 §4), and draws cables with a mark across their cores.

## Behaviour

*In the Harness Studio (S8):* the schematic opens over the Studio (no page change), coloured by harness; devices picked there
(several clicks) are put in the open harness in one step - each next to what it is wired to; of an inline connector only the half
wired to the picked devices -, or make a new harness; a wire clicked shows its pieces through the harnesses; a double click shows
the part on the drawing. Changes made on the schematic show in the Studio with their effect per harness (S7).

**SS-01 Colour by harness.** View ▸ *Colour by harness* (a toggle, `IRibbonToggle`): each wire in its harness's colour, an
unassigned wire in the warning colour, a wire between harnesses dashed in both colours. Print keeps the normal colours.

**SS-02 Assign from the schematic.** Selected devices or symbols ▸ right-click *Assign to harness ▸ W1 / W2 / New harness…*:
every `Connector` end of the selected devices (both connectors of a device with two). Selected wires ▸ *Put in harness ▸*
sets the wire's harness by hand.

**SS-03 Insert inline connector.** Selected wires ▸ *Insert inline connector…* opens the harness's dialog (AS-07). On the page
each wire's line is split by the **inline mark**: a small built-in symbol (a circle split in two, the cavity number beside it)
placed where the line crosses the middle of its drawing; it can be dragged along the line, replaced by a full connector symbol
(*Draw as connector*: the pins of X20 placed as a group, D-H12), or hidden in print (a drawing setting). A wire drawn on
several pages gets its mark on the page of its end A.

**SS-04 The second wire on a pin.** Today's question *[A]llow / [C]ancel* and its setting become *[S]plice / [T]wo wires in
this cavity / [C]ancel* (D-H21); *Splice* inserts a splice on the harness side (the drawing gets a splice dot), *Two wires*
keeps both wires on the pin. The Settings answer can be the default.

**SS-04a The schematic follows the branch point** (D-H53). A wire picked on a page offers *Branches at K1:87 ▾* (CN-07a). When a
wire's end moves, its drawing is made again from pin to pin on the page that has both pins, a new splice stands before its pin,
and where no page has both pins each end is an off-page arrow; wires that did not change keep their drawing.

**SS-05 Connector pins drawn apart.** Each pin of a connector is a `dcad/terminal` function (library area); pins are placed
alone or as a group symbol on any page; each shows where its neighbours are drawn (cross-references, as for other devices);
a pin drawn nowhere is a spare cavity, not an error (D-H12). Two pins on two pages are joined by an off-page wire (exists) or
by *Bridge* in the chart (D-H22).

**SS-06 Cables.** *Cable mark* tool: drawn across wires on a page, it asks for the cable (new or existing) and puts the wires
in it (CA-03); the mark shows the cable's tag and part. The `SHIELD` and `TWIST` commands stay as they are (D-H36).

**SS-07 Plugged devices.** A plugged fuse's symbol shows `A20/3` and the real pin (CB-08) through its text fields; *Plug
into ▸* is in the device's right-click menu; placing a fuse may ask (CB-07).

**SS-08 Cabinets.** *Put in cabinet ▸* in the device's menu; the Devices navigator groups devices under their cabinet
(CB-01, CB-02).

**SS-09 Tables and Properties.** The Wires table gets the columns *Harness* (computed or by hand, with its source) and *Run*
(`W2-1023`); the Devices table a *Cabinet* column; wire Properties its *Harness* field (AS-05).

**SS-10 Both ways.** Selection is shared: a wire picked on a page is shown on its harness's topology when that is open, and
back (HR-85). The schematic and a topology can be docked side by side.

**SS-11 Harness data go with the pin** (D-H96). Joining two symbols into one device, splitting one, or changing a part takes along what the harness knows of each pin: its cavity, terminal, seal, the terminal it
lands with, its place. It is refused only when two pins would come into one cavity, and says which. Today any terminal on the pin refuses the edit. *K1's coil joined to K4: the ring of wire 16 is K4's now.*

## Screens

View toggle, right-click entries, the inline mark symbol, the cable mark tool, the changed second-wire question and setting,
the Wires and Devices table columns.

## Data and commands

| What | How | Change |
|---|---|---|
| Colour by harness | Engine `HarnessAssignment` in the page painter's colour choice | MC-54 |
| Assign, insert inline, plug, put in cabinet | Commands of the Harness module by name (`ASSIGNHARNESS`, `INLINE`, `PLUGIN`, `PUTIN`) | MC-54 |
| Inline mark | A built-in symbol of the inline connector function | MC-56 |
| Cable mark | A sheet graphic bound to a cable (`SheetGraphic` with the cable's id in its extension data, or a new kind) - decided when built | MC-54 |
| Second-wire question | The existing setting and question, new answer | MC-54 |

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| SS-01 | wires in W1, W2, one unassigned | toggle on | three colours; print unchanged |
| SS-02 | A1 with X1, X2 | assign A1 to W2 | A1.X1 and A1.X2 in W2 by hand |
| SS-03 | 1023 drawn on page 3 | insert X20 | two drawings joined by the mark on page 3; one step |
| SS-04 | K3:87 has 1023 | draw a second wire, answer *Splice* | a splice with three wires; the page shows a dot |
| SS-05 | X10 pins 1-2 on page 1, 3-5 on page 2 | (draw) | each group shows where the other pins are; pins 6-12 are spare |
| SS-11 | F3 with a push-on on each tab, joined into F7 | join | F7 has both push-ons; one undo |
| SS-09 | 1023 split by X20 | open Wires | two rows, Harness W2 / W3, Run `W2-1023` / `W3-1023` |

## Open questions

- The cable mark's storage (a sheet graphic with extension data, or a kind of its own) is decided when it is built (H4); it
  stores nothing a cable does not already have.
