# UI build plan — ordered steps with gates

This is the **only build order** for the dcad workbench, the Schematic workspace and the Harness workspace.
It replaces the phase list of the former `docs/m5b-schematic-ui/README.md` and the M5b section of
[10-implementation-plan.md](../10-implementation-plan.md) (which now points here). Milestone mapping:
**M5b = U0–U3**, **M7 / M7b user interface = U4**, **M13 Layout workspace = U5**.

> **Current step: U2.B — shell look as in shell.html** (CR-02), reviewed with the owner in the running app.
> Order revised by [CR-01](decisions.md#4-change-requests) on 2026-10-24.

## 0. Revised order (CR-01)

**U2 (shell, M5 parity) → U3.1 … U3.11 → U4.1 … U4.11 → U5.** U1 no longer runs as a block: each CORE / CMD
item below is built test-first **inside** the step that needs it, as the first part of that step (model →
command → validator → IO → UI). U0 decisions are confirmed at the gate of the step that needs them.
Format v2 is opened by the first step with a persisted change, stays additive only, and is frozen at U3.11
(schematic) / U4.11 (harness).

| Step | Core items built in the step (from [core-changes.md](core-changes.md)) | Decisions confirmed at its gate |
|---|---|---|
| U2.A | none — ribbon from data, left column, document area, Output, status bar on today's App | — |
| U2.B | none — the shell's look as in shell.html (CR-02): navy title bar with Quick Access and workspace selector, icon ribbon, left column tabs + Properties, tool strip, Output line (SH-12), status fields (SH-13), toasts (SH-16) | — |
| U2.1 | CORE-E2 (Sdk contracts) | D-36 |
| U2.5 | — (M5 parity) | — |
| U3.1 | — | — |
| U3.2 | CORE-B1, B3, B5, D1 (tag format, default symbols); CMD-CHGPART, CMD-SYMVAR — **opens format v2** | D-34, D-35 |
| U3.3 | CORE-E1 (EntityRef); CMD-MOVEITEMS | D-31 |
| U3.4 | CORE-A1 (routing, migration → Manual), A2 (Ext on WireGraphic, SignalLabel); CMD-ROUTING | — |
| U3.5 | CMD-PASTE | — |
| U3.6 | CORE-A2 (TextNote), A4, A5, B4, B6; CMD-UPDTEXT, CMD-GRAPHIC, CMD-ASSET | D-38, Q-01 |
| U3.7 | CORE-A3, A6, A7, A2 (SheetTemplate); CMD-UPDSHEET, CMD-META, CMD-DUPSHEET, CMD-TEMPLATE | D-37, Q-02, Q-03 |
| U3.8 | CORE-D1 (cross-reference format) | — |
| U4.2 | CMD-INLINE | — |
| U4.3 | CMD-SPLITSEG, CMD-NODE | — |
| U4.4 | CMD-ROUTEVIA | — |
| U4.5 | CORE-C5, A2 (CavityAssignment); CMD-CAVITY | — |
| U4.6 | CORE-C1 (protection ids, migration), C6; CMD-PROT | — |
| U4.8 | CORE-B2, C2, C3, C4, D2 | D-30 |
| M9 | CORE-B7 | — |

ADRs 0016–0018 (D-33) are written before the first step that implements their items (0016 before U2.1,
0018 before U3.2, 0017 before U3.4). The U1.x rows in §3 below stay as the description of the work; their
**Step** is the one in this table.

**U2.A — shell skeleton (first visible step).** Replace the menu bar with a ribbon built from data (all
Schematic tabs of `schematic.md`; buttons whose *Step* is U2.5 run the existing M5 commands, the others are
shown disabled with "Available in Ux.y"); File button with the M5 file commands; left column = Project
pane over Properties; documents in the centre; Command + Messages at the bottom; status bar unchanged.
Labels en + vi in `.resx`. No behaviour change of any M5 feature (all App tests stay green). Gate: the
owner runs the app and compares it with `shell.html` / `schematic.html`; findings go into the next steps.

## 1. Why this order (no rework)

1. **Data before screens — revised by CR-01.** Each step now builds its own model changes first, inside
   the step, additive only within the open format v2 (§0). A step that needs to change a field another step
   already shipped writes a change request.
2. **Contracts before features.** The shell and the module contracts (U2) are finished and frozen before
   the first Schematic feature, so features plug into a stable host instead of reshaping it.
3. **Lower layers before the things that use them.** Canvas view and drawing style (U3.1) → symbols (U3.2)
   → selection (U3.3) → wires (U3.4, need symbols and drag) → editing (U3.5) → texts / graphics (U3.6) →
   pages and title blocks (U3.7, need texts and graphics) → cross-references (U3.8, need pages and zones) →
   navigation polish (U3.9) → dialogs, settings, checks (U3.10).
4. **Vertical slices.** A step owns *all* entry points of its items: ribbon buttons, context-menu entries,
   Properties fields, dialogs, settings, shortcuts, `.resx` strings (en + vi), tests and acceptance checks.
   The ribbon and menus are therefore never "completed later": each button is listed in exactly one step
   (column *Step* in the catalogues of `schematic.md` and `harness.md`).
5. **Gates.** A step starts only when its items are `Ready`, and ends only when the owner has run its
   acceptance checks. Then everything in it is `Done` and frozen ([README §2](README.md#2-rules-for-agents)).

## 2. Step template

Every step below has: **Goal** · **Depends on** · **Items** (with status) · **Deliverables** · **Tests** ·
**Not in this step** · **Gate** (done when). An agent working on a step:

1. reads the step, the listed item specs (MD) and the matching HTML mockup;
2. sets the items to `In progress`;
3. implements test-first for Core / Engine / Canvas logic, view-model tests for App;
4. builds with zero warnings, `dotnet format` clean, full test run green;
5. fills the step's section of [acceptance.md](acceptance.md) with screenshots of our own app;
6. asks the owner for the gate; on acceptance sets the items to `Done` and commits
   `feat(ui): … [Ux.y]` with DCO sign-off.

An item becomes `Ready` only when it meets the Definition of Ready in [README §3](README.md#3-item-statuses).
Known spec gaps that block `Ready` (from the documentation review in
[proposals/README.md](../proposals/README.md)):

| Gap | To write | Blocks |
|---|---|---|
| G1 | State transition tables for Select, Wire, Move, Place symbol and continue-off-sheet-wire ([doc-conventions §4.1](../doc-conventions.md)) in `items/selection-editing.md`, `items/wires.md`, `items/symbols-devices.md` | U3.2, U3.3, U3.4 |
| G2 | Catalogue of the existing `Dcad.Core` commands with pre/postconditions ([doc-conventions §4.2](../doc-conventions.md)) in [04-domain-model.md](../04-domain-model.md), next to the new CMD-* | U1.7 |
| G3 | Bundle diameter with protections (tape, conduit) in [06-harness-engine.md](../06-harness-engine.md) §6 | U4.4, U4.6 |
| G4 | Number entry per UI language (`,` / `.`) in Properties and dialogs, Core parsing stays invariant — SH-09 | U2 |
| G5 | Per-field spec of every CORE-* change: C# type, JSON name, serialized enum values, default, and the new `DocumentValidator` invariants (e.g. `SymbolMaps` pins exist on both sides, referenced assets exist, `Sheet.HarnessId` exists and is set only for Formboard) — in [04](../04-domain-model.md) §3/§5 and [05](../05-file-format.md) | U1.2–U1.6 (U0.3) |
| G6 | Numbers and rules left open in core-changes.md: algorithm of the deterministic protection ids (CORE-C1 migration), asset size limit and allowed SVG content / sanitizing (CORE-B6, agent-guide rule 15), JSON shape of `dcad.harness.formboard` (CORE-C4), column keys of `TableTemplates` (CORE-C3) | U1.4, U1.6, U4.8 |
| G7 | Full signatures of the CMD-* commands: `TagPolicy`, `DevicePolicy`, `ClipboardModel` are undefined; pre/postconditions and undo texts (with G2) | U1.7 |
| G8 | One placeholder grammar: TB-06 uses `{Project.Name}`, REP-06 / CORE-D1 use `{device.tag}` — fix case, namespaces, escaping (`{{`), formatting and unknown-variable behaviour once, in representations.md REP-06 | U1.3 |
| G9 | C# sketches of the Sdk contracts (CORE-E2, REP-11…REP-15) and the ribbon data schema (REP-12), so U2.1 implements rather than designs | U2.1 (U0.3) |
| G10 | Router numbers in WR-02 / WR-04: wire stub length leaving a pin, where the middle segment of a Z / U path goes and how it snaps to the grid, tie-breaks between equal paths, the exact "profile can no longer be kept" test of WR-04 | U3.4 |

## 3. Steps

### U0 — Decisions and ADRs (no code)

| Step | Goal | Items | Status | Gate |
|---|---|---|---|---|
| U0.1 | Confirm the Proposed decisions and answer the open questions | D-30…D-38, Q-01…Q-03 | Draft | All rows in decisions.md §1.3 and §2 are Frozen / answered |
| U0.2 | Write and accept the ADRs | ADR 0016 (CORE-E1, CORE-E2, REP-10…15), ADR 0017 (CORE-A*, C*, D*), ADR 0018 (CORE-B*) | Draft | Three ADRs `Accepted`; docs/README decision table updated |
| U0.3 | Freeze the U1 and U2 specs | core-changes.md, shell.md, representations.md §4–§5 | Draft | Every item of U1 and U2 is `Ready` |

### U1 — Core model, format v2, commands (no UI change)

**Depends on:** U0. **Not in this step:** any App view, ribbon or canvas change.

| Step | Goal | Items | Status |
|---|---|---|---|
| U1.1 | Entity identity | CORE-E1 (EntityRef v2, DRC subject format, Engine and DRC panel use it; App `SelectionSet` becomes a set of `EntityRef`, behaviour unchanged) | Draft |
| U1.2 | Drawing fields | CORE-A1, A2, A3, A5, A7, C1, C2, C5, C6, D1 + `DocumentValidator` rules (Formboard sheet needs harness; protection ids unique) | Draft |
| U1.3 | Templates and title-block model | CORE-A6; built-in templates (TB-01 data, TB-05 layouts); variable resolver in `Dcad.Canvas` (TB-06, pure) | Draft |
| U1.4 | Graphics, styles, assets | CORE-A4, B4, B6; asset store in `Dcad.IO` with the 05 §3 read rules | Draft |
| U1.5 | Symbol library and part representations | CORE-B1, B2, B3, B5, B7; symbol library loader; embedding of used symbols (ADR 0012) | Draft |
| U1.6 | Format v2 | schemas v2, reader / writer, migrator v1 → v2, `CurrentFormatVersion = 2`, golden files regenerated **once**, docs 04 / 05 updated (core-changes §5) | Draft |
| U1.7 | Commands | CMD-MOVEITEMS, UPDTEXT, UPDSHEET, ROUTING, CHGPART, SYMVAR, META, PASTE, DUPSHEET, GRAPHIC, ASSET, TEMPLATE, SPLITSEG, NODE, PROT, CAVITY, ROUTEVIA (CMD-INLINE stays in U4.2) | Draft |

**Tests:** model and command tests first; migration tests (v1 sample → v2 equals expected); IO round-trip;
architecture tests unchanged and green. **Gate:** all Core / IO / Engine tests green; the M5 app still works
unchanged on v2 files (headlamp scenario test passes); owner confirms. **Freezes:** the v2 format.

### U2 — Module contracts and the shell

**Depends on:** U1. **Mockup:** [shell/shell.html](shell/shell.html). **Spec:** [shell/shell.md](shell/shell.md),
[representations.md §5](representations.md#5-module-contracts).

| Step | Goal | Items | Status |
|---|---|---|---|
| U2.0 | Gate in: shell items `Ready` | — | Draft |
| U2.1 | Sdk contracts + architecture tests | CORE-E2, REP-10…REP-15 | Draft |
| U2.2 | Ribbon control | SH-05, SH-06, SH-07, SH-03 (ribbon from data, contextual tabs, backstage, Quick Access, KeyTips, collapse, overflow) | Draft |
| U2.3 | Shell regions | SH-01, SH-02, SH-04, SH-08, SH-09, SH-10, SH-11, SH-12, SH-13, SH-18, SH-22, SH-23, SH-27, SH-29 (replaces the M5 dock layout) | Draft |
| U2.4 | Commands and feedback | SH-14, SH-15, SH-16, SH-17, SH-25, SH-28 | Draft |
| U2.5 | Schematic module with M5 parity | REP-16; Schematic built-in module on the contracts; the M5 features re-hosted with **no behaviour change**; ribbon buttons whose *Step* is U2.5 in [schematic.md](schematic/schematic.md); SH-19, SH-20, SH-21, SH-24, SH-26 | Draft |

**Not in this step:** new Schematic behaviour (routing, symbols, pages…). **Tests:** ribbon-from-data tests
(every button resolves to a registered command, every label has en + vi), layout factory tests, command
scope tests, existing view-model tests green, `SamplePluginTests` extended with a workspace + ribbon group.
**Gate:** the app matches `shell.html` (owner compares screenshots side by side, light and dark, 1920 and
1366 widths); the headlamp scenario runs through the new shell. **Freezes:** shell layout and contracts.

### U3 — Schematic workspace

**Mockup:** [schematic/schematic.html](schematic/schematic.html). **Spec:** [schematic/schematic.md](schematic/schematic.md)
and the item files in [schematic/items/](schematic/items/). Each step also delivers the ribbon buttons,
context-menu entries and Properties fields whose *Step* column names it.

| Step | Goal | Items | Status |
|---|---|---|---|
| U3.1 | Drawing style and canvas view | VS-01…VS-10; CV-01…CV-11, CV-13, CV-14; TB-14 | Draft |
| U3.2 | Symbols, symbol texts, placing | SY-01…SY-22 (SY-06…SY-11 = the IEC symbol set, ~25 symbols); REP-01…REP-07 for `schematic`; SC-NAV-03 (Parts tab); SC-PROP-02; SC-TOOL-02 | Draft |
| U3.3 | Selection and move | SE-01…SE-06; SC-PROP-09 (multi-selection header only) | Draft |
| U3.4 | Wires | WR-01…WR-04, WR-06…WR-20, WR-23; SC-PROP-03, SC-PROP-04, SC-PROP-05; SC-TOOL-01 | Draft |
| U3.5 | Editing productivity | SE-07…SE-14, SE-16…SE-20 | Draft |
| U3.6 | Texts, labels, graphics | TX-01…TX-07, TX-09, TX-10; SC-PROP-06, SC-PROP-07, SC-PROP-08; SC-TOOL-03 | Draft |
| U3.7 | Pages, templates, title block, project | PG-01…PG-10, PG-13…PG-18; TB-01…TB-10, TB-12, TB-13; PR-01…PR-08; SC-NAV-01 (Project tab); SC-PROP-01 | Draft |
| U3.8 | Cross-references and navigation | XR-01…XR-08 | Draft |
| U3.9 | Design tab and Properties polish | SC-NAV-02 (Devices / Signals, grouping, filters, status), SC-NAV-04; SH-09 live preview (PN-11) | Draft |
| U3.10 | Dialogs, settings, checks | DL-01…DL-08; ST-01…ST-08; Check tab items (SR-CHECK-02…06) | Draft |
| U3.11 | Acceptance scenario and sign-off | acceptance.md §U3 final scenario | Draft |

**Deferred (not v1 M5b):** WR-05, WR-21, WR-22, WR-24 (not supported), SE-15 (dropped), PG-11, PG-12, TB-11,
CV-12, TX-08, SH-30, ST-08 rebinding. **Gate per step:** its acceptance rows are ✅; **U3.11 gate** = M5b done.

### U4 — Harness workspace (M7 / M7b user interface)

**Mockup:** [harness/harness.html](harness/harness.html), [harness/formboard.html](harness/formboard.html).
**Spec:** [harness/harness.md](harness/harness.md). Engine tasks of M7 (routing, bundle diameter, DRC rules,
reports) are done inside the step that first shows their result. The rows below name the main items;
the *Step* column of every ribbon / context / Properties entry in [harness.md](harness/harness.md) (generated
from `harness.data.js`) is authoritative.

| Step | Goal | Items | M7 tasks | Status |
|---|---|---|---|---|
| U4.1 | Harness module skeleton | HC-DOC-01…05, HC-NAV-01, HC-NAV-02 (Objects), HC-NAV-04 (Parts), HC-PROP-01, Active-harness selector | — | Draft |
| U4.2 | Set up harnesses | HR-WF-01…03, HR-HOME-06…08, HC-DOC-04 (Assignment), HC-CTX-08 | M7-T1, T2, T9 | Draft |
| U4.3 | Topology editor | HR-WF-05, HR-TOPO-01…12, 16, 17, HR-SEG-01…03, HR-NODE-01, 03…05, HC-PROP-02, HC-PROP-03, HC-PROP-07, HC-TOOL-01, HC-CTX-01…03 | M7-T3, T11 | Draft |
| U4.4 | Routing, lengths, bundle diameter | HR-WIRES-*, HR-WF-06, HC-CALC-01, HC-PROP-05 | M7-T4, T5 | Draft |
| U4.5 | Connector parts and connector table | HR-COMP-01…04, HR-WF-04, HR-CONN-*, HC-DOC-03, HC-PROP-04, HC-CTX-04, HC-CTX-07 | M7-T14 | Draft |
| U4.6 | Protections and fixings | HR-COMP-05…09, HR-WF-07, HC-PROP-06, HC-CTX-06 | — | Draft |
| U4.7 | Harness check | HR-CHECK-*, HR-WF-08 | M7-T6 | Draft |
| U4.8 | Formboard drawing | FB-01…FB-12, HR-FB-*, HR-WF-09, HR-TABLE-* | M7-T8, M7b-T1…T3 | Draft |
| U4.9 | Outputs and shop documents | HR-OUT-*, HR-WF-10 | M7-T7, M7b-T4, T5 | Draft |
| U4.10 | Cross-probing and comparison | HC-VIEW-01 (colour by harness), HC-VIEW-02 (split with schematic), HC-NAV-03 (Changes), HR-TOPO-13…15 (split / merge / inline) | M7-T10, T12, T13 | Draft |
| U4.11 | Acceptance scenario | acceptance.md §U4 | exit M7 + M7b | Draft |

### U5 — Layout (panel) workspace (M13)

| Step | Goal | Status |
|---|---|---|
| U5.0 | Design `docs/ui/layout/layout.html` + `layout.md` with the same structure as Harness; add steps U5.1… here | Not started |

## 4. Step status board

| Step | Status | Accepted on | Notes |
|---|---|---|---|
| U0 | Replaced by just-in-time confirmations (CR-01, §0) | | |
| U2.A | Built 2026-10-24, owner review: style too plain → U2.B | | |
| U2.B | Built 2026-10-24 (+ contextual tabs SH-06 and the running tool pressed on the ribbon), waiting for the owner's side-by-side check with shell.html. Owner note: click-select, drag-move and shortcuts are expected in U3.3 (SE-01…SE-06), drag-from-pin wiring in U3.4 (WR-07) | | |
| U2.4 (part) | Built 2026-10-24: SH-14 on-canvas command input, SH-15 command palette; reviewed with /code-review (9 findings fixed). rest (SH-17 Help sheets and global keys F9, Ctrl+E, Ctrl+8, Ctrl+,; SH-25 command scopes; SH-28 canvas context menu) built 2026-10-24, reviewed with /code-review (8 + 1 findings fixed). U2.4 complete | | |
| U2.2 (part) | Built 2026-10-24: SH-07 File backstage (Info, New, Recent pages; Open, Save, Save as, Settings, Exit; later items disabled), SH-05 KeyTips (Alt, tab letter, item letter; F = File), Theme / Language combos (SH-VIEW-08/09); plugin views open from the palette; reviewed with /code-review (7 findings fixed) | | |
| U2.1 | Built 2026-10-24: Sdk module contracts (`Dcad.Sdk.Ui.ModuleContributions`, `RibbonContribution`), `IPluginRegistry` lists + id / reference checks, `RibbonValidation`, `ICommandContribution.Scope`, architecture rule for `Dcad.Modules.*`; ADR 0016 Accepted by the owner 2026-10-24 (D-36, with: contracts grow only with a consumer; U2.5 in slices). G9 closed by the code. Reviewed with /code-review (6 findings fixed); left for U2.5, when the built-in workspaces register: check a command's Scope against the workspaces, scope-aware `RibbonValidation`, merge `IViewContribution` into `IDocumentKind`, duplicate KeyTips / unknown ContextKinds | | |
| U2.5 (slice a) | Built 2026-10-24: `Dcad.Modules.Schematic` (own en / vi strings) registers the `schematic` workspace through the Sdk; the title-bar selector lists registered workspaces; command scope = workspace id; Help names scopes by workspace title. Reviewed with /code-review (3 fixed). For the SH-04 switch: make the active workspace observable and derived from the registry (not `CommandRegistry`'s default), drop the Harness / Layout placeholders once those modules register. The switch itself (review ARCH-01: `SwitchWorkspace`, ribbon and navigation tabs per workspace from `IWorkspaceContribution`) is built with U4.1, when a second workspace exists to prove it | | |
| U2.5 (slice b) | **b3 is split** (each green + reviewed + committed): **b3a** commands - `ICommandSession` in the Sdk (`Start(arguments)` / `HandleInput`), `ICommandContribution.CreateSession` (default: `Prompt` + `Execute`, now optional members), `IUiHost.ActiveCommand` / `ActiveCommandChanged` / `Ask`, one fault barrier around every command step (review STAB-02), a closed tab stops the shell's shown / hidden tracking (review STAB-01); **b3b** active document (`IUiHost.ActiveDocument` + changed event; the shell's `ActiveSheet` no longer sticks on a sheet behind a table tab, review ARCH-02), closing a tab and its title from the module, the drawing modes (grid / snap / ortho) read by the module; **b3c** selection with symbols and sheet (review ARCH-03, `EntityRef` shape), context-menu entries from the document kind, `Reveal` (DRC / project tree), `RunCommand`, dialogs on the main window; **b3d** the sheet editor, `SheetView`, `CadCommands` and `Schematic/` helpers move into the module, `MainWindowViewModel` loses its sheet code, the catch-up-when-shown logic folds into one helper. **b3d is split**: **b3d1** the page's code moves (helpers, `DeviceTagSuggester`, `SheetEditorViewModel` over `IUiSelection`); **b3d2** the page becomes the module's document kind `schematic.page` with `SheetView` and its own context menu, the shell's sheet code (pending wire, NEWSHEET, next / previous page, reveal, place device), `CadCommands` as module commands, `RunCommand`, dialogs on the main window, the catch-up-when-shown helper. **b3d2b built 2026-11-01**: the page is the module's document kind `schematic.page` (`PageDocumentKind`: titles from `ListDocuments`, "Page 2/5" from `StatusText`, `Reveal`; opens its first page with the project) and the App's view `dcad.sheet` is gone; `SchematicPages` (one per host, `IHostAttachable`) owns the open pages' editors (created on activation, disposed on `DocumentClosed`), the pending off-sheet wire, NEWSHEET / NEXTPAGE / PREVPAGE, reveal, place-device and the pin picker (`PinPickerDialog` through `ShowDialogAsync`); `PageCommands` are the drawing commands; `SheetView` builds its own context menu (`PageContextMenu`, items run through `RunCommand`; new global PROPERTIES command; `IUiHost.LastCommand` for "Repeat"); the editor no longer implements `IDocumentTitle`. The shell keeps generic rules only: per-item kinds open their first document with a project, Ctrl+PgDn / PgUp step through the active per-item kind's documents (no command, so a waiting one stays), reveal asks the kinds. `ISchematicHost` became `IShellCommands` (NEWDEVICE, DRC, PROPERTIES). Reviewed with /code-review (8 found, 6 fixed: a pending wire no longer carries into the next project - `SchematicPages` follows the open store itself; pin picker errors are reported; untitled pages are titled in the UI language; from a table the page keys open page 1). Left: the module's `StepSession` repeats the App's `PromptSession` - a shared Sdk session when a second module needs it. **b3d2a built 2026-10-31**: `IUiHost.RunCommand`, `ShowDialogAsync` (App `IDialogService`, faked in tests), `DocumentClosed` (also for a tab whose content was never created), `IDocumentKind.StatusText`; open per-item tabs are titled from `ListDocuments` and re-titled on every document change (no content needed); NEXTPAGE / PREVPAGE typed commands (docs/07 section 4) behind Ctrl+PgDn / PgUp and the ribbon (while a command waits, the keys only change page and leave it waiting); `ListDocuments` / `StatusText` behind a fault barrier; a project change closes every per-item tab. Reviewed with /code-review (8 found, 6 fixed). Left for b3d2b: the page editor drops `IDocumentTitle` once the page is a document kind (one title source); `RunCommand` called inside another command's step replaces it - decide queue or reject with the command moves. **b3d1 built 2026-10-31**: `Dcad.Modules.Schematic.Pages` (`SheetEditorViewModel`, `WireDefaults`, `CrossReferenceCache`, `GroundPlacement`, `InsertSpliceTool`) and `Devices.DeviceTagSuggester`; the editor publishes and mirrors through `IUiSelection` (the shell hands it the host's); the shell still opens page tabs (b3d2). **b3c built 2026-10-31**: `IUiSelection.SelectEntities(SelectionTarget, origin)` (devices, wires, symbols, page; the typed sets CORE-E1 keeps, so `EntityRef` can be added to it later without breaking callers; ids the project lacks are dropped; review EXT-01 / ARCH-03), `IUiHost.RevealSelection()`; the DRC panel works through `IUiHost` alone; the shell's tab / reveal callbacks to `UiHost` are one `IShellViews`. Reviewed with /code-review (9 found, all fixed: a selected symbol brings its device, a page-only selection opens the page, the named page wins the reveal, the generic reveal has its own message). Changed from the plan: the canvas context menu needs no contract (from b3d the page view is the module's and builds its own menu); `RunCommand` and dialogs on the main window move to b3d, where their consumers (that menu, the pin picker) arrive. **Review follow-up 2026-10-31** (u2.5 review, second round): the quick tool strip and the status bar's drawing aids follow the active document's kind (`IDocumentKind.ToolStrip` / `StatusFields`; the App's page keeps its list until b3d; a table hides the strip, SH-11), items take the icon and label of the ribbon item running the same command; the validator benchmark warms up before measuring (~7 ms per command at 3 000 devices, D9 updated) - incremental validation and pooled Skia paints were judged not needed now; `SelectSymbols` stays in b3c, the workspace switch in U4.1. **b3b built 2026-10-31**: `IUiHost.ActiveDocument` / `ActiveDocumentChanged` (`DocumentRef`), `CloseView`, `DrawingModes` / `DrawingModesChanged`, `IDocumentTitle` (Sdk); the shell records a tab before activating it, its `ActiveSheet` follows the active document (ARCH-02 fixed), a deleted sheet closes its tab through `CloseView`, sheet tab titles follow `IDocumentTitle` (a background tab too), the editors get the drawing modes through the host; every host event is raised per handler behind a fault barrier, while the shell updates its own state directly (a shell bug stays loud); a tab title follows a data context set later too. Reviewed with /code-review (9 found, 8 fixed; the failure message names the event, not yet the plugin - plugin ids reach the host with the plugin host, M9). Left for b3d: a tab title for a document kind's per-item tab before its content exists comes from `IDocumentKind.ListDocuments`. **b3a built 2026-10-31**: the App's own sessions (`PromptSession`, `ActionCommandSession`) are Sdk sessions; the sheet editor's messages and second-wire question go through `IUiHost`; `SheetView` reads the waiting command from `IUiHost`; a question asked from inside a command step waits for its answer. Reviewed with /code-review (6 fixed). Left: a host event handler that throws (`StoreChanged`, `Selection.Changed`, `ActiveCommandChanged`) is not yet behind a barrier - one guarded raise for every host event in b3b, with `ActiveDocumentChanged`; starting another command while a question waits (WIRE's second-wire prompt) drops the question without telling the asker - decide in b3d, where the pending wire moves. **b2 built 2026-10-29**: one shown / hidden signal for every document tab (`IVisibilityAware`, counted per view model by the dock factory; SheetView / WireListView no longer track it); `IUiSelection.ChangeOrigin` + `SelectEntities(..., origin)`; `IDocumentKind.OpenOnStart`; the Devices table is the module's document kind `schematic.devices` (one view model per tab, deferred while hidden, re-mirrors the selection when shown). Reviewed with /code-review (5 fixed). Left: the five device column strings exist in the module and in the App (Properties) until Properties moves; the catch-up-when-shown logic is in three view models - fold into one helper in b3. **b1 built 2026-10-29**: the Wires table is the module's document kind `schematic.wires` (view + view model in the module, one per tab, disposed on close); views and document kinds open the same way; a view id may not equal a document kind id; module / plugin tab content behind a fault barrier. Reviewed with /code-review (5 + 3 fixed; the View-menu workspace filter waits for the SH-04 switch). Plan: Document kinds move into `Dcad.Modules.Schematic` with their views and view models (the module may reference Avalonia, ADR 0016); `IViewContribution` merges into `IDocumentKind`. Sub-slices, smallest dependency first, each green + reviewed + committed: **b1** Wires table (needs only `IUiHost.Store`); **b2** Devices table (adds to `IUiSelection`: publish with an origin, as `SelectionModel` does); **b3** schematic page + `Schematic/` helpers (adds to `IUiHost`: the running command name, ask/answer prompts, context-menu entries). b3 also adds to `IUiSelection` selecting symbols on a sheet (review STAB/ARCH-02), in the shape U3.3's `EntityRef` (CORE-E1) will keep. b2 first replaces the per-view attach / detach tracking (SheetView, WireListView) with one shown / hidden signal the shell gives every document tab, then gives the Devices table the same hidden-tab deferral (review PERF-01). Open: a tab closed inside a floating window may skip `DockableClosed` and keep its recycled control - check with Dock before U3. The App keeps only shell services | | |
| U2.5 (slice c) | Built 2026-11-01: the ribbon is built from `IRibbonContribution`s (REP-12) - the Schematic module's tabs (`Ribbon/SchematicRibbon`: the generated `SchematicRibbonLayout` + item → typed command / state bindings) and the shell's own `ShellRibbon` (View groups added to the workspace's View tab, Help tab for every workspace); `gen-app-ribbon.mjs` writes both layouts and both label tables, the App's `RibbonCatalog` is gone. Contract growth: `RibbonItemSpec` command optional + `Shortcut`, `State` (the host's toggles "grid" / "snap" / "ortho"), `Value`, `AvailableIn`; `RibbonTabSpec.CaptionKey`, `MapItems`; `IRibbonContribution.Label(key, culture)` (labels come from their own contribution); `RibbonValidation` checks a command against its tab's workspace, states, duplicate KeyTips and labels per contribution in en and vi, run at start-up with errors reported on the command line (not fatal); an item's own KeyTip is kept. `ICommandContribution.IsTransparent`: NEXTPAGE / PREVPAGE from a button leave a waiting command waiting (the ribbon's page buttons are now the typed commands). New typed commands DEVICES / WIRES (the Tables group). Changed: ribbon items running NEWDEVICE / NEWSHEET are no longer disabled without a project (the command says so, like WIRE). Reviewed with /code-review (10 found, 8 fixed: a contribution's label has no fallback to English, so a missing Vietnamese label is reported - `RibbonLabels.Find` for .resx labels, the screen still falls back; label lookups behind a fault barrier in the validator too; a transparent command no longer flickers `ActiveCommandChanged`; shell bindings to unknown ids throw; KeyTip shape checked). Left: `RibbonItemSpec.VisibleWhen` is not read yet (no consumer; also the way to grey out NEWDEVICE / NEWSHEET without a project); tab and group ids are unique across workspaces and group additions match a tab by id only - decide per-workspace ids (or additions naming a workspace) with U4.1, when the Harness module brings its own View tab | | |
| U2.5 (review follow-up 2) | Built 2026-11-01 (post-modularization review): OFFSHEET + L commits the picked pin only onto a page still open in the same project (`SchematicPages.PickPinAsync(target)`, review STAB-03); `IUiHost.ShowDialogAsync` never throws into the caller - a dialog that cannot be shown is reported and ends like a cancelled one (STAB-04); the Project tab rebuilds a list only when an item is added, removed or a shown field changed (PERF-03). Judged not needed: deferring the selection mirror on hidden pages (PERF-04, microseconds per page; every reader of the selection would have to sync first) and `ICommandSession.Cancel` (EXT-06, no session holds a preview yet - add with the first one that does). EXT-05 is slice d, EXT-02 U4.1. Reviewed with /code-review (5 found, 3 fixed + a Project tab test). Round 3 (2026-11-01): the Sdk now says a tab's data context is never disposed for it - a view given its own view model disposes it (STAB-05; auto-disposing it would dispose the page editor the module owns); PERF-04 and EXT-06 came back unchanged and stay judged not needed for the reasons above; EXT-02 is U4.1, incremental validation (PERF-01) waits for a measured need (D9) | | |
| U2.5 (slice d) | Built 2026-11-01: the left column's navigation tabs come from `INavigationTabContribution`s (REP-14, review EXT-05): the active workspace's tabs in its `NavigationTabs` order, then the other tabs of that workspace (a plugin cannot add to a module's list) or of every workspace by `Order`, then the placeholders of later steps (Design U3.9, Parts U3.2) and plugin panels; content is created when first shown, behind the contribution fault barrier. The Project tab is the Schematic module's (`Navigation.ProjectTab` = `schematic.project`; `ProjectTabViewModel` over `IUiHost` - store, selection, pages - and `ProjectTabView`, strings in the module); the shell no longer opens or places for it (left: the Properties panel still takes the module's `WireDefaults` from `SchematicPages`, until the Properties sections become contributions). No contract change Reviewed with /code-review (8 found, 6 fixed: a tab of the active workspace it does not list still shows; the default open / place path is tested). Left: navigation tab content subscribes to the host for the shell's life (built once today) - release it when U4.1 rebuilds the column on a workspace switch; the module's command feedback ("PLACEDEVICE: open a sheet first.", ROTATE / MIRROR / DELETE / NEWSHEET) is still English - localize them together | | |
| U2.5 (slice e1) | Built 2026-11-01: the Welcome page (SH-19) is the shell's own document tab (`WelcomeViewModel` / `WelcomeView`): New project, Open project, the recent projects by folder name (click to open, a folder that cannot be read drops out of the list) and the user guide link, shown disabled until a guide is published (D7, SH-HELP-01 is U2.4). Shown at start in front of the tables that open on start, closed when a project opens, shown again when it closes; Help ▸ Welcome page (new item SH-HELP-05 in shell.data.js / shell.md, generated) reopens it. While it is in front there is no active document. Also fixed: tab content that is not a control - a plugin's view model, or the error placeholder of content that failed to build - made Dock throw while laying the tab out (the fault barrier itself broke the shell); it is now shown through the app's data templates (moved to `App.axaml`, so a floated tab finds them too), and a view model given this way is told it is shown and gives the tab title as a view's data context would. Reviewed with /code-review (5 found, 4 fixed; a tab closed in a floating window without `DockableClosed` stays the open question noted under slice b). Next: e2 dialogs and settings (SH-20, SH-21), e3 plugin placement and the view / document-kind merge (SH-26), SH-24 with the workspace switch (U4.1, one workspace today) | | |
| U2.5 (slice e2a) | Built 2026-11-01: the Settings dialog (SH-21) lists the registered pages on the left and shows the selected one beside them (created when first shown, again after a reset; `IDisposable` content disposed when replaced or when the dialog closes); *Reset this page* / *Reset all* through the new optional `ISettingsPage.CanReset` / `Reset` (the General page resets the autosave interval and undo limit); pages save at once, so the dialog has only Close. A page whose content, title, `CanReset` or reset throws is reported and never breaks the dialog; one failing reset does not stop *Reset all*. `AppSettingsStore.Load` tolerates missing, unknown, null, wrongly typed, duplicate and out-of-range keys - only the bad key takes its default (before, one bad value reset every setting, recent projects included). Reviewed with /code-review (8 found, 6 fixed: a duplicate key or a huge autosave interval no longer crashes the start; left: one shared fault-barrier helper for the shell, a reset-specific message when `CanReset` throws). Next: e2b dialog conventions (SH-20) | | |
| U2.5 (slice e2b) | Built 2026-11-01: dialog conventions (SH-20). A resizable dialog (New Device, Settings, the Pin picker and any module / plugin dialog through `IUiHost.ShowDialogAsync`) reopens at the size and position it was closed with (`Services.DialogPlacement`, `AppSettings.Dialogs` per dialog type; saved only in the normal window state, never blocking the close on a write error; a position no screen shows any more opens centred); a message box sized to its text keeps opening centred. The Settings dialog is shown through the shell's dialog service like every other. New Device checks a taken tag and the pin count while typing, shows the problem inline and keeps Create disabled until it is fixed. Audited, already in place: Enter = OK / Esc = Cancel on every dialog, one undo step per OK (New Device = one `AddDevice`, the Pin picker = one `Transaction`), localized strings; no dialog needs Apply (Settings saves at once). Reviewed with /code-review (7 found, 6 fixed) | | |
| U2.5 (slice e3) | Built 2026-11-01: one contract for document tabs - `IViewContribution` and `IPluginRegistry.Views` are gone, merged into `IDocumentKind` as ADR 0016 planned (no built-in used views any more; `Icon`, `ToolStrip`, `StatusFields` and `ListDocuments` got defaults so a plain plugin document stays small). A plugin's own document is a kind of every workspace (`Workspace = "*"`), which no workspace lists; a kind of a named workspace must still be listed by it. SH-26 covered by `SamplePluginTests`: Left / Right panels are left-column tabs, Bottom panels Output tabs after the built-in ones, a plugin's ribbon group appears in its declared tab after the built-in groups, plugin documents open as documents. Reviewed with /code-review (8 found, 6 fixed: Ctrl+PgDn from a plugin's per-item document that lists nothing opens page 1 again; a workspace may not list a `"*"` kind). Left: the shell's `DocumentType` copy of `IDocumentKind` could hold the kind itself; a kind's `Icon` is not shown yet (tabs and View menu have no icons). | | |
| U2.5 (gate prep) | 2026-11-01: `ShellScreenshotTests` renders the real main window with Skia (App tests now run headless with Skia drawing) at 1920 × 1080 and 1366 × 768, light and dark, Welcome page and headlamp sample; `DCAD_UI_SCREENSHOTS=1` writes them to docs/ui/shots/U2/ for acceptance.md. Fixed on the way: the title bar showed "dcad —" with no document in front. Found before asking for the gate: 7 of the 37 ribbon items whose step is U2.5 are not bound yet - Ground point (SR-INS-07, `GND`), Pick target pin (SR-WIRE-03), the wire-default combos CSA / Colour / Number (SR-WIRE-04…06), Rename tag (SR-DEV-02), Pins shown (SR-SYM-06): slice f. Also seen in the screenshots, for later steps: a page opens unfitted at 1366 (CV, U3.1). | | |
| U2.5 (slice f1) | Built 2026-11-01: the U2.5 ribbon items that ran nothing run existing M5 behaviour through new typed commands (docs/07 section 4): Ground point = `GROUND` / `GND` (asks which ground point, default the first by tag, then places it - GroundPlacement adds a pin for another symbol), Pick target pin = `PICKPIN` (OFFSHEET's [L]ist for the wire being drawn), Rename tag = `RENAMETAG` (the one selected device, `RenameDeviceTag`), Pins shown = `PINS` (the one selected symbol, `SetSymbolPins`, `*` = all). The page's tool strip shows the SC-TOOL quick tools that exist (Select, Wire, Place device, Splice, Off-sheet, Ground point, Label, Text, Fit); the context menu has the SC-CTX-01 / -02 entries whose commands exist (Place device, New device, Text; Move, Pins shown). A test guards that every U2.5 ribbon item is bound except the wire-default combos (slice f2). Screenshots now go to docs/ui/shots/U2/ as acceptance.md says. Reviewed with /code-review (8 found, 6 fixed: GROUND arms the page active when answered; PINS drops repeated pins). Left: the context menu's `ND` alias is copied from the App; the module's command prompts and messages are still English (one localization pass, noted under slice d); PLACEDEVICE / LABEL / TEXT / ZOOM still act on the page that asked if the page changes while they wait. | | |
| U2.5 (slice f2) | Built 2026-11-01: the Wiring tab's wire-default combos (SR-WIRE-04…06). Sdk: `IRibbonContribution.Choices(itemId, host)` returns an `IRibbonChoices` (current text, options, `Choose`, `Changed`) for a combo the contribution owns; the shell calls it behind its fault barrier (`RibbonAction.Source`). The module's `WireDefaults` raises `Changed` (so a Properties edit shows in the ribbon) and keeps a typed next number, used once a wire with it is added (not when a drawn wire is refused). CSA offers the usual sizes, Colour the project's colour table, both also applied to the selected wires as one undo step; Number shows auto or the typed number; "Type…" runs the new typed commands `WIRECOLOR` (code or BASE/STRIPE, checked against the colour table) and `WIRENUMBER` (a number not used yet, or A). Every U2.5 ribbon item now does something (guarded by a test). Reviewed with /code-review (7 found, 5 fixed: a typed number survives a splice, is dropped with its project, and is cleared once a wire takes it - deleting that wire does not bring it back; combo options are rebuilt only when they change). Left: CSA / colour set the default even when applying them to the selected wires is refused; Properties accepts any colour text while WIRECOLOR checks the colour table - one rule when Properties moves to the module. | | |
| U2 gate (slice g plan) | 2026-11-01, at the owner's gate run: SH-01, SH-02 (snap layouts dropped, CR-03), SH-05, SH-06, SH-07, SH-19 accepted. Checking the rest against the code showed parts of U2.3 / U2.4 that were never built. The owner left the choice to the agent ("làm theo kế hoạch mà bạn đánh giá là tốt nhất cho app"): built before the gate - **g1** keys and window (Ctrl+1/2/3, Ctrl+Tab, Ctrl+F4, F11, focus mode, Reset layout, layout kept across restarts: g1a / g1b), **g2** left column slide-in and pin (SH-08), **g3** status bar coordinates and DRC badge, Output opening on DRC and pin (SH-12, SH-13), **g4** History tab (SH-29); proposed ⏭ with the step that gives them content - Properties Tool tab (U3.2 / U3.4, tool options), Display tab (U3.1), Quick Access customization (U3.10), the user guide (D7). The document tab context menu (Close, Close others, Close all) is Dock's own. | | |
| U2 gate (slice g1a) | Built 2026-11-01: Ctrl+1/2/3 select the left column's tabs, Ctrl+Tab / Ctrl+Shift+Tab cycle the document tabs (not while the backstage, palette or Help covers them), Ctrl+F4 closes the front one; View ▸ Quick tools hides the tool strip, Focus mode (Ctrl+Shift+F) collapses the ribbon and hides the left column and Output and restores them (focus mode itself is never saved), Full screen (F11) follows the window both ways, Reset layout restores SH-01's regions (one settings write). Reviewed with /code-review (8 found, 5 fixed). Left: Quick tools is saved with the rest of the layout in g1b; window shortcuts still act while a text field is being edited (SH-17 asks otherwise - one check for every shortcut). | | |
| U2 gate (slice g1b) | Built 2026-11-02: the layout survives a restart (SH-18): window bounds and maximized state, ribbon collapsed, Quick tools, left column width (drag its right edge, 200-600 px), tabs / Properties split (null = the workspace's default), selected left-column tab, and per recent project the open document tabs in order with the one in front (`AppSettings.ProjectTabs`; a tab whose item is gone is skipped, tabs not in the saved set close). A settings file that cannot be written never breaks a project opening or a click (`AppSettingsStore.TryUpdate`). Reviewed with /code-review (10 found, 10 fixed). Left: bounds tracking and floated tabs are not exercised by tests - check by hand; the splitter moved by keyboard is not saved; view per page (CV-14) is U3.1. | | |
| U2 gate (slice g2) | Built 2026-11-02: SH-08 slide-in: an icon of the collapsed strip shows the column over the drawing (no document resized, a moment's state, never saved); clicking the drawing or Ctrl+B sends it away, its pin docks it. Ctrl+1/2/3 and Ctrl+E dock it. No slide animation (it appears at once). Reviewed with /code-review (8 found, 6 fixed: focus returns to the canvas, a pin made in focus mode lasts, the toast and command prompt stay above the column). Decided by the owner 2026-11-02: the dismissing click does only that, the drawing never sees it. Left: a click in a floated document does not dismiss the column. | | |
| U2 gate (slice g3) | Built 2026-11-02: status bar (SH-13): cursor `X 125.0 Y 80.5 mm` from the page under the pointer (`IUiHost.SetCursorStatus`), the DRC field always shown (grey `DRC`, orange `⚠ DRC 3`, striped when stale, click = DRC tab for good). Output (SH-12): pin kept across restarts; a panel that opened by itself (DRC, an error) collapses at the next drawing click unless pinned, one the user opened stays - the spec's "pin keeps it open" read this way. A drawing click means the canvas: a document tab or a table neither loses its click to the slid-out column nor collapses Output. Reviewed with /code-review (10 found, 10 fixed: among them the orange never showing, a lost release eating the next one, the ribbon toggle not following the panel). | | |
| U2 gate (slice g4) | Built 2026-11-02: SH-29 History tab in the Properties panel: steps newest on top, undone ones dimmed above the current one, a "Start of history" row at the bottom. A click runs `UNDO n` / `REDO n` (typed form too; the same route as the Undo button, so a running command ends), and `DocumentStore.Undo(n)` / `Redo(n)` raise one change. Step descriptions come from Core in English (with the module messages' localization pass). The tab does not stay across restarts. | | |
| U2 gate (slice g5) | Built 2026-11-02: the rest of SH-12, found missing while checking the sheet. Output lines have time, source (the running command, else the app) and severity colour (`IUiHost.Report(message, severity)`); an error opens the panel. What a message names becomes a link, whoever wrote it (`OutputEntityLinks`: a device's tag, alone or leading a pin, and a number after "wire"; a pin link selects its device, there is no pin selection): click = select + zoom, like a DRC issue. The Command history tab lists every command run, typed or from a button; read-only. Autosave writes no line yet, except when it fails; a project that cannot be opened reports here too. Reviewed with /code-review. | | |
| U2.5 (gate) … U5.0 | Not started | | |
