# Acceptance run sheet

The owner runs the checks of a step at its gate ([PLAN.md](PLAN.md)). Screenshots of **our own app** go to
`docs/ui/shots/<step>/<ID>.png` and are compared side by side with the HTML mockup of the same state.
Legend: ☐ not checked · ✅ OK · ❌ not OK (see notes) · ⏭ deferred by decision.

A step passes when every row is ✅ or ⏭. Then its items become `Done` (PLAN.md) and are frozen.

## U1 — Core and format v2

| Step | Check | Result | Notes |
|---|---|---|---|
| U1.1 | Selecting from the DRC panel still zooms to the item (EntityRef v2 in use) | ☐ | |
| U1.2…U1.5 | Model tests green; validator rejects a Formboard sheet without harness | ☐ | |
| U1.6 | `samples/headlamp.dcad` (v1) opens, saves as v2, reopens identical; wires look unchanged (Manual) | ☐ | |
| U1.7 | Command tests green (one test file per new command) | ☐ | |
| U1 gate | The M5 app works unchanged on a v2 project (headlamp scenario test passes) | ☐ | |

## U2 — Contracts and shell (compare with [shell/shell.html](shell/shell.html))

| Item | Check | Result | Notes |
|---|---|---|---|
| SH-01 | Drawing area ≥ 80 % of the width at 1920 × 1080; regions as in the mockup | ✅ | 2026-11-01 |
| SH-02 | Drag the window by the title bar; maximise / restore; `*` after an edit | ✅ | 2026-11-01: drag, maximise, `*` OK; snap layouts dropped by the owner (CR-03) |
| SH-03 | Quick Access save / undo / redo; add a command via ▾ | ☐ | |
| SH-04 | Workspace selector; Ctrl+Shift+1/2 | ⏭ | 2026-11-01, owner: one workspace so far - the selector shows Schematic (Harness / Layout greyed); switching and Ctrl+Shift+1/2 with U4.1 |
| SH-05 | Ribbon tabs, groups, sizes; tooltips with shortcut; Ctrl+F1 collapse; KeyTips; overflow at 1366 px | ✅ | 2026-11-01 |
| SH-06 | Contextual tab appears / disappears with the selection | ✅ | 2026-11-01 |
| SH-07 | File backstage opens and closes with Esc | ✅ | 2026-11-01 |
| SH-08 | Left column tabs, splitter, Ctrl+B collapse, slide-in, pin | ☐ | 2026-11-02: tabs, Ctrl+1/2/3, Ctrl+B OK; slide-in and pin to check (slice g2) |
| SH-09 | Properties header, sections, (varies), shrink when nothing selected, Tool tab while a tool runs | ☐ | |
| SH-10 | Document tabs: icon, close, reorder, overflow, Ctrl+Tab | ☐ | 2026-11-02: close, Ctrl+Tab, Ctrl+F4, right-click menu OK; icon, reorder, overflow to check |
| SH-11 | Tool strip shows the active tool; hidden for grids | ✅ | 2026-11-02 |
| SH-12 | Output collapsed line, opens on DRC, links select + zoom, pin | ☐ | |
| SH-13 | Status fields react (coordinates, prompt, DRC badge, save state) | ☐ | |
| SH-14 | Type `w` on the canvas, autocomplete, Enter, prompt follows the cursor, Esc twice | ✅ | 2026-11-02 |
| SH-15 | Ctrl+Shift+P finds "new page" in en and "trang mới" in vi | ✅ | 2026-11-02 |
| SH-16 | Success toast fades; error toast stays and opens Output | ✅ | 2026-11-02 (error toast not forced by hand; covered by tests) |
| SH-17 | Help ▸ Keyboard shortcuts lists the map; Esc returns focus to the canvas | ☐ | |
| SH-18 | Restart: layout restored; Reset layout; focus mode; F11 | ✅ | 2026-11-02 |
| SH-19…SH-21 | Welcome page; dialog conventions; settings dialog reset | ☐ | 2026-11-01: SH-19 Welcome page ✅ (closes on open, Help ▸ Welcome page reopens); SH-20, SH-21 to check |
| SH-22, SH-23 | Light / dark screenshots approved; sharp at 150 % | ☐ | |
| SH-24 | Opening a schematic page from Harness switches workspace; selection survives | ☐ | |
| SH-25 | `SP` resolves per workspace; duplicate alias in one scope is rejected | ☐ | |
| SH-26 | Sample plugin: ribbon group, left tab, Output tab, document | ☐ | |
| SH-27 | 1366 × 768 behaviour as specified | ☐ | |
| SH-28 | Right-click selects first; Properties… last before Delete | ✅ | 2026-11-02 |
| SH-29 | History tab: click a step = undo to it | ☐ | |
| U2.5 | Headlamp scenario (draw, save, reopen, DRC) through the new shell, behaviour as in M5 | ☐ | |

## U3 — Schematic workspace (compare with [schematic/schematic.html](schematic/schematic.html))

| Step | Items | Check | Result | Notes |
|---|---|---|---|---|
| U3.1 | VS-01…VS-10 | Sample sheet in light and dark; Vietnamese text renders; lines crisp 25–800 %; text sizes | ☐ | Built 2026-11-03, waiting for the owner. Grips (VS-05) and wire numbers (VS-10) come with U3.4; monospace font not embedded |
| U3.1 | CV-01…CV-11, CV-13, CV-14, TB-14 | Zoom at cursor; fit commands; four pan methods; grid never fog; snap priority, Alt = free; cursors; coordinates; LOD; hover; tooltips; paper shading; view per page | ☐ | |
| U3.2 | SY-01…SY-05 | Drawing standard approved; pins visible and easy to hit; thin contacts clickable; upright texts in 8 orientations | ☐ | |
| U3.2 | SY-06…SY-11 | Symbol sheets per family approved (power, switching, loads, connection, electronics) | ☐ | |
| U3.2 | SY-12…SY-22, SC-NAV-03 | Tag drag survives save / reopen; pin numbers toggle; relay contact image; placement preview with Tab; drag from Design / Parts tabs; repeat placement; status icons; Change part with pin map | ☐ | |
| U3.3 | SE-01…SE-06 | Click / Shift / Ctrl; window vs crossing; drag = one undo; Alt-drag; Shift-drag constrained; nudge merged | ☐ | |
| U3.4 | WR-01…WR-04 | Routing spec reviewed; 16-case test sheet; old projects unchanged; reshaped wire keeps its shape | ☐ | |
| U3.4 | WR-06…WR-20, WR-23 | 5 wires in a row; drag from pin; relay drag with live wires; segment and end handles; Ctrl+K; bends; splice dot; numbers on wires; colours; highlight; wire dialog; apply to net; off-sheet arrows | ☐ | |
| U3.4b | CR-05 | W then pin, pin: the wire is there at once; right button or Esc leaves; R turns the selection or the symbol in hand; second wire on a pin: S / A / C with one key; `/` opens the command input; the setting CAD-style typing brings back letters-open-the-input | ☐ | |
| U3.5 | SE-07…SE-14, SE-16…SE-20 | Group rotate; mirror; Del vs Shift+Del; copy / paste twice; paste multiple; duplicate; align; select same; lock; undo descriptions; find / replace; context menus; multi-edit | ☐ | |
| U3.6 | TX-01…TX-07, TX-09, TX-10 | Edit in place; text styles; move / rotate; labels follow wires; lines, rectangles, ellipses, polylines; image asset survives save; variables; "Đèn pha trái" | ☐ | |
| U3.7 | PG-*, TB-*, PR-* | New page incl. Create & next; page kinds; page properties; Project tab drag reorder; duplicate / delete / renumber / go to; cover and contents; templates, frame, zones, title block, variables, revisions, logo; new project wizard; project properties; locations; colours | ☐ | Built 2026-11-07; new page dialog with duplicate validation, cover/contents pages, project properties, locations and wire colour dialogs, title block variables and zones |
| U3.8 | XR-01…XR-08 | Format switch; arrow flags; unresolved `?`; jump and back; show all locations; live update | ☐ | Built 2026-11-07; cross-reference formats, 5x3 arrow flags, error text on unresolved, jump via double-click/Ctrl+click/commands, navigation history (back/forward), Show all locations dialog, live updates on renumber/move |
| U3.9 | SC-NAV-02, SC-NAV-04 | Design tab grouping, filters, Signals sub-tab; live preview in Properties | ☑ | Built 2026-11-08; Design tab (Devices / Signals, grouping by Category / Location / None, filtering by Open pins / Not placed / This page), symbol live preview in Properties (SH-09, PN-11) |
| U3.10 | DL-*, ST-*, SR-CHECK-02…06 | Device / wire / page / project dialogs; settings pages; DRC rules; markers; open pins / unplaced / dangling filters | ☑ | Built 2026-11-08; DevicePropertiesDialog (DL-01), WirePropertiesDialog (DL-03), DRC rules, check buttons (SR-CHECK-02..06: OPENPINS, UNPLACED, DANGLINGOFFSHEET, DUPLICATEDEVICE) |
| U3.11 | §U3 final scenario | Complete multi-sheet automotive circuit (power distribution, engine starter, air conditioning, headlamps) | ☑ | Built 2026-11-08; AcceptanceScenarioTests passes with zero DRC errors, cross-sheet net connectivity, off-sheet pairing, and roundtrip serialization |

### U3.11 Final scenario (M5b sign-off)

1. New project from the *Automotive basic* template.
2. Create the headlamp devices from the Parts tab by drag-and-drop.
3. Draw the circuit on 2 pages with the wire tool and drag-from-pin; move parts freely; wires follow.
4. Reshape two wires, reset one.
5. Cross-sheet wire from K1.87 to SP1; jump between the two ends.
6. Fill the title block (project and page fields, logo); add a revision.
7. Run DRC; fix the issues from the Output panel.
8. Switch the UI to Vietnamese; every visible label is translated.
9. Save, close, reopen: everything identical (positions, text offsets, routing modes, layout).

Owner sign-off: ☐  Date: ______  Notes: ______

## S — Schematic solidification (wireframes in the item files; [PLAN.md §3 S](PLAN.md))

Each step's Given / When / Then table is in its item file; the owner runs those rows and marks the step here.

| Step | Items | Check (see the item file's acceptance table) | Result | Notes |
|---|---|---|---|---|
| S1 | — | Symbol sheet of the 45 symbols approved | ☐ | Built 2026-11-08 |
| S2b | SF-01…SF-10 | [symbol-first.md §D](schematic/items/symbol-first.md): fuse with a value, value edit, relay kit, assign part, user symbol, Vietnamese | ✅ | Owner 2026-11-15: "tạm Ok" (S2b, S4, S6 and R accepted together after a run on the trial drawing) |
| S2c | MD-01…MD-08 | [device-functions.md §D](schematic/items/device-functions.md): free contacts in the tree, place a free contact, contact image with spares, join a contact drawn first, piece drawn twice, rename, Vietnamese | ✅ | 2026-11-14: every row of §D passed (owner), with the trial drawing `samples/machine-24v.dcad` |
| S3 | LB-01…LB-12 | [library.md §E](schematic/items/library.md) rows S3: My library, new library and file drop, priority and shadowing, search speed, read-only | ☐ | |
| S4 | CE-01…CE-15 (CR-14; PE and SD items mapped in §11) | [component-editor.md §2](schematic/items/component-editor.md) scenarios K-01…K-08: a relay from its type, a valve drawn here, a copy of a bundled drawing, a 48-pin ECU from a datasheet, a 12-way connector, a pin rename the project uses (save preview), a symbol on its own, a bundled part read only; then *Place* each on a page | ✅ | Built 2026-11-15; every scenario is also a test (`ComponentEditorScenarioTests`, `SaveFlowTests`, `SymbolModeTests`); Owner 2026-11-15: "tạm Ok" (S2b, S4, S6 and R accepted together after a run on the trial drawing) |
| S5 | — | merged into S4 by CR-14 (D-89: the symbol editor is the component editor's symbol mode, K-07) | — | |
| S6 | LB-30…LB-36 | [library.md §E](schematic/items/library.md) rows S6: update with a removed pin, promote, export / import | ✅ | Owner 2026-11-15: "tạm Ok" (S2b, S4, S6 and R accepted together after a run on the trial drawing) |
| R | D-91…D-100 (CR-16) | the Library page, New component and the component editor redone ([decisions.md CR-16](decisions.md)); shots docs/ui/shots/S4R | ✅ | Owner 2026-11-15: "tạm Ok" (S2b, S4, S6 and R accepted together after a run on the trial drawing) |
| S7 | DP-G1…G4, DP-01…DP-08 | [productivity.md §C](schematic/items/productivity.md): insert into a wire, auto-connect, renumber tags, Vietnamese messages, settings pages, every ribbon item works | ☐ | Agent 2026-12-19: every ribbon item runs, in English and in Vietnamese (`RibbonSweepTests`); the rest with the S9 run |
| S8 | RP-01…RP-09 | [outputs.md](schematic/items/outputs.md) acceptance: print, PDF range B&W, tables to Excel, wires fill, renumber, CLI | ☐ | |
| P | ADR 0023, CR-38 ([parts-work-plan.md](parts-work-plan.md) P1…P10) | parts, functions and devices the EPLAN way: a relay drawn coil first then its contact added to K1 (same tag), a part assigned afterwards (Assign part…); a part made on Library ▸ Parts from its product group (pins, function blocks, values; no drawing - the editor previews the symbols); a symbol drawn in the symbol editor and used by a new part; product groups and function types edited as tables; `machine-24v` opens, prints and its tables export as before | ☑ 2026-12-19 | Passed (owner: "đã kiểm tra, tạo linh kiện... ok"). Built 2026-12-13; the agent's run: `MachineScenarioTests` (part-first and symbol-first), `S9ScenarioTests`, `HeadlampScenarioTests`. The bundled parts are rebuilt in P11, after this gate |

### S9 Final scenario (Schematic sign-off; U4 starts after it)

Rewritten 2026-12-19 for today's app (Insert instead of Quick insert, devices with no part, the symbol editor apart from the part
editor, plot frames, revisions). Run on a machine with no dcad settings (first start), UI in Vietnamese from step 2 on.
**Agent's run 2026-12-19:** every step in the app's own window, once in English and once in Vietnamese (`S9ScenarioTests`), and every
ribbon item pressed once with a device and once with a wire selected (`RibbonSweepTests`); what it found is fixed
([decisions.md](decisions.md), "F7, the agent's run"). What only the owner can judge is marked 👁.

1. Start: *My library* exists. Settings ▸ Libraries ▸ *New library…* "ACME" in a new folder.
2. *New plot frame*: A3, the ISO 7200 title block, name "ACME A3", kept in ACME. On Library ▸ Plot frames, ⋯ ▸ *Use for new projects*.
   👁 Drag another title block from the gallery onto it with the mouse; double-click it.
3. *New symbol*: it draws a *Solenoid*, starts blank, name "Valve"; a body, the pins 1 and 2 (👁 drag one from the list at the left), the
   place of the tag; the header says *All pins drawn*; saved. *New component…* (foot of the Insert column): Solenoid valve; *Change…* to the symbol "Valve"; maker
   ACME, number SV-12, saved to ACME. 👁 Once with *Draw it yourself…*: the dialog comes back where it was.
4. *New component…* ▸ Connector 2 × 6, maker ACME, number ECU-12, saved to ACME. 👁 *New component…* ▸ ECU / module: copy a pin table in Excel, *Paste from Excel*, choose the
   type of the ticked lines, save; then Library ▸ *Edit…*: the same window with every pin.
5. New project: page 1 is there, in the frame ACME A3. From the Insert column at the left: two fuses of 20 A; a relay coil, then its contact on the same
   tag (it goes to K1 by itself); a lamp; a switch. Find there: the ACME valve. Wire them (W; 👁 drag from a pin; chain mode once); place a
   third fuse **into** a wire.
6. *Renumber tags* for the page. Edit one tag and one value with F2.
7. *Assign part…*: a catalog fuse to F10; *Devices with no real part* selects the others.
8. New page 2 with a lamp, wired to the switch on page 1 (off-page); the arrows name each other's page and zone. *Cover page*,
   *Contents page*, *Device list page*.
   Insert ▸ Part: ifm CR711S on page 1, as a box with its supply and 16 channels; insert it again on page 2 and take other channels: the same
   A1, the channels of page 1 greyed. Wire one, then add and take out channels: double click on the box (or *Choose channels…* in Properties or by right click). Place one channel alone (*Place one by one*, or Insert ▸ Symbol ▸ Digital input): a card, its pin down; R turns the pin;
   type its signal and load in Properties. 👁 the box reads well on the printed page.
9. In the library, add a pin to SV-12 and save; in the project *Update from library…*; undo and redo it.
10. *Run DRC*: no error, and every message reads well.
11. Double click the revision history in the title block: add a row and write what changed; it is printed on every page. *Release revision*; the wire numbers are locked; change something: the status bar says the project has changed since.
12. *Print*: 👁 the PDF opens, all pages, sharp, captions in the print language. *Export tables* to Excel: 👁 device list, wire list, BOM.
13. Export ACME as `.dcadlib`, remove the source, import the package: the project still shows the same parts.
14. Save, close, reopen: identical. 👁 Switch the UI to English and back: no text of the other language is left.

In the same run 👁: the open rows of S3, S7 and S8 above, and those of U2 and U3 the run passes by.

Owner sign-off: ☐  Date: ______  Notes: ______

## U4 — Harness workspace (compare with [harness/harness.html](harness/harness.html), [harness/formboard.html](harness/formboard.html))

| Step | Check | Result | Notes |
|---|---|---|---|
| U4.1 | Harness workspace, documents in the Project tab, Active harness selector, Objects tree, Parts tab | ☐ | |
| U4.2 | Wizard on the sample yields W1 / W2 + rules in one undo step; Assignment grid edits; cross-harness fix wizard | ☐ | |
| U4.3 | Draw segments with typed lengths; branch; place connectors from Unplaced; splice / clip / ground nodes; scale to length; draft topology | ☐ | |
| U4.4 | Route all / via; lengths and Ø update at once on a length change; Calculation tab; status fields | ☐ | |
| U4.5 | Connector table: missing red, auto-filled green, plugs; Auto-fill; part picker shows only compatible parts | ☐ | |
| U4.6 | Protections with offsets, clip / grommet parts | ☐ | |
| U4.7 | Harness DRC; each finding zooms to its object | ☐ | |
| U4.8 | Formboard matches formboard.html: artwork, tables (3 templates), labels, splices, bends, profiles, B&W print, tiling, SVG / PDF export | ☐ | |
| U4.9 | Cut list, splice sheet, test table, wire markers, connector charts, BOM; print language Vietnamese with UI English | ☐ | |
| U4.10 | Colour by harness; split with schematic + cross-probing; Changes tab after editing the schematic; split / merge / inline connector undo exactly | ☐ | |
| U4.11 | Sample bus harness: wire list, connector charts, BOM, cut list, splice sheet, test table, formboard PDF (1:1 tiled and dimensioned) correct | ☐ | |
