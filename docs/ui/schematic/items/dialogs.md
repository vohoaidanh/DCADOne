> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.9** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md); old IDs (LY-, WS-, PN-, CMD-) are mapped in [README.md §5](../../README.md#5-id-scheme-and-old-ids).

# 12 — Property dialogs

Dialogs complement the Properties panel: the panel is for quick inline edits of the selection, the dialogs are
for the full record of one item (EPLAN property dialogs, QElectroTech Ctrl+E). Every dialog commits as one
undoable transaction on OK; Cancel discards; Apply commits and stays open.

---

### DL-01 Device properties dialog
**Behaviour.** Tabs:
- *Device:* tag (rename runs `RenameDeviceTag`), description, location, parent, part (with *Change part…*
  using the part picker), variant expression (read-only until M10);
- *Connections:* every pin with its function, name, the wire(s) on it, the far end, CSA, colour; double-click a
  row = jump to the wire;
- *Symbols:* every symbol of the device (page, zone, variant) with *Go to*;
- *Harness:* harness connectors per port (tag, housing, harness, node) — editable later in M7;
- *I/O:* for ECUs, the IO assignments (read-only here; edited in the M6 I/O list);
- *Notes:* pin notes, free text.

**Ref.** E (device properties tabs), Q (element properties). **Layer.** App. **Core.** none.
**Check.** Open K1's dialog; rename it to K2; OK; undo.

### DL-02 New device dialog v2
**Behaviour.** The existing dialog plus a symbol preview of the chosen part and a "Place now" checkbox
(closes and starts placement).
**Layer.** App. **Core.** none.

### DL-03 Wire properties dialog
**Behaviour.** Number (+ lock), from/to (read-only, with *Go to*), CSA, colour (swatch drop-down), wire type
(part), signal name, marker text, twist/shield group, harness (read-only until M7), routing mode
(Auto/Manual + Reset), *Apply to net* (WR-20).
**Ref.** Q (conductor properties). **Layer.** App. **Core.** none (+ WR-03).

### DL-04 Page properties dialog
See PG-04.

### DL-05 Project properties dialog
See PR-02/PR-03.

### DL-06 Label and text properties
**Behaviour.** Signal name/text, height, alignment, rotation (TX-02).
**Layer.** App. **Core.** see TX-02.

### DL-07 Dialog conventions
**Behaviour.** All dialogs: Enter = OK, Esc = Cancel, remember size and position, validation errors shown
inline next to the field (red), OK disabled while invalid, localized (en/vi).
**Layer.** App. **Core.** none. **Tests.** A shared dialog base view model test.

### DL-08 Multi-selection dialog
**Behaviour.** Ctrl+E with several items of one kind selected opens the dialog in multi-edit mode: fields that
differ show "(varies)"; only edited fields are applied.
**Layer.** App. **Core.** none.

### DL-09 Symbol selection dialog (CR-10, step S3 e2)
> **CR-39 (2026-12-18):** the layout below is replaced: tabs, search + filter (source, pins; Ctrl+F), category **tree** with
> counts, a **table** (picture, name / description, four columns per tab), a large preview with pin names and a rotation that
> goes into the hand, a property table. 1240 × 720 px. See CR-39 in [decisions.md](../../decisions.md). DL-10 uses the same frame.

Replaces the Symbols tab (SF-01 keeps the row model, search, favourites and recent rules; only the host changes).
Since CR-37 a it is the *Symbol* tab of the Insert dialog (Insert ▸ *Insert*, SR-INS-04, on the tab used last; `Y` /
`PLACESYM` opens it on this tab; the tab is switched inside); modeless-looking but modal, resizable (DL-07,
SH-20: remembers size, position, the last category and search text).

```
┌ Symbol selection ─────────────────────────────────────────────────────────────── ✕ ┐
│ [🔍 Search symbols…                                   ] [★ Favourites]            │
├───────────────────┬───────────────────────────────────────┬──────────────────────┤
│ Recent            │ ┌──┐ Fuse                 2 pins   ★ │  ┌────────────────┐  │
│ All               │ └──┘ dcad.iec/fuse                    │  │    preview     │  │
│ ▸ Fuses           │ ┌──┐ Fuse holder          2 pins   ☆ │  │   240 × 180    │  │
│ ▸ Relays          │ └──┘ dcad.iec/fuse-holder             │  │  with pin ids  │  │
│ ▸ Switches        │ …                                     │  └────────────────┘  │
│ ▸ Lamps           │                                       │  Fuse                │
│ …                 │                                       │  dcad.iec/fuse       │
│ (categories,      │                                       │  Default part:       │
│  180 px)          │                                       │  generic/fuse        │
├───────────────────┴───────────────────────────────────────┴──────────────────────┤
│                                                        [ Place ]   [ Cancel ]    │
└──────────────────────────────────────────────────────────────────────────────────┘
```

**Behaviour.**
- Left: *Recent* (the last 20 placed, newest first, kept between runs), *Favourites*, *In this project* (CR-40 d; the first two
  are one list with the Library page; an empty list says how it fills), *All*, then one entry per category (SF-01's category rule), sorted by localized name. Default 720 ×
  480 px, minimum 560 × 360.
- Middle: SF-01's rows for the chosen category filtered by the search (all terms must match); ★ toggles a favourite.
- Right: the preview of the selected row, its name, id, pin count and default part (MD-11).
- The search box has the focus on open with its text selected; Up / Down move in the list from the search box.
- *Place*, Enter or a double-click: the dialog closes and the symbol is in hand on the active page (SF-03, symbol-first
  placing); *Place* is disabled with no row. No page open: the command reports `PLACESYM: open a page first.` and the
  dialog does not open.
- Esc / *Cancel*: nothing happens.
- Context menu of a row: as SF-01 (Place · favourites · Parts using this symbol… · Edit symbol · Duplicate).

**Strings.** `SymbolDialogTitle` "Symbol selection" / "Chọn ký hiệu"; `SelectionPlace` "Place" / "Đặt"; plus SF-01's.
**Layer.** Schematic module (`Navigation.SymbolPickerDialog` over `SymbolsTabViewModel`'s list logic, renamed
`SymbolListViewModel`). **Tests.** the SF-01 tests, plus: Place on a row closes with that symbol; Cancel returns
nothing; the category entries and Recent.

### DL-10 Part selection dialog (CR-10, step S3 e3)
Replaces the Parts tab (SC-NAV-03, LB-10 *Parts tab v2*) and is the one part picker of the app (LB-11): Insert ▸
*Insert* (SR-INS-04, its *Part* tab since CR-37 a; `P`), New device (DL-02, its *Part…* button), Assign part (SF-07) and Change part (MD-10) open it.
Same frame as DL-09 (categories · list · preview + details, search, ★, *Recent*).

**Behaviour.**
- Rows: LB-10's row model: thumbnail of the first role, MPN (semi-bold), status icon, ★, second line
  `maker · description`, the **source badge** (`P` project, the first letter of a user source's name, nothing for the
  bundled library; tooltip = the source's name). Templates are listed (◇).
- Search: LB-05's filter engine (terms and `key:value`). Categories: the part categories; non-device categories
  (housing, terminal, seal, wire type, cable) only when the caller asks for them.
- Right: preview of each role (MD-04 pieces), id, MPN, maker, description, pins, the source and, when shadowed, the
  other sources holding it (`ILibraryService.SourcesHaving`).
- *Compatible only* checkbox, shown only when the caller gives a device: as many pins as that device / matches by
  function (MD-10's `PartMatch` for Change part).
- OK button text by caller: *Place* (Insert ▸ Part: the part is in hand, each click a new device, SY-19 rules);
  *Select* (New device, Assign part, Change part: the dialog returns the part id).
- Toolbar button *Library Manager…* (enabled from S3 c) opens it with the same search text.

**Strings.** `PartDialogTitle` "Part selection" / "Chọn linh kiện"; `SelectionSelect` "Select" / "Chọn";
`PartDialogCompatible` "Compatible only" / "Chỉ loại phù hợp".
**Layer.** Schematic module (`Navigation.PartPickerDialog` over the Parts tab's list logic, renamed
`PartListViewModel`); the App's `PartPickerViewModel` (New device) uses the same dialog through a module service.
**Tests.** `PartsTabTests` move to the dialog; source badge; compatible filter; Select returns the id; the New device
dialog takes the picked part.
