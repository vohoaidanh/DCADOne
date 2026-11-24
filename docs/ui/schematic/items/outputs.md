> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **S8** ([PLAN.md](../../PLAN.md)) · Decisions: [CR-07, CR-08](../../decisions.md#4-change-requests) · Report rows: [06-harness-engine.md §7](../../../06-harness-engine.md) · Covers M6-T1, T2, T3 (export), T4, T5, T7 (schematic scope)

# 20 — Outputs: PDF, print, tables, Excel / CSV, wire numbering

**Goal.** A finished schematic leaves the app as a multi-page vector PDF that looks like the screen, and as a device
list, wire list and bill of materials a purchaser or a harness shop can open in Excel.

**Not in S8** (stay in M6 / later): Excel import (M6-T3), Release and revisions (M6-T6), ECU pinout, I/O list and
Networks grids (M6-T8), a device list drawn on a page (SR-PAGE-13), direct output to a printer driver, clickable
cross-references inside the PDF.

---

### RP-01 Export PDF (`EXPORTPDF`, File ▸ Export ▸ PDF, SR-OUT-01)
```
Export PDF                                                     480 × auto
  Pages:    (•) All (12)   ( ) Current page   ( ) Pages [ 1-3, 5        ]
  Colour:   (•) Colour     ( ) Black and white
  Language: [ Tiếng Việt ▾]          title-block captions and page-kind texts (PrintSettings; default vi, Q11)
  ☐ Cover and contents pages first   (on when the project has them; keeps their page numbers)
  File:     [ C:\…\Headlamp-2026-11-10.pdf                 ] […]
  ☑ Open the file when done
  [ Export ] [ Cancel ]
```
- Page ranges: numbers and `a-b`, comma-separated, by **page number**; unknown numbers are an inline error
  `Page {0} does not exist.` / `Không có trang {0}.`
- Default file: `<project folder>/output/<project name>-<yyyy-MM-dd>.pdf`; the last folder is kept per project.
- One PDF, one page per sheet in page-number order, each at its template's paper size, vector (text as text with the
  embedded Inter font), drawn by the screen renderer with `RenderOptions.Print`: light style, no grid, no free-pin
  markers, no selection, no DRC markers, no lock glyphs. *Black and white*: every stroke and text black, fills kept
  only for filled primitives; wire colour is shown by its code text, never by line colour.
- Implementation: `PdfExporter.Export(Stream, ProjectDocument, IReadOnlyList<SheetId>, PdfOptions)` in `Dcad.Canvas`
  (one `SKDocument`, the existing single-sheet method becomes a call of it); `Dcad.Plugins.Pdf` contributes the
  command, the dialog and the File ▸ Export entry. Runs on a background thread over the immutable snapshot with a
  progress toast `Exporting page {0} of {1}…` / `Đang xuất trang {0}/{1}…` and Cancel.
- Budget: 50 A3 pages of the acceptance project in under 5 s (Release), file under 5 MB without images.
- Failure (file locked, no access): `Cannot write {0}: {1}` / `Không ghi được {0}: {1}`; nothing partial is left
  (written to a temp file, then renamed).
**Tests.** `PdfExportTests`: page count and sizes read back from the PDF, page order, range parsing, B&W has no
coloured stroke (render to bitmap and sample), the text "Đèn pha trái" is extractable, a locked target reports and
leaves no file.
Built (S8 b, D-101): `Dcad.Canvas.Rendering` - `PdfExporter.Export(stream, document, sheets, PdfOptions)` /
`ExportToFile` (temp file, then moved into place) / `PlotFrameOf` / `PrintOptions`, `PdfOptions` (catalog, black and
white, language, extra render items, progress), `PageRanges`, `TitleBlockCaptions` (`Resources/PrintStrings*.resx`;
null `RenderOptions.Captions` = the project's print language, on screen too), `DrawingStyle.Monochrome` +
`RenderOptions.Monochrome`. The shell's `Output.ExportPdfViewModel` / `ExportPdfDialog` (progress and Cancel in the
dialog), commands `EXPORTPDF`, `PRINT` (Ctrl+P), File ▸ Export and Print (SH-FILE-09, 10); the last folder per project
in the module settings key `output.pdfFolders`. PdfPig reads the PDFs back in tests only (docs/08). 52 A3 pages take
well under the budget.

### RP-02 Print (`PRINT`, `Ctrl+P`, File ▸ Print, SR-OUT-02)
The Export PDF dialog titled *Print* (`In`) without the File row: it writes to the OS temp folder and opens the PDF
in the system's default viewer, where the user prints. Stated in the dialog:
`dcad makes a PDF and opens it; print from the viewer.` / `dcad tạo file PDF rồi mở ra; hãy in từ trình xem.`
(Avalonia has no cross-platform printing; direct printing is Deferred.)

### RP-03 Report rows (Engine, M6-T2)
`Dcad.Engine.Reports.ReportBuilder` — pure functions of the document (and nets for the wire list), deterministic
order, no UI types:
```csharp
public sealed record ReportColumn(string Key, ReportValueKind Kind);      // Text | Number | Count | Boolean
public sealed record ReportTable(string Id, IReadOnlyList<ReportColumn> Columns, IReadOnlyList<IReadOnlyList<object?>> Rows);
public static class ReportBuilder {
    public static ReportTable DeviceList(ProjectDocument d, IPartCatalog c);
    public static ReportTable WireList(ProjectDocument d, IPartCatalog c);
    public static ReportTable Bom(ProjectDocument d, IPartCatalog c);
}
```
| Report | Columns (key · en · vi) | Order |
|---|---|---|
| `devices` | tag · Tag · Mã hiệu; description · Description · Mô tả; value · Value · Giá trị; maker · Maker · Hãng; mpn · Part number · Mã linh kiện; category · Category · Nhóm; location · Location · Vị trí; parent · Parent · Thuộc; pages · Pages · Trang ("1, 3") | tag, natural order (K2 before K10) |
| `wires` | number · Number · Số dây; signal · Signal · Tín hiệu; csa · CSA (mm²) · Tiết diện (mm²); color · Colour · Màu; type · Wire type · Loại dây; from · From · Từ (`K1.X1.87`); to · To · Đến; pages · Pages · Trang; locked · Locked · Khoá số | number, natural order |
| `bom` | item · Item · STT; qty · Qty · SL; maker; mpn; description; category; value; tags · Tags · Mã hiệu ("F1, F2, F5") | category name, then maker, then mpn; one row per part id; devices of built-in parts (splice, ground point) are left out; a generic device (SF-07) is a row with maker `—` and the template's description |

Wire length, harness and terminals of 06 §7 are added to `wires` by U4.4 / U4.5.
Built (S8 a): `Dcad.Engine.Reports` - `ReportBuilder`, `ReportTable` (cells are `string`, `double`, `int` or `bool`;
`ColumnIndex(key)`), `ReportIds`, `NaturalOrder` (digit runs as numbers; use it for every tag or number order).
Nothing in a row is localized: headers, category names and yes / no are the renderer's. *Value* is
`PartTemplates.DisplayValue`; a part that stands in for a real one (SF-07, the built-in generic placeholders too)
has the maker `ReportBuilder.NoMaker` in both the device list and the BOM; `ReportBuilder.IsLeftOutOfBom` = the
built-in splice, ground point and inline connector. *Signal* is the net's name (`DerivedModel.Nets`), so an unnamed
net reads `N1`…
**Tests.** Golden tables for `samples/headlamp.dcad` and the acceptance project (`ReportBuilderTests`).

### RP-04 BOM table (`BOM`, SR-CHECK-09) and list buttons
Document kind `schematic.bom`: a read-only grid of `ReportBuilder.Bom`, rebuilt on every document change while
shown; a click on a row selects its devices (cross-probing); columns sortable; toolbar *Export…* (RP-05).
SR-CHECK-07 Device list = `DEVICES`, SR-CHECK-08 Wire list = `WIRES` (the existing tables); each table gets the same
*Export…* button.
Built (S8 d): `Bom.BomDocumentKind` / `BomTableViewModel` (`BOM`, SR-CHECK-07…10 bound; rebuilt on document and
library changes while shown; headers from `Sdk.Reports.ReportText` in the UI's language); *Export…* runs
`EXPORTTABLES <report id>`, which ticks only that table (D-102). **Tests.** `BomTableViewModelTests`.

### RP-05 Export tables (`EXPORTTABLES`, File ▸ Export ▸ Tables, SR-CHECK-10)
```
Export tables                                                  460 × auto
  ☑ Device list    ☑ Wire list    ☑ Bill of materials
  Format:   (•) Excel workbook (.xlsx)   ( ) CSV files
  CSV separator: [ ; ▾]     ( , ; tab — enabled for CSV; default by the print language: vi → ;  en → , )
  Language: [ Tiếng Việt ▾]         column headers
  File / folder: [ C:\…\output\Headlamp-tables.xlsx        ] […]
  ☑ Open when done
  [ Export ] [ Cancel ]
```
- **xlsx**: one sheet per report named by its localized title; header row bold, frozen, auto-filter; numbers written
  as numbers; column widths fitted (max 60); a last sheet *Info* with project name, number, revision, export time
  (ISO 8601) and dcad version. Written by `Dcad.Plugins.Excel` with ClosedXML (08-tech-stack).
- **CSV**: one file per report `<project>-<report id>.csv`, UTF-8 with BOM, CRLF, RFC 4180 quoting, numbers with `.`
  whatever the language.
- Contract (Sdk, CORE-F7): `Dcad.Sdk.Reports.IReportRenderer { string Id; string Name(culture); string Extension;
  void Write(Stream stream, IReadOnlyList<LocalizedReport> reports); }`, `LocalizedReport(ReportTable Table, string
  Title, IReadOnlyList<string> Headers)`; `IPluginRegistry.ReportRenderers`. CSV is the shell's built-in renderer;
  xlsx comes from the Excel plugin (absent plugin → the xlsx choice is disabled with the tooltip
  `The Excel plugin is not installed.` / `Chưa cài plugin Excel.`).
**Tests.** `ExcelExportTests` (read back with ClosedXML: sheets, headers in vi, numeric cells), `CsvExportTests`
(BOM bytes, quoting of `;` and `"`), golden CSV for the sample.
Built (S8 d, D-102): `Dcad.Sdk.Reports` (`IReportRenderer` + `OneFilePerReport` and a `ReportInfo` argument,
`LocalizedReport`, `ReportText`, `CsvReportRenderer`), `IPluginRegistry.ReportRenderers` (ids unique, `csv` taken),
`Dcad.Plugins.Excel.ExcelPlugin` / `ExcelReportRenderer`, App `Output.ExportTablesViewModel` / `ExportTablesDialog`
(`EXPORTTABLES` alias `EXPORTEXCEL`; last folder per project under `output.tableFolders`; each file written beside its
target and moved over it). Tests: `ExportTablesViewModelTests` (xlsx read back, CSV files, no plugin, a locked file),
`Dcad.Sdk.Tests.ReportExportTests` (localizing, CSV bytes and quoting, golden `Golden/headlamp-bom.vi.csv`, kept
byte for byte by `.gitattributes`).

### RP-06 Wires table: bulk edit (M6-T1)
The Wires table (`schematic.wires`) becomes editable like the Devices table: Number, Signal, CSA, Colour, Wire type,
Locked. Every cell edit is one command; colour is checked against the colour table; a taken or empty number is
refused inline.
- **Fill**: with several rows selected, typing in a cell and `Ctrl+Enter` applies the value to that column of every
  selected row, one `Transaction` ("Edit n wires").
- **Paste** of tab-separated text from the focused cell (validated first, all or nothing, as the Devices grid).
- Filter row: a text box per column (contains, case-insensitive; `=x` exact; numbers accept `>`, `<`).
- *From* / *To* are read-only links that select and reveal the pin's device.
**Tests.** `WireListViewModelTests`: edit, fill, paste rejected as a whole, filters.
Built (S8 c): `Wires.WireListViewModel` (`Edit`, `Fill`, `Paste(startRow, startColumn, text)`, `RevealEnd`, a filter
per column, `ShownText`) over `WireRowViewModel` rows (columns `WireColumn`: Number, From, To, CSA, Colour, Wire type,
Signal, Locked); natural order (`Engine.Reports.NaturalOrder`). A number is checked over the whole step, so two
wires may trade numbers in one paste; a CSA accepts `2,5`; colours are checked against the colour table (`BASE/STRIPE`);
a refused cell shows the wire again with the reason on the row. The padlock after a locked number (RP-07) is shown.

### RP-07 Wire numbering (`RENUMBER`, `LOCKNUMBERS`; SR-WIRE-17, SR-WIRE-18)
```
Renumber wires                                  420 × auto
  Wires:    (•) All   ( ) Selected (5)   ( ) This page
  Start at: [1]   Step: [1]
  Order:    [ By page, then left to right, top to bottom ▾]   or: By signal name, then page
  ☑ Skip locked numbers (always on, shown for information)
  Preview:  14 → 1 · 15 → 2 …   first 8, then "+ n more"
  [ Renumber ] [ Cancel ]
```
Runs `Dcad.Engine.Numbering.WireNumberer` (exists) and applies its result as one `Transaction` ("Renumber n wires").
Locked wires keep their numbers and their numbers are not reused. `LOCKNUMBERS` toggles `Wire.NumberLocked` of the
selected wires (none selected: asks `Lock all {n} wire numbers?` / `Khoá tất cả {n} số dây?`). A locked number shows
a small padlock after the number in the Wires table and in Properties.
**Tests.** `RenumberTests`: orders, start / step, locked wires untouched, undo.
Built (S8 e, D-103): Engine `WireNumberer.Renumber(document, nets, RenumberRequest)` (`Wires` = a subset or all,
`Start`, `Step`, `Prefix`, `WireOrder.ByPosition` / `BySignal`; numbers kept by locked wires and by wires left out
are skipped; only changed wires returned); Schematic `Wires.RenumberViewModel` / `RenumberDialog` (`RENUMBER` / `RN`,
SR-WIRE-17; defaults to the selection; preview of the first 8; one `RenumberWires` step), `SchematicPages.LockNumbers`
(`LOCKNUMBERS`, SR-WIRE-18; selected: lock, or unlock when all are locked; none: asks with Y / N). The padlock follows
the wire number in the Wires table and the Properties label. Tests: Engine `RenumberTests`, App `RenumberWiresTests`.

### RP-08 Command line (M6-T5)
`dcad-cli drc <project> [--format text|json]` (exit 0 no errors, 1 errors found, 2 cannot run);
`dcad-cli export pdf <project> -o <file> [--pages 1-3,5] [--bw] [--lang vi|en]`;
`dcad-cli export tables <project> -o <file.xlsx | folder> [--format xlsx|csv] [--lang vi|en] [--reports devices,wires,bom]`.
The CLI calls the same `PdfExporter`, `ReportBuilder` and renderers; no UI assembly is loaded.
**Tests.** `CliTests` on `samples/headlamp.dcad`: exit codes, files produced, unknown option = 2 with usage.
Built (S8 f): `Dcad.Cli.CliApp.Run(args, out, err)` (Program.cs only calls it); DRC rules and report formats come from
the bundled plugins through `PluginRegistry.Build` like in the app; `--library <folder>` (repeatable, first wins)
before the bundled `library/` copied next to `dcad-cli`; `export tables` picks csv for a folder target and xlsx for a
file, and writes through Sdk `ReportFiles` (shared with the dialog: names, write beside, then move). The CLI
references `Dcad.Canvas` for the PDF engine (D-101; architecture rule and docs/03 updated). Engine
`ReportBuilder.Build(id, …)` / `ReportIds.All` name the reports once. Tests: `tests/Dcad.Cli.Tests/CliTests`.

### RP-09 Ribbon and backstage
New ribbon tab *Output* (SR-OUT-01…05) and the enabled File ▸ Export / Print entries; see the generated catalogue in
[schematic.md §4](../schematic.md#4-ribbon) and SH-FILE-09, SH-FILE-10.
Built (S8 g): Output ▸ SR-OUT-01…05 = `EXPORTPDF`, `PRINT`, `EXPORTTABLES`, `BOM`, `RENUMBER` (the module's ribbon binds
the shell's commands by name); File ▸ Export (SH-FILE-09) is a backstage page of formats (`BackstageExportChoice`):
PDF and Tables run their commands, DXF (M8) and SVG (U4.8) show the step that brings them; File ▸ Print runs `PRINT`.
Tests: `RibbonTests.Ribbon_OutputTab_RunsTheExportCommands`, `MainWindowSmokeTests` (the Export page).

## Acceptance (S8)

| Given | When | Then |
|---|---|---|
| the acceptance project (4 pages) | `Ctrl+P`, All, Export | a 4-page PDF opens; frames, title blocks and Vietnamese text are sharp at 800 % in the viewer; no grid, no red pin circles |
| the same | Export PDF, pages `2-3`, black and white | 2 pages, no colour |
| the same | Export tables, xlsx, Vietnamese | a workbook with *Danh sách thiết bị*, *Danh sách dây*, *Bảng kê vật tư*, *Info*; quantities are numbers |
| the Wires table | select 5 rows, type `2.5` in CSA, `Ctrl+Enter` | 5 wires at 2.5 mm², one undo step |
| 14 wires, 3 locked | Renumber from 100 step 10 | 11 wires renumbered, the 3 locked keep their numbers |
| a terminal | `dcad-cli export pdf samples/headlamp.dcad -o out.pdf` | exit 0 and the file exists |
