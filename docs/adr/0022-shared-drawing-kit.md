# ADR 0022 — A shared drawing kit (`Dcad.Drawing`) for every free 2D drawing

- Status: Accepted (2026-11-25, owner: "lập kế hoạch chi tiết triển khai … Tiếp theo là code theo kế hoạch"); extends CR-35
  (plot frames) and D-90 (drawing tools as gesture state machines)

## Context
dcad has two kinds of drawing. The *connected* drawing of a schematic page - symbols with pins, wires, nets - lives in
`Dcad.Canvas` (`SelectTool`, `WireTool`, `PlaceSymbolTool`) and knows the device model. The *free* drawing - lines,
rectangles, arcs, texts with no electrical meaning - is needed in many places:

| Who | Draws | Module |
|---|---|---|
| symbol and component editor | a symbol's graphics, a part's body | Library |
| plot frame and title block editor (CR-35) | the frame's and title block's lines and texts | Library |
| harness formboard (U4) | the board's background, notes, dimensions | Harness (later) |
| panel / cabinet layout (ADR 0015) | outlines, notes | Layout plugin (later) |
| schematic page | free shapes and texts on a page | Schematic (optional, later) |
| cover and contents pages (TB-10), report forms | form graphics | Library / Schematic (later) |
| DXF import / export (`Dcad.Plugins.Dxf`) | any of the above | plugin (later) |

The free drawing exists once, inside the component editor: `IDrawTool` and seven tools (`DrawTools`), the snap steps
(`DrawSnap`), primitive transforms (`PrimitiveGeometry`), SVG paths (`PathGeometry`) and import (`SvgImport`). They are
pure - they depend only on `Dcad.Core` - but they sit in `Dcad.Modules.Library/PartEditor/Editing` and read their texts from
`LibraryStrings`. A module may not reference another module, so the harness module could not use them; it would copy them.
CR-35's first element model (`LineElement`, `RectangleElement`, `TextElement`) was already a second copy of the same idea.

## Decision
1. **A project `Dcad.Drawing`** holds the *mechanism* of free 2D drawing. It references `Dcad.Core` only - no Avalonia, no Skia,
   no Engine, no module. Every module may reference it (architecture rule). Plugins may later, through the same rule.
2. **Mechanism, not policy.** The kit draws and changes `Primitive`s (`Dcad.Core.Library`). What a change *means* - an undo step
   of a part, of a plot frame, of a harness - is the host's: the kit says "add these shapes", "move these by", never how that is
   stored or undone. No domain concept goes into the kit: no pin, wire, device, part, project, page, expression or file format.
3. **Layers inside the kit.**
   - `Tools/` - the gesture state machines (`IDrawTool`, `DrawTools`) and a tool registry a host can add its own tools to (a pin
     tool, a dimension tool) without changing the kit.
   - `Snapping/` - grid snap and the 45° constraint; later object snaps (end, middle, centre, intersection) from points the host gives.
   - `Geometry/` - pure functions on primitives: points, bounds, distance (hit test), move, turn, mirror; SVG path parsing and import.
   - `Control/` (D2) - a controller that keeps the active tool, the selection, the rubber band and the hover, takes pointer and key
     events in world millimetres and emits named *drawing edits*; and the host contract `IDrawingTarget`: the shapes there are, how
     an edit becomes the host's undo step, the default style, the snap step, which tools are allowed.
   - Texts (prompts, shape names, import messages) in `DrawingStrings` (en, vi), so the kit says nothing in a literal.
4. **Avalonia glue stays in `Dcad.Canvas.Avalonia`** (D2): one small adapter maps `CadCanvasControl` pointer and key events to the
   controller and shows its rubber band and grips. Rendering stays in `Dcad.Canvas`.
5. **The coordinate convention is the page's:** millimetres, y up; a host with another origin maps at its edge.
6. **The snap step and the drawing's size are the host's** (a symbol snaps at 1.25 mm, a formboard at 5 mm over several metres);
   the kit's constants are the defaults of the component editor, not rules.

## Plan (each step builds, is tested and committed on its own)
- **D1 - extract, no change of behaviour.** Create `src/Dcad.Drawing` and `tests/Dcad.Drawing.Tests`; move `IDrawTool`,
  `ToolModifiers`, `ToolKey`, `ToolResult`, `DrawTools`, `DrawSnap`, `PathGeometry`, `PathSegment`, `SvgImport`,
  `SvgImportResult` and the generic part of `PrimitiveGeometry` (points, move, turn, mirror); the symbol-only bounds stay in the
  Library as `SymbolGeometry`. Texts move to `DrawingStrings`. Architecture rule, solution, docs. The component editor's tests
  (`DrawingToolsTests`, `PathAndSvgTests`, K-01…K-08, `S9ScenarioTests`) are the safety net and must pass unchanged in meaning.
- **D2 - the controller and the host contract** (`Control/`), with the plot frame editor as its first host: CR-35's elements become
  primitives with a frame style (colour role) and a text with expressions; tools, selection, grips and the Properties of a shape
  in the plot frame editor. The component editor keeps its own pointer code meanwhile.
  *D2a built (2026-11-25):* `SnapGrid` (the host's step; the tools take it), `PrimitiveGeometry.Bounds` / `Distance` (hit test),
  `DrawingEdit` (`AddShapes`, `MoveShapes`, `ReplaceShapes`, `DeleteShapes`) with `DrawingEdits.Apply` for a host with a plain list,
  `IDrawingTarget`, `DrawingController` (tools, select, Shift / Ctrl toggle, window inside / touching, drag on the grid as one edit,
  nudge, turn, mirror, duplicate, delete, Esc in three stages, a text asked of the host). Tested in `Dcad.Drawing.Tests`. Next: D2b,
  the Avalonia adapter and the plot frame editor as the first host.
- **D3 - the title block editor** (CR-35 step 7) as the second host, on the same controller.
- **D4 - the component editor on the controller**, when convenient: its pointer code shrinks to its own tools (pins, links,
  texts of fields). Its full test set runs before and after.
- **Later:** object snaps, a dimension tool, layers, DXF through the plugin, the harness board as a host.

## Risks and how they are met
| Risk | Meeting it |
|---|---|
| The kit grows into a lowest common denominator, or takes a domain rule | Rule 2; the architecture test allows `Dcad.Drawing` only `Dcad.Core`; a reviewer rejects a domain word in it |
| Moving code breaks the component editor | D1 moves code only (namespaces, texts); its tests are the net; D4 waits and runs them before and after |
| Two pointer paths during D2-D3 (component editor and controller) | Accepted for a time and written down here; D4 removes it |
| A tool's id or key clashes between hosts (`C` circle, a host's own tool) | Tools are registered per host; a host chooses which built-in tools it offers and their keys |
| Undo flooded by drags | The controller shows a drag as a preview and emits one edit when it ends; nudges join one step (as `ExecuteMerged`) |
| Texts edited in place need a text box | The controller asks the host to place a text (as `ToolResult.TextAt` today); the box is the host's view |
| Hit testing slow on a large drawing (a formboard) | `Geometry` answers per shape; a host with many shapes passes them through its own spatial index (`Dcad.Canvas.SpatialIndex`) |
| Colours that do not follow the theme | `PrimitiveStyle` keeps an RGB colour; a semantic colour role is added where a host needs it (CR-35, D2) |
| Public API churn for plugins | The kit is internal to dcad's modules until D4; a plugin rule is added only then |
