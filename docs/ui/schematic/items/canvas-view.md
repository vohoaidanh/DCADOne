> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.1** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md); old IDs (LY-, WS-, PN-, CMD-) are mapped in [README.md §5](../../README.md#5-id-scheme-and-old-ids).

# 05 — Canvas view: zoom, pan, grid, snap, cursor, level of detail

Current state (M5): wheel zoom, middle-button pan, `ZOOM E`, a 2.5 mm grid snap, object (pin) snap, and
the GRID/SNAP/ORTHO toggles. The grid is not drawn; there is no cursor crosshair and no coordinate display.

---

### CV-01 Zoom around the cursor
**Behaviour.** The mouse wheel zooms in and out around the point under the cursor, in steps of 1.2×, with
a smooth animation (≤ 120 ms) that can be turned off. Ctrl++ / Ctrl+- zoom around the view centre.
Limits: 5 %–3200 %.
**Layer.** Canvas.Avalonia. **Core.** none. **Tests.** Viewport math (the point under the cursor stays fixed).
**Check.** Zoom on a pin: it stays under the cursor.

### CV-02 Fit commands
**Behaviour.** Zoom to page (Ctrl+9, `Z P`), zoom to content (Ctrl+8, `Z E`), zoom 100 % = real size on
screen (Ctrl+0, `Z 1`), zoom to selection (`Z S`), previous view (`Z P` toggles back, AutoCAD habit).
New pages open "fit to page".
**Ref.** Q (zoom content, fit in view, reset zoom). **Layer.** Canvas/App. **Core.** none.
**Check.** Each command.

### CV-03 Pan
**Behaviour.** Middle-button drag pans (exists); **Space + left drag** pans (common in drawing tools; Space
still rotates while something is being dragged or placed); horizontal/vertical scroll bars; Shift+wheel
scrolls horizontally; the arrow keys scroll when nothing is selected.
**Layer.** Canvas.Avalonia. **Core.** none. **Check.** All four pan methods.

### CV-04 Grid display
**Behaviour.** A dot grid (or line grid, setting ST-04) at the snap step. When the dots would be closer
than 8 px, only every 2nd/5th/10th dot is drawn. A major grid every 10 steps is slightly darker. The
grid is drawn on the paper only, never printed. View ▸ Show grid toggles visibility (independent of snap).
**Ref.** Q (display the grid), E (grid per page). **Layer.** Canvas (render item layer). **Core.** none.
**Tests.** Snapshot at three zoom levels. **Check.** Zoom in and out: the grid never becomes a grey fog.

### CV-05 Snap rules
**Behaviour.** Snap priority while moving the cursor in any tool: **pin** (within 8 px) > **wire endpoint
or vertex** > **wire segment** (perpendicular foot, for splice/branch) > **grid**. The snap marker shape
shows the kind: square = pin, circle = endpoint, triangle = on segment, small cross = grid. With SNAP off
only the grid applies; with GRID off only object snaps apply; holding **Alt** disables all snapping (D2).
Each page can have its own grid size (PG-04).
**Ref.** both. **Layer.** Canvas (`SnapEngine` extension, new kinds). **Core.** none.
**Tests.** SnapEngine priority table tests. **Check.** Hover near a pin, a wire, empty paper; hold Alt.

### CV-06 Cursor
**Behaviour.** Cursors per tool: select arrow, move cross-arrows over a draggable item, a pen for the wire
tool, a crosshair for placement, a hand while panning. An optional full-screen crosshair (setting) like
CAD tools.
**Layer.** Canvas.Avalonia. **Core.** none. **Check.** The cursor changes with the tool.

### CV-07 Live coordinates
**Behaviour.** The status bar shows the snapped cursor position in mm (WS-04). During a drag it also
shows `ΔX ΔY` from the start point; during wire drawing, the segment length.
**Layer.** App. **Core.** none. **Check.** Drag a symbol by 20 mm: Δ shows 20.0.

### CV-08 Level of detail
**Behaviour.** Below 4 px text height texts are hidden; below 2 px symbols draw as their outline box;
pins and grips appear only above a size threshold; wire numbers hide before tags. Thresholds are in
VS-10.
**Layer.** Canvas (renderer). **Core.** none. **Tests.** Renderer LOD tests with counts per zoom.
**Check.** Zoom out on a dense page: it stays readable and fast.

### CV-09 Smooth redraw performance
**Behaviour.** Panning and zooming a 500-symbol page stays above 50 fps; dragging a symbol re-routes only
the affected wires (WR-08) and repaints only the overlay where possible.
**Layer.** Canvas, Canvas.Avalonia. **Core.** none. **Tests.** Benchmark (existing 10k-item benchmark
extended with a drag scenario).

### CV-10 Hover highlight
**Behaviour.** The item under the cursor (symbol, wire, text, label) is drawn with a light highlight
outline. Pins get a ring (SY-03). The highlight never changes the selection.
**Layer.** Canvas (`InteractionState.Hover` exists; the renderer draws it). **Core.** none.
**Check.** Move over a wire: it lights up.

### CV-11 Tooltip on hover
**Behaviour.** After 500 ms of hovering: a symbol shows the tag, part and description; a pin shows
`K1.P.30 — "30 (input)" — wires 1001, 1003`; a wire shows the number, A → B, CSA, colour and signal; an
off-sheet arrow shows its target page/zone.
**Ref.** 07-ui-ux.md section 5 ("pin feedback"). **Layer.** App/Canvas. **Core.** none.
**Check.** Hover each kind.

### CV-12 Minimap (later)
**Behaviour.** An optional small overview of the page with the visible rectangle; drag it to pan.
**Priority.** P6.

### CV-13 Background and paper colours
**Behaviour.** Settings ST-03: paper white or light grey; the outside darker; a dark theme variant (VS-08).
**Layer.** Canvas.Avalonia. **Core.** none.

### CV-14 Remember the view per page
**Behaviour.** Each page keeps its zoom and centre while the project is open; it is stored in `AppSettings`
per project so that reopening restores it.
**Layer.** App. **Core.** none. **Check.** Zoom page 2, switch to page 1 and back: same view.
