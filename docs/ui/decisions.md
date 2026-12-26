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

### 1.4 Library, symbol-first and outputs (Confirmed 2026-11-10 with CR-08; the owner left the choices to the agent: "làm theo hướng bạn cho là tốt nhất". A change needs a CR)

| ID | Decision | Step | Where |
|---|---|---|---|
| D-40 | Library sources are an ordered list of folders in the app settings; the first start creates the writable *My library* in `<Documents>/dcad/Library`; a source added later goes first. | S3 | ADR 0019, LB-01 |
| D-41 | Library search is in memory (budget: 10 000 parts filtered in under 50 ms); the SQLite index of ADR 0011 is added only when a measured library misses the budget. | S3 | LB-05 |
| D-42 | The Library Manager, the part editor and the symbol editor are documents of a new built-in module `Dcad.Modules.Library` (workspace `*`); their tools are a toolbar inside the document, not ribbon tabs. | S3 | ADR 0019 |
| D-43 | Symbol-first parts come from **template parts** in the library (`Part.Template`), with a derived part per value (`generic/fuse-blade_20`); `GenericPartFactory` is removed and S2's `generic/<symbol>-<rating>` parts are not converted (CR-04). | S2b | SF-03…SF-08 |
| D-44 | For the S steps the wireframes and size tables in the item files are the canonical layout; no HTML mockup is made for the dialogs and editors (the ribbon tabs are in `schematic.html` through `schematic.data.js`). Replaces Definition of Ready point 1 for these items. | S2b…S8 | README §3 |
| D-45 | Attribute keys are lower camel case; `RatedCurrentA` (read by ELEC003) becomes `ratedCurrentA` in the rule, the bundled parts and the samples in one commit. | S4 | PE-09 |
| D-46 | *Print* makes a PDF and opens it in the system viewer; printing straight to a printer driver is Deferred. | S8 | RP-02 |
| D-47 | One-key shortcuts are matched on the physical key, so a Vietnamese input method cannot change them. | S7 | DP-G3 |
| D-48 | Order S2b → S3 → S4 → S5 → S6 → S7 → S8 → S9. S8 (outputs) depends on none of S2b…S7 and may be pulled forward by the owner at any gate. | — | PLAN §3 |

### 1.5 Devices drawn in pieces (Confirmed 2026-11-13 with CR-09)

| ID | Decision | Step | Where |
|---|---|---|---|
| D-49 | A part's roles are named by kind (`coil`, `contact`, `pole`, `fuse`); several of one kind are numbered from 1 (`contact-1` … `contact-4`). | S2c | MD-07 |
| D-50 | Every symbol always belongs to a device; there is no symbol without a device. A symbol drawn first gets a provisional device (symbol-first, SF-06) and is moved to the real one by `JoinSymbolToDevice`. | S2c | MD-03, device-functions.md §A |
| D-51 | The main piece of a device is its first role in part order; the other pieces point back to it, a coil main piece shows the contact image. | S2c | MD-05 |
| D-53 | Part-driven drawing (ADR 0020): a role is drawn only by `Part.SymbolMaps` + a library symbol, else by the generator; `Part.Symbols` and category default symbols are removed. | S2c | ADR 0020 |
| D-54 | The default part of a symbol is the first part in catalog priority whose `Part.DefaultFor` names it; a real part may be a default. | S2c | MD-11 |
| D-55 | A part change matches placed pieces by kind and order and pins through symbol pins; a piece the new part lacks is split to a new device by default, never turned into a generated box. | S2c | MD-10 |
| D-56 | A library symbol pin may be optional; a map names every other pin; an unmapped optional pin and the graphics bound to it are not drawn. Symbol pin ids are functions (DIN 72552 where one exists), part pins the maker's names. | S2c | MD-12 |
| D-57 | Pins of a symbol never move: hiding optional pins does not rearrange the others. | S2c | MD-12 |
| D-58 | A new symbol is made only for a different picture or pin layout, never for a different pin count; symbols for one kind of device share pin ids. | S2c | MD-13 |
| D-59 | A device is drawn in function pieces declared by its part (roles: relay, safety relay, switch) or in channel pieces chosen by the drawer (pins: ECU, controller, connector); no device type gets a special object. | S2c | MD-14, MD-15 |
| D-60 | A symbol instance is exactly one of: role, bound (library symbol + its own pin map), generated; one resolver (`SymbolResolver.ForInstance` / `ShownPins`) decides every drawing. | S2c | ADR 0021 |
| D-61 | Symbol pins may declare the I/O kind they take; a bound pin on a channel of another kind is a DRC warning (ELEC006), not an error. | S2c | MD-14 |
| D-62 | Placing an I/O symbol binds it to the chosen device's next free channel of its kind; with no device it gets a provisional `io-point-*` device and is bound later in Properties or by a join. | S2c | MD-14 |
| D-52 | The contact image lists every contact of the part, spare ones as `—` (project setting, default on); a piece drawn twice is a DRC warning (DATA006), not an error. | S2c | MD-04, MD-06 |

### 1.6 Workbench v2: navigators left, Properties right, tools on the ribbon (Confirmed 2026-11-14 with CR-10)

| ID | Decision | Step | Where |
|---|---|---|---|
| D-63 | The left column holds only the workspace's **navigators**, full height. Schematic: *Project* (project, pages, tables, reports; no device list) and *Devices* (device ▸ pieces: coil, contacts, poles, I/O channels, pins; grouped by category by default, a free piece is dragged onto a page; Signals as a filter). Layout: [workbench-v2.html](schematic/workbench-v2.html). Supersedes D-09. | S3 e | SH-08, SC-NAV-01, SC-NAV-02 |
| D-64 | **Properties is a right column** (Props / Tool / Display / History), 300 px, collapsible like the left one. Plugin panels with `Placement = Right` become its tabs, `Left` the left column's. | S3 e | SH-09, SH-26 |
| D-65 | **No quick tool strip**: every tool runs from the ribbon (and its one-key shortcut); the running tool is marked on the ribbon. Supersedes D-07; `IDocumentKind.ToolStrip` is removed. | S3 e | SH-11, SH-05 |
| D-66 | Symbols and parts are **chosen in dialogs**, not in docked tabs: Insert ▸ *Symbol* (Y) opens the Symbol selection dialog, Insert ▸ *Part* (P) the Part selection dialog; both open on the last search with a *Recent* group (the last 8 used) on top, and Enter / double-click takes the item in hand. The Part selection dialog is also the part picker of New device, Assign part and Change part. The Parts and Symbols tabs are withdrawn. | S3 e | SC-NAV-03, SC-NAV-05, LB-10, LB-11, DL-09, DL-10 |

### 1.7 Library Manager v2 and the Library module's structure (Confirmed 2026-11-14 with CR-11)

| ID | Decision | Step | Where |
|---|---|---|---|
| D-67 | The Library Manager is **one tree, one list, one tabbed details pane**: left *All libraries · This project · each library*, each with its categories and counts (replaces the two flat lists; since CR-41 the libraries are a list of their own and one tree of groups stands below it); middle the parts or symbols list; right the details with tabs *General · Pins · Functions · Attributes · Used in*. Layout: [library-manager-v2.html](schematic/library-manager-v2.html). | S3 c | LB-04…LB-06 |
| D-68 | The simple fields of a part (MPN, maker, description, category, value, attributes) are **edited in place** in the details pane when the part is writable: a save bar, then `ILibraryService.SavePart` (a user library) or `UpdateLocalPart` (the project copy, one undo step). Pins, links and symbol maps stay in the part editor (S4). A read-only part shows *Duplicate to edit…*. | S3 d | LB-06, LB-07 |
| D-69 | A document kind may ask for **the whole width** (`IDocumentKind.UsesWholeWidth`): while it is the active tab the left column collapses to its rail and the right column hides; they come back with another tab. The Library Manager asks for it. | S3 c | SH-08, SH-09, LB-04 |
| D-70 | **The Library module is built in layers so its screens can change without touching its logic**: `Catalog` (plain C#: entries, the search query, the tree; no Avalonia, no view model base), `ViewModels` (one per region - tree, list, details, sources; they share one `LibraryBrowser` state object and never reference each other; a details tab is a section view model in a list; every action is one row of one action table that the toolbar, the context menu and the keys all read), `Views` (thin XAML, a data template per section). Modules never reference each other: work in another module goes through the Sdk (a command by name, e.g. `PLACEPART <id>`; `IUiHost.NewDevice`; the shared selection and `RevealSelection`). | S3 b | architecture tests |
| D-71 | **Sdk additions** usable by any module or plugin: `IUiHost.ShowSettingsAsync(pageId)` opens Settings on a page; `IUiHost.Settings` (`IModuleSettings`) keeps small per-key values (JSON) in the shell's settings file, so a module persists its own state (favourites, pane sizes) without the App knowing it. `SymbolPreview` moves to `Dcad.Canvas.Avalonia` so every module draws the same preview. | S3 b, c | LB-05, LB-06 |

### 1.8 A shell that knows no module (Approved 2026-11-14 with CR-12; built as S3 f)

| ID | Decision | Step | Where |
|---|---|---|---|
| D-72 | The Properties column is a **frame**: the shell lays out sections, shows *(varies)* for a mixed multi-selection, shows errors, and runs every edit of one section as **one `Transaction`** (one undo step). What the sections are and what their fields change comes from `IPropertySectionContribution`s (Sdk), ordered; the Schematic module contributes Device, Symbol, Wire and Page. A plugin or a later module (Harness, Layout) adds its own the same way. `IPropertyEditorContribution` stays for a free-form editor under the sections. | S3 f | SH-09, SC-PROPS-* |
| D-73 | A field says what it is (text, choice, toggle, action) and how an edit becomes **document commands**; it never executes them itself, so the one-transaction rule and undo stay the shell's. A side effect outside the document (the wire defaults' last-used colour) is a field's own callback after the transaction succeeded. | S3 f | CORE commands |
| D-74 | **New device is the Schematic module's dialog**, its part chosen in the Part selection dialog (DL-10, closes LB-11). `IUiHost.NewDevice(part)` stays and becomes `NEWDEVICE <part id>`, the module's command. | S3 f | DL-02, LB-11 |
| D-75 | **`Dcad.App` uses no `Dcad.Modules.*` type outside its composition root** (the plugin list): an architecture test. The bundled modules are found through the Sdk only, like any plugin. | S3 f | architecture tests |

### 1.9 The part editor's structure (Confirmed 2026-11-14 for S4; the owner: "thực hiện theo ý bạn đề xuất. Giao diện phải độc lập")

| ID | Decision | Step | Where |
|---|---|---|---|
| D-76 | **Editing is plain C#, apart from every screen.** `Dcad.Modules.Library/PartEditor/Editing` (no Avalonia, no view model base; an architecture test like the Catalog's) holds `PartEditSession`: the `Part` draft (immutable), its baseline, an undo / redo stack of **named edits** (`IPartEdit`: `Description`, `Part Apply(Part)`; a paste or a pattern of pins is one edit), the live checks, the save. A tab, a wizard, a grid or the Library Manager's in-place edit only make edits; nothing else changes the draft, so a workflow is changed by changing a screen, never the editing. | S4 | PE-02 |
| D-77 | **Saving is a pipeline of steps over a target.** `IPartSaveTarget` (a library: `ILibraryService.SavePart`; the project: `AddLocalPart` / `UpdateLocalPart`) and `IPartSaveStep`s run before it, in order, each able to stop the save: the checks (PE-08), the **impact preview** (D-79), the pin pairing of LB-30 when used pins change. A later step (review, approval) is one more step, not an editor change. | S4 | PE-02, LB-30 |
| D-78 | **The editor's screens are lists.** Tabs are `PartEditorSection`s from one factory list, each a view model with its own data template (as D-69 and D-72); the start choices of New part (blank, from a symbol, a copy, the connector wizard) are `IPartStart`s; the toolbar, the menus and the keys read one `PartEditorAction` table (as D-68). Adding, removing or reordering one touches the list only. A section another module adds (Harness: cavities) waits for a CR that puts the contract in the Sdk. | S4 | PE-03, PE-10 |
| D-79 | **Professional editing** (owner 2026-11-14, from EPLAN / Capital practice): pins as a spreadsheet - paste rows from a datasheet, generate by pattern (`1..24`, `A{n}`, `X1.{n}`), fill down, rename in bulk, each one edit (PE-05); a **Functions** section showing each role with its pins and symbol, over the same edits as Pins / Links / Symbols; an **impact preview** before saving a changed part (`Core.Library.PartDiff.Compare`, pulled forward from S6: pins renamed or removed, links and maps changed, devices and wires of the open project that use them); **category property sets** - `attribute-defs.json` (PE-09) says per category what is required and its unit, and the checks read it, so a new category needs data, not code. | S4 | PE-05, PE-07, PE-08, PE-09, CORE-F4 |
| D-80 | **One session behind every way of editing a part.** The Library Manager's in-place edit (D-68) and the part editor use the same `PartEditSession`; *Open in the editor* hands the draft over unsaved, so moving a step from one screen to the other never rewrites it. | S4 | LB-07, PE-01 |
| D-81 | **The shell knows editing only as two Sdk contracts**, `IEditHistory` and `ISaveableDocument` (PE-02, CORE-F6): Undo / Redo / Save and the "save changes?" question follow the active document that implements them; the symbol editor (S5) uses the same two. | S4 | PE-02, SD-01 |

### 1.10 The component editor (Confirmed 2026-11-14 with CR-14; references EPLAN Electric P8 and Siemens Capital, owner: "ta sẽ lấy 2 app đó làm tham chiếu từ nay về sau")

| ID | Decision | Step | Where |
|---|---|---|---|
| D-82 | **One editor for a part and its drawings.** The `library.part` document shows the part's functions drawn (centre), its data (Properties, right), its structure (left) and its pins, links and checks (below). Part and symbol files stay separate (ADR 0018 / 0020); the editor saves a part and the symbols it owns together. | S4 | CE-01, CE-02 |
| D-83 | **Canvas first, everything clickable.** One selection inside the editor shared by the canvas, the tree, the tables and Properties; a connection point, a pin row and a tree node select the same pin. | S4 | CE-02, CE-03 |
| D-84 | **Drawing tools on a contextual ribbon tab** (Draw, caption COMPONENT EDITOR; plus a Component tab), one key per tool, every finished shape one named undo step; read by one action table (D-78). Sdk growth: `RibbonTabSpec.DocumentKinds` (a contextual tab for an active document kind). | S4 | CE-10, CE-11 |
| D-85 | **One pin concept for the user.** A connection point on the drawing is a part pin: the pin tool on an own drawing makes the symbol pin, the part pin and the identity map in one step; on a shared symbol the user clicks a point and names its part pin. The map grid is dropped from the screens; `SymbolMap` stays the file's truth. | S4 | CE-13 |
| D-86 | **Shared drawings are not changed from a part by accident.** A function drawn by a read-only or shared symbol keeps the drawing tools off with a bar: *Edit a copy for this part* (copy into the part's target, remap, one step) or, for a writable shared symbol, *Edit the symbol* (the save preview lists the other parts). | S4 | §9 |
| D-87 | **Property texts** (tag, description, part number, value, cross-reference, contact image) are placed with a tool and shown with sample values; they are the existing `SymbolAnchor`s, height and colour from the drawing standard. | S4 | CE-14 |
| D-88 | **New component asks the type first** (relay, fuse, lamp, motor, switch, connector, ECU / module, splice, ground, blank, from a symbol, a copy); each type is one `IPartStart` (D-78) that fills functions, symbols, pins and links; the connector wizard (PE-10) and *Generate box drawing* are types' pages. | S4 | K-01…K-05 |
| D-89 | **A symbol alone opens the same editor** (`library.symbol`, `EDITSYMBOL` / `NEWSYMBOL`) without the part's data; S5 is merged into S4. | S4 | K-07 |
| D-90 | **The draft is a part and its symbols** (`ComponentDraft`); drawing tools are plain-C# gesture state machines that end in one named edit, so the editing stays apart from every screen (D-76) and each tool is tested without a window. | S4 | §10, §12 |

### 1.11 Component studio (Confirmed 2026-11-15 with CR-16; owner: "ok, tiến hành")

| ID | Decision | Step | Where |
|---|---|---|---|
| D-91 | **A whole-width document shows only its own ribbon tabs.** Library: Library / View / Help; the component editor: Component / Draw / View / Help; the workbench tabs come back with a page tab. One caption, no clipped labels. Sdk: `IDocumentKind.RibbonTabs` names the tabs a document keeps. | R1 | CE-02 |
| D-92 | **One command surface per document.** The editor's own button row goes; its place is a header: thumbnail, MPN, breadcrumb (library ▸ category ▸ id), status (*Complete* or *N to finish*, a click goes to the first), revision, *Place to try*, *Save*. The tab title is the MPN. | R1 | CE-02 |
| D-93 | **Drawings are cards.** The left column lists the part's drawings as thumbnails (name, *shared* / *own* / *generated*, pin count) with *Add drawing*; under them Component data, Pins, Links, Changes. The structure tree goes. | R3 | CE-03 |
| D-94 | **The canvas looks like paper.** White (dark: the page colour), 2.5 mm grid with 12.5 mm lines, origin cross, fit with margin on open; part pin names drawn past the stub end, never on the point; the symbol's own pin names only with *Symbol pins* on. | R2 | CE-10 |
| D-95 | **A floating tool palette and a prompt pill in the component editor only** (V, N, L, B, C, A, P, T, K, I with their keys), beside the Draw tab; the prompt is a pill at the bottom of the canvas with the keys it takes. A change to CR-10 for this document only. | R4 | CE-10, CE-11 |
| D-96 | **Copy on write for shared drawings.** A shared or read-only drawing is a calm chip (*library symbol · shared · N parts*), not a warning; the first edit makes the part's own copy in the same undo step and says so in a toast with Undo; *Edit the shared symbol* stays in the card's menu. Replaces D-86's bar. | R3 | §9 |
| D-97 | **Pins without a drawing are offered a drawing.** *Draw N pins*: one box, or one drawing per group by the I/O column (power, inputs, outputs, bus; spare pins left out), or by port; each generated drawing is a function piece placed on its own page (CR-15, ADR 0021, no format change). | R7 | K-04 |
| D-98 | **The pin grid is a real grid.** Lines, editable cells, sticky header, filter, grouping by drawing, a *Drawn in* column with ✓ / ○; drag a row onto the canvas to place its point; *Symbol pin* is a hidden column. | R5 | CE-13 |
| D-99 | **Properties are cards by meaning.** The selection first (pin, graphic, drawing), then Component, Electrical data (names and units from `attribute-defs.json`, *Add a property* lists the definitions for the category, required ones marked), Advanced (tag prefix, licence, template) collapsed. | R6 | CE-12 |
| D-100 | **New component is a two-pane gallery with a live preview** (type cards with pictures; options, maker, part number, library; *You get*: drawings, pins, links, what is left; *Create*, *Create and place*). **The Library page is a card gallery** with real thumbnails, filter chips, collections (Favourites, Recently used, Needs attention), a detail pane with large previews, key data, Used in this project, primary actions; drag a card onto a page to place. | R8, R9 | K-01, LB-01…LB-10 |
| D-101 | **Export PDF and Print are the shell's, the PDF engine is `Dcad.Canvas`.** A PDF holds every page kind of the project (schematic now, harness and layout drawings later), so the command, the dialog and File ▸ Export / Print belong to the shell (`Dcad.App/Output`), not to `Dcad.Plugins.Pdf` (which stays for PDF extras such as import) nor to a module; `PdfExporter` and `PageRanges` are in `Dcad.Canvas` (Skia, no Avalonia), so the CLI uses them too. The title block's captions follow the project's print language on the screen as on paper (`TitleBlockCaptions`). Progress and Cancel show in the dialog itself rather than in a toast. | S8 b | RP-01, RP-02, RP-08 |
| D-102 | **Export tables: the shell's dialog over an Sdk renderer contract; CSV and the report vocabulary are in the Sdk.** `EXPORTTABLES [report id]` and its dialog are the shell's (`Dcad.App/Output`, like D-101), so a module's table asks for it by command (*Export…* of the Devices, Wires and BOM tables ticks only that table). `Dcad.Sdk.Reports`: `IReportRenderer` (as RP-05, plus `OneFilePerReport` - CSV is one file per table - and a `ReportInfo` argument for the xlsx *Info* sheet), `LocalizedReport` (with the words for yes / no), `ReportText` (titles, headers and category names in the export's language, one copy for the shell, modules, plugins and the CLI) and the built-in `CsvReportRenderer` (in the Sdk, not the App, so the CLI writes CSV without the shell). The Excel plugin registers xlsx through `IPluginRegistry.ReportRenderers`; without it the xlsx row stays in the list, dimmed, with *The Excel plugin is not installed.* The separator follows the language (vi `;`, en `,`). | S8 d | RP-04, RP-05, RP-08 |
| D-103 | **`RENUMBER` / `RN` renumber wires; pages are `RENUMBERPAGES` / `RNP`.** docs/07 section 4 and RP-07 give `RENUMBER` to wire numbering, but U3 had used the name for PG-09 (renumber pages, SR-PAGE-04). The wire command takes the name and its alias as specified; the page command is renamed, SR-PAGE-04 follows. | S8 e | RP-07, PG-09 |
| D-104 | **A contributed ribbon item shows its state through `IRibbonContribution.Toggle` (Sdk `IRibbonToggle { IsOn, Changed }`).** The view switches (SR-VIEW-06…09), Lock position (SR-SYM-04), Bold and Frame (SR-TXT-05, 06) run a typed command and show pressed from the module's state - the host knows no module state (only its drawing aids). A toggle-shaped item bound to a command with no state source still runs its command when clicked (SR-VIEW-06…08 ran nothing before). The selection filter (SR-HOME-08) is a drop-down (combo with check items), its pressed look is its box text ("All", "4 of 5"); no status-bar `FILTER` field (the host has no module status fields). Cross-references (SR-VIEW-09) are a module setting (`schematic.showCrossReferences` through `IUiHost.Settings`), not an `AppSettings` key. | S7 a | DP-G1 |
| D-105 | **Settings live with their owner.** The Schematic module's settings (ST-03 to ST-07) are module settings (`schematic.*` keys through `IUiHost.Settings`, `Settings.SchematicSettings`), not `AppSettings` keys: a module never writes the shell's settings. What the shell draws is on the shell's pages: *Show grid* (the status bar's, `AppSettings.ShowGrid`) and *Prompt near the cursor* (the on-canvas input, SH-14) are on ST-02 Appearance, beside Theme and *Interface size* (`AppSettings.UiScale`, a `LayoutTransformControl` over the window); *Language* is on ST-01 General. The shell's pages come first in the dialog. A default is never written (a key holds only a value the user chose). The module's pages are rows of a generic form (`SettingsForm`: check, choice, number, button), so a later module adds a page with no XAML. | S7 b | DP-G2 |
| D-106 | **Undo steps are named in the UI language at the shell, Core stays English.** `IDocumentCommand.DescriptionKey` (default the type name; a command whose words depend on what it does names a sub-key: `TurnSymbols.Rotate.One`, `MoveSheetItems.label`, `SetWireRouting.Auto`) and `DescriptionArguments` (what fills `{0}`, `{1}`); `DocumentStore.Describe` (set by the shell for an open project) gives the words, else the command's English `Description`. The App's `Resources/UndoDescriptions.resx` (en, vi) has an entry for every Core command (a test checks it); a `Transaction` has no key - its maker names it, in the module's .resx. Module messages carry the command name through `SchematicStrings.Said`; `NoUserLiteralsTests` (architecture) keeps literals out of `Report`, `Ask`, editor messages, typed-command prompts and transaction names in `Dcad.Modules.*`. | S7 d | DP-G4 |
| D-107 | **What an empty Enter repeats is set by the module through `IUiHost.RepeatWith(commandLine)`.** The shell's "last command" was only what was typed; a part chosen in a dialog (PLACEPART), a symbol (PLACESYM) or a Quick insert row now set the full command line (`PLACEPART ref/...`, `PLACEDEVICE F4`), so Enter on the page takes the same thing in hand again (DP-02). Quick insert (DP-01) is the module's own box over the page (the shell's on-canvas input cannot hold a module's rows); its empty list shows the session's last five placements - favourites come with a favourites store. Edit in place (DP-03) edits a symbol's tag and description and a wire's number; the *Value* field of SF-04 stays in Properties for now. | S7 e | DP-01, DP-02, DP-03 |
| D-108 | **DP-12 confirmed by the owner (2026-11-19): ground points are drawn with the library ground symbols.** `DrawingSettings.GroundSymbol` (`chassis` default, `earth`, `signal`; written only when not the default, formatVersion stays 1) names the symbol for every ground symbol of the project, on Settings ▸ Drawing defaults; Properties of a ground symbol has *Ground style* (the project's or its own, `SymbolInstance.Ext["dcad.ui.ground"]`). The one place that decides it is `SymbolResolver.ForInstance`: a generated ground symbol that shows one pin is drawn with `dcad.iec/ground-<style>`; a ground showing several pins, or one whose library symbol is missing, is drawn by the generator as before. | S9 | DP-12 |
| D-109 | **One Properties dialog, in the shell, over the property contributions (CR-25).** `IUiHost.ShowPropertiesAsync(items)` opens it for the given entities; its pages are the contributions' sections plus `PropertyContent.Pages` (a module's own page: a device's connections and symbols). Edits wait for OK / Apply and then run in field order as one undo step (each field writes against the document the previous one left; `DocumentStore.ExecuteMerged`). The column and the dialog can never disagree, since they are one list of fields. Device properties and Wire properties dialogs are removed. | CR-25 | DL-02, DL-03 |
| D-110 | **Property editors are told by the field, not guessed by the shell (CR-25).** `PropertyField.IsToggle` = a check box (values `PropertyField.True` / `False`), `Suggestions` = an editable drop-down of the values the project has, `Unit` = a unit shown after the value; `Choices` stays a fixed drop-down and anything else a text box. | CR-25 | PN-01 |
| D-111 | **The look of the app is in four style files; views name, they do not style (CR-26).** `ShellTokens.axaml` (type sizes, opacities, paddings), `ShellTheme.axaml` (colours per theme), `ShellStyles.axaml` (semantic classes), `DialogTheme.axaml` (the one template of `DialogFrame`, a look-less control in `Dcad.Canvas.Avalonia` so modules and plugins use it too). An architecture test keeps literal sizes, opacities and colours out of the shell and Schematic views and every dialog window in a `DialogFrame`. | CR-26 | SH-20 |
| D-112 | **dcad draws its own command icons, in colour, by role (CR-27).** `docs/ui/tools/dcad-icons.mjs` holds every command icon as layers of path data filled / stroked by a role; `gen-app-ribbon.mjs` writes them into `IconData.g.cs` (`IconGeometry` of `IconLayer`s, `IconRole`), `SymbolIcon` paints a role with the theme's `ShIcon<Role>Brush` (ink = the text colour; a disabled icon is drawn in its foreground). Icons are chosen per command id, not shared by look-alike names. Material Symbols stay for the chrome only. | CR-27 | SH-22 |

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

### CR-08  Schematic solidification re-planned: library tools, symbol-first rework, open ends    Status: Approved
Requested by / date: owner, 2026-11-10 ("review lại kế hoạch … tập trung vào phần vẽ Schematic, chú ý trải nghiệm người
                   dùng, quản lý thư viện công cụ chuyên nghiệp … tăng hiệu suất và linh hoạt trong quá trình vẽ, tạo linh
                   kiện, add thư viện … không code chỉ điều chỉnh kế hoạch và chi tiết kỹ thuật để agent có thể thực thi sau
                   này một cách chính xác mà không phải hỏi lại")
Change:            1. CR-07's steps S3 (part creator, one line) and S4 (outputs, one line) are replaced by written steps:
                      S2b symbol-first made solid, S3 library sources and Library Manager, S4 part editor and connector
                      wizard, S5 symbol editor, S6 library upkeep and exchange (update, promote, packages), S7 drawing
                      productivity and the open ends of U3, S8 outputs (was S4), S9 acceptance. Harness (U4) starts after S9.
                   2. S2 was built with no written items. Its Symbols tab stays; its part generation in code
                      (`GenericPartFactory`), the *Rating* box and the category guessed from a file name are replaced by
                      template parts, derived parts and symbol metadata (ADR 0019, D-43).
                   3. A user can add library folders, create and edit parts and symbols in the app, and keep a project in
                      step with its libraries (M9-T1, T2, T3, T5, T6, T7 move into S3…S6; M9-T4 housing faces stays with
                      U4.5, M9-T8 community index stays later).
                   4. An audit of 2026-11-10 found 20 ribbon items and six settings pages (ST-02…ST-07) of steps marked
                      built that run nothing; they and the *Left* notes of U3.2…U3.5 are items of S7 (DP-G1…DP-G4).
                      Deferred items WR-13 (bends) and WR-21 (connect facing pins) are built in S7.
                   5. New item files: items/symbol-first.md (SF), library.md (LB), part-editor.md (PE), symbol-editor.md
                      (SD), productivity.md (DP), outputs.md (RP); core-changes.md section F; decisions D-40…D-48.
Reason:            A schematic tool is judged by how fast a correct drawing is made and by whether the user can bring
                   their own parts. The plan had one line for each of those.
Affected items:    PLAN §0, §3, §4; SC-NAV-03, SC-NAV-05, SC-TOOL-04, SC-CTX-10…12, SC-DOC-04…07; ribbon tabs Library and
                   Output (SR-LIB-*, SR-OUT-*), SR-INS-17, 18, SR-DEV-16…18, SR-CHECK-07…11, SR-WIRE-17, 18; CORE-B7,
                   CORE-F1…F7; ST-01…ST-07, ST-10; 10-implementation-plan (M6, M9 mapping); 14-library-sharing §3.
Affected code/tests: none by this CR (documents only). The steps name theirs.
Rework estimate:   S2b reworks S2's part generation (about a third of commit 7dd161d); nothing else built changes.
Decision (owner):  Approved 2026-11-10 ("Hãy làm theo hướng bạn cho là tốt nhất, xong mọi thứ nhớ update trong docs để
                   agent có thể làm tiếp"). D-40…D-48 are confirmed; ADR 0019 is Accepted. DP-12 (ground symbol style)
                   stays Draft until the S7 gate-in.

### CR-09  Parts and symbols made part-driven, devices drawn in pieces, before S3    Status: Approved
Requested by / date: owner, 2026-11-13 ("viết thêm và ta sẽ tập trung vào phần này cho tất cả các part, device trước
                   khi qua phần tiếp theo"; asked whether to draw coils and contacts loose and define the device later)
Change:            1. A new step **S2c** between S2b and S3 (D-48 becomes S2b → S2c → S3 …): items MD-01…MD-08 in
                      [items/device-functions.md](schematic/items/device-functions.md) - the pieces of a device and which
                      are free (Engine `DeviceFunctions`), a device tree in the Design tab, *Join to device* (a symbol
                      placed first joins an existing device), the contact image v2 with spare contacts, DRC DATA006
                      (a piece drawn twice), bundled relays with 2 and 4 contacts and a role naming rule.
                   2. SY-16 (contact image) is replaced by MD-04; the Design tab filter *Unplaced* becomes *Not fully
                      placed*; a typed tag equal to another device's tag asks to join instead of failing.
                   3. Decisions D-49…D-62 (§1.5), confirmed at the S2c gate-in.
                   4. Added 2026-11-13 ("kế hoạch tổ chức lại phần part, symbol.. loại bỏ các phần dư thừa"): ADR 0020
                      part-driven drawing - `Part.Symbols` and the category defaults (`DefaultSymbols`) are removed, a
                      role is drawn by its symbol map or the generator; `defaultFor` moves to `Part` (a real part may be
                      the default of a symbol); a part change matches pieces by function and pins through symbol pins
                      (MD-10); the default part shows in the Symbols tab (MD-11); MD-09 (a generic device growing by
                      itself) is withdrawn. CORE-F9; CORE-F2 amended. S2c begins with this cleanup (slice a).
                   5. Added 2026-11-13: optional symbol pins and pin-bound graphics (MD-12), the pin layout rule and
                      the redrawn alternator / starter symbols (MD-13), ECU part changes by I/O channel (MD-10). The
                      build order is [s2c-work-plan.md](s2c-work-plan.md), slices a…k.
                   6. Added 2026-11-13 ("ok, đồng ý, viết chi tiết vào"): ADR 0021 instance-bound symbols - an I/O
                      symbol or an I/O block taken from the library and bound to a device's channels (EPLAN-style PLC
                      connection points and boxes), one resolver for every instance, `ioKind` on symbol pins, DRC
                      ELEC006, bundled I/O symbols and a safety relay template (MD-14, MD-15). Slice j; the resolver
                      routing moves into slice a.
Reason:            A relay, a multi-pole switch, a fuse box, a connector or an ECU is drawn over many pages. The owner
                   asked for this to be solid for every part and device before library work starts. Today the user
                   cannot see free contacts, cannot join a symbol drawn first, and gets no warning for a piece drawn
                   twice.
Affected items:    ADR 0018 (resolution, defaults, D-30), ADR 0019 / CORE-F2 (`defaultFor`), REP-03, SF-03, SF-05,
                   SY-16, SF-06 (unchanged behaviour, now reads MD-01), SF-07 (*Compatible* also counts pieces; role map),
                   SC-NAV-02 (Design tab), XR-03, SR-CHECK-05; CORE-F8; PLAN §0, §3 S; acceptance §S.
Affected code/tests: Engine (new `Devices.DeviceFunctions`, `CrossReferenceBuilder`), Core (new command
                   `JoinSymbolToDevice`; `Part.Symbols`, `DefaultSymbols`, `DefaultSymbol` removed; `Part.DefaultFor`;
                   `ChangeDevicePart.RoleMap`), IO + schemas, Canvas (contact image render item), DrcBasic (DATA006), Schematic module
                   (Design tab, Properties tag, context menu, `JOIN`, `PD`), App (`ChangePartViewModel` filter),
                   `library/parts/generic/` (4 templates; maps for fuse-ato-10a / 15a and lamp-h7), samples regenerated.
                   Format version stays 1 (CR-04): `symbols` in a part and `defaultSymbols` in a project are no longer
                   written; `defaultFor` moves from `template` to the part. About 18 test methods rewritten.
Rework estimate:   SY-16's table code in `CrossReferenceBuilder` / `SceneBuilder` is rewritten (about 60 lines); the
                   Design tab's *Unplaced* filter is renamed. Nothing else built changes.
Decision (owner):  Approved 2026-11-13 ("ok, duyệt tất cả các đề xuất và kế hoạch của bạn"): ADR 0020 and ADR 0021
                   Accepted, D-49…D-62 confirmed with the defaults proposed (DIN 72552 symbol pin names; relay
                   contact 1 = 30-87a-87, further contacts IEC 21-22-24…; a piece the new part lacks is split). After
                   S2c: bundled reference parts for vehicle and off-highway electrics and a trial drawing.

### CR-10  Workbench v2: two navigators left, Properties right, tools on the ribbon, parts and symbols in dialogs    Status: Approved
Requested by / date: owner, 2026-11-14 ("tôi muốn mọi thao tác thật đơn giản và thuận lợi cho người dùng … chỉ để tab
                   project tree quản lý project, bản vẽ, trang, và tab device tree để chọn quản lý các device, tiếp
                   điểm … bên phải thì có properties, các công cụ thì dùng trực tiếp trên ribbon menu. Add part cũng
                   vậy (tương tự như eplan)")
Change:            1. D-63…D-66 (§1.6). D-07 (tool strip) and D-09 (one left column with Properties) are superseded.
                   2. Left column: navigators only, full height (Ctrl+1 Project, Ctrl+2 Devices). The Design tab is
                      renamed *Devices* (vi *Thiết bị*); its content (MD-02 device tree, Signals) is unchanged.
                   3. Right column: Properties with its tabs; width 240…480 px, collapse to a 30 px strip (View ▸ Properties;
                      Ctrl+E shows and focuses it), slide in over the drawing, pin; remembered like the left column.
                   4. The 38 px tool strip and `IDocumentKind.ToolStrip` are removed; the ribbon marks the running tool.
                   5. The Parts tab (SC-NAV-03) and the Symbols tab (SC-NAV-05) are withdrawn. Their content becomes
                      the Symbol selection dialog (DL-09) and the Part selection dialog (DL-10, was LB-10 *Parts tab
                      v2*); LB-11's shared part picker is DL-10. SR-INS-04 *From library* becomes *Part* (P) and
                      SR-INS-17 *Symbols* becomes *Symbol* (Y), both large buttons; *Place again* (SR-INS-03) repeats the last one.
                   6. S3's slice order becomes a → e → b → c → d (owner 2026-11-14, "ok, theo bạn đề xuất"); slice e
                      is cut into e1 (shell regions), e2 (Symbol selection dialog), e3 (Part selection dialog and
                      the pickers), e4 (Library ribbon tab, refresh on `ILibraryService.Changed`).
Reason:            The drawing gets the whole middle and the right edge; a user coming from EPLAN finds the same
                   places: navigators left, properties right, everything else on the ribbon, a part chosen in a
                   dialog with a preview.
Affected items:    shell.md SH-01, SH-05, SH-08, SH-09, SH-11, SH-17, SH-18, SH-26, SH-27; schematic.md SC-NAV-02,
                   SC-NAV-03, SC-NAV-05, SR-INS-04, SR-INS-17, the tool strip list; dialogs.md DL-02 (part picker),
                   new DL-09, DL-10; library.md LB-10, LB-11; symbol-first.md SF-01; acceptance rows naming the Parts
                   or Symbols tab.
Affected code/tests: App `MainWindow` regions, `MainWindowViewModel` (right column state, nav tabs, tool strip
                   removed), `AppSettings` (right column width / collapsed; tool strip setting dropped),
                   `ToolStripItemViewModel` removed; Sdk `IDocumentKind.ToolStrip` removed; Schematic module: Parts
                   and Symbols tab contributions removed, their view models reused by the dialogs; tests
                   `ShellLayoutTests`, `PartsTabTests`, `SymbolsTabTests`, `ActiveDocumentTests`,
                   `ModuleContractsTests`, screenshots.
Rework estimate:   About 650 lines of the two tabs move into two dialogs; the tool strip (host, settings, three
                   document kinds) is deleted. Nothing in Core, Engine or IO changes.
Decision (owner):  Approved 2026-11-14 (the request above is the owner's own design). 2026-11-14: the interactive mockup
                   [schematic/workbench-v2.html](schematic/workbench-v2.html) approved ("Giao diện tạm thời ok"); it is the
                   layout reference for slices e1…e3. The Parts and Symbols tabs go in this slice too (not after e3), and
                   the Project tab loses its device list.

### CR-11  Library Manager v2: one tree, tabbed details edited in place, a layered Library module    Status: Approved
Requested by / date: owner, 2026-11-14 ("Việc quản lý thư viện này có cấu trúc, giao diện thế nào? Có rõ ràng và triết lý
                   tương tự eplan ko?"; on the mockup: "Ok duyệt, tiến hành code. Chú ý hãy thiết kế sao cho sau này ta
                   thay đổi giao diện sẽ linh hoạt và không phải bị ràng buộc chéo quá nhiều.")
Change:            1. D-67…D-71 (§1.7).
                   2. LB-04: the left pane is one tree (D-67); the manager uses the whole width (D-69); the Parts tab
                      button is gone (CR-10). LB-05: the tree replaces *Sources* / *Categories*. LB-06: the details pane
                      has tabs and edits in place (D-68). LB-10 stays withdrawn.
                   3. `UpdateLocalPart` (CMD-LOCALPART) is pulled forward from S4 for the case D-68 needs - the pins,
                      links and symbol maps unchanged; a part whose pins change is rejected (`PART_PINS_CHANGED`) until
                      S4 / S6 add the pin map.
                   4. `Dcad.Modules.Library` (S3 b) is structured as D-70; an architecture test keeps modules from
                      referencing each other and keeps `Catalog` free of Avalonia.
Reason:            Close to EPLAN's parts management (browse a tree, edit the part where you see it) while keeping
                   files per part; the layering lets a later redesign replace views or move a pane without changing the
                   catalog logic or the other module.
Affected items:    library.md LB-04…LB-07; shell.md SH-08, SH-09 (whole-width documents); core-changes.md CMD-LOCALPART.
Affected code/tests: new `src/Dcad.Modules.Library`, `tests/Dcad.Modules.Library.Tests`; Sdk `IUiHost`
                   (`ShowSettingsAsync`, `Settings`), `IDocumentKind.UsesWholeWidth`, `IModuleSettings`; App `UiHost`,
                   `AppSettings.Modules`, `MainWindowViewModel` (whole-width documents); Core `UpdateLocalPart`;
                   `SymbolPreview` moved to Canvas.Avalonia; architecture tests.
Rework estimate:   New module (about 2 000 lines with views and tests); small Sdk and shell additions; one Core command.
Decision (owner):  Approved 2026-11-14 with the mockup [schematic/library-manager-v2.html](schematic/library-manager-v2.html).

### CR-12  A shell that knows no module: property sections and New device move into the Schematic module    Status: Approved
Requested by / date: agent, 2026-11-14 (review DP-G5; owner: "Ok làm như bạn đề xuất" to doing it before S4)
Change:            1. D-72…D-75 (§1.8).
                   2. Sdk: `IPropertySectionContribution { Id; Order; IPropertySection? Create(IUiHost, IUiSelection) }`,
                      `IPropertySection { Title; Fields }`, `IPropertyField` (label, kind text / choice / toggle / action,
                      value or *(varies)*, choices, `Edit(string) -> commands or an error`, optional after-success callback);
                      `IPluginRegistry.PropertySections`. The shell's `PropertiesViewModel` keeps the frame only.
                   3. Schematic module: Device, Symbol, Wire and Page sections move from the App (about 900 lines, behaviour
                      unchanged: tags through `RenameDeviceTag`, single-device / single-wire fields, join-by-tag question,
                      I/O channel rows, wire defaults); the New device dialog and its part picker move too, the picker
                      replaced by DL-10.
                   4. Architecture test D-75; `App` keeps referencing the module projects only to list them.
                   5. Order of work: slice **S3 f** before S4 - f1 Sdk contract and the generic frame (a test plugin's
                      section proves it), f2 the four Schematic sections, f3 New device in the module (LB-11 done), f4 the
                      architecture rule and the clean-up of `CadCommands` / `MainWindowViewModel` references.
Reason:            S4 (part editor) and S5 (symbol editor) add their own Properties; Harness and Layout must add theirs
                   without touching the App. Today a second module cannot, and the App cannot be built without Schematic.
Affected items:    shell.md SH-09; schematic.md SC-PROPS-*; dialogs.md DL-02; library.md LB-11; productivity.md DP-G5.
Affected code/tests: Sdk `UiContributions`; App `PropertiesViewModel`, `PropertyFieldViewModel`, `NewDeviceViewModel`,
                   `PartPickerViewModel`, `CadCommands`, `MainWindowViewModel`; Schematic module new `Properties/` and
                   `Devices/NewDevice*`; tests `PropertiesViewModelTests`, `SelectionAndPropertiesTests`,
                   `NewDeviceViewModelTests`, `SamplePluginTests`, architecture tests.
Rework estimate:   About 1 400 lines moved, 250 new (Sdk + frame); no change to Core, Engine, IO or the file format.
Decision (owner):  Approved 2026-11-14 ("Duyệt CR-12", with the S3 acceptance). Built the same day as S3 f, with these
                   choices inside the CR: (1) one contribution `schematic.properties` gives the four sections (one
                   builder, one file per section: the header and "the page only when nothing else is selected" need
                   the whole selection); (2) a field is text or choice - Yes / No are choices and Change part is a
                   `PropertyAction`, so no toggle / action kinds were needed; (3) the header, its detail line, the
                   preview and the actions are part of `PropertyContent`, re-read on every document change; (4) the
                   New device dialog opens first and its *Choose part…* goes to DL-10 and back (the temporary parts
                   have dynamic pins and are not DL-10 rows); (5) the composition root is
                   `Dcad.App/Plugins/BundledModules.cs`, also the start workspace.

### CR-13  Part lifecycle states and part families (revised 2026-11-15)    Status: Deferred
Requested by / date: agent, 2026-11-14 (owner asked for improvements from EPLAN / Capital practice); revised 2026-11-15
                   at the owner's request for a recommended form ("cr13 có thể đề xuất chuẩn cho tôi đc ko").
Change:            1. **Lifecycle of a part** (parts only; symbols keep none - a symbol is drawn, not bought):
                      - `status`: `draft` | `released` | `obsolete`, absent = `released`, and `replacedBy` (a part id,
                        only with `obsolete`), as Capital's supersession. Written only when not the default, so no
                        existing file and no golden file changes; formatVersion stays 1 (CR-04).
                      - Fixed rules, no per-source settings and no roles (a desktop app; who may change a company
                        library is the folder's read-only flag and its git history):
                        a new component starts `draft`; *Release* needs no check error and Complete; a draft is placed
                        with DRC warning DATA0xx; an obsolete part is hidden in DL-10 and the Parts tab unless *Show
                        obsolete* is on, and a device using one gets a DRC warning with *Replace with {replacedBy}*
                        (one step, the pin map of LB-30 / `PartMatch`, wires follow, as K-06).
                      - The editor's General section shows the state with *Release* / *Make obsolete…* (asks for the
                        replacement); the Library Manager shows a badge and filters by state.
                   2. **Families = templates** (no new data: `Part.Template` + `DerivedFrom`, SF-05):
                      - A family is a template and the parts derived from it in the same source. The Library Manager
                        shows the template as a family row with a member table (value, part number, description, state).
                      - Editing the template in the component editor and saving updates the shared data of every member
                        of the same source - ports and pins, links, functions and maps, category, attributes other than
                        the value - in the same save, listed by the save preview ("12 members updated"); each member
                        keeps its value, part number, description and its own attributes. A member that changed shared
                        data by hand is listed and left alone unless *Overwrite* is chosen.
                      - *Add member…* derives a new part with a value (`PartTemplates.Derive`).
                   3. Not in this CR: a release workflow with approvers, symbol lifecycle, a revision history beyond
                      `revision` (git keeps it), families of parts that are not derived from a template.
Reason:            Who may place what and when a part is final become visible data instead of habit; an obsolete part is
                   replaced in a project in one step; the same edit is no longer made on twelve fuses one by one. Both
                   follow EPLAN / Capital practice in a form that suits file-based, git-shared libraries.
Affected items:    library.md LB-04…LB-09, LB-30; component-editor.md §7 (General), §10 (save preview); dialogs.md DL-10;
                   05-file-format.md (part `status`, `replacedBy`); DRC basic (DATA0xx draft / obsolete).
Affected code/tests: Core `Part`, `PartValidator`; IO part reader / writer; Library module (index, tree, list, details,
                   editor General, save of a template); DL-10 rows (Schematic module); DRC basic; tests per rule.
Rework estimate:   Lifecycle about 500 lines, families about 450 lines; no golden-file change. Best built as S6 a
                   (lifecycle with LB-30's update and pin map, which *Replace with* needs) and S6 b (families).
Decision (owner):  Deferred 2026-11-15 ("Tạm gác lại phần quản lý vòng đời linh kiện, sẽ phát triển sau khi hệ thống đủ
                   lớn"): the focus stays on making parts, libraries and drawings right; revisit when the system is larger.

### CR-14  Component editor: draw a part and give it its data in one place (S4 re-planned, S5 merged)    Status: Approved
Requested by / date: owner, 2026-11-14 ("trình edit và vẽ quá khó thao tác và khó hiểu. hãy soạn lại kịch bản để chuẩn bị
                   sửa, trình tạo edit vẽ phải có bộ tool công cụ vẽ hình, và gán thông tin đầy đủ, hãy tham khảo workflow
                   của eplan và siemens capital. ta sẽ lấy 2 app đó làm tham chiếu từ nay về sau")
Change:            1. D-82…D-90 (§1.10); spec [schematic/items/component-editor.md](schematic/items/component-editor.md),
                      scenarios K-01…K-08, mockup [schematic/component-editor.html](schematic/component-editor.html).
                   2. part-editor.md PE-03, PE-05…PE-07, PE-10 and symbol-editor.md SD-01…SD-10 are replaced as mapped in
                      component-editor.md §11; PE-01, PE-02, PE-04, PE-08, PE-09 and SD-08, SD-09 keep their rules.
                   3. S4 slices c…f become c…h (component-editor.md §13); S5 is merged into S4 and its row closed.
                   4. Pulled forward: CORE-F4 local symbol commands (from S5), `PartDiff` (D-79, from S6). Sdk:
                      `RibbonTabSpec.DocumentKinds`. No file-format change (CR-04).
Reason:            The S4 b editor and the planned symbol editor split one component into a form, a drawing and a map
                   grid; EPLAN and Capital put the drawing and its data side by side. The D-76…D-81 structure lets the
                   screens change while the editing, the save pipeline and the shell routing stay.
Affected items:    part-editor.md, symbol-editor.md (superseded parts), library.md LB-07 (F2 opens symbols too), dialogs.md
                   DL-09 (picker for a function), schematic.md SH-06 (contextual tab by document kind), core-changes.md
                   CORE-F4, PLAN.md S4 / S5.
Affected code/tests: Library module `PartEditor/Editing` (draft type, symbol edits, tools), `PartEditor/Editor` and
                   `Views` (new regions, New component); Sdk `RibbonTabSpec`; App ribbon host; Core local symbol
                   commands, `PartDiff`; tests `PartEditSessionTests`, `PartEditorViewModelTests`, new tool tests.
Rework estimate:   S4 b view code replaced (about 900 lines); editing layer extended (about 1 500 lines with tools);
                   views about 1 500 lines; Core about 400 lines; the S5 estimate is absorbed.
Decision (owner):  Approved 2026-11-14 ("ok, code", after the mockup). Built from S4 c on; S4 c note: the canvas is the
                   page canvas (`CadCanvasControl` over a `Scene` of the function's primitives, connection points and property
                   texts), and `UpdateLocalPart` now changes the pins of a project part no device uses (else `PART_PINS_CHANGED`
                   until S6).

### CR-15  I/O kind and channel name in the pin table    Status: Approved (withdrawn by CR-38, P6 c3)
Requested by / date: owner, 2026-11-15 (asked whether the column is needed: "Nếu càn bạn cứ thêm").
Change:            The pin table of the component editor shows and pastes two more columns, *I/O* (a short code: DI,
                   AI-V, AI-mA, AI-R, FI, HS, LS, HB, PWM, SUP, SGND, PWR, GND, CAN, CANFD, LIN, ETH, IO; the enum name is
                   read too) and *Channel* (the vendor name, `HS_03`); a pin's Properties get *I/O kind* and *Channel
                   name*. They write the existing `PinDef.Io` (`IoChannel`), so no format change. *Generate box drawing*
                   puts power, ground and inputs left and outputs right by the I/O kind as well.
Reason:            The channel pieces of MD-14 (ADR 0021: I/O symbols bound to channels, a PLC drawn over several pages)
                   bind only to pins with an I/O kind; a PLC or an ECU made in the editor had no way to say it.
Affected items:    component-editor.md §5 (pin table columns), CE-13 (pin Properties).
Affected code/tests: Library module `Editing/IoKinds`, `PinEdits.Paste` / `WithChannel`, `BoxDrawing`, `PinRow`,
                   `PinSection`, the pin table view; `PinEditingTests` (2).
Rework estimate:   About 150 lines.
Decision (owner):  Approved 2026-11-15; built the same day.

### CR-16  Component studio: the library, a new component and the editor redone for ease of use    Status: Approved
Requested by / date: owner, 2026-11-15 ("Phần quản lý và vẽ linh kiện mới khá khó khăn và xấu, hãy đề xuất lại work flow
                   tốt hơn, giao diện thân thiện chuyên nghiệp UI/UX, hãy tham khảo eplan và làm tốt hơn nó").
Evidence:          The S4 build rendered by `ShellScreenshotTests.TheComponentEditor_IsCaptured` over the trial drawing
                   (docs/ui/shots/S4, not committed) and the S3 Library Manager shots. What is wrong, by screen:
                   P-01 The ribbon keeps the workbench tabs (Home: Cut, Rotate, Grid snap…) on the Library and editor tabs;
                        the contextual caption reads "COMPONENT EDITOR · COMPONENT EDITOR" and its tab labels are clipped.
                   P-02 Two command bars: the ribbon and the editor's own Save / Save as / Place / Undo / Redo row.
                   P-03 The canvas is a grey field with no visible grid; the drawing is small in the middle; part pin
                        and symbol pin labels sit on the connection point ("86" over A1's circle, the valve's "1" hidden).
                   P-04 Every part drawn by a library symbol (most parts) shows an orange warning banner ("read-only,
                        used by 0 other parts") and a lock on every function: the normal case looks like an error.
                   P-05 A part with pins and no drawing (the 50-pin controller) shows an empty canvas; the user has to
                        find *Box drawing* on the ribbon; one box with 50 pins is not what a page needs.
                   P-06 The pin table has no grid lines, cells do not look editable, *Symbol pin* is shown to everyone,
                        only five rows fit; "not drawn" pins cannot be put on the drawing from the table.
                   P-07 Properties show raw keys (`coilVoltage`, `ratedCurrentA`), no units, "Add (key = value)",
                        "Use for symbol-first …" (truncated jargon), licence and template next to the maker.
                   P-08 The structure tree repeats the id in a truncated second column; the tab title is the id.
                   P-09 New part is a 460 px form of radio buttons with no picture of what it will make.
                   P-10 Library Manager: categories repeated under each library, a 70 px placeholder preview, actions as
                        flat grey buttons, the workbench ribbon above it (P-01).
Reference:         EPLAN P8 makes a part in *Parts management* (article data in a modal, many tabs, OK / Cancel), its
                   graphics in a separate *symbol library* editor with variants A…H, links them through *function
                   templates*, and draws a PLC as boxes by hand or with macros. Capital adds a component wizard and a pin
                   table. dcad keeps their good ideas (type-first start, pin table, property placeholders, function
                   pieces) and does better where EPLAN is slow:
                   - see before you create: the type gallery draws what you will get, live, before Create (EPLAN: none);
                   - one document for the part and its drawings, no variants to keep in step (EPLAN: two editors, A…H);
                   - a shared drawing is copied on the first edit, with Undo (EPLAN: edit the library symbol or nothing);
                   - a pin list pasted from a datasheet becomes drawings split by I/O group, one per page (EPLAN: macros);
                   - drag a pin row onto the drawing to place its point (EPLAN: place connection points one by one);
                   - modeless, every change one undo step, checks live (EPLAN: modal dialogs, OK / Cancel).
Change:            Mockup [schematic/component-studio.html](schematic/component-studio.html) (#library, #new, #editor,
                   #draw, #ecu). Proposed decisions (moved to §1.11 when approved):
                   D-91 A whole-width document shows only its own ribbon tabs (Library: Library / View / Help; editor:
                        Component / Draw / View / Help); the workbench tabs come back with a page tab. One caption, no
                        clipped labels. (Shell: `IDocumentKind` names its ribbon tabs; P-01.)
                   D-92 One command surface per document: the editor's own button row goes; its place is a header with the
                        thumbnail, MPN, breadcrumb (library ▸ category ▸ id), status (*Complete* or *N to finish* with a
                        click-to-go list), revision, *Place to try* and *Save* (P-02, P-08).
                   D-93 Drawings are cards: the left column lists the part's drawings as thumbnails (name, *shared* /
                        *own* / *generated*, pin count) with *Add drawing* (draw, from library, generate); under them
                        Component data, Pins, Links, Changes. The tree goes (P-08).
                   D-94 The canvas looks like paper: white (dark: the page colour), 2.5 mm grid with 12.5 mm lines, origin,
                        fit with margin on open, zoom to fit the drawing; part pins drawn outside the stub end, never on
                        the point; the symbol's own pin names only with *Symbol pins* on (P-03).
                   D-95 Drawing tools are a floating palette on the canvas (V, N, L, B, C, A, P, T, K, I with their keys)
                        as well as the Draw tab; the prompt is a pill at the bottom of the canvas with the keys it takes,
                        zoom bottom right, as-placed thumbnails bottom left. (A change to CR-10 for this document only:
                        the workbench keeps no tool strip.)
                   D-96 Copy on write for shared drawings: a shared or read-only drawing is a calm chip (*drawn by library
                        symbol … · shared · 9 parts*), not a warning; the first edit makes the part's own copy and says so
                        in a toast with Undo; *Edit the shared symbol* stays in the card's menu (replaces D-86's bar; P-04).
                   D-97 Pins without a drawing are offered a drawing: *Draw N pins* - one box, one drawing per group by the
                        I/O column (power, inputs, outputs, bus; spare pins not drawn), or by port; each generated drawing
                        is a function piece placed on its own page; groups can be renamed and pins dragged between them
                        (P-05; uses CR-15 and ADR 0021, no format change).
                   D-98 The pin grid is a real grid: lines, editable cells, sticky header, filter, grouping by drawing,
                        a *Drawn in* column with ✓ / ○, drag a row onto the canvas to place its point; *Symbol pin* is a
                        hidden column (P-06).
                   D-99 Properties are cards by meaning: the selection first (pin, graphic, drawing), then Component,
                        Electrical data (attribute names and units from `attribute-defs.json`, *Add a property* lists the
                        definitions for the category, required ones marked), and Advanced (tag prefix, licence, template)
                        collapsed (P-07).
                   D-100 New component is a two-pane dialog: type gallery with pictures (switching, loads and sensors,
                        wiring, electronics, other ways: blank, copy a part, from a pin list) and, beside it, the type's
                        options, maker, part number, library and a live preview with *You get* (drawings, pins, links,
                        what is left to fill); *Create* and *Create and place* (P-09). The Library page becomes a card
                        gallery with real thumbnails, filter chips (category, maker, pins, voltage, status), collections
                        (Favourites, Recently used, Needs attention), a detail pane with a large preview per drawing,
                        key data, Used in this project and primary actions; drag a card onto a page to place (P-10).
Reason:            The owner finds the S4 screens hard and ugly; the shots confirm ten concrete faults. The model, the
                   files and the edits (`PartEditSession`, `IPartEdit`s, `ComponentDraft`, `PartStarts`, `BoxDrawing`)
                   are right and stay; this CR changes screens, the shell's ribbon per document, and adds group drawing.
Affected items:    component-editor.md CE-02, CE-03, CE-10, CE-13, §5, §7, §9 (D-86), D-88; library.md LB-01…LB-10
                   (Library Manager layout); CR-10 (palette in the editor only); PLAN.md (a step R before S7).
Affected code/tests: Shell ribbon by document kind (Sdk `IDocumentKind`, `RibbonContexts`); Library module views
                   (`PartEditorView`, `NewPartDialog`, Library Manager views) and their view models (header, cards,
                   copy on write in `FunctionEdits`, group drawing over `BoxDrawing`, pin grid drag, attribute defs in
                   `AttributesSection`); Canvas label placement for pins; tests for each slice and new screenshots.
Slices (proposal): R1 shell ribbon per document + editor header (D-91, D-92) · R2 canvas look and pin labels (D-94) ·
                   R3 drawing cards + copy on write (D-93, D-96) · R4 palette and prompt pill (D-95) · R5 pin grid with
                   drag to place (D-98) · R6 Properties cards and attribute defs (D-99) · R7 draw N pins by group (D-97) ·
                   R8 New component gallery with preview (D-100) · R9 Library page gallery and detail (D-100). Each slice
                   ends with screenshots in docs/ui/shots/S4R for the owner.
Rework estimate:   About 3 500 lines (views and view models; group drawing and copy on write about 600 in `Editing`).
Decision (owner):  Approved 2026-11-15 ("ok, tiến hành"), with the palette exception of D-95. Decisions in §1.11; built as
                   step R (PLAN.md section S) before S7.

### CR-17  Studio look for the Library pages (cards, pills, one primary action)    Status: Approved
Requested by / date: owner, 2026-11-15 ("Trước tiên tham khảo file giao diện đang mở và sửa lại giao diện với style tương
                   tự ... Tham khảo thêm các ý tưởng của tôi và chọn hướng đi phù hợp với triết lý của DCAD"), with the
                   owner's mockup `docs/ui/schematic/dcad_automotive_electrical_library_part_studio_redesign.html` and a
                   brief of ideas (smart forking, unified studio, DIN 72552, keyboard-first, 4-stage flow).
Change:            A visual layer over the step R screens; no model, file or command change.
                   - Theme: studio keys in `ShellTheme.axaml` (light and dark) - page, card, primary #2563eb, strong
                     (slate), ok (emerald), warn (amber), neutral, and source tints (project indigo, user teal, base
                     slate); `Dcad.Modules.Library/Styles/StudioStyles.axaml` (cards, pills with a dot, tags, primary /
                     strong / outline / ghost buttons, chips, segmented switch, fields, tabs under a line, gallery cards).
                   - Library page: a white toolbar (Parts | Symbols switch, search with its icon, the quiet actions),
                     a status row (*All*, Complete, Needs attention, Partial, Draft - the categories are the tree's, so
                     the category chips go), cards with name and source pill, maker · category and pin count, the
                     drawing on a board, status pill and star; an inspector with source and status pills, the drawing,
                     *Place* (primary) and *Open in editor* / *Duplicate to edit* (strong), tabs under a line, the pinout
                     as a table with the pin kind as a tag.
                   - Component editor: header with status pill, revision tag, *Unsaved* pill, *Place to try* (outline)
                     and *Save* (primary); drawing cards and Properties as white cards on the page colour; *Add pins*
                     primary in the pin table; checks as pills.
                   - New component: tiles on boards, the type's questions in a soft panel, labels above fields, the id as
                     a tag, *You get* as a pill, *Create →* primary.
Ideas of the brief kept out (dcad's rules): the mockup's top bar with a mode switch and *New item* (the ribbon and document
                   tabs stay, CR-10, D-91); a wire / cable spec wizard (wire types are not library parts in the plan); a
                   DIN 72552 naming check and voltage / current fields (new checks and data - a later CR if wanted);
                   *Promote to global library* already exists (S6 promote). Already built: clone-and-edit of a read-only
                   part (*Duplicate to edit*, D-96 copy on write), part and drawings in one document (D-82), live checks
                   (D-92), *Save* / *Place to try*.
Affected code/tests: `ShellTheme.axaml`; Library module views (`LibraryManagerView`, `PartEditorView`, `NewPartDialog`) and
                   small view-model additions (`FilterChip.Tone`, `LibraryManagerViewModel.IsAllStatus` / `ClearStatus` /
                   `SecondaryActions`, source and status flags on rows and details, `PinRow.Function`); the D-100 chip
                   test; screenshots in docs/ui/shots/S4R.
Decision (owner):  Asked for 2026-11-15; built the same day, English and Vietnamese strings together. Waits for the owner's
                   look at the shots with the step R gate.

### CR-18  Build S8 (outputs) before S7 (drawing productivity)    Status: Approved
Requested by / date: proposed 2026-11-15 after the owner's gate of S2b, S4, S6 and R; owner: "Các thứ khác làm theo ý bạn đề
                   xuất. quan trọng nhất là trải nghiệm người dùng và tính linh hoạt của app khi mở rộng".
Change:            The order of section S becomes S8 → S7 → S9. No item, decision or slice of S7 or S8 changes.
Reason:            The owner put data structure and workflow before style. The outputs (report rows, BOM, wire list, PDF of
                   every page, Excel / CSV, wire numbering, CLI) read every part, device, wire and connector the schematic
                   holds; building them first shows a gap in the data while it is still cheap to fix, and before the
                   harness steps (U4) that live on the same data (wire CSA and colour, connectors and cavities, lengths).
                   S7 is drawing speed on a model that is already right; it loses nothing by coming second.
Affected items:    PLAN.md section S order (step table status, §4); nothing else.
Decision (owner):  Approved 2026-11-15 with the proposal ("làm theo ý bạn đề xuất").

### CR-19  Physical quantities, free attributes, and every text of a placed symbol placed and shown on its own    Status: Approved
Requested by / date: owner, 2026-11-20, from the S9 run: "các attribute thuộc tính của nó có thể add tuỳ ý lúc thiết kế;
                   mỗi 1 thông tin hiển thị ra đều cho phép kéo chuột để di chuyển độc lập (bao gồm cả số, tên của pin),
                   cho phép tuỳ ý hiển thị hoặc ẩn từng thuộc tính chứ không giới hạn ở 1,2 dòng"; and "các đơn vị vật lý ta
                   cũng phải có cấu trúc riêng chứ không thể ghi thẳng 12 A, 12 V".
Change:            1. **Quantities** (Core `Library.Quantity`, `Quantities`, `QuantityValue`), as IEC 61360 / ECLASS: a
                      quantity (current, voltage, power, resistance, capacitance, inductance, frequency, charge, energy,
                      time, length, area, temperature, mass, ratio) has its SI unit and the units a user types or reads
                      (mA, A, kA; mm², …; °C). A number attribute names its quantity, not a unit; its value is stored as an
                      invariant number in the quantity's unit (`"0.02"` for 20 mA; several values joined by `/`, as
                      `"12/24"` for a 12/24 V part) and shown with the unit that reads best, or the one the definition
                      prefers. A typed value is parsed with any unit of its quantity ("20 mA", "0,02 A", "20m"). The list
                      is code, open like `PartCategory` (a plugin may add one).
                   2. **Attribute definitions** lose `unit` for `quantity`; keys say what, not the unit (`ratingA` →
                      `rating` - a fuse's -, `ratedCurrentA` → `ratedCurrent` - a load's -, `powerW` → `power`, `capacityAh` → `capacity`; `coilVoltage`, `contactRating`
                      become numbers). The bundled library and the reference parts are converted once (no migrator, CR-04).
                   3. **Free attributes**: a part may carry its own definitions (`Part.OwnAttributes`: key, names, kind,
                      quantity) for keys no library definition has. The component editor adds one with a name (any
                      language), a kind and, for a number, a quantity; rows can be removed. The library definition wins
                      when both exist.
                   4. **Texts of a placed symbol** (replaces SY-14's one second line and the `dcad.ui.text.*` keys):
                      `SymbolInstance.Texts` maps a *text field* (Core `TextField`: `tag`, `description`, `part`,
                      `manufacturer`, `value`, `location`, `attr:<key>`, `pin.number:<port>.<pin>`,
                      `pin.name:<port>.<pin>`) to what differs from its default - shown or hidden, an offset, a rotation
                      (0° / 90°). Only differences are written. Defaults: the tag, the value of a templated part, the pin
                      numbers (Drawing ▸ pin numbers) and pin names of a generated box are shown, plus the fields the part
                      lists in `Part.ShownTexts`; a field sits at the symbol's anchor of its name (`label.<field>`), else in
                      a column under the tag in field order. Files written with the old keys are read into `Texts` once.
                   5. **On the page**: each text is picked and dragged on its own (a pin's number and name too; the body
                      drags the symbol); Properties ▸ *Texts* lists every field the device has, with a check to show it,
                      for one or many symbols; *Reset text positions*. The PDF draws what the page draws.
                   6. The generated box gives its pin names as anchors `pin.name:<port>.<pin>`, not as graphics, so they are
                      texts of the placed symbol like any other.
Reason:            A schematic is read from its texts; the user must be able to show what a reader needs (rating, voltage,
                   maker) and keep it clear of wires, as in EPLAN (property placements) and Capital. A value without a
                   quantity cannot be compared, sorted, checked or converted, so "12 V", "12V" and "12/24 V" were three
                   different strings; numbers in SI with a known quantity make reports, DRC and the harness (U4: wire
                   current, voltage drop) possible.
Affected items:    symbol-first.md SF-04, SF-05; schematic items SY-12…SY-14; component-editor.md §7 (Attributes, Template);
                   05-file-format.md (attribute defs, part `ownAttributes` / `shownTexts`, symbol `texts`).
Affected code/tests: Core `AttributeDef`, `Part`, `PartTemplates`, `SymbolInstance`, `SymbolTexts` (removed); IO mappers and
                   schemas; library/attribute-defs.json and parts; Canvas `SceneBuilder`, `DefaultSymbolGenerator`,
                   `SelectTool`; Schematic Properties; Library editor sections; golden files regenerated.
Slices:            **a** quantities, attribute definitions, free attributes (Core, IO, library data) · **b** `Texts`, text
                   fields, layout in the scene, pin names as anchors · **c** Properties ▸ Texts · **d** drag every text,
                   reset, rotation · **e** component editor: attributes rows, *Shown on the page*, anchors for any field ·
                   **f** docs, samples.
Decision (owner):  Approved 2026-11-20 ("Đồng ý, hãy thực hiện theo ý bạn. Quan trọng nhất là phải xây dựng cấu trúc sạch,
                   linh hoạt không bị gò bó trong tương lai"); the three open points as proposed: the part sets which texts
                   show, a symbol overrides; a free attribute has a name, a kind and a quantity; per text only offset,
                   shown and 0° / 90°.

### CR-20  Commands start from their buttons: no command typing for now, questions in dialogs, the tool in hand pressed    Status: Approved
Raised:            2026-11-20, owner's S9 run: "Hiện tại ta tạm thời off cách gõ lệnh vì chưa cần thiết. Các nút lệnh bên trên
                   như Place Device khi kích vào thì nên hiện ra dialog trực tiếp để chọn device ... Khi chọn công cụ thì
                   button tương ứng phải thành focus".
Change:            1. **Command input off by default** (`AppSettings.CommandLine`, Settings ▸ General ▸ *Command input*): `/`
                      opens nothing and nothing shows by the pointer; the one-letter shortcuts stay (CR-05). Turning it on, or
                      CAD-style typing, brings the input back as it was.
                   2. **A command's question is a dialog** while the input is off (App `CommandQuestionDialog` over
                      `CommandQuestionViewModel`): typed text with OK (empty = the command's default), or one button per
                      one-letter answer, named from its prompt (`[S]plice` → *Splice*); closing it cancels the command. Every
                      command keeps its one way of asking (`StepSession`, `IUiHost.Ask`) - the shell decides where it is asked.
                   3. **Place device picks from a list** (Schematic `Devices.DevicePickerDialog`): `PLACEDEVICE` with nothing
                      typed shows the devices - still to draw first, searchable by tag, description, part - and the chosen one
                      goes in hand; `PD K1 [coil]` still places by tag.
                   4. **The tool in hand is pressed on the ribbon**: Sdk `IUiHost.SetActiveTool` (default member) - the page
                      says which command's tool runs (`SheetEditorViewModel.ToolCommand`: PLACEPART, GROUND, RECTANGLE... as
                      picked), and the ribbon shows that command's items pressed after the command itself has ended.
Affected code/tests: Sdk `IUiHost`; App `AppSettings`, `MainWindow`, `CommandLineViewModel.Answer`, `CommandInputViewModel`,
                   General settings; Schematic `PageCommands` (PLACEDEVICE, GROUND), `SchematicPages`, `SheetEditorViewModel`.
Decision (owner):  Requested 2026-11-20 ("hãy kiểm tra và chỉnh sửa").

### CR-21  Text styles: height, font, colour, bold, italic and direction of every symbol text, at three levels    Status: Approved
Raised:            2026-11-21, owner's S9 run: "Text size, font, color của từng linh kiện cũng cần được quản lý, text cũng có
                   thể xoay theo hướng độc lập như linh kiện".
Change:            1. Core `TextStyle` (each member optional; `Over` fills from the level above), `TextFonts` (built in: Inter),
                      `TextColors` (a palette of eight). `SymbolText.Rotation` (four directions on the page, independent of the
                      symbol's; replaces `Vertical`) and `SymbolText.Style`; `Part.TextStyles` by field or kind;
                      `DrawingSettings.TextStyles` by kind (`TextField.Kinds`). `SymbolTextFields.StyleOf` is the one resolver:
                      symbol → part field → part kind → project kind → built in.
                   2. UI: right-click a text ▸ *Format this text…* (the selection, or every text of its kind); *Turn this text*
                      steps through the four directions; component editor ▸ *Text styles* (height and colour per kind);
                      Settings ▸ Drawing (the project's height per kind).
                   3. Fonts stay built in (the PDF and the page look the same on every machine; docs/08's one font exception).
                      Bold and italic are made from the regular face when the system has no such face of the built-in family.
                      A colour chosen is drawn as it is, on screen and paper; the default follows the theme.
Not in this CR:    a second built-in font (monospace) - a new font file and licence note in docs/08 first; free texts and
                   signal labels moving onto `TextStyle` (they keep their own height / bold / frame for now).
Decision (owner):  "Phần 1 làm theo bạn đề xuất" (2026-11-21): built-in fonts only, a chosen colour kept as is, heights from a
                   list or typed.

### CR-22  Text properties: a picked text turns with R, a double click opens its dialog; three built-in fonts, frame and mask    Status: Approved
Raised:            2026-11-22, owner: "các text hiển thị thuộc từng linh kiện cũng có thể nhấn R để xoay, click đúp vào thì hiển ra
                   dialog tuỳ chỉnh text. Tham khảo màn hình dialog tôi gợi ý, có cả khung preview".
Change:            1. Canvas: a click on a symbol's text picks that text (`InteractionState.PickedText`, a `TextPick` of the symbol and
                      the field; drawn in the selection colour; any new selection drops it). R / Space / ROTATE turn a picked text
                      instead of its symbol (`SheetEditorViewModel.TurnPickedText`).
                   2. A double click on a symbol's text opens *Text properties* (TEXTSTYLE; right-click ▸ Text properties…):
                      content (read only - it comes from the device and its part), font, height, bold, italic, direction (four, and
                      ↻ 90°), offset X / Y from its default place, colour, frame, mask, a preview drawn by the page's own renderer
                      with a wire under the text, and where it applies - this text, the same kind on the symbol, the same kind on
                      the page, or the project's look of the kind (Settings ▸ Drawing; direction and place stay per text).
                      *Reset to default* takes back the text's own look, direction and place. The header says where its look
                      comes from (its own, the component's, the project's, built in). One undo step each.
                   3. Core `TextStyle.Frame` and `Mask` (inherited like every member); `SymbolTextEdit` also sets `At` and has
                      `Reset` and `StyleOver` (a level above takes only the changed members). File: `"frame"`, `"mask"` in a
                      style (formatVersion 1, CR-04).
                   4. Fonts: `TextFonts` = Inter, Roboto Condensed (narrow), JetBrains Mono (monospace), all SIL OFL 1.1 with
                      Vietnamese, embedded in `Dcad.Canvas` unchanged with their licences (docs/08). The layout reserves each
                      font's width (`DrawingFonts.WidthFactor`); a masking text is drawn after everything else.
Not in this CR:    editing the content here (owner, 2026-11-22: read only); a 9-point anchor, underline / overline, keep-readable
                   (a text's direction is on the page, so it never reads upside down unless chosen); named text styles; colour by
                   layer (dcad has no layers); the smart-field buttons of the sketch (free texts, later).
Decision (owner):  2026-11-22: content read only; "thêm bộ font free vào cho DCAD"; the further members as the agent finds
                   useful ("chỉ cần bạn thấy cần thiết chuyên nghiệp thân thiện thì làm").

### CR-23  Locations: a list to set up, a company list for new projects, quicker to assign    Status: Approved
Raised:            2026-11-22, owner: "Phần Location hình như ta đang fix cứng 1 số khu vực" … "Chưa có phần thiết lập danh sách
                   location" … "Ok, tiến hành".
Discussed:         IEC 81346 (=function +location -product). For vehicle wiring a page is a circuit that runs through several
                   locations, and one ECU page drives many functions; a page-level location or function would be wrong for most
                   devices. Function (=) is left out (owner agreed: it repeats what signal names, channels and descriptions say);
                   location stays per device, and harness work (U4) will need it.
Change:            1. Locations dialog (Devices ▸ Project ▸ Locations, LOC): code and name edited in place (a new code takes its
                      devices, `RenameLocation`; a name `UpdateLocation`), the number of devices using each, removing one in use
                      asks where its devices go (another location or none) - one step.
                   2. A company list: *Use for new projects* keeps the project's list in the app settings
                      (`AppSettings.NewProject`, Core `NewProjectDefaults`, Sdk `IUiHost.NewProjectDefaults`); every new project
                      starts with it instead of the built-in nine; *Add the default list* adds the ones a project lacks.
                   3. New device offers the location the last new device took. Several devices take one location at once in
                      Properties (multi-select) or by pasting in the Devices table, as before.
                   4. DRC DATA007 (Info): a device with no location.
Not in this CR:    hierarchical locations (CAB.DASH), zone data for harness work (environment, temperature class) - with U4;
                   the function aspect (=).

### CR-24  Units: the project chooses how quantities and wire sizes read    Status: Approved
Raised:            2026-11-22, owner: "thiết lập các dạng đơn vị đo vật lý cũng chưa có, ví dụ công suất, dòng điện… hãy kiểm tra
                   và xem còn thiếu các tính năng gì cần thiết thì bổ sung luôn".
Found:             values are stored in base units and read in any unit (CR-19), but nothing let a project choose how they read;
                   `ProjectSettings.WireSizeDisplay` (mm² / AWG) was stored and never used - eight places wrote "mm²" by hand;
                   no °F.
Change:            1. Core `ProjectSettings.Units` (quantity id → unit; none = the unit that reads best), `DisplayUnits` (the
                      units offered per quantity: the usual SI prefixes, or the units a listed quantity has); the project's unit
                      wins over a library's `AttributeDef.DisplayUnit`. Attribute values, a derived part's value (on the page, in
                      Properties, in the BOM) read in it. Invariant `UNIT_UNKNOWN`. File: `settings.units`.
                   2. Core `WireSizes`: the one place a wire size becomes text or is read - mm² or the nearest automotive AWG
                      gauge (SAE J1128 sizes, ASTM B258 areas), typed in either (`0,5`, `0.5 mm²`, `20 AWG`, `1/0 AWG`); the
                      wire labels on the page, tooltips, Properties, the CSA combos and Wire properties follow the project's
                      choice. A size left as it was is not rounded to a gauge. Reports keep CSA as a number in mm².
                   3. °F for temperature.
                   4. Settings ▸ Units (project): wire cross-section mm² / AWG, a unit per quantity, *Use these units for new
                      projects* (with CR-23's defaults).

### CR-25  The app's dialogs and Properties made professional    Status: Built 2026-11-23
Raised:            2026-11-23, owner: "rà soát … cách thao tác, vẽ, tùy chỉnh thuộc tính … chỗ nào cần thay đổi để thân thiện
                   người dùng hơn. Tham khảo các dialog của các phần mềm chuyên nghiệp … lên kế hoạch chi tiết, tự review ý
                   tưởng, chỉnh sửa lại sau đó code theo trình tự".
Found (review of   1. The title block on screen shows "PROJECT", "DCAD", "001", "Page 1 / 1": the base layer draws the frame
the real screens): without the project (`BaseLayerCache`); the PDF has it.
                   2. Properties: the wire CSA reads and takes a bare mm² number (CR-24 missed it).
                   3. Device / Wire properties dialogs are a second copy of the Properties fields with fewer of them and their
                      own mistakes (Location typed with "=CABIN", CSA empty for 70 mm², "Wire {0}" in English).
                   4. Properties knows two editors only (text, drop-down): Yes / No drop-downs, X / Y without a unit, free
                      text where the project already has the values (signal, twist, shield); no collapsing; the symbol's
                      device repeated; *Assign part…* on a device that has one.
                   5. Dialogs have no common look: default 24 px tabs, grey OK / Cancel, no Apply, empty space.
                   6. Devices table: larger type than the app, Part cut, a nameless column, no filter, no grouping.
                   7. Settings: app and project pages mixed, no search, opens at 640 × 420 and cuts its text.
Self-review of the first plan (what changed and why):
                   - "Rebuild the four property dialogs by hand" → dropped: a third copy of the same fields is how finding 3
                     happened. One Properties dialog in the shell over the same contributions instead (D-109).
                   - "A … button field that opens a picker" → dropped: the only candidates (wire ends) are read-only on
                     purpose (changing an end is rewiring); no other field needs it now.
                   - "Per-column filters in the tables" → one filter box over all columns, grouping by location and a
                     column chooser: finding a device fast is the need; per-column filter UI is heavy for little more.
                   - "Hide the drawing groups of the ribbon over a table" → dropped here: the ribbon is generated from its
                     spec; the commands already say "open a page". Properties no longer shows the page's sheet over a table.
                   - Page and Project properties keep their own pages (title block, revisions, variables are tables, not
                     field rows); they only take the common dialog look.
                   - The Wire / Device dialog bugs of finding 3 are not fixed one by one: the dialogs are replaced (step 3).
Change, in order:  1. Bugs: the title block on screen from the project (as printed); the CSA field through `WireSizes`.
                   2. Property editors (D-110): Sdk `PropertyField.IsToggle` (check box; mixed = indeterminate),
                      `Suggestions` (an editable drop-down of the project's values), `Unit` (shown after the value);
                      sections fold (remembered per title for the session); read-only values as text; the symbol section
                      drops its device row; the part action says *Change part…* when the device has a real part.
                   3. Dialogs: one look (`Classes="dialog"`: header with title and detail, left page list, footer with a
                      primary button, OK / Apply / Cancel). The shell's Properties dialog (D-109) replaces Device properties
                      and Wire properties; Page and Project properties take the look.
                   4. Devices table: the app's type size, columns sized to content, the nameless column named, a filter box,
                      group by location, a column chooser.
                   5. Settings: pages grouped *Application* / *This project* (`ISettingsPage.Scope`), a search box, a larger
                      window.

### CR-26  One place to restyle the app    Status: Built 2026-11-23
Raised:            2026-11-23, owner: "dialog vậy tạm được rồi. bạn hãy làm code để sau này đổi style đơn giản".
Found:             47 view files wrote their own font sizes, opacities or colours (Red, #C00000, #C0392B, #555555); every
                   dialog laid out its own header, footer, margins and button sizes.
Change:            D-111. Tokens (`ShellTokens.axaml`), semantic classes (ShellStyles), `DialogFrame` + `DialogTheme.axaml`;
                   all 26 dialog windows of the shell and the Schematic module moved onto the frame (Properties,
                   Settings, Page / Project properties, Locations, New page, New device, Wire colours, Renumber, Retag,
                   Find and replace, Paste multiple, Pin / Device pickers, Device locations, Change part, Part / Symbol
                   selection, Text properties, New project, Export PDF / tables and the prompts); `NoHardCodedStyleTests`.
                   Locations: the dialog says what a location is and where a device takes one.
Not in this CR:    the shell chrome (main window, ribbon, welcome page) and the Library module (StudioStyles, CR-17) keep
                   their own sizes for now.

### CR-27  dcad's own icons: CAD meanings, in colour    Status: Built 2026-11-23
Raised:            2026-11-23, owner: "làm lại bộ Icon chuyên nghiệp hơn, màu sắc hơn … các Icon phải phù hợp với phần mềm CAD
                   chứ không phải lựa chọn icon phổ thông. Ví dụ location ta đang dùng biểu tượng hệt như định vị trên Map".
Found:             116 one-colour Material Symbols, chosen by look-alike name and shared across meanings (one icon for
                   "Grid" and "Wire numbers", a map pin for Locations, a memory chip for Place device).
Change:            D-112. 162 icons drawn for dcad (docs/ui/tools/dcad-icons.mjs, MPL-2.0): devices, parts (chips), IEC
                   symbols (a contact), wires between pins, splices, ground in green / yellow, off-sheet arrows, signal
                   labels, CSA as a conductor cross-section, twisted pairs, shields, cable markers, pages with title
                   strips, reports, the library; Locations = a vehicle split into zones with the IEC 81346 location sign
                   "+". A corner badge says the action (add, delete, edit, sync, import / export, renumber). Every command
                   of the Schematic, shell and component-editor ribbons, the backstage, the document kinds and the panel
                   tabs takes one by its id. Role colours per theme (ShIcon*Brush), disabled = grey.
Not in this CR:    the HTML mockups under docs/ui still draw icons with the Material web font (their names no longer
                   match); the Library module's own glyphs (tree, cards).

### CR-28  Owner's review of CR-25 / CR-27: clipped labels, Pins shown, panel padding, positions, wire colours    Status: Built 2026-11-23
Raised:            2026-11-23, owner: large ribbon labels lose their descenders ("New page"); "Pins shown" is complicated and
                   unclear; the side columns' content runs past their edges; X / Y are free real numbers - quantise to
                   0.5 mm?; a wire colour should be picked from a list, and two-colour wires are missing; Signal name,
                   Twist group, Shield group, Wire type and Match properties are not understood.
Change:            1. Large ribbon labels take their natural line height (the button is 68 high).
                   2. Pins shown (SR-SYM-06, PINS) opens a list of the pins of the device with check boxes, each with its
                      name, its wires and the pages that draw it already; All / With wires / Not drawn elsewhere / None;
                      one undo step (SetSymbolPins). No PORT.PIN typing.
                   3. The side columns' content has a padding token (ShPanelPadding) clear of the edges and the scroll bar.
                   4. A typed X / Y lands on 0.5 mm (OnPositionStep; the pins of library symbols are on 2.5 mm); positions
                      read with up to 2 decimals. Dragging still snaps to the grid / objects as before.
                   5. Wire colour and Stripe are drop-downs of the colour table with swatches (PropertyField with Choices
                      and Swatches); a two-colour wire is a colour with a stripe, stored "YE/GN" as before.
                   6. Fields say what they are for: PropertyField.Hint (an info mark and a tooltip) on Signal, Twist group,
                      Shield group, Wire type, Marker text, Number locked, Routing, Location, Parent; Wire type suggests
                      the wireType parts of the library.

### CR-29  Owner's review of CR-28: the colour box empties, Ground asks a question, the ribbon does not say how    Status: Built 2026-11-23
Raised:            2026-11-23, owner: after a Stripe is picked the Colour box shows empty (the wire is right); inserting a
                   ground symbol opens a question that confuses ("how do professional vehicle tools do it?"); "I still do
                   not know how to use the tools on the ribbon".
Change:            1. A field rebuilds its swatch list only when the palette changes, and tells its drop-down the selected
                      swatch after every refresh (a new list made the ComboBox drop its item).
                   2. GROUND / GND puts a ground symbol in hand at once, with no question - as EPLAN and Capital place a
                      ground / potential symbol straight from the ribbon. It belongs to the ground point used last, else
                      the first, else a new one (GND1) that the first click makes in the same undo step (nothing is left
                      behind on Esc); `GROUND <tag>` picks or makes another; Enter repeats; each further symbol of the
                      ground point gets a pin of its own as before (GroundPlacement).
                   3. Every bound Schematic ribbon item has a tooltip that says what it does and how to use it, under its
                      name and shortcut (RibbonTip): the texts are in `docs/ui/schematic/schematic.help.js` (en, vi),
                      generated into SchematicRibbon(.vi).resx as `<item key>_Help`; a contribution gives help the same
                      way, by a `_Help` label key.

### CR-30  Values to pick instead of typing; the ground point asked after placing    Status: Built 2026-11-23
Raised:            2026-11-23, owner: typing commands is off - "/" should open a box to type a command (it does, CR-05);
                   Ground should ask after the symbol is placed whether it makes a new ground point; commands that ask for a
                   tag or other information the project already has should offer a drop-down list instead of exact typing.
Change:            1. Sdk `CommandValue(Value, Detail)`; `ICommandContribution.Values(host)` = what its argument or question
                      takes; `IUiHost.Ask(command, prompt, values, answer)` for a question with values. The shell offers them:
                      the "/" box lists the values of the waiting question (and after "COMMAND "), narrowed as you type;
                      the question dialog lists them under its text box (type to narrow, click to pick, double click = OK).
                      Nothing is picked while nothing is typed: Enter keeps the question's default. Typing another value
                      still works.
                   2. Values given: GROUND (ground points, how many symbols), PLACEDEVICE (device tags, unplaced first),
                      SIGNALNAME and a label's signal (signal names), WIRECOLOR (colour table), SHIELD (shield groups),
                      GOTOPAGE (pages).
                   3. GROUND: the symbol is placed at once (CR-29); when the project already had ground points, the first
                      click then asks which ground point it is on - Enter keeps the one shown, the others and a new one
                      (next free tag) are listed, a typed name makes that one. Another answer places it again for that
                      ground point, in the same undo step (SheetEditorViewModel.PlaceGroundAgain). A brand-new first ground
                      point, and GROUND <tag>, ask nothing.

### CR-31  ECU pinout, I/O list and Networks tables (SR-DEV-10…12, M6-T8 schematic scope)    Status: Built 2026-11-23 (owner: "Ok, làm như bạn đề xuất")
Raised:            2026-11-23, after CR-30: what to finish next in the Schematic. v1 is automotive with ECU I/O and CAN / LIN
                   (ADR 0015); the three tables are the engineer's daily tools and the last big unbound ribbon items.
                   Owner: a professional experience first, a clear layout, and room to extend and customise.
Design:            Three document tabs like the Wires / BOM tables, one look:
                   a. **I/O list** (`schematic.iolist`, SR-DEV-11): every channel of every controller (a device whose part
                      has I/O channels), grouped by controller. Columns: Pin, Channel, Kind (configured; a drop-down of the
                      kinds the channel supports), Signal, Load (device; found from the wiring when not set), Load A,
                      Rating A, Status (OK / Over rating / Kind not supported / Free) as a coloured pill. Filter chips All /
                      Used / Problems and a search box. Kind, Signal, Load, Load A and Notes are edited in the cells
                      (AssignIo, one undo step per edit, paste of many rows = one step).
                   b. **ECU pinout** (`schematic.pinout`, SR-DEV-10): master / detail - the controllers on the left (with
                      used / total pins), the selected one's pins on the right grouped by connector: Pin, Name, Channel,
                      Kind, Signal, Wire, CSA, Colour, Goes to (far end TAG.PORT.PIN), Pages. Chips All / Wired / Free.
                      Double click shows the pin on its page.
                   c. **Networks** (`schematic.networks`, SR-DEV-12): master / detail - networks on the left (New, Delete);
                      on the right the network's fields (name, kind, bit rate, data bit rate for CAN FD, max stub), its
                      members (device, high / low pin from the device's bus pins, terminated), a drawn bus line with the
                      members and terminators, and its checks (BUS001…003) in words.
                   Shared: the rows are built in Engine (`Dcad.Engine.Electrical`: IoList, Pinout, NetworkCheck - the one
                   place for a channel's load and status; ELEC003 / ELEC004 / BUS rules use it), as report tables
                   (`ReportIds.IoList`, `Pinout`, `Networks`) so Export tables, CSV / Excel and `dcad-cli` get them
                   free; columns can be hidden and the choice is remembered per table; a status reads the same in
                   the table, its tooltip and DRC.
Not in this CR:    Excel import of pinouts / I/O lists (M6-T3 column mapping), Networks auto-detection from wiring,
                   Ethernet topology. A load's current comes from `ratedCurrent` (CR-19); fixes ELEC003 still reading the
                   pre-CR-19 key `RatedCurrentA`.
Slices:            a Engine + rules (test first) · b I/O list · c ECU pinout · d Networks · e ribbon, navigator,
                   help, export, screenshots. Built: `Dcad.Engine.Electrical` (IoList, Pinout, Networks - a load is
                   found from the wiring only for an output or a sensor supply), `Dcad.Modules.Schematic.Electrical`
                   (`ProjectTableViewModel` - the base of a project table tab -, the three tables, `BusDiagram`),
                   ShellStyles `Border.pill` (ok / warn / err), `RadioButton.chip`, `DockPanel.tableBar`,
                   `TextBlock.emptyState`; commands IOLIST, PINOUT, NETWORKS; Excel sheet names read "/" as "-".
                   Column layout (owner: "Làm luôn cr31 đi"): `Electrical.TableLayout` - a Columns… chooser (a check box per
                   column, *Default layout*) and the hidden columns, their order and widths kept per table in the module
                   settings (`table.<id>.layout`); used by the I/O list, ECU pinout and Devices tables (the Devices chooser
                   of CR-25 now remembers). BUS001 reads `Networks.Check`, the check the Networks table says.

### CR-32  One signal name, drawn; page shapes that can be edited; duplicate ribbon items    Status: Built 2026-11-23 (owner: "ok, làm như bạn đề xuất")
Raised:            2026-11-23, owner's review: "Off-sheet end" and "Continue off-sheet" are one tool under two names; "Signal
                   name" and "Signal label" are two ways to the same thing, and a signal name set on a wire was not drawn and
                   could not be taken away (no "None"); Wire type, Shield group, Marker text have no visible effect; the page
                   shapes (rectangle, ellipse ...) could not be resized or deleted.
Design:            a. **One signal name.** The name lives on the wire (`Wire.SignalName`); a label attached to the wire is
                      where it is drawn. Every edit goes through `Pages.SignalNames.Set` - Properties (wire and label),
                      the Wires table, LABEL, SIGNALNAME, EDITTEXT: the wire takes the name, its labels are renamed, and
                      each page that draws the wire with no label of it gets one beside its longest leg. "(none)" (Sdk
                      `PropertyField.Clearable`) takes the name and its labels away; deleting the last label of a wire
                      takes its name away (`SignalNames.AfterLabelsRemoved`). A name does not connect wires (the old
                      tooltip said it did); Off-sheet does. Insert ▸ Signal name and Wiring ▸ Signal name are one item
                      (LABEL: the selected wires at once, else the wire clicked next).
                   b. **Show / hide**: `DrawingSettings.ShowSignalNames` (project, print too; default on), View ▸ Signal
                      names (SR-VIEW-12, `SIGNALNAMES`), Settings ▸ Drawing. Hidden, the names stay in the tables.
                   c. **Same tool, same name**: Wiring ▸ Off-sheet end (SR-WIRE-02) is named as Insert's.
                   d. **Not offered until they do something**: Shield group (SR-WIRE-15, Properties field), Cable marker
                      (SR-WIRE-16), Marker text (Properties field) - kept in the file, back with the cable work
                      (SR-WIRE-16, multi-core and shielded cables). SHIELD stays a typed command.
                   e. **Page shapes**: a selected line / rectangle / ellipse / circle / polyline shows grips
                      (`Dcad.Canvas.Rendering.ShapeHandles`): a corner resizes with the opposite one fixed, an end or a
                      point moves alone, on the grid / snap; Del deletes shapes; an unfilled shape is picked on its edge
                      only, so a frame drawn round a group does not catch the clicks inside it. Shapes are for frames
                      (a dashed box round an ECU's inside or a module), separators and notes on the drawing - no
                      electrical meaning.

### CR-33  Product name: DCAD One    Status: Built 2026-11-24 (owner: "Chốt")
Raised:            2026-11-23, owner: "DCAD" is shared with other (non-electrical) parties. Searched the web: no registered
                   trademark for software named DCAD; the same word is used by EPCPROMAN's piping drafting SaaS, a web agency
                   in Serbia ("Dcad Design") and an MIT group. Names tried and dropped: DiCAD (DICAD Systeme GmbH, Cologne,
                   CAD since 1987), KDCAD, DCAD# (URLs, search and ACadSharp), DCAD Electrical (DDScad Electrical).
Decision:          Brand **DCAD** (logo, short name), product **DCAD One** - "one model, from schematic to harness";
                   subtitle "Automotive wiring design". Shown in: title bar, Welcome, About, recovery message, output source,
                   PDF creator / producer, report info, README. NOT renamed: the `.dcad` project folder (a brand extension,
                   no other software found using it), `dcad-cli`, `Dcad.*` namespaces, the executable `Dcad.exe`, the
                   `%AppData%/dcad` settings folder, library namespaces. Before a public release: check `dcad` domain /
                   GitHub name and the official registers (WIPO, EUIPO, USPTO, IP Vietnam; classes 9 and 42).

### CR-34  Page templates: managed, created and designed per company (TB-04, TB-11, TB-13)    Status: Approved 2026-11-24 (owner: "Có cần Logo, mọi thứ khác như bạn đề xuất"); T1, T2, T3 built 2026-11-24; the block model and the order after T3 are replaced by CR-35
Raised:            2026-11-24, owner: "làm phần quản lý, tạo template". A page template is the paper, margins, zone grid and
                   the title block. Today the title block is drawn by code (`Renderer.DrawTitleBlock`, 180 x 40 mm), so a
                   template cannot say what it holds; there are 11 shipped templates, no user templates, no screen to manage them.
                   The owner asked that a company can design its own template freely, e.g. a revision history with each
                   revision's description.
Decision:          1. A template holds **blocks** placed anywhere on the page (main title block, revision table, logo cell, notes...).
                      A block is a grid of **cells** (rectangle, merge, border, caption, `{variable}` expression, font size,
                      alignment, or a logo image). A **repeating table** block takes rows from a project source - first the
                      project `revisions` (Rev, Date, Author, Description), then the sheet list - with a row limit, growth
                      direction and "latest N". Columns are expressions, so one mechanism serves any table.
                   2. The built-in 180 x 40 title block becomes the shipped template data and must render **identical** to today.
                      Paper, margins and the zone grid keep their geometry (cross-references depend on it).
                   3. Templates are library items (user folder, shared by projects, import / export); a project that uses one
                      **embeds a copy** (like parts), so it opens right on another machine. `formatVersion` stays 1 (CR-04);
                      `project.schema.json` is updated.
                   4. A management page (cards with preview, filter): New, Duplicate, Edit, Delete (blocked while used, with the
                      page count), Set as default, Import / Export. New by form first (paper, margins, zones, title block
                      size, a shipped layout), then the visual editor.
                   5. Logo needs Image (CORE-B6), built before the visual editor.
Order:             T1 blocks / cells / repeating tables as data, renderer, shipped templates unchanged; T2 template library +
                   embedding; T3 management page + new by form; Image (CORE-B6); T4 visual block editor (drag, resize, cell
                   properties, preview with project data, Undo, checks); T5 change template with the "N items leave the frame"
                   warning (TB-12), default for new projects (TB-13); T6 cover and contents pages (TB-10).
Not here:          project-wide templates (units, locations, libraries) - NewProjectDefaults already covers part of that.
T1 built:          Core `Model/Pages` (`PageBlock` > `CellBlock` / `TableBlock`, `StandardTitleBlock`, `SheetTemplate.Blocks` /
                   `EffectiveBlocks` / `BoundsOf` / `BlockAt`); Canvas `Rendering/Blocks` (`BlockContent` - the one place a cell's
                   text is made, `{a|b}` = first with a value, `{page}`, `{caption.X}`, `{row.x}` -, `IBlockTableSource` /
                   `BlockTableSources`, `IPageBlockPainter` / `PageBlockPainters`); IO `SheetTemplateMapper` + `PageBlockMapper`
                   (`kind` = cells / table; the template's file form lives there, T2 reuses it). The shipped title block renders
                   byte-identical to the old drawing (checked on all 11 shipped templates before `DrawTitleBlock` was removed).
                   Extend by adding a block type (subtype + painter + DTO/mapper case) or a table source - nothing else changes.
T2 built:          Library folders hold `templates/<namespace>/<name>.json` (`TemplateFile`, schema `template.schema.json`; the
                   template's file form is `SheetTemplateMapper`'s, shared with project.json); `LibraryStore` loads them with
                   the same priority / shadowing rules as parts; `ILibraryService.Templates` / `SaveTemplate` / `DeleteTemplate`
                   (default members, so other services need nothing); `TemplateValidator` refuses what cannot be drawn; packages
                   carry templates; two bundled templates with a revision history table (`dcad/a3-landscape-revisions`, `a4-`).
                   A page takes a template from the project, else a library, else the shipped ones and puts a **copy** into the
                   project (`Pages.PageTemplates`); a later change of a library never reaches a finished drawing by itself.
T3 built:          Page `TEMPLATES` (document kind `library.templates`, ribbon Library ▸ SR-LIB-13) in the Library module,
                   `Templates/`: `TemplateCatalog` (project + libraries + shipped merged by id, pure), `TemplateOperations`
                   (save / remove from project / delete from library / set default / use library version / import / export, each
                   returns the refusal as a sentence), `TemplateDraft` (the form's data and rules; a template whose blocks the
                   form cannot say keeps them), cards with a picture (`Dcad.Canvas.Avalonia.TemplateThumbnail`), the New / Edit
                   form with a live preview. Next: Image (CORE-B6), then T4 (visual block editor), T5, T6.
Review of T1-T3:   fixed - Edit starts from the copy of the place it saves to (`TemplateOperations.EditedCopy`), a taken id is looked up in
                   every source (`SourcesHavingTemplate`), names of other languages and a non-preset paper name survive the form,
                   `TemplateValidator` checks a block's place and caps a table at `TableBlock.MaxRows` (the painter caps it too),
                   `SetSheetTemplate` refuses what cannot be drawn, the standard title block is made once per size, a thumbnail has
                   a bounded size, a library copy in a project carries no `SourceLibrary`. Known limits, kept on purpose: the
                   block kinds and table sources are closed lists (a file with an unknown `kind` is refused as a whole, as any file
                   of a newer format is; plugin-made kinds need an Sdk registry, a later CR); inside a block, coordinates and
                   sizes are millimetres named `x` / `y` / `width` / `height`, a block's placement and a table's metrics carry `Mm`.
Superseded:        CR-35 (2026-11-24) replaces the block / cell / table model of T1 and the order after T3. What stays: the file
                   and library mechanics (folders, priority, shadowing, packages, service members), the project's own copy, the
                   management page, the thumbnail renderer, the validator idea, the review fixes.

### CR-35  Plot frames, the EPLAN way: page format, title block and drawn elements    Status: Approved 2026-11-24 (owner: "ta sẽ làm như Eplan", "Bắt đầu làm bước 1")
Raised:            2026-11-24, owner after T3: the template form only *declares* a frame, it does not let a company *design* one;
                   "tôi muốn sửa mọi thứ theo cách của eplan dùng cho Plot Frame". Two more asks: tell the title block apart from
                   the page size / rows / columns, and later fill the latest N revisions into the title block automatically.
Name:              **Plot frame** (Khung bản vẽ) is what EPLAN calls the frame of a page - border, reference grid, title block and
                   everything else printed on the page. "Template" is already taken twice (EPLAN's project template `.ept`, and
                   dcad's `PartTemplate`), so it is no longer used for this. UI, docs and code say Plot frame; "template" is kept
                   free for a project template (a later CR). The format is not released, so the names change in place (CR-04).
Decision:          1. **Three things, each edited in its own place.**
                      - *Page format* - paper size and orientation, margins, border line width, the **reference grid** (columns and
                        rows: count, equal or listed widths, labels A B C / 1 2 3, start side, label height, ticks). Parameters only,
                        nothing is drawn by hand. Part of a plot frame.
                      - *Title block* - its own library item (`titleblocks/<ns>/<name>.json`) with its own size (width x height) and
                        drawn elements. One design serves A4, A3, A2; it is drawn once.
                      - *Plot frame* (`plotframes/<ns>/<name>.json`) = one page format + title block placements (a title block id,
                        the corner of the drawing area it sits against, an offset) + free elements (logo, notes, decoration).
                   2. **Elements are graphics, not cells.** One list of drawn elements, EPLAN's set: line, polyline, rectangle,
                      circle, arc, text, image. A **text** holds a string that may contain `{expression}` parts (`Rev {Revision[1].Rev}`);
                      plain text is a text with no braces, so there is no second "placeholder" type - the Placeholder tool only
                      picks the expression and makes a text. Style = stroke (width, dash, colour), fill, and for text font (only the
                      embedded fonts), height, bold / italic, alignment (nine points), rotation, and a maximum width with shrink or wrap.
                   3. **Table / cell blocks go away** (T1's `CellBlock`, `TableBlock`, `BlockTableSources`, `{row.x}`). A revision
                      history is rows of texts with indexed expressions: `{Revision[1].Rev|Date|Author|Description}`, `[1]` = newest,
                      empty when the project has fewer. Later (with revision management, a CR of its own) a **repeating element**
                      (source, latest N, direction) is added to the element list and replaces hand-made rows; nothing now blocks it.
                   4. **One coordinate convention:** millimetres, origin at the lower-left corner of the paper (of the title block for
                      its elements), y up - the page's own world. Placing a title block is a plain translation; no y flip anywhere.
                   5. **A project keeps copies** of the plot frame *and* of the title blocks it uses (like parts), so it opens right
                      on another machine; a library change reaches a drawing only through "Update from library". The project's copy
                      always wins. The library file may reference a title block by id; the project copy is self-contained.
                   6. **The standard ISO 7200 block is data**: a shipped title block (180 x 40) of lines and texts, drawn byte-identical
                      to today (checked on all shipped frames before the old code is removed). Shipped plot frames refer to it.
                      The reference grid keeps its geometry and zone names, so cross-references (`sheet.zone`) do not change; they
                      read the grid through one API.
                   7. **The editor is a drawing editor** (a document kind of the Library module, contextual ribbon tab, canvas in mm
                      with grid and snap, Properties column, structure list). Tools are state machines like the component editor's
                      (`Editing/DrawTools`): Line L, Rectangle R, Circle C, Arc A, Polyline P, Text T, Placeholder F, Image I, with typed
                      length / angle, Shift = ortho, Esc ends. Select / window / crossing, grips, move, nudge by grid step, copy,
                      duplicate, copy with a step (rows of a table), rotate, mirror, align, order, lock, Undo / Redo. Snaps: grid,
                      end, middle, centre, intersection, border. Every edit is a named `IFrameEdit` on a `FrameEditSession` (one undo
                      step each); nothing edits a plot frame any other way. A new plot frame starts from a blank page or a shipped one.
Extension rules:   An element kind is one registry entry bundling: model record (Core), file form (IO), painter + bounds + hit test + grips
                   (Canvas), property fields and tool (Library module). Adding a kind touches no existing kind. An expression field
                   (`Revision`, `Project`, `Sheet`, ...) is one resolver entry, listed in the Placeholder picker with a sample value.
                   Core / Canvas know no editor; the editor knows no file format; the management page knows neither. Limits (element
                   count, coordinate range, image size) live in the validator, not in the tools. The kinds and fields are closed lists
                   for now (an unknown `kind` refuses the file); a plugin registry is a later CR.
Glossary:          English is the default and primary UI language (the vi satellite follows); code, docs, files, commands are English.
                   *Page format* (vi Khổ trang; `PageFormat`): paper size, orientation, margins, border, drawing area, **reference grid**
                   (columns, rows; each cell a **zone**, named like C4). *Title block* (Khung tên; `TitleBlock`, `titleblocks/`).
                   *Plot frame* (Khung bản vẽ; `PlotFrame`, `plotframes/`): a page format + title block **placements** (corner + offset)
                   + **elements**. *Element*: one drawn thing (line, polyline, rectangle, circle, arc, text, image). *Placeholder*: the
                   tool and picker that insert a `{expression}` into a text. Not used: "page setup" (printing in CAD), "sheet format"
                   (`Sheet` is a drawing page in the code), "template" (see Name). In the vi UI the main label may carry the English
                   word, "Khung bản vẽ (Plot frame)", because Khung tên and Khung bản vẽ sound alike.
Names old -> new:  `SheetTemplate` -> `PlotFrame`; `Sheet.TemplateId` -> `PlotFrameId`; `ProjectDocument.SheetTemplates` -> `PlotFrames`;
                   project.json `sheetTemplates` / `templateId` -> `plotFrames` / `plotFrameId`; library `templates/` -> `plotframes/` and
                   `titleblocks/`; `ZoneGrid` -> `ReferenceGrid`; `TemplateValidator` -> `FrameValidator`; `ILibraryService.Templates` /
                   `SaveTemplate` / ... -> `PlotFrames` / `SavePlotFrame` / ... plus `TitleBlocks`; `Pages.PageTemplates` -> `PlotFrames`;
                   module `Dcad.Modules.Library/Templates` -> `PlotFrames` (+ `TitleBlocks`); commands `TEMPLATES` / `TPL` / `NEWTEMPLATE` ->
                   `PLOTFRAMES` / `PF` / `NEWPLOTFRAME` (+ `TITLEBLOCKS`); document kind `library.templates` -> `library.plotframes`; resx
                   keys and ribbon SR-LIB-13 text follow. `PartTemplate` is untouched (a different thing).
Order:             1 this CR; 2 model + file form + shipped data (elements, page format, title block, plot frame; `CellBlock` and
                   `TableBlock` removed; the rename above; golden files regenerated); 3 Image (CORE-B6); 4 editor shell + page format
                   panel (reference grid generated); 5 basic tools (line, rectangle, text, placeholder) + select / move / properties /
                   undo; 6 the other tools + modify commands; 7 title block editor, insert into a plot frame, two-tab management page;
                   8 change-frame warning (TB-12), default for new projects (TB-13), cover and contents pages (TB-10). Each step: related
                   tests, `/code-review`, then a report; the full suite at the end of the big steps.
Step 2 built:      Core `Model/Frames` (`PlotFrame` = `PageFormat` + `ReferenceGrid` + `TitleBlockPlacement`s of `TitleBlock`s + `FrameElement`s:
                   `LineElement`, `RectangleElement`, `TextElement`; `FramePen` with a colour role; `StandardTitleBlock`, `RevisionHistoryBlock`,
                   `FrameValidator`); Canvas `Rendering/Frames` (`FrameContent` - `{a|b|'text'}`, `{Revision[n].Rev|Date|Author|Description}`,
                   `{page}`, `{caption.X}` -, `IFrameElementPainter` / `FrameElementPainters`, `FramePaintContext`); IO `PlotFrameMapper` +
                   `FrameDtos`, `plotframes/` library files, `LegacyPlotFrames` (old keys, flat frames and `template` read once). The
                   eleven shipped frames render pixel-identical to the cells of CR-34 (checked on every one before the old code went). A
                   title block is held as a copy inside each plot frame; the `titleblocks/` library kind and "Update from library" come with
                   step 7. `CellBlock`, `TableBlock`, `BlockTableSources`, `{row.x}` are removed. Codes are `FRAME_*`.
Review of step 2:  fixed - a library or file of the template time (`templates/`, `{ template }`) is still read, a frame is checked when a
                   project is read (`FrameValidator.ValidateForLoad`), every element kind says its own `Corners` / `StyleProblem` (a new
                   kind needs no validator change), the form owns title blocks by what it says (not by every rounded decimal), a kind this
                   dcad does not know is a `ProjectFormatException`, a cross-reference zone is read on the drawing area as the page draws it,
                   at most 26 grid rows (a row is a letter). Kept on purpose: CR-34's cells and tables have no equivalent and are dropped
                   when an old frame is read (nobody could design them before this CR); the old command names `TEMPLATES` / `TPL` /
                   `NEWTEMPLATE` have no alias (the word is kept free for a project template); a project holds a full copy of every frame
                   it uses, the standard block included (step 7 makes the copy a reference to the library's title block).
Step 4 built:      Library module `PlotFrames/Editing` (`IFrameEdit`, `FrameEdits`, `FrameEditSession` - undo / redo of named edits, dirty,
                   read-only, as the part editor's session) and `PlotFrames/Editor` (`FrameEditorSections` - the Properties column is a
                   table of `FrameField`s, so a field or a section is added there and no window changes -, `PlotFrameEditorViewModel`,
                   `PlotFrameEditorView`, `PlotFrameEditorOpening`, document kind `library.plotframe`, command `EDITPLOTFRAME <id>`, the
                   Design button of the page of plot frames). Page format only for now; the elements, tools and the title block editor
                   plug into the same session and table (steps 5 to 7). Image (step 3) is deferred: it is a project asset store
                   (CORE-B6: `assets/<sha256>.<ext>`, a binary file kind, the library and packages) and is built with the first tool that needs it.
ADR 0022:          (2026-11-25) the free drawing tools, snaps and primitive geometry move out of the component editor into the shared
                   kit `Dcad.Drawing` (Core only; every module may use it); CR-35's elements become primitives and the plot frame and title
                   block editors are its hosts (D2, D3). D1 built: the kit, `DrawingStrings`, `Dcad.Drawing.Tests`, the architecture rule.
Step 5 built:      (2026-11-25, ADR 0022 D2a' + D2b) elements are drawn on the page: tools line, rectangle, text (L, B, T), select,
                   window, drag, nudge, R / M, Del, through the shared drawing controller; every gesture is one named step of the
                   session. The frame's rules are the host's (`FrameDrawing`): on the paper, title blocks locked, read-only takes
                   nothing. The selected element's Properties (`ElementFields`) with a field picker. Elements stay CR-35's own model
                   (no format change); `FrameShapes` maps them to the kit's shapes. Polyline, circle, arc and grips follow.
Step 6 built:      (2026-11-30) polyline, circle and arc elements (model with their own extent and style rules, file form and schema
                   `polylineElement` / `circleElement` / `arcElement`, painters, tools P / C / A, their Properties), and grips: a
                   selected element is reshaped by its grips as one step (ADR 0022: `PrimitiveGrips` in the kit). Left of step 6: the
                   modify commands (copy with a step, align, order, lock) and typed length / angle, object snaps - each when asked.
Step 6c built:     (2026-12-01, owner: "Tiep tuc phan chinh sua buoc 6") object snaps in the kit (ADR 0022): end, middle, centre,
                   crossing, and the paper's / drawing area's corners and edge middles, in all three drawing editors, marked on the canvas,
                   on / off with SNAP (F3).
Step 6d built:     (2026-12-01) typed length / angle while drawing (ADR 0022 `TypedPoint`): `25`, `25<90`, `@10,5`, `120,40`, Enter.
Step 6e built:     (2026-12-01) copy with a step, align (six ways), to front / to back, lock / unlock in the plot frame and title block
                   editors (ADR 0022); an element's lock is kept in the file (`locked`, optional). Step 6 is complete; the Image element
                   (step 3, the logo) is the one part of CR-35 left, deferred by the owner ("Logo chua lam").
Step 8 built:      (2026-11-30) TB-12: Page properties measures the page against the chosen frame's drawing area (Schematic
                   `Pages.PageFrameFit`) and, when items are outside, asks first - *Move them inside* (the whole content moves as one,
                   on the grid, with the frame change in one step; offered only when the content fits and nothing locked must move) or
                   *Keep*. TB-13: NEWSHEET takes the project default (it took A3 before); a company's frame for new projects is
                   `NewProjectDefaults.PlotFrameId` (Core; the frame is copied in from the project, a library or the shipped ones),
                   set by *Use for new projects* on the page of plot frames and kept in the app settings (`NewProjectSetting.PlotFrame`).
                   TB-10 / PG-14 / PG-15: dcad ships the cover frame `dcad/a3-cover` (project name, description, company, customer,
                   vehicle, number, author, date - all expressions - above a revision history and the title block); NEWCOVER takes it
                   (or the frame of the project's other cover). A Contents page lists the pages (number, description, kind, revision,
                   date) above its title blocks - Canvas `Rendering.GeneratedPages`, built into the page's scene, never stored, owned by
                   the page so nothing of it is picked; a long list flows over the next Contents page and the last says how many pages
                   no Contents page lists. Texts in the print language (`PrintStrings`).
Usability run:     (2026-11-30, agent as an automotive engineer, `EngineerWalkthroughTests` - new project, page, battery / fuse /
                   relay / pump placed and wired, A3 -> A4, cover, contents, plot frames, a new Bosch relay, the component editor; every
                   step on the real main window, captured). Fixed: a new project starts with page 1 on its default frame (it opened on
                   an empty Devices table with no page); the empty page names P (part from the library) and I (insert by name) instead
                   of PD, which needs a device the new project does not have; the page is shown whole after its frame changes; the
                   cover says Author (TÁC GIẢ), not the revision table's reviser; the dialog notice is a shell style (`Border.notice` /
                   `.warn`). Left for the owner: a cover is numbered after the pages that exist (renumbering is RENUMBERPAGES); the
                   print language defaults to vi while the UI is en.
Step 7 built:      (2026-11-25, ADR 0022 D3) title blocks are library items, `titleblocks/<ns>/<name>.json` (`TitleBlockFile`, schema
                   `titleblock.schema.json`, `LibraryStore.TitleBlocks` with priority and problems `TITLEBLOCK_*`, `ILibraryService.TitleBlocks` /
                   `SaveTitleBlock` / `DeleteTitleBlock`, packages); dcad ships `dcad/iso7200`, `dcad/revision-history-5` and `-8`, the blocks its
                   frames place. The title block editor draws a block's elements inside its size (`TitleBlocks/`, the shared editing of
                   `Frames/`). In a plot frame a title block is added from the library above the blocks in its corner, dragged (offsets follow from
                   its corner, kept in the drawing area, never turned or copied), given a corner and offsets, removed, and updated from the
                   library only when asked - the frame's copy is what is drawn (decision 5). The page of plot frames has a Title blocks tab.
                   Kept on purpose: a library plot frame still holds full copies of its blocks (no reference by id), so a frame file stands alone.
Not here:          DXF / DWG import of a title block or logo (worth a CR after step 7), groups and layers inside a frame, the
                   repeating element and revision management, plugin element kinds, project templates, a mockup (owner: not needed).

### CR-36  Plot frames and title blocks: a task-first workflow    Status: Approved 2026-12-01 (owner: "Cứ làm theo ý bạn đề xuất")
Raised:            2026-12-01, owner: "Công việc tạo plot frame và title block work flow không tự nhiên, hãy đề xuất lại kịch bản
                   chuyên nghiệp và thân thiện hơn". CR-35 built the model, the editor and the tools; this CR is only about the way
                   through them.
Found:             What is unnatural in the screens built by CR-34 T3 and CR-35 steps 4-8:
                   1. Two ways into one frame. *Edit* opens CR-34's form (id, names, paper, margins, grid, and a title block size and a
                      revision table, which CR-35 moved into title blocks - greyed for a frame that places library blocks); *Design*
                      opens the editor, whose Properties hold the same page format. The user has to guess which one.
                   2. *New* starts with technical questions (an id `ns/name`, an English and a Vietnamese name, a library) before anything
                      is shown; then the new frame has to be found among the cards and opened again with *Design*.
                   3. Nine actions in one row on the plot frame page, project and library mixed (Set default, Use for new projects, Use
                      library version, Remove from project, Delete). Where a frame lives is told by pills and chips; what an action
                      touches is not said.
                   4. A change of a title block reaches a page in three hops: save the block, open each library frame and *Update from
                      library*, open the project and *Use library version*.
                   5. A title block goes into a frame by a raw id in a Properties drop-down, then a corner and offsets typed as numbers -
                      no picture, no drag.
                   6. A placeholder is a raw expression (`{Project.Name}`) from a list, appended to the end of the selected text; no
                      Placeholder tool, no sample value in the list, no way to see the expressions instead of the values.
                   7. The editor's tools are rows of buttons inside the document and Save is in the document; CR-35 decision 7 asked for
                      a contextual ribbon tab, as the component editor has (CR-16).
                   8. A schematic page gives no way to the frame it uses; the user must know its name and go through the Library.
Decision:          Three tasks, each with one obvious way, the EPLAN / Capital way (master data is designed by one person once, used by
                   everyone often):
                   1. **Use a frame** (every user, often). One dialog *Plot frame* (command `PLOTFRAME`, Page ribbon, right-click on a
                      page's frame, Page properties ▸ Plot frame ▸ *Change…*): frames on the left (This project / company library /
                      shipped, search), a large preview on the right filled with this project's and the active page's values, *Apply
                      to*: this page / the selected pages / all pages, and *Also for new pages* (the project default). TB-12's fit
                      warning (`Pages.PageFrameFit`) is shown in the dialog before Apply. One undo step.
                   2. **Make the company's frame** (an administrator, once). *New plot frame* is a short dialog of three steps with
                      pictures: (a) *Start from* - cards of the shipped and library frames, or blank A4 / A3 / A2 / custom, landscape or
                      portrait; (b) *Title block* - cards of the library's title blocks with pictures, *None*, or *Design a new one*
                      (its editor opens next), and the corner chosen on a small picture of the page; (c) *Name and place* - one name in
                      the UI language (the other language later in Properties) and *Save to* company library (default when one is
                      writable) / this project only; the id is made from the library's namespace and the name, shown with *Change…*
                      for experts. *Create* opens the editor at once. CR-34's form dialog and the *Edit* action are removed; page
                      format, grid and names are the editor's Properties (as now).
                   3. **Design** (in the editor), laid out like the component editor:
                      - a contextual ribbon tab *Plot frame* / *Title block*: Draw (line … text), Insert (Title block, Placeholder,
                        Image when CR-35 step 3 is built), Modify (copy with a step, align, order, lock), View (values or expressions;
                        sample or this project's values), Save, Save as, Close; the toolbars inside the document go;
                      - left, a Structure list: Page format, Reference grid, Title blocks (each with its state: as in the library /
                        newer in the library / own copy), Elements (pick from the list, lock);
                      - a title block is dragged from the *Insert ▸ Title block* gallery onto the page and snaps to a corner of the
                        drawing area (offsets follow, as now); a double click on a placed block opens its editor, and its Save updates
                        this frame in the same step;
                      - *Placeholder* (F): a picker grouped Project / Page / Revision / Company, each line with its sample value and a
                        short description, with search; a click on the page places a text holding the expression, or it is inserted at
                        the caret of the text being edited. Texts show values by default; View ▸ *Show expressions* shows `{…}`;
                      - a shipped frame or block opens read-only with one line, *Shipped - duplicate to change*, and that button.
                   **Library and project changes** (CR-35 decision 5 is kept: a project keeps copies; nothing changes a drawing without
                   asking), one hop each way:
                   - saving a title block in a library offers, in the same save, to update the library frames that place it ("3 plot
                     frames use this title block - update them too", checked);
                   - a project whose frames or blocks are older than the library says so once, on the plot frame page and in the *Plot
                     frame* dialog: "2 frames have a newer library version - Review / Update all", the way UPDATEPARTS does for parts (S6).
                   **The plot frame page** becomes cards on the left and the selected frame on the right (large preview, one badge for
                   where it is - This project / the library's name / Shipped -, used by N pages, its title blocks); actions: *Design*
                   (primary), *Use…* (dialog 1 with this frame chosen), and a ⋯ menu (Duplicate, Export, Project default, Use for new
                   projects, Remove from project / Delete from library, each saying what it touches). The Title blocks tab has the
                   same layout and says which frames use a block.
                   **From a page**: right-click on its frame: *Page values…* (Page properties), *Change plot frame…* (dialog 1), *Design
                   this plot frame…* (the editor on the project's copy; its Save asks *This project only* / *Also the library copy*
                   when the frame came from a writable library).
Not changed:       the model and the file format (no new data, `formatVersion` 1), the drawing kit (ADR 0022), CR-35's commands
                   (`PLOTFRAMES`, `NEWPLOTFRAME`, `EDITPLOTFRAME`, `TITLEBLOCKS` keep working), the copy rule of decision 5.
Order:             a) the *Plot frame* dialog and the page's right-click; b) *New plot frame* in three steps, the form and *Edit* removed;
                   c) the editor's ribbon tab and Structure list, the in-document toolbars out; d) title block gallery, drag, double-click
                   edit, Save that updates the frame; e) Placeholder tool and picker, Show expressions; f) the update chain (library frames
                   on a block's Save, the project notice, Update all); g) the plot frame page as cards + detail, shipped read-only. Each
                   slice: related tests, `/code-review`, a report; the full suite after g.
Owner's answers:   "as proposed": no mockup, built from this text; a new frame is saved to the company library by default; a block's
                   Save updates the library frames that use it, checked by default.
Slice a built:     (2026-12-01) Schematic `Pages.PlotFrameDialog` / `PlotFrameDialogViewModel` (frames with pictures, where each is held,
                   *On this page* / *Newer in library*, search, a preview with the active page's values - `PlotFrameThumbnail.Render(...,
                   page)` -, *Apply to* this page / all pages / a page range (`PageRanges`), *Also for new pages*) over `Pages.PlotFrameChange`
                   (TB-12 measured per page; the copy into the project, the pages, the moves and the default as one step). Command `PLOTFRAME
                   [<id>]`; the page's right-click on paper has *Page properties…*, *Change plot frame…* and *Design this plot frame…*
                   (`EDITPLOTFRAME <id>`, the Library's command, by name); the ribbon's frame combo (SR-PAGE-09) switches at once when the
                   content stays inside, else opens the dialog, and ends with *More plot frames…*. The frame list is one for every module:
                   `PlotFrameCatalog` moved from the Library module to `Dcad.Sdk.Library` (use it, never a module's own copy). Page
                   properties keeps its frame combo with TB-12 (unchanged).
Slice b built:     (2026-12-01) Library `PlotFrames/Creation` (`NewPlotFrameViewModel`, `NewPlotFrameDialog`): step 1 start from a blank
                   A4 / A3 / A2 / A1 (landscape, A4 portrait) or any frame (cards with pictures), step 2 the title block (as in the start,
                   none, a library block, or *Design a new one* - a copy of ISO 7200 saved in the same library, its editor opened after the
                   frame) and the corner, step 3 one name in the UI language, *Save to* (a library first) and the id made from them (*Change*
                   for experts); a preview of the frame as it will be; *Create and design* saves and opens the editor. `NEWPLOTFRAME`,
                   *New* and *Duplicate* (starts on the selected frame, its blocks kept) open it; a double click on a card designs it.
                   CR-34 form (`PlotFrameFormViewModel`, `PlotFrameFormDialog`), the *Edit* action and `PlotFrameOperations.EditedCopy` are
                   removed. `PlotFrameDraft` stays as the paper presets and the blank-frame builder (its title block fields are unused now
                   and go with slice g).
Slice c built:     (2026-12-01) the plot frame and title block editors have a contextual ribbon tab, FRAME EDITOR ▸ Frame
                   (`Frames.FrameEditorRibbon`: Save; Select, Line, Polyline, Rectangle, Circle, Arc, Text; Copy with step - asks its step on
                   the command line -, Align (a combo of six), To front, To back, Lock, Unlock, Delete; Fit; Title block, Placeholder and Show
                   expressions shown disabled until slices d and e). Every item runs `FRAMEEDIT <action>` on the active editor
                   (`Frames.FrameEditors`, `DrawingEditorViewModel.Run` / `Actions` - one action table for ribbon and typing). Left of the
                   page, a Structure list (`Frames.StructureNode`): Page format, Title blocks with their state (as in the library / newer in
                   the library / own copy), Elements (a text shows its words, a locked one a lock); a line selects its item and a selection
                   on the canvas chooses its line; a heading clears the selection. The rows of tool and modify buttons and the in-document
                   Undo / Redo / Save are gone (Undo / Redo are the shell's, D-80); the tool prompt is shown beside the title.
Slice d built:     (2026-12-19) *Title block* on the ribbon (`FRAMEEDIT titleblock`) opens the gallery on the left of a plot frame
                   (`PlotFrames/Editor/TitleBlockGallery*`): a card is clicked and then its place, or dragged there. Where it goes is
                   `Editing/TitleBlockPlacing` alone: inside the drawing area, against the nearest corner, snapped to borders and
                   neighbours, beside the blocks already there and never over them. The raw id drop-down in Properties is gone. A
                   double click on a placed block (or on its line of the Structure list, or *Edit title block…*) opens it: one a
                   library of the user's holds opens there; any other is edited as the frame's own copy, saved back into the open frame
                   as one step of its editor. Such a copy of a library block takes an id of its own (`acme/a3-iso7200`), so an update
                   from the library never overwrites it.
Slice e built:     (2026-12-19) *Show expressions* (`FRAMEEDIT expressions`, `RenderOptions.ShowExpressions`). The Placeholder picker is the
                   Fields list of CR-46 for a title block; a plot frame's own texts keep the *Insert* list.
Slice f built:     (2026-12-19) a title block's Save also updates the library plot frames that place it (`TitleBlocks/TitleBlockUse`), a tick
                   beside the title, on by default; a frame it no longer fits is left and named; an open frame changes in its editor and
                   is written only when it had nothing else unsaved. A project is never changed behind its back: the plot frame page and
                   the *Plot frame* dialog say once how many of its frames are not as in the library, with *Update all* (one undo step;
                   the page also lists them, *Review*). `PlotFrameCatalog.NewerThan` / `NewerBlock` / `Updates` is the one comparison. A
                   project's copy of a library frame can be saved to that library too: a tick, off by default, which says when the library
                   holds a different version.
Slice g built:     (2026-12-19) the plot frame page and its Title blocks tab are a list with pictures and the chosen one large beside it: one
                   badge for where it is, its title blocks, who uses it; *Design*, *Use…* (the dialog, `PLOTFRAME <id>`) and a ⋯ menu whose
                   words say what each action touches. *Design* opens the copy that is shown. What cannot be changed where it is opens read-only
                   with one line and *Duplicate*. A new title block may be given a plain name.
                   Not built: the sample / project switch of the View group (the open project's values are always shown); a company logo
                   (CR-35 step 3, put off by the owner).

### CR-37  Part, device, symbol on screen: one way in, a device that says what it lacks    Status: Approved 2026-12-05 (owner: "Ok, làm theo ý bạn")
Raised:            2026-12-05, owner: Insert ▸ Symbol seems to do what Insert ▸ Part does; *Device* is hard to understand; "is the way we
                   show symbol, part and device reasonable?" Compared with EPLAN (Part / Device with its BMK / Function drawn by a symbol)
                   and Capital. The three layers stay (they are the domain model: a part is what is bought, a device is one of them in the
                   project with a tag, a symbol draws a piece of a device); the UI words stay - en Part / Device / Symbol, vi Linh kiện /
                   Thiết bị / Ký hiệu, the device's name is its Tag - they already match EPLAN.
Found:             (read in the code 2026-12-05)
                   1. Five ways onto a page in the Insert ▸ Devices group: Place device (PD), New device (ND), Part (P), Symbol (Y), Quick
                      insert (I). EPLAN has two (Insert ▸ Symbol, Insert ▸ Device from a part). Which one to use needs the three layers
                      understood first.
                   2. Part and Symbol open the same dialog (`Navigation.CatalogSelectionDialog`) in two modes chosen before it opens; it
                      cannot switch from one to the other, so a user who opened the wrong one cancels and starts again.
                   3. A device placed from a symbol has a template part (S2b). The Devices tab says so with a faint ◇ and a tooltip, and
                      has the filter *No real part*; but there is no action there to give it a real part - CHANGEPART works on one
                      selected symbol on a page.
                   Already right (no change): the Devices tab is the navigator of the project (device ▸ pieces, drag a free piece,
                   filters *Not placed* / *Open pins* / *This page* / *No real part*); placing a symbol already offers, in its tool
                   options, to make it a piece of an existing device (K1 · coil) and JOIN (JN) does it afterwards; the Library Manager
                   opens on Parts, Symbols is the other toggle.
Decision:          a) **One Insert.** The Part and Symbol items become one large *Insert* item that opens the selection dialog with two
                      tabs, *Part* (first, the default) and *Symbol* (draw first, give it a part later), each with one line saying what it
                      gives; P (`PLACEPART`) and Y (`PLACESYM`) open it on their tab, and the tab can be switched inside. The Devices group
                      of the Insert tab keeps Insert, Place again and Quick insert (`INSERT`, I); Place device (PD) and New device (ND)
                      leave the Insert tab - they stay as typed commands, on the Devices navigator (its right-click) and in the page's
                      right-click.
                   b) **A device says what it lacks, and is fixed where it is seen.** In the Devices tab a device with a template part
                      shows the pill *No part* (vi *Chưa có linh kiện*) instead of the faint ◇, and its right-click has *Assign part…*:
                      the part dialog (DL-10) for the selected devices - one part for several devices of the same kind, the pins matched
                      as CHANGEPART does (Engine `PartMatch`), one step. The *No real part* filter is renamed *No part*.
                   c) Help texts (CR-29) of the changed items say which way to use when: Part = "I know what I will buy", Symbol = "I
                      draw the function first".
Not changed:       the model, the file format, the commands (PD, ND, JOIN, CHANGEPART keep working), the Library Manager.
Order:             a, b, c; each slice tested, reviewed, reported. CR-36 d…g wait; the owner says which goes first.
Built:             (2026-12-05, owner: "ok, hãy thực hiện CR-37") a) `Navigation.CatalogSelectionViewModel` takes tabs (`CatalogTab`, each with
                   its rows, memory and a purpose line); `SchematicPages.InsertAsync` / `InsertSelection` is the Insert dialog (P on Part, Y on
                   Symbol, the ribbon's Insert - SR-INS-04, command `INSERTDIALOG` - on the tab used last); SR-INS-17 is gone from the ribbon,
                   SR-INS-01 / -02 moved to the Devices tab (generated layout). b) `Devices.PartAssignment` (plain C#): one part for several
                   devices, each by Change part's rule `PartAssignment.Fits` (now shared with `ChangePartViewModel`) and `PartMatch`; a device
                   that would lose a drawn piece or a wired pin keeps its part and is named; one step. The Devices tab's right-click has
                   *Assign part…* (one device = Change part); a device with a template part shows the pill *No part*; the filter is *No
                   part*. c) help texts of SR-INS-04 and SR-DEV-03. EPLAN reference read (Insert Center, page navigator F12, special text);
                   left as ideas: a symbol dropped below another connects its pins, F12 for the page navigator.
Owner, after a:    (2026-12-05) "Quick insert is useless - not faster than P; remove it, a ribbon item for what P does is enough." Quick
                   insert (DP-01: `INSERT`, key I, `QuickInsertViewModel`, SR-INS-18) is removed; the ribbon's Insert (SR-INS-04) runs
                   `PLACEPART` and the Insert key does too - the dialog on its Part tab, the Symbol tab one click away; `INSERTDIALOG` and
                   the "tab used last" are gone.

### CR-38  Parts, functions and devices, the EPLAN way (step P)    Status: Approved 2026-12-05 (owner: "4 điểm trên như bạn đề xuất. Hãy triển khai làm")
Raised:            2026-12-05, owner: "the part side of dcad may get tangled in the future"; asked how EPLAN organises it,
                   then: "OK, do it as EPLAN does - plan the change in detail from Core outwards; professional part management
                   that stays flexible and easy to extend; the data structure may be redesigned, even the whole Core; the goal
                   is a clean app that is easy to extend". Families (CR-13 §2) are not taken: EPLAN has none; table editing of
                   many parts and import / export take their place (owner chose "như EPLAN").
Found:             ADR 0023 §Context: "part" means five things (four stand-ins exist because a device's pins come from its
                   part); one record carries every kind of thing bought, with values in three places; what a symbol means is
                   not data (free role strings); a placed symbol is one of three kinds.
Decision:          The model of [ADR 0023](../adr/0023-functions-parts-and-devices-the-eplan-way.md) (function types,
                   symbols, product groups, parts with function templates, devices that store their functions and may have
                   no part), built as step P in [parts-work-plan.md](parts-work-plan.md), slices P0…P11, funnel first and
                   swap second. On screen:
                   a) Devices navigator: device ▸ functions (placed / unplaced), *Add function…*, *Assign part…* for one or
                      many devices in one dialog (Change part becomes its one-device case).
                   b) Insert dialog: Symbol tab by function type, Part tab by product group; New device with or without part.
                   c) Properties: the device's technical values (own, else inherited from the part).
                   d) Library: a Parts page like EPLAN parts management - product-group tree, a part table edited in place
                      (many rows at once), detail tabs by kind; New part by group, Copy from, Import / Export (CSV, xlsx
                      through the Excel plugin); function types and product groups edited as tables.
                   e) The part editor has no drawing canvas; symbols are edited on their own, with their function type and
                      "used by N parts". This withdraws the part-own drawings of CR-14 / CR-16 (D-82…D-90 as far as a part
                      holds drawings).
Order:             Before CR-36 d…g and before U4; CR-37's screens are kept and re-based on the new model in P8.
Affected:          ADR 0018 §Pin maps, ADR 0019 §Templates, ADR 0020 §1, ADR 0021 superseded; docs 04, 05, glossary;
                   component-editor.md, library.md, dialogs.md DL-09 / DL-10, items/device-functions.md.
Owner:             (2026-12-05) the four open points as proposed (no drawing canvas in the part editor; several parts per
                   device in the data, on screen later; a function placed once; trial projects not converted); work on the
                   branch `feat/parts-model`; the library's parts are dropped and rebuilt from scratch, one at a time (P11) -
                   so there is no conversion tool.
Rework estimate:   Large - Core, IO, Engine, Canvas, both modules, 114 parts, 59 symbols, two samples and their golden
                   files; twelve slices, each leaving the app building and the suite green.
Note (P6 c2, 2026-12-12): Pins shown (SR-SYM-06, the PINS command and its dialog, CR-28 §2) is withdrawn - a placed
                   symbol draws a function and shows that function's pins, so there is no pin subset left to choose; a
                   ground point drawn again is a new place (a function with a pin of its own), as in Capital.
Note (P6 c3, 2026-12-12): the pin table's *I/O* and *Channel* columns and the pin Properties *I/O kind* / *Channel
                   name* (CR-15) are withdrawn with `PinDef.Io` (ADR 0023 §8): a channel is a function of the part (its
                   block gives the kind, its name and values the channel name and limits), edited with the part's
                   functions (P9). *Generate box drawing* groups by pin role and direction only.
Note (P6 c4, 2026-12-12): symbol-first placing makes a device with no part and one function of the symbol's block, as
                   EPLAN does; template parts (`Part.Template`, `DerivedFrom`, `DefaultFor`, `PartTemplates`, the part
                   editor's Template section) are withdrawn, a Symbol row names no default part and the Tool tab's Part combo
                   starts with *No part yet*. A device's *value* is the first number field of its blocks (the main block
                   first), stored in that function's values - no presets, no part made per value; values are read only
                   through Core `DeviceProperties` (architecture test). No relay kit without a chosen part: the coil makes a
                   device of one coil, and a contact becomes its function through the Device combo's *K1 · add <symbol>*
                   (same tag, same device); coil then contact in hand only with a real part chosen. A placed symbol keeps
                   the library symbol it was drawn with (`SymbolInstance.Symbol`, ADR 0023 §3 invariant 4) until it joins or
                   follows a part change to a function of another block. Change part / Assign part for a device with no
                   part take any part with a function of the same block (or one that allows it; a changeover for an NO /
                   NC contact) for each drawn function; what the project gave a function follows it.
                   Owner's run (2026-12-12): giving a symbol of a device with no part the tag of another device with no
                   part (Properties, F2 in place, JOIN) joins it at once, with its function (Core `JoinFunctionToDevice`;
                   pins keep their names, a counter on a clash; one undo) - no question, as in EPLAN; a part still asks
                   and joins into a free piece (MD-03).

### CR-39  The Insert dialog, redrawn from the owner's picture    Status: Approved 2026-12-18 (owner's request, with a mockup)
Raised:            2026-12-18, owner: "redesign the insert part / symbol window after the picture above" (a *Symbol selection* window:
                   tabs, search and filter, category tree, table of symbols, large preview, property table).
Decision:          `Navigation.CatalogSelectionDialog` keeps its callers and its two tabs (CR-37 a) and gets the picture's layout:
                   a) **Categories are a tree** (`CatalogCategory`), each node with a picture and a count: symbols by group ▸
                      function type, parts by the product groups.
                   b) **The list is a table** with a picture per row: Pins / Standard / Variant / Tags for symbols, Pins / Maker /
                      Pieces / Source for parts (`CatalogColumns`).
                   c) **A filter button** beside the search: source and number of pins. Ctrl+F goes to the search.
                   d) **A large preview** on the dotted grid with pin names, and a property table under it. In Insert a
                      rotation is chosen over the preview, and the item comes to hand turned that way.
Where the data
differs:           A symbol stores no standard and no variant, and no field was added for them. *Standard* is read from the library
                   the symbol is in (`dcad.iec/` = IEC 60617, any other = "—"); *Variant* (A, B, C …) is its place among the
                   symbols of the same function type. The picture's *Manufacturer* is *Source*, since a symbol has no maker.
                   *Dimensions* are measured on the drawing.
Affected:          dialogs.md DL-09 / DL-10; Canvas.Avalonia `SymbolPreview` (`IsDetailed`, `Rotation`); ShellStyles (catalog classes).
Built:             (2026-12-18) with `InsertDialogTests`.

### CR-40  Symbol groups as library data, and the missing symbols    Status: Approved 2026-12-18 (owner: "Ok, mọi thứ như bạn đề xuất")
Raised:            2026-12-18, owner: sent a tree of 10 branches for the symbols, asked how flexible grouping is, then sent three
                   alternatives (facets, a company overlay, view profiles) to assess, correct and complete.
Found:             A product group is library data of any depth; a symbol's group is a word on its function type. Its name is in code
                   (14 groups), the tree has two fixed levels, one symbol cannot be moved, and changing dcad's grouping means
                   replacing the whole function type - which then stops following dcad's later changes to it.
Decision:          [symbol-groups.md](schematic/items/symbol-groups.md): `symbol-groups.json` in any library, merged by the library
                   order (the overlay idea, with the app's own layers in place of system / company files); stable group ids; a
                   type or a symbol moved by an entry, never in the symbol file; nothing in the project. One tree of 11 groups;
                   Recent, Favourites and In this project beside it. Facets only where the data already says it; profiles later.
Symbols:           58 to draw beside the 60 there, 27 in the first wave (the same page, section 4).
Affected:          ADR 0023 §2 (a function type has no `group`; `source` says that it supplies current); docs/05 section 7; DL-09; library.md; CR-39 (the tree's
                   function-type level goes). Format changes in place at version 1 (CR-04).
Order:             Slices a…f, before P11.
Built:             (2026-12-18) a, b: Core `SymbolGroups` / `SymbolGroupLayer`, IO `SymbolGroupsFile`, `library/symbol-groups.json`, the Insert tree and
                   the Library page by it, filter *Standard*. Found while building: ELEC005 read the list group to know a battery (now
                   the type's `source`), and the BOM's category of a device with no part was the list group (now the product group a part
                   of its block starts in, as for every other row).

### CR-41  The Library page: libraries and groups apart, groups arranged in the tree    Status: Approved 2026-12-18, built
Raised:            2026-12-18, owner: sent a described Library Manager (tabs Symbols / Parts / Symbol Groups, a System Base and a
                   Company Overlay tree, a table with group source and sync state, a source diff panel, delta export / import /
                   validate) to review, assess and correct.
Proposal:          Mockup [schematic/library-manager-v3.html](schematic/library-manager-v3.html), rules in
                   [symbol-groups.md section 3a](schematic/items/symbol-groups.md#3a-the-library-page-cr-41).
                   a) Left: the libraries as one list, the groups as one tree below it (changes D-67, where every library repeats the tree).
                   b) No Symbol groups page: *Arrange groups* turns the tree of the Symbols tab into the place to edit it
                      (replaces the `SYMBOLGROUPS` table of CR-40 c). One library is written, with Undo, Save and Discard.
                   c) The inspector says where a symbol is listed and which library decides it; *Custom place* and *Hidden in
                      Insert* are filters.
                   d) A change that a library above would overrule is refused, with the library that decides named.
Taken from it:     the separate list of sources, the group's source, the comparison with dcad's place, move and reset.
Not taken:         two fixed layers and `symbol-groups.company.json` (any number of libraries, one file name: CR-40); Merge Delta and
                   Synchronize (the merge is made at every load); a sync column (nothing can be out of step); Export / Import Delta
                   (the file is readable JSON in the library's folder, and packages exist: LB-32, LB-33); Check Integrity (checked at
                   every load, shown as library problems); IEC 60617-12 and ISO 2575 (binary logic elements; tell-tales on a
                   dashboard - the symbols are IEC 60617 circuit symbols).
Affected:          D-67, library.md LB-04 / LB-05 (left pane), symbol-groups.md sections 3 and 6 (slice c), SR-LIB ribbon (no new item).
Owner:             approved 2026-12-18 ("Duyệt")
Built:             2026-12-18 (CR-40 slice c). Core `SymbolArrangement` (the changes over one library, undo by keeping the one before),
                   Sdk `ILibraryService.EditSymbolGroups` (reads the file, changes it, writes it), Library `Browser/Arranging`.
                   Undo, Redo and Ctrl+S are the page's while groups are arranged and the project's otherwise: Sdk
                   `IEditHistory.IsEditing`, `ISaveableDocument.IsEditing`.
                   Differs from the mockup: a group is renamed, moved and removed in the inspector, not by a context menu.

### CR-42  The Library page drawn after the owner's picture    Status: Requested by the owner 2026-12-18, built
Raised:            2026-12-18, owner: sent a picture of a Library Manager window and asked for the page to be redesigned after it.
Built:             a) Three tabs on the page itself: *Symbols*, *Parts*, *Symbol groups* (the last one is the arranging state of CR-41,
                      which had its own button before).
                   b) One toolbar: search with the filters behind its funnel, *Add group*, *Rename group*, *Move to group…*,
                      *Reset to default*, *Sources…*, *Reload*; for parts *Duplicate…*, *Copy to library…*, *Delete*.
                   c) Left pane *Libraries & groups* (can be hidden): each library with its counts and *Read-only* / *Custom*; the group
                      tree with *Custom: n*.
                   d) The table comes first (cards stay as the other view): picture, name and id, function type, group with the
                      library that decides it, pins, prefix, variant, status (*Moved from …*, *Hidden in Insert*). The selected row is filled.
                   e) Right: the large preview with the pin names, *Where it is listed* (the comparison with dcad), the facts.
                   f) Bottom bar: what is custom and whether the libraries have problems; *Export package…*, *Import package…*,
                      *Open in editor*, *Place*; while arranging the library written to, *Undo*, *Discard*, *Save n change(s)*.
                   Prefix, variant and standard are derived, by Core `SymbolFacts` and `TagPrefixes`, the same for the Insert dialog.
Differs from it:   no numbers before the groups (they would change with every reorder); no Merge Delta or Synchronize (the merge
                   is made at every load), no Export Delta JSON (packages, CR-41), no Check Integrity button (checked at every
                   load; problems show by themselves); *Close* is the tab's own; no IEC 60617-12 or ISO 2575 (CR-41).
Also fixed:        the large preview (here and in the Insert dialog) cut off the names of pins at its top and bottom.
Affected:          CR-41 (the *Arrange groups* button, the filter chips), library.md LB-04 to LB-07, symbol-groups.md section 3a.

### CR-43  The Library page's tabs in the left pane    Status: Requested by the owner 2026-12-18, built
Raised:            2026-12-18, owner: put the three tabs into the left column, for a finer look.
Built:             *Symbols*, *Parts*, *Groups* (CR-42's *Symbol groups*) are the head of the left pane, in place of its title; the row
                   of tabs above the toolbar is gone. A library takes one line, its counts are in the tooltip. Region heads have no
                   fill. With the pane hidden, showing it again comes before changing the tab.
Affected:          CR-42 a and c, library.md LB-04.

### CR-44  Symbol groups changed by a right click on the left    Status: Requested by the owner 2026-12-18, built
Raised:            2026-12-18, owner: add, rename and move a group directly in the context menu of the left pane.
Built:             Right click on a symbol group: *New group inside*, *Rename* (F2), *Move group into ▸*, *Move symbol "…" here* (the symbol
                   selected in the list), *Remove group…* / *Reset to default*; elsewhere in the tree *New group*. A name is typed in the
                   tree: Enter or a click elsewhere keeps it, Esc does not, an empty one makes nothing. The right click does not change
                   what the page shows. On *Symbols* a change is written at once, to the library chosen on the left when it can be
                   written, else to the highest that can; on *Groups* it joins the others until *Save* (Undo there). Removing a
                   library's own group asks; at once always, since there is no undo.
                   A group dcad does not have is listed while it is empty.
                   *Add group*, *Rename group*, *Move to group…* and *Reset to default* left the toolbar; the last two are in the
                   context menu of a symbol in the list. The inspector's form for a new group is gone.
Affected:          CR-42 b, symbol-groups.md section 3a (outside Arrange groups can be changed too), library.md LB-04.

### CR-45  The left column drawn after the owner's picture    Status: Requested by the owner 2026-12-19, built
Raised:            2026-12-19, owner: sent a picture of the Devices navigator and asked for the left column to look like it.
Built:             a) Devices: search with a glass, grouping, a funnel; the filters and *Signals* as joined segments on one line; groups
                      with a line between them, a triangle that folds them and their count; rows with the dot, tag, description, what is
                      free, and an open triangle for open pins. Lines run from edge to edge of the column.
                   b) Project: the same head and rows (number, title).
                   c) The tabs of the side columns are framed plates. The classes (`navBar`, `segments`, `navGroup`, `navHead`, `navRow`, ...)
                      are in ShellStyles: a new navigator uses them.
                   d) Short words (*Unplaced*, *Page*); the tooltip says the whole. The column is 320 wide by default (was 260),
                      so that the segments stand on one line; a width already saved stays, and they wrap in a narrower column.
Decided here:      the picture does not say what its funnel counts. It shows or hides the segments and counts what narrows the list (the
                   filter, the search text). A folded group stays folded through an edit; a search opens every group it finds in.
                   A device drawn in part keeps its own dot (a green ring with a centre); the picture has two states only.
Affected:          SC-NAV-01, SC-NAV-02, D-63 (look only).

### CR-46  The title block decides the fields; Page properties show them    Status: Approved 2026-12-19 (owner: "Duyệt"), built
Raised:            2026-12-19, owner: a wireframe of a Page properties panel to be judged, then "có thể linh hoạt các trường hiển thị và
                   khung tên ... chọn các trường hiển thị tuỳ ý thay vì mọi khung tên đều phải có số lượng trường giống nhau".
Found:             1. A title block is drawn elements with `{expressions}` (CR-35), so it can already print any set of fields, but the Page
                      section of Properties is seven fixed rows: a frame that prints a serial number gives no row to type it in, and a
                      frame without *Checked by* still asks for it. `TitleBlock.Fields` (meant for this) is stored and read by nothing.
                   2. The shipped block is called ISO 7200 and has no approval person and no document type, which ISO 7200 requires.
                   3. It prints made-up words where a value is missing ('DCAD', 'AUTOMOTIVE', 'PROJECT', '001'), and today's date when the
                      page has no date of issue and the project no revision, so one drawing printed twice has two dates.
                   4. A page value left empty prints the project's, and nothing in Properties says so.
                   5. A long text is shrunk to its cell without a word, down to letters nobody can read.
Decision:          ([mockup](schematic/page-properties.html))
                   1. **Fields are worked out, never listed twice.** The fields of a page are those the expressions of its plot frame name
                      (title blocks and the frame's own texts). Any number, any choice, another set per frame.
                   2. **One catalogue of standard fields** (Core): name, whose it is, kind (text, date, choice), its expressions. Whose:
                      *page*; *project*; *project, the page may have its own* (drawing number, revision, date of issue, drawn by, approved by);
                      *automatic* (page of pages). Project, company and customer are the project's only: one set of drawings, one customer.
                   3. **Fields of one's own**: `TitleBlock.Fields` becomes a list of definitions (key, name by language, whose, kind, choices)
                      for the fields the catalogue does not have. The definition goes with the block into the frame and the project, so a
                      company's frame brings its own rows with it.
                   4. **The title block editor has a Fields list**: every field by group, ticked when the block prints it. A tick takes the
                      field in hand and a click puts its caption and value as texts; clearing it removes them, the lines stay. This is the
                      Placeholder picker of CR-36 e, which it replaces. Missing ISO 7200 fields are a note, never a refusal.
                   5. **Page properties** show: Page (number, title, type - always), then the groups the frame has: Document, Project (read only,
                      *Project properties…*), Sign-off (name and date on one row), Own fields; Plot frame (summary, *Change…*, *Open*).
                      A value from the project is muted italic; typing makes it the page's own, ↺ goes back. A value the frame
                      does not print is kept and listed under *Not in this frame*: changing a frame loses nothing.
                      The Page properties dialog shows the same fields (D-109: one list, two places).
                   6. **The standard block**, drawn again at 180 x 40: adds approved by, document type and a date for each sign-off. A missing
                      value prints nothing. The date of issue is the page's, else the newest revision's, else empty.
                   7. **Too long** is said under the field when the letters would print under 1.8 mm (the smallest of ISO 3098), worked out
                      from the cell, not by counting characters.
                   8. **Apply to pages…**: ticked values to all pages or a range (`PageRanges`), one undo step.
                   9. **DRC**: a page whose frame prints a field that has no value (warning, one per page), for the whole set at once.
Not taken from the wireframe: `=` / `+` / `&` (IEC 81346 structure is the automation plugin's, ADR 0014); project name and customer per page;
                   a revision typed per page as the usual way; a title block, paper, margins or language chosen per page (the frame's
                   and the print's); `{{…}}` (dcad writes `{…}`); a search box (about twelve rows); counting characters.
Data:              page values stay in `Sheet.TitleBlock`, project values in `ProjectMeta.Properties`; only `TitleBlock.Fields` changes its
                   form, in place (CR-04). A project keeps its own copy of its frames (CR-35 decision 5): it prints the old block
                   until the frame is updated, which its notice offers.
Order:             a) the catalogue, the fields of a frame, the standard block drawn again, no made-up words or dates; b) Page properties
                   and the dialog from the fields, inherited values, too long; c) the Fields list and own fields in the editor (takes the
                   place of CR-36 e); d) Apply to pages, the DRC rule.
Built:             2026-12-19. Core `FrameField` / `FrameFields` (the catalogue, the fields of a frame, a field's value: the one place),
                   `TitleBlock.OwnFields`; Canvas `FrameTextFit`; Sdk `FrameFieldNames`, `PropertyField.Fallback` / `Beside` / `Warning`,
                   `PropertySection.Links` / `Summary`; Schematic `Pages.PageFields` (the column and the dialog list the same rows),
                   `PAGEVALUES`; Library `TitleBlocks/TitleBlockFields*`; DRC DATA010.
                   Differs from the decision: DATA010 is Info, not Warning (a drawing in work lacks signatures on every page, as devices
                   lack a location: DATA007). A project's value stands in the empty box as its muted hint instead of as text to edit.
                   Own fields the project fills in are offered, empty, among the custom values of Project properties, by their key.
                   The Fields list is the title block editor's; a plot frame's own texts still take their fields from the *Insert* list.
Affected:          SC-PROP (page section), PG-04, TB-05, TB-06, TB-07, CR-36 e, ISO 7200 block `dcad/iso7200`.

### CR-47  Automatic wires keep apart    Status: Approved and built 2026-12-19
Raised:            2026-12-19, review of the workspace asked for by the owner; the owner agreed to the order.
Found:             the router looks at one wire at a time (routing.md, *Not here*), so wires run on top of each other and read as joined.
                   On `machine-24v` 19 of 53 wires share a run with a wire they have no pin in common with. A reader cannot
                   tell there which wire goes where; dcad itself connects nothing by it (ADR 0001).
Elsewhere:         EPLAN: the symbols and the T-nodes are lined up by hand, and the lines follow from them. QElectroTech: the
                   conductor is pulled aside by hand, as our grips do (WR-10). Capital was not looked up.
Decision:          1. After the Auto wires of a page are routed, a run that lies on another wire's run moves to the nearest free line beside it,
                      one pin grid step (2.5 mm) at a time. Only inner runs move: a stub stays on its pin.
                   2. Two wires on one pin share their stub and nothing more.
                   3. Manual wires never move; the others keep clear of them.
                   4. Worked out when the page is drawn, never stored, in a fixed order, so screen and PDF match.
                   5. When there is no free line within 15 mm the wire stays where it was.
                   6. Setting *Keep automatic wires apart* per project (Drawing), on by default.
Seen by the user:  pages drawn before look different: wires that lay on each other stand side by side. A wire pulled into shape stays.
                   Adding a wire can move another automatic wire by a step.
Not in it:         going around symbol bodies (WR-05; one wire of 53 crosses one), fewer crossings, parallel wires (WR-22).
Order:             a) the spreading in `Dcad.Canvas.Routing`, test-first, with a budget for 500 wires on a page; b) the page, the PDF and
                   the previews of the wire and move tools; c) the setting, the snapshots, a sheet before / after for the owner.
Built:             `Routing.WireSpreader`, rules in routing.md. On `machine-24v` the wires of page 1 lie on each other for 375 mm instead of 2560.
                   Point 2 holds where the path has an inner run. Wires that reach one pin as an L stay one trunk: telling them apart takes
                   two more bends per wire, and the trunk is one net. Also kept: a run does not move into a symbol, and a corner on another wire's run
                   counts as lying on it.
Affected:          WR-02, WR-08, routing.md, ADR 0017 (the path of an Auto wire depends on the page, not only on its ends).

### CR-48  Revisions are made in dcad    Status: Approved and built 2026-12-19
Raised:            2026-12-19, as CR-47. Brings the schematic half of M6-T6 forward.
Found:             the title block prints the newest revision and Project properties lists them, but nothing in the app makes one
                   (Core `AddRevision` has no caller). A drawing cannot leave with a revision other than one typed on each page.
Elsewhere:         EPLAN: a revision is generated for the project with a name, a person and a comment; finished pages are write-protected and
                   later changes are marked.
Decision:          1. Output ▸ *Release revision…* (`RELEASE`): the next index offered (A → B, 1 → 2), date, author, description.
                   2. It shows the DRC result first. Errors do not stop it, but ask once more.
                   3. One undo step: the revision is added and every wire number locked, so a renumber never changes a released number.
                   4. Project properties ▸ Revisions: the text of the newest can be corrected and the newest taken back; older ones are read only.
                   5. After a change the status bar says *Changed since B*. The revision keeps a fingerprint of the drawing for it
                      (a field in project.json, in place: CR-04).
Not in it:         write-protected pages, marks on what changed, comparing two revisions, releasing a harness (U4).
Order:             a) Core: the next index, the fingerprint, take back; b) the command and its dialog; c) Project properties and the status bar.
Built:             `RELEASE` is the shell's (Output ▸ Release revision, SR-OUT-06): `Output.ReleaseViewModel`, `Output.RevisionWatch` for the status
                   bar, IO `ProjectFingerprint` (the hash of the project's files without its revisions and number locks), Core `ReleaseRevision`,
                   `CorrectRevision`, `TakeBackRevision`, `RevisionIndex`. A revision taken back leaves the wire numbers locked: which were
                   locked before it is not known (undo does restore them).
Affected:          M6-T6, PR-01, CR-46 (Revision and Date of issue then fill themselves in).

### F7, the agent's run    2026-12-19 (schematic-finish-plan.md F7, step 2)
Run:               the rewritten S9 scenario ([acceptance.md](acceptance.md)) in the app's own window, every dialog the real one, and every
                   ribbon item pressed once with a device and once with a wire selected; each in English and in Vietnamese
                   (`S9ScenarioTests`, `RibbonSweepTests` over `WholeAppRun`, which reads the window, the dialogs and the Output panel for
                   texts of the other language by comparing them with the resource files).
Found and fixed:   1. Every design rule message was English only and named a pin by its GUID. The rules' texts are in
                      `plugins/Dcad.Plugins.DrcBasic/Resources/DrcStrings*.resx`; a pin reads `K1.P.85`.
                   2. Page types, the paper's orientation and the zone grid in the page dialogs; the messages of an unknown or cancelled
                      command, of the Devices table, of the page and project dialogs, of ROTATE / MIRROR; three undo names.
                   3. Labels cut or overlapping in Vietnamese: *Release revision*, the Symbol tools tab, the pin table.
                   4. Update from library, Purge, Export and Import package had neither the dialog frame (D-111) nor column heads.
                   `NoUserLiteralsTests` now also reads the shell, the plugins, `Error = "…"`, a choice of two literals and `new DrcIssue(`.
Left:              the messages of the document validator (Core, about a hundred) are English; a user meets one only when a command is
                   refused. They need a key and arguments each, as the undo names got in S7 (D-106). Not started.

### CR-50  A controller drawn as boxes of chosen channels    Status: Approved 2026-12-19 (owner: "duyet"), built
Raised:            2026-12-19, owner, with the ifm CR711S: "hiển thị dạng 1 box có nhiều chân IO để kết nối trực tiếp … ở trang 1 ta chọn 20
                   chân để hiển thị, qua trang khác ta lại chọn các chân khác".
Found:             a part of 75 functions could only be placed one function at a time. The `io-block-*` symbols draw a block of eight of
                   their own type, not eight channels of a controller. *Pins shown* (CR-28) went with the pin subset (P6 c2).
Elsewhere:         EPLAN: a PLC card is several PLC boxes with one device tag on as many pages as needed; unplaced connection points are taken
                   blockwise. Nothing usable was found on Capital.
Decision:          1. A placed symbol may draw several functions of its device: `SymbolInstance.Box`, an ordered list with an optional side
                      (ADR 0023, amended). Whole channels are chosen, not pins, so a CAN pair is never torn. Signals, loads, kinds and
                      limits stay on the device: the I/O list, the pinout and the DRC read what they read before.
                   2. The box is drawn by Core `ChannelBox`, asked only through `SymbolResolver.ForInstance`: inputs and buses left, outputs
                      right, supplies on top, grounds below. The insertion point is the upper left corner, so a channel added at the end moves
                      no pin above it. It is not turned or mirrored; a channel is given another side.
                   3. A controller (four I/O channels or more) asks for its channels when it is inserted or placed
                      (`Pages.Boxes.ChannelBoxViewModel`): groups, search, *Add next 8 free*, order, side, preview, or *Place one by one*. Inserting
                      the part again offers the device that has channels left first. A channel drawn on another page shows where and cannot be taken.
                   4. `CHANNELBOX` (right click ▸ *Choose channels…* / *Draw as a box…*) changes a box or gathers channels drawn alone. Channels
                      move in and out with their wires (Core `PlaceBox`, `SetBox`); a wired channel that leaves asks: drawn alone, or the wire goes.
                      A wire shaped by hand is routed again only when its pin moved.
                   5. The analog output (`dcad/io-ao`, `io-out-ao`, `IoKind.AnalogOut`), and the grounds GND_ANA, GND_RES and GND_OVA of the CR710S,
                      so a box can show every pin of plug A.
After the first try: the owner found that picking a controller took seconds and saw no way to change the channels of a placed box.
                   6. *Choose channels…* is also the first button of Properties, the first entry of the right click menu, and what a double
                      click on the box does (a double click on one of its texts still opens Text properties).
                   7. Picking CR711S took 4.8 s, all of it laying out Properties: 165 technical fields, each row with every kind of editor
                      made and hidden. A row now makes only its own editor (`PropertyEditorTemplate`), a list of more than 30 rows only the
                      rows in view, a technical section of more than 20 fields starts folded, and the column is laid out after the page has
                      shown the selection.
Not in it:         a box per harness connector; the M12 ports of the ifm controllers (no function type with a symbol for a four-pair port).
File format:       `box` on a symbol of a sheet file, in place (CR-04). Older projects open unchanged; a project with a box needs this build.
Affected:          ADR 0023, docs/05-file-format.md, `sheet.schema.json`, DL-10, SR-INS-01, SR-INS-04.

### CR-51  The channels of a controller say what they are    Status: Approved 2026-12-20 (owner: "O, hợp lý"), built
Raised:            2026-12-20, owner: "thiết kế theo kiểu của EPLAN (1 khối vuông to) thể hiện đủ thông tin rõ ràng bên trong, thay vì 1 ô bé tí";
                   and a channel of one pin mostly has its pin downwards.
Found:             the I/O symbols are 12.5 × 5 mm; the pin number and the channel name lay over the kind, and the signal and the load were
                   nowhere on the page.
Elsewhere:         EPLAN: a PLC connection point carries its designation, channel designation, address, function text and type of signal. Its help
                   does not say how they are laid out, so the layout is dcad's own.
Decision:          1. An I/O channel placed alone is a **card**: a channel box (CR-50) of one channel, 35 × 25 mm, its pin down. Head: tag and part.
                      Then name, kind (`DI`, `AI`, `PWM` …, the same in every language), signal, and load with the rated current.
                   2. R and Mirror turn the pin (down, right, up, left; 45 × 25 mm beside), never the texts: the side is `BoxFunction.Side`,
                      null = down. In hand the pin is at the pointer. Given more channels, a card grows into a box where it stands.
                   3. In a box of several, each channel is a row of 7.5 mm with the same facts; `INPUT` / `OUTPUT` over a side that has only those.
                      Column widths follow the part, so neither a signal nor a further channel moves a pin.
                   4. The texts are fields (`TextField.Channel`: name, kind, signal, load), so each is shown, hidden and styled as any other.
                   5. Properties ▸ *I/O channel*: signal, load, side.
                   6. A symbol of a company's library that is chosen, or is the first of its function type, still draws the channel.
Not in it:         a signal or a load found from the wiring (the I/O list shows those): the card says what the project says of the channel.
Existing drawings: a channel drawn before as a small symbol stays as it is until it is placed again or drawn as a box; a box of CR-50 is drawn
                   the new way at once, its pins further apart.
Affected:          ADR 0023, docs/05-file-format.md, `items/device-functions.md` MD-14.

### CR-52  Revision history in the title block; making parts and symbols in steps    Status: Approved 2026-12-20 (owner: "duyet"), built the same day (a, b, c)
Raised:            2026-12-20, owner: the revision history need not be a separate thing, it is part of the title block, at its left and joined to
                   it, typed by hand to note the changes; and making a new symbol or part is hard and its workflow confusing.
Found:             1. The history was a block of its own above the title block, and only the newest row could be edited (CR-48).
                   2. *New symbol* asks for an id on the command line and nothing else. The symbol is always of the type *Black box* and no screen
                      changes that, so a coil a company draws is never offered for a coil.
                   3. A symbol is edited in the part editor, with the part's sections around it.
                   4. *New part* asks for the number first; pins are mapped afterwards, in a window of seven regions; a drawing of one's own is made
                      somewhere else first.
Elsewhere:         EPLAN prints revisions through the form of the plot frame, from data of the project and its pages; a part is made of function
                   templates, and the symbols offered are those of the function type.
Decision:          a. **Title block** (slice a). One block, the history at its left as high as the title block: `dcad/iso7200-revisions` (310 × 40 mm,
                      7 rows) on A3 and larger, `-a4` (262 × 35 mm, 6 rows) on A4 landscape. A4 portrait has no room beside 175 mm: its block
                      has 4 rows on top. The shipped frames use them; `dcad/*-landscape-revisions` and `dcad/revision-history-*` are no longer
                      shipped. A project keeps its copies until *Update from library*.
                   b. The history is one list for the project, written in Project properties ▸ *Revision history*: add (next index, today, the
                      author filled in), edit and remove any row. A double click on the history on a page opens it. The newest rows print, all are
                      kept; the *Rev* cell is the newest row's. `RELEASE` stays for who wants it and adds a row. This ends "older rows are read
                      only" of CR-48.
                   c. **Symbols** (slice b). *New symbol* is one dialog: what it draws (function type), what it starts from (a symbol, a box with
                      pins, blank, an SVG file), its name and library; the id is made from the name. The symbol editor shows drawing only: the
                      points the type needs with what is missing, the tools, the symbol's own properties with the type, which can be changed.
                   d. **Parts** (slice c). *New part* in three steps: kind → drawings and pins → number and library. In step two each piece shows
                      its picture, *Change drawing…* offers the symbols of its type, and *Draw a new one* comes back to the same step. The full
                      editor stays for what the steps do not ask.
Not in it:         a history per page; notes that wrap over several lines.
File format:       none.
Affected:          TB-01, TB-10, PR-02, SR-DEV-15, CR-48, `items/part-editor.md`, `items/symbol-editor.md`.

### CR-53  The channels of a controller are a table in New part    Status: Approved and built 2026-12-20 (owner: "hãy sửa")
Raised:            2026-12-20, owner: making an ECU or a PLC is still too complicated and takes too much room - with 50 I/O there are many adds,
                   every card is large, and a channel needs no picture.
Found:             Step two of New part showed each channel as a piece: a card about 90 px high with its symbol, added one at a time from the list
                   of every function type. A channel needs no picture there: a page draws it as a card or in a box (CR-50, CR-51).
Elsewhere:         EPLAN describes a PLC part as a table of function templates, one line for each connection, filled by multiplying and numbering;
                   Capital has a table of a device's pins.
Decision:          1. A piece whose function type has `io` is a line of a table (26 px), never a card: name, type, pins, largest current.
                   2. One line above it adds a run: type, count, name of the first, first pin (or a list, `1..16, A1..A8`), largest current.
                      Names and pins count up; it says what it will add, or why not, and then proposes the next run.
                   3. Selected lines (a run just added is) change type or current together, and go together.
                   4. The table is there for the groups under `electrical/control` and for any part that has a channel. Step three no longer asks
                      a channel's values; before, they went to the first channel only.
                   5. `X2.5` is pin 5 of the connector X2, which the part has as soon as a pin names it; a plain `5` is on the first one. A copied
                      part with several connectors is changed here too (owner, same day: "làm theo ý bạn đề xuất").
                   6. High-side and low-side outputs are called *Digital output (high-side)* / *(low-side)* and their channels DO1, DO2…: the owner
                      looked for DO and did not find it. A page still writes HS / LS, which tells the two apart.
                   7. *Can also be…* ticks the kinds a project may set the channels to (the part function's alternatives; the kinds with the same
                      points, as ADR 0023 §2 asks), for one line or all the selected ones; a column shows them (owner, same day: "ok").
Not in it:         other values of a new channel (PWM frequency, range), which a copied part keeps; pasting a table; a pin that is an input or an
                   output by choice - the two kinds have other points, which a function's alternatives may not. Not wanted (owner,
                   2026-12-20: "không cần quan tâm chân IO nhiều chức năng"): such a pin is dealt with in the project that needs it.
File format:       none.
Affected:          `items/part-editor.md` PE-01.

### CR-54  What wires land on at a device with no part    Status: Approved and built 2026-12-25 (owner: "Theo ý bạn")
Raised:            2026-12-25, from the review of the Schematic before the harness (docs/harness D-H78).
Found:             A device with no part was a part with one connector, whatever it is. A battery, a fuse and a relay drawn before a part
                      is chosen would each ask the harness for a plug.
Decision:          1. A function type says what a wire lands on at a device of it that has no part (`FunctionDefinition.Connection`: connector,
                      stud, blade, solder, flying leads; nothing said = a connector). It is library data, a column of Library ▸ Function
                      types. A new part of a group starts with it too.
                   2. Properties of a device with no part has *Wires land on*. Another choice is kept on the device
                      (`Device.Connection`); choosing what the kind says anyway keeps nothing.
                   3. A part's ports say it themselves, so the field is not there for a device with a part.
                   4. A project's copy of a type made before this says nothing: the library's type is asked (`FunctionTypes.ConnectionOf`).
Read it through:   Core `DeviceParts.ConnectionOf`, or the ports of `DeviceParts.TryBody`; never the fields.
Affected:          docs/05-file-format.md §7, `functions` and `devices` schemas, library/functions/dcad.json.

### CR-55  What the eye sees the hand can work    Status: Built 2026-12-26 (owner: "Hãy tự đề xuất và sửa cho đến khi đạt được mục tiêu này")
Raised:            2026-12-26, owner: "mắt nhìn thấy thì tay thao tác được, đo mức hiệu quả bằng số thao tác vẽ để xong 1 bản vẽ. Tránh việc chuyển
                   qua lại giữa các tab, trang … Đến bây giờ tôi cũng ko biết tạo trọn vẹn 1 linh kiện nó như thế nào".
Measured by:       a hand that presses only what is on the screen, with the mouse and the keyboard, in the app's own window
                   (`tests/Dcad.App.Tests/Effort`). One operation = one click, one drag, one key, or one text typed. A switch = a dialog,
                   another ribbon tab, another document.

                   | Job | Before | After |
                   |---|---|---|
                   | A work light circuit: 12 symbols, 11 wires in three styles, a real relay, a tag, a colour, a title, saved | 95 operations, 11 switches | 57, 1 |
                   | A relay nobody has: maker, number, two values, its two pieces on the page | 21, 3 | 13, 1 |
                   | A sensor with a symbol of its own, on the page | not measured | 11, 6 |
                   | A controller of 32 channels in the library | not measured | 14, 1 |

                   11 of the 38 saved on the circuit come from pulling a wire from pin to pin in one drag. The numbers are the limits of
                   `EffortTests`: a change that makes a job longer fails there. Raise one only with the owner.
Found:             1. Nothing to place was in sight: every kind of symbol went through a dialog over the page.
                   2. The tools of one drawing stood on three ribbon tabs, and picking a wire or a symbol took the ribbon to a fourth.
                   3. The second click with a relay part made another relay; its contact waited in the Devices tree. That was a defect.
                   4. A component was made in three steps, its pins as a list (`A1 → 86`) beside a picture, and changed in another, larger editor.
Decision:          1. **Palette** (changes CR-10, which had put every symbol in a dialog): the left column opens on *Insert* - *Most used*, then every
                      symbol by group (CR-40); a click takes one in hand, a drag drops it. One search finds symbols and real parts, the name itself
                      first. *All…* (P) stays the whole catalogue. I goes to the search. Right click: in or out of *Most used* (the stars of CR-40 d).
                   2. **Home is enough to draw**: the Insert tab is gone, its tools are on Home (Draw, Annotation); Snap moved to View; *New page* stands on
                      Page and in the Pages list only. The tab of a selection shows and does not come to the front. On a narrow window the last groups
                      show pictures without names; nothing leaves the screen. Back from an editor the ribbon is as it was left.
                   3. **Wires**: sizes and colours are buttons beside the page, and each style the drawing already has is one button. A wire is pulled from pin
                      to pin in one drag. Two wires on a pin are asked about once; the answer holds until the tool's option says otherwise.
                   4. **Pieces follow each other**: a part in pieces is placed coil, contact, then the next device; Esc leaves the rest for later. A contact
                      drawn after a coil is that relay's (the Tool tab chooses another device). A ground symbol is a place of the project's ground point
                      wherever it was picked, in its own style.
                   5. **A component on one page** (changes CR-52 c): what it is at the left, then maker and number, its pins **typed at the pin on the picture**, its
                      values. Save and place. *Draw it yourself* starts from the picture shown and asks nothing on the way. *Edit component…* (Properties,
                      right click in the palette, Library ▸ Create) is the same page: the project's copy, and the library's with it unless unticked; its
                      devices' wires follow a pin that is renamed. The large editor is *All fields…*.
                   6. **Less to read**: Properties asks for what most need first and folds the rest under *More*; technical data with nothing in it start
                      folded, and a field names its piece only when two have it; nothing selected shows the page; no preview of what is picked on the page.
                      A project opens on its page alone, without the Devices table. A first part that fits is assigned without the pairing dialog.
                   7. A value is no longer written across its symbol (a fuse's rating lay on the fuse).
Not in it:         the symbol editor and the large part editor themselves; the Library pages. They are for rare work now.
Read it through:   `CatalogSearch.Find` for what a search finds first; `SchematicPages.InHand` for what is in hand; `SymbolPinBoard` for a symbol with a
                   control at each pin; `NewPartViewModel.EditSession` for what the page saves.
File format:       none.

### CR-56  One window for a component, one table for its pins, each button once    Status: Built 2026-12-26 (owner, same day: "tạm thời ổn rồi")
Raised:            2026-12-26, owner, with a picture of the ADDPINS question: "quá trình add chân ECU, còn quá phức tạp, nhất là sau khi ta save và vào edit
                   lại … vào edit ta cũng phải vào được cửa sổ như lúc đầu khai báo … Đánh giá lại mức độ của các thành phần trong trang library, loại bỏ tất
                   cả các button dư thừa".
Compared with:     EPLAN keeps a part's connection points as rows of one tab (*Function templates*) of the one parts dialog, and has a connection point
                   of several functions; SOLIDWORKS Electrical edits a part in the dialog it was made in, with *Add multiple* and a count.
Found:             1. A part was edited in three places: the page it was made on (from a drawing), the large editor (from the Library page, F2) and the
                      Parts page. The one reached first was the hardest, and it asked for pins by a typed pattern in a question box.
                   2. The pins of a controller stood in three places: the table of channels, a field *Other pins*, cards. A spare pin had no name.
                   3. Two pages listed parts; New, Import, Export, Sources and Reload stood on the ribbon and on the page; the ribbon tab had 15 items.
                   4. The cells of the Parts page and of the vocabulary pages were empty (the grid found no indexer on the rows' list). A defect.
Decision:          1. **One window.** *Edit…* anywhere (Library page: button, F2, double click; parts table; palette; Properties; `EDITCOMPONENT`, of which
                      `EDITPART` is now another name) is the page of *New component*. A part of a read-only library is kept in the user's own, under its own id, and the page says so.
                      What the project and the library both hold can be changed together. *Duplicate…* is the same page on a copy. The large editor opens only
                      by *All fields…*; its pins are added in a field beside the button, not in a question.
                   2. **One table, every pin.** Pin, name, type, can also be, largest current. A pin nothing is drawn for is a line too (type *Just a pin*),
                      with a name; it gives way to a channel put on it. The line that adds a run has a field for the **connector**. Lines are ticked (Shift: a
                      range; the box above: all). Enter and the arrows go down the column; Enter no longer saves the part from a cell.
                   3. **Paste from Excel** (button, Ctrl+V): the pin table of a datasheet, with headings or without. What a pin is comes from its type column or its
                      name (`DIN/AIN` = a digital input that can also be analog; `CAN0_H` + `CAN0_L` = one line). What says nothing stays ticked, so its
                      type is chosen once. A pin the table has is changed; one that is part of a line of several pins is left.
                   4. **The Library page**: New, Edit, Place, Duplicate, Delete over the list, once. ⋯ *More* has what is done to whole libraries: folders,
                      reload, packages, the parts table (many parts at once), product groups, function types, cards. Double click edits; it had placed.
                      The ribbon tab has 7 items: Library, Plot frames, New component, New symbol, Update from library, Promote, Purge.
Measured by:       `EffortTests` (CR-55). A controller of 38 pins, all named, with supply, ground and CAN, from its pin table: 9 operations, 1 switch. That controller
                   opened again from the drawing by way of the Library page and given a second plug of 8 inputs: 10, 3. Neither was measured before.
Gone:              ribbon SR-LIB-04 (*Connector wizard* = New component ▸ Connector; `NEWCONNECTOR` stays), 05, 06, 07, 11, 12, 14, 15, 16 (in ⋯, or on the page; every
                   command stays); *New*, *Copy from* and *Delete* of the parts table; patterns `{n}` / `{a}` for pins (a list `A1..A8` does it).
Read it through:   `PinTable.Read` for a copied table, `PinKinds.Of` for what a name says, `PartChannels.PlainPin` for a line that is only a pin (never written to a part).
Not in it:         the symbol editor; the fields of the inspector stay editable in place. Not tried by a person yet.
File format:       none.

### CR-57  The screens go on changing and nothing breaks    Status: Approved 2026-12-26 without point 2 (owner: "đang dev nên bỏ, tạo lại project. Còn lại làm theo ý bạn")
Raised:            2026-12-26, owner: "tương lai ta sẽ hoàn thiện tiếp giao diện và các thao tác trên app nên bạn rà soát lại kiến trúc để chuẩn bị cho các việc
                   phát sinh mà không bị vỡ app". The review with its measurements: [architecture-review-2026-12-26.md](../need_to_fix/architecture-review-2026-12-26.md).
Found:             1. The layers hold: CR-55 and CR-56 changed no file of Core, Engine or IO.
                   2. None of the six projects the owner had saved opens any more: the format changes in place at version 1 (CR-04), and an unknown field refuses the file.
                   3. Nothing catches an exception that no barrier did: a click handler that throws ends the app, with no log. 66 tasks are started and
                      forgotten: what they throw is seen by nobody.
                   4. A screen can go blank or a command lose its last button with every test green (the parts table, empty from 2026-12-13 to 12-26).
                   5. Three classes hold most of what changes: `MainWindowViewModel`, `SchematicPages`, `SheetEditorViewModel`.
Proposed:          1. **Safety net**: one handler of what nothing caught (autosave at once, a log file, say it, go on when possible); a task is started through one
                      function that says its failure; an architecture test forbids `_ = …Async()`.
                   2. *Not taken (owner)*: a promise that saved projects open in every later version. CR-04 stands: the format changes in place, a project of an
                      older form is made again. To be asked again before the first release.
                   3. **Guards for screens**: every command has a place to press or is on a list of typed ones; a command run by name exists; a broken binding
                      fails the tests that run the whole app; tests find a field by its name, not by its position.
                   4. `CLAUDE.md` keeps the rules and the map of the code; the history goes to docs.
                   5. **The three classes are split** as CR-49 says, slice by slice with no change of behaviour, what every canvas needs first (harness); a file may
                      not grow past what it is.
Built 2026-12-26:  1 = `CrashGuard`, `BackgroundTask.Run`, `NothingFailsUnseenTests` (tried on a real window: without it a click that throws closes the app). 3 =
                   `CommandPlacesTests`, `BindingWatch` in `WholeAppRun` (it finds the empty parts table when that defect is put back). 4 = `CLAUDE.md` from 57 000
                   to 10 500 characters, the history word for word in [build-history.md](../build-history.md).
                   5, first of three: `SchematicPages` from 2236 to 625 lines, its work in seven classes with one task each (`PageListActions`, `PageNavigation`,
                   `PlacingActions`, `DeviceActions`, `PageDialogs`, `NumberingActions`, `CheckActions`); no behaviour changed, tests changed by names only. No file may
                   grow past 800 lines or past what it is (`FileSizeTests`). `SheetEditorViewModel` and `MainWindowViewModel` follow before the harness.
                   Found by 3: six commands named by no button - NAVIGATEBACK, NAVIGATEFORWARD, PASTEMULTIPLE, SELFILTER, SHIELD, WIRESPECS: CR-58.
Order:             1, 3, 4 before the next change of a screen, 5 before the harness, the plugin part of CR-49 when something needs it.
File format:       no change.

### CR-58  A place to press for what was only typed    Status: Built 2026-12-26 (owner: "Ok làm đi")
Raised:            2026-12-26, by `CommandPlacesTests` (CR-57): six commands named by no button or menu.
Built:             1. View ▸ Zoom, in the two free places under *100 %*: **Back** (SR-VIEW-13, `NAVIGATEBACK`) and **Forward** (SR-VIEW-14, `NAVIGATEFORWARD`), the history
                      of jumps of XR-06. A group of their own made the tab wider, and groups after it lose their texts on a 1366 screen.
                   2. View ▸ Show ▸ **Wire data** (SR-VIEW-15, `WIRESPECS`), last in the group: size and colour beside the wire numbers. It turns the numbers on when they
                      are off (alone it drew nothing) and is pressed only when both show. No other item moved.
                   3. Right click on the empty page, under *Paste*: **Paste multiple…**, straight to its dialog (`PASTEMULTIPLE ?`); there when something is copied.
Not needed:        `SELFILTER`: Home ▸ Select ▸ *Selection filter* (SR-HOME-08) has done it since S7; the box sets the kinds itself, so the test did not see it.
Held back:         `SHIELD` in the menu of a wire. A shield group still shows nowhere (no drawing, table or field), and CR-32 d keeps it off the screen until it does.
Not in it:         the keys Alt+Left / Alt+Right and mouse buttons 4 / 5 of XR-06; a page opened by its tab or in the list is no jump and is not in the history.
File format:       none.

### CR-49  Ready for a second workspace and for plugins    Status: Proposed 2026-12-19
Raised:            2026-12-19, as CR-47. Comes after the Schematic sign-off (S9), before U4 (harness).
Found:             1. The registry takes `Tools` and `Representations` and nothing reads them; of an `EntityKinds` entry only its existence
                      is checked. So a plugin cannot draw on a page, bring a tool, or show properties and a menu for what it adds.
                   2. `ReportBuilder.Build` is a fixed list of six; a plugin can add a file format, not a table.
                   3. `SheetEditorViewModel` (3 files), `SchematicPages` and `MainWindowViewModel` have 2000 lines and more. The first holds what
                      every canvas needs (selection, snapping, running a tool, pan and zoom) together with what only schematic needs.
Decision:          1. What every canvas needs becomes one class the Schematic and the Harness pages both use; the schematic part stays.
                      `SchematicPages` splits by task: pages, going back and forth, placing, dialogs.
                   2. The page, the PDF and the command line draw a plugin's items; a plugin's tool runs by its command; its things have
                      properties and a menu. A report is a contribution, and the six built-in ones register the same way.
                   3. Proof: the sample plugin of the tests adds an item, a tool and a report, with no reference to the App.
Not in it:         loading plugins from a folder (ADR 0007 stage 2); network kinds as data (FlexRay when a project needs it).
Risk:              moving code breaks behaviour. Each slice moves one thing, changes no test but its names, and ends with the full suite.
Affected:          docs/15-extensibility.md, REP-14, REP-15, ADR 0016.
