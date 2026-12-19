> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.3 (SE-01..SE-06), U3.5 (SE-07..SE-20)** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md); old IDs (LY-, WS-, PN-, CMD-) are mapped in [README.md §5](../../README.md#5-id-scheme-and-old-ids).

# 06 — Selection and editing: select, drag-move, rotate, mirror, copy/paste, align, delete

Current state (M5): click selects; window selection exists in `SelectTool`; MOVE (`M`) moves by base
point → destination; ROTATE/MIRROR act on the selection; Delete with a prompt for devices; the selection is
shared between views by entity id.

The big change: **move by dragging** in the default (select) mode, with wires following and re-routing
(WR-08) — the QElectroTech way.

---

## Select tool (G1)

**Purpose.** The default tool: pick, box and drag the selection (SE-01…SE-05; `SelectTool`, not renamed as SE-01 first
proposed: it is still the one tool that selects).
**Entry.** Esc from any other tool, SELECT, the ribbon's Select button. A page must be open.

| State | Event | Guard | Action | Next state | Preview / prompt |
|---|---|---|---|---|---|
| Idle | press | on a grip of a selected wire, no Shift or Ctrl | remember the grip | Segment or WireEnd | — |
| Idle | press | on a drawn tag or second line | remember the text | Text | — |
| Idle | press | on a wire's number | remember it | WireLabel | — |
| Idle | press | otherwise | remember what is under it | Pressed | — |
| Idle | move | — | hover outline; the cursor is the move cursor over a movable item | Idle | tooltip after 500 ms |
| Idle | Esc | — | clear the selection | Idle | — |
| Idle | arrow | something movable is selected, no Ctrl | nudge (SE-06) | Idle | — |
| Idle | arrow | nothing is selected, no modifier | pan the view | Idle | — |
| Idle | right press | — | select the item if it is not selected yet, then the context menu (SH-28) | Idle | — |
| Pressed | release | travelled under 4 px, on an item | select it; Shift adds, Ctrl toggles | Idle | — |
| Pressed | release | travelled under 4 px, on paper | clear the selection; with Shift or Ctrl keep it | Idle | — |
| Pressed | move or release | 4 px or more, on a free pin | begin a wire from it (WR-07) | Wire | the route to the pointer |
| Pressed | move or release | 4 px or more, on a selected item, or a movable one | select it first (Shift or Ctrl keep the rest); the targets are not empty | Move | ghost |
| Pressed | move or release | 4 px or more, otherwise (paper, an unselected wire, a symbol's text not on its body) | — | Box | rectangle |
| Box | move | — | — | Box | left to right solid (window), right to left dashed (crossing) |
| Box | release | — | select what it holds: alone, added with Shift, toggled with Ctrl | Idle | — |
| Move | move | — | new delta | Move | ghost: symbols, wires, outlines; Δ on the status bar |
| Move | release | the delta is not zero | one `MoveSheetItems` | Idle | — |
| Move | release | the delta is zero | none | Idle | — |
| Wire | move | — | — | Wire | the route; free pins stand out |
| Wire | release | on another pin | as the Wire tool ends a wire | Idle | — |
| Wire | release | anywhere else | nothing is written (WR-24) | Idle | — |
| Segment | move | 4 px or more | across itself, to the grid unless Alt; a place that would break the path is not taken | Segment | the reshaped path |
| Segment | release | moved across itself | `SetWireRouting` Manual with the new vertices | Idle | — |
| Segment | release | dragged, not across itself | nothing is written | Idle | — |
| Segment, WireEnd | release | travelled under 4 px | as a click on what is under it; beside the wire the selection stays | Idle | — |
| WireEnd | move | 4 px or more | — | WireEnd | what a release would draw: a Manual wire's kept shape on a pin, else the route to the pin or pointer |
| WireEnd | release | on another pin | `ReconnectWireEnd` + the drawing, one `Transaction`; a pin with a wire asks first | Idle | "Pin … already has wire …" |
| WireEnd | release | anywhere else | it snaps back, nothing is written | Idle | — |
| WireLabel | move | 4 px or more | — | WireLabel | outline at the place along the wire nearest the pointer |
| WireLabel | release | 4 px or more | `SetExtensionData` on the wire's drawing, its offset along it (WR-16) | Idle | — |
| WireLabel | release | under 4 px | as a click on its wire | Idle | — |
| Text | move | — | — | Text | outline of the text |
| Text | release | 4 px or more | `SetExtensionData` with the new offset (SY-12) | Idle | — |
| Text | release | under 4 px | as a click on its symbol | Idle | — |
| Pressed, Box, Move, Text, Wire, Segment, WireEnd, WireLabel | Esc | — | end the gesture, nothing is written, the selection stays | Idle | — |
| Pressed, Box, Move, Text, Wire, Segment, WireEnd, WireLabel | right press | — | as Esc | Idle | — |
| Pressed, Box, Move, Text, Wire, Segment, WireEnd, WireLabel | pointer capture lost, tab hidden | — | as Esc | Idle | — |
| Pressed, Box, Move, Text, Wire, Segment, WireEnd, WireLabel | document changed elsewhere, undo or redo | — | as Esc: the ghost was built on the old document | Idle | — |
| Any | Enter, Space, Tab, Backspace, Delete, typed text | — | as the command line and CV-03 take them; Delete and a command that changes the document end a gesture as above | — | — |

**Snap and constraints.** A move snaps what was grabbed to the grid, not the pointer: the pin under the press, else the
insertion point of the item (an off-sheet arrow's position). No object snap and no marker during a drag. Alt: no snap, again
on the next move after it is released. Shift or ORTHO: along the larger axis, checked on every move.
**Result.** One undo step per drag, described "Move symbol", "Move 3 symbols", "Move 4 items". A wire whose every pin end
is on a moved symbol moves with it and keeps its shape; a wire to a fixed symbol re-routes, or keeps its profile if it is
Manual (WR-04, WR-08, WR-09). A wire by itself does not move.
**Rejection.** The command's message on the Output line; nothing moves, the selection stays.
**Acceptance.** Given two lamps, when one is clicked and the other Shift-clicked, then both are selected; Ctrl-clicking the
first leaves the second. Given a wire partly inside a box, then a window leaves it and a crossing takes it. Given a relay
dragged 20 mm, then one undo puts it back; with Esc during the drag nothing moves and it stays selected.
**Tests.** `SelectAndMoveTests` (Canvas), `MoveAndNudgeTests` (App).

## Move tool (G1)

**Purpose.** MOVE: from a base point to a destination, without pressing on the selection.
**Entry.** `MOVE` or `M`, the ribbon. Something movable should be selected; with nothing, a click does nothing.

| State | Event | Guard | Action | Next state | Preview / prompt |
|---|---|---|---|---|---|
| Waiting | press | — | the base point; the targets from the selection | Moving | — |
| Moving | move | there are targets | new delta, from the snapped pointer | Moving | ghost and a line from the base point; Δ on the status bar |
| Moving | release | the delta is not zero | one `MoveSheetItems` | Waiting | — |
| Moving | release | the delta is zero, or no targets | none | Waiting | — |
| Moving | Esc | — | nothing is written | Select | — |
| Waiting | Esc | — | — | Select | — |
| Any | document changed elsewhere, undo or redo | — | the gesture ends, nothing is written | Waiting | — |

**Snap and constraints.** The pointer snaps as everywhere (grid, objects; Alt free). ORTHO: along the larger axis.
**Result.** As the Select tool's move. **Rejection.** The same.
**Acceptance.** Given a selected lamp, when `M`, a press at one grid point and a release at another, then it moves by the
difference, one undo step. **Tests.** `MoveToolTests` (Canvas).

---

### SE-01 Click selection rules
**Behaviour.**
- Click an item: select it only. The topmost item wins; texts/pins of a symbol select the symbol unless
  the text is "detachable" (SY-12 text drag).
- **Shift+click:** add to the selection. **Ctrl+click:** toggle the item.
- Click empty paper: clear the selection.
- Double-click a symbol: open its device properties (DL-01). Double-click a wire: wire properties (DL-03).
  Double-click a text: edit it in place (TX-02).

**Ref.** both. **Layer.** Canvas (`SelectTool` rewrite as `SelectMoveTool`). **Core.** none.
**Tests.** Tool tests for each modifier. **Check.** Shift/Ctrl combinations.

### SE-02 Window and crossing selection
**Behaviour.** Dragging on empty paper draws a rectangle. **Left → right** = *window* (solid blue): only
items completely inside are selected. **Right → left** = *crossing* (dashed green): items touching it are
selected. Shift/Ctrl modify as in SE-01.
**Ref.** AutoCAD and EPLAN habit. **Layer.** Canvas. **Core.** none.
**Tests.** Window vs crossing with a wire partly inside. **Check.** Select two symbols with a window, then a
wire with a crossing.

### SE-03 Drag to move
**Behaviour.** Press on a selected item (or an unselected one, which selects it first) and drag: the
selection moves with the cursor, snapped to the grid by the item's insertion point (or the grabbed pin when
a pin is grabbed). A semi-transparent ghost shows the new position; wires attached to moved symbols
re-route live (WR-08). Release = one `MoveSheetItems` command = one undo step. Esc while
dragging cancels. A drag shorter than 4 px is a click, not a move.
**Ref.** Q. **Layer.** Canvas (tool), App (command). **Core.** `MoveSheetItems` (CMD-MOVEITEMS).
**Tests.** Drag produces one transaction; the ghost and live routes are in `InteractionState` only.
**Check.** Drag the relay around: its wires follow at 90°; Ctrl+Z puts it back in one step.

### SE-04 Free move (no snap)
**Behaviour.** Holding Alt during the drag moves without grid snap (D2). Releasing Alt mid-drag snaps again.
**Layer.** Canvas. **Core.** none. **Check.** Alt-drag by a non-grid amount.

### SE-05 Constrained move
**Behaviour.** ORTHO (F8) on, or Shift held *during* a drag: the move is constrained to horizontal or
vertical (whichever is larger).
**Layer.** Canvas (existing `MoveTool.Ortho` logic reused). **Core.** none.

### SE-06 Keyboard nudge
**Behaviour.** Arrow keys move the selection by one grid step; Shift+arrow by 10 steps; Alt+arrow by 0.5 mm.
Consecutive nudges within 1 s merge into one undo step.
**Ref.** Q (move text with the arrows). **Layer.** App/Canvas. **Core.** `DocumentStore.ExecuteMerged` joins the last
undo step, so a merged nudge raises one document change rather than an undo and a redo of the sum.
**Tests.** Merging rule. **Check.** Nudge 5×, undo once: back at the start.

### SE-07 Rotate
**Behaviour.** **Space** (Q) or **R** rotates the selection 90° counter-clockwise around the centre of its
bounding box (a single symbol: around its insertion point); Shift+Space rotates clockwise. It works while
dragging and while placing. Wires re-route.
**Ref.** Q (Space), E (rotation in 90° steps). **Layer.** Canvas/App. **Core.** none (`RotateSymbols`;
group rotation = rotate + move per symbol in one transaction).
**Check.** Rotate two symbols as a group: they rotate about their common centre.
*Built in U3.5a:* **R** (the `ROTATE` command) and **Space** rotate the selection 90° counter-clockwise, in one step (`TurnSymbols`); the centre is the bounding box of the group, on the 2.5 mm grid so every pin stays on it, and a single symbol turns about the centre of its own drawing (S9, owner: it turns in place, its texts with it; the centre is
taken to the nearest grid point or grid-square middle, the points a quarter turn keeps the grid on). A Manual wire with both ends on turned symbols turns with them; with one end it goes back to Auto, and Output says how many. Not built: Shift+Space (clockwise has `RotateSelection(clockwise: true)` only), rotating while a drag is running.

### SE-08 Mirror
**Behaviour.** **M** while placing/dragging, or the `MI` command/menu, mirrors horizontally around the
selection centre; Shift+M mirrors vertically (once SY-05 supports it).
**Layer.** Canvas/App. **Core.** none (horizontal exists; vertical = mirror + rotate 180).
*Built in U3.5a:* **M** (the `MIRROR` command) mirrors the group across the vertical line through the centre of its bounding box (the same centre and wire rules as SE-07); a turned symbol's rotation flips with it, so it looks mirrored on the page. Not built: Shift+M (vertical).

### SE-09 Delete
**Behaviour.** *Changed by CR-06 (U3.4b).* Del (and `DELETE`) deletes the selection for real, with no question:
a symbol goes with the wires drawn to it, and a device whose last symbol goes is deleted with all its wires (a device
still drawn by another symbol stays). Wires: delete the wire (all its drawings). Wire *segment* selected: delete the
wire. Labels/texts/shapes: delete them. The Devices and Wires tables delete their selected rows with Del. One undo
step each. **Shift+Del** (the `DELETEDEVICE` command, built in U3.5a) deletes the devices of the selected symbols even when they have other symbols.
**Layer.** App. **Core.** none. **Check.** Del vs Shift+Del on a symbol.

### SE-10 Copy, cut, paste
**Behaviour.** Ctrl+C copies the selection (symbols, the wires *between* the selected symbols, texts,
labels, shapes) to an internal clipboard (also as text for other apps). Ctrl+V starts a paste preview
following the cursor; click to place. Pasted devices get new tags (the tag suggester), pasted wires new
numbers. Ctrl+X = copy + delete. Paste on another page or project works.
**Ref.** Q (copy/cut/paste). **Layer.** App/Canvas. **Core.** none (composition of commands).
**Tests.** Paste of 2 symbols + 1 wire: new devices, a new wire between them, nothing linked to the
originals. **Check.** Copy the lamp circuit, paste it twice.
*Built in U3.5b:* Ctrl+C / Ctrl+X / Ctrl+V (and `COPY`, `CUT`, `PASTE`, the ribbon items) with an internal clipboard (`SheetClipboard`, kept for every page and project of the app): the selected symbols with their devices, the wires drawn between them (both ends on copied symbols), the selected labels (a label keeps its wire only when that wire was copied) and texts. Ctrl+V arms `PasteTool`: the copy follows the pointer as a ghost held by its centre on the grid, a click pastes it, Esc ends. A paste is one undo step: a new device for each copied device with the next tag (`DeviceTagSuggester`), a new wire for each copied wire with the next number, nothing linked to the originals; the copy is left selected. Ctrl+X = copy + `DELETE`. Not built: the copy as text for other apps; a wire that ends on a symbol that was not copied is not copied; a cut leaves the device in the project when another symbol draws it, so its paste makes a second device.
*Mended 2026-12-19 (owner's review of the workspace):* shapes are copied, cut and pasted too; a paste into another project brings
the parts (with symbols, function types, product groups), locations, colours and variant options that project lacks (Core
`BringDefinitions`, in the paste's undo step; what the project has itself is never replaced); pasted wires get twisted and shield
groups of their own.

### SE-11 Paste multiple
**Behaviour.** Edit ▸ Paste multiple… asks for the count and the offset (dx, dy) and creates an array.
**Ref.** Q (multiple paste). **Layer.** App. **Core.** none.
*Built in U3.5b:* the `PASTEMULTIPLE` command asks `N dx,dy` (typed, not yet a dialog - DL-*, U3.10): N more copies of the clipboard, the k-th at k times the offset, one undo step.

### SE-12 Duplicate
**Behaviour.** Ctrl+D = copy + paste at +10 mm/+10 mm immediately (no preview), selecting the copy.
**Layer.** App. **Core.** none. *Built in U3.5b* (`DUPLICATE`; the clipboard is left as it was).

### SE-13 Align and distribute
**Behaviour.** With ≥ 2 symbols selected: align left/centre/right/top/middle/bottom (by insertion point or
by bounding box, a setting), distribute horizontally/vertically with equal spacing. One undo step.
**Layer.** App. **Core.** none. **Check.** Align three lamps on a row.
*Built in U3.5c:* the `ALIGN` command (alias `AL`, ribbon Align) asks for one key - **L**eft, **C**entre, **R**ight, **T**op, **M**iddle, **B**ottom, distribute **H**orizontally / **V**ertically - and runs `AlignSymbols`, one step. It lines up by insertion points (not bounding boxes, so every symbol stays on the pin grid); a middle or an even space lands on the 2.5 mm grid; distributing needs three symbols and keeps the two outermost; a locked symbol stays but still counts for the edges; the Manual wires of a symbol that moves go back to Auto and Output says how many.

### SE-14 Select similar / select connected
**Behaviour.** Context menu: *Select all symbols of this device*, *Select wires of this net*, *Select all
of this part*.
**Layer.** App (uses derived nets). **Core.** none.
*Built in U3.5c:* `SELECTDEVICE` (every symbol on the page of the selected devices) and `SELECTSAME` (every symbol on the page whose device has the same part; ribbon Select same), in the context menu; *Select wires of this net* is the existing `HIGHLIGHTNET`.

### SE-15 Z-order
**Behaviour.** Bring to front / Raise / Lower / Send to back for texts, shapes and images
(Q: Ctrl+Shift+Home/Up/Down/End). Symbols and wires are always above shapes.
**Ref.** Q (depth toolbar). **Layer.** Canvas. **Core.** ADR (persisted order) — P6.

### SE-16 Lock position
**Behaviour.** Lock an item (context menu): it cannot be moved or selected by a window (only by click).
**Ref.** Q (lock position). **Layer.** App/Canvas. **Core.** Ext (`SymbolInstance.Ext["dcad.ui.locked"]`).
*Built in U3.5c:* `LOCK` / `UNLOCK` (context menu: Lock position / Unlock position, by the selection) set `SymbolLock.Key`; a locked symbol does not move by drag or nudge, turn, mirror or align, and a window selection skips it (a click takes it, Delete still deletes it). Not built: a lock symbol drawn on it, and Properties X / Y still move it.

### SE-17 Undo/redo descriptions
**Behaviour.** The Edit menu shows `Undo Move 3 symbols` / `Redo Add wire 1004`; an Undo history panel
(PN-14) lists the steps.
**Layer.** App. **Core.** none (`UndoDescription` exists).
*Built in U3.5d:* the Undo and Redo buttons' tips add the step - `Undo (Ctrl+Z) - Move 3 symbols` (`ProjectSessionViewModel.UndoDescription` / `RedoDescription`, `MainWindowViewModel.UndoTooltip` / `RedoTooltip`); the History tab (SH-29) already lists the steps. The descriptions are the commands' English text.

### SE-18 Find and replace
**Behaviour.** Ctrl+F: find a tag, wire number, text or signal across the project; results in a list;
click = jump and select. Replace for texts and signal names (one undo step).
**Ref.** Q (search/replace). **Layer.** App. **Core.** none.
*Built in U3.5d:* Ctrl+F and the `FIND` command (ribbon Find / Replace) ask for a text and list what has it - a device's tag or description, a wire's number or signal name, a label, a text on a page - in the Output panel, one line each, at most 50; a device tag and `wire N` are links, so a click selects and reveals it (a label or text has no link yet). `REPLACE` asks what to find and what to put (not case sensitive) in texts, labels and wire signal names, as one undo step; a text or label that would be left empty is kept, a signal name left empty is cleared; tags and descriptions are not replaced. Not built: a results list of its own with the jump for every kind, the dialog (DL-*, U3.10).

### SE-19 Context menu: sheet and symbol
**Behaviour.**
- *Empty paper:* Paste, Place device…, Insert text, Insert label, Page properties…, Zoom to page.
- *Symbol:* Properties…, Rotate, Mirror, Delete symbol, Delete device, Copy, Show in navigator, Select all
  symbols of the device, Lock, Reset text positions.
  *Built in U3.5c:* Copy, Cut, Delete device (Shift+Del), Select all symbols of this device, Select all of this part, Align… (two or more symbols), Lock / Unlock position; on empty paper Paste once something is copied. Not built: Show in navigator.

**Layer.** App. **Core.** none.

### SE-20 Multi-item property edit
*Built in U3.3 (SC-PROP-09):* the Properties header and the per-kind sections; nothing more is left for U3.5.
**Behaviour.** The Properties panel already edits common fields of several items; add a *selection
summary* header ("3 symbols, 2 wires") and per-kind sub-sections.
**Layer.** App. **Core.** none.
