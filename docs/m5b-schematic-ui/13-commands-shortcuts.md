# 13 — Command line, aliases, keyboard map, coordinate input

Current state (M5): a command line with history, prompts, aliases (07-ui-ux.md section 4), and plugin commands.

---

### CMD-01 Command list (final)
| Command | Alias | Behaviour |
|---|---|---|
| SELECT | Esc | default select/move tool |
| WIRE | W | wire tool v2 (WR-06) |
| PLACEDEVICE | PD | place a device by tag; `PD K1 coil` picks the variant |
| NEWDEVICE | ND | new device dialog |
| NEWPAGE | NP, NEWSHEET | new page dialog (PG-01) |
| PAGE | PG | go to page (`PG 3`) |
| MOVE | M | base point → destination (keeps working beside drag) |
| COPY | CO | copy with base point (SE-10) |
| ROTATE | RO | rotate selection |
| MIRROR | MI | mirror selection |
| DELETE | E | delete (prompt for devices) |
| SPLICE | SP | insert splice on a wire |
| OFFSHEET | O | off-sheet end (Enter = pending, L = list, TAG.PORT.PIN) |
| LABEL | L | signal label |
| TEXT | T | text note |
| LINE / RECT / ELLIPSE | LI / REC / EL | shapes (TX-05/06) |
| ZOOM | Z | `Z E` content, `Z P` page, `Z S` selection, `Z 1` 100 % |
| RESETROUTE | RR | reset wire routing (Ctrl+K) |
| ALIGN | AL | align selection (`AL L`, `AL T`, …) |
| FIND | F | find (Ctrl+F) |
| DRC | | run DRC |
| UNDO / REDO | U / | undo / redo |

**Layer.** App. **Core.** none. **Tests.** Registry test for names/aliases uniqueness (exists).

### CMD-02 Coordinate input in prompts
**Behaviour.** Where a point is asked (MOVE base/destination, COPY, LINE): `100,50` (absolute mm), `@20,0`
(relative), `@20<90` (polar). Shown on the command line and echoed.
**Ref.** AutoCAD habit, 07-ui-ux.md section 4. **Layer.** App/Canvas. **Core.** none.
**Tests.** Parser tests.

### CMD-03 Command auto-complete
**Behaviour.** Typing in the command line shows a drop-down of matching commands/aliases with descriptions;
Tab completes.
**Layer.** App. **Core.** none.

### CMD-04 Repeat last command
**Behaviour.** Enter on an empty line (exists) and right-click → "Repeat W" in the context menu.
**Layer.** App. **Core.** none.

### CMD-05 Keyboard map
| Key | Action |
|---|---|
| Esc | cancel / back to Select |
| Space, R | rotate (while placing/dragging/selected) |
| M | mirror while placing/dragging |
| Tab | next symbol variant while placing |
| Del / Shift+Del | delete symbol / delete with device |
| Arrows / Shift+Arrows / Alt+Arrows | nudge 1 / 10 grid / 0.5 mm |
| Ctrl+A / Ctrl+Shift+A / Ctrl+I | select all / none / invert |
| Ctrl+C / X / V / D | copy / cut / paste / duplicate |
| Ctrl+Z / Ctrl+Y | undo / redo |
| Ctrl+E | properties of selection |
| Ctrl+K | reset routing |
| Ctrl+L | page properties |
| Ctrl+T | new page |
| Ctrl+G | go to page |
| Ctrl+PgUp / Ctrl+PgDn | previous / next page |
| Ctrl+Tab | next tab |
| Ctrl+F | find |
| Ctrl+8 / 9 / 0 | zoom content / page / 100 % |
| F3 / F7 / F8 | object snap / grid snap / ortho |
| F11 | full screen |
| Alt (held) | no snap while dragging |
| Alt+Left / Alt+Right | navigation back / forward |
| F1 | help |

**Layer.** App. **Core.** none. **Check.** Help ▸ Keyboard shortcuts shows this table (CMD-06).

### CMD-06 Keyboard shortcuts window
**Behaviour.** Help ▸ Keyboard shortcuts… lists every shortcut by category, searchable.
**Layer.** App. **Core.** none.

### CMD-07 Customizable shortcuts (later)
**Behaviour.** A settings page to rebind keys (stored in AppSettings). **Priority.** P6.

### CMD-08 Prompt hints on the canvas
**Behaviour.** The current prompt ("Pick end pin") is also shown near the cursor (small, semi-transparent),
setting on/off.
**Layer.** Canvas.Avalonia. **Core.** none.

### CMD-09 Command line in Vietnamese
**Behaviour.** Prompts and messages are localized (en/vi); command names and aliases stay English (typed).
**Layer.** App resources. **Core.** none.

### CMD-10 Command feedback consistency
**Behaviour.** Every command ends with one line: done (what changed) or why nothing happened; no silent no-ops.
**Layer.** App. **Core.** none. **Tests.** Each command has at least one feedback test.
