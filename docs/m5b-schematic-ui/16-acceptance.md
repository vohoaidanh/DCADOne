# 16 — Acceptance: manual check script, screenshots, sign-off

Every item in 01–15 has a *Check* line. This file collects them into a run sheet for the owner and records
the result. Screenshots go to `docs/m5b-schematic-ui/shots/<ITEM>.png` (our own app only).

Legend: ☐ not checked · ✅ OK · ❌ not OK (see notes) · ⏭ deferred.

## Phase P0 — Layout

| Item | Check | Result | Notes |
|---|---|---|---|
| LY-01 | Drawing area ≥ 75 % of the width at 1920×1080 | ☐ | |
| LY-02 | Title and menu in one row; window drag and snap layouts work | ☐ | |
| LY-03 | Menu order Project, Page, Edit, View, Insert, Device, Tools, Window, Help | ☐ | |
| LY-04 | One command bar; overflow on a narrow window | ☐ | |
| LY-05 | Right tool strip; active tool highlighted | ☐ | |
| LY-06 | Left sidebar tabs Pages/Devices/Parts + Preview | ☐ | |
| LY-07 | Properties sidebar collapsible | ☐ | |
| LY-08 | Ctrl+B / Ctrl+Alt+B, auto-hide, focus mode | ☐ | |
| LY-09 | Type `w` on the drawing, Enter, draw, Esc | ☐ | |
| LY-10 | Drawer opens on DRC, closes on a click, pin keeps it | ☐ | |
| LY-11 | Status bar fields react | ☐ | |
| LY-12 | Ctrl+Shift+P finds and runs "new page" | ☐ | |
| LY-13 | Tabs overflow list | ☐ | |
| LY-14 | Light and dark screenshots approved | ☐ | |
| LY-15 | Toasts appear and fade; errors stay | ☐ | |
| LY-16 | Reset layout | ☐ | |

## Phase P1 — Foundations

| Item | Check | Result | Notes |
|---|---|---|---|
| VS-01 | Sample sheet in light and dark themes looks right | ☐ | |
| VS-02 | Vietnamese text renders on the canvas | ☐ | |
| VS-03 | Lines stay crisp from 25 % to 800 % | ☐ | |
| VS-04 | Text sizes readable at 100 % | ☐ | |
| SY-01 | Drawing standard document approved | ☐ | |
| SY-02 | Every bundled symbol pin has a direction (test) | ☐ | |
| SY-03 | Pins easy to see and to hit at 100 % | ☐ | |
| SY-04 | Thin contacts can be clicked | ☐ | |
| SY-05 | Rotated symbols keep upright texts | ☐ | |
| CV-01 | Zoom keeps the point under the cursor | ☐ | |
| CV-02 | Fit page/content/100 %/selection | ☐ | |
| CV-03 | Pan with middle button, Space+drag, scroll bars, Shift+wheel | ☐ | |
| CV-04 | Grid visible, never a grey fog | ☐ | |
| CV-05 | Snap priority pin > endpoint > segment > grid; Alt = free | ☐ | |
| CV-06 | Cursor follows the tool | ☐ | |

## Phase P2 — Smart wires

| Item | Check | Result | Notes |
|---|---|---|---|
| WR-01 | Routing spec reviewed | ☐ | |
| WR-02 | Test sheet of the 16 direction cases looks right | ☐ | |
| WR-03 | Old projects open unchanged; new wires are Auto | ☐ | |
| WR-04 | Reshaped wire keeps its shape when a part moves | ☐ | |
| WR-06 | Draw 5 wires in a row; preview equals the result | ☐ | |
| WR-07 | Drag from a pin to a pin creates a wire | ☐ | |
| WR-08 | Dragging the relay: wires follow at 90° live | ☐ | |
| WR-09 | Moving two connected parts keeps their wire shape | ☐ | |
| WR-10 | Drag a segment handle to reshape | ☐ | |
| WR-11 | Drag a wire end to another pin | ☐ | |
| WR-12 | Ctrl+K resets the routing | ☐ | |
| SE-01 | Click / Shift / Ctrl selection | ☐ | |
| SE-02 | Window vs crossing | ☐ | |
| SE-03 | Drag to move, one undo step | ☐ | |
| SE-04 | Alt-drag moves off-grid | ☐ | |
| SE-05 | Shift-drag constrains to an axis | ☐ | |
| SE-06 | Nudge with arrows, undo merges | ☐ | |

## Phase P3 — Real drawings

| Item | Check | Result | Notes |
|---|---|---|---|
| SY-06..SY-11 | Symbol sheets approved per family | ☐ | |
| SY-12 | Tag can be dragged; position survives save/reopen | ☐ | |
| SY-13 | Pin numbers toggle | ☐ | |
| SY-16 | Relay coil shows its contacts' locations | ☐ | |
| WR-13 | Add/remove bend | ☐ | |
| WR-14..WR-18 | Splice dot, numbers on wires, colours, highlight | ☐ | |
| TX-01..TX-04 | Edit text in place, text style, labels follow wires | ☐ | |

## Phase P4 — Pages and frame

| Item | Check | Result | Notes |
|---|---|---|---|
| PG-01 | New page dialog incl. Create & next, insert after | ☐ | |
| PG-02..PG-04 | Page types, description, page properties | ☐ | |
| PG-05 | Page navigator: tree/list, filter, drag reorder | ☐ | |
| PG-07..PG-10 | Duplicate, delete, renumber, go to page | ☐ | |
| PG-14..PG-15 | Cover and contents pages | ☐ | |
| TB-01..TB-09 | Templates, frame, zones, title block, variables, revisions, logo | ☐ | |
| PR-01..PR-08 | New project wizard, project properties, locations, colours | ☐ | |

## Phase P5 — Productivity

| Item | Check | Result | Notes |
|---|---|---|---|
| SE-07..SE-14 | Rotate group, mirror, delete, copy/paste, duplicate, align, select similar | ☐ | |
| SE-17..SE-20 | Undo descriptions, find/replace, context menus, multi-edit | ☐ | |
| WR-05 | Obstacle avoidance | ☐ | |
| WR-19..WR-20 | Wire dialog, apply to net | ☐ | |
| CMD-01..CMD-06 | Commands, coordinates, autocomplete, shortcuts window | ☐ | |
| PN-01..PN-16 | Navigators, part library drag, properties layout, DRC markers, history | ☐ | |

## Phase P6 — Finish

| Item | Check | Result | Notes |
|---|---|---|---|
| WS-01..WS-14 | Menus, toolbars, status bar, tabs, layout persistence, context menus | ☐ | |
| DL-01..DL-08 | Device/wire/page/project dialogs | ☐ | |
| ST-01..ST-09 | Settings pages | ☐ | |
| XR-01..XR-08 | Cross-reference format, arrows, jump, history | ☐ | |
| TX-05..TX-10 | Shapes, images, variables in text | ☐ | |
| SE-15/SE-16, WR-21..WR-24, PG-11/12, CV-12 | Later/optional items | ☐ | |

## Final scenario (sign-off)

1. New project from the *Automotive basic* template.
2. Create the headlamp devices from the Part library by drag-and-drop.
3. Draw the circuit on 2 pages with the wire tool and drag-from-pin; move parts freely; wires follow.
4. Reshape two wires, reset one.
5. Cross-sheet wire from K1.87 to SP1; jump between the two ends.
6. Fill the title block (project and page fields); add a revision.
7. Run DRC; fix the issues from the panel.
8. Save, close, reopen: everything identical (positions, text offsets, routing modes).

Owner sign-off: ☐  Date: ______  Notes: ______
