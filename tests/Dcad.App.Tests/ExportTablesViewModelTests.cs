// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.CompilerServices;
using ClosedXML.Excel;
using Dcad.App.Localization;
using Dcad.App.Output;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Reports;
using Dcad.IO.Project;
using Dcad.IO.Project.Library;
using Dcad.Plugins.Excel;
using Dcad.Sdk.Reports;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>RP-05 Export tables: the dialog's choices, the xlsx read back with ClosedXML, the CSV files, nothing partial.</summary>
public sealed class ExportTablesViewModelTests
{
    private static readonly DateTimeOffset When = new(2026, 11, 16, 9, 30, 0, TimeSpan.FromHours(7));

    private static (ProjectDocument Document, IPartCatalog Catalog) Sample(string name, [CallerFilePath] string file = "")
    {
        var root = new DirectoryInfo(Path.GetDirectoryName(file)!);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "dcad.slnx")))
        {
            root = root.Parent;
        }

        var library = LibraryStore.Load([Path.Combine(root!.FullName, "tests", "TestLibrary"), Path.Combine(root!.FullName, "library")]);
        return (ProjectStorage.Load(Path.Combine(root.FullName, "samples", name + ".dcad")).Document, new InMemoryPartCatalog(library.Parts, library.Symbols));
    }

    private static ExportTablesViewModel Dialog(ProjectDocument document, IPartCatalog catalog, string folder, IReportRenderer[]? renderers = null,
        string? only = null, List<(string, MessageSeverity)>? reports = null) =>
        new(document, catalog, renderers ?? [new ExcelReportRenderer()], folder, (m, s) => reports?.Add((m, s)), only, now: () => When);

    [Fact]
    public async Task Xlsx_ASheetPerTable_InTheLanguageChosen_NumbersAsNumbers_HeaderFrozenAndFiltered_AndAnInfoSheet()
    {
        var (document, catalog) = Sample("machine-24v");
        var folder = Directory.CreateTempSubdirectory("dcad-tables-");
        try
        {
            var reports = new List<(string, MessageSeverity)>();
            var vm = Dialog(document, catalog, folder.FullName, reports: reports);
            Assert.Equal(ExcelReportRenderer.RendererId, vm.Format.Id); // the plugin's format first
            Assert.Equal("en", vm.Language.Code); // the project's print language (English unless set)
            vm.Language = vm.Languages.Single(l => l.Code == "vi");
            Assert.All(vm.Tables, t => Assert.True(t.IsChecked));
            string? exported = null;
            vm.Exported += (_, p) => exported = p;

            await vm.ExportCommand.ExecuteAsync(null);

            Assert.Null(vm.Error);
            var path = Path.Combine(folder.FullName, ExportPdfViewModel.SafeName(document.Meta.Name) + "-tables.xlsx");
            Assert.Equal(path, exported);
            Assert.Contains(reports, r => r.Item2 == MessageSeverity.Success && r.Item1 == Strings.Format(Strings.TablesExported, path, ReportIds.All.Count));
            Assert.Equal([path], Directory.GetFiles(folder.FullName)); // no temp file left

            using var book = new XLWorkbook(path);
            Assert.Equal(["Danh sách thiết bị", "Danh sách dây", "Bảng kê vật tư", "Danh sách I-O", "Sơ đồ chân ECU", "Mạng truyền thông", "Info"], book.Worksheets.Select(w => w.Name));
            var wires = book.Worksheet("Danh sách dây");
            Assert.Equal("Số dây", wires.Cell(1, 1).GetString());
            Assert.True(wires.Cell(1, 1).Style.Font.Bold);
            Assert.Equal(1, wires.SheetView.SplitRow);
            Assert.True(wires.AutoFilter.IsEnabled);
            var csa = ReportBuilder.WireList(document, catalog).ColumnIndex("csa") + 1;
            Assert.Equal(XLDataType.Number, wires.Cell(2, csa).DataType);
            Assert.Equal(ReportBuilder.WireList(document, catalog).Rows.Count + 1, wires.LastRowUsed()!.RowNumber());
            Assert.All(wires.ColumnsUsed(), c => Assert.InRange(c.Width, 6, 60));

            var bom = book.Worksheet("Bảng kê vật tư");
            Assert.Equal(XLDataType.Number, bom.Cell(2, 2).DataType); // quantity

            var info = book.Worksheet("Info");
            Assert.Equal(document.Meta.Name, info.Cell(1, 2).GetString());
            Assert.Equal("2026-11-16T09:30:00+07:00", info.Cell(4, 2).GetString());
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Csv_OneFilePerTable_InTheFolder_WithTheLanguagesSeparator()
    {
        var (document, catalog) = Sample("headlamp");
        var folder = Directory.CreateTempSubdirectory("dcad-tables-");
        try
        {
            var vm = Dialog(document, catalog, folder.FullName);
            vm.Format = vm.Formats.Single(f => f.Id == CsvReportRenderer.RendererId);
            Assert.True(vm.IsCsv);
            Assert.Equal(folder.FullName, vm.Target); // the file's folder
            Assert.Equal(',', vm.Separator.Value); // en
            vm.Language = vm.Languages.Single(l => l.Code == "vi");
            Assert.Equal(';', vm.Separator.Value);
            vm.Language = vm.Languages.Single(l => l.Code == "en");
            Assert.Equal(',', vm.Separator.Value);
            vm.Tables.Single(t => t.Id == ReportIds.Devices).IsChecked = false;

            await vm.ExportCommand.ExecuteAsync(null);

            Assert.Null(vm.Error);
            var name = ExportPdfViewModel.SafeName(document.Meta.Name);
            Assert.Equal([$"{name}-bom.csv", $"{name}-io-list.csv", $"{name}-networks.csv", $"{name}-pinout.csv", $"{name}-wires.csv"], Directory.GetFiles(folder.FullName).Select(Path.GetFileName).Order(StringComparer.Ordinal));
            var bom = File.ReadAllText(Path.Combine(folder.FullName, $"{name}-bom.csv"));
            Assert.StartsWith("Item,Qty,Maker", bom, StringComparison.Ordinal);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void WithoutTheExcelPlugin_TheXlsxRowIsShown_ButCsvIsChosen_AndXlsxCannotBe()
    {
        var (document, catalog) = Sample("headlamp");
        var vm = Dialog(document, catalog, Path.GetTempPath(), renderers: []);

        var xlsx = vm.Formats.Single(f => f.Id == ExportTablesViewModel.XlsxId);
        Assert.False(xlsx.IsAvailable);
        Assert.Equal(Strings.TablesNoExcel, xlsx.Tip);
        Assert.Equal(CsvReportRenderer.RendererId, vm.Format.Id);

        vm.Format = xlsx;
        Assert.Equal(CsvReportRenderer.RendererId, vm.Format.Id);
    }

    [Fact]
    public async Task ATablesExport_TicksOnlyThatTable_AndNoneTickedIsSaid()
    {
        var (document, catalog) = Sample("headlamp");
        var vm = Dialog(document, catalog, Path.GetTempPath(), only: ReportIds.Bom);
        Assert.Equal([ReportIds.Bom], vm.Tables.Where(t => t.IsChecked).Select(t => t.Id));
        Assert.All(Dialog(document, catalog, Path.GetTempPath(), only: "nope").Tables, t => Assert.True(t.IsChecked));

        vm.Tables.Single(t => t.IsChecked).IsChecked = false;
        await vm.ExportCommand.ExecuteAsync(null);
        Assert.Equal(Strings.TablesNoneChosen, vm.Error);
    }

    [Fact]
    public async Task ALockedFile_IsSaid_AndLeftAsItWas()
    {
        var (document, catalog) = Sample("headlamp");
        var folder = Directory.CreateTempSubdirectory("dcad-tables-");
        try
        {
            var vm = Dialog(document, catalog, folder.FullName);
            File.WriteAllText(vm.Target, "before");
            using (new FileStream(vm.Target, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                await vm.ExportCommand.ExecuteAsync(null);
            }

            Assert.NotNull(vm.Error);
            Assert.Equal("before", File.ReadAllText(vm.Target));
            Assert.Equal([vm.Target], Directory.GetFiles(folder.FullName));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
