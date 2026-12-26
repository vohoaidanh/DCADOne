> **Spec area of [docs/ui](../../README.md)** · Workspace: every workspace (module `Dcad.Modules.Library`) · Plan steps: **S3** (LB-01…LB-16), **S6** (LB-30…LB-36) ([PLAN.md](../../PLAN.md)) · Decisions: [CR-08](../../decisions.md#4-change-requests), [ADR 0019](../../../adr/0019-library-sources-editing-and-templates.md) · Data rules: [14-library-sharing.md](../../../14-library-sharing.md)

# 16 — Libraries: sources, Library Manager, Parts tab, upkeep

**Goal.** The user sees every part and symbol they can draw with, knows where each comes from, adds a company
folder in three clicks, finds a part in under a second among 10 000, and keeps a project in step with its libraries.

**Terms.** *Source* = a library folder with `library.json`. *Catalog* = all enabled sources merged by priority.
*Project library* = the project's own `parts/` and `symbols/` (`LocalParts`, `LocalSymbols`): copies of what it uses
plus what was made only for it.

---

## A. Sources and the library service (S3)

### LB-01 Sources and priority
Order, first wins: **project library › user sources in the order of Settings ▸ Libraries › bundled library ›
built-in parts**. Defaults at the first start: one user source *My library* (`<Documents>/dcad/Library`, id
`user.local`, created with an empty `parts/` and `symbols/` when missing). A source added later is put **first**
(a company library outranks the personal one, 14 §3); the user can reorder.
`AppSettings.LibrarySources: [{ Path, Enabled = true, ReadOnly = false }]`.
A source is shown read-only when `ReadOnly`, when it is the bundled one, or when a write probe (create and delete
`.dcad-write-test` in its root at load) fails.

### LB-02 Library service (Sdk contract, CORE-F5)
```csharp
namespace Dcad.Sdk.Library;
public enum LibrarySourceKind { User, Bundled }
public sealed record LibrarySource(string Id, string Name, string Path, string? Version, LibrarySourceKind Kind,
    bool Enabled, bool ReadOnly, bool Missing, int PartCount, int SymbolCount, int ProblemCount);
public sealed record LibraryProblem(string SourceId, string Code, string Message, string? File);
public readonly record struct LibraryResult(bool Succeeded, string? Error);   // Error is localized, ready to show

public interface ILibraryService
{
    IPartCatalog Catalog { get; }                      // one object for the app's life; content swapped on reload
    IReadOnlyList<LibrarySource> Sources { get; }      // priority order, bundled last
    IReadOnlyList<LibraryProblem> Problems { get; }
    event EventHandler? Changed;                       // on the UI thread, after a reload or any source change
    string? SourceOf(PartId id);                       // id of the winning source; null = not in the catalog
    string? SourceOf(SymbolRef id);
    IReadOnlyList<string> SourcesHaving(PartId id);    // every source holding that id (shadowed copies too)
    Task ReloadAsync();
    LibraryResult AddSource(string folder);            // needs library.json
    LibraryResult CreateSource(string folder, string id, string name);
    LibraryResult RemoveSource(string sourceId);       // forgets it; never deletes files
    LibraryResult MoveSource(string sourceId, int newIndex);
    LibraryResult SetEnabled(string sourceId, bool enabled);
    LibraryResult SetReadOnly(string sourceId, bool readOnly);
    LibraryResult SavePart(string sourceId, Part part);
    LibraryResult DeletePart(string sourceId, PartId id);
    LibraryResult SaveSymbol(string sourceId, LibrarySymbol symbol);
    LibraryResult DeleteSymbol(string sourceId, SymbolRef id);
}
```
`IUiHost.Library` returns it. Implementation: `Dcad.App.Parts.LibraryService` over `Dcad.IO.Project.Library`
(`LibraryStore`, `PartFile`, `SymbolFile`); `BundledLibrary.Load` is used only by it.

Rules:
- `ReloadAsync` reads the files on a background thread and swaps the catalog's content on the UI thread, then raises
  `Changed` once. Calls made while one runs are merged into one more run.
- Each enabled source root is watched (`FileSystemWatcher`, `*.json`, subfolders); a change triggers `ReloadAsync`
  after 500 ms of quiet. A watcher error is reported once as a problem `LIB_WATCH_FAILED` and the source still loads.
- `SavePart`: rejected when the source is read-only (`This library is read-only.` / `Thư viện này chỉ đọc.`), when
  `PartValidator` reports an error (the first error's message), or when a `SymbolMap` names a symbol the catalog and
  this source lack. The file is `parts/<manufacturer part of the id>/<mpn part of the id>.json`. When the file exists
  and its content differs, `Revision` becomes the stored revision + 1 whatever the argument says; a new file gets 1.
  Written to a temp file in the same folder, then renamed. Followed by a reload.
- `DeletePart` / `DeleteSymbol`: move the file to the OS recycle bin where the platform has one, else delete it.
  `DeleteSymbol` is rejected while a part of the same source maps the symbol
  (`{0} is used by {1} part(s) of this library: {2}` / `{0} đang được {1} linh kiện trong thư viện này dùng: {2}`, at
  most 5 ids then "…").
- `CreateSource`: id must match `^[a-z0-9]+(\.[a-z0-9-]+)*$` and differ from every loaded source's id; the folder must
  be empty or absent. Writes `library.json` (`formatVersion 1`, id, name, version `0.1.0`, author = the OS user name,
  license `Proprietary`).
- Two sources with one library id: the second is not loaded, problem `LIB_DUPLICATE_ID`.
- A file another program holds or a folder that cannot be read keeps what was loaded and adds the problem
  `LIB_READ_FAILED` (`The libraries could not be read: {0}` / `Không đọc được thư viện: {0}`); a failed reload never
  blocks the next one. `DeferReload()` (Sdk) groups several writes (a part and its symbols) into one reload, and the
  watcher's echo of the service's own writes is not another reload (code review 2026-11-14).
- A source whose folder is gone stays in the list as `Missing` (greyed, "Folder not found" / "Không thấy thư mục").

**Tests.** `LibraryServiceTests` (App.Tests, temp folders): priority and shadowing, add / remove / move, save bumps the
revision and the catalog object is the same instance after it, read-only refusal, delete-symbol refusal, duplicate id,
missing folder, a watcher-triggered reload after an outside file write (poll up to 5 s).

### LB-03 Settings ▸ Libraries (ST-10)
A page of the Settings dialog (`ISettingsPage`, id `library.sources`, contributed by the Library module), also opened
by the command `LIBSOURCES` and by the Library Manager's toolbar.

```
Libraries                                                           [Reset this page]
┌───┬───────────────────────────┬──────────────────────────────┬───────┬───────┬──────┐
│ On│ Name                      │ Folder                       │ Parts │ Symb. │ Lock │
├───┼───────────────────────────┼──────────────────────────────┼───────┼───────┼──────┤
│ ☑ │ ACME vehicle library      │ \\srv\eng\dcad-lib           │ 1 204 │   61  │  🔒  │
│ ☑ │ My library                │ C:\Users\me\Documents\dcad…  │    12 │    3  │      │
│ ▣ │ dcad base library         │ (bundled)                    │    60 │   45  │  🔒  │
└───┴───────────────────────────┴──────────────────────────────┴───────┴───────┴──────┘
[Add folder…] [New library…] [Remove] [▲] [▼] [Open folder] [Reload]
First in the list wins when two libraries have the same part.
```
- *On*: check box (`SetEnabled`); the bundled row is always on and cannot be removed or moved (always last).
- *Lock*: click toggles `ReadOnly` for a user source; a source that cannot be written shows the lock and the tooltip
  `This folder cannot be written.` / `Không ghi được vào thư mục này.` and cannot be unlocked.
- *Add folder…*: folder picker; a folder without `library.json`:
  `This folder is not a dcad library (no library.json). Use New library… to create one.` /
  `Thư mục này không phải thư viện dcad (thiếu library.json). Dùng Thư viện mới… để tạo.`
- *New library…*: dialog with Name (required), Id (pre-filled `user.<name slug>`, editable, validated as LB-02),
  Folder (picker, default `<Documents>/dcad/<name slug>`). OK creates it and adds it first.
- *Remove*: asks `Remove "{0}" from the list? Its files stay on disk.` / `Bỏ "{0}" khỏi danh sách? Các file vẫn còn
  trên đĩa.` (Remove / Cancel).
- *Reset this page*: only *My library* and the bundled one remain.
- Every change applies at once (no OK). Strings en / vi for every label above:
  Libraries / Thư viện; On / Bật; Name / Tên; Folder / Thư mục; Parts / Linh kiện; Symb. / Ký hiệu; Lock / Khoá;
  Add folder… / Thêm thư mục…; New library… / Thư viện mới…; Remove / Bỏ; Open folder / Mở thư mục; Reload / Nạp lại;
  the hint line / `Thư viện đứng trước được ưu tiên khi hai thư viện có cùng linh kiện.`

**Built (S3 b, CR-11).** `Dcad.Modules.Library.Sources`: `SourcesViewModel` over `ILibraryService` (every change at
once, the service's localized answer in `Message`, rows follow `Changed`), `SourceRowViewModel`, `SourcesView` (the
folder picker and file manager behind `ISourcesShell`), `SourcesSettingsPage`. *Remove* and *New library…* are asked
inside the page (a confirm bar, a form), not in another window. `LIBSOURCES` and Library ▸ Sources open Settings on this
page (`IUiHost.ShowSettingsAsync`).

**Tests.** `SourcesViewModelTests` (Library module tests, view model): order and the fixed bundled row, the switches,
moves among the user sources, remove asks first, the service's refusal shown, the suggested id and folder, reset.

## B. Library Manager (S3)

### LB-04 The document
Document kind `library.manager` (module Library, workspace `*`, one instance, title *Library* / *Thư viện*, icon
`local_library`). Opened by `LIBRARY` (`Ctrl+Shift+L`), ribbon Library ▸ Library Manager (SR-LIB-01), File ▸ Library,
and the Parts tab's toolbar button. Works with no project open (project-only actions are disabled).

```
┌ Library ───────────────────────────────────────────────────────────────────────────────────────┐
│ [Parts | Symbols]  [🔍 Search…                    ] [★] [+ New ▾] [Edit] [Duplicate] [Delete]   │ 40 px
│                                                     [Import…] [Export…] [Sources…] [⟳]          │
├──────────────────┬─────────────────────────────────────────────────────┬───────────────────────┤
│ SOURCES          │ ◆ MPN            Maker    Description      Cat.  Pins │  ┌─────────────────┐ │
│ ▣ All            │ ● fuse-ato-10a   Generic  Blade fuse 10 A  Fuse   2   │  │   preview        │ │
│   In this project│ ◐ relay-xyz      ACME     Mini relay       Relay  5   │  │   240 × 180      │ │
│   ACME vehicle…  │ ○ bcm-48         Generic  Body control     ECU   48   │  └─────────────────┘ │
│   My library     │ …                                                     │  fuse-ato-10a         │
│   dcad base      │                                                       │  Generic · Fuse       │
│ CATEGORIES       │                                                       │  Source: dcad base 🔒 │
│ ▣ All (1 276)    │                                                       │  Revision 1 · complete│
│   Fuse (41)      │                                                       │  ── Pins ──           │
│   Relay (18)     │                                                       │  P.1   10 A           │
│   …              │                                                       │  P.2   10 A           │
│                  │                                                       │  ── Used in project ──│
│                  │                                                       │  F1, F2 (page 1)      │
├──────────────────┴─────────────────────────────────────────────────────┴───────────────────────┤
│ 1 276 parts · 3 problems ⚠                                                                      │ 24 px
└────────────────────────────────────────────────────────────────────────────────────────────────┘
```
Left pane 200 px (resizable 150–400), details pane 300 px (resizable 240–500, collapsible with its header button);
sizes and the Parts / Symbols switch are kept in `AppSettings.LibraryManager`.

**Built (S3 c, CR-11).** `Dcad.Modules.Library`: `LibraryManagerDocumentKind` (`library.manager`, every workspace,
`UsesWholeWidth`), `LIBRARY` / `LIB` and Library ▸ Library Manager. Layers (D-70): `Catalog` (`LibraryIndex`,
`LibraryQuery`, `LibraryTree`, `Previews`; an architecture test keeps it free of Avalonia), `Browser` (one
`LibraryBrowserState`; tree, list and details view models never reference each other; a details tab is a
`DetailSection` built by `DetailSections`, shown by a data template). The tree is *All libraries · This project ·
each library · Built-in* (D-67); since CR-41 these are a list, and one tree of groups stands below it for the library chosen
(product groups for parts, [symbol groups](symbol-groups.md#3a-the-library-page-cr-41) for symbols, arranged there). Pane widths and favourites are kept with `IUiHost.Settings`. Problems (LB-08) show
in a strip at the bottom of the manager rather than an Output tab. Shadowed copies show the winning copy's content
(the service keeps only the winner); the details say which library hides them.

**Since CR-42 / CR-43** the page is: one toolbar with the search box (filters behind its funnel); the left pane with the tabs
*Symbols*, *Parts*, *Groups* at its head, the libraries (one line each) and the groups; the table (cards are the other view); the inspector; a bottom bar with the state of the
libraries, the package actions, *Open in editor* and *Place*. The pane widths are kept under `library.manager.layout`.

**Since CR-56** (2026-12-26): New, Edit, Place, Duplicate and Delete are the toolbar's and stand nowhere else; ⋯ *More* at its right has the library folders, reload,
packages, the parts table, product groups, function types and the cards; the bottom bar only says the state (and has Save while groups are arranged).

### LB-05 List: columns, filters, search
- **Parts** columns (ProDataGrid, virtualized, sortable by a header click, widths kept): status icon (●
  complete or verified, ◐ partial, ○ draft, per `PartValidator`; ◇ for a template), MPN, Maker, Description,
  Category (localized), Pins (total), Value (`DisplayValue`, SF-05), Source (name; 🔒 when read-only), Rev.
  Default sort: MPN.
- **Symbols** columns (CR-42): picture, Name with the id below, Function type, Group with the library that decides it, Pins,
  Prefix, Variant, Status (*Default*, *Moved from …*, *Hidden in Insert*, hidden by another library).
- **Parts** use the same table (CR-42): MPN with the description below, Maker, Category with the library below, Pins, Value, Rev.,
  Status.
- One row per id per source: a shadowed copy (a lower-priority source has the same id) is listed greyed with the
  tooltip `Hidden by "{0}"` / `Bị "{0}" che`; *All* shows them only when the left pane selects that source.
- **Left pane.** *Sources*: All · In this project (only with a project; local parts / symbols) · each source.
  *Categories*: All (count) · every category present, with counts for the selected source. One selection per group;
  both filter the list together.
- **Search box** (`Ctrl+F`): every term must match MPN, maker, id, description, category name, a keyword, an
  attribute value or (symbols) a name in either language. `key:value` terms match a field exactly:
  `cat:fuse`, `maker:acme`, `pins:5`, `pins:>=12`, `source:my`, `value:20`. Runs on each keystroke; budget 50 ms for
  10 000 parts (test `LibraryFilterBenchmarkTests`, Release).
- **★** shows favourites only (`AppSettings.FavoriteParts`, `FavoriteSymbols`); `Ctrl+D` toggles the star of the
  selected rows.
- Multi-select with Shift / Ctrl. Status line: `{n} parts` / `{n} symbols` (after the filter) and
  `{m} problems ⚠` (click = LB-08).

### LB-06 Details pane
For one selected part: preview (first role; ◂ ▸ step through roles, with the role name), MPN, maker · category,
source with lock, revision · completeness (click on a non-complete state lists what is missing, from
`PartValidationReport`), description, attributes (label · value · unit, CORE-B7), ports and pins (`port.pin`, name,
max current), symbols (role → symbol id), *Used in project*: devices by tag with their pages, each a link that selects
and reveals it (only with a project), *Also in*: other sources holding this id. For a symbol: preview with pin ids,
names (en, vi), id, category, keywords, source, revision, *Used by*: parts of the catalog mapping it (links select the
part in the Parts list). Several rows selected: `{n} selected` and the buttons that apply.

### LB-07 Actions
Toolbar, context menu (SC-CTX-12) and keys. "Writable" = the row's source is not read-only.

| Action (en · vi) | Key | Enabled when | Does |
|---|---|---|---|
| Place · Đặt | Enter | one part or palette symbol; a page is open | activates that page tab and takes it in hand (SY-19 / SF-03) |
| New device with this part… · Thiết bị mới với linh kiện này… | — | one device part; project open | New device dialog (DL-02) |
| New component… · Linh kiện mới… | Ctrl+N | — | the page of a new component (PE-01); what was saved is then selected |
| New symbol… · Ký hiệu mới… | Ctrl+Shift+N | — | symbol editor (SD-01) |
| Edit… · Sửa… | F2, double-click | one row | a part: the page it was made on (CR-56), also for a read-only library; a symbol: the symbol editor |
| Duplicate… · Nhân bản… | Ctrl+Shift+D | one part | the page of a new component, on a copy (CR-56) |
| Copy to library… · Chép vào thư viện… | — | ≥ 1 row | LB-09 |
| Delete · Xoá | Del | ≥ 1 row, all writable or all in the project | confirm, then `DeletePart` / `DeleteSymbol`, or `RemoveLocalPart` / `RemoveLocalSymbol` (rejected when used, CORE-F4) |
| Add to / Remove from favourites · Thêm vào / Bỏ khỏi yêu thích | Ctrl+D | ≥ 1 row | toggles |
| Show file · Hiện file | — | one row not from the project | opens the OS file manager with the file selected |
| Parts using this symbol · Linh kiện dùng ký hiệu này | — | one symbol | switches to Parts with the filter `symbol:<id>` |
| Update from library… · Cập nhật từ thư viện… | — | "In this project" selected; S6 | LB-30 |
| Promote to library… · Đưa lên thư viện… | — | project rows; S6 | LB-31 |

**Built (S3 d, CR-11).** One action table (`Browser.LibraryAction`, D-70) feeds the toolbar, the row's context menu and the
keys. Place runs the Schematic module's `PLACEPART <id>` / `PLACESYM <id>` by name (the page last worked on comes back);
the delete question and the copy dialog (LB-09) are shown inside the manager. Not yet: Edit / View (the part editor,
S4), Show file (the service does not say a part's file), symbols' copy / delete (S5), favourites first in DL-10.

Delete confirmation: `Delete {0} from "{1}"? The file goes to the recycle bin.` /
`Xoá {0} khỏi "{1}"? File được đưa vào thùng rác.`; several: `Delete {n} items from "{1}"? …`.

### LB-08 Problems
The status line's `⚠` opens Output ▸ *Library* (a panel tab contributed by the module, placement Bottom): one row per
`LibraryProblem`: source, code, message, file (click = Show file). Codes of `LibraryStore` today plus
`LIB_TEMPLATE_CLASH`, `LIB_DUPLICATE_ID`, `LIB_WATCH_FAILED`. A reload that ends with problems shows a toast
`Library loaded with {n} problem(s).` / `Đã nạp thư viện, có {n} vấn đề.` once per reload.

### LB-09 Copy target dialog
```
Copy to library
  To:      [ My library                          ▾]   writable sources + "This project"
  ☑ Also copy the symbols it uses                     parts only; default on
  [ Copy ] [ Cancel ]
```
An id that exists in the target: inline error `{0} already exists in "{1}".` / `{0} đã có trong "{1}".`; Copy is
disabled. Copy to a library = `SavePart` (+ `SaveSymbol` for symbols the target lacks). Copy to the project =
`AddLocalPart` (+ `AddLocalSymbol`) as one `Transaction` "Add {n} part(s) to the project". The copy's `Provenance`
keeps the original's licence and gets `Source = "copy"`, `File` = the original id.

## C. Parts tab (S3)

### LB-10 Parts tab v2 (SC-NAV-03)
> **CR-10 (2026-11-14):** the Parts tab is withdrawn; this content is the Part selection dialog
> [DL-10](dialogs.md#dl-10-part-selection-dialog-cr-10-step-s3-e3). The row model, badge and menu below still apply.

Same row model as the Symbols tab (SF-01): search box, ★ toggle, category combo, a *Recent* group (last 8 parts placed,
this project, this session), rows 40 px: 32 px thumbnail of the first role, MPN (semi-bold), status icon, ★, second
line `maker · description` (11 px). New in v2:
- a **source badge** at the right of the second line: `P` project, the first letter of a user source's name in a
  rounded box, nothing for the bundled library; tooltip = the source's name;
- the toolbar button `local_library` opens the Library Manager with the same search text;
- templates are listed (◇) and place as symbol-first does (value box in the Tool tab, SF-04);
- *Compatible only* keeps its S-U3.2 meaning (as many pins as the one selected device);
- the row context menu (SC-CTX-10): Place as new device · New device with this part… · Add to favourites · Edit part
  (S4) · Show in Library Manager.
The shell's own Filter box above the tab is hidden for the Parts and Symbols tabs (`INavigationTabContribution`
gets `HasOwnSearch`, default false).

### LB-11 Where a new device's part comes from
> **CR-10:** the shared picker is the Part selection dialog DL-10.

**Built (2026-11-14) for Change part / Assign part:** CHANGEPART opens DL-10 titled *Change part of {tag}*, with a
*Compatible only* box (on: the parts the device fits, SF-07, MD-07) and its own remembered search; the Change part
dialog then only pairs pieces and pins (*Choose another part…* goes back).

**Built (2026-11-14, CR-12 D-74) for New device:** the dialog is the Schematic module's; its *Choose part…* opens DL-10
titled *New device: choose its part* (accept button *Choose*, its own remembered search) and comes back with the values
typed so far; *Temporary 2-pin part* / *Temporary device* stay in the dialog (dynamic pins: not DL-10 rows).
`NEWDEVICE <part id>` (the Library Manager's *New device*) opens it with the part chosen. The old picker is gone, so
every part is chosen in DL-10, with the filter engine of LB-05.

### LB-12 Library tab of the ribbon
See the generated catalogue in [schematic.md §4](../schematic.md#4-ribbon) (tab *Library*, SR-LIB-01…SR-LIB-13).
Every view built from the catalog follows `ILibraryService.Changed`: an open selection dialog (DL-09, DL-10) reads its
rows again and keeps its search, its category (else *All*) and its selected row (else the first); the Devices
navigator rebuilds. *Reload* (⋯ on the Library page) is the command `LIBRELOAD` (global) and reports
`Libraries reloaded: {0} source(s), {1} part(s), {2} symbol(s), {3} problem(s).` (a warning when problems > 0).

## D. Upkeep and exchange (S6)

### LB-30 Update from library
`UPDATEPARTS` (SR-LIB-09, SR-DEV-16): compares every part and symbol of the project library with the catalog.
A project item is **outdated** when the catalog has the same id from the source named by its `SourceLibrary` with a
higher `Revision` (derived parts and `DerivedFrom` are gone, ADR 0023 §3). No item outdated:
toast `Everything is up to date.` / `Mọi thứ đều mới nhất.`

```
Update from library                                                     640 × 480, resizable
┌──┬────────────────────┬──────────────┬─────────┬────────────────────────────────────────┐
│☑ │ generic/relay-xyz  │ ACME vehicle │ 3 → 5   │ + pin 87b · − pin 87a (2 wires) · attr │
│☑ │ dcad.iec/fuse      │ dcad base    │ 1 → 2   │ drawing changed                        │
└──┴────────────────────┴──────────────┴─────────┴────────────────────────────────────────┘
Selected: generic/relay-xyz
  Pins removed: 87a   → wires 14, 15 end on it        [Map to ▾ 87b] or [Delete these wires]
  Pins added: 87b · Attributes changed: contactRating 20 A → 30 A · Symbols: unchanged
[ Update selected ] [ Cancel ]
```
- The *changes* column summarises `PartDiff.Compare(old, new)` (Core): pins added / removed / renamed (a rename = one
  removed + one added with the same position in the port and the same name), attributes, links, symbol maps, drawing.
- A removed pin that wires, harness cavities or I/O assignments use needs a choice per pin before *Update selected* is
  enabled: map to a pin of the new part, or delete the wires. Default: none (the row shows ⚠).
- *Update selected* runs one `Transaction` "Update {n} item(s) from library": per part `UpdateLocalPart(newPart,
  pinMap, dropWires)`, per symbol `UpdateLocalSymbol`; a derived part is re-derived from the new template. Rejected as
  a whole when any command is; the message names the item.
- DRC `DATA005` (exists) keeps warning for outdated parts; its fix button opens this dialog.

### LB-31 Promote to library
`PROMOTE` (SR-LIB-10, SR-DEV-17): for project parts and symbols whose `SourceLibrary` is null (made in the project)
or that the user selects in the Library Manager. Dialog = LB-09 with the title *Promote to library* / *Đưa lên thư
viện* and the target list without "This project". After `SavePart` succeeds the project copy gets `SourceLibrary` =
the target's id and the stored revision (`UpdateLocalPart`, one step "Promote {n} item(s)").

Built 2026-12-19 as one dialog for everything the project made (`Upkeep/PromoteDialog`); a row whose id the chosen library has
cannot be ticked and says so.

### LB-32 Export package
`LIBEXPORT` (⋯ on the Library page): a save dialog for a `.dcadlib` (zip of a library folder, 14 §2). Source = the source
selected in the Library Manager, or *This project* (the project library written as a library with id
`project.<project name slug>`). Parts whose `Provenance.License` starts with `Proprietary` are listed and left out
when the box *Leave out restricted parts* (default on) is ticked.

### LB-33 Import package
`LIBIMPORT` (⋯ on the Library page): open dialog for `.dcadlib`; checks before anything is written (14 §4): no absolute path, no
`..`, at most 20 000 entries, 200 MB unpacked, every `.json` parses as a manifest, part or symbol. Then a dialog:
library name, id, version, counts, target folder (default `<Documents>/dcad/<id>`), and when a source with that id is
loaded: *Replace "{0}" version {1} with {2}?* (Replace / Cancel; the old folder is renamed `<folder>.bak-<date>`).
The imported library is added as a source (first). Failure messages name the entry that failed.

### LB-34 Where used
Library Manager ▸ details ▸ *Used in project* (LB-06) and the command `WHEREUSED <part id>`: selects every device of
the part and reveals the first.

### LB-35 Purge unused
`PURGEPARTS` (SR-LIB-08): lists the project's local parts no device uses and local symbols no local part maps (a
template and a derived part count as used when a device uses a part derived from / deriving it). Dialog with check
boxes (all on), *Remove {n}*. One `Transaction` "Remove {n} unused library item(s)".

### LB-36 Tests (S6)
`PartDiffTests` (Core), `UpdateLocalPartTests` (pin map, drop wires, rejected when a used pin has no choice),
`LibraryPackageTests` (round trip; zip-slip, absolute path, oversized, bad JSON rejected with nothing written),
`UpdateFromLibraryViewModelTests`, `PurgeTests`.

## E. Acceptance

| Step | Given | When | Then |
|---|---|---|---|
| S3 | first start | open Settings ▸ Libraries | *My library* and the bundled library are listed; its folder exists |
| S3 | a folder made by *New library…* | copy a part JSON into it with the file manager | within 2 s the part is in the Parts tab with the source badge |
| S3 | two sources with the same part id | reorder them | the Parts tab shows the first one's; the Manager shows the other greyed "Hidden by" |
| S3 | Library Manager, 10 000 generated parts | type `cat:fuse 20` | the list updates as typed (no visible wait) |
| S3 | a part of a read-only source | F2 | the editor opens read-only with "Duplicate to edit" |
| S6 | a project using a part of *My library* | edit the part (remove a pin with a wire), save, *Update from library…* | the dialog lists it with the wire; after mapping the pin and *Update selected* the wire is on the new pin; one undo restores everything |
| S6 | a part made in the project | *Promote to library…* → My library | the part is in My library; the project copy names it as its source |
| S6 | My library | Export, remove the source, Import | the same parts and symbols are back |
