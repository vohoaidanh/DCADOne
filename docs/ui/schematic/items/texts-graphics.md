> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.6** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md); old IDs (LY-, WS-, PN-, CMD-) are mapped in [README.md §5](../../README.md#5-id-scheme-and-old-ids).

# 09 — Texts, labels, basic shapes, images

Current state (M5): `TEXT`/`T` places a single-line note; `LABEL`/`L` places a signal label attached to a wire;
they can be selected and deleted, but not edited, resized or styled.

---

### TX-01 Edit text in place
**Behaviour.** Double-click a text note: an inline editor at the text position (multi-line, Enter = new
line, Ctrl+Enter or a click outside = commit, Esc = cancel). One undo step.
**Ref.** Q (edit text field). **Layer.** Canvas.Avalonia (overlay editor) + App. **Core.** none, if an
`UpdateText` command exists; otherwise a new small command (no format change).
**Check.** Edit a note, undo.

### TX-02 Text properties
**Behaviour.** Height (1.8 / 2.5 / 3.5 / 5 / 7 mm or custom), bold, italic, alignment (left/centre/right),
rotation (0/90/180/270), colour (black, or a theme colour), frame on/off.
**Ref.** Q (text editor). **Layer.** App/Canvas. **Core.** `TextNote.HeightMm` exists; the other styles need an ADR (TextNote has no `Ext`) — P6.

### TX-03 Move and rotate texts
**Behaviour.** Drag, arrow keys (one grid step), Space to rotate (Q), like symbols.
**Ref.** Q (move text). **Layer.** Canvas. **Core.** none (move); rotation in the TX-02 ADR.

### TX-04 Signal labels
**Behaviour.** A label shows the signal name in a small flag shape on the wire; it follows the wire when the
wire re-routes (anchored to a segment at a relative position); a double-click renames the signal. The
signal name is also stored on the wire (`Wire.SignalName`), and the label reflects it.
**Layer.** Canvas/App. **Core.** none (anchoring via the existing `AttachedWireId` + the computed position).
**Check.** Move the parts: the label stays on its wire.

### TX-05 Lines and polylines
**Behaviour.** Draw tools for line and polyline (click points, Enter/double-click to end), with snapping;
line width and dash style; used for frames, separations, mechanical outlines.
**Ref.** Q (basic objects). **Layer.** Canvas/App. **Core.** ADR (`Sheet.Shapes`). **Priority.** P6.

### TX-06 Rectangles and ellipses
**Behaviour.** Click-drag to draw; fill none/solid/hatched; used for boxes such as "Engine bay".
**Core.** ADR (with TX-05). **Priority.** P6.

### TX-07 Images
**Behaviour.** Insert PNG/SVG (stored in the project `ext/dcad.ui/images/`), resize with handles (keep aspect
ratio with Shift), lock (SE-16).
**Ref.** Q (pictures). **Core.** ADR (with TX-05) + ExtFiles. **Priority.** P6.

### TX-08 Dimension and measure (later)
**Behaviour.** A measure tool showing the distance between two points (not stored). Dimensions are out of
scope for schematics.

### TX-09 Texts with variables
**Behaviour.** A text note may contain `{Project.Name}` etc. (the TB-06 resolver), shown resolved.
**Layer.** Canvas. **Core.** none.

### TX-10 Spell-safe input
**Behaviour.** Text and label input accepts Unicode (Vietnamese diacritics) and the font renders them on
screen and in PDF.
**Layer.** Canvas/App. **Core.** none. **Check.** Type "Đèn pha trái".
