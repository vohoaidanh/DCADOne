# 11 — Panels: navigators, part library, properties, history

Current state (M5): the Project panel (sheets list + devices list), Properties, Messages/DRC, Command, the
Devices grid tab and the read-only Wires tab.

---

## Page navigator
### PN-01 Page navigator panel
See PG-05 (tree/list, filter, drag to reorder, context menu). It replaces the "Sheets" part of the Project panel.

## Device navigator
### PN-02 Device tree
**Behaviour.** A tree grouped by location (`+engine_bay ▸ A1 ▸ F1, K1`, parent/child from `ParentId`), or a
flat list sorted by tag; a toggle switches grouping (location / part category / none).
**Ref.** E (device navigator), Q (projects panel elements). **Layer.** App. **Core.** none.
**Check.** Group by location: F1 and K1 appear under A1 under engine bay.

### PN-03 Device entry contents
**Behaviour.** Each entry shows the status icon (SY-21), tag, description and part; expanding an entry lists
its symbols (page/zone) and its ports/pins with connection state.
**Layer.** App. **Core.** none.

### PN-04 Drag to place
See SY-18. **Check.** Drag an "○ not placed" device onto a page; its icon becomes ✓ or ⚠.

### PN-05 Navigator actions
**Behaviour.** Context menu: New device…, Properties…, Place, Show all locations (XR-07), Select in Devices
grid, Delete device, Duplicate device.
**Layer.** App. **Core.** none.

### PN-06 Filter and search
**Behaviour.** A filter box (tag, description, part); toggles "not placed only" and "with open pins only".
**Layer.** App. **Core.** none.

## Part library browser
### PN-07 Part library panel
**Behaviour.** A panel listing library parts like the QElectroTech collections panel: categories as folders
(Battery, Fuse, Relay, Switch, Lamp, Connector, ECU, …), a search box, a preview of the symbol (rendered),
and part details (MPN, manufacturer, pins). Drag a part onto the page = SY-19. Double-click = New device
with that part.
**Ref.** Q (collections panel), E (part selection). **Layer.** App. **Core.** none (the catalog exists).
**Check.** Find "relay", drag it onto the page.

### PN-08 Symbol preview rendering
**Behaviour.** The preview is drawn by the same renderer as the canvas (a small `Scene` for the part's
symbol), including pin numbers.
**Layer.** App/Canvas. **Core.** none.

## Properties
### PN-09 Properties panel layout
**Behaviour.** A header with an icon + the selection summary; sections collapsible; labels left and editors
right; numeric fields with units (mm, mm²); drop-downs for enumerations; a colour swatch for wire colours.
**Layer.** App. **Core.** none.

### PN-10 Properties for nothing selected
**Behaviour.** With nothing selected, the panel shows the active page's properties (number, description,
template, title-block values) — like QElectroTech's folio properties.
**Layer.** App. **Core.** none (exists partly: the sheet section).

### PN-11 Live preview of edits
**Behaviour.** Numeric fields update the drawing as you type (the preview is in the view model, committed on
Enter/focus loss as one step).
**Layer.** App. **Core.** none. **Priority.** P5.

## Messages and DRC
### PN-12 Messages panel split
**Behaviour.** The bottom panel has tabs *DRC* (exists), *Messages* (load warnings, save errors, command
feedback history) and *Find results* (SE-18).
**Layer.** App. **Core.** none.

### PN-13 DRC markers on the canvas
**Behaviour.** Optional overlay: a small red/orange marker on items with DRC issues (open pins, CSA too
small…); hover shows the message.
**Layer.** Canvas/App. **Core.** none. **Check.** Run DRC; markers appear; fix one; marker disappears after
re-run (stale state shown).

## History
### PN-14 Undo history panel
**Behaviour.** A list of undo steps (descriptions); clicking a step undoes/redoes to it (Q undo panel).
**Ref.** Q (undo panel). **Layer.** App. **Core.** none (store descriptions exist; jumping = repeated
Undo/Redo).

## Layout
### PN-15 Default layout
**Behaviour.** Left: Pages / Devices / Parts as tabs in one dock; right: Properties; bottom: Command, DRC,
Messages; centre: documents.
**Layer.** App. **Core.** none.

### PN-16 Panel visibility shortcuts
**Behaviour.** Ctrl+1 Pages, Ctrl+2 Devices, Ctrl+3 Parts, Ctrl+4 Properties, Ctrl+5 DRC (toggle/focus).
**Layer.** App. **Core.** none.
