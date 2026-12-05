// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Localization;
using Dcad.App.Output;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project;
using Dcad.IO.Project.Library;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>RP-01 Export PDF, RP-02 Print: the dialog's choices and what an export does.</summary>
public sealed class ExportPdfViewModelTests
{
    private static (ProjectDocument Document, IPartCatalog Catalog) Machine()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "dcad.slnx")))
        {
            root = root.Parent;
        }

        var library = LibraryStore.Load([Path.Combine(root!.FullName, "tests", "TestLibrary"), Path.Combine(root!.FullName, "library")]);
        return (ProjectStorage.Load(Path.Combine(root.FullName, "samples", "machine-24v.dcad")).Document, new InMemoryPartCatalog(library.Parts, library.Symbols));
    }

    private static SheetId Page(ProjectDocument document, int number) => document.Sheets.Values.Single(s => s.Number == number).Id;

    [Fact]
    public async Task Export_WritesThePages_ToTheFile_RemembersItsFolder_AndSaysSo()
    {
        var (document, catalog) = Machine();
        var folder = Directory.CreateTempSubdirectory("dcad-export-");
        try
        {
            var reports = new List<(string, MessageSeverity)>();
            string? remembered = null;
            string? exported = null;
            var path = Path.Combine(folder.FullName, "out", "machine.pdf");
            var vm = new ExportPdfViewModel(document, catalog, Page(document, 2), path, print: false, (m, s) => reports.Add((m, s)), f => remembered = f);
            vm.Exported += (_, p) => exported = p;
            Assert.Equal("en", vm.Language.Code); // the project's print language (English unless set)
            Assert.True(vm.IsAll);

            await vm.ExportCommand.ExecuteAsync(null);

            Assert.Null(vm.Error);
            Assert.Equal(path, exported);
            Assert.True(new FileInfo(path).Length > 0);
            Assert.Equal(Path.GetDirectoryName(path), remembered);
            Assert.Contains(reports, r => r.Item2 == MessageSeverity.Success && r.Item1 == Strings.Format(Strings.PdfExported, path, document.Sheets.Count));
            Assert.False(vm.IsBusy);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task ARangeWithAMissingPage_IsSaidAsTyped_AndNothingIsWritten()
    {
        var (document, catalog) = Machine();
        var path = Path.Combine(Path.GetTempPath(), "dcad-never-" + Guid.NewGuid().ToString("N") + ".pdf");
        var vm = new ExportPdfViewModel(document, catalog, null, path, print: false, (_, _) => { });

        vm.IsRange = true;
        vm.RangeText = "1-2, 9";
        Assert.Equal(Strings.Format(Strings.PdfPageMissing, 9), vm.RangeError);
        vm.RangeText = "2-1";
        Assert.Equal(Strings.Format(Strings.PdfRangeInvalid, "2-1"), vm.RangeError);

        await vm.ExportCommand.ExecuteAsync(null);
        Assert.NotNull(vm.Error);
        Assert.False(File.Exists(path));

        vm.RangeText = "3, 1";
        Assert.Null(vm.RangeError);
        Assert.Equal([Page(document, 1), Page(document, 3)], vm.SelectedPages());
        vm.IsAll = true;
        Assert.Null(vm.RangeError); // only a range in use is checked
    }

    [Fact]
    public void CurrentPage_IsThePageShown_AndOffWhenNoneIs()
    {
        var (document, catalog) = Machine();
        var shown = new ExportPdfViewModel(document, catalog, Page(document, 3), "x.pdf", print: false, (_, _) => { });
        Assert.True(shown.HasCurrentPage);
        Assert.Equal("3", shown.RangeText); // a range starts at the page shown
        shown.IsCurrent = true;
        Assert.Equal([Page(document, 3)], shown.SelectedPages());

        var none = new ExportPdfViewModel(document, catalog, SheetId.New(), "x.pdf", print: false, (_, _) => { });
        Assert.False(none.HasCurrentPage);
        none.IsCurrent = true;
        Assert.Empty(none.SelectedPages());
    }

    [Fact]
    public async Task Print_WritesToTheTempFolder_AndKeepsNoFolder()
    {
        var (document, catalog) = Machine();
        string? remembered = null;
        string? exported = null;
        var vm = new ExportPdfViewModel(document, catalog, null, string.Empty, print: true, (_, _) => { }, f => remembered = f);
        vm.Exported += (_, p) => exported = p;
        Assert.Equal(Strings.PdfPrintTitle, vm.Title);
        Assert.False(vm.IsExport);
        vm.BlackAndWhite = true;

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.NotNull(exported);
        Assert.StartsWith(Path.Combine(Path.GetTempPath(), "dcad-print"), exported, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(exported));
        Assert.Null(remembered);
        File.Delete(exported);
    }

    [Fact]
    public void CancelWhileIdle_ClosesTheDialog()
    {
        var (document, catalog) = Machine();
        var vm = new ExportPdfViewModel(document, catalog, null, "x.pdf", print: false, (_, _) => { });
        var closed = false;
        vm.Closed += (_, _) => closed = true;
        vm.CancelCommand.Execute(null);
        Assert.True(closed);
    }

    [Fact]
    public void TheDefaultFile_IsTheLastFolderElseTheProjectsOutput_NamedByProjectAndDay()
    {
        var day = new DateTimeOffset(2026, 11, 15, 9, 0, 0, TimeSpan.Zero);
        Assert.Equal(Path.Combine("C:\\p", "output", "Head_lamp-2026-11-15.pdf"), ExportPdfViewModel.SuggestedPath("C:\\p", null, "Head/lamp", day));
        Assert.Equal(Path.Combine("D:\\pdf", "Headlamp-2026-11-15.pdf"), ExportPdfViewModel.SuggestedPath("C:\\p", "D:\\pdf", "Headlamp", day));
        Assert.Equal("dcad", ExportPdfViewModel.SafeName("  "));
    }
}
