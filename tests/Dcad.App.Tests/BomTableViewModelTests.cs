// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Model;
using Dcad.Modules.Schematic;
using Dcad.Modules.Schematic.Bom;

namespace Dcad.App.Tests;

/// <summary>RP-04: the bill of materials table - rows of the report, a row click selects its devices, it follows edits.</summary>
public sealed class BomTableViewModelTests
{
    private static (MainWindowViewModel Shell, DocumentStore Store) Project()
    {
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        foreach (var tag in new[] { "E2", "E1" })
        {
            Assert.True(store.Execute(new AddDevice(new Device { Id = DeviceId.New(), Tag = tag, Parts = DeviceParts.Only(TestParts.Lamp.Id) })).Succeeded);
        }

        Assert.True(store.Execute(new AddDevice(new Device { Id = DeviceId.New(), Tag = "K1", Parts = DeviceParts.Only(TestParts.Relay.Id) })).Succeeded);
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json")));
        shell.Session.Store = store;
        return (shell, store);
    }

    [AvaloniaFact]
    public void ARowPerPart_ARowClickSelectsItsDevices()
    {
        var (shell, store) = Project();
        using var bom = new BomTableViewModel(shell.Host);

        var lamps = bom.Rows.Single(r => r.Quantity == 2);
        Assert.Equal("E1, E2", lamps.Tags); // natural order
        Assert.Equal(2, bom.Rows.Count);
        Assert.Equal(SchematicStrings.Format(SchematicStrings.BomShownCount, 2, 3), bom.CountText);

        bom.Select(lamps);
        Assert.Equal(store.Current.Devices.Values.Where(d => d.Tag.StartsWith('E')).Select(d => d.Id).ToHashSet(), shell.Host.Selection.Devices.ToHashSet());
    }

    [AvaloniaFact]
    public void FollowsEdits_WhileShown_AndCatchesUpOnceShownAgain()
    {
        var (shell, store) = Project();
        using var bom = new BomTableViewModel(shell.Host);

        store.Execute(new AddDevice(new Device { Id = DeviceId.New(), Tag = "E3", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));
        Assert.Equal(3, bom.Rows.Single(r => r.Tags.Contains("E1", StringComparison.Ordinal)).Quantity);

        bom.IsShown = false;
        store.Execute(new AddDevice(new Device { Id = DeviceId.New(), Tag = "F1", Parts = DeviceParts.Only(TestParts.Fuse.Id) }));
        Assert.Equal(2, bom.Rows.Count); // hidden: not rebuilt
        bom.IsShown = true;
        Assert.Equal(3, bom.Rows.Count);

        shell.Session.Store = null;
        Assert.Empty(bom.Rows);
    }
}
