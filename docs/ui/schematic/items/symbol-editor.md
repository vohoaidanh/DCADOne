> **Spec area of [docs/ui](../../README.md)** · Workspace: every workspace (module `Dcad.Modules.Library`) · Plan step: **S5** ([PLAN.md](../../PLAN.md)) · Decisions: [CR-08](../../decisions.md#4-change-requests), [ADR 0018](../../../adr/0018-symbol-library-and-part-artwork.md), [ADR 0019](../../../adr/0019-library-sources-editing-and-templates.md) · Drawing rules: [16-drawing-standard.md §1](../../../16-drawing-standard.md) · Replaces M9-T3

> **CR-14 (Proposed 2026-11-14):** this editor is re-planned as the component editor ([component-editor.md](component-editor.md), mapping in its §11). Until the owner decides, this file stays the spec; the items it replaces are listed there.

# 18 — Symbol editor

**Goal.** A user draws a new schematic symbol (or changes a copy of a bundled one) that follows the drawing standard
without knowing the standard: pins land on the grid, stubs are drawn for them, the checks say what is wrong. The
symbol is saved to a library or the project and can be mapped by a part at once (PE-07).

---

> **CR-52 b (2026-12-20):** SD-01, SD-02, SD-04 (the pins grid) and SD-07 below are the built ones; the drafts they replace are in the
> history of this file. Classes: Library `PartEditor/Editing/SymbolPoints`, `SymbolStarts`, `SymbolChecks`, `SymbolMode.Session`;
> `Editor/NewSymbolViewModel`, `PartEditorViewModel.Symbol`; `Views/NewSymbolDialog`, `SymbolEditorView`.

### SD-01 Opening, new symbol
Document kind `library.symbol` (workspace `*`, one tab per symbol and target); title = the name in the UI language, `●` when dirty.
Opened by `EDITSYMBOL <namespace/id>`, *New symbol* (`NEWSYMBOL`, SR-LIB-03, `Ctrl+Shift+N` and the menu of the Library page) and
*Edit the symbol* of a part. A read-only symbol says so with *Duplicate to edit…*, which is the same dialog started from it.
Working copy, undo and save follow PE-02.

```
New symbol                                                                           1000 × 680
┌ What does this symbol draw? ─┐  Start from
│ [ Find: solenoid, …        ] │  [ An existing symbol ] [ A box with pins ] [ Blank ] [ An SVG file ]
│  Coil                 A1, A2 │  (the symbols that draw it, as pictures)            [ Another symbol… ]
│  Solenoid               1, 2 │  Name [ Hydraulic solenoid valve     ]   Save in [ My library ▾ ]
│  …                           │       user.sym/hydraulic-solenoid-valve
└──────────────────────────────┘  Its connection points: 1, 2       (the drawing as it will open)
  Choose what the symbol draws.                                                  [ Cancel ] [ Draw → ]
```
- **What it draws** is a function type and has no default: a symbol is offered only for its type. The search finds names with or
  without accents. The splice is left out, dcad draws its dot.
- **Start from**: a symbol that draws the type (*Another symbol…* = any; its pins take, in order, the names of the type's points) · a box
  with the points, half on each side (a type with any number of pins asks how many) · blank · an SVG file (SD-10, height 10 mm).
- **Name** in the UI language; the id is made from it (`user.sym/…`, no accents, `-2` while taken) and shown small.
- The footer says the first thing left to answer. *Draw* opens the editor; nothing is saved until it saves.
- `NEWSYMBOL user.sym/name` still opens an empty symbol of that id at once, of no type yet (*Black box*).

### SD-02 Layout and canvas
Drawing only: no pin table, links, checks or changes of a part.

| Region | Content |
|---|---|
| Header | picture, name, "symbol · type · library", **All pins drawn** / **Missing: A2**, *Save* |
| Left 200 px | the points of the type (*Pins it needs*): drawn, missing, may be left out, not of this type. A missing one is dragged onto the drawing, or clicked and then placed; one that is drawn is picked. *+ Add a pin* for a type with any number of pins |
| Centre | the page canvas with the tools as a labelled palette (V N L B C A P T K) and the prompt |
| Right 320 px | the fields of the symbol, or of the shape or the pin selected |

Ribbon: the contextual tab *Draw* only (Save, Save as new…, tools). Snap: pins and labels 2.5 mm; graphics 1.25 mm, `Alt` = 0.25 mm.

### SD-03 Drawing tools
One-key shortcuts while the drawing area has focus: `Esc` Select · `L` Line · `P` Polyline · `B` Rectangle (box) ·
`C` Circle · `A` Arc · `T` Text · `N` Pin · `K` Anchor. Every completed shape is one undo step named
`Add line`, `Add pin 3`…

| Tool | Gesture | Notes |
|---|---|---|
| Line | click start, click end; stays in the tool | Shift = horizontal / vertical |
| Polyline | click points; Enter or double-click ends; `C` closes; Backspace removes the last point | a closed one may be filled |
| Rectangle | click corner, click opposite corner | — |
| Circle | click centre, click a point on it | — |
| Arc | click start, click end, click a point on the arc | stored as `ArcPrimitive` |
| Text | click, type in place, Enter | fixed text only (a unit, "M", "+"); the tag and pin numbers are never drawn into a symbol ([16 §1](../../../16-drawing-standard.md)) |
| Pin | SD-04 | |
| Anchor | SD-06 | |

Esc during a shape discards it and stays in the tool; a second Esc returns to Select. Right click = context menu
(Finish, Close, Cancel for a polyline).

### SD-04 Pins
- **Pin tool**: a ghost of the connection point (open circle ⌀ 1 mm) and its stub follows the cursor on the 2.5 mm
  grid. `Space` turns the outward direction (left → up → right → down). Initial direction: away from the centre of the
  graphics' bounding box along the larger offset (left when there are no graphics). Click places the pin with the next
  free id (the highest numeric id + 1, else `1`) and, when *Draw the stub* (tool option, default on) is set, a line
  2.5 mm long from the connection point toward the body. The tool stays for the next pin.
- The pin tool gives each pin the **name of the next point** the type needs, then those it may have; after the last one the tool goes. A
  type with any number of pins goes on with 1, 2, 3… Where a line ends at the point already no second stub is drawn.
- **A selected pin**: which point it is (a point another pin has changes places with it), the way the wire leaves (the stub turns), X, Y.
- Moving a pin (drag or grid) does not move its stub line: the stub is ordinary graphics; select both to move both.
  A stub drawn by the pin tool is **bound** to its pin (`Primitive.Pin`, MD-12); *Bind to pin…* on a selected graphic
  binds it by hand. Bound graphics are hidden with an optional pin the part does not map.
- **Preview: optional pins hidden** (toggle in the Pins section): shows the symbol with every optional pin left out, so
  the drawer sees whether the rest stays balanced (16-drawing-standard §1 layout rule).
- *Set origin to the first pin* (toolbar of the Pins section): translates all graphics, pins and anchors so that the
  first pin is at (0, 0). Offered by the check of SD-08 too.
- **Rename** a pin through the grid. On save, maps naming the old id are updated in the same save (SD-09).

### SD-05 Select and edit
Select tool as on a page: click, Shift / Ctrl, window / crossing; drag moves (snap as SD-02); arrows nudge one snap
step; `R` turns the selection 90° counter-clockwise about its bounding-box centre snapped to 2.5 mm (pins turn their
direction too); `M` mirrors left / right; `Del`; `Ctrl+C / X / V / D` inside and between symbol editors (plain
clipboard of primitives, pins get new ids); `Ctrl+A`. Grips: line and polyline vertices, rectangle corners, circle
radius, arc ends. *Selection* section fields:

| Selected | Fields |
|---|---|
| any graphic | Line width (0.25 / 0.35 / 0.5 mm; default 0.35), Dash (solid / dashed / dash-dot), Fill (none / solid) for closed shapes |
| line | X1, Y1, X2, Y2 |
| rectangle | X, Y, Width, Height |
| circle | Centre X, Y, Radius |
| text | Text, Height (2.0 / 2.5 / 3.5 mm), Align |
| pin | Id, X, Y, Direction |
| anchor | Name, X, Y, Align |

Colours are not editable: a symbol takes the drawing style's colours (VS).

### SD-06 Anchors
Named points where texts go (CORE-B3): `label.tag`, `label.description` (also the value line, SF-04), `label.part`,
`xref`, `contacts`. The Anchor tool asks the name (combo of the names not placed yet) and places a small labelled
cross; one per name. A symbol with no `label.tag` anchor shows the default position as a faint cross so the user sees
where the tag will go. Anchors are not drawn on pages.

### SD-07 Symbol section
Name in both languages (the UI language first) · **Draws** = the function type, which can be changed: the pins take, in order, the names of the
new type's points, in one step · Keywords · Description · Id and *Used by* (read only). A change of type is not saved while a part of the
same library draws another type with the symbol; the message names the part.

### SD-08 Checks
> Built (CR-52 b): what no library could read stops the save (a pin twice, a label twice, no needed pin); missing points and pins that are
> no point of the type are warnings, so a drawing not finished yet can be saved.

Live, as PE-08. Errors (block Save): no pin; a pin id empty or twice; a pin or anchor off the 2.5 mm grid; no English
name; an anchor name twice. Warnings: the first pin is not at (0, 0) (*Fix*: Set origin); a pin with no line ending
at its connection point (*no stub*); a pin's direction points into the graphics' bounding box; the drawing is larger
than 100 × 100 mm; two pins closer than 5 mm on one side. These are the rules `LibrarySymbolsTests` applies to the
bundled library; the editor and the test share one implementation (`SymbolValidator` in Core, extended; each rule has
a code, a severity and en / vi messages in the module's `.resx`).

### SD-09 Save
- Library target: `ILibraryService.SaveSymbol`. Project target: `AddLocalSymbol` or `UpdateLocalSymbol` (CORE-F4).
- A save that **removes** a pin some part of the same target maps is refused:
  `Pin {0} is mapped by {1}. Remove it from those parts first.` / `Chân {0} đang được {1} dùng. Hãy gỡ khỏi các linh
  kiện đó trước.`
- A save that **renames** pins rewrites the maps of the parts of the same target in the same operation (library: those
  part files are saved too, each revision + 1; project: one `Transaction` "Update symbol {0}"). The toast says
  `Saved {0}; updated {n} part(s).` / `Đã lưu {0}; cập nhật {n} linh kiện.`
- Parts of *other* sources mapping this symbol are not touched; they show a problem at the next reload if a pin they
  map is gone (LB-08).

### SD-10 Import SVG
*Import SVG…* reads one `.svg` (at most 1 MB; XML read with DTD processing prohibited and no external entities) and
adds its `line`, `polyline`, `polygon`, `rect`, `circle`, `ellipse` and `path` elements as primitives (`path` as
`PathPrimitive`). Styles, groups' transforms, text, images and scripts are ignored; elements with a `transform`
attribute are skipped and counted. A dialog asks `Height on the page: [10] mm` (the drawing is scaled uniformly, Y
flipped, its lower left put at the origin) and shows `{n} shapes, {m} skipped`. One undo step "Import SVG". Pins are
placed by the user afterwards.

### SD-11 Tests and acceptance
**Tests.** `SymbolEditorViewModelTests`: each start shape passes the checks; each tool's result and undo; pin tool
direction and stub; rename follows into maps (library and project); a removed mapped pin refuses the save; turn and
mirror of a selection with pins; set origin; each check with a positive and a negative case; SVG import (shapes,
skipped transforms, an entity-expansion file is refused); the saved file round-trips through `SymbolFile` and passes
the bundled-library rules.

| Given | When | Then |
|---|---|---|
| My library | `NEWSYMBOL`: Solenoid, start from its symbol, name "Solenoid valve", Draw; `Ctrl+S` | `symbols/user.sym/solenoid-valve.json` exists; the symbol is in the Symbols tab under Actuator |
| the Symbols tab | click it, click a page | a device with the plain part `local/user.sym.solenoid-valve` (SF-03), drawn as in the editor |
| the editor | drag pin 2 off the grid with Alt | it still lands on the 2.5 mm grid (pins ignore Alt) |
| a symbol mapped by a part of My library | rename pin `2` to `B`, save | the part's map names `B`; the toast says one part was updated |
| a bundled symbol | *Edit symbol* | read-only with *Duplicate to edit…*; the copy opens under the user namespace |
