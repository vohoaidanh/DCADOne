> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **S7** ([PLAN.md](../../PLAN.md)) · Decisions: [CR-08](../../decisions.md#4-change-requests)

# 19 — Drawing productivity and the open ends of U3

Two parts. **A** closes what steps U3.2…U3.10 list as done or left but the code lacks (audit of 2026-11-10: ribbon
bindings in `Ribbon/SchematicRibbon.cs`, `ISettingsPage` implementations, the *Left* notes of the status board in
[PLAN.md §4](../../PLAN.md#4-step-status-board)). **B** adds the few interactions that most cut the number of clicks per
device and wire. Nothing here changes the model except DP-12.

---

## A. Open ends

### DP-G1 Ribbon items with no command
Every item below is in the ribbon catalogue with a built step, and runs nothing today. Each gets a typed command of
the Schematic scope, bound in `SchematicRibbon`, with en / vi messages.

| Item | Command (alias) | Behaviour |
|---|---|---|
| SR-HOME-06 Select all | `SELECTALL` (`Ctrl+A` on a page) | selects every selectable item of the active page that the selection filter allows |
| SR-HOME-08 Selection filter | `SELFILTER` | drop-down of five check items: Symbols, Wires, Labels, Texts, Graphics (all on). An unchecked kind is not selected by click, window or Select all, and is not hit by hover. Kept per session (not saved). The status bar shows `FILTER` in orange while any is off; click = all on |
| SR-HOME-15 Match properties | `MATCHPROP` (`MA`) | with one item selected: it is the source; the cursor becomes a brush; each click on an item of the same kind copies: wire → CSA, colour, wire type; text / label → height, alignment, bold, italic, frame; symbol → rotation, mirror, second-line choice. One undo step per click ("Match properties"). Esc ends. Nothing selected: `Select the item to copy from first.` / `Hãy chọn đối tượng mẫu trước.` |
| SR-INS-15 Image | `IMAGE` | file dialog (png, jpg, svg; at most 5 MB, CORE-B6), then the image follows the cursor at its natural size capped to 100 mm wide; click places; `AddAsset` + `AddSheetGraphic` in one `Transaction` "Insert image"; resize by corner grips keeping the ratio (Shift = free) |
| SR-WIRE-09, SR-WT-05 Add bend | `ADDBEND` | WR-13: on a wire segment (context menu, or the command then a click on a segment): the segment gets a 5 mm step at the point, the wire becomes Manual; *Remove bend* on a vertex grip's context menu merges its two neighbours when they are collinear after removal, else removes the vertex and keeps the path orthogonal by moving the next vertex. One undo step each |
| SR-WIRE-15 Shield group | `SHIELD` | as `TWIST` (exists) for `Wire.ShieldGroup`: with ≥ 1 wire selected asks a group name (default the next free `SH1`…), empty = remove from the group; one undo step |
| SR-PAGE-09 Template | combo (`IRibbonChoices`) | the active page's template; options = the project's templates; choosing runs `UpdateSheet` with the template |
| SR-VIEW-09 Cross-references | `XREFS` | toggle drawing of cross-reference texts on every page (`AppSettings.ShowCrossReferences`, default on); never affects PDF |
| SR-SYM-03 Align | `ALIGN` | same command as SR-HOME-12 |
| SR-SYM-04 Lock position | `LOCK` / `UNLOCK` | toggles by `SelectionIsLocked`; pressed look when locked |
| SR-SYM-09 Show all locations | `SHOWLOCATIONS` | same command as SR-DEV-05 |
| SR-SYM-10 Go to related | `GOTORELATED` | same command as SR-DEV-07 |
| SR-TXT-01 Edit text | `EDITTEXT` (`F2`) | in-place edit of the one selected text or label (TX-01) |
| SR-TXT-02 Height | combo | 1.8 / 2.5 / 3.5 / 5 / 7 mm of the selected texts and labels (`UpdateText` / `UpdateLabel`, one step) |
| SR-TXT-03 Align | combo | Left / Centre / Right |
| SR-TXT-04 Rotate | `ROTATE` | same command as SR-HOME-10 for texts |
| SR-TXT-05 Bold, SR-TXT-06 Frame | toggles | `TextNote.Bold`, `Framed` of the selected texts; pressed look from the selection (mixed = not pressed) |

A view toggle of the ribbon (SR-VIEW-06…11, SR-HOME-17…19) shows the **pressed look** from its state
(`RibbonItemSpec.State`); the three that lack it today get one. A tool started from a navigation tab (place a part,
a symbol) clears the pressed look of *Select* and presses nothing (S-U3.2 note).
**Test.** `RibbonTests`: no item whose step is built is unbound (the existing U2.5 guard, widened to every step up to
S7; items of later steps are listed by id in the test).
**Built (S7 a, 2026-11-16).** Every item of the table runs, except SR-INS-15 *Image* (needs CORE-B6 project assets:
slice a3). D-104: pressed looks through Sdk `IRibbonToggle`; the selection filter is a drop-down of check items
(`SelectionFilterChoices`, box text *All* / *4 of 5*, no status-bar field) kept per session in
`SchematicPages.SelectionFilter` (`InteractionState.UnselectableKinds`); *Add bend* puts a 5 mm notch (out and back, so
both ends keep their direction) the user drags into shape, *Remove bend* (context menu on a corner, `REMOVEBEND`) slides
the next or previous point so the path stays orthogonal - a corner next to a pin cannot go; cross-references are the
module setting `schematic.showCrossReferences`; `LOCKPOSITION` is the toggle (LOCK / UNLOCK stay); MATCHPROP copies a
text's look to a label as its height only. Also bound: the Library tab's S4 / S6 items (Edit part takes the selected
device's part, Update from library, Purge, Export / Import package, New symbol); *Promote* and the connector wizard
stay unbound (they live in the Library page).

### DP-G2 Settings pages
Only *General* exists. The pages of [settings.md](settings.md) are built as `ISettingsPage`s of the Schematic module
(ST-03…ST-07) and the shell (ST-02). A key that exists keeps its name; every value applies at once; each page has
*Reset this page*.

| Page | Setting (en · vi) | `AppSettings` key | Type, range | Default |
|---|---|---|---|---|
| ST-01 General | Language · Ngôn ngữ (moved from View; "applies at restart") | `Language` | en, vi | en |
| ST-02 Appearance | Theme · Giao diện | `Theme` | Light, Dark, System | System |
| | Interface size · Cỡ giao diện | `UiScale` | 90–150 %, step 10 | 100 |
| ST-03 Canvas | Smooth zoom · Thu phóng mượt | `SmoothZoom` | bool | on |
| | Full-screen crosshair · Con trỏ chữ thập toàn màn hình | `Crosshair` | bool | off |
| | Prompt near the cursor · Lời nhắc cạnh con trỏ | `PromptNearCursor` | bool | on |
| | Highlight under the cursor · Làm nổi đối tượng dưới con trỏ | `HoverHighlight` | bool | on |
| ST-04 Grid and snap | Show grid · Hiện lưới | `ShowGrid` | bool | on |
| | Grid style · Kiểu lưới | `GridStyle` | Dots, Lines | Dots |
| | Grid step of new pages · Bước lưới trang mới | `DefaultGridStepMm` | 1, 2.5, 5, 10 | 2.5 |
| | Snap to pins / wire ends / wires · Bắt chân / đầu dây / dây | `SnapPin`, `SnapEndpoint`, `SnapSegment` | bool | on |
| | Snap distance · Khoảng bắt | `SnapRadiusPx` | 4–20 px | 8 |
| ST-05 Drawing defaults | Keep automatic wires apart · Tách các dây tự động nằm đè lên nhau (CR-47) | `KeepWiresApart`* | bool | on |
| ST-05 Drawing defaults | Pin numbers, Wire numbers, Wire colours, Cross-references · Số chân, Số dây, Màu dây, Tham chiếu chéo | `ShowPinNumbers`*, `ShowWireNumbers`, `ShowWireColours`, `ShowCrossReferences` | bool | on |
| | *Project settings…* button (tag format, cross-reference format, text heights: PR-03) | — | — | — |
| ST-06 Wire tool | Keep drawing after a wire · Vẽ tiếp sau mỗi dây | `WireContinuous` | bool | on |
| | Chain wires · Vẽ nối tiếp (DP-07) | `WireChain` | bool | off |
| | A second wire on a pin · Dây thứ hai trên một chân | `SecondWire` | Ask, Allow, Splice | Ask |
| | Connect facing pins when placing · Tự nối chân đối diện khi đặt (DP-05) | `AutoConnect` | bool | off |
| | Insert into a wire when placed on it · Chèn vào dây khi đặt lên dây (DP-04) | `InsertIntoWire` | bool | on |
| ST-07 Placement | Keep placing the same part · Đặt liên tiếp cùng linh kiện | `RepeatPlacement` | bool | on |
| | Then place remaining symbols · Đặt tiếp các ký hiệu còn lại (SF-06) | `PlaceRemainingSymbols` | bool | on |
| | Open properties after placing · Mở thuộc tính sau khi đặt | `PropertiesAfterPlacing` | bool | off |

\* where a value is already project data (pin numbers, SY-13) the page edits the open project's value and is disabled
without a project. Dropped from settings.md: paper / selection colours and level-of-detail thresholds (they stay in
`DrawingStyle`), icon size, obstacle avoidance (WR-05, Deferred), ST-08 rebinding (Deferred).
**Tests.** One view-model test per page (round trip, reset); a test per setting that its consumer reads it.
**Built (S7 b, 2026-11-16, D-105).** ST-01 gets *Language*; ST-02 Appearance (Theme, Interface size, Show grid, Prompt
near the cursor) is the shell's page; ST-03 to ST-07 are the module's (`SchematicSettingsPages`, keys `schematic.*`).
Consumers: smooth zoom, crosshair (drawn by `CadCanvasControl`), hover, grid lines (`RenderOptions.GridLines`), grid
step of a page seen for the first time, snap per kind and distance (`SnapEngine.SnapToPins` / `ToEndpoints` /
`ToSegments`), cross-references, continuous wire and second wire (the Tool tab's `WireDefaults` start from them and
write them back), repeat placement, place remaining symbols, properties after placing. *Chain wires*, *Connect facing
pins* and *Insert into a wire* are stored here and read by slices f / g (DP-04, DP-05, DP-07).

### DP-G3 Leftovers by step
| From | Item | To do |
|---|---|---|
| U3.5 | Shift+Space, Shift+M | Shift+Space / Shift+R turn clockwise; Shift+M mirrors top / bottom (`TurnSymbols` has both) |
| U3.5 | A locked symbol shows no mark and moves by Properties X / Y | a 2 mm padlock glyph at the symbol's upper right while it is selected or hovered (never printed); X / Y, Rotation, Mirrored are read-only for a locked symbol, tooltip `Locked. Unlock to move.` / `Đã khoá. Mở khoá để di chuyển.` |
| U3.5 | `PASTEMULTIPLE` and `REPLACE` ask by typing | dialogs: *Paste multiple* (Count 2–100, ΔX, ΔY in mm, default 2 / 20 / 0, preview text `Makes n copies`); *Find and replace* (Find, Replace with, scope This page / Project, Match case, lists the matches with check boxes, *Replace selected*). The typed forms stay |
| U3.5 | FIND lists in Output, labels and texts are not links | Output gets a *Find results* tab (SH-12 placement Bottom): one row per match (kind icon, text, page); click selects and reveals any kind (device, wire, label, text) |
| U3.5 | Paste leaves out a copied device's load device and wires with an off-sheet end | the load device reference is kept when the load is among the copies, else cleared (today: always cleared); a wire with one off-sheet end is copied when both its pins' devices are copied |
| U3.4 | `ReconnectWireEnd` silently drops the wire's other drawings at the old pin | the command keeps drawings on other pages when the pin they show did not change; when they must go, the Output says `Wire {0}: its drawing on page {1} was removed.` / `Dây {0}: nét vẽ trên trang {1} đã bị xoá.` |
| U3.4 | Highlight net selects wires, not pins | pins of the net get the hover ring while the net is highlighted |
| U3.2 | Two-digit pin numbers touch the body at low zoom | pin numbers hide below the VS-10 text threshold (as other texts) |
| U3.2 | The shell's Filter box above tabs with their own search | LB-10 (`HasOwnSearch`) |
| CR-06 | A wire in the Wires table with no drawing anywhere | Wires table: column *Drawn* (`✓` / `—`) and a filter chip *Not drawn* (`Chưa vẽ`); on a page, a pin whose wires are all undrawn on this page shows a grey ring ⌀ 1 mm instead of nothing (tooltip `Wired, not drawn on this page` / `Đã nối dây, chưa vẽ trên trang này`) |
| CR-05 | Telex / Unikey may change a letter before the app sees it | shortcuts are matched on the **physical key** (`KeyEventArgs.PhysicalKey`), not the produced text; check by hand with Unikey on |

**Built (S7 c, 2026-11-16).** Shift+Space / Shift+R turn clockwise, Shift+M mirrors top to bottom (one step: a mirror
and a half turn; `CadCanvasControl.ToolKeyModifiers`); a locked symbol shows a 2 mm padlock (interaction layer, never
printed) and its X / Y / Rotation / Mirrored are read only with a padlock after the label (the Properties rebuild on
Lock / Unlock); *Find and replace* (`FINDREPLACE` / `FR`, Ctrl+H, or REPLACE with nothing typed) and *Paste multiple*
(PASTEMULTIPLE with nothing typed) are dialogs, the typed forms stay; FIND fills the *Find results* tab (a module panel
placed Bottom - the shell's placeholder tab is gone; `IUiHost.ShowNavigationTab` also shows a Bottom panel) and a click
selects and shows a device, wire, label or text; paste keeps a copied output's load when the load is copied, and copies
a wire with one off-sheet end when both its pins' devices are copied; a wire end moved to another pin says each of its
drawings removed on another page; HIGHLIGHTNET rings the net's pins until the selection changes; pin numbers hide below
the symbol-detail threshold (6 px); the Wires table has *Drawn* and the chip *Not drawn*, and a pin wired but not drawn
on its page has a grey ring (tooltip says so); letter shortcuts are matched on the physical key. LB-10 `HasOwnSearch`
needs nothing: CR-10 removed the shell's filter box above the navigators.

### DP-G4 One localization pass
Every message, prompt and undo description shown to the user from `Dcad.Modules.Schematic` and `Dcad.Modules.Library`
comes from `.resx` (en + vi). Core command descriptions stay English in Core and are mapped at the shell: a table
`UndoDescriptions.resx` keyed by the command's type name with `{0}` arguments supplied by a new optional
`IDocumentCommand.DescriptionArguments` (default empty); a command with no entry shows its English `Description`.
**Test.** `Dcad.Architecture.Tests.NoUserLiteralsTests`: no call of `Report(`, `Ask(`, or a `StepSession` prompt in
`Dcad.Modules.*` takes a string literal or an interpolated string whose text has a letter outside `{}`; the command
name prefix (`"FIND: "`) is added by a helper.
**Done so far (2026-11-14, review after CR-10):** every literal text of the module's XAML (81 labels, titles,
placeholders of the device, wire, page, project, location and colour dialogs), the dialogs' validation errors, the
Devices and Project navigators' menus, and the App's command box hint. Left: about 70 `Report("…")` command messages.
**Built (S7 d, 2026-11-16, D-106).** Every `Report` / `Ask` / editor message / typed-command prompt / transaction name
of the modules is in .resx (about 75 messages and 25 undo names moved; `SchematicStrings.Said` adds the command name);
Core command descriptions are mapped at the shell (`UndoDescriptions.resx`, `IDocumentCommand.DescriptionKey` /
`DescriptionArguments`, `DocumentStore.Describe`). Left in English on purpose: Core's validation and command error texts
(`CommandErrors`, `DocumentValidator`) and DRC rule messages - a later catalogue.

### DP-G5 A shell that knows no module (review 2026-11-14)
The shell's Properties panel (`Dcad.App.ViewModels.PropertiesViewModel`) builds the Schematic sections itself and
reaches into the module (`SchematicPages.AskJoinByTag`, `SymbolChannels`, `WireDefaults`, `SchematicStrings`); the
New device dialog (`NewDeviceViewModel`) uses the module's `DeviceTagSuggester`. A second module (Harness, Layout) or a
plugin could not add its own sections the same way, and the shell cannot be built without Schematic. **Change:** the
device / symbol / wire / sheet sections move into the module behind a property-section contribution (an extension of
`IPropertyEditorContribution` that owns a whole section, ordered, with the shell keeping only the frame, multi-select
`(varies)` and the one-transaction rule); New device becomes the module's dialog. Needs a CR (Sdk contract) before work. **Done 2026-11-14 as CR-12** (decisions.md §1.8, slice S3 f).
**Test.** an architecture rule: `Dcad.App` references no `Dcad.Modules.*` type except in its composition root.

### DP-G6 A drawing that cannot be read is said, not skipped (review 2026-11-14)
A symbol path (`PathPrimitive.Data`) that is not valid SVG path data is drawn as nothing and measured as an empty box
(`Renderer`, `SceneBuilder.PathBounds` catch everything). **Change:** the library load reports it (`LIB_BAD_PATH`,
file and symbol id) and `DocumentValidator` rejects it in a project symbol; the renderer keeps its guard.

## B. Faster drawing

### DP-01 Quick insert (`INSERT`, key `I` or `Insert`)
> **Removed 2026-12-05 (owner):** it was not faster than P. The `Insert` key and the ribbon’s Insert item open the Insert
> dialog on its Part tab, as P does (CR-37); `INSERT`, `I` and `QuickInsertViewModel` are gone.

A search box at the cursor that puts anything placeable in hand without the left column.
```
        ┌───────────────────────────────────────────┐   360 px wide, at the cursor (kept inside the window)
        │ 🔍 fu|                                    │
        ├───────────────────────────────────────────┤
        │ ○ F3 · fuse-blade            not placed   │   devices with a role not placed yet
        │ ◇ Fuse                       symbol       │   palette symbols (SF-01)
        │ ● fuse-ato-10a · Generic     part         │   device parts (LB-10)
        │ ● fuse-ato-15a · Generic     part         │
        └───────────────────────────────────────────┘   at most 10 rows; ↑ ↓ move, Enter takes, Esc closes
```
- Empty text: the 5 most recent placements of this session, then favourites.
- Ranking: devices not fully placed whose tag starts with the text; then symbols, then parts; inside a group: name
  starts with the text, then contains it; then by name. Search terms as LB-05 (`key:value` included).
- Enter (or a click): device → `PD <tag>`; symbol → SF-03; part → SY-19. The box closes and the ghost is at the
  cursor. Tab completes the text to the selected row's name.
- Opens only on a page, when no command waits for typed text. Layer: Schematic module, shown through the on-canvas
  input host (SH-14).
**Tests.** (Removed with the item by CR-37.)
**Built (S7 e, 2026-11-16, D-107), DP-01 removed by CR-37 (owner, 2026-12-05).** DP-02 through
`IUiHost.RepeatWith`; DP-03 `InPlaceEditViewModel` (F2 / EDITTEXT on one symbol or one wire). Tests: `FasterDrawingTests`.

### DP-02 Repeat
Enter on a page with no tool running and nothing being typed repeats the last command (the context menu's *Repeat*
exists). After a placement tool this takes the same part or symbol in hand again.

### DP-03 Edit in place (`F2`)
One selected item, `F2` (or a slow second click on a text):
symbol → a text box over its tag with the tag selected; Tab moves to the value (when the part has one, SF-04), then
to the description; Enter applies all changed fields as one `Transaction` ("Edit K1"), Esc discards. Wire → its number
(the box at the number text nearest the cursor, or at the wire's middle). Text / label → TX-01 (exists). A rejected
value keeps the box open with the message under it.

### DP-04 Insert into a wire
When a placement or a move ends with **two pins of one symbol on one straight segment of one wire drawing** (both
connection points on the segment, between its ends), and `InsertIntoWire` is on and Alt is not held: the wire `A–B`
is cut. In the same `Transaction` as the placement ("Place F3 into wire 14"): `UpdateWire` makes the wire `A–p1`
(p1 = the symbol pin nearer to A along the segment), `AddWire` makes `p2–B` with the next free number and the same
CSA, colour, type and signal name, and the drawings are rebuilt Auto for both. The ghost shows the cut with two small
gaps while it is over the wire. A symbol with one pin on the segment is not inserted (use Splice). Cross-sheet wires
are cut only on the page where the symbol lands.
**Tests.** `InsertIntoWireTests`: horizontal and vertical segments, a turned symbol, Alt, the setting off, undo
restores one wire with its number, a pin outside the segment does nothing.

### DP-05 Connect facing pins (`AutoConnect`, status bar `AUTO`, `F4`)
Off by default. When on, while a symbol is in hand or dragged, each of its free pins `P` looks for a partner `Q`: a
free pin of another symbol on the same row or column, in `P`'s outward direction, whose outward direction is
opposite, at most 50 mm away, with no symbol body and no other pin between. Each pair is previewed as a dashed line
in the wire colour. On the click or drop the wires are created in the same `Transaction` (wire defaults of the Wiring
tab, next free numbers, Auto routing). Esc or `F4` before the click drops the previews. Connections are explicit
commands (ADR 0001); nothing is inferred later.
**Tests.** `AutoConnectTests`: facing pair, not facing, blocked by a body, over 50 mm, two pairs at once, undo.
**Built (S7 f, 2026-11-16).** DP-04 and DP-05 act after a placement click, merged into its undo step
(`DocumentStore.ExecuteMerged`); the geometry is Canvas `Tools.PinFacing` (`Partners`, `WireUnder`, tested on scenes).
DP-04 cuts a wire drawn only on this page (a cross-sheet wire is left alone - a splice is the tool for it) and is not
done for a move yet; the ghost's two gaps over the wire are not drawn. DP-05 shows the dashed preview while the symbol is
in hand (*Connect facing pins*, ST-06); the status-bar `AUTO` field and F4 are not built (the setting is the switch).
Tests: `PinFacingTests`, `FasterDrawingTests`.

### DP-06 Drag-copy
Ctrl held when a drag of the selection **ends** duplicates instead of moving: `PasteItems` of the selection at the
drop offset (new tags and numbers as paste), one step "Duplicate n items". The ghost shows a `+` at the cursor while
Ctrl is down.

### DP-07 Chain wires (`WireChain`)
Wire tool option *Chain* (`Nối tiếp`; Tool tab and ST-06; key `H` toggles while the tool runs): after a wire ends on
pin B, the next wire starts at B at once (rubber band from B). The second-wire question is skipped for chained wires
(answer Allow). Esc ends the chain and stays in the tool.

### DP-08 Renumber tags (`RETAG`, Devices tab SR-DEV-18)
```
Renumber tags                                   420 × auto
  Devices:   (•) Selected (7)   ( ) This page   ( ) Whole project
  Order:     [ Left to right, then top to bottom ▾]     or: Top to bottom, then left to right
  Start at:  [1]     ☑ Keep gaps closed (K1, K2, K3…)
  Preview:   K3 → K1 · K7 → K2 · F12 → F1 …            first 8 changes, then "+ n more"
  [ Renumber ] [ Cancel ]
```
Per tag prefix (the letters before the trailing number), devices are ordered by page number, then by the position of
their first placed symbol in the chosen order; unplaced devices keep their tags. New tags must not collide with
devices outside the chosen set: a colliding number is skipped. One `Transaction` of `RenameDeviceTag` ("Renumber n
tags"). Devices whose tag has no trailing number are left.
**Tests.** `RetagTests`: both orders, collision skip, mixed prefixes, undo.
**Built (S7 g, 2026-11-16).** DP-06: Ctrl at the end of a drag pastes the copy at the drop offset, one step (the `+` at
the cursor is not drawn). DP-07: *Chain wires* (ST-06; H toggles it while the wire tool runs) starts the next wire at the
pin the last one ended on, with no second-wire question there; the Tool tab has no Chain box yet (the setting is it).
DP-08: `RETAG` / SR-DEV-18 (`Devices.Retag` plain C#, `RetagViewModel` / `RetagDialog`): renames through temporary tags
so swaps work; *Keep gaps closed* off starts each prefix at its own lowest number. Tests: `FasterDrawingTests`.

### DP-12 Ground symbol style (confirmed 2026-11-19, built, D-108)
Today a ground point is drawn by the generator; the three ground symbols of the library are not used. Proposal, to
confirm at the S7 gate before it is built: `ProjectSettings.Drawing.GroundSymbol` (`chassis` | `earth` | `signal`,
default `chassis`) names the library symbol every ground-point symbol is drawn with; Properties of a ground symbol
gets *Style* to override it per symbol (`SymbolInstance.Ext["dcad.ui.ground"]`). Open: whether the resolver may map a
built-in part to a library symbol when the bundled library is missing (fallback: the generator).

## C. Acceptance (S7)

| Given | When | Then |
|---|---|---|
| a page with a wire between E1 and S1 | `I`, "fuse", Enter, move over the wire, click | F1 sits in the wire; two wires, the second with the next number; one undo restores the single wire |
| `AUTO` on | place a lamp so that its pin faces a free relay pin 20 mm away | the dashed preview shows before the click; the click makes the device and the wire in one step |
| three relays selected | `RETAG`, whole page, Renumber | tags follow the reading order; one undo restores them |
| UI in Vietnamese | run FIND, ALIGN, PASTE, REPLACE, a rejected wire | every message is Vietnamese |
| Settings | open each page ST-01…ST-07, change one value, restart | the value is kept and its effect is visible |
| every ribbon tab | hover each enabled item | none says "not available"; each does what its tooltip says |
