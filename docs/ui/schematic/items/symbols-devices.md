> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.2** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md); old IDs (LY-, WS-, PN-, CMD-) are mapped in [README.md §5](../../README.md#5-id-scheme-and-old-ids).

# 07 — Symbols and devices: drawing standard, pins, texts, library symbols, placing

Current state (M5): only the relay part has drawn symbols (coil, contact); every other part gets a generated
20 mm-wide box with pins every 5 mm drawn as 1.5 px dots; no tag or pin numbers are shown; placing is by
`PD TAG` or a double-click in the Project panel, followed by a click.

---

## A. Symbol drawing standard

### SY-01 Symbol geometry rules
**Behaviour.** All library symbols follow one rule set (documented in `docs/16-drawing-standard.md`,
written as part of this item):
- drawn on a **5 mm** pin pitch; every connection point lies on the 2.5 mm grid when the insertion point
  does;
- the insertion point is the first pin (or the symbol centre for symmetric symbols), on the grid;
- the body is drawn with 0.35 mm lines (VS-03); pins are **stubs** 2.5 mm long, perpendicular to the body
  edge, ending in the connection point;
- typical body sizes: two-pin passive 10 × 5 mm, relay coil 10 × 5 mm, contact 5 × 10 mm, lamp ⌀ 7.5 mm,
  ECU box n × 5 mm high;
- texts: tag at the upper left outside the body, pin numbers next to each stub inside the stub length,
  2.5 mm font.

**Ref.** IEC 60617; both tools follow it. **Layer.** docs + library JSON. **Core.** none (`SymbolDef`
primitives and `SymbolPinAnchor` exist).
**Check.** The owner approves the written standard with a sample sheet.

### SY-02 Connection points with direction
**Behaviour.** Every pin anchor has a direction (outward normal: Left/Right/Up/Down). The router (WR-02)
leaves a pin in that direction. The generated symbols (SY-07) assign directions by side.
**Layer.** Canvas (generator) and library data. **Core.** none (`SymbolPinAnchor.Direction` exists).
**Tests.** Every symbol in the bundled library has a direction for every pin and the stub ends on the grid.

### SY-03 Pin rendering
**Behaviour.** A pin = the stub line (part of the symbol) + a connection point:
- unconnected pin: a small open circle ⌀ 1 mm at the stub end (always visible, so open pins stand out);
- connected pin: no marker (the wire continues the stub);
- hovered pin (any tool): a ring ⌀ 2 mm, highlight colour, plus the CV-11 tooltip;
- during the wire tool: all free pins of the page show their open circle more strongly.

Sizes in mm scale with zoom, with a minimum of 4 px on screen for the hover ring.
**Ref.** both. **Layer.** Canvas (renderer, scene). **Core.** none.
**Tests.** Snapshot; the connected/unconnected state is derived from the document.
**Check.** Pins are easy to see and to hit at 100 % zoom.

### SY-04 Hit areas
**Behaviour.** A pin is hit within 8 px of its connection point (exists for snap); a symbol body is hit
within its outline plus 2 px; thin bodies (contacts) get a minimum 3 mm hit width.
**Layer.** Canvas. **Core.** none. **Tests.** Hit-test table.

### SY-05 Rotation and mirroring of symbols
**Behaviour.** Rotation in 90° steps and horizontal mirror (exist); **texts stay upright** (they are
re-placed, not rotated upside down); pin numbers stay readable. Vertical mirror = mirror + 180°.
**Ref.** E (rotation by variants; texts readable). **Layer.** Canvas (scene builder). **Core.** none.
**Tests.** Snapshot of the 8 orientations.

## B. Library symbols (content)

### SY-06 Symbol set — power and protection
Battery (single and multi-cell), fuse (blade), fusible link, circuit breaker, ground: chassis/body,
signal/electronic, earth. **Layer.** library JSON. **Core.** none. **Check.** Owner approves a symbol sheet.

### SY-07 Generated symbol upgrade
**Behaviour.** Parts without a drawn symbol get a generated one that looks intentional: a rectangle with the
part's short name inside, pins on left/right by port (inputs left, outputs right, power top/bottom when
`PinFunction` says so), stubs, pin numbers and pin names.
**Layer.** Canvas (`DefaultSymbolGenerator` v2, new class; the old one stays until accepted).
**Core.** none.
**Tests.** Generator tests (pins on grid, directions, no overlap with names). **Check.** An ECU with 48 pins
looks like a pinout box.

### SY-08 Symbol set — switching
Relay coil, NO/NC/changeover contacts (relay parts with `coil`/`contact` symbols), toggle switch, push
button, rotary/headlamp switch (multi-position), ignition switch. **Core.** none.

### SY-09 Symbol set — loads
Lamp, LED, horn, motor (wiper, window), heater, resistor, diode, capacitor, solenoid, speaker.

### SY-10 Symbol set — connection
Splice (filled dot ⌀ 1.5 mm), inline connector (pin/socket pair, split into the M/F halves as two symbols),
connector pin view (one symbol per cavity, PinSubset), terminal, ground point (one pin per symbol,
multi-instance, done in M5-T11 — gets its real drawing here), shield/twist marks.

### SY-11 Symbol set — electronics and networks
ECU/controller box (sectioned by port, title on top), sensor (2/3-wire), CAN node marker, termination
resistor.

## C. Texts on symbols

### SY-12 Tag text
**Behaviour.** The device tag is drawn next to every symbol of the device (the upper left by default; the
template position comes from the symbol definition). The tag can be dragged to another place (stored per
symbol in `SymbolInstance.Ext["dcad.ui.text.tag"]` as an offset); *Reset text positions* restores it.
Tag display `K1` or `-K1` (D4).
**Ref.** both. **Layer.** Canvas. **Core.** Ext.
**Tests.** Scene builder places the tag; offset round-trips. **Check.** Drag the tag of K1, save, reopen.

### SY-13 Pin numbers and pin names
**Behaviour.** Pin numbers (30, 87, 85, 86, 1, 2) next to each stub; pin names (e.g. "IGN") optionally
inside the body for boxes. View ▸ Show pin numbers toggles all of them (setting saved per project).
CR-19: each pin's number and name is a text of the placed symbol - dragged on its own, hidden per symbol (Properties ▸
Texts ▸ Pin numbers / Pin names, or right-click ▸ Hide this text).
**Layer.** Canvas. **Core.** none (data in PinDef). **Check.** Toggle pin numbers.

### SY-14 Device texts (CR-19: any of them, no line limit)
**Behaviour.** Replaced by CR-19: a placed symbol shows any of its device's texts - tag, value, description, part number,
maker, location, every attribute of its part with its unit - each one shown or hidden (Properties ▸ Texts), dragged on its
own, turned to 90° (right-click ▸ Turn this text 90°). The part says which show by default (component editor ▸ Texts on
the page); a text without an anchor of its own goes in a column under the tag.
CR-21: each text has a style - height, font (built in), colour, bold, italic - and a direction (0°/90°/180°/270° on the page):
right-click ▸ *Format this text…* for the selection or every text of its kind; the part sets its look per kind (component editor
▸ Text styles), the project its heights (Settings ▸ Drawing); `SymbolTextFields.StyleOf` resolves the three.
CR-22: a click on a text picks it (R turns it, not its symbol); a double click opens *Text properties* - font (Inter, Roboto
Condensed, JetBrains Mono), height, bold, italic, colour, frame, mask, direction, offset from its default place, a preview, and
where it applies (this text, its kind on the symbol or the page, the project's look of the kind); *Reset to default*.
**Layer.** Canvas (`SceneBuilder` through Core `SymbolTextFields`). **Core.** `SymbolInstance.Texts`, `Part.ShownTexts`, `Part.TextStyles`, `DrawingSettings.TextStyles`, `TextStyle`.

### SY-15 Text collision avoidance (light)
**Behaviour.** When the default tag position overlaps a wire or another text, try the other three default
positions (above/below/left/right) before giving up.
**Layer.** Canvas. **Core.** none. **Priority.** P5.

### SY-16 Relay contact image
**Behaviour.** Under a relay coil symbol, a small table lists the contacts of that relay with their
location: `30-87 → 2.4C` (the coil/contact cross-reference already computed in the Engine).
**Ref.** E (contact image). **Layer.** Canvas (from the cross-reference set). **Core.** none.
**Check.** Coil on page 1, contact on page 2: the coil shows the contact location.
*Replaced by MD-04 (contact image v2, spare contacts) in S2c, CR-09.*

## D. Placing devices

### SY-17 Placement preview
**Behaviour.** In placement (PD, drag from a navigator, paste) the symbol follows the cursor as a ghost,
snapped by its insertion point; free pins near existing free pins show a "will connect?" hint only if
WR-21 (place-to-connect) is on. Space/R rotates, M mirrors, Tab cycles the device's symbol variants
(coil ↔ contact, like EPLAN Tab), Esc cancels.
**Ref.** E (Tab browses variants, Backspace chooses another symbol), Q (drag from collection).
**Layer.** Canvas/App. **Core.** none. **Check.** PD K1, Tab to switch coil/contact, Space to rotate, click.

### SY-18 Drag or pick from the device navigator
**Behaviour.** Click or select a device (particularly an unplaced device ○) in the Project/Design Device list,
or click its Place button / Enter, or drag it onto the page: the symbol is picked into hand immediately.
Moving over the canvas displays the placement preview (ghost); Space/R rotates, M mirrors, Tab cycles roles,
click places. Devices already placed can be placed again (another symbol; for ground points, a new pin — M5-T11).
**Ref.** Q (drag from collection), E (device navigator, "place"). **Layer.** App. **Core.** none.
**Check.** Pick or drag E1 from the navigator onto page 2.

### SY-19 Place from the part library
**Behaviour.** Click or select a part in the Part library panel (PN-07), or press Enter, or click the Place
button, or drag it: the part is immediately armed into hand (`PlaceSymbolTool`) without requiring an OS drag.
Over the canvas, the ghost preview follows the cursor; Space/R rotates, M mirrors, Tab cycles roles/variants
BEFORE placing the first symbol; click places with next suggested tag in one undo step for the new device +
symbol. Continuous placement continues for repeated placements (SY-20) until Esc.
**Ref.** Q (drag element from the collection). **Layer.** App. **Core.** none.
**Check.** Click a lamp part in Parts: move to canvas, press Space to rotate, click to place E3.

### SY-20 Repeat placement
**Behaviour.** After placing, the tool stays active for the *same part* with the next tag (E3, E4…) until Esc
(Q: "clicking again adds more elements"). A setting can return to Select after one placement (the current
behaviour).
**Ref.** Q. **Layer.** App. **Core.** none.

### SY-21 Device status icons
**Behaviour.** In navigators and the Devices grid: ✓ placed and fully connected, ⚠ unconnected pins,
○ not placed (07-ui-ux.md section 5), with a tooltip listing the open pins.
**Layer.** App (derived from document + nets). **Core.** none.

### SY-22 Symbol properties
**Behaviour.** Properties of a selected symbol: device (link), symbol variant (drop-down of the part's
symbols), shown pins (for split symbols), position, rotation, mirror, tag position reset, show
description/part text.
**Layer.** App. **Core.** a new small command `SetSymbolVariant` (changes `SymbolInstance.SymbolId`; no
format change — the field exists). No such command exists today (checked 2026-10-22).

## E. Place symbol tool (G1)

**Purpose.** Put one symbol of a device on the page (SY-17…SY-20).
**Entry.** `PD TAG [role]`, the Project tab (double-click), a drag from a navigator (*device source*), or a drag from
the Parts tab after its quick popup (*part source*). A page must be open.

| State | Event | Guard | Action | Next state | Preview / prompt |
|---|---|---|---|---|---|
| Ghost | move | — | snap the insertion point | Ghost | ghost at the point; "Click to place K1" |
| Ghost | left click | device source | `PlaceSymbol` | Select | — |
| Ghost | left click | part source | `AddDevice` + `PlaceSymbol` in one `Transaction`, take the next free tag | Ghost | "Click to place E4" |
| Ghost | left click | the command is rejected | show its message | Ghost | ghost unchanged |
| Ghost | Space or R | — | rotate the ghost +90° | Ghost | ghost rotated |
| Ghost | M | — | mirror the ghost | Ghost | ghost mirrored |
| Ghost | Tab | the part has more than one role | next role | Ghost | ghost of that role, name in the prompt |
| Ghost | Tab | one role | none | Ghost | — |
| Ghost | Esc | — | drop the ghost; nothing is written | Select | — |
| Ghost | right click | — | the page's context menu; the tool stays | Ghost | — |
| Ghost | Enter, Backspace, Delete, drag | — | none (a press is a click) | Ghost | — |
| Ghost | typed text | a transparent command (ZOOM, NEXTPAGE) | runs beside the tool | Ghost | — |
| Ghost | typed text | another command | that command replaces the tool; R and M are this tool's keys on the page, so a command starting with them is typed in the command box | — | — |
| Ghost | focus loss, pointer leaves | — | hide the ghost | Ghost | shown again on the next move |
| Ghost | page changes | — | the tool stays on the page it was armed on; returning shows it again | Ghost | — |
| Ghost | document changed elsewhere | the device is gone | end the tool, say why | Select | "K1 no longer exists" |
| Ghost | undo or redo | the device still exists | applied; nothing in hand is lost, unlike a gesture in progress | Ghost | — |

**Snap and constraints.** The insertion point snaps to the grid (Alt = free); pins do not attract a placed symbol.
**Result.** One undo step per click, described "Place symbol K1".
**Rejection.** The command's message on the Output line; the tool and its ghost stay.
**Acceptance.** Given K1 with coil and contact, when `PD K1`, Tab, Space and a click, then the contact is placed
turned 90° and the tool returns to Select. Given a lamp part dragged from the Parts tab, when two clicks and Esc,
then E3 and E4 exist, and two undos remove them.
**Tests.** `PlaceSymbolToolTests` (Canvas), `SheetEditorViewModelTests` (App).
