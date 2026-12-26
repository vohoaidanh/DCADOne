> **Spec area of [docs/ui](../../README.md)** · Workspace: every workspace (module `Dcad.Modules.Library`) · Plan step: **S4** ([PLAN.md](../../PLAN.md)) · Decisions: [CR-08](../../decisions.md#4-change-requests), [ADR 0019](../../../adr/0019-library-sources-editing-and-templates.md) · Replaces M9-T1, M9-T2 (schematic scope)

> **CR-14 (Proposed 2026-11-14):** this editor is re-planned as the component editor ([component-editor.md](component-editor.md), mapping in its §11). Until the owner decides, this file stays the spec; the items it replaces are listed there.

# 17 — Part editor and connector wizard

**Goal.** A user makes a correct part (a 5-pin relay, a 12-way connector, a 48-pin ECU) in the app in a few minutes:
identity, pins, internal links, which symbol draws it, attributes. They save it to a library or to the project, and
place it at once. No JSON is edited by hand.

---

## A. The editor document

> **Structure (D-76…D-81, 2026-11-14):** the editing is plain C# (`PartEditor/Editing`: `PartEditSession`, named
> `IPartEdit`s, the save pipeline), the screens are lists (sections, start choices, one action table), and the Library
> Manager's in-place edit shares the session. D-79 adds the pin spreadsheet (paste, patterns, fill down, bulk rename),
> the *Functions* section, the impact preview before saving (`PartDiff`) and the category property sets.
> **Built 2026-11-14 (S4 a, b):** PE-01 (New part, EDITPART, read-only bar; the Library Manager's *Open in editor* F2 /
> *New part…* Ctrl+N, SR-LIB-02), PE-02 (routing, save to a library or the project, the checks stop a save), PE-03 frame
> (toolbar = the action table, right pane: preview by role, Checks), PE-04 without the Template fields (with PE-09 in S4 e),
> PE-08 (validator codes localized for id / number / category / maker; others in English until their code gets a text).

### PE-01 Opening, new part
Document kind `library.part` (workspace `*`, one tab per part and target). Tab title = the MPN, `●` before it while
there are unsaved changes; tooltip = id and target. Since CR-56 it opens only by *All fields…* of the one page a component is made and edited on.
A read-only target opens the editor **read-only**: every field disabled, a bar on top
`This part is in a read-only library.  [Duplicate to edit…]` / `Linh kiện này thuộc thư viện chỉ đọc.  [Nhân bản để
sửa…]` (the button = LB-09 Duplicate).

`NEWPART` (*New component…* at the foot of the palette, `Ctrl+N` on the Library page, SR-LIB-02) is **one page** (CR-55, 2026-12-26; three steps
until then, CR-52 c; 1080 × 740), which saves the part itself; the editor (*All fields…*) is for what the page does not ask. `EDITCOMPONENT` (= `EDITPART`;
Properties, right click in the palette, *Edit…* on the Library page and in the parts table) opens the same page on a part that exists (CR-56): maker and number stay; the
project's copy, and with *Also in …* the library's, or the other way round; a part of a read-only library is kept in the user's own under its id, and the page says so. Classes: Library `NewPartViewModel` (three files: state, steps, the part it makes),
`PartPieceViewModel`, `PartEditorOpening.ShowNewPartAsync`.

| Where | What it asks |
|---|---|
| Left: what it is | a card with its picture: relay, fuse, lamp, motor, switch, solenoid, sensor, connector, ECU, other; the search finds every device group of the libraries that starts with a function. *Copy an existing part…* |
| Middle: its pins | the kind's own questions (relay contacts, connector rows and columns); one card per **piece**: its name, its picture with a field at each pin for the number printed there (Canvas.Avalonia `SymbolPinBoard`), *Change…* = the symbols of its type and *Draw it yourself…* (the symbol editor on a copy of the picture shown, named after the part; nothing is asked on the way). *+ Add a piece…*; the pins no piece has (`1..48`) |
| Top, and under the pins | maker (completed from the libraries' makers; the last one is there already), part number, description; the technical values of the group and the pieces; product group, *All fields…*. Foot: library, what is still missing, *Save*, *Save and place* (a project is open) |

- **I/O channels** (CR-53, 2026-12-20). In a controller (a group under `electrical/control`), and in any part that has one, the functions whose
  type has `io` are the lines of a table: name, type, pins in the order of the type's points (`49, 48` for H, L), largest current. No pictures.
  One line above adds a run: type, count (1…400), the name of the first (`IN0100` → `IN0101`…), the connector, the first pin or a list (`1..16, A1..A8`), the
  current; `X2.5` is pin 5 of the connector X2, made by naming it, a plain `5` is on the first connector (`Editing/PinNames`); under it what will be added, or why not. Selected lines change type or current together; Delete removes them. *Can also be…* (the strip, or the
  line's cell) ticks the other kinds a project may set the channels to: those with the same points. A pin no channel has is a line of the
  type *Just a pin* (CR-56). *Paste from Excel* (Ctrl+V) reads the pin table of a datasheet (`Editing/PinTable`, `Editing/PinKinds`); what it does not say is left ticked. The id of a channel is made from its name; a copied one keeps its id, values, other kinds and pin data. Classes:
  `NewChannelsViewModel`, `PartChannelViewModel`, `Editing/ChannelSeries`, `Editing/PartChannels`.
- The footer says the first thing left to answer: a point without a pin, a pin on two points, a symbol not finished, a taken id.
- *Draw a new one…* opens the New symbol dialog for that type, then the symbol editor with *Save and back to the part*; closing its tab
  brings the dialog back on the same step with everything typed. A symbol changed to another type is not used, and that is said.
- A pin called something else keeps its name and data. The part stores no link its functions give (ADR 0023 §8); a value is stored on
  the function that has it. A symbol is named only when it is not the one the type draws anyway.
- Id = `slug(maker)/slug(part number)`; slug = lower case, every run of characters outside `a-z 0-9 . _ - +` becomes one `-`, trimmed of `-`.
- A **copy** (*Save as*, *Duplicate to edit*) opens on step 3 with every field of the source but id, maker, number, revision (1) and
  provenance (`copy`, LB-09); step 2 is one *Back* away. The pins of a part with several connectors are
  written with their connector (`A.30`).
- *Save in* default: the last one used, else *My library*. `NEWCONNECTOR` opens on step 2 of the connector.

### PE-02 Working copy, undo, save (Sdk growth, CORE-F6)
The editor holds a `Part` working copy; every edit replaces it (immutable record) and pushes the previous one on the
editor's own undo stack (limit 100).
```csharp
namespace Dcad.Sdk.Ui;
public interface IEditHistory { bool CanUndo { get; } bool CanRedo { get; } string? UndoDescription { get; }
    string? RedoDescription { get; } void Undo(); void Redo(); event EventHandler? HistoryChanged; }
public interface ISaveableDocument { bool IsDirty { get; } Task<bool> SaveAsync(); event EventHandler? DirtyChanged; }
```
When the active document's content (or its data context) implements them, the shell's Undo / Redo (`Ctrl+Z`,
`Ctrl+Y`, Quick Access, tooltips) and Save (`Ctrl+S`) act on **it** instead of the project. Closing such a tab while
dirty, closing the project or the app, asks per dirty document `Save changes to {0}?` / `Lưu thay đổi của {0}?`
(Save / Don't save / Cancel). The History tab shows the project's steps only.

Save:
- to a **library**: `ILibraryService.SavePart` (LB-02). Success toast `Saved {0} (revision {1}) to "{2}".` /
  `Đã lưu {0} (bản {1}) vào "{2}".` When the open project holds a copy with a lower revision, the toast has the link
  *Update the project…* (LB-30; before S6 the link is absent).
- to the **project**: `AddLocalPart` for a new part, else `UpdateLocalPart(part, pinMap, dropWires)` (CORE-F4). When
  the change removes or renames pins that wires use, the pin choice panel of LB-30 is shown first (same view model);
  Cancel there cancels the save.
- Save is disabled while the validation list (PE-08) has an error. `Ctrl+S` then shows the first error as a toast.

### PE-03 Layout
```
┌ f-20 ● ────────────────────────────────────────────────────────────────────────────────┐
│ [Save] [Save as…] [Place] │ [Undo] [Redo] │ acme/f-20 · My library · revision 3          │ 40 px toolbar
├───────────────────────────────────────────────────────────┬────────────────────────────┤
│ [General] [Pins] [Links] [Symbols] [Attributes]           │  PREVIEW   [role ▾]          │
│                                                           │  ┌──────────────────────┐   │
│   (the selected tab, scrolls)                             │  │  symbol, pin ids      │   │
│                                                           │  └──────────────────────┘   │
│                                                           │  CHECKS                      │
│                                                           │  ✖ Pin P.3 is declared twice │
│                                                           │  ⚠ No rated current          │
└───────────────────────────────────────────────────────────┴────────────────────────────┘
```
Right pane 320 px (240–480, kept). *Save as…* = LB-09 Duplicate. *Place* (enabled when saved, a project and a page
are open): activates the last active page and takes the part in hand; a part saved to a library is embedded by the
placement as usual.

## B. Tabs

### PE-04 General
| Field (en · vi) | Control | Rule |
|---|---|---|
| Maker · Hãng | text | required |
| Part number · Mã linh kiện | text | required |
| Id · Mã định danh | read-only text + *Change…* | new part: follows maker and part number until saved; saved part: *Change…* = Save as (an id is never renamed in place) |
| Description · Mô tả | text | — |
| Category · Nhóm | combo of the device and non-device categories, localized | required |
| Tag prefix · Tiền tố mã hiệu | text, 0–3 letters A–Z | empty = the category's prefix, shown as placeholder |
| Licence · Giấy phép | editable combo: `Proprietary`, `CC-BY-SA-4.0`, `CC0-1.0` | written to `Provenance.License` |
| Verified · Đã kiểm | check box | sets `Completeness = Verified`; enabled only when the checks show no warning |
| **Template** · **Mẫu** | check box *Use for symbol-first placing* · *Dùng khi vẽ từ ký hiệu* | on = `Template` not null; shows the four fields below |
| Default for · Mặc định cho | symbol list with *Add…* / remove | symbols this part maps (PE-07) |
| Value attribute · Thuộc tính giá trị | combo of the category's number attributes (PE-09) + none | — |
| Presets · Giá trị gợi ý | text, space-separated | each must pass SF-04's syntax |
| Rate the pins from the value · Lấy dòng định mức chân theo giá trị | check box | enabled when the attribute's unit is A |

### PE-05 Pins
Left: ports list (`P`, `X1`…) with *Add port*, *Remove*, rename in place (F2); per port: Kind combo
(connector / stud / blade / solder / flying lead), *Dynamic* check box (a dynamic port has no pin grid). Right: the
pin grid of the selected port (ProDataGrid):

| Column | Edit | Rule |
|---|---|---|
| Pin · Chân | text | required, unique in the port |
| Name · Tên | text | — |
| Function · Chức năng | combo of `PinFunction`, localized | default as `PinDef`'s |
| Max current (A) · Dòng tối đa (A) | number ≥ 0, empty = none | — |
| every other scalar field of `PinDef` ([04 §2](../../../04-domain-model.md)) | by its type | — |
| I/O | read-only summary | edited with M6-T8 |

- *Add pin* (`Ins`): a row after the selection, id = the last numeric id + 1, else empty.
- *Add pins…*: `Count [12]  First [1]  Pattern [{n}]` → ids from the pattern (`{n}` number, `{a}` letter A, B…;
  `A{n}` gives A1, A2…). Preview of the first three ids.
- *Delete* (`Del`), *Move up / down* (`Alt+Up / Down`); multi-row.
- **Paste** (`Ctrl+V`) of tab-separated text: columns in grid order starting at the focused cell; new rows are
  appended; every cell is validated first, and an invalid one applies nothing and is named (as the Devices grid does).
- Removing or renaming a pin updates the links and the symbol maps that name it (a removed pin's link rows are
  removed; its map rows become empty, a check error until fixed).

### PE-06 Links
Grid: Pin A (combo `port.pin`), Pin B, Kind (short / fuse / coil / contact NO / contact NC / load / other,
localized). *Add link*, *Delete*. Buttons that fill by category when the pins exist: *Relay 30 85 86 87 87a*,
*Two-pin load*, *Two-pin fuse*. Checks: both ends exist and differ (as `PartValidator`).

### PE-07 Symbols
```
Roles                     Role: [coil      ]    Drawn by: (•) Library symbol [dcad.iec/relay-coil …] [New symbol…]
┌──────────────┐                              ( ) Own drawing (embedded)   [Convert to library symbol…]
│ coil         │                              ( ) Generated box
│ contact      │          Symbol pin   Part pin
│              │          A1           [P.86 ▾]
└──────────────┘          A2           [P.85 ▾]        [Auto-map]
[Add role] [Remove]
```
- A part with no role is drawn by the category default or the generator (REP-03); the preview shows which.
- *Library symbol …* opens the symbol picker: the Library Manager's symbol list as a dialog (search, preview, OK).
- *Auto-map*: by equal id, then the remaining symbol pins take the remaining part pins in order.
- *New symbol…*: the symbol editor (SD-01) on a new symbol in the same target with as many pins as the part has
  unmapped; when it is saved this role uses it.
- *Own drawing*: a part that has `Part.Symbols[role]` shows it read-only; *Convert to library symbol…* asks a symbol
  id, saves a `LibrarySymbol` with the drawing and pins to the same target, and replaces the own drawing by a map.
- Role names: lower case letters, digits and `-`; unique. The first role is what placing shows first.
- Checks: every symbol pin mapped once to an existing part pin (as the validator, [05 §7](../../../05-file-format.md)).

### PE-08 Checks pane
Lists, live (200 ms after an edit): errors (✖) from `PartValidator.Validate`, from the symbol-map rules and from
`ILibraryService` pre-checks; warnings (⚠) = what `PartValidationReport.Missing` names for *Complete*. A click
focuses the field. Messages are localized through a table keyed by the validator's codes (`PART_PIN_DUPLICATE` →
`Pin {0} is declared twice.` / `Chân {0} bị khai báo hai lần.`); a code with no entry shows the validator's English
text.

### PE-09 Attributes and their definitions (CORE-B7)
`library/attribute-defs.json` (bundled; a user source may carry its own file, merged by key, first source wins):
```json
{ "formatVersion": 1, "attributes": [
  { "key": "ratingA", "type": "number", "unit": "A", "names": { "en": "Rated current", "vi": "Dòng định mức" },
    "categories": ["fuse"], "required": true } ] }
```
`type`: `number` | `text` | `choice` (+ `choices: []`). Initial content:

| key | type, unit | en · vi | categories | required for Complete |
|---|---|---|---|---|
| ratingA | number, A | Rated current · Dòng định mức | fuse | yes |
| ratedCurrentA | number, A | Load current · Dòng tải | lamp, motor, actuator | no |
| powerW | number, W | Power · Công suất | lamp, actuator | no |
| voltage | number, V | Voltage · Điện áp | battery, generic | no |
| capacityAh | number, Ah | Capacity · Dung lượng | battery | no |
| coilVoltage | text | Coil voltage · Điện áp cuộn | relay | no |
| contactRating | text | Contact rating · Dòng tiếp điểm | relay | no |
| resistance | number, Ω | Resistance · Điện trở | generic | no |
| capacitance | number, F | Capacitance · Điện dung | generic | no |

`ratedCurrentA` replaces today's `RatedCurrentA` (read by ELEC003): the rule, the bundled parts and the samples change
in the same commit (decision D-45). The tab shows one row per definition of the part's category (label, value box by
type, unit), then *Other attributes*: a free key / value grid for keys without a definition. Number boxes accept
SF-04's syntax.

## C. Connector wizard

### PE-10 Connector wizard (`NEWCONNECTOR`)
Makes a device part whose port is an n-way connector, or adds such a port to the part open in the editor (Pins tab ▸
*Add connector port…*). Housing parts with cavity geometry are U4.5 / M9-T4, not here.
```
Connector wizard                                         520 × auto
  Rows [2]   Columns [6]        →  12 pins
  Numbering:  (•) Row by row   ( ) Column by column   ( ) Snake
  Start at:   [1]    Pattern: [{n}]          {n} number · {r} row letter · {c} column number
  Port id:    [X1]   Kind: [Connector ▾]
  Preview:    1  2  3  4  5  6
              7  8  9 10 11 12
  [ Create ] [ Cancel ]
```
Rows and columns 1–40 each, at most 400 pins. *Row by row*: left to right, top row first; *Column by column*: top to
bottom, left column first; *Snake*: row by row, every second row right to left. `{r}{c}` gives A1…B6. Duplicate ids
from a pattern without a varying token disable Create with `The pattern gives the same id twice.` /
`Mẫu tạo ra hai chân trùng mã.` `NEWCONNECTOR` is New component (PE-01) with the connector picked.
**Tests.** `ConnectorNumberingTests`: the three orders at 2 × 6 and 3 × 4, patterns `{n}`, `A{n}`, `{r}{c}`, limits.

## D. Tests and acceptance

**Tests.** `PartEditorViewModelTests` (App.Tests or `Dcad.Modules.Library.Tests`): new part from blank / symbol /
copy; id slug; each tab's edits and its undo; paste of pins; pin rename follows into links and maps; auto-map; save to
a library (file exists, revision), to the project (one undo step), blocked by an error; read-only mode;
`IEditHistory` / `ISaveableDocument` routing in the shell (`ShellEditRoutingTests`); dirty close prompt.

| Given | When | Then |
|---|---|---|
| My library, no project | `NEWPART`: Fuse, Next, Next, maker ACME, number F-20, rated current 20; Save | `acme/f-20.json` exists in My library, revision 1, complete; it is in the Parts tab |
| a project and a page open | *Place* in the editor, click the page | F1 with part `acme/f-20`; the project holds a copy |
| the editor on `acme/f-20` | add a pin, `Ctrl+Z` | the pin is gone; the project's undo history is untouched |
| `NEWCONNECTOR` | 2 × 6, snake, Next, maker and number, saved to the project | a part with port X1 and pins 1…12 in snake order, one undo step in the project |
| a bundled part | F2 in the Library Manager | read-only editor with *Duplicate to edit…* |
