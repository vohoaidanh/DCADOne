# UI decisions, open questions, change requests

Every decision that shapes the UI specification is listed here once. **Frozen** decisions are not
re-discussed; changing one needs a change request (§4). **Proposed** decisions are the owner's to confirm at
the gate named in the table; until then agents treat them as the default but do not start work that depends
on them.

## 1. Decisions

### 1.1 Workbench and layout (Frozen 2026-10-23)

| ID | Decision | Was | Affects |
|---|---|---|---|
| D-01 | One application shell and one project model. A **workspace selector** (Schematic · Harness · Layout; Layout = M13 plugin; Library later) changes the ribbon, the left-column tabs and the quick tool strip, never the data. | W-1 | SH-04, REP-10 |
| D-02 | Document tabs and workspace are linked: activating a tab of another domain switches the workspace; shared tables (Devices, Wires, DRC) keep the current one. The selection is kept across workspaces (cross-probing). | W-1 | SH-24 |
| D-03 | Command aliases are **scoped per workspace** (`SP` = splice on a wire in Schematic, splice node in Harness). `CommandRegistry` resolves (workspace, alias), then the global scope. | W-2 | SH-25 |
| D-04 | Look inspired by Siemens Capital: navy title bar with Quick Access, ribbon with tabs, contextual tabs and a File backstage. Only public UI ideas are used; no code, icons, symbols, screenshots or trademarked feature names of any product. | — | SH-02…SH-07 |
| D-05 | The **ribbon replaces the drop-down menus**. It is a dcad control built on Avalonia primitives (no new dependency) and is defined **as data** (tabs, groups, buttons referencing command ids). | S-1 | SH-05, REP-12 |
| D-06 | Output panel docked at the bottom, **collapsed to one 26 px line by default**; it opens by itself on DRC runs, errors and Find results. | S-2 | SH-12 |
| D-07 | A 38 px **quick tool strip** stays at the right edge next to the ribbon. | S-3 | SH-11 |
| D-08 | The Schematic Design tab has a **Signals** sub-tab (derived nets), built in the Schematic steps. | S-4 | SC-NAV-02 |
| D-09 | **All panels in one left column**: navigation tabs on top (Project · Design or Harness · Parts), Properties / Tool options below (default split 45 / 55, Properties collapses when nothing is selected). The right side keeps only the tool strip. | K-1 | SH-08, SH-09 |
| D-10 | Commands are typed **on the drawing** (floating input near the cursor) — no command panel. The command palette (Ctrl+Shift+P) finds every command. | LY-09 | SH-14, SH-15 |
| D-11 | Connector / device **artwork is drawn by the project** (own SVG files imported into dcad primitives). No SVG library outside MIT / Apache-2.0 / BSD / MPL-2.0 (svg-net and packages built on it are MS-PL). | F-1 | FB-04, CORE-B4 |
| D-12 | Formboard default style: **annotated** (not to scale, lengths written); 1:1 dimensioned is an option. | F-2 | FB-07 |
| D-13 | Connector table default template: "Standard" (Cav, No., Part Number, CSA, Color, Type, Terminal, swatch) on formboards; "Full" on connector charts (M7b). | F-3 | FB-02 |
| D-14 | dcad ships its own generic connector artwork set (2, 3, 4, 6, 8, 12 cavities; round / rectangular). | F-4 | FB-05 |
| D-15 | Harness ribbon keeps the **Workflow** tab (10 ordered steps with ✓). | H-1 | HR-WF-* |
| D-16 | Harness lengths and bundle diameters are **recalculated automatically** (derived data, no Calculate button). If one recalculation takes > 50 ms, it runs in the background and the status bar shows "Calculating…". | H-2 | HC-CALC-01 |
| D-17 | The Harness **Changes** tab and **Split with schematic** are built in the last harness step (U4.10). | H-3, H-4 | HC-NAV-03, HC-VIEW-02 |

### 1.2 Drawing behaviour (Frozen 2026-10-22, from the M5b plan)

| ID | Decision | Was |
|---|---|---|
| D-20 | Grid 2.5 mm display and snap; library symbol pins on a 5 mm pitch. | D1 |
| D-21 | Hold **Alt** while dragging = no snap. | D2 |
| D-22 | Right mouse button = context menu; Esc cancels the active command. | D3 |
| D-23 | Device tag shown as `K1` by default; `-K1` and `+location-K1` are project options. | D4 |
| D-24 | Cross-reference format `2.3B` (page.column+row) by default; `/2.3` and `2/3B` are project options. | D5 |
| D-25 | Router obstacle avoidance (WR-05) is **Deferred** until after U3. | D6 |
| D-26 | Rotate = **Space** and **R**; mirror = **M** while placing / dragging, `MI` command otherwise. | D7 |
| D-27 | A wire always connects two pins (ADR 0001): no dangling wire ends (WR-24 not supported). | WR-24 |
| D-28 | No persisted Z-order (SE-15 dropped): drawing order is fixed by layer — sheet graphics, wires, symbols, texts / labels, adorners. | X3 |

### 1.3 Model and architecture (Proposed — owner confirms at gate U0.1, then ADRs at U0.2)

| ID | Proposal | Was | Default if confirmed |
|---|---|---|---|
| D-30 | Part artwork stays compact: keep `Part.Symbols`, `Housing.FaceOutline`, `Mechanical`; add only `Part.Artwork` keyed by view kind for new drawing kinds. | K-2 | CORE-B2 |
| D-31 | One identity type for everything selectable: `EntityRef(string Kind, Guid Id, string? Sub)`; also the DRC subject format and plugin entities. | K-3 | CORE-E1 |
| D-32 | ~~One file format bump to v2 containing every model change, released once~~ — **changed by CR-01**: v2 is opened by the first step that needs it, additive only, frozen at U3.11 / U4.11; no v3 for these changes. **Changed again by CR-04:** no v2 before the first release. | K-4 | CR-01, CR-04 |
| D-33 | Three ADRs: 0016 Workspace modules and entity identity; 0017 Drawing presentation model and format v2; 0018 Symbol library and part artwork. | K-5 | U0.2 |
| D-34 | Separate **symbol library** with pin mapping in parts (`Part.SymbolMaps`), done before the Schematic steps. | R-1 | CORE-B1 |
| D-35 | `PartCategory` becomes a namespaced string value type with the current values as constants. | R-2 | CORE-B5 |
| D-36 | Schematic and Harness are **built-in modules** written only against `Dcad.Sdk` contracts (like a plugin), starting in U2.5. Confirmed by the owner 2026-10-24 (ADR 0016): contracts grow only with a consumer; U2.5 in slices. | R-3 | REP-10…REP-15 |
| D-37 | `Sheet.Kind` includes `Overview`; the overview block generator is Deferred (after U3). | R-4 | CORE-A3 |
| D-38 | Images and the original SVG of artwork are stored as project **assets** (`assets/<sha256>.<ext>`), not in `ext/`. | B6 | CORE-B6, TB-09, TX-07 |

## 2. Open questions (answer at gate U0.1)

| ID | Question | Recommendation |
|---|---|---|
| Q-01 | Images (logo, photos) on schematic pages in v1? | Yes, through assets (D-38); TX-07 stays in U3.6. |
| Q-02 | Title-block editor in v1? | No (TB-11 Deferred); templates are JSON files edited by hand. |
| Q-03 | Overview pages with generated blocks in v1? | No (D-37); the page kind exists, blocks are drawn with texts and graphics. |

## 3. Resolved conflicts between documents

Older item files in `schematic/items/` were written before the decisions above. Where they differ, this
table is the rule.

| Item file says | Rule now | Reason |
|---|---|---|
| PG-03: rename `Sheet.Title` to `Description` (migration) | Keep the field `Title` in code and JSON; the UI calls it **Description**. No migration. | Avoids a rename for no gain (CORE-A3). |
| TB-09: logo in `ext/dcad.ui/logo.png` (ExtFiles) | Logo is a project **asset** referenced by `ProjectMeta.Properties["logo"]`. | D-38 |
| TX-07: images in `ext/dcad.ui/images/` | Images are **assets**; a sheet graphic of kind Image references the asset hash. | D-38, CORE-A4 |
| TX-05/06: new `Sheet.Shapes` | The collection is `Sheet.Graphics` (as in 04-domain-model). | CORE-A4 |
| TX-02: text styles need an ADR because `TextNote` has no Ext | `TextNote` gets real fields (rotation, alignment, bold) and `Ext`. | CORE-A2, CORE-A5 |
| WR-16: wire label offset in `Wire.Ext` | Offset is stored per drawing in `WireGraphic.Ext["dcad.ui.label"]` (a wire can be drawn on several pages). | CORE-A2 |
| SE-15: persisted Z-order | Dropped; fixed layers. | D-28 |
| PR-03: per-project display settings in Ext | Tag format, cross-reference format and label templates are `ProjectSettings.Drawing` (core); text heights stay in Ext. | CORE-D1 |
| PG-04: per-page wire defaults in `Sheet.Ext["dcad.ui.wireDefaults"]` | Unchanged (Ext). | — |
| SY-12: tag offset in `SymbolInstance.Ext["dcad.ui.text.tag"]` | Unchanged; key family `dcad.ui.text.*` for every movable symbol text. | CORE-C6 note |
| 01-workspace / 00-layout: menus, right Properties sidebar, hidden drawer | Superseded by the shell (D-05, D-06, D-09). | — |
| 07-ui-ux §1 main window sketch | Superseded by `shell/shell.html`. | — |

## 4. Change requests

A change to a `Ready` or `Done` item, or to a Frozen decision, is written here **before** any code changes.

Template:

```
### CR-nn  <title>                                   Status: Proposed | Approved | Rejected
Requested by / date:
Change:            what changes, in one paragraph
Reason:
Affected items:    SH-.., SR-.., CORE-.. (and their plan steps)
Affected code/tests:
Rework estimate:
Decision (owner):
```

### CR-01  Screens first, core changes per step                  Status: Approved
Requested by / date: owner, 2026-10-24
Change:            The shell (U2) is built first on the **existing** M5 core so the owner can review the UI
                   early; U1 is dissolved and each CORE-* / CMD-* item is implemented inside the plan step
                   that first needs it (map in [PLAN.md §0](PLAN.md#0-revised-order-cr-01)). Format v2 is
                   opened by the first step that adds a persisted field and stays **open, additive only**
                   (new fields with defaults, one migrator v1 → v2 extended per step, golden files updated
                   in that step) until U3.11 (schematic fields) and U4.11 (harness fields); then it is
                   frozen. A non-additive change to an open v2 field needs its own CR. Replaces D-32's
                   "one bump containing every change" and PLAN §1.1 "data before screens". Decisions
                   D-30…D-38 and Q-01…Q-03 are confirmed just in time, at the gate of the first step that
                   needs each one (the default is the recommendation).
Reason:            The owner wants to see and test the UI step by step together with the agent.
Affected items:    PLAN U0, U1, U2; D-32; acceptance.md U1 section (checks move to the steps).
Affected code/tests: none yet (no U1 code existed).
Rework estimate:   low — almost every CORE change is additive; only CORE-A1 (wire routing) and CORE-C1
                   (protection ids) change data, both in a single step each.
Decision (owner):  Approved 2026-10-24 ("làm các phần cốt lõi đủ để hiển thị trên giao diện, sau đó hoàn
                   thiện từ từ các chức năng, tôi kiểm tra cùng với bạn").

### CR-02  Shell look as in shell.html: Material Symbols icons, system fonts   Status: Approved
Requested by / date: owner, 2026-10-24 ("hoàn thiện luôn style, icon giao diện cho giống 100% với file shell")
Change:            SH-22 named Fluent UI System Icons; the mockups use Material Symbols Outlined (weight 300).
                   The app uses Material Symbols (Apache-2.0, SVGs in src/Dcad.App/Assets/Icons) so it matches
                   the mockups. Colours, sizes and regions follow spec.css exactly (Styles/ShellTheme.axaml,
                   ShellStyles.axaml). Fonts stay the system fonts (the mockups' Be Vietnam Pro / IBM Plex are
                   SIL OFL, not on the licence allowlist of 08-tech-stack); a font change needs its own CR.
Reason:            The owner judges the app against shell.html side by side.
Affected items:    SH-01…SH-05, SH-08…SH-13, SH-16, SH-22 (done visually in step U2.B).
Affected code/tests: Dcad.App shell views, RibbonTests (icons exist and parse).
Rework estimate:   none (U2.3 had not started).
Decision (owner):  Approved 2026-10-24.

### CR-03  No Windows 11 snap layouts on the title bar                Status: Approved
Requested by / date: owner, 2026-11-01, at the U2 gate ("bỏ chức năng SH-02, tôi không cần chức năng này, chỉ cần
                   mở maximum cửa sổ như các app bình thường")
Change:            SH-02 no longer requires the Windows 11 snap layouts flyout on the maximise button; the button
                   maximises / restores like any app. The custom caption buttons stay as they are.
Reason:            Not needed by the owner; making the drawn button the system's (HTMAXBUTTON) hands its clicks to
                   Windows and could not be verified here.
Affected items:    SH-02 (text and check).
Affected code/tests: none (the attempt was not kept).
Rework estimate:   none.
Decision (owner):  Approved 2026-11-01.

### CR-04  No format v2 before the first release                       Status: Approved
Requested by / date: owner, 2026-11-03 ("do đang trong quá trình phát triển ta hãy làm theo hướng sạch sẽ code, không
                   cần quan tâm các project nào đã tạo trước đó")
Change:            `formatVersion` stays 1 and the format changes in place until the first public release, which
                   freezes it. No migrator and no compatibility code for files saved by a development build; these
                   may stop opening. `schemas/v1`, docs/05 and the golden files change in the step that changes the
                   format. The migration framework (`Dcad.IO.Project.Migrations`) stays for the first change after
                   the release. Replaces the "open v2, additive only" rule of CR-01 and D-32, and the Migration
                   column of core-changes.md (CORE-A1 and CORE-C1 change their data directly).
Reason:            Nothing has been released; a migrator would protect no files and leave code behind.
Affected items:    PLAN §0, §1; D-32; core-changes.md; docs/05.
Affected code/tests: none yet (`ProjectMigrations.All` stays empty).
Rework estimate:   none; removes work.
Decision (owner):  Approved 2026-11-03.

### CR-05  Drawing by tools and one-key shortcuts, not by typing commands     Status: Approved
Requested by / date: owner, 2026-11-06 ("vẽ điện thì không cần thiết phải dạng gõ lệnh giống như cad, ta có thể dùng
                   icon trên thanh công cụ hoặc phím tắt để chọn icon lệnh … chọn pin A, pin B là xuất hiện ngay dây,
                   không cần Enter … xoay thì dùng phím R"; EPLAN as the model)
Change:            SH-14 and SH-17 said a letter typed on a canvas opens the command input and Enter runs it. Now a
                   letter on a canvas is a **shortcut that runs its command at once**: W wire, R rotate (the symbol
                   in hand, else the selection), M mirror, P parts (to pick what to place), S splice, T text, L
                   label. A command declares its shortcut in `ICommandContribution.Hotkey`; the registry resolves it
                   per scope like an alias. The command input stays but opens with `/`; a command that waits for
                   typed text (T, L, PD) still takes the letters that follow. Settings > General has "CAD-style
                   command typing" (default off): on, letters open the input as before and the shortcuts are off.
                   A question with a short list of answers (a second wire on a pin: [S]plice / [A]llow / [C]ancel)
                   is answered by its letter at once, with no Enter. WR-06 does not change: a wire is made by the
                   click on its second pin; Esc or the right button leaves the tool.
Reason:            A wire between two pins is a pointing job; the Enter after it, and a letter that waits for Enter,
                   cost a step in every drawing action. EPLAN, Capital and E3 work this way.
Affected items:    SH-14, SH-17 (text and keyboard table), SH-25 (a shortcut is resolved like an alias), WR-06,
                   SC-TOOL-01 (the question is answered by a key), docs/07-ui-ux.md section 4.
Affected code/tests: `ICommandContribution.Hotkey`, `IUiHost.Ask` (choice keys), `CommandRegistry`, `CommandLineViewModel`,
                   `MainWindow` key handling, `AppSettings.CadCommandTyping`, the Schematic commands; CommandInputTests,
                   new HotkeyTests.
Rework estimate:   low: the tools and the command objects do not change.
Decision (owner):  Approved 2026-11-06 (table of keys, command input kept and hidden, built before U3.5).

### CR-06  Deleting on a page deletes for real                                 Status: Approved
Requested by / date: owner, 2026-11-07 ("xoá trong schematic thì xoá thật, không còn lưu tại đâu nữa. Hãy sửa quy tắc
                   này và code lại phần quản lý này")
Change:            SE-09 said Del on a symbol removes only the symbol and keeps the device ("not placed"), with the
                   DELETE command asking "Delete the devices too?". Now Del / DELETE deletes for real with no question:
                   a symbol goes with the wires drawn to it, and a device whose last symbol goes is deleted with all
                   its wires (a relay keeping its contact symbol on another page keeps the device). The Devices table
                   and the Wires table delete their selected rows with Del (devices with their symbols and wires;
                   wires with every drawing). Every delete is one undo step. The device-centric rule of the model
                   (wires reference pins, connectivity never from geometry) does not change; devices made without a
                   symbol (a harness-only inline connector) stay until deleted from the Devices table.
Reason:            The owner expects what other drawing programs do; a device or wire kept after deleting it on the
                   page looked like a bug (S1 with wires 1005 / 1006 and no drawing).
Affected items:    SE-09; docs/07-ui-ux.md section 4 (DELETE); SC-DOC-02, SC-DOC-03 (Del in the tables). Harness
                   deletion is decided with U4 (it acts on harness items, never on schematic devices behind the user).
Affected code/tests: `SheetEditorViewModel.DeleteSelection`, `PageCommands` DELETE, `DeviceGridViewModel.DeleteSelected`,
                   `WireListViewModel.Delete`; RemoveSymbolWiresAndGridTests, SheetEditorViewModelTests.
Rework estimate:   low.
Decision (owner):  Approved 2026-11-07.

### CR-07  Prioritize Schematic Solidification, Symbols & Outputs before Harness    Status: Approved
Requested by / date: owner, 2026-11-08 ("sửa đổi kế hoạch triển khai, đưa M6, M9 (phần cho schematic) lên trước phần
                   triển khai Harness, mục tiêu là làm vững chắc từng phần Schematic trước rôi mới tới Harness rồi
                   mới tới layout. 2/ Chuẩn bị kế hoạch thêm các item còn thiếu cho Dcad.iec (từ 33 len 45 item)
                   3/ Thay đổi flow vẽ schematic, có thể lấy linh kiện từ Symbol để vẽ rồi sau đó có thể gán sau...")
Change:            1. Milestone resequencing: Phase M6 (Tables, Outputs, Reports: Excel/CSV BOM, Wire List, Multi-page PDF
                      print/export) and Phase M9 (Schematic scope: Part Creator / Connector Wizard GUI, Library Manager)
                      are moved to be executed immediately BEFORE Phase M7 (Harness).
                   2. Symbol-First drafting flow: Add a dedicated `Symbols` tab in the left column. Users can pick directly
                      from standard IEC symbols and place functional components without choosing a commercial manufacturer
                      part upfront.
                   3. Parameterized Generic Parts: When placing a generic symbol with a rating (e.g. 20A fuse, 4.7k resistor),
                      dcad resolves/generates an on-demand local generic part in the project (`project/generic-fuse-20a`)
                      preserving full invariant safety, DRC ratings checks, and schema validity without requiring manual JSON edits.
                   4. Change Part / Assign Commercial Part: A clear action on the symbol / Properties panel lets engineers
                      map commercial vendor parts (e.g. Littelfuse 0287020) at any later time via `ChangeDevicePart`.
                   5. Expand IEC symbol library from 33 to 45 items (+12 automotive/industrial symbols: alternator, starter-motor,
                      MOSFET N/P, BJT NPN/PNP, Zener diode, temperature sensor, pressure sensor, Hall sensor, potentiometer, E-stop).
Reason:            A schematic tool cannot be considered production-ready without printable multi-page PDF output, Excel BOM
                   reporting, symbol-first functional drafting, and in-app component creation. Solidifying Schematic completely
                   provides a stable foundation for the downstream Harness workspace.
Affected items:    PLAN §0, §3 (new steps S1–S4 before U4); 10-implementation-plan.md (M6 & M9 schematic scope prioritized);
                   docs/16-drawing-standard.md; Symbols and Devices UI spec.
Affected code/tests: `library/symbols/dcad.iec/`, `library/parts/generic/`, `Dcad.Modules.Schematic`, `Dcad.App`,
                   `Dcad.Plugins.Excel`, `Dcad.Plugins.Pdf`, `PlaceSymbolTool`, `PropertiesViewModel`.
Rework estimate:   medium.
Decision (owner):  Approved 2026-11-08.
