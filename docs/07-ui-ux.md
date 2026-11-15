# 07 — UI / UX

> **Superseded for layout, menus, panels and commands** by [ui/](ui/README.md) (2026-10-23). This file is
> kept for the document types (§2), selection model (§3) and harness UI ideas (§7), which ui/ refines.
> §4 (commands and aliases) stays the source of `Commands.CadCommands` in the M5 app until U2 replaces it
> with SH-25 and the SR-* / HR-* catalogues.

## 1. Main window

```
┌─────────────────────────────────────────────────────────────────────────────────┐
│ File  Edit  View  Insert  Device  Wire  Harness  Report  Tools  Help            │
│ [New][Open][Save] │ [Select][Wire][Place Device][Text][Splice] │ [DRC][Export]  │
├──────────────┬──────────────────────────────────────────────┬───────────────────┤
│ PROJECT      │ [Sheet 01 ×][Sheet 02 ×][Devices ×][W1 ×]    │ PROPERTIES        │
│ ▾ Devices    │                                              │ Wire 1023         │
│   ✓ K3 Relay │                                              │ From  K3.P:87     │
│   ⚠ A10 ECU  │              DOCUMENT AREA                   │ To    E1.X1:1     │
│ ▾ Sheets     │      (canvas or table, tabbed)               │ CSA   1.5   ▾     │
│ ▾ Harnesses  │                                              │ Color YE    ▾     │
│ ▾ Library    │                                              │ Harness W1  ▾     │
├──────────────┴──────────────────────────────────────────────┼───────────────────┤
│ Command: WIRE  Pick start pin:                               │ DRC (3)           │
│ > _                                                          │ ⚠ A10.X1:23 open  │
├──────────────────────────────────────────────────────────────┴───────────────────┤
│ X 125.0  Y 80.5 mm │ GRID SNAP ORTHO │ A3 │ Config: ALL │ Zoom 100%              │
└─────────────────────────────────────────────────────────────────────────────────┘
```

Docking via Dock.Avalonia; layout persisted per user. Panels: Project tree, Properties,
Command line, Messages/DRC, Library browser. Light and dark themes.

## 2. Document types (tabs)

| Document | Kind | Content |
|---|---|---|
| Sheet | Canvas | Schematic sheet |
| Devices | Grid | Device manager — inline edit, filter, paste from Excel |
| Wires | Grid | Wire list — bulk edit CSA/color/harness |
| Harness `Wn` | Canvas + grids | Topology/formboard; connector tables below |
| Part editor | Form + grid + canvas preview | Ports, pins, internal links, I/O channels, symbol preview |
| ECU pinout | Grid | Per ECU: pins, channels, signals, wires; paste/import from Excel |
| I/O list | Grid | Per ECU/controller: channel assignment, load, current vs rating (live DRC colors) |
| Networks | Grid + mini diagram | CAN/LIN networks, members, terminations |

## 3. Selection model

Selection is **by entity id** and shared across views: selecting K3 in the tree highlights all
its symbols on all open sheets and its row in the Devices grid; Properties shows K3.
Multi-selection edits common properties.

## 4. Commands and aliases (v1)

*CR-05: a typed alias is for the command input (opened with `/`). The commands that are used all the time also have
a one-key shortcut that runs at once on a drawing: `W` wire, `R` rotate, `M` mirror, `P` parts, `S` splice, `T` text,
`L` label.*

| Command | Alias | Behaviour |
|---|---|---|
| `SELECT` | Esc | Default tool, window/crossing selection like AutoCAD |
| `WIRE` | `W` | Pick pin A → optional vertices → pick pin B (or empty space → off-sheet end) |
| `PLACEDEVICE` | `PD` | Choose device (or create from part) → place symbol |
| `NEWDEVICE` | `ND` | Dialog: tag, part, location → creates device (not placed) |
| `MOVE` | `M` | Base point → destination; wires stay attached (rubber-band) |
| `COPY` | `CO` | Copies symbols + creates new devices with next tags (asks) |
| `ROTATE` | `RO` | 90° steps |
| `MIRROR` | `MI` | |
| `DELETE` | `E`, Del | Deletes for real (CR-06): symbols with their wires; a device with its last symbol |
| `SPLICE` | `SP` | Click on a wire → inserts splice device, splits wire |
| `LABEL` | `L` | Signal label |
| `TEXT` | `T` | Free text |
| `ZOOM` | `Z` (E=extents, W=window) | |
| `UNDO`/`REDO` | Ctrl+Z / Ctrl+Y | |
| `RENUMBER` | `RN` | Wire numbering command (RP-07); pages: `RENUMBERPAGES` / `RNP` (D-103) |
| `DRC` | | Run all rules |
| `PROPERTIES` | Ctrl+E | Show the Properties of the selection |
| `NEXTPAGE` / `PREVPAGE` | Ctrl+PgDn / Ctrl+PgUp | Next / previous page by number (opens its tab; continues a pending off-sheet wire); transparent: from a button or key it leaves a command waiting for input waiting |
| `DEVICES` / `WIRES` | | Open the Devices / Wires table |
| `GROUND` | `GND` | Place a ground point symbol (asks which ground point, default the first by tag; another symbol of one already drawn gets a new pin) |
| `PICKPIN` | | Pick the far end of the wire being drawn from a searchable pin list (as `OFFSHEET` + `L`) |
| `RENAMETAG` | | New tag for the one selected device; its connector tags follow |
| `PINS` | | Which pins the one selected symbol draws: `PORT.PIN, ...`, or `*` for all |
| `WIRECOLOR` | | Colour for new wires and the selected ones: a code of the project's colour table, or `BASE/STRIPE` |
| `WIRENUMBER` | | Number of the next new wire, or `A` for the next free number (used once a wire has it) |

Command line and toolbar invoke the same command objects. Commands print prompts in the
command line and accept typed coordinates (`100,50`, `@20,0`) where relevant.

## 5. Interaction details

- **Snaps:** grid (default 2.5 mm), pin (highest priority), endpoint, midpoint. F3 object snap, F8 ortho, F7 grid.
- **Wire routing:** orthogonal auto-route between clicks; vertices editable with grips.
- **Pin feedback:** hovering a pin shows tag.port.pin, name, existing wires.
- **New wire defaults:** CSA from `RecommendedCsaMm2`, else last used; color last used.
- **Second wire on a pin:** prompt "Create splice / Allow / Cancel".
- **Device panel status icons:** ✓ placed & fully connected, ⚠ unconnected pins, ○ not placed.

## 6. Wiring across sheets

Two workflows are supported for creating wires across sheets:

### A. 4-Click Interactive Tool (`OffSheetWireTool`)
1. Click the "Off-sheet wire" tool (or command `OFFSHEET` when idle).
2. **Click 1:** Pick Pin A (start pin).
3. **Click 2:** Move mouse and click to place departure arrow on the sheet. Arrow can be rotated (`Space`, `R`) or mirrored (`M`) during placement. As soon as Arrow 1 is placed, the wire from Pin A to Arrow 1 remains visible.
4. **Click 3:** Move mouse (staying on current sheet, or switching to target sheet tab) and click to place arrival arrow. Arrow can also be rotated (`Space`, `R`) or mirrored (`M`).
5. **Click 4:** Click Pin B (destination pin). The cross-sheet wire and both `WireGraphic`s are committed in a single atomic transaction. The command automatically finishes and exits to `Select` on all affected sheets.
6. **Arrangement & Rotation:** Placed arrows can be selected, dragged & dropped to reposition, nudged via arrow keys, and rotated (`Space`, `R`, `ROTATE`) or mirrored (`MIRROR`) at any time.

### B. Keyboard-First Pending Wire Flow (`WIRE` + `O` / `PICKPIN`)
1. `WIRE` → pick pin A on sheet 1 → press `O` (or click "Off-sheet") → an off-sheet arrow is placed
   and the wire is **pending**.
2. Switch to sheet 2 (tab or `Ctrl+PgDn`) → the WIRE tool continues → pick pin B → wire completes;
   sheet 2 gets its own WireGraphic starting with an off-sheet arrow. Cross-reference texts appear on both.
3. Alternative: pick pin B from a searchable pin list (device tag / pin name) via `PICKPIN` (or `O` + `L`) without switching sheets.

Ground symbols: placing `GP101` again on any sheet adds a new symbol instance with a new dynamic
pin (see 04-domain-model.md §8), so each local ground symbol is a real wire end.

## 7. Harness-related UI

Harness Wizard, Harness Assignment grid, **Color by harness** view mode, Unplaced connectors panel,
topology tools (`SG` segment, `SP` splice node, `CL` fixing node), Route via, Split/Merge harness,
cross-probing between schematic and harness views. Full scenario: [12-harness-workflow.md](12-harness-workflow.md).

## 8. Library Manager

Panel listing library sources (bundled, personal, company folder/git, community), install/update
packages, search (SQLite index), part completeness icons, **Update from library** diff dialog,
**Promote to library**. See [14-library-sharing.md](14-library-sharing.md).

## 9. Safety nets

Autosave every 5 min (configurable) to `.autosave/`; keep last 10 saves in `.backup/`; crash recovery
prompt on next start; undo history limited to 200 steps (configurable).

## 10. Localization & accessibility

All strings in `.resx` (`en`, `vi`). Keyboard access for every command. Font scale setting.
