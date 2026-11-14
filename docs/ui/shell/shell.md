# Shell — the workbench common to every workspace

Mockup: [shell.html](shell.html) (canonical for layout). Plan: **U2** ([PLAN.md](../PLAN.md)). The shell is the
frame; workspaces (Schematic, Harness, later Layout) fill it through the contracts of
[representations.md §5](../representations.md#5-module-contracts). The shell itself never knows about wires,
segments or pages.

Each item: **Behaviour** · **Labels** (en / vi, become `.resx` entries) · **Layer** · **Tests** · **Check**
(what the owner does at the gate) · **Step**. Old IDs replaced by an item are given as *Replaces*.

## 1. Regions

### SH-01 Regions and sizes
*Replaces LY-01, PN-15.* **Step U2.3.**

```
┌──────────────────────────────────────────────────────────────────────────────────────────────┐
│ Title bar 32 px: logo · Quick Access · workspace selector · project — document · search · ▢ ✕ │
├──────────────────────────────────────────────────────────────────────────────────────────────┤
│ Ribbon tabs 28 px: [File] Home Insert … View Help │ contextual tabs (purple)            ⌃  │
├──────────────────────────────────────────────────────────────────────────────────────────────┤
│ Ribbon body 86 px: groups of Large (54×64) and Small (3 rows × 21 px) buttons, captions     │
├─────────────┬──────────────────────────────────────────────────────────────────┬─────────────┤
│ Left column │ Document tabs 28 px                                              │ Right column│
│ 260 px      ├──────────────────────────────────────────────────────────────────┤ 300 px      │
│ navigators: │                                                                  │ Properties  │
│ Project ·   │ Drawing / document area                                          │ Props · Tool│
│ Devices     │                                                                  │ Display ·   │
│ (full       │                                                                  │ History     │
│ height)     │                                                                  │             │
├─────────────┴──────────────────────────────────────────────────────────────────┴─────────────┤
│ Output: tab strip 26 px (collapsed) · body 140 px when open                                  │
├──────────────────────────────────────────────────────────────────────────────────────────────┤
│ Status bar 24 px                                                                             │
└──────────────────────────────────────────────────────────────────────────────────────────────┘
```

| Region | Default | Range / collapsed | Remembered |
|---|---|---|---|
| Title bar | 32 px | — | — |
| Ribbon tabs | 28 px | — | — |
| Ribbon body | 86 px | 0 px when collapsed (SH-05) | collapsed state |
| Left column (navigators) | 260 px | 200–480 px; 30 px icon strip when collapsed | width, collapsed, active tab |
| Right column (Properties) | 300 px | 240–480 px; 30 px strip when collapsed | width, collapsed, active tab |
| Document tabs | 28 px | — | open documents (SH-18) |
| Output | 26 px collapsed / 140 px open | 80 px – 50 % of the window | open state, height, tab |
| Status bar | 24 px | — | — |

At 1920 × 1080 with Output collapsed the drawing area is about **1 360 × 850 px** (71 % of the width), and the whole
width less the left column when Properties is collapsed (CR-10).
**Layer** App (`MainWindow`, dock layout factory rebuilt). **Tests** layout factory test: regions present with
ids `shell.title`, `shell.ribbon`, `shell.left`, `shell.left.nav`, `shell.right.props`, `shell.docs`,
`shell.output`, `shell.status` (CR-10: no `shell.toolstrip`). **Check** drawing area ≥ 70 % of the width at 1920 px.

### SH-02 Title bar
*Replaces LY-02, WS-10.* **Step U2.3.**
Navy band (`#0B2A45` light, `#081521` dark) using Avalonia `ExtendClientAreaToDecorationsHint`; the OS caption
buttons stay. From left: app icon + "dcad", Quick Access (SH-03), workspace selector (SH-04), optional
workspace field (Harness: Active harness, see harness.md), centred title `Project* — Document`
(`*` = unsaved), command search box (opens SH-15), caption buttons. Empty parts drag the window; double-click
maximises; the maximise button maximises / restores like any app (Windows 11 snap layouts are not required, CR-03). Setting *Use the system title bar* falls back to the OS title bar.

| Label | en | vi |
|---|---|---|
| search placeholder | Search commands (Ctrl+Shift+P) | Tìm lệnh (Ctrl+Shift+P) |
| unsaved marker | `*` | `*` |

**Check** drag, maximise / restore; edit → `*` appears; save → disappears.

### SH-03 Quick Access toolbar
**Step U2.2.** Small icons in the title bar: Save (Ctrl+S), Undo (Ctrl+Z), Redo (Ctrl+Y) and a ▾ menu to add
or remove any ribbon command (stored in `AppSettings`). Tooltips show name and shortcut. Undo / Redo tooltips
show the step description ("Undo Move 3 symbols", SE-17).

### SH-04 Workspace selector
**Step U2.3.** Segmented control in the title bar built from `IWorkspaceContribution` (REP-11):
`Schematic · Harness · Layout` (vi: `Sơ đồ · Bộ dây · Bố trí`). A workspace whose module is not installed is
not shown. Shortcuts Ctrl+Shift+1/2/3. Choosing a workspace activates its last active document, or its
default document (Schematic: page 1; Harness: topology of the first harness, or the Harness wizard when the
project has none). See SH-24 for the linkage rules.

## 2. Ribbon

### SH-05 Ribbon host
*Replaces LY-04, WS-01, WS-02, WS-08.* **Step U2.2.**
- Built **from data** (REP-12): tab strip + body. Tabs are ordered by contribution order; `File` is always first
  (blue), `Help` always last.
- **Group**: items + caption (10 px, centred, grey). Groups are separated by a 1 px line.
- **Items**: *Large* 54 × 64 px (26 px icon over a two-line label), *Small* 21 px high (16 px icon + label),
  stacked three per column, *Combo* (label + value box, e.g. CSA `1.5 mm² ▾`), *Toggle* (pressed look when on).
- A disabled item is grey with a tooltip naming why ("Available in M6", "Select a wire first").
- **Tooltips**: name, shortcut / alias, one-line description, milestone when disabled.
- **Collapse**: `⌃` button, Ctrl+F1 or double-click a tab. Collapsed: clicking a tab shows the body over the
  drawing; running a command hides it again.
- **KeyTips**: pressing and releasing Alt shows letters on tabs and items (Alt, I, W = Insert ▸ Wire).
- **Overflow**: when the window is too narrow, groups collapse right to left into a single drop-down button
  showing the group caption; nothing wraps to a second row.

**Tests** ribbon-from-data: each item resolves to a registered command; labels exist in en and vi; KeyTips
unique per tab; overflow order. **Check** resize to 1366 px: groups collapse, no wrapping.

### SH-06 Contextual tabs
**Step U2.2.** Tabs that appear only while an entity of a declared kind is selected (REP-12), shown after the
normal tabs with a purple caption above them (`Wire`, `Symbol`, `Text`, `Segment`…) and purple tab text.
Selecting such an entity activates its contextual tab only if the user is not on another contextual tab
already; clearing the selection returns to the last normal tab.

### SH-07 File backstage
**Step U2.2** (host) · items in the step named. Clicking **File** covers the window below the title bar with a
blue navigation column and a content pane; Esc returns.

| ID | Item (en / vi) | Content | Step |
|---|---|---|---|
| SH-FILE-01 | Info / Thông tin | project properties summary (CORE-A7), revision, counts, folder, autosave; buttons Project properties…, Release revision… (M6) | U2.5 (summary), U3.7 (properties) |
| SH-FILE-02 | New / Mới | Empty project · From template (PR-01) | U2.5, U3.7 (wizard) |
| SH-FILE-03 | Open / Mở | folder picker | U2.5 |
| SH-FILE-04 | Recent / Gần đây | pinned + recent list with date and path | U2.5 |
| SH-FILE-05 | Save / Lưu (Ctrl+S) | — | U2.5 |
| SH-FILE-06 | Save as / Lưu thành (Ctrl+Shift+S) | folder picker | U2.5 |
| SH-FILE-07 | Close / Đóng (Ctrl+W) | PR-06 | U2.5 |
| SH-FILE-08 | Import / Nhập | Excel (M6), DXF (M8) — greyed until then | M6 |
| SH-FILE-09 | Export / Xuất | PDF, Excel (M6), DXF (M8), SVG (FB-11) | M6 / U4.8 |
| SH-FILE-10 | Print / In (Ctrl+P) | M6 | M6 |
| SH-FILE-11 | Settings / Cài đặt (Ctrl+,) | settings dialog (SH-21) | U2.5 |
| SH-FILE-12 | Exit / Thoát (Alt+F4) | unsaved-changes prompt | U2.5 |

### Shared ribbon tabs and groups (all workspaces)
**Step U2.3 / U2.4.** Workspaces add their own groups before these.

| ID | Tab ▸ Group ▸ Item | en | vi | Key | Step |
|---|---|---|---|---|---|
| SH-VIEW-01 | View ▸ Panels | Left column | Cột trái | Ctrl+B | U2.3 |
| SH-VIEW-02 | View ▸ Panels | Properties (right column) | Thuộc tính | Ctrl+E (show and focus) | S3 |
| SH-VIEW-03 | View ▸ Panels | Output | Kết quả | Ctrl+J | U2.3 |
| SH-VIEW-04 | View ▸ Panels | ~~Quick tools~~ (withdrawn, CR-10) | — | — | — |
| SH-VIEW-05 | View ▸ Window | Focus mode | Chế độ tập trung | Ctrl+Shift+F | U2.3 |
| SH-VIEW-06 | View ▸ Window | Full screen | Toàn màn hình | F11 | U2.3 |
| SH-VIEW-07 | View ▸ Window | Reset layout | Đặt lại bố cục | — | U2.3 |
| SH-VIEW-08 | View ▸ Appearance | Theme ▾ (System / Light / Dark) | Giao diện ▾ (Hệ thống / Sáng / Tối) | — | U2.3 |
| SH-VIEW-09 | View ▸ Appearance | Language ▾ (English / Tiếng Việt) | Ngôn ngữ ▾ | — | U2.3 |
| SH-VIEW-10 | View ▸ Window | New window (Deferred, SH-30) | Cửa sổ mới | — | Deferred |
| SH-HELP-01 | Help ▸ Help | User guide | Hướng dẫn sử dụng | F1 | U2.4 |
| SH-HELP-02 | Help ▸ Help | Keyboard shortcuts | Phím tắt | — | U2.4 |
| SH-HELP-03 | Help ▸ Help | Command reference | Danh sách lệnh | — | U2.4 |
| SH-HELP-04 | Help ▸ Help | About dcad | Giới thiệu dcad | — | U2.4 |
| SH-HELP-05 | Help ▸ Help | Welcome page | Trang chào mừng | — | U2.5 |

## 3. Left column, Properties, documents

### SH-08 Left column
*Replaces LY-06, LY-07, LY-08 (sidebar part).* **Step U2.3**, reworked by **CR-10 (S3 e1)**. One column on the left
holding only the active workspace's **navigators** (D-63), full height:
- **Navigation tabs** contributed by the workspace (REP-14). Schematic: `Project · Devices` (SC-NAV-01, SC-NAV-02);
  Harness: `Project · Harness`. Tab strip 30 px; each tab has a filter box and a tree / list. Ctrl+1 / Ctrl+2 select
  tab 1 / 2. A tab may have sub-tabs (Devices: Devices | Signals).
- **No Properties here** (it is the right column, SH-09). Parts and symbols are chosen in dialogs (DL-09, DL-10).
- **Collapse**: `⟨` button in the tab strip or Ctrl+B → a 30 px strip with the tab icons; clicking an icon
  slides the column in **over** the drawing; clicking the drawing hides it unless pinned (📌).
- Plugin panels with `Placement = Left` become tabs here, `Right` tabs of the right column, `Bottom` Output tabs
  (SH-26).

**Tests** collapse / expand / pin state machine; width persistence. **Check** Ctrl+B, click the drawing: it slides
away.

### SH-09 Properties panel
*Replaces PN-09, PN-10, PN-11, LY-07.* **Step U2.3** (framework), fields in the workspace steps. Since **CR-10
(S3 e1)** the panel is the **right column** (D-64): full height, 300 px (240–480), `⟩` or View ▸ Properties
collapses it to a 30 px strip (click = slide in over the drawing, 📌 pins it); Ctrl+E shows and focuses it.
- **Header**: icon, title (`Wire 14`), subtitle (`K1.X1.87 → E1.X1.1 · 1.5 RD/YE`); for several items:
  `3 symbols, 2 wires` (SE-20).
- **Tabs**: `Props` (or `Tool` while a tool runs) · `Display` · `History` (SH-29).
- **Sections** collapsible, label left (86 px) and editor right; units shown (mm, mm², A); enums as drop-downs;
  colours as swatch drop-downs.
- **Multi-selection**: common value or `(varies)`; an untouched `(varies)` field changes nothing; one edit on
  several items = one `Transaction` (exists since M5-T8).
- **Nothing selected**: the active document's own properties (page, harness…).
- **Tool options mode**: while a tool runs, the panel shows that tool's options (SC-TOOL-*, HC tools) and the
  `Tool` tab is active; Esc back to Select returns to the selection's properties.
- **Display tab**: the display toggles of the active document (pin numbers, wire numbers, colours,
  cross-references, DRC markers, colour by harness…), the same commands as the View tab.
- **Live preview** (U3.9): numeric fields update the drawing while typing; committed on Enter / focus loss.
- Invalid value: red border + message under the field; the document is not changed.

### SH-10 Document tabs
*Replaces LY-13, WS-05.* **Step U2.3.** Tabs `icon + title`: page `2 · Lights`, table `Wires`, topology
`W1 · Topology`. Icon by document kind (REP-13). Close on hover / middle-click; right-click: Close, Close
others, Close all, Properties…, Show in Project tab. Drag to reorder; tear off into a floating window
(Dock.Avalonia). Overflow `▾` lists all open documents. Ctrl+Tab / Ctrl+Shift+Tab cycle in tab order;
Ctrl+F4 closes.

### SH-11 Quick tool strip (Withdrawn, CR-10)
*Replaces LY-05.* Built in U2.3; removed by CR-10 (D-65): every tool runs from the ribbon (SH-05) and its one-key
shortcut, and the ribbon button of the running tool is shown pressed. `IDocumentKind.ToolStrip` is gone.

### SH-12 Output panel
*Replaces LY-10, PN-12.* **Step U2.3.** Docked at the bottom (D-06).
- Tabs: **Output** (command feedback, load / save, autosave) · **DRC** · **Find results** · **Command history**
  · module tabs (Harness: **Calculation**). vi: Kết quả · DRC · Kết quả tìm · Lịch sử lệnh · Tính toán.
- Collapsed = only the tab strip (26 px) + the last message and counts on the right of the strip.
- Opens by itself on: DRC run (DRC tab), an error (Output tab), Find results; never for success messages
  (those are toasts, SH-16). Ctrl+J toggles. Pin 📌 keeps it open.
- Each line: time, source, message; lines that name an entity (`K1.X1.86`, `wire 14`) are links: click =
  select + zoom (through `EntityRef`, CORE-E1). Severity colours: error red, warning orange, info grey,
  success green.

### SH-13 Status bar
*Replaces LY-11, WS-04.* **Step U2.3** (host); fields contributed by document kinds.
From left: `● Ready` or the running command and prompt · snap target · cursor `X 125.0 Y 80.5 mm` · grid ·
toggles · selection count · document fields (page `2/5 · A3`, harness `W1 · rev B`…) · zoom · `⚠ DRC 3` (orange
with issues, grey none, striped "stale" after edits; click = DRC tab) · save state (`✓ Saved 10:42`,
`● Unsaved`, `Saving…`) · language `EN` / `VI`. Fields drop from the right side in order (selection, snap)
when the window is narrow.

## 4. Commands and feedback

### SH-14 On-canvas command input
*Replaces LY-09, CMD-02, CMD-03, CMD-04, CMD-08, CMD-09.* **Step U2.4.**
- With a canvas focused, `/` opens a floating input next to the cursor, with an autocomplete list of commands
  and aliases of the active workspace + global ones (SH-25); Tab completes. *(CR-05: before, any letter opened it;
  letters are now one-key shortcuts, see SH-17. Settings > General "CAD-style command typing" brings the old
  behaviour back: a letter opens the input pre-filled with it, and the shortcuts are off.)* While a command waits
  for typed text (T, L, PD) its answer is typed into the input as before.
- Enter runs; the prompt then shows in the same box (`WIRE · pick end pin`), following the cursor at an
  offset, semi-transparent, never over the snap marker. While a tool runs, the box also shows its main
  options (e.g. `1.5 mm² · RD`).
- Typed arguments: names (`A10.X12.23`), coordinates `100,50`, relative `@20,0`, polar `@20<90`.
- Empty Enter = repeat the last command; Up / Down = history; Esc = cancel step, then command, then close.
- Option: dock the box at the bottom-left of the drawing instead of following the cursor.
- Prompts are localized; command names and aliases stay English.
- The engine is the existing `CommandLineViewModel` (sessions, `Ask`, history) — unchanged behaviour.

### SH-15 Command palette
*Replaces LY-12.* **Step U2.4.** Ctrl+Shift+P or the title-bar search box: a centred list of every command,
ribbon item, document kind and settings page with its shortcut and workspace; typing filters by words in en
and vi labels; Enter runs. Commands of another workspace switch to it first (SH-24).

### SH-16 Toasts and feedback
*Replaces LY-15, CMD-10.* **Step U2.4.** Every command ends with one feedback line (done: what changed /
nothing: why). Success → a toast at the bottom-left of the drawing for 3 s (and the Output tab); error → a toast
that stays until dismissed + Output line + Output opens. Modal dialogs only for real decisions (unsaved
changes, recovery, delete devices too?).

### SH-17 Keyboard map and focus
*Replaces CMD-05, CMD-06, CMD-07, PN-16, WS-13.* **Step U2.4, changed by CR-05 (U3.4b).** A letter typed on a
canvas runs the command that claims it at once, with no Enter (`ICommandContribution.Hotkey`; the Schematic
workspace: **W** wire · **R** rotate (the symbol in hand, else the selection) · **M** mirror · **P** parts (pick
what to place) · **S** splice · **T** text · **L** label); a letter nothing claims does nothing; a command that waits
for typed text owns the letters. A question with one-letter answers (a second wire on a pin: [S]plice / [A]llow /
[C]ancel) is answered by its letter, no Enter; Enter still takes the default. Ctrl / Alt / F-key shortcuts work
everywhere except while editing a text field or grid cell; Esc always returns focus to the canvas. Help ▸ Keyboard shortcuts shows the table below plus the workspace tables,
searchable. Rebinding is Deferred.

| Group | Keys |
|---|---|
| Project | Ctrl+N new · Ctrl+O open · Ctrl+S save · Ctrl+Shift+S save as · Ctrl+W close · Ctrl+P print (M6) · Ctrl+, settings |
| Edit | Ctrl+Z / Ctrl+Y undo / redo · Ctrl+X / C / V / D · Del · Shift+Del · Ctrl+A · Ctrl+Shift+A · Ctrl+I · Ctrl+E properties · Ctrl+F find |
| View | Ctrl+9 fit page · Ctrl+8 fit content · Ctrl+7 selection · Ctrl+0 100 % · F3 object snap · F7 grid snap · F8 ortho · F11 full screen |
| Layout | Ctrl+F1 ribbon · Ctrl+B left column · Ctrl+J Output · Ctrl+1/2 navigation tabs · Ctrl+Shift+F focus mode · Ctrl+Shift+1/2/3 workspace · Ctrl+Tab next document |
| Commands | letters = one-key shortcuts (W R M P S T L) · `/` command input · Enter repeat · Esc cancel · Ctrl+Shift+P palette · F9 DRC · Alt+← / Alt+→ back / forward (XR-06) · F1 help |

### SH-25 Command registry scopes
**Step U2.4.** `CommandRegistry` resolves (active workspace, alias) first, then the global scope. Global:
UNDO, REDO, ZOOM, DRC, FIND, SAVE…; Schematic: W, PD, SP (splice on a wire)…; Harness: SG, SP (splice node)….
Registering an alias already used **in the same scope** is an error (today's rule); the same alias in two
workspaces is allowed. Typing an alias that exists only in another workspace asks "Harness command — switch?".
**Tests** scope resolution table; conflict detection per scope.

### SH-28 Context menu conventions
*Replaces WS-07.* **Step U2.4** (host); entries in workspace steps. Right-click opens the menu of the item
under the cursor (selecting it first if it was not selected). First entry: the most used action; for empty
canvas: `Repeat <last command>`. `Properties…` is always last before `Delete`. Disabled entries are hidden,
not greyed. Every entry is a registered command (same id as the ribbon).

## 5. Persistence, state, conventions

### SH-18 Layout persistence, reset, focus mode
*Replaces LY-16, WS-06, WS-11.* **Step U2.3.** Stored in `AppSettings` (atomic write, existing store): window
bounds, ribbon collapsed, left column width / collapsed / active tab, right column width / collapsed / tab, Output state,
open documents per project and the active one, view (zoom / centre) per page (CV-14). View ▸ Reset
layout restores the defaults of SH-01. Focus mode (Ctrl+Shift+F) collapses the ribbon and hides both
columns and Output; again restores. F11 = full screen.

### SH-19 Welcome page
*Replaces WS-09.* **Step U2.5.** Shown with no project: New project, Open, recent projects (click to open), link to
the user guide. Closes when a project opens; Help ▸ Welcome page reopens it.

### SH-20 Dialog conventions
*Replaces DL-07.* **Step U2.5.** Enter = OK, Esc = Cancel, Apply where useful; size and position remembered;
validation errors inline (red) and OK disabled while invalid; every OK is one undoable transaction;
localized.

### SH-21 Settings dialog mechanics
*Replaces ST-09.* **Step U2.5.** File ▸ Settings: pages from `ISettingsPage` contributions in a list on the left;
changes apply at once where possible, otherwise a note "applies at restart / to new pages"; *Reset this page*,
*Reset all*; loading tolerates missing / unknown keys. Pages themselves are in ST-01…ST-08 (U3.10).

### SH-22 Visual language
*Replaces LY-14, WS-03, VS-09.* **Step U2.3.** Avalonia Fluent theme, compact density; corner radius 4 px;
spacing 4 / 8 px; one accent colour (blue `#005A9E` light / `#5AA9EF` dark) only for selection, the active tool
and primary buttons; contextual colour purple (`#7A4FB5` / `#B18AE8`) only for contextual tabs; neutral greys for
chrome; one monochrome icon set (Fluent UI System Icons, MIT — confirm licence in 08-tech-stack at U2.3) at 16
/ 20 / 26 px; light, dark and system themes; transitions ≤ 150 ms; no gradients or bevels.

### SH-23 High DPI
*Replaces WS-14.* **Step U2.3.** Sharp at 100 / 125 / 150 / 200 %: sizes in this spec are logical pixels;
drawing line widths are in mm (VS-03); adorners (grips, snap marker) in logical pixels.

### SH-24 Workspace and document linkage, cross-probing
**Step U2.5.** Activating a document of another workspace switches the workspace (D-02); shared documents
(Devices, Wires, DRC) do not. The selection (`SelectionModel`, set of `EntityRef`) survives a workspace switch:
selecting wire 14 in Schematic and switching to Harness highlights the segments it runs through. A command of
another workspace (palette, typed alias) switches workspace first.

### SH-26 Plugin contributions placement
**Step U2.5.** Old `IPanelContribution` placements map: Left / Right → a left-column tab; Bottom → an Output
tab. A plugin's own documents are `IDocumentKind`s (the M5 `IViewContribution` merged into it); one of every
workspace (`"*"`) needs no workspace to list it and opens from View ▸ Views and the palette. Plugin ribbon groups appear in their declared tab after the
built-in groups. `SamplePluginTests` covers each.

### SH-27 Responsive behaviour
**Step U2.3.**

| Window | Behaviour |
|---|---|
| ≥ 1920 × 1080 | as SH-01 |
| 1366 × 768 | left column 220 px, right column 260 px; ribbon groups overflow from the right; status bar drops selection and snap fields |
| < 1280 px | both columns start collapsed (strips); ribbon shows group buttons only; document tabs show numbers only |
| 150–200 % scaling | logical sizes as above (SH-23) |
| two monitors | documents and the left column can be torn off into floating windows; layout remembered |

### SH-29 History tab
*Replaces PN-14.* **Step U2.3.** In the Properties panel: the undo steps with descriptions, newest on top;
clicking a step undoes / redoes to it (repeated Undo / Redo, as one change of the drawing); the current position is
marked; undone steps stay listed above it, dimmed, until a new edit drops them; the bottom row is the state before the
oldest step kept.

### SH-30 Second window on a document (Deferred)
*Replaces WS-12.* A second view of the same page with its own zoom, sharing document and selection.
