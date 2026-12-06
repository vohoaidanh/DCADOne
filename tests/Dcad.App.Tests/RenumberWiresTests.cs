// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Globalization;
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
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>RP-07: RENUMBER (start / step, locked wires keep their numbers, one undo) and LOCKNUMBERS.</summary>
public sealed class RenumberWiresTests
{
    /// <summary>14 wires numbered 1…14 between 14 lamps; wires 3, 7 and 12 locked.</summary>
    private static (MainWindowViewModel Shell, DocumentStore Store, WireId[] Wires) Project()
    {
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var wires = new WireId[14];
        for (var i = 0; i < 14; i++)
        {
            var device = DeviceId.New();
            Assert.True(store.Execute(new AddDevice(new Device { Id = device, Tag = $"E{i + 1}", Parts = DeviceParts.Only(TestParts.Lamp.Id) })).Succeeded);
            wires[i] = WireId.New();
            var wire = new Wire
            {
                Id = wires[i],
                Number = (i + 1).ToString(CultureInfo.InvariantCulture),
                A = new PinRef(device, "X1", "1"),
                B = new PinRef(device, "X1", "2"),
                CsaMm2 = 0.5,
                Color = "RD",
                NumberLocked = i is 2 or 6 or 11,
            };
            Assert.True(store.Execute(new AddWire(wire)).Succeeded);
        }

        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json")));
        shell.Session.Store = store;
        return (shell, store, wires);
    }

    [AvaloniaFact]
    public void FromAStartByAStep_TheLockedKeepTheirNumbers_AsOneUndoStep()
    {
        var (_, store, wires) = Project();
        var before = store.Current;
        var reports = new List<string>();
        var vm = new RenumberViewModel(store, TestParts.Catalog, [], null, (m, _) => reports.Add(m));
        Assert.Equal(RenumberScope.All, vm.Scope); // nothing selected

        vm.StartText = "100";
        vm.StepText = "10";
        Assert.Contains(SchematicStrings.Format(SchematicStrings.RenumberMore, 3), vm.Preview, StringComparison.Ordinal); // 11: the first 8, then the rest
        Assert.Contains(SchematicStrings.Format(SchematicStrings.RenumberLockedKept, 3), vm.Preview, StringComparison.Ordinal);
        var done = false;
        vm.Done += (_, _) => done = true;

        vm.RenumberCommand.Execute(null);

        Assert.True(done);
        var numbers = store.Current.Wires.Values.Where(w => !w.NumberLocked).Select(w => int.Parse(w.Number, CultureInfo.InvariantCulture)).Order().ToList();
        Assert.Equal(Enumerable.Range(0, 11).Select(i => 100 + (i * 10)), numbers);
        int[] locked = [2, 6, 11];
        Assert.Equal(["3", "7", "12"], locked.Select(i => store.Current.Wires[wires[i]].Number));
        Assert.Contains(SchematicStrings.Format(SchematicStrings.RenumberDone, 11), reports);

        store.Undo();
        Assert.Equal(before.Wires, store.Current.Wires); // one step
    }

    [AvaloniaFact]
    public void TheSelectedWires_AreTheDefault_AndABadStepIsSaid()
    {
        var (_, store, wires) = Project();
        var vm = new RenumberViewModel(store, TestParts.Catalog, [wires[13], wires[0]], null, (_, _) => { });
        Assert.Equal(RenumberScope.Selected, vm.Scope);
        vm.StartText = "50";
        Assert.Equal(["50", "51"], vm.Plan()!.Select(r => r.To));

        vm.StepText = "0";
        Assert.Equal(SchematicStrings.RenumberInvalid, vm.Error);
        Assert.False(vm.RenumberCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public void LockNumbers_TogglesTheSelected_AndAsksBeforeLockingAll()
    {
        var (shell, store, wires) = Project();
        shell.Host.Selection.SelectEntities(new SelectionTarget { Wires = ImmutableHashSet.Create(wires[0], wires[2]) }, this);

        shell.CommandLine.Invoke("LOCKNUMBERS"); // one of the two is unlocked: both are locked
        Assert.True(store.Current.Wires[wires[0]].NumberLocked && store.Current.Wires[wires[2]].NumberLocked);
        shell.CommandLine.Invoke("LOCKNUMBERS"); // both locked: both unlocked
        Assert.False(store.Current.Wires[wires[0]].NumberLocked || store.Current.Wires[wires[2]].NumberLocked);

        shell.Host.Selection.SelectEntities(new SelectionTarget(), this);
        shell.CommandLine.Invoke("LOCKNUMBERS");
        Assert.Contains(shell.CommandLine.History, line => line.Contains(SchematicStrings.Format(SchematicStrings.LockAllQuestion, 14), StringComparison.Ordinal));
        Assert.True(shell.CommandLine.AnswerChoice('y')); // a letter of the question answers it at once
        Assert.All(store.Current.Wires.Values, w => Assert.True(w.NumberLocked));
    }
}
