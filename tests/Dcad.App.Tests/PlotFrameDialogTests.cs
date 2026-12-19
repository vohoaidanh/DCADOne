// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>CR-36 a: the Plot frame dialog - every frame once with where it is held, a preview with the active page, the pages it goes
/// to, TB-12 asked before anything changes, and the whole change (copy into the project, pages, moves, default) as one step.</summary>
public sealed class PlotFrameDialogTests
{
    private sealed record Setup(DocumentStore Store, SheetId Page1, SheetId Page2, SymbolInstanceId FarSymbol);

    /// <summary>Two A3 pages; on page 1 a lamp at x = 380, outside an A4 drawing area.</summary>
    private static Setup NewSetup()
    {
        var (lamp, page1, page2, symbol) = (DeviceId.New(), SheetId.New(), SheetId.New(), SymbolInstanceId.New());
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        IDocumentCommand[] commands =
        [
            new AddDevice(new Device { Id = lamp, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new AddSheet(new Sheet { Id = page1, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new AddSheet(new Sheet { Id = page2, Number = 2, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new PlaceSymbol(page1, new SymbolInstance { Id = symbol, DeviceId = lamp, Position = new Point2(380, 150) }),
        ];
        foreach (var command in commands)
        {
            Assert.True(store.Execute(command).Succeeded, command.Description);
        }

        return new Setup(store, page1, page2, symbol);
    }

    private static PlotFrame CompanyFrame() =>
        PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId] with { Id = "acme/a3", SourceLibrary = "acme.lib" };

    private static PlotFrameDialogViewModel Dialog(Setup s, SheetId? page, IEnumerable<PlotFrame>? library = null, string? chosen = null, List<Sheet?>? drawn = null) =>
        new(s.Store, library ?? [], new Dictionary<string, string> { ["acme.lib"] = "ACME" }, page, "en", chosen, (_, sheet, _) =>
        {
            drawn?.Add(sheet);
            return null;
        });

    [AvaloniaFact]
    public void TheDialog_ListsEveryFrameOnce_SaysWhereItIs_AndStartsOnThePagesFrame_PreviewedWithThatPage()
    {
        var s = NewSetup();
        var drawn = new List<Sheet?>();

        var vm = Dialog(s, s.Page1, [CompanyFrame()], drawn: drawn);
        _ = vm.Preview;

        Assert.Equal(vm.Options.Count, vm.Options.Select(o => o.Id).Distinct().Count());
        Assert.Equal(PlotFrameDefaults.A3LandscapeId, vm.Selected?.Id);
        Assert.True(vm.Selected?.IsCurrent);
        Assert.Equal("Library: ACME", vm.Options.Single(o => o.Id == "acme/a3").Where);
        Assert.Contains(vm.Options, o => o.Id == PlotFrameDefaults.DcadA4LandscapeId && o.Where == "Shipped with dcad");
        Assert.Equal(PlotFrameScope.ThisPage, vm.Scope);
        Assert.Equal(s.Page1, drawn.Single()?.Id);

        vm.Search = "acme";
        Assert.Equal(["acme/a3"], vm.Options.Select(o => o.Id));
    }

    [AvaloniaFact]
    public void ASmallerFrame_AsksFirst_ThenMovesTheContentInside_OrKeepsIt_AsOneStep()
    {
        foreach (var moveInside in new[] { false, true })
        {
            var s = NewSetup();
            var vm = Dialog(s, s.Page1, chosen: PlotFrameDefaults.A4LandscapeId);
            var applied = false;
            vm.Applied += (_, _) => applied = true;

            vm.ApplyCommand.Execute(null);

            Assert.False(applied);
            Assert.True(vm.HasWarning);
            Assert.True(vm.CanMoveInside);
            Assert.Equal(PlotFrameDefaults.A3LandscapeId, s.Store.Current.Sheets[s.Page1].PlotFrameId);

            (moveInside ? vm.MoveInsideCommand : vm.KeepCommand).Execute(null);

            Assert.True(applied);
            var page = s.Store.Current.Sheets[s.Page1];
            Assert.Equal(PlotFrameDefaults.A4LandscapeId, page.PlotFrameId);
            Assert.Equal(PlotFrameDefaults.A3LandscapeId, s.Store.Current.Sheets[s.Page2].PlotFrameId);
            var x = page.Symbols[s.FarSymbol].Position.X;
            Assert.True(moveInside ? x < 290 : x == 380);

            s.Store.Undo(1);
            Assert.Equal(PlotFrameDefaults.A3LandscapeId, s.Store.Current.Sheets[s.Page1].PlotFrameId);
            Assert.Equal(380, s.Store.Current.Sheets[s.Page1].Symbols[s.FarSymbol].Position.X);
        }
    }

    [AvaloniaFact]
    public void ALibraryFrame_ForAllPages_AndNewPages_IsCopiedIn_WithEveryPageAndTheDefault_InOneStep()
    {
        var s = NewSetup();
        var vm = Dialog(s, s.Page1, [CompanyFrame()], chosen: "acme/a3");
        vm.IsAllPages = true;
        vm.AlsoForNewPages = true;

        vm.ApplyCommand.Execute(null);

        var document = s.Store.Current;
        Assert.Null(vm.Error);
        Assert.False(vm.HasWarning); // the same paper: nothing leaves
        Assert.True(document.PlotFrames.ContainsKey("acme/a3"));
        Assert.Null(document.PlotFrames["acme/a3"].SourceLibrary);
        Assert.All(document.Sheets.Values, p => Assert.Equal("acme/a3", p.PlotFrameId));
        Assert.Equal("acme/a3", document.Settings.DefaultPlotFrameId);

        s.Store.Undo(1);
        Assert.False(s.Store.Current.PlotFrames.ContainsKey("acme/a3"));
        Assert.All(s.Store.Current.Sheets.Values, p => Assert.Equal(PlotFrameDefaults.A3LandscapeId, p.PlotFrameId));
    }

    [AvaloniaFact]
    public void APageRange_ChangesOnlyItsPages_AndABadRangeOrNoChange_IsSaidAndChangesNothing()
    {
        var s = NewSetup();
        var vm = Dialog(s, s.Page1, chosen: PlotFrameDefaults.A4LandscapeId);

        vm.RangeText = "9";
        Assert.True(vm.IsPageRange);
        vm.ApplyCommand.Execute(null);
        Assert.NotNull(vm.Error);

        vm.RangeText = "2";
        vm.ApplyCommand.Execute(null);
        Assert.Null(vm.Error);
        Assert.Equal(PlotFrameDefaults.A4LandscapeId, s.Store.Current.Sheets[s.Page2].PlotFrameId);
        Assert.Equal(PlotFrameDefaults.A3LandscapeId, s.Store.Current.Sheets[s.Page1].PlotFrameId);

        var again = Dialog(s, s.Page2);
        again.ApplyCommand.Execute(null);
        Assert.Equal("The chosen pages already use this frame.", again.Error);
    }

    [AvaloniaFact]
    public void WithNoPageOpen_TheDialogGoesToAllPages()
    {
        var s = NewSetup();
        var vm = Dialog(s, null);

        Assert.False(vm.HasActivePage);
        Assert.Equal(PlotFrameScope.AllPages, vm.Scope);
    }

    /// <summary>CR-36 f: the dialog says once that frames of the project are not as in the library, and updates them in one step.</summary>
    [AvaloniaFact]
    public void FramesThatAreNotAsInTheLibrary_AreSaid_AndUpdatedInOneStep()
    {
        var s = NewSetup();
        Assert.False(Dialog(s, s.Page1, [CompanyFrame()]).HasUpdates);
        Assert.True(s.Store.Execute(new Dcad.Core.Commands.Project.SetPlotFrame(CompanyFrame() with { SourceLibrary = null, Description = "older" })).Succeeded);
        var vm = Dialog(s, s.Page1, [CompanyFrame()], chosen: "acme/a3");
        Assert.True(vm.HasUpdates);
        Assert.True(vm.Selected!.IsNewerInLibrary);
        var steps = s.Store.UndoSteps.Count;

        vm.UpdateAllCommand.Execute(null);

        Assert.False(vm.HasUpdates);
        Assert.Equal("acme/a3", vm.Selected?.Id);
        Assert.False(vm.Selected!.IsNewerInLibrary);
        Assert.Equal(string.Empty, s.Store.Current.PlotFrames["acme/a3"].Description);
        Assert.Equal(steps + 1, s.Store.UndoSteps.Count);
    }
}
