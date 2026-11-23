// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Electrical;
using Dcad.IO.Project;
using Dcad.IO.Project.Library;
using Dcad.Modules.Schematic.Electrical;

namespace Dcad.App.Tests;

/// <summary>CR-31: the I/O list, ECU pinout and Networks tables over the 24 V machine sample (controller A1).</summary>
public sealed class ElectricalTablesViewTests
{
    private static (MainWindowViewModel Shell, DocumentStore Store) Machine()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "dcad.slnx")))
        {
            root = root.Parent;
        }

        var library = LibraryStore.Load([Path.Combine(root!.FullName, "library")]);
        var catalog = new InMemoryPartCatalog(library.Parts, library.Symbols);
        var document = ProjectStorage.Load(Path.Combine(root.FullName, "samples", "machine-24v.dcad")).Document;
        var store = new DocumentStore(document, new CommandContext(catalog));
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        shell.Session.Store = store;
        return (shell, store);
    }

    private static Device A1(DocumentStore store) => store.Current.Devices.Values.Single(d => d.Tag == "A1");

    [AvaloniaFact]
    public void TheIoList_HasTheChannelsOfTheController_GroupedByIt()
    {
        var (shell, _) = Machine();
        using var list = new IoListViewModel(shell.Host);

        Assert.True(list.HasControllers);
        Assert.All(list.Rows, r => Assert.StartsWith("A1 · ", r.Controller, StringComparison.Ordinal));
        Assert.All(list.Rows.Where(r => !IoList.IsOutput(r.Row.Kind)), r => Assert.Equal(string.Empty, r.Load)); // an input or supply has no load
        Assert.Contains(list.Rows, r => r.Status != IoStatus.Free);
        Assert.Contains(list.Rows, r => r.Status == IoStatus.Free);
        Assert.False(string.IsNullOrEmpty(list.CountText));
    }

    [AvaloniaFact]
    public void ALoadCurrentTyped_IsAnAssignment_InOneUndoStep_AndTheRowStaysTheSameRow()
    {
        var (shell, store) = Machine();
        using var list = new IoListViewModel(shell.Host);
        var row = list.Rows.First(r => r.Row.RatingA is not null && r.Status != IoStatus.Free);
        var pin = row.Row.Pin;

        row.LoadCurrent = "500 mA";

        Assert.Equal(0.5, A1(store).IoAssignments[pin].LoadCurrentA);
        Assert.Same(row, list.Rows.First(r => r.Row.Pin == pin)); // updated in place: selection and scroll stay
        Assert.Equal("0.5", row.LoadCurrent);

        row.LoadCurrent = (row.Row.RatingA!.Value + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(IoStatus.OverRating, row.Status);
        list.ShowProblems = true;
        Assert.True(list.Matches(row));

        store.Undo();
        store.Undo();
        Assert.False(A1(store).IoAssignments.ContainsKey(pin)); // nothing else was set: no assignment left
    }

    [AvaloniaFact]
    public void AnUnknownLoad_IsSaid_AndTheCellShowsTheDocumentAgain()
    {
        var (shell, store) = Machine();
        using var list = new IoListViewModel(shell.Host);
        var row = list.Rows.First(r => r.Status != IoStatus.Free);
        var before = store.Current;

        row.Load = "NOPE99";

        Assert.NotNull(list.LastError);
        Assert.Equal(before, store.Current);
        Assert.Equal(row.Row.LoadTag, row.Load);
    }

    [AvaloniaFact]
    public void ThePinout_ListsTheControllers_AndEveryPinOfTheSelectedOne_ByConnector()
    {
        var (shell, _) = Machine();
        using var pinout = new PinoutViewModel(shell.Host);

        var a1 = Assert.Single(pinout.Controllers);
        Assert.Equal(("A1", a1), (a1.Tag, pinout.SelectedController));
        Assert.Equal(a1.Pins, pinout.Rows.Count);
        Assert.Equal(a1.Wired, pinout.Rows.Count(r => r.IsWired));
        Assert.All(pinout.Rows, r => Assert.StartsWith("Connector A1.", r.Connector, StringComparison.Ordinal));
        var wired = pinout.Rows.First(r => r.IsWired);
        Assert.NotEmpty(wired.GoesTo);

        pinout.ShowFree = true;
        Assert.False(pinout.Matches(wired));
        pinout.ShowWired = true;
        Assert.True(pinout.Matches(wired));
    }

    [AvaloniaFact]
    public void TheSearch_KeepsOnlyTheMatchingChannels()
    {
        var (shell, _) = Machine();
        using var list = new IoListViewModel(shell.Host);
        var row = list.Rows.First(r => r.Load.Length > 0);

        list.Search = row.Load;

        Assert.True(list.Matches(row));
        Assert.True(list.Rows.Count(list.Matches) < list.Rows.Count);
    }
}
