// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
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
using Dcad.Sdk.Ui;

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

        var library = LibraryStore.Load([Path.Combine(root!.FullName, "tests", "TestLibrary"), Path.Combine(root!.FullName, "library")]);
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
        var channel = row.Row.Function;

        row.LoadCurrent = "500 mA";

        Assert.Equal("0.5", A1(store).Functions[channel].Values[DeviceIo.LoadCurrent]);
        Assert.Same(row, list.Rows.First(r => r.Row.Function == channel)); // updated in place: selection and scroll stay
        Assert.Equal("0.5", row.LoadCurrent);

        row.LoadCurrent = (row.Row.RatingA!.Value + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(IoStatus.OverRating, row.Status);
        list.ShowProblems = true;
        Assert.True(list.Matches(row));

        store.Undo();
        store.Undo();
        Assert.False(A1(store).Functions[channel].HasOwnData); // nothing else was set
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
    public void ANewNetwork_TakesAController_WithItsBusPins_AndSaysWhatItLacks_EachStepOneUndo()
    {
        var (shell, store) = Machine();
        using var networks = new NetworksViewModel(shell.Host);
        Assert.False(networks.HasNetworks);

        networks.NewNetworkCommand.Execute(null);
        Assert.Equal("CAN1", networks.Selected?.Name);
        Assert.Contains(Dcad.Modules.Schematic.SchematicStrings.NetworkIssueNoMembers, networks.Issues);
        Assert.Contains("A1", networks.Candidates);

        networks.MemberToAdd = "A1";
        networks.AddMemberCommand.Execute(null);
        var member = Assert.Single(networks.Members);
        Assert.NotNull(member.High);
        Assert.NotNull(member.Low);
        Assert.DoesNotContain("A1", networks.Candidates);

        Networks().Members[0].IsTerminated = true;
        var network = store.Current.Networks.Values.Single();
        Assert.Equal(A1(store).Id, Assert.Single(network.Terminations).Device);
        Assert.Contains(networks.Issues, i => i.Contains('1', StringComparison.Ordinal)); // one 120 Ω of the two CAN needs
        Assert.Single(networks.Diagram, n => n.Terminated);

        networks.Bitrate = "250";
        Assert.Equal(250, store.Current.Networks.Values.Single().BitrateKbps);
        networks.Bitrate = "fast";
        Assert.NotNull(networks.LastError);
        Assert.Equal("250", networks.Bitrate);

        store.Undo(); // the bit rate
        store.Undo(); // the termination
        store.Undo(); // the member
        Assert.Empty(store.Current.Networks.Values.Single().Members);

        NetworksViewModel Networks() => networks;
    }

    [AvaloniaFact]
    public void ATablesColumns_AreKeptAsTheUserLeftThem_AndTheDefaultLayoutComesBack()
    {
        var (shell, _) = Machine();
        var settings = shell.Host.Settings;
        settings.Set(TableLayout.SettingsKey("iolist"), new TableLayoutState { Order = ["signal", "pin"], Widths = new() { ["signal"] = 222 } });

        var view = new IoListView { DataContext = new IoListViewModel(shell.Host) };
        var grid = view.FindControl<Avalonia.Controls.DataGrid>("Grid")!;
        var choices = view.FindControl<Avalonia.Controls.StackPanel>("ColumnChoices")!;
        var signal = grid.Columns[5];
        Assert.Equal((0, 222.0), (signal.DisplayIndex, signal.Width.Value)); // the stored order and width

        var notes = choices.Children.OfType<Avalonia.Controls.CheckBox>().Single(c => (string?)c.Content == (string?)grid.Columns[9].Header);
        notes.IsChecked = false;
        Assert.False(grid.Columns[9].IsVisible);
        Assert.Contains("notes", settings.Get(TableLayout.SettingsKey("iolist"), new TableLayoutState()).Hidden);
        view.Dispose();

        var again = new IoListView { DataContext = new IoListViewModel(shell.Host) };
        var grid2 = again.FindControl<Avalonia.Controls.DataGrid>("Grid")!;
        Assert.False(grid2.Columns[9].IsVisible); // remembered

        again.FindControl<Avalonia.Controls.StackPanel>("ColumnChoices")!.Children.OfType<Avalonia.Controls.Button>().Single(b => b is not Avalonia.Controls.Primitives.ToggleButton)
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        Assert.True(grid2.Columns[9].IsVisible);
        Assert.Equal(0, grid2.Columns[0].DisplayIndex);
        Assert.Null(settings.Read(TableLayout.SettingsKey("iolist")));
        again.Dispose();
    }

    [AvaloniaFact]
    public void TheLastVisibleColumn_CannotBeHidden()
    {
        var (shell, _) = Machine();
        var keys = new[] { "pin", "name", "channel", "kind", "status", "signal", "load", "loadCurrent", "rating", "notes" };
        shell.Host.Settings.Set(TableLayout.SettingsKey("iolist"), new TableLayoutState { Hidden = [.. keys] }); // all hidden: the first comes back

        var view = new IoListView { DataContext = new IoListViewModel(shell.Host) };
        var grid = view.FindControl<Avalonia.Controls.DataGrid>("Grid")!;
        Assert.Single(grid.Columns, c => c.IsVisible);

        var last = view.FindControl<Avalonia.Controls.StackPanel>("ColumnChoices")!.Children.OfType<Avalonia.Controls.CheckBox>().Single(c => c.IsChecked == true);
        last.IsChecked = false;
        Assert.Single(grid.Columns, c => c.IsVisible);
        Assert.True(last.IsChecked);
        view.Dispose();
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
