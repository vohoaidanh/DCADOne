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
   - `Snapping/` - grid snap, the 45° constraint and object snaps (end, middle, centre, intersection, and points the host gives).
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

## Who answers for what
| Part | Answers for | Never does |
|---|---|---|
| `Dcad.Drawing` (the kit) | the gestures of the tools, grid snap and 45°, the geometry (bounds, distance, move, turn, mirror), picking (press, Shift / Ctrl, window inside / touching), the drag with its preview, Esc / Del / R / M / arrows, its prompts; it turns a gesture into one named `DrawingEdit` and asks the host first | knows a pin, a wire, a title block, a page, a file or the undo |
| the host (a module's editor) | what is drawn (`Items`) and what else each item carries (colour role, text expression, layer - kept by item id); its **rules** (`Review`); the area points stay in (`Area`); locked / fixed items; which tools and keys it offers, its own tools (`Tools`, `CreateTool`, `ToolForKey`); its grid; undo / redo / save; its own objects (pins, title block placements, connectors) shown as items with an id; the text box and what `{expressions}` mean; the Properties; its spatial index (`Candidates`) | writes its own tools or picking again |
| `Dcad.Canvas.Avalonia` (the adapter, D2b) | pointer and keys to the controller, the pick tolerance from pixels to mm, drawing the rubber band, window, preview (marked when `DragRefused`) and the note | rules or data |
| `Dcad.Canvas` | one painter of `Primitive`s for every host | gestures |
| `Dcad.Core` | the `Primitive` kinds | what a module adds to a shape |

**The host contract** (`IDrawingTarget`): only `Items`, `Grid` and `Apply` must be written; every other member has a default a host with
rules replaces. Items are named by a stable id (`DrawingItem.Id`), never by a position: a selection survives an undo or a change made
in another view (the controller re-reads `Items` when the list it is given is a new one, and drops ids that are gone). Every edit is
reviewed (`DrawingReview`: accept, accept changed, refuse with a reason) before it is applied; a drag is reviewed while it is shown.
`DrawingList` is the host for a plain list (and the tests); `DrawingEdits.Apply` / `Preview` say what an edit does to a list.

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
  *D2a' built (2026-11-25, owner: "Ok, code"):* selection and edits by item id (`MoveItems`, `DeleteItems`, `DuplicateItems`,
  `ReplaceShapes` by id); `DrawingItem` with `DrawingItemAccess` (Editable, Locked, Fixed); the host's `Area`, `Review`, `Tools`,
  `CreateTool`, `ToolForKey`, `Candidates`; `DrawingController.Note` / `DragRefused` / `Add` / `KeyTool`. `HostRulesTests` shows four
  stand-in hosts (title block area, a frame's locked block, a symbol's pin tool on N, a placement moved on a 10 mm step and not copied)
  on the same kit.
  *D2b built (2026-11-25, owner: "Ok tiếp"):* the adapter `Dcad.Canvas.Avalonia.DrawingCanvasBinding` (pointer, keys, pick tolerance
  6 px, nudge by the host's step; shows the rubber band, the window, the selection outlines and a refused preview through
  `InteractionState.Outlines` / `ToolPreviewRefused`; `Dcad.Canvas.Avalonia` may now reference `Dcad.Drawing`). The plot frame editor is
  the first host (`PlotFrames/Editing/FrameDrawing`): items are the frame's elements by their own ids and its title block placements
  (locked); rules: on the paper, read-only takes nothing, tools line / rectangle / text (L, B, T). **Refinement of "elements become
  primitives":** CR-35's elements stay the frame's own model (pen, colour role, expression, anchor) and the file format is unchanged;
  `FrameShapes` maps an element to the shape the kit picks and back, keeping everything else - the rendering path did not change, so
  the shipped frames draw as before. The Properties column shows the selected element (`ElementFields`, one table per kind) with a
  field picker (`FrameContent.Suggestions`). Not yet: polyline / circle / arc / image elements (a new kind = a case in `FrameShapes`,
  a painter, a mapper case, the tool in `FrameDrawing.Tools`), grips to reshape, moving a title block on the page.
- **D3 - the title block editor** (CR-35 step 7) as the second host, on the same controller.
  *D3 built (2026-11-25, owner: "Tiếp"):* the editing of drawn elements is shared in `Dcad.Modules.Library/Frames` - `EditSession<T>` /
  `IEditSession`, `IEdit<T>`, `EditorField<T>` tables (with an Action kind), `ElementList<T>`, the host `ElementDrawing<T>` (own items,
  their review and their edit joined to the elements' in one step), `ElementFields`, the field view models, the non-generic
  `DrawingEditorViewModel` and one `DrawingEditorView` for every such editor. The plot frame editor and the title block editor
  (`TitleBlocks/`, document kind `library.titleblock`, `EDITTITLEBLOCK` / `NEWTITLEBLOCK`) are built on it; a third editor of drawn
  elements (a cover page form, a formboard's background) is a session, a table of fields and a host on the same parts.
- *Grips (2026-11-30, CR-35 step 6b):* `Geometry/PrimitiveGrips` (the grips of a primitive, what dragging one makes of it, its
  outline) moved into the kit from `Dcad.Canvas.Rendering.ShapeHandles`, which now reads it - so `Dcad.Canvas` may reference
  `Dcad.Drawing` (architecture rule); arcs gained grips (both ends and the middle, the arc passes through the three), on a page too.
  The controller drags a grip of a selected item as one `ReplaceShapes` edit, reviewed while it is shown; the host says which items
  have grips (`IDrawingTarget.CanReshape` - a plot frame's title blocks have none); at most `MaxGripItems` items show them.
- **D4 - the component editor on the controller**, when convenient: its pointer code shrinks to its own tools (pins, links,
  texts of fields). Its full test set runs before and after.
  *D4 built (2026-12-01, owner: "tiếp tục"):* `PartEditorViewModel` drives a `DrawingController` over its host
  `PartEditorViewModel.DrawingHost` - items are the function's graphics, connection points (picked at their point, after the graphics)
  and property texts (picked on their sample text) by the `ComponentItems` ids (`prim:i`, `pin:x`, `anchor:y`); every edit goes through
  `ApplyDrawing` (copy on write, D-96) as one step: add, move (a pin carries its stub), delete (a pin takes its map entry), reshape by a
  grip (free graphics only - `CanReshape`), duplicate. The controller's selection and the editor's `EditorSelection` follow each other
  (`OnDrawingChanged` / `PushSelectionToDrawing`); a drag still shows the drawing as it would be. Left to the editor: the connection modes
  (N, Shift+N, K, I), R / M (a pin turns its direction, a text its alignment - `SymbolEdits.Turn` / `Mirror`), the arrows' pin step, and
  Esc past the drawing (function, then component). The second pointer path is gone; the component editor's tests ran unchanged before
  (235) and after, with grips added (236).
- *Object snaps (2026-12-01, CR-35 step 6c, owner: "Tiep tuc phan chinh sua buoc 6"):* `Snapping/ObjectSnaps` - the ends, middles and
  centres of the shapes there are, the crossings of their straight edges (curves give no crossing: an approximation would put the point
  off the curve), and the host's own points (`IDrawingTarget.SnapPoints`, kind Border; `ObjectSnaps.Border(box)` for a paper or a drawing
  area). The controller takes the nearest within the pick tolerance in place of the grid for a tool (press and hover), a drag (the base
  point on the shape pressed; the items moved are no target of their own) and a grip (the item reshaped is none); a tool is given the
  point as it is (`ToolModifiers.Snapped` - no grid, no 45°). `SnapMark` says which point the pointer is on; the views show it through
  `InteractionState.Snap` (`SnapResult.Of`: triangle a middle, circle and cross a centre, X a crossing). On / off follows the status
  bar's SNAP (F3) - `FollowObjectSnaps`, read at every gesture. Hosts: the plot frame (paper and drawing area), the title block (its box),
  the component editor (its graphics, connection points and property texts).
- *Typed points (2026-12-01, CR-35 step 6d):* while a tool is armed, digits and `. , - @ <` type a point (`Tools/TypedPoint`):
  `25` a length toward the pointer, `25<90` a length at an angle (degrees, counter-clockwise from +X), `@10,5` a step, `120,40` a place;
  measured from the tool's last point (`IDrawTool.Anchor`: a line's start, a polyline's last point, a circle's or an ellipse's centre, a
  rectangle's first corner). Enter gives it to the tool as it is (no grid); Backspace and Esc edit what is typed before the shape;
  what is no point is said (`NoteTypedPoint`) and kept to be corrected. `DrawingController.Typed` / `TypeChar`; the prompt shows it.
  Keys to characters in one place (`DrawingCanvasBinding.TypedChar`, US layout for `@` and `<`); the component editor uses it too.
- *Modify commands (2026-12-01, CR-35 step 6e):* `DrawingController.CopyWithStep(step, count)` (one `DuplicateItems` with a `Count`:
  copies each a step further - the rows of a table), `Align(DrawingAlign)` (each box to an edge or the middle of the selection box -
  one `MoveEach`), `BringToFront` / `SendToBack` (`ReorderItems`), `Lock(bool)` (`LockItems`; the host keeps the lock and shows the
  item as `Locked` - picked, never changed). New edits a host does not know are simply not made. In the frame editors: a locked element
  is `FrameElement.Locked` (file: `"locked": true`, written only when set); title block placements follow an align but are not copied,
  reordered or locked there; the editors show the commands in a second row (Copy with step, Align, To front, To back, Lock, Unlock).
  The component editor copies by the count; it offers none of these commands yet.
- **Later:** a dimension tool, layers, DXF through the plugin, the harness board as a host.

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
| A selection by position points at the wrong shape after an undo or another view's change | Items have stable ids; the controller drops ids that are gone (D2a') |
| Each module has rules of its own (inside the block, pins on 1.25 mm, not over a connector) | `IDrawingTarget.Review` accepts, changes or refuses every edit with a reason; `Area` keeps points in; nothing of it is in the kit |
| A host's own objects (pins, placements, connectors) are not primitives | They are items with an id and a shape to pick by; the edit carries the id, the host moves its object |
| What a module adds to a shape (colour role, expression, layer) bloats `Primitive` in Core | Kept by the host by item id; Core gets only what every host draws |
| The shell's letter keys (CR-05) and the tools' letters clash | The editor tab takes keys first; `ToolForKey` is the host's |
| The preview and the real drawing are painted differently | One painter of primitives in `Dcad.Canvas` (D2b) |
| A host with another origin (a title block's lower-left) | The host maps at its edge; the kit works in mm, y up |
| The same drawing open in two views | One controller per view, one document and undo in the host |
