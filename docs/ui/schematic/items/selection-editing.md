> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.3 (SE-01..SE-06), U3.5 (SE-07..SE-20)** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md); old IDs (LY-, WS-, PN-, CMD-) are mapped in [README.md §5](../../README.md#5-id-scheme-and-old-ids).

# 06 — Selection and editing: select, drag-move, rotate, mirror, copy/paste, align, delete

Current state (M5): click selects; window selection exists in `SelectTool`; MOVE (`M`) moves by base
point → destination; ROTATE/MIRROR act on the selection; Delete with a prompt for devices; the selection is
shared between views by entity id.

The big change: **move by dragging** in the default (select) mode, with wires following and re-routing
(WR-08) — the QElectroTech way.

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
re-route live (WR-08). Release = one `MoveSymbols` command (plus graphic updates) = one undo step. Esc while
dragging cancels. A drag shorter than 4 px is a click, not a move.
**Ref.** Q. **Layer.** Canvas (tool), App (command). **Core.** none (`MoveSymbols`, `UpdateWireGraphic`).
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
**Ref.** Q (move text with the arrows). **Layer.** App/Canvas. **Core.** none (a merge at command level is
App-only: the commands are combined before execution).
**Tests.** Merging rule. **Check.** Nudge 5×, undo once: back at the start.

### SE-07 Rotate
**Behaviour.** **Space** (Q) or **R** rotates the selection 90° counter-clockwise around the centre of its
bounding box (a single symbol: around its insertion point); Shift+Space rotates clockwise. It works while
dragging and while placing. Wires re-route.
**Ref.** Q (Space), E (rotation in 90° steps). **Layer.** Canvas/App. **Core.** none (`RotateSymbols`;
group rotation = rotate + move per symbol in one transaction).
**Check.** Rotate two symbols as a group: they rotate about their common centre.

### SE-08 Mirror
**Behaviour.** **M** while placing/dragging, or the `MI` command/menu, mirrors horizontally around the
selection centre; Shift+M mirrors vertically (once SY-05 supports it).
**Layer.** Canvas/App. **Core.** none (horizontal exists; vertical = mirror + rotate 180).

### SE-09 Delete
**Behaviour.** Del deletes the selection. Symbols: delete the symbol only (the device stays, "not placed");
**Shift+Del** also deletes the devices (no prompt). Wires: delete the wire (all its drawings). Wire
*segment* selected: delete the wire. Labels/texts/shapes: delete them. The existing prompt remains for the
`DELETE` command.
**Layer.** App. **Core.** none. **Check.** Del vs Shift+Del on a symbol.

### SE-10 Copy, cut, paste
**Behaviour.** Ctrl+C copies the selection (symbols, the wires *between* the selected symbols, texts,
labels, shapes) to an internal clipboard (also as text for other apps). Ctrl+V starts a paste preview
following the cursor; click to place. Pasted devices get new tags (the tag suggester), pasted wires new
numbers. Ctrl+X = copy + delete. Paste on another page or project works.
**Ref.** Q (copy/cut/paste). **Layer.** App/Canvas. **Core.** none (composition of commands).
**Tests.** Paste of 2 symbols + 1 wire: new devices, a new wire between them, nothing linked to the
originals. **Check.** Copy the lamp circuit, paste it twice.

### SE-11 Paste multiple
**Behaviour.** Edit ▸ Paste multiple… asks for the count and the offset (dx, dy) and creates an array.
**Ref.** Q (multiple paste). **Layer.** App. **Core.** none.

### SE-12 Duplicate
**Behaviour.** Ctrl+D = copy + paste at +10 mm/+10 mm immediately (no preview), selecting the copy.
**Layer.** App. **Core.** none.

### SE-13 Align and distribute
**Behaviour.** With ≥ 2 symbols selected: align left/centre/right/top/middle/bottom (by insertion point or
by bounding box, a setting), distribute horizontally/vertically with equal spacing. One undo step.
**Layer.** App. **Core.** none. **Check.** Align three lamps on a row.

### SE-14 Select similar / select connected
**Behaviour.** Context menu: *Select all symbols of this device*, *Select wires of this net*, *Select all
of this part*.
**Layer.** App (uses derived nets). **Core.** none.

### SE-15 Z-order
**Behaviour.** Bring to front / Raise / Lower / Send to back for texts, shapes and images
(Q: Ctrl+Shift+Home/Up/Down/End). Symbols and wires are always above shapes.
**Ref.** Q (depth toolbar). **Layer.** Canvas. **Core.** ADR (persisted order) — P6.

### SE-16 Lock position
**Behaviour.** Lock an item (context menu): it cannot be moved or selected by a window (only by click).
**Ref.** Q (lock position). **Layer.** App/Canvas. **Core.** Ext (`SymbolInstance.Ext["dcad.ui.locked"]`).

### SE-17 Undo/redo descriptions
**Behaviour.** The Edit menu shows `Undo Move 3 symbols` / `Redo Add wire 1004`; an Undo history panel
(PN-14) lists the steps.
**Layer.** App. **Core.** none (`UndoDescription` exists).

### SE-18 Find and replace
**Behaviour.** Ctrl+F: find a tag, wire number, text or signal across the project; results in a list;
click = jump and select. Replace for texts and signal names (one undo step).
**Ref.** Q (search/replace). **Layer.** App. **Core.** none.

### SE-19 Context menu: sheet and symbol
**Behaviour.**
- *Empty paper:* Paste, Place device…, Insert text, Insert label, Page properties…, Zoom to page.
- *Symbol:* Properties…, Rotate, Mirror, Delete symbol, Delete device, Copy, Show in navigator, Select all
  symbols of the device, Lock, Reset text positions.

**Layer.** App. **Core.** none.

### SE-20 Multi-item property edit
**Behaviour.** The Properties panel already edits common fields of several items; add a *selection
summary* header ("3 symbols, 2 wires") and per-kind sub-sections.
**Layer.** App. **Core.** none.
