# 01 — Workspace: main window, menus, toolbars, status bar, tabs

Goal: a main window that reads like a schematic CAD tool. Every command can be reached from a menu,
a toolbar button, the command line or a shortcut, and they all run the same command object.

Current state (M5): a menu bar (File, Edit, View, Insert, Device, Tools, Help), dock panels (Project,
Properties, Messages/DRC, Command), document tabs, and a status bar with GRID/SNAP/ORTHO. There are no
toolbars, no Window menu, and no zoom or coordinate display.

---

### WS-01 Menu bar — full structure
**Behaviour.** The final menu tree (`…` = opens a dialog):

- **File:** New project… (Ctrl+N), Open… (Ctrl+O), Recent ▸, Save (Ctrl+S), Save As… (Ctrl+Shift+S),
  Close project (Ctrl+W), ─, Project properties… , ─, Export ▸ (PDF, DXF, Excel: greyed until M6/M8),
  Print… (Ctrl+P, greyed until M6), ─, Exit (Alt+F4).
- **Edit:** Undo (Ctrl+Z), Redo (Ctrl+Y and Ctrl+Shift+Z), ─, Cut (Ctrl+X), Copy (Ctrl+C), Paste
  (Ctrl+V), Paste multiple…, Duplicate (Ctrl+D), Delete (Del), ─, Select all (Ctrl+A), Select none
  (Ctrl+Shift+A), Invert selection (Ctrl+I), ─, Rotate (Space), Mirror (M), ─, Bring to front / Raise /
  Lower / Send to back, ─, Find / Replace… (Ctrl+F), ─, Properties of selection… (Ctrl+E), Settings….
- **View:** Zoom in (Ctrl++), Zoom out (Ctrl+-), Zoom to page (Ctrl+9), Zoom to content (Ctrl+8),
  Zoom 100 % (Ctrl+0), ─, Grid (F7 toggles snap; separate "Show grid" item), Snap (F3), Ortho (F8),
  ─, Show pin numbers, Show wire numbers, Show wire colours, Show cross-references, ─, Panels ▸, Views ▸,
  Theme ▸, Language ▸, Full screen (F11).
- **Page:** New page… (Ctrl+T), Page properties… (Ctrl+L), Duplicate page, Delete page, ─, Previous
  page (Ctrl+PgUp), Next page (Ctrl+PgDn), Go to page… (Ctrl+G), ─, Renumber pages….
- **Insert:** Device… (ND), Place device (PD), Wire (W), Splice (SP), Off-sheet end (O), ─, Label (L),
  Text (T), ─, Line, Rectangle, Ellipse, Polyline, Image… (TX items).
- **Device:** New device…, Device properties…, Show in navigator, Place again, ─, Device status.
- **Tools:** DRC (run), Reset wire routing (Ctrl+K), Renumber wires… (M6), plugin commands.
- **Window:** Next tab (Ctrl+Tab), Previous tab (Ctrl+Shift+Tab), Close tab (Ctrl+F4), Close all tabs,
  list of open tabs.
- **Help:** User guide (F1), Keyboard shortcuts…, About dcad.

**Ref.** Q (menu bar), E (page menu). **Layer.** App. **Core.** none.
**Tests.** Smoke test counts the menus and asserts that each item's command can execute.
**Check.** Open each menu; every item either works or is greyed with a tooltip naming its milestone.

### WS-02 Toolbars
**Behaviour.** Four dockable toolbars with icons and tooltips that include the shortcut:
1. *File:* New, Open, Save, Undo, Redo.
2. *Edit:* Cut, Copy, Paste, Delete, Rotate, Mirror.
3. *Draw:* Select, Wire, Place device, Splice, Off-sheet, Label, Text, Line, Rectangle.
4. *View:* Zoom page, Zoom content, Zoom 100 %, Grid, Snap, Ortho.

The tool button that is active stays pressed (Select or Wire...). Toolbars can be hidden from
View ▸ Panels.
**Ref.** Q (Tools/Display/Add toolbars). **Layer.** App. **Core.** none.
**Tests.** View-model test: the active tool name drives `IsChecked` on the tool buttons.
**Check.** Click Wire on the toolbar: the button stays pressed, the command line shows WIRE, Esc releases it.

### WS-03 Icon set
**Behaviour.** One consistent monochrome 16/24 px icon set (MIT/Apache-licensed, e.g. Fluent UI System
Icons or Lucide), recoloured for dark mode.
**Layer.** App resources. **Core.** none.
**Check.** Icons are crisp at 100 % and 150 % scaling in both themes.

### WS-04 Status bar
**Behaviour.** From left to right:
- cursor position `X 125.0  Y 80.5 mm` (sheet coordinates, live);
- the active tool and its prompt (`WIRE — pick end pin`);
- toggles GRID, SNAP, ORTHO (clickable, lit when on);
- the snap target under the cursor (`pin K1.P.30`, `grid`, `endpoint`);
- page `2 / 5` and paper `A3`;
- zoom `125 %` (click to choose 50/100/200 %, fit);
- the selection count (`3 selected`).

**Ref.** both. **Layer.** App and Canvas.Avalonia (cursor position event). **Core.** none.
**Tests.** View-model test: the status text follows the pointer, tool and selection.
**Check.** Move the mouse: coordinates change; hover a pin: its name appears.

### WS-05 Document tabs
**Behaviour.** One tab per open page, plus Devices, Wires and plugin views. The tab title is
`2 · Lighting` (page number · description). A modified-page dot is not needed (project-level dirty).
Middle-click closes a tab. Right-click on a tab offers: Close, Close others, Close all, Page properties…,
Show in navigator. Tabs can be dragged to reorder, or torn off to a floating window (Dock.Avalonia).
**Ref.** Q (folio tabs). **Layer.** App. **Core.** none.
**Check.** Open 3 pages, reorder tabs, close one with the middle mouse button.

### WS-06 Panel layout persistence
**Behaviour.** Panel positions and sizes, floating windows and hidden panels are restored at the next
start (stored in `AppSettings`). View ▸ Panels ▸ Reset layout restores the default.
**Layer.** App. **Core.** none. **Tests.** Settings round-trip of a serialized layout.
**Check.** Move the Properties panel to the left, restart: it is still on the left.

### WS-07 Context menus everywhere
**Behaviour.** Right-click opens a context menu on: empty sheet, symbol, wire, wire segment, text,
label, page in the navigator, device in the navigator, tab. The content per target is defined in the
area files (06, 07, 08, 11). Esc cancels the active command (D3).
**Ref.** both. **Layer.** App. **Core.** none.
**Check.** Right-click a wire: Properties, Reset routing, Insert splice, Delete appear.

### WS-08 Help bar / tooltips
**Behaviour.** Tooltips on every toolbar button and on panel headers. While a command runs, the command
line prompt is also shown in the status bar.
**Layer.** App. **Core.** none. **Check.** Hover the toolbar buttons.

### WS-09 Welcome page
**Behaviour.** The Welcome tab shows New project, Open, the recent projects (click to open) and a link
to the user guide. It closes automatically when a project opens (can be reopened from Help).
**Layer.** App. **Core.** none. **Check.** Start the app, open a recent project from the Welcome tab.

### WS-10 Window title and dirty marker
**Behaviour.** `Project name* — page 2 · Lighting — dcad` (the `*` means unsaved changes).
**Layer.** App. **Core.** none. **Check.** Edit something: `*` appears; save: it disappears.

### WS-11 Full screen and focus mode
**Behaviour.** F11 toggles full screen. Ctrl+Shift+F hides all panels except the canvas and command line;
pressing it again restores them.
**Ref.** Q (full screen). **Layer.** App. **Core.** none. **Check.** Toggle both modes.

### WS-12 Multiple windows of the same page (later)
**Behaviour.** Window ▸ New window on page: a second view of the same page (different zoom). Both views
share the document and the selection.
**Layer.** App. **Core.** none. **Priority.** Low (P6).

### WS-13 Keyboard focus rules
**Behaviour.** Typing letters while the canvas has focus goes to the command line (AutoCAD habit).
Shortcuts with Ctrl work everywhere except while editing text in a grid cell or property box. Esc
always returns focus to the canvas.
**Layer.** App. **Core.** none. **Tests.** View-model test of routing a key to the command line.
**Check.** Click the canvas, type `W` and Enter: the wire tool starts.

### WS-14 High-DPI and scaling
**Behaviour.** The UI and canvas are sharp at 100/125/150/200 % Windows scaling. Line widths in mm stay
true to scale; UI-only adorners (grips, snap marker) are sized in screen pixels × scaling.
**Layer.** Canvas.Avalonia. **Core.** none. **Check.** Run at 150 % scaling.
