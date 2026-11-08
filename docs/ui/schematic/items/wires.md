> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.4** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md); old IDs (LY-, WS-, PN-, CMD-) are mapped in [README.md §5](../../README.md#5-id-scheme-and-old-ids).

# 08 — Wires: tool, automatic orthogonal routing, reshaping, follow-on-move

Current state (M5): click pin → (vertices) → pin; a corner is inserted for diagonal steps; vertices are stored
and fixed, so moving a symbol leaves a diagonal last leg; off-sheet ends, splice insertion, the second-wire
prompt and the pending cross-sheet flow exist.

Target: **QElectroTech-like conductors**. The path is computed automatically from the two pins and their
directions; it follows when parts move; the user can drag segments to reshape it; reset brings it back to
automatic.

---

## Wire tool (G1)

**Purpose.** Draw a wire between two pins (WR-06, WR-14). **Entry.** `W`, the ribbon, or a drag from a free pin in the
Select tool (WR-07). A page must be open. The free pins of the page stand out while it runs (SY-03).

| State | Event | Guard | Action | Next state | Preview / prompt |
|---|---|---|---|---|---|
| Idle | press | on a pin | it is the start | Drawing | — |
| Idle | press | on a drawn wire, not a pin | offer a splice | Asking | "Insert a splice on this wire?" |
| Idle | press | on paper | none | Idle | — |
| Idle | Esc | — | — | Select | — |
| Idle | Space | — | flip the first bend | Idle | Tool tab follows |
| Drawing | move | over a pin | — | Drawing | the route that pin will get |
| Drawing | move | no via point | — | Drawing | the route to the pointer, as a pin facing back toward the start |
| Drawing | move | via points | — | Drawing | the steps through them, to the pointer |
| Drawing | press | on another pin | `AddWire` + `AddWireGraphic`, one `Transaction`; Auto with no via point, else Manual | Idle, or Select when not Continuous | — |
| Drawing | press | on the start pin | none | Drawing | — |
| Drawing | press | on a drawn wire, not a pin | offer a splice | Asking | "Insert a splice on this wire?" |
| Drawing | press | on paper | a via point | Drawing | — |
| Drawing | press | the pin already has a wire | per *Second wire on a pin*: ask, allow, or splice | Asking, or as above | "Pin … already has wire …" |
| Drawing | Backspace | via points | the last one goes | Drawing | — |
| Drawing | Space | — | flip the first bend | Drawing | the step to the pointer redrawn; steps already clicked keep their corners |
| Drawing | Esc | — | drop the wire, nothing is written | Idle | — |
| Drawing | `O`, `L` | — | off-sheet end, pin list (M5-T11) | as those commands | — |
| Drawing | document changed elsewhere, undo or redo | — | drop the wire | Idle | — |
| Asking | answer Yes, on a wire | — | the splice goes in, its own undo step; its free third pin ends the wire being drawn, or starts one | Idle or Drawing | — |
| Asking | answer No, on a wire | — | counts as a press on paper | as that | — |
| Any | typed text | a transparent command | runs beside the tool | same | — |
| Any | typed text | another command | that command replaces the tool | — | — |

**Snap and constraints.** Pins attract within 8 px. A via point snaps as everywhere (grid, objects; Alt free); ORTHO pulls it
onto the row or column of the previous point. A step between via points is two legs, horizontal first unless flipped.
**Result.** One undo step per wire, "Add wire 14". A splice from a click is a step of its own, so one undo takes back the
wire and leaves the splice.
**Rejection.** The command's message on the Output line; the tool stays Idle.
**Acceptance.** Given three lamps, when `W` and clicks from pin to pin twice, then two Auto wires exist and the tool still
runs. Given a wire being drawn, when Esc, then nothing is written and the tool still runs; a second Esc gives Select.
**Tests.** `WireToolTests` (Canvas), `WireToolFlowTests` (App), `SelectAndMoveTests` (the drag from a pin).

## Off-sheet wire tool (4-click workflow)

**Purpose.** Interactively connect two pins across sheets (or on the same sheet) with explicit departure and arrival arrows (`OffSheetWireTool`).

| Stage | Event | Action | Next stage | Preview |
|---|---|---|---|---|
| `PickStartPin` | Click pin A | Records Pin A, sets leaving direction | `PlaceSourceArrow` | Rubberband wire from Pin A to cursor with departure arrow |
| `PlaceSourceArrow` | Click on sheet | Places departure arrow at point; Space/R rotates, M mirrors | `PlaceDestArrow` | Wire from Pin A to departure arrow remains visible; arrival arrow follows cursor |
| `PlaceDestArrow` | Click on target sheet | Places arrival arrow at point; Space/R rotates, M mirrors | `PickEndPin` | Arrival arrow stays placed; rubberband wire follows cursor to Pin B |
| `PickEndPin` | Click pin B | Emits `Transaction` with `AddWire` + 2 `AddWireGraphic`s; ends tool on all sheets | `Select` | Committed wires and cross-references on both sheets |
| Any | `Esc` | Cancels tool, clears previews across all open sheets | `Select` | — |

**Placed Arrow Manipulation.** Placed `OffSheetAnchor`s can be clicked/dragged to move, nudged with arrow keys, and turned with `Space`/`R`/`ROTATE` or `MIRROR`.

## Continue an off-sheet wire (G1)

**Purpose.** Finish on another page a wire broken off-sheet (M5-T11). **Entry.** Activating another page with a pending wire.

| State | Event | Guard | Action | Next state | Preview / prompt |
|---|---|---|---|---|---|
| Waiting | press | on paper, no arrow yet | it is the arrow's position | Waiting | — |
| Waiting | press | on a pin | one `Transaction`: the wire, an Auto drawing here, the drawing on the first page | Wire tool, Idle | — |
| Waiting | Esc, or another tool | — | the pending wire ends, nothing is written | Select or that tool | — |
| Waiting | `L` | — | pin list | as a pin | — |

**Result.** One undo step, on both pages. **Tests.** `CrossSheetWiringTests`.

---

## A. Routing model

### WR-01 Routing specification (document)
**Behaviour.** Write `docs/ui/schematic/items/routing.md` (part of this item): terms (stub, leg, segment,
bend, profile), the 16 direction cases, tie-breaking, the minimum stub length (2.5 mm = one grid), and
examples with drawings.
**Core.** none. **Check.** Owner reviews the examples.

### WR-02 Automatic orthogonal path (algorithm)
**Behaviour.** Given pin A (position, direction) and pin B (position, direction), return a polyline with only
horizontal/vertical segments that:
1. leaves A along its direction for at least the stub length, and enters B against its direction likewise;
2. uses the fewest bends (0–4), preferring a symmetric "Z" over an "L" when both are possible;
3. stays on the grid when both pins are on the grid;
4. never doubles back over itself;
5. is deterministic (same input → same path), so the PDF and the screen match.

A pure function in `Dcad.Canvas.Routing` (no Avalonia, no document mutation).
**Ref.** Q ("minimizes horizontal and vertical segments"). **Layer.** Canvas. **Core.** none.
**Tests.** A table test for all 16 direction pairs × relative positions (left/right/above/below/aligned/
overlapping), property tests (orthogonal, deterministic, stubs respected), benchmark (10 000 routes < 50 ms).
**Check.** A test sheet with every case drawn (snapshot) reviewed by the owner.

### WR-03 Auto vs manual wire graphics (model)
**Behaviour.** A wire drawing is either **Auto** (no stored vertices; the path is WR-02's result, computed when
the scene is built) or **Manual** (stored vertices = the user's profile). New wires are Auto. Dragging a
segment (WR-10) turns it Manual. *Reset routing* (Ctrl+K) turns it back to Auto.
**Ref.** Q (reset conductors, Ctrl+K). **Layer.** Canvas + Core. **Core.** ADR 0017 (`WireGraphic.Routing`; no migration,
CR-04: `vertices` in a file mean Manual, none mean Auto).
**Tests.** IO round-trip, scene builder uses the router for Auto.

### WR-04 Manual profile preservation
**Behaviour.** When an end of a Manual wire moves, the profile keeps its shape: the first/last segments
stretch, the inner segments stay where the user put them. If the profile can no longer be kept (an end moved
past the middle; the exact test is in [routing.md](routing.md)), the wire falls back to Auto and the Output
line says so.
**Ref.** Q (modified conductors keep their profile). **Layer.** Canvas. **Core.** none.
**Tests.** Profile tests for moves along x/y on both ends.

### WR-05 Obstacle avoidance (optional, D6)
**Behaviour.** The router avoids crossing symbol bodies (it may cross other wires). Implemented as an A*
search on the grid with costs for bends and length, used only when the simple path of WR-02 crosses a body.
A per-project setting can turn it off.
**Layer.** Canvas. **Core.** none. **Priority.** P5.
**Tests.** Routes around a box; performance within budget.

## B. Drawing a wire

### WR-06 Wire tool v2
**Behaviour.**
1. `W` / toolbar: free pins of the page show their marker (SY-03).
2. Click pin A (snap ring shows the hit).
3. Move: a live Auto path from A to the cursor (the cursor acts as a pin facing back toward A); over a free
   pin B the preview snaps to the final Auto path A → B.
4. Click pin B → the wire is created (one transaction) and the tool stays in WIRE for the next wire
   (continuous, like today).
5. Optional: clicking empty paper before B adds a **via point** (the wire becomes Manual through those points).
6. Backspace removes the last via point; Esc cancels the current wire (a second Esc leaves the tool).
7. Clicking on an existing wire instead of a pin offers *Insert splice here* (WR-14).

**Ref.** Q (create conductor between terminals). **Layer.** Canvas (`WireToolV2`), App.
**Core.** none (+ WR-03 field).
**Tests.** Tool tests: preview path equals the router; the via point makes the wire Manual; continuous mode.
**Check.** Draw 5 wires in a row without leaving the tool.

### WR-07 Wire from a pin by dragging
**Behaviour.** In select mode, press on a free pin and drag: a wire starts (no need to press W); release on
another pin = wire created; release on empty paper = cancelled (or a dangling end if WR-24 is enabled).
**Ref.** common in schematic tools (KiCad/QET-like). **Layer.** Canvas. **Core.** none.
**Check.** Drag from E1.1 to F1.2.

## C. Follow on move

### WR-08 Live re-route while dragging
**Behaviour.** While a symbol is dragged (SE-03), the wires attached to it are re-routed every frame:
Auto wires are recomputed; Manual wires use WR-04. The preview lives in `InteractionState`; release commits
the symbol move and any Manual wire profile updates in **one** transaction.
**Layer.** Canvas. **Core.** none.
**Tests.** A drag of one symbol with 3 wires produces one transaction; Auto graphics are not rewritten
(they have no vertices). **Check.** Drag the relay: wires follow at 90° in real time.

### WR-09 Moving several symbols
**Behaviour.** Wires *between* two moved symbols move rigidly (vertices translated); wires from moved to
fixed symbols re-route. **Layer.** Canvas. **Core.** none. **Tests.** Mixed selection case.

## D. Reshaping

### WR-10 Segment handles
**Behaviour.** A selected wire shows a handle (small square) in the middle of every inner segment. Dragging
a handle moves that segment perpendicular to itself (a horizontal segment moves up/down), keeping its
neighbours connected; the wire becomes Manual. The first/last stub segments have no handle.
**Ref.** Q ("press on a blue control point and drag it horizontally or vertically").
**Layer.** Canvas. **Core.** none (+ WR-03).
**Tests.** Dragging a segment keeps orthogonality and the connections. **Check.** Pull a wire around a label.

### WR-11 End handles (reconnect)
**Behaviour.** A selected wire shows a handle at each end. Dragging an end onto another free pin reconnects
that end (`ReconnectWireEnd` exists); dropping elsewhere snaps back. The second-wire prompt applies when the
target pin already has a wire.
**Layer.** Canvas/App. **Core.** none. **Check.** Move the end of wire 1003 from K1.30 to K1.87.

### WR-12 Reset routing
**Behaviour.** Ctrl+K / context menu *Reset routing* on the selected wires (or all wires of the page when
nothing is selected, after asking) → Auto.
**Ref.** Q (Ctrl+K). **Layer.** App. **Core.** none (+ WR-03). **Check.** Reshape, then reset.

### WR-13 Add/remove a bend
**Behaviour.** Context menu on a segment: *Add bend here* (splits the segment into a step) and *Remove
bend* on a handle (merges segments when possible).
**Layer.** Canvas. **Core.** none. **Priority.** P5. Not built in U3.4 (SR-WIRE-09, SR-WT-05 stay off).

## E. Appearance and labels

### WR-14 Splice on a wire
**Behaviour.** Click a wire with `SP` (exists) or click a wire during the wire tool: insert a splice dot there
and continue the new wire from the splice's third pin. The splice symbol is the SY-10 dot.
**Layer.** App. **Core.** none.

### WR-15 Junction dots
**Behaviour.** Where a splice symbol connects ≥ 3 wire drawings, the dot is the splice symbol itself; two
wires crossing without a splice never get a dot (there is no implicit connection, ADR 0001).
**Layer.** Canvas. **Core.** none.

### WR-16 Wire number label
**Behaviour.** The wire number is drawn along the longest horizontal segment (else the longest segment),
centred, 1 mm above the line, rotated with the segment. It can be dragged along the wire (offset stored in
`Wire.Ext["dcad.ui.label"]`). View ▸ Show wire numbers toggles it.
**Ref.** Q (conductor text), E (wire numbers on connections). **Layer.** Canvas. **Core.** Ext.
**Tests.** Placement rules. **Check.** Numbers sit on the wires and follow them when parts move.

### WR-17 Wire colour and CSA display
**Behaviour.** Option *Show wire colours*: the wire line uses its colour (from the colour table; two-colour
codes as a dashed pattern). Option *Show CSA/colour text*: `0.5 RD` next to the number.
**Layer.** Canvas. **Core.** none. **Check.** Toggle; colours match the colour table.

### WR-18 Selected and hovered wires
**Behaviour.** Hover: highlight; selected: thicker highlight line with handles (WR-10/11); the selected
wire's pins are emphasised.
**Layer.** Canvas. **Core.** none.

## F. Productivity

### WR-19 Wire properties popup
**Behaviour.** Ctrl+E or double-click on a wire: the properties dialog (DL-03); the Properties panel edits
it inline (exists).
**Ref.** Q (Ctrl+E). **Layer.** App. **Core.** none.
*Built in U3.4:* a double-click on a wire or a symbol shows the Properties panel, as Ctrl+E does; the dialog itself is DL-03 (U3.10).

### WR-20 Apply to the whole net
**Behaviour.** In wire properties: *Apply colour/CSA to all wires of this net* (Q: "apply to all conductors of
this potential").
**Ref.** Q. **Layer.** App (derived nets). **Core.** none.

### WR-21 Place-to-connect (optional)
**Behaviour.** Setting (off by default): when a placed/dropped symbol has a free pin exactly facing a free
pin of another symbol on the same row/column with nothing between them, offer to create the wire (a
button in the status bar "Connect 2 pins?"). This is explicit creation (commands), not inferred
connectivity.
**Ref.** E (autoconnect), adapted to ADR 0001. **Layer.** App/Canvas. **Core.** none. **Priority.** P6.

### WR-22 Bus / parallel wires
**Behaviour.** Select n free pins in a column on symbol A and n on symbol B: *Connect in order* creates n wires,
routed in parallel.
**Layer.** App. **Core.** none. **Priority.** P6.

### WR-23 Off-sheet ends polish
**Behaviour.** Off-sheet arrows get a real arrow symbol with the target text (XR-02); clicking the arrow's text
jumps to the target page (XR-05). The pending cross-sheet flow (M5-T11) uses the v2 tool.
**Layer.** Canvas/App. **Core.** none.
*Built in U3.4:* the pending flow draws the v2 way (an Auto drawing on the page that continues it). The arrow symbol and the jump from its text are XR-02 and XR-05, built with the other cross-references in U3.8.

### WR-24 Dangling wire end (decision needed)
**Behaviour.** QElectroTech allows conductors that end in the air; dcad wires always connect two pins
(ADR 0001). Proposal: **not supported**; releasing on empty paper cancels. Recorded so it is a conscious
decision.
