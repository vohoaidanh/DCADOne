> **Spec area of [docs/ui](../../README.md)** · Workspace: every workspace (module `Dcad.Modules.Library`) · Plan step: **S5** ([PLAN.md](../../PLAN.md)) · Decisions: [CR-08](../../decisions.md#4-change-requests), [ADR 0018](../../../adr/0018-symbol-library-and-part-artwork.md), [ADR 0019](../../../adr/0019-library-sources-editing-and-templates.md) · Drawing rules: [16-drawing-standard.md §1](../../../16-drawing-standard.md) · Replaces M9-T3

> **CR-14 (Proposed 2026-11-14):** this editor is re-planned as the component editor ([component-editor.md](component-editor.md), mapping in its §11). Until the owner decides, this file stays the spec; the items it replaces are listed there.

# 18 — Symbol editor

**Goal.** A user draws a new schematic symbol (or changes a copy of a bundled one) that follows the drawing standard
without knowing the standard: pins land on the grid, stubs are drawn for them, the checks say what is wrong. The
symbol is saved to a library or the project and can be mapped by a part at once (PE-07).

---

### SD-01 Opening, new symbol
Document kind `library.symbol` (workspace `*`, one tab per symbol and target); title = the localized name, `●` when
dirty. Opened by `EDITSYMBOL <namespace/id>`, `NEWSYMBOL` (SR-LIB-03, `Ctrl+Shift+N` in the Library Manager), the
Symbols tab's menu, the part editor (PE-07). Read-only targets open read-only with *Duplicate to edit…* (as PE-01).
Working copy, undo and save follow PE-02 (`IEditHistory`, `ISaveableDocument`).

```
New symbol                                                  420 × auto
  Name (en):  [ Solenoid valve          ]   required
  Name (vi):  [ Van điện từ             ]
  Id:         [ acme.sym ] / [ solenoid-valve ]   namespace · id; id pre-filled from the English name's slug
  Category:   [ Actuator              ▾]
  Start from: (•) Two pins, horizontal   ( ) Two pins, vertical   ( ) Box with [4] pins   ( ) Blank
              ( ) A copy of [ dcad.iec/solenoid … ]
  Save in:    [ My library            ▾]
  [ Create ] [ Cancel ]
```
- Namespace: `^[a-z0-9]+(\.[a-z0-9-]+)*$`, default the last used (`AppSettings.LastSymbolNamespace`), else
  `user.sym`; `dcad.*` is refused (`The namespace dcad is reserved.` / `Không dùng được không gian tên dcad.`).
- Starts: *Two pins, horizontal* = pins `1` (0, 0, left) and `2` (15, 0, right), stubs 0→2.5 and 12.5→15, an empty
  10 × 5 body rectangle; *vertical* = the same turned (pin 2 at (0, −15)); *Box with n pins* = what
  `DefaultSymbolGenerator` draws for n pins on the left; *Blank* = nothing.

### SD-02 Layout and canvas
```
┌ Solenoid valve ● ──────────────────────────────────────────────────────────────────────┐
│ [Save] [Save as…] │ [Undo] [Redo] │ ▸Select ╱Line ⌐Polyline ▭Rect ◯Circle ◠Arc T Text ⊸Pin ⌖Anchor │ [Import SVG…] │ 40 px
├───────────────────────────────────────────────────────────────┬────────────────────────┤
│                                                               │ SYMBOL                  │
│        drawing area: grid, origin cross, the symbol           │  names, id, category,   │
│                                                               │  keywords, palette      │
│                                                               │ SELECTION               │
│                                                               │  fields of what is      │
│                                                               │  selected (SD-05)       │
│                                                               │ PINS  (grid, SD-04)     │
│                                                               │ CHECKS (SD-08)          │
├───────────────────────────────────────────────────────────────┴────────────────────────┤
│ As placed:  [0°] [90°] [180°] [270°] [M 0°] [M 90°] [M 180°] [M 270°]   8 thumbnails 64 px │ 80 px
└────────────────────────────────────────────────────────────────────────────────────────┘
```
- The drawing area is a `CadCanvasControl` (pan, wheel zoom, `Ctrl+9` fit, as CV-01…CV-03) with no paper: a 2.5 mm
  dot grid (every second dot stronger = the 5 mm pin pitch), a cross at the origin, units mm, Y up. Opens fitted to
  the symbol with a 10 mm margin.
- Snap: pins and anchors to 2.5 mm; graphics to 1.25 mm, `Alt` = 0.25 mm. The status bar shows X / Y.
- The bottom strip redraws on every change through the real scene builder with tag `K1`, pin numbers on, so it shows
  texts upright as on a page (SY-05).
- Right pane 300 px (240–480, kept).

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
- **Pins grid** (right pane): Id (text, unique, required), X, Y (mm, multiples of 2.5), Direction (combo), *Optional*
  (check box, MD-12: a part may leave the pin out of its map; at least one pin stays required). Editing a
  cell is one undo step; the grid's row order is the pin order (the first row is the insertion pin), *Move up / down*.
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
Name (en) required · Name (vi) · Id (read-only; *Save as…* to change) · Category (combo) · Keywords (space-separated) ·
*Show in the Symbols tab* (`Palette`, default on) · Description (free text).

### SD-08 Checks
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
| My library | `NEWSYMBOL` "Solenoid valve", two pins horizontal, Create; draw a diagonal line in the body; `Ctrl+S` | `symbols/user.sym/solenoid-valve.json` exists; the symbol is in the Symbols tab under Actuator |
| the Symbols tab | click it, click a page | a device with the plain part `local/user.sym.solenoid-valve` (SF-03), drawn as in the editor |
| the editor | drag pin 2 off the grid with Alt | it still lands on the 2.5 mm grid (pins ignore Alt) |
| a symbol mapped by a part of My library | rename pin `2` to `B`, save | the part's map names `B`; the toast says one part was updated |
| a bundled symbol | *Edit symbol* | read-only with *Duplicate to edit…*; the copy opens under the user namespace |
