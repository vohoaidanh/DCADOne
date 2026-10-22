# 00 — Layout (phase P0): an EPLAN-style arrangement with a modern look

Decided with the owner (2026-10-22), using an EPLAN Electric P8 screenshot as the reference arrangement:

- **The drawing area gets the maximum space.** Everything else is compact, collapsible or appears only on demand.
- **Left:** a navigator sidebar (tabs + filter + tree) with a collapsible preview below it (as in EPLAN).
- **Right:** a thin **vertical tool strip** with the drawing tools (as in EPLAN's right toolbar), plus a
  collapsible Properties sidebar.
- **Top:** a compact menu bar and **one** row of grouped icon buttons (EPLAN has 4 rows; we keep one).
- **No command panel.** Commands are typed directly on the drawing, CAD style (dynamic input near the cursor).
- **DRC, Messages and Find results** live in a bottom drawer that is hidden by default and opens on demand.
- **Bottom:** a slim status bar (coordinates, grid "Grid 2.5 mm" like EPLAN's "ON: 4.00 mm", toggles,
  page, zoom, badges).
- **Modern look:** Fluent theme, compact density, a consistent 4/8 px spacing, one icon set, light/dark,
  quick transitions, and no heavy 3-D bevels.

This file **overrides** WS-02 (toolbars), WS-04 (status bar), PN-12 (messages panel) and PN-15 (default
layout) where they differ.

## Mockup (1920 × 1080; the drawing area is about 78 % of the width and 86 % of the height)

```
┌───────────────────────────────────────────────────────────────────────────────────────────────┐
│ ◆ dcad   Project  Page  Edit  View  Insert  Device  Tools  Window  Help        Headlamp* — 2/5 │ ← title + menu (one row)
├───────────────────────────────────────────────────────────────────────────────────────────────┤
│ [▢][📂][💾] │ [↶][↷] │ [✂][⧉][📋][🗑] │ [⟳][⇋] │ [⊡][⊞][1:1] │ [#Grid][⌖Snap][⊥Ortho] │ 🔍 Search commands (Ctrl+Shift+P) │ ← one command bar
├────────────┬───────────────────────────────────────────────────────────────────────┬──┬─────────┤
│Pages│Dev│Par│ [1 · Power ×] [2 · Lights ×] [3 · Signals ×]                       ▾ │↖ │Properties│
│🔍 Filter   │┌─────────────────────────────────────────────────────────────────────┐│⌇ │ K1      │
│▾ Headlamp  ││  1     2     3     4     5     6     7     8     9    10            ││▣ │ Relay   │
│   1 Power  ││A                                                                     ││● │─────────│
│ ▸ 2 Lights ││B                                                                     ││→ │ Tag  K1 │
│   3 Signals││C                 (drawing area – paper, dot grid,                    ││🏷│ Part ...│
│            ││D                  frame, zones, title block)                         ││T │ Loc. ▾  │
│            ││E                                                                     ││╱ │─────────│
│            ││F         ┌ W ────────────────────┐            ┌──────────────────┐   ││▭ │ Symbol  │
│            ││          │ WIRE: pick end pin    │ ← on-canvas│  title block     │   ││◯ │ Rot 90 ▾│
│────────────││          └───────────────────────┘   command  └──────────────────┘   ││🖼│         │
│▾ Preview   │└─────────────────────────────────────────────────────────────────────┘│⊡ │         │
│ [mini page]│                                                                       │  │         │
├────────────┴───────────────────────────────────────────────────────────────────────┴──┴─────────┤
│ X 125.0  Y 80.5 mm │ WIRE · pick end pin │ ⌖ pin K1.P.30 │ Grid 2.5 mm │ GRID SNAP ORTHO │ Page 2/5 A3 │ 125 % │ ⚠ DRC 3 │ 💬 2 │ ✓ Saved │
└───────────────────────────────────────────────────────────────────────────────────────────────┘
          bottom drawer (hidden): opens upward over the drawing when ⚠ DRC / 💬 is clicked
          ┌───────────────────────────────────────────────────────────────────────────┐
          │ DRC (3) │ Messages (2) │ Find results          [📌 pin] [✕]                │
          └───────────────────────────────────────────────────────────────────────────┘
```

---

### LY-01 Regions and proportions
**Behaviour.** The window regions are: title/menu row, command bar, left sidebar, document tabs, drawing area,
right tool strip, right sidebar, status bar, and the bottom drawer (an overlay, hidden). Default sizes are
left 240 px, right 260 px and tool strip 40 px; the drawing area takes the rest. Every sidebar width is
remembered (`AppSettings`).
**Layer.** App (Dock.Avalonia layout rebuilt). **Core.** none.
**Tests.** Layout factory test (regions present, ids). **Check.** At 1920×1080 the drawing area is at least
75 % of the width.

### LY-02 Title and menu in one row (modern window chrome)
**Behaviour.** The app logo, the menu bar and, on the right, `Project* — page n/N` in the same row, using
Avalonia `ExtendClientAreaToDecorationsHint` (the OS caption buttons stay). This saves a row versus EPLAN.
Fallback to the normal OS title bar where chrome extension misbehaves (setting).
**Layer.** App. **Core.** none. **Check.** Drag the window by the empty part of the menu row; snap layouts
work on Windows 11.

### LY-03 Menu bar contents
**Behaviour.** As WS-01, with *Page* next to *Project* (EPLAN order: Project, Page, Edit, View, Insert, Device,
Tools, Window, Help). Items for later milestones are greyed with a tooltip.
**Layer.** App. **Core.** none.

### LY-04 One command bar
**Behaviour.** A single row (36 px) of icon buttons in groups: File (new/open/save), Undo/Redo, Clipboard
(cut/copy/paste/delete), Transform (rotate/mirror), View (fit page/fit content/100 %), Snap toggles (grid/
snap/ortho, shown pressed when on), and a **command search box** on the right (LY-12). Hovering shows a
tooltip with the shortcut. On a narrow window, the groups that do not fit collapse into a "»" overflow menu.
**Ref.** E (top toolbars), condensed. **Layer.** App. **Core.** none. **Check.** Resize the window: nothing
wraps to a second row.

### LY-05 Right vertical tool strip
**Behaviour.** A 40 px vertical strip at the right edge of the drawing area (as in EPLAN) with the drawing
tools: Select, Wire, Place device, Splice, Off-sheet end, Label, Text, separator, Line, Rectangle, Ellipse,
Image, separator, Zoom to page. The active tool is highlighted (accent colour). The tooltip shows the name,
alias and shortcut (`Wire — W`). The strip stays visible when the right sidebar is collapsed.
**Ref.** E (right-hand toolbar). **Layer.** App. **Core.** none.
**Check.** Click Wire: it is highlighted; Esc: Select is highlighted again.

### LY-06 Left sidebar: navigators
**Behaviour.** Icon tabs at the top: **Pages**, **Devices**, **Parts** (later: Harness). Each tab has a filter box
and a tree (PG-05, PN-02, PN-07), plus a Tree/List switch at the bottom, as EPLAN has. Below the tree, a
collapsible **Preview** section shows the selected page, device symbol or part symbol (EPLAN "Graphical
preview"), rendered by the canvas renderer.
**Ref.** E (navigator + graphical preview). **Layer.** App. **Core.** none.
**Check.** Select a part in Parts: its symbol appears in Preview.

### LY-07 Right sidebar: Properties
**Behaviour.** The Properties panel (exists) as a collapsible right sidebar. With nothing selected it shows
the page (PN-10).
**Layer.** App. **Core.** none.

### LY-08 Collapse, auto-hide and focus mode
**Behaviour.** Each sidebar has a collapse button (`«`/`»`) and a shortcut: **Ctrl+B** toggles the left sidebar,
**Ctrl+Alt+B** the right sidebar. A collapsed sidebar becomes a thin edge strip with its tab icons; clicking
an icon slides the panel in *over* the drawing (auto-hide) and it closes when the drawing is clicked, unless
pinned (📌). **Ctrl+Shift+F** = focus mode: only the menu, tool strip, drawing and status bar remain.
**Ref.** EPLAN / Visual Studio auto-hide panels. **Layer.** App (Dock.Avalonia pinned/auto-hide docks; verify
the API during implementation, as for M5-T2). **Core.** none.
**Check.** Collapse both sidebars; open Pages from the edge strip; click the drawing: it slides away.

### LY-09 On-canvas command input (replaces the command panel)
**Behaviour.**
- With the drawing focused, typing a letter opens a small **floating input** next to the cursor (CAD
  "dynamic input"), pre-filled with that letter; it lists matching commands and aliases (autocomplete).
- Enter runs the command; its **prompt** then appears in the same floating box ("WIRE: pick end pin"), which
  follows the cursor at a small offset, semi-transparent, never covering the snap marker.
- Typed arguments go into the box (`O` then `SP1.P.1`, coordinates `@20,0`, CMD-02).
- Enter on an empty box repeats the last command; Up/Down browse the history; Esc closes the box or cancels
  the command.
- Feedback lines (done / errors) appear as a short **toast** at the bottom-left of the drawing (3 s) and go to
  Messages (LY-10).
- An option docks the box at the bottom-left corner of the drawing instead of following the cursor.

**Ref.** AutoCAD dynamic input; the owner asked to type on the drawing. **Layer.** Canvas.Avalonia (overlay)
and App (the existing `CommandLineViewModel` is reused unchanged as the engine). **Core.** none.
**Tests.** The existing command-line tests keep passing; new tests for open-on-key, the autocomplete list and
toast routing. **Check.** Click the drawing, type `w`, Enter, draw a wire, Esc, Esc.

### LY-10 Bottom drawer: DRC, Messages, Find results
**Behaviour.** Hidden by default. It opens (sliding up over the lower part of the drawing, 30 % of its height,
resizable) when:
- DRC is run (DRC tab);
- a command or a project load reports an error (Messages tab);
- Find returns results;
- the user clicks the ⚠ / 💬 badge in the status bar, or presses **Ctrl+J**.

It closes with Esc, the ✕ button, or a click on the drawing, unless pinned (📌), in which case it docks and
shrinks the drawing instead of covering it. Clicking a DRC row zooms to the item and keeps the drawer open
(existing behaviour).
**Ref.** VS Code panel / modern IDEs. **Layer.** App. **Core.** none (moves the existing DRC view; the Messages
tab shows the command history and errors).
**Check.** Run DRC from the menu: the drawer opens on DRC; click the drawing: it closes; the badge shows 3.

### LY-11 Status bar
**Behaviour.** Slim (24 px), from left to right: cursor X/Y in mm; active tool and prompt; snap target;
**Grid 2.5 mm** (click = change the grid); GRID / SNAP / ORTHO toggles; page `2/5` and paper `A3`; zoom `125 %`
(click = menu); **⚠ DRC n** (orange if issues, grey if none, "stale" style after edits); **💬 n** unread
messages; save state (`✓ Saved 10:42` / `● Unsaved` / `Saving…`).
**Ref.** E (status bar with grid "ON: 4.00 mm" and "Logic 1:1"). **Layer.** App. **Core.** none.
**Check.** Each field reacts.

### LY-12 Command search (palette)
**Behaviour.** The search box in the command bar, or **Ctrl+Shift+P**, opens a palette listing every command,
menu item, view and settings page with its shortcut; typing filters; Enter runs it. Users can find features
without knowing the menus.
**Ref.** modern editors (VS Code). **Layer.** App (built from the command registry + contributions).
**Core.** none. **Check.** Ctrl+Shift+P, type "new page", Enter.

### LY-13 Document tabs
**Behaviour.** Compact tabs `2 · Lights`, close button on hover; an overflow "▾" at the right lists all open
tabs (as EPLAN's drop-down); tabs scroll horizontally; Ctrl+Tab switches.
**Layer.** App. **Core.** none.

### LY-14 Modern visual language
**Behaviour.** Avalonia Fluent theme in *compact* density; corner radius 4 px on controls; spacing on a 4/8 px
scale; one accent colour (blue), used only for selection, the active tool and primary buttons; neutral greys
for the chrome so that the drawing stands out; the same icon set everywhere (WS-03); light and dark themes
follow the OS by default; transitions ≤ 150 ms (sidebars, drawer, toasts); no gradients or bevels.
**Layer.** App resources (styles). **Core.** none.
**Check.** The owner approves screenshots in light and dark.

### LY-15 Toasts and non-blocking feedback
**Behaviour.** Transient messages (saved, command done, autosave written) appear as small toasts at the
bottom-left of the drawing and fade out; errors stay until dismissed and are also listed in Messages. No modal
message box except for real decisions (unsaved changes, recovery, delete devices too?).
**Layer.** App. **Core.** none.

### LY-16 First-run layout and reset
**Behaviour.** The default layout is this file's mockup. View ▸ Reset layout restores it. The layout is saved in
`AppSettings` (WS-06).
**Layer.** App. **Core.** none.

## What changes in the current app (M5 → P0)

| Today (M5) | After P0 |
|---|---|
| Bottom Command pane | Removed; the on-canvas input (LY-09) uses the same `CommandLineViewModel` |
| Bottom Messages / DRC pane, always visible | Bottom drawer, hidden until needed (LY-10) |
| Project pane (sheets + devices lists) | Left sidebar with Pages / Devices / Parts tabs + Preview (LY-06) |
| No toolbar | One command bar (LY-04) + right tool strip (LY-05) |
| Status bar with 3 toggles | Full status bar (LY-11) |
| Plugin panels docked by placement Left/Right/Bottom | Left → a left-sidebar tab; Right → a right-sidebar tab; Bottom → a drawer tab (the `IPanelContribution` contract is unchanged) |

All of this is App-level. The view models (`CommandLineViewModel`, `DrcPanelViewModel`, `ProjectTreeViewModel`,
`PropertiesViewModel`) are reused; only the views and the dock layout change. Existing view-model tests keep
passing; the main-window smoke tests are updated for the new regions.
