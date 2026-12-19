// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using Dcad.Modules.Schematic;
using Dcad.Modules.Schematic.Wires;

namespace Dcad.App.Tests;

/// <summary>RP-06: the Wires table edited in place - one cell, a fill, a paste checked as a whole, filters.</summary>
public sealed class WireListViewModelTests
{
    private static (MainWindowViewModel Shell, DocumentStore Store, WireId[] Wires) Project()
    {
        var context = new CommandContext(TestParts.Catalog);
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), context);
        var (e1, e2) = (DeviceId.New(), DeviceId.New());
        store.Execute(new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));
        store.Execute(new AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));
        var wires = new WireId[3];
        string[] numbers = ["10", "2", "100"];
        for (var i = 0; i < 3; i++)
        {
            wires[i] = WireId.New();
            var (a, b) = i switch
            {
                0 => (new PinRef(e1, "X1", "1"), new PinRef(e2, "X1", "1")),
                1 => (new PinRef(e1, "X1", "2"), new PinRef(e2, "X1", "2")),
                _ => (new PinRef(e2, "X1", "1"), new PinRef(e1, "X1", "2")),
            };
            Assert.True(store.Execute(new AddWire(new Wire { Id = wires[i], Number = numbers[i], A = a, B = b, CsaMm2 = 0.5, Color = "RD" })).Succeeded);
        }

        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json")));
        shell.Session.Store = store;
        return (shell, store, wires);
    }

    [AvaloniaFact]
    public void ACell_IsOneCommand_AndARefusedOneSaysWhyAndShowsTheWireAgain()
    {
        var (shell, store, wires) = Project();
        using var list = new WireListViewModel(shell.Host);
        Assert.Equal(["2", "10", "100"], list.Rows.Select(r => r.Number)); // natural order

        var row = list.Rows.Single(r => r.Id == wires[0]);
        row.Csa = "2,5"; // a comma is a decimal point too
        Assert.Equal(2.5, store.Current.Wires[wires[0]].CsaMm2);
        Assert.Equal("Edit wire 10", store.UndoDescription);

        row.Number = "2"; // taken
        Assert.Equal("10", store.Current.Wires[wires[0]].Number);
        Assert.Equal("10", row.Number);
        Assert.Equal(SchematicStrings.Format(SchematicStrings.WireNumberTaken, "2"), row.Error);

        row.Color = "QQ";
        Assert.Equal("RD", row.Color);
        Assert.NotNull(list.LastError);

        row.Color = "ye/gn";
        Assert.Equal("YE/GN", store.Current.Wires[wires[0]].Color);
        row.Locked = true;
        Assert.True(store.Current.Wires[wires[0]].NumberLocked);
        Assert.Equal("🔒", row.LockGlyph);
    }

    [AvaloniaFact]
    public void Fill_PutsOneValueInAColumnOfEverySelectedRow_AsOneStep()
    {
        var (shell, store, wires) = Project();
        using var list = new WireListViewModel(shell.Host);
        var undoBefore = store.UndoDescription;

        Assert.True(list.Fill(WireColumn.Csa, "2.5", wires));
        Assert.All(store.Current.Wires.Values, w => Assert.Equal(2.5, w.CsaMm2));
        Assert.Equal("Edit 3 wires", store.UndoDescription);

        store.Undo(); // one step
        Assert.All(store.Current.Wires.Values, w => Assert.Equal(0.5, w.CsaMm2));
        Assert.Equal(undoBefore, store.UndoDescription);

        Assert.False(list.Fill(WireColumn.Number, "7", wires)); // one number cannot go to three wires
        Assert.DoesNotContain(store.Current.Wires.Values, w => w.Number == "7");
    }

    [AvaloniaFact]
    public void Paste_FromTheFocusedCell_IsCheckedAsAWhole_AllOrNothing()
    {
        var (shell, store, _) = Project();
        using var list = new WireListViewModel(shell.Host); // rows: 2, 10, 100

        // From the CSA column: CSA, colour.
        Assert.Single(list.Paste(0, WireColumn.Csa, "1.5\tBK\n0.75\tNOPE\n"));
        Assert.All(store.Current.Wires.Values, w => Assert.Equal(0.5, w.CsaMm2)); // nothing applied

        Assert.Empty(list.Paste(0, WireColumn.Csa, "1.5\tBK\r\n0.75\tYE\r\n"));
        Assert.Equal(("1.5", "BK"), (list.Rows[0].Csa, list.Rows[0].Color));
        Assert.Equal(("0.75", "YE"), (list.Rows[1].Csa, list.Rows[1].Color));
        Assert.Equal("0.5", list.Rows[2].Csa); // past the pasted lines: untouched
        Assert.Equal("Paste into 2 wire(s)", store.UndoDescription);

        // From the Number column the From / To cells are skipped, and numbers may trade places within one paste.
        Assert.Empty(list.Paste(0, WireColumn.Number, "10\tx\ty\t2.5\n2"));
        Assert.Equal(["2", "10", "100"], list.Rows.Select(r => r.Number));
        Assert.Equal("2.5", list.Rows.Single(r => r.Number == "10").Csa);
    }

    [AvaloniaFact]
    public void Filters_Contain_Equal_AndCompareNumbers()
    {
        var (shell, _, _) = Project();
        using var list = new WireListViewModel(shell.Host);

        list.FilterNumber = "10";
        Assert.Equal(["10", "100"], list.Rows.Select(r => r.Number));
        list.FilterNumber = "=10";
        Assert.Equal(["10"], list.Rows.Select(r => r.Number));
        list.FilterNumber = ">5";
        Assert.Equal(["10", "100"], list.Rows.Select(r => r.Number));
        list.FilterNumber = "<5";
        Assert.Equal(["2"], list.Rows.Select(r => r.Number));
        Assert.Equal(SchematicStrings.Format(SchematicStrings.WireShownCount, 1, 3), list.ShownText);
        list.FilterNumber = string.Empty;
        list.FilterFrom = "e2";
        Assert.Equal(["100"], list.Rows.Select(r => r.Number));
    }

    [AvaloniaFact]
    public void FromAndTo_SelectThePinsDevice()
    {
        var (shell, store, _) = Project();
        using var list = new WireListViewModel(shell.Host);

        list.RevealEnd(list.Rows[0], from: false);

        Assert.Equal([store.Current.Devices.Values.Single(d => d.Tag == "E2").Id], shell.Host.Selection.Devices);
    }
}
