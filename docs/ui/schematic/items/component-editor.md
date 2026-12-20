> **Spec area of [docs/ui](../../README.md)** · Workspace: every workspace (module `Dcad.Modules.Library`) · Plan step: **S4** (re-planned, S5 merged in; [PLAN.md](../../PLAN.md)) · Decisions: [CR-14](../../decisions.md#4-change-requests) (Proposed), D-82…D-90 ([§1.10](../../decisions.md)), D-76…D-81 kept · Mockup: [component-editor.html](../component-editor.html) · Drawing rules: [16-drawing-standard.md §1](../../../16-drawing-standard.md) · Replaces, once CR-14 is approved: [part-editor.md](part-editor.md) PE-03, PE-05…PE-07, PE-10 and [symbol-editor.md](symbol-editor.md) SD-01…SD-10 (map in §11)

# 17b — Component editor: draw a part and give it its data in one place

> **Superseded in part (2026-12-13) by ADR 0023 (step P10).** A part has no drawing: the part editor shows its functions
> as a preview of the symbols that draw them, and every drawing is made in the symbol editor (`library.symbol`). Gone from
> this spec: drawing in part mode, own drawings and copy on write (D-93…D-98), *Draw new function*, *Edit a copy for this
> part*, *Generate box drawing*, the pins-to-box actions and moving a pin between drawings. The rest (pin table, data,
> checks, save preview, symbol mode) stands.

**Goal.** A user makes a correct component in a few minutes, on a drawing: a 5-pin relay from library symbols, a
solenoid valve with a symbol they draw themselves, a 12-way connector, a 48-pin ECU from a datasheet. They draw with
real tools (line, rectangle, circle, arc, text, pin), click a connection point to say which pin it is, fill the data in
one Properties pane, and save the part with its drawings in one step. They never edit a map grid or JSON by hand.

**Why a rewrite.** The owner tried the S4 b editor (2026-11-14): "quá khó thao tác và khó hiểu". The PE / SD specs split
one thing the user thinks of as one *component* into two editors (draw a symbol first, then a form for the part, then a
grid that maps symbol pins to part pins) and give the part no picture to click. EPLAN and Capital both put the drawing
and its data side by side. From now on these two apps are the reference for every workflow; this file says, for each
piece, what they do and what dcad keeps, changes or drops (§1).

---

## 1. Reference: EPLAN and Capital, and what dcad does

| Topic | EPLAN Electric P8 | Siemens Capital (Library, Symbol Designer, Logic) | dcad (this spec) | Why dcad differs |
|---|---|---|---|---|
| Where a component is made | Parts management (article data, tabs) and a separate symbol editor; the part names its functions through *function templates* | Component editor in the library: properties, pins, symbol association with a pin table; the Symbol Designer draws symbols | **One editor document** per part: its functions drawn in the centre, its data on the right, its pins below (D-82). The same document opens a symbol alone (D-89) | One place to look; files stay separate (a symbol knows nothing about parts, ADR 0018 / 0020) |
| Drawing tools | Insert ▸ Graphic: line, polyline, rectangle, circle, arc, ellipse, text; connection points with a direction | Drawing toolbar: line, box, circle, arc, text, pin, attribute text | A contextual **Draw** ribbon tab with the same tools, one key each, every finished shape one undo step (D-84, §4) | Tools on the ribbon (CR-10), one-key tools (CR-05) |
| Connection points / pins | A connection point carries its designation; the part's connection-point pattern lists them | Component pins in a table; symbol pins mapped to them in the association | **One pin concept**: a connection point on the drawing *is* a part pin. Placing one on an own drawing makes both; on a shared symbol you click it and type the part pin (D-85). The map stays in the file, the user does not see a map grid | The map grid was the hardest step of the old flow |
| Variants of a symbol | Variants A…H drawn or generated per orientation | Rotation at placement | One drawing; the eight orientations are shown live as placed (CE-04) | Nothing to keep in step |
| Texts that show device data | Property placeholders / property arrangement (device tag, function text, part number) | Attribute texts on the symbol | **Property texts** (tag, description, part number, value, cross-reference, contact image) placed with a tool and shown with sample values (D-87) | Same idea, stored as the existing anchors; heights and colours come from the drawing standard |
| Starting a component | Copy an article; function templates; macros | Component types and a component wizard | **New component** asks the *type* first (relay, fuse, lamp, motor, switch, connector, ECU / module, splice, ground, blank): the type fills functions, symbols, pins and links; the Checks list says what is left (D-88) | Most automotive parts are one of ten shapes |
| Properties | Modal dialog with many tabs, OK / Cancel | Property sheets in the component editor | **Modeless** Properties pane that changes with the selection, every edit one undo step, checks live | dcad's rule: no OK / Cancel on data, undo everything |
| Pin data | Connection-point pattern, table editing, import | Pin table, paste, import | **Pin table** at the bottom, a spreadsheet (paste, patterns, fill down, bulk rename; D-79), in step with the drawing (select a row, the point lights) | — |
| Internal connections | Part's internal connections / jumpers | Shorts and internal connections | **Links** tab and a *Link* tool (click pin, click pin) | — |
| Storage | Parts database, symbol libraries | Central component database | JSON file per part and per symbol in library folders (ADR 0019); a part and the symbols it owns save together | Git-friendly, offline |
| Lifecycle | Released / blocked articles | Lifecycle states | CR-13 (Proposed, S6) | Not in this CR |

---

## 2. Scenarios (kịch bản) — the acceptance of this step

Each scenario is written as the user does it. Times are the target for a user who knows the type of part. Every
scenario is also an automated test over the view models (§14) and a row of the acceptance list.

### K-01 A 5-pin relay from library symbols (target < 1 min)
1. Library ▸ *New part* (`NEWPART`, `Ctrl+N` in the Library Manager). The New component dialog opens on **Type**.
2. Click **Relay**. The type asks: *Contacts* `(•) Changeover 30 / 87 / 87a  ( ) Make 30 / 87`, *Coil* `85 / 86`.
3. Maker `Hella`, Part number `4RA 933 332`. The id `hella/4ra-933-332` shows live. Save in *My library*. **Create**.
4. The editor opens: functions **coil** (drawn by `dcad.iec/relay-coil`, points labelled `86`, `85`) and **contact**
   (`dcad.iec/contact-changeover`, `30`, `87`, `87a`); pins 30, 85, 86, 87, 87a in the table; links coil 85–86, NO 30–87,
   NC 30–87a; Checks: `⚠ Coil voltage is empty`, `⚠ Contact rating is empty`.
5. Click the component in the tree; in Properties ▸ *Attributes* type Coil voltage `12 V`, Contact rating `40 A`.
   Checks are empty.
6. `Ctrl+S` → `Saved 4RA 933 332 (revision 1) to "My library".` *Place* puts it in hand on the last page.

**Then:** `hella/4ra-933-332.json` in My library, complete; no grid was edited by hand.

### K-02 A solenoid valve with a symbol drawn here (target < 3 min)
1. *New part* ▸ Type **Blank** (category *Actuator*), maker `ACME`, number `SV-12`, Create.
2. The editor shows one function **symbol** with an empty drawing and the bar
   `This function has no drawing yet.  [Draw it]  [Use a library symbol…]`. Click **Draw it**.
3. The **Draw** ribbon tab is active. `B` (rectangle): click (−5, 2.5), click (5, −2.5). `L` (line): a diagonal.
4. `N` (pin): the ghost follows on the 2.5 mm grid, pointing out of the body; click at (−10, 0) → pin `1` with its stub;
   click at (10, 0) → pin `2`. Both rows appear in the pin table at once (port `P`).
5. `K` (property text): choose *Tag*, click above the body → `-M1` shown in the property colour (the actuator prefix, IEC 81346-2).
6. `Ctrl+S`. The save preview says `Saves the part acme/sv-12 and a new symbol acme.sym/sv-12 to "My library"`. Save.

**Then:** the part file and `symbols/acme.sym/sv-12.json` exist; the part's map is the identity (1→P.1, 2→P.2); the
symbol is in Insert ▸ Symbol under Actuator.

### K-03 Change the look of a shared symbol for one part only
1. Open a lamp part whose function **lamp** uses the bundled `dcad.iec/lamp`. Press `L`.
2. The bar says `This drawing is the library symbol dcad.iec/lamp (read-only, used by 9 parts).
   [Edit a copy for this part]`. Click it: the function now draws `user.sym/<part-slug>.lamp` (a copy in the part's
   target), the map is kept, and the tool is armed again.
3. Draw; `Ctrl+S` saves the part and the copy. The bundled symbol and the 9 other parts are untouched.

A writable library symbol used by other parts shows both buttons: `[Edit a copy for this part]  [Edit the symbol
(used by 3 parts)]`; the second lists the 3 parts in the save preview (D-86).

### K-04 A 48-pin ECU from a datasheet
1. *New part* ▸ Type **ECU / module**, maker `Bosch`, number `ME7-48`, Create. The pin table has focus with the hint
   `Paste the pin list (Pin, Name, Function…) from a datasheet or a spreadsheet.`
2. `Ctrl+V` a 48 × 3 block copied from Excel. One undo step `Paste 48 pins`; invalid cells are named and nothing is
   applied.
3. Properties of the function **module** ▸ *Generate box drawing*: a box with power and ground pins on the left,
   outputs on the right, inputs on the left under them, pitch 5 mm, each pin labelled with its name (D-88).
4. Drag pins in the drawing to group them; `Ctrl+S`.

### K-05 A 12-way connector
*New part* ▸ Type **Connector**: rows `2`, columns `6`, numbering `Snake`, pattern `{n}`, port `X1` (the PE-10 wizard
as the type's page). Create → the editor with port X1 and pins 1…12 in snake order, drawn by the connector symbol
per pin (as the bundled connectors).

### K-06 Rename a pin of a part that the project uses
1. `EDITPART acme/relay-4p` (project open; 2 devices use it, one wire on `87a`).
2. In the pin table, `87a` → `87b`. The drawing label, the links and the map follow in the same undo step.
3. `Ctrl+S` → **Save preview**: `Pin 87a renamed to 87b · 2 devices in this project · 1 wire moves to 87b` with
   [Save] [Cancel] (D-79 impact preview, `PartDiff`).

### K-07 A library symbol on its own
`EDITSYMBOL user.sym/horn` (or the Library Manager ▸ symbol ▸ F2): the same editing on a screen of drawing only since CR-52 b
([symbol-editor.md](symbol-editor.md) SD-02): the points its function type needs, the tools, the symbol's own fields. Adding an
optional pin and saving says `Saved horn; 3 parts keep their maps (the new pin is optional).` Renaming a pin rewrites
the maps of the parts of the same target in the same save (SD-09, kept).

### K-08 A bundled part
F2 on a bundled part opens it read-only (every tool and field disabled) with
`This part is in a read-only library.  [Duplicate to edit…]`; the copy opens editable in the chosen target.

---

## 3. The editor document

### CE-01 Document, opening, keys
- Document kind `library.part` (kept; key `<target>|<part id>`) and **`library.symbol`** (key `<target>|<symbol id>`,
  K-07). Workspace `*`, whole width (D-69): the editor has its own regions and the workbench columns are hidden while it
  is the active tab.
- Opened by `EDITPART`, `NEWPART`, `EDITSYMBOL`, `NEWSYMBOL`, the Library Manager (F2, Ctrl+N, Ctrl+Shift+N), Device
  properties ▸ *Edit part*, a page's context menu ▸ *Edit part of K1*. Title = MPN (or the symbol name), `●` while dirty.
- History and save are the session's (D-76, D-81, built in S4 a): Ctrl+Z / Ctrl+Y / Ctrl+S act on the editor; closing
  dirty asks `Save changes to {0}?`.

### CE-02 Layout (canonical: the mockup)
```
┌ Ribbon: … │ COMPONENT EDITOR: [Component] [Draw]  (contextual tabs, shown while this tab is active) ───────────────┐
├──────────────┬──────────────────────────────────────────────────────────────────┬───────────────────────────────┤
│ STRUCTURE    │  [coil] [contact] [+]                     function tabs         │ PROPERTIES  (of the selection) │
│ ▾ 4RA 933 332│  ┌────────────────────────────────────────────────────────────┐  │ ▸ Pin 87a                      │
│  ▾ Functions │  │                                                            │  │   Designation  [87a     ]      │
│    coil      │  │       drawing of the selected function: grid, origin,      │  │   Port         [P      ▾]      │
│    contact   │  │       graphics, connection points labelled with the part   │  │   Name         [NC     ]      │
│  ▾ Ports     │  │       pin, property texts with sample values               │  │   Function     [Signal ▾]      │
│    P (5)     │  │                                                            │  │   Max current  [30 A   ]      │
│  Links (3)   │  └────────────────────────────────────────────────────────────┘  │   Symbol pin   12 (changeover) │
│  Attributes  │  Line: click the end point · Shift = 45° · Esc ends     X 12.5 Y 0│   Outward      [Right  ▾]      │
│  Checks ⚠1   │  As placed: [0°][90°][180°][270°][M0°][M90°][M180°][M270°]      │ ▸ Function contact             │
├──────────────┴──────────────────────────────────────────────────────────────────┴───────────────────────────────┤
│ [Pins 5] [Links 3] [Checks ⚠1]   Port │ Pin │ Name │ Function │ Max A │ CSA │ Drawn in        │ Symbol pin │ …    │
│                                  P    │ 30  │ COM  │ Power    │ 40    │ 4   │ contact         │ 11         │      │
└─────────────────────────────────────────────────────────────────────────────────────────────────────────────────┘
```
- Left **Structure** 220 px (180–360, kept): the component, its functions (role, drawing symbol id, a lock when the
  drawing is a read-only or shared symbol), ports with pin counts, Links, Attributes, Checks with counts. Clicking a
  node selects it (Properties follow); a function also shows its drawing. Right click: rename, remove, move up / down
  (functions: the first is what placing shows first).
- Centre **canvas**: one function at a time (function tabs on top, `+` adds one); `Esc` in Select mode selects the
  function itself. Prompt line under it (what the tool waits for, X / Y), then the as-placed strip (CE-04).
- Right **Properties** 320 px (240–480, kept): sections for the selection (§7), built from the Sdk property types
  (`PropertySection`, `PropertyField`, `PropertyAction`) so it looks and works as the workbench's Properties column.
- Bottom **Pins / Links / Checks** 180 px (collapsible): tables in step with the drawing (§5, §6, §8).
- Selection is one set inside the editor (graphics, pins, property texts, a function, the component, a pin row); the
  canvas, the tree, the tables and Properties all read and write it (as `SelectionModel` on the workbench).

### CE-03 Canvas
As SD-02, kept: `CadCanvasControl` (pan, wheel zoom, `Ctrl+9` fit), no paper, 2.5 mm dot grid (every second dot
stronger = the 5 mm pitch), origin cross, mm, Y up; opens fitted with a 10 mm margin. Snap: pins and property texts to
2.5 mm, graphics to 1.25 mm, `Alt` = 0.25 mm (pins ignore Alt). The status-bar aids act here: GRID (F7) = grid snap,
SNAP (F3) = object snap (end, middle, centre, pin, quadrant), ORTHO (F8) = horizontal / vertical. Connection points
are drawn as open circles ⌀ 1 mm with the **part pin** beside them (and the symbol pin in grey when it differs);
property texts in the drawing style's highlight colour with a small cross.

### CE-04 As placed
The bottom strip shows the function as it will look on a page in the eight orientations, through the real scene
builder (tag `-K1` or the category prefix, pin numbers on, texts upright as SY-05). Redrawn on every change.

---

## 4. Draw tab and drawing tools (D-84)

### CE-10 The Draw ribbon tab (contextual, caption COMPONENT EDITOR)
| Group | Items (key) |
|---|---|
| Select | Select (`Esc`), Select all (`Ctrl+A`) |
| Shapes | Line (`L`), Polyline (`P`), Rectangle (`B`), Circle (`C`), Ellipse (`E`), Arc (`A`), Text (`T`) |
| Connection | Pin (`N`), Pin row (`Shift+N`), Property text (`K`), Link (`I`) |
| Modify | Move (`G`), Copy (`Ctrl+D`), Rotate 90° (`R`), Mirror (`M`), Align (left / centre / right / top / middle / bottom), Delete (`Del`) |
| Style | Line width (0.25 / 0.35 / 0.5 mm, default 0.35), Dash (solid / dashed / dash-dot), Fill (none / solid) — the style of new shapes and of the selection |
| Insert | Graphics from a symbol… (DL-09; inserts the primitives, not the pins), Import SVG… (SD-10, kept) |
| View | Fit (`Ctrl+9`), Grid, Optional pins hidden (preview of a part that leaves them out) |

The **Component** tab: Save, Save as…, Place · Add function (from a library symbol…, draw a new one) · Pin row,
Paste pins, Renumber… · Generate box drawing · Check. Both tabs are one `PartEditorAction` table (D-78) read by the
ribbon, the context menus and the keys.

### CE-11 Gestures (rules for every tool)
- A tool stays armed after each shape; `Esc` discards the shape in progress, a second `Esc` returns to Select;
  `Space` or `Enter` with nothing in progress repeats the last tool (as on a page, CR-05).
- A rubber band follows the pointer; the prompt line says the next click (`Rectangle: click the opposite corner`) and
  the live size (`10 × 5 mm`); typing a number + Enter gives the length / radius in the drawn direction.
- Right click: Finish · Close (polyline) · Cancel · Repeat *tool*.
- Every finished shape, move, rotate, style change or paste is **one named undo step** (`Add rectangle`, `Move 3 items`).
- Double-click a shape = select it and focus its first field in Properties.

| Tool | Gesture |
|---|---|
| Line | click start, click end; Shift = 45° steps |
| Polyline | click points; Enter / double-click ends; `C` closes (then *Fill* applies); Backspace removes the last point |
| Rectangle | click a corner, click the opposite corner |
| Circle | click the centre, click a point on it (or type the radius) |
| Ellipse | click the centre, click the X radius, click the Y radius |
| Arc | click start, click end, click a point on the arc |
| Text | click, type in place, Enter. Fixed text only (a unit, `M`, `+`); device data goes in property texts (CE-14) |

### CE-12 Select and edit
As SD-05, kept: click, Shift / Ctrl, window (left to right) / crossing (right to left); drag moves with the snap;
arrows nudge one snap step; grips on vertices, corners, radius, arc ends, pin points; `Ctrl+C / X / V` between
functions and between editors (a pasted pin gets the next free designation). Colours are not editable: the drawing
style gives them (VS).

### CE-13 Pin tool, pin row, mapping by clicking (D-85)
- **Pin** (`N`): a ghost connection point and its 2.5 mm stub follow on the 2.5 mm grid, pointing out of the drawing
  (away from the graphics' centre along the larger offset); `Space` turns it. Click places it:
  - on a function drawn by its **own** symbol (made here, or a copy): a symbol pin and a **part pin** with the same
    designation (the next free number of the port, else `1`) and an identity map entry; the stub is bound to the pin
    (`Primitive.Pin`, MD-12). Port: the selected port, else `P`.
  - on a **shared** symbol: refused with the bar of D-86 (a shared drawing is not changed from a part).
- **Pin row** (`Shift+N`): count, pitch (5 mm default), side, first designation and pattern (`{n}`, `A{n}`, `X1.{n}`)
  → a row of pins in one step; the preview is shown as a ghost.
- **Mapping by clicking**: a connection point of a shared symbol shows the part pin mapped to it, or `?` in red when
  none. Click it: Properties ▸ *Part pin* (combo of the port's pins + *New pin…*) and the table row are selected; typing
  a designation that does not exist yet offers `Create pin 87b`. *Auto-map* (function properties) maps by equal id,
  then in order (PE-07, kept). The map grid of PE-07 is gone.
- Renaming a pin anywhere (table, Properties, F2 on the point) renames the part pin, its links and its map entries in
  one step; on an own symbol the symbol pin follows too.

### CE-14 Property texts (D-87)
Tool `K`: choose the property (Tag, Description, Part number, Value, Cross-reference, Contact image) — the ones not
placed yet — and click; shown with a sample value (`-K1`, `Horn relay`, `4RA 933 332`, `20 A`, `/3.C4`, the contact
table). Fields: property, X, Y, alignment. Stored as the existing `SymbolAnchor`s (`label.tag`, `label.description`,
`label.part`, `label.value`, `xref`, `contacts`); height and colour come from the drawing standard. A function with no
Tag text shows the default place as a faint `-K1` so the user sees where the tag goes (SD-06, kept).

### CE-15 Link tool (`I`)
Click a connection point, click another (in the same function or, through the function tabs, another one): a link
row with kind from the context (coil function → *coil*, two pins of a contact symbol → *contact NO* / *NC* by the
symbol's own drawing, else *short*). The Links tab edits it further (PE-06, kept).

---

## 5. Pins table (PE-05 with D-79)
Columns: Port · Pin · Name · Function · Direction · Max current (A) · Recommended CSA (mm²) · I/O (read-only, M6-T8) ·
**Drawn in** (function and symbol pin, a link; empty = `not drawn`, a warning only when the part has functions) ·
**Optional** (the symbol pin may be left out). Ports are grouped rows with Kind and *Dynamic* (a dynamic port has no
pin rows).
- Spreadsheet behaviour, each one undo step: paste of tab-separated text from the focused cell (validated first, all
  or nothing, as the Devices grid); *Add pins…* by pattern (`1..24`, `A{n}`, `X1.{n}`, preview of the first three);
  fill down (`Ctrl+D`); rename in bulk (find / replace in the selected cells, `{n}` allowed); move up / down
  (`Alt+Up / Down`); delete (`Del`) — a pin drawn by a shared symbol becomes `?` there, a check error until mapped.
- Selecting a row selects the connection point (switching function tab); selecting a point selects the row.

- CR-15: two more columns, *I/O* (short code: DI, AI-V, AI-mA, AI-R, FI, HS, LS, HB, PWM, SUP, SGND, PWR, GND, CAN,
  CANFD, LIN, ETH, IO) and *Channel* (`HS_03`), pasted as the 6th and 7th cells (`-` clears); they write `PinDef.Io`,
  which the channel pieces of MD-14 bind to. The pin's Properties have *I/O kind* and *Channel name*.

## 6. Links and attributes
- **Links** tab = PE-06, kept (Pin A, Pin B, Kind; fill buttons *Relay 30 85 86 87 87a*, *Two-pin load*, *Two-pin fuse*).
- **Attributes** = PE-09 with D-45 and D-79 kept: the category's property set from `attribute-defs.json` (label, value
  box by type, unit, required for *Complete*), then *Other attributes* (free key / value). Shown in Properties when the
  component is selected, and as a tree node that jumps there.

## 7. Properties by selection
| Selected | Sections and fields |
|---|---|
| the component (tree root, or Esc twice) | **Identity**: Maker, Part number, Id (read-only; *Save as…* changes it), Description, Category, Tag prefix · **Data**: Licence, Verified · **Attributes** (§6) · **Template** (PE-04's four fields, with the attribute definitions) |
| a function | Role (name, unique, `a-z 0-9 -`), Drawn by (symbol id, its library, *Used by n parts*, read-only lock), actions *Choose another symbol…* (DL-09), *Edit a copy for this part*, *Edit the symbol* (writable only), *Auto-map*, *Generate box drawing*, *Remove function* |
| a connection point | Part pin (designation; port), Name, Function, Max current, Recommended CSA, Optional, Outward direction, Symbol pin (read-only on a shared symbol) |
| a graphic | geometry (as SD-05: X1…Y2, X / Y / W / H, centre and radius, radii, angles), style (width, dash, fill) |
| a text | text, height (2.0 / 2.5 / 3.5 mm), alignment |
| a property text | property, X, Y, alignment |
| several | the common fields, `(varies)` for the rest (as the workbench) |

Every field commits on Enter or leaving it, as one named edit; an invalid value is said under the field and nothing
changes.

## 8. Checks
Live, in the Checks tab and as counts in the tree; a click selects the culprit (field, row or connection point).
Part checks (PE-08, kept, localized by code) + symbol checks (SD-08, kept, one `SymbolValidator` shared with
`LibrarySymbolsTests`) + the editor's own: a connection point mapped to no part pin (error), a part pin drawn by no
function while the part has functions (warning), a property text off the grid (error), a copy symbol whose id is taken
in the target (error). Errors stop Save; `Ctrl+S` then selects the first one.

## 9. Functions and shared symbols (D-86)
- A function = one `SymbolMap` (role, symbol, pin map). *Add function* ▸ *From a library symbol…* opens DL-09 and
  auto-maps; ▸ *Draw a new one* creates an empty own symbol `<namespace>/<part-slug>.<role>` in the part's target
  (namespace: the target's last used, else `user.sym`; `dcad.*` refused).
- A function drawn by a **read-only** symbol (bundled, read-only library) or one **used by other parts** keeps the
  Draw tools disabled for it, with the bar of K-03. *Edit a copy for this part* = copy into the target, remap, same
  undo step. *Edit the symbol* (writable, shared) edits it for everyone; the save preview lists the other parts.
- A symbol created or copied here is part of the draft until saved; Undo removes it again.

## 10. Save (D-77 extended, D-90)
- The draft is the part **and** the symbols it creates or changes (`ComponentDraft`). Saving runs the steps in order:
  checks → id free → **save preview** (shown only when there is something to say: new or changed symbols, other parts
  affected, `PartDiff` against the saved part and the open project's devices and wires, K-06) → the target.
- Library target: `SaveSymbol` for each symbol, then `SavePart`; revisions + 1 where the content changed. Project
  target: one `Transaction` "Save part {0}" with `AddLocalSymbol` / `UpdateLocalSymbol` (CORE-F4, pulled forward from
  S5) and `AddLocalPart` / `UpdateLocalPart` (with the pin map of LB-30 when used pins change).
- Toast `Saved {0} (revision {1}) to "{2}".` + `; 1 symbol` / `; {n} symbols` when symbols were saved.
- Symbol-only editor (K-07): SD-09 kept (a removed pin a part maps refuses the save; renamed pins rewrite the maps of
  the same target's parts in the same save).

## 11. What happens to the old items and to the S4 b code

| Old | New |
|---|---|
| PE-01 New part (start from blank / a symbol / a copy) | New component: **type first** (D-88), then identity; blank / symbol / copy stay as types; the id, slug, *Save in*, last target rules kept |
| PE-02 working copy, undo, save | kept (built); the draft becomes `ComponentDraft` (§10) |
| PE-03 layout (tabs + preview) | CE-02 (structure, canvas, Properties, tables) |
| PE-04 General | Properties of the component (§7); fields and rules kept |
| PE-05 Pins | §5 + pin tool CE-13 |
| PE-06 Links | §6 + Link tool CE-15 |
| PE-07 Symbols (roles, map grid) | functions §9 + mapping by clicking CE-13; the map grid is dropped |
| PE-08 Checks | §8 |
| PE-09 Attributes | §6 (kept) |
| PE-10 Connector wizard | the *Connector* type (K-05); numbering rules and tests kept |
| SD-01 New symbol | `NEWSYMBOL` opens the New symbol dialog, then the symbol editor (CR-52 b) |
| SD-02…SD-06 canvas, tools, pins, select, anchors | CE-03…CE-14 |
| SD-07…SD-10 symbol section, checks, save, SVG | §7 (symbol mode), §8, §10, CE-10 Insert |

**Code built in S4 a / b** — kept: the shell routing (S4 a), `PartEditor/Editing` (session, named edits, save steps
and targets, `PartStarts`, `PartChecks`), `PartEditorOpening`, `EDITPART` / `NEWPART`, the Library Manager actions,
`TagPrefixes`. Changed: the session's draft type (part → `ComponentDraft`), `NewPartViewModel` / `NewPartDialog`
(type page first), `PartEditorViewModel` / `PartEditorView` (new regions; `GeneralSection` becomes the component's
property sections). Removed: the tab strip of PE-03. This is what D-76 / D-78 were for: the editing stays, the screen
changes.

## 12. Architecture (D-89, D-90)
- `PartEditor/Editing` stays plain C# (architecture test). New there: `ComponentDraft`, symbol edits
  (`SymbolEdits.AddPrimitive`, `MovePrimitives`, `AddPin`, `RenamePin`…), and the **tools as gesture state machines**
  (`IDrawTool`: pointer down / move / up / key → a rubber band to draw and, when finished, one `IPartEdit`), so every
  tool is tested without a window.
- `PartEditor/Editor` view models over the session: `ComponentEditorViewModel` (selection, regions), the structure
  tree, the property sections (Sdk types), the tables. Views in `PartEditor/Views` only bind; the canvas view hosts
  `CadCanvasControl` with a render-item provider for the draft.
- Sdk growth, one item: **`RibbonTabSpec.DocumentKinds`** — a contextual tab shown while a document of these kinds
  is active (SH-06 today shows contextual tabs by selected entity kinds only). No other shell change.
- Core: `AddLocalSymbol`, `UpdateLocalSymbol`, `RemoveLocalSymbol` (CORE-F4, from S5), `PartDiff.Compare` (D-79, from
  S6), `SymbolValidator` rules of SD-08. **No file-format change** (formatVersion 1, CR-04): own symbols, maps and
  anchors already exist.

## 13. Slices (replace S4 c…f and S5)
| Slice | Content |
|---|---|
| S4 a, b | built (kept) |
| **c** | `ComponentDraft`, symbol edits, saving symbols with the part (Core local symbol commands); editor regions v2: structure, canvas (view only), Properties from Sdk types, pin table (read-only), one selection; `library.symbol` opens |
| **d** | Draw tab (Sdk `RibbonTabSpec.DocumentKinds`), tools as state machines: select / grips / move / rotate / mirror / align, line, polyline, rectangle, circle, ellipse, arc, text; style; snap and aids; prompt line; as-placed strip |
| **e** | Pins: pin tool, pin row, mapping by clicking, pin table editing (paste, patterns, fill down, bulk rename, rename follows), property texts, Link tool and Links tab |
| **f** | Functions: add from DL-09, draw new, shared-symbol bar and copy, *Generate box drawing*; save preview with `PartDiff` (K-06); symbol mode save rules (SD-09) |
| **g** | New component types (relay, fuse, lamp, motor, switch, connector = PE-10, ECU / module, splice, ground, blank, symbol, copy); attribute definitions, D-45, Template fields (PE-09, PE-04) |
| **h** | Insert graphics from a symbol, SVG import; scenarios K-01…K-08 as tests; the acceptance rows |

## 14. Tests
`Dcad.Modules.Library.Tests`: each tool's state machine (gestures, Esc, repeat, typed length, one edit per shape);
pin tool on an own and on a shared symbol; mapping by clicking and *Create pin*; rename follows into links, maps and an
own symbol; paste, pattern, fill down, bulk rename (one step each, all or nothing); property texts; the copy of a
shared symbol (one step, undo removes it); save of a part with new symbols to a library and to the project (one
`Transaction`); the save preview content; symbol mode (SD-09 rules); each type's part passes the checks except what the
type leaves to the user; every scenario K-01…K-08 through the view models. App tests: the contextual tabs follow the
active editor; Undo / Save routing (kept).
