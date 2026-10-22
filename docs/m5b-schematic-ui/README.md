# M5b — Schematic UI & interaction (detailed plan)

Status: **proposal, not started** (2026-10-22).
Acceptance: every item is checked by the project owner (see [16-acceptance.md](16-acceptance.md)).

## 1. Why

M5 delivered a working data path (devices, sheets, wires, DRC, save/load), but the drawing experience is a
draft. Symbols are small generated boxes, pins are 1.5 px dots, and wires keep fixed vertices, so they draw a
diagonal leg when a symbol moves. There is no direct drag, no title block content, and page management is
minimal. M5b turns the sheet editor into a real schematic tool **before** M6 exports drawings to PDF.

## 2. Direction (decided with the owner)

| Topic | Reference | Decision |
|---|---|---|
| Placement and wiring feel | **QElectroTech** | Components move freely (grid snap on by default, can be bypassed). Connected wires follow and **re-route orthogonally by themselves**. A wire segment can be dragged to reshape it; "reset routing" restores the automatic path. |
| Page management, title block, navigators, property dialogs | **EPLAN Electric P8** (page navigator, page properties, plot frame, device navigator) and QElectroTech (folio properties, title block variables) | Pages have a type, number, description and template; a navigator tree manages them; templates carry the frame, zone headers and a title block with variables. |
| Strict EPLAN layout (path columns, autoconnect from geometry, angle/T-node symbols) | EPLAN | **Not adopted.** Connectivity stays explicit (ADR 0001); nothing is connected because of geometry. |
| Symbols | IEC 60617 (the standard both tools follow) | Our own drawings, never copied from EPLAN or QElectroTech files. |

**Licensing.** QElectroTech is GPL and EPLAN is proprietary. We study their *public user documentation only*
(links below) and re-implement behaviour from that description. No code, symbol files, templates or
screenshots of either product enter this repository.

References studied:

- QElectroTech manual 0.7:
  [modify conductor](https://download.tuxfamily.org/qet/manual_0.7/build/schema/conductor/conductor_modify.html),
  [what is a conductor](https://download.tuxfamily.org/qet/manual_0.7/build/conductor/what_is.html),
  [toolbars](https://download.tuxfamily.org/qet/manual_0.7/build/interface/toolbars.html),
  [menu bar](https://download.tuxfamily.org/qet/manual_0.7/build/interface/menu_bar.html),
  [folio size](https://download.tuxfamily.org/qet/manual_0.7/build/folio/properties/folio_size.html),
  [folio title block](https://download.tuxfamily.org/qet/manual_0.7/build/folio/properties/folio_title_block.html),
  [folio type](https://absinthe.tuxfamily.org/qet/manual_0.7/build/folio/properties/folio_type.html),
  [add element](https://download.tuxfamily.org/qet/manual_0.7/build/schema/element/element_add.html),
  [projects panel](https://download.tuxfamily.org/qet/manual_0.7/build/interface/panels/projects_panel.html),
  [selection properties panel](https://download.tuxfamily.org/qet/manual_0.7/build/interface/panels/selection_properties_panel.html),
  [conductor numbering](https://download.tuxfamily.org/qet/manual_0.7/build/conductor/properties/conductor_numbering.html).
- EPLAN help:
  [creating pages](https://www.eplan.help/en-us/infoportal/content/Plattform/2.9/Content/htm/pagebrowsergui_h_seitenanlegen.htm),
  [page properties](https://www.eplan.help/en-us/infoportal/content/Plattform/2.9/Content/htm/pagebrowsergui_k_eigenschaften.htm),
  [inserting devices from the navigator](https://eplan.help/en-us/infoportal/content/Plattform/2.8/Content/htm/devicelistgui_h_geraeteeinfuegen.htm),
  [rotating and mirroring](https://eplan.help/en-us/Infoportal/Content/Plattform/2.8/Content/htm/gededitgui_k_drehenspiegeln.htm),
  [connection symbols](https://www.eplan.help/en-us/infoportal/content/Plattform/2.9/Content/htm/egedgui_k_grundlagen.htm),
  [interrupting connections](https://www.eplan.help/en-us/infoportal/content/Plattform/2.9/Content/htm/egedgui_h_verbindungenunterbrechen.htm).

## 3. Architecture rules ("independent of the core, no harm to existing code")

1. **Layers.** All work lives in `Dcad.App` (view models, views, dialogs), `Dcad.Canvas` (scene, tools,
   routing, hit testing; still no Avalonia) and `Dcad.Canvas.Avalonia` (input, rendering host). Core, Engine
   and IO are **not** touched unless an item is marked `Core: ADR`.
2. **Where presentation data goes**, in order of preference:
   1. *computed* when the scene is built (routed wire paths, default text placement, cross-reference texts);
   2. *user-local* state in `AppSettings` (view preferences, panel layout, last template used);
   3. *project presentation data* in the existing `Ext` dictionaries (`Sheet.Ext`, `SymbolInstance.Ext`,
      `Device.Ext`, `Wire.Ext`) under the reserved key prefix `dcad.ui.` — no schema change; it round-trips
      under ADR 0013;
   4. a real model change — **only** through an ADR and a migration, listed in section 6 and approved first.
3. **No regression.** A new tool is a new class while both exist (or sits behind a setting); the old one is
   removed only when its replacement is accepted. Every existing test stays green; architecture tests are
   not relaxed.
4. **Every change to the document is still an `IDocumentCommand`** (undo works). A drag produces one
   command on release; live previews live in `InteractionState`, never in the document.
5. **Testability.** Each item has automated tests where the logic allows (routing, hit testing, view models,
   commands) **and** a manual check by the owner; visual items also get a headless snapshot image.

Each item below states: **Behaviour** (what the user sees and does), **Ref** (E = EPLAN, Q = QElectroTech,
both = common practice), **Layer**, **Core** (`none`, `Ext`, `ADR`), **Tests** and **Check** (what the owner
does to accept it).

## 4. How we work through it

For every item (`AREA-NN`):

1. Implement the smallest slice that can be shown.
2. Automated tests, `dotnet build` (0 warnings), `dotnet format`, full test run.
3. Snapshot or screenshot listed in [16-acceptance.md](16-acceptance.md).
4. **Owner check:** the owner runs the app, follows the item's *Check* line and answers OK / not OK with notes.
5. Mark the item done in the tracker below; commit `feat(ui): ... [M5b-AREA-NN]`.

Items are deliberately small; an area is done when all of its items are accepted.

## 5. Areas and tracker

| # | File | Area | Items | Done |
|---|---|---|---|---|
| 00 | [00-layout.md](00-layout.md) | **Layout (P0)**: EPLAN-style arrangement, maximal drawing area, on-canvas command input, hidden drawer for DRC/messages, modern look | LY-01..LY-16 | 0 |
| 01 | [01-workspace.md](01-workspace.md) | Main window, menus, toolbars, status bar, tabs, layout | WS-01..WS-14 | 0 |
| 02 | [02-project.md](02-project.md) | Project lifecycle, properties, project settings | PR-01..PR-08 | 0 |
| 03 | [03-pages.md](03-pages.md) | Pages: create, types, numbering, navigator, page properties | PG-01..PG-18 | 0 |
| 04 | [04-templates-title-block.md](04-templates-title-block.md) | Paper, frame, zones, title block, variables, revisions | TB-01..TB-14 | 0 |
| 05 | [05-canvas-view.md](05-canvas-view.md) | Zoom, pan, grid, snap, cursor, coordinates, level of detail | CV-01..CV-14 | 0 |
| 06 | [06-selection-editing.md](06-selection-editing.md) | Select, drag-move, rotate, mirror, copy/paste, align, delete, undo | SE-01..SE-20 | 0 |
| 07 | [07-symbols-devices.md](07-symbols-devices.md) | Symbol standard, pins, texts, library symbols, placing devices | SY-01..SY-22 | 0 |
| 08 | [08-wires.md](08-wires.md) | Wire tool, automatic orthogonal routing, reshaping, follow-on-move | WR-01..WR-24 | 0 |
| 09 | [09-texts-graphics.md](09-texts-graphics.md) | Text notes, labels, basic shapes, images | TX-01..TX-10 | 0 |
| 10 | [10-cross-references.md](10-cross-references.md) | Off-sheet ends, device/contact cross-references, navigation | XR-01..XR-08 | 0 |
| 11 | [11-panels.md](11-panels.md) | Page navigator, device navigator, part library browser, properties, undo history | PN-01..PN-16 | 0 |
| 12 | [12-dialogs.md](12-dialogs.md) | Device, wire, page and project property dialogs | DL-01..DL-08 | 0 |
| 13 | [13-commands-shortcuts.md](13-commands-shortcuts.md) | Command line, aliases, keyboard map, coordinate input | CMD-01..CMD-10 | 0 |
| 14 | [14-settings.md](14-settings.md) | Settings dialog pages | ST-01..ST-09 | 0 |
| 15 | [15-visual-style.md](15-visual-style.md) | Colours, line weights, fonts, sizes, themes | VS-01..VS-10 | 0 |
| 16 | [16-acceptance.md](16-acceptance.md) | Manual check script, screenshots, sign-off | — | — |

### Suggested order (phases)

| Phase | What the owner can feel afterwards | Items |
|---|---|---|
| **P0 Layout** | The app has its final arrangement: big drawing area, tools at the right, navigators at the left, commands typed on the drawing, DRC/messages only when needed | LY-01..LY-16, WS-03, VS-01..VS-04 |
| P1 Foundations | Parts and pins are visible and easy to grab | VS-01..VS-04, SY-01..SY-05, CV-01..CV-06 |
| P2 Smart wires | Drag a part and its wires follow at 90° | WR-01..WR-12, SE-01..SE-06 |
| P3 Real drawings | It looks like a schematic | SY-06..SY-16, WR-13..WR-18, TX-01..TX-04 |
| P4 Pages and frame | Pages and title block like a real project | PG-*, TB-*, PR-* |
| P5 Productivity | Fast editing | SE-07..SE-20, WR-19..WR-24, CMD-*, PN-* |
| P6 Finish | Dialogs, settings, cross-references, polish | DL-*, ST-*, XR-*, TX-05..TX-10, WS-*, the rest |

## 6. Items that need a core change (ADR first)

| Item | Change | Why it cannot be presentation-only |
|---|---|---|
| WR-03 | `WireGraphic.Routing` (`Auto` / `Manual`); an `Auto` graphic stores no vertices, its path is computed | Today `Vertices` has one meaning; migration turns every existing graphic into `Manual`, so it looks unchanged |
| PG-02, PG-03 | `Sheet.Description`, `Sheet.Kind` (schematic, overview, graphic, cover, contents) | Used by reports and PDF (M6) and by the navigator |
| TB-02..TB-06 | `SheetTemplate` frame / zone header / title block **cell** model (today only the names in `TitleBlockFields`) | The title block must print identically in the PDF |
| PR-02 | `ProjectMeta`: company, customer, project number, vehicle/plant, approved by | Title block variables |
| TX-05..TX-08 | Sheet-level basic shapes and images (`Sheet.Shapes`) | New drawable entities |
| SE-15 | Z-order of sheet items | Persisted order |

Everything else is App/Canvas only, or `Ext` (`dcad.ui.*`), and is marked per item.

## 7. Open decisions for the owner

| # | Question | Proposal |
|---|---|---|
| D1 | Default grid and snap step | 2.5 mm display grid, snap 2.5 mm; pins of library symbols on a 5 mm pitch |
| D2 | Snap bypass while dragging | Hold **Alt** = free move (Shift/Ctrl are used by selection) |
| D3 | Right mouse button | Context menu (EPLAN, QElectroTech); Esc cancels a command |
| D4 | Device tag display | `K1` (automotive habit); `-K1` as an option in settings |
| D5 | Cross-reference format | `2.3B` (sheet.column+row) default; `/2.3` as an option |
| D6 | Routing obstacle avoidance | Phase P5, after basic automatic routing feels right |
| D7 | Rotate key | **Space** (QElectroTech) and **R**; mirror **M** while placing, **MI** command otherwise |
| D8 | Layout | **Decided:** EPLAN-style arrangement with a modern look, maximal drawing area, no command panel (typed on the drawing), DRC/messages in a hidden drawer — see [00-layout.md](00-layout.md) |
