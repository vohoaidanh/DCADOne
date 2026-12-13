// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Parts;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>CR-37 b: devices drawn from symbols say they have no part, and get one - several at once - from the Devices tab.</summary>
public sealed class AssignPartTests
{
    private static readonly PartId Maxi = PartId.Parse("ref/fuse-maxi-60a");
    private static readonly PartId Lamp = PartId.Parse("ref/lamp-h4-12v-60-55w");

    private static MainWindowViewModel NewViewModel()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        var library = BundledLibrary.Load(Path.Combine(FindRepoRoot(), "tests", "TestLibrary"), Path.Combine(FindRepoRoot(), "library"));
        var store = new DocumentStore(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), new CommandContext(library));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        var vm = new MainWindowViewModel(new AppSettingsStore(path));
        vm.Session.Store = store;
        return vm;
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "global.json")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Could not find repository root.");
    }

    /// <summary>Two fuses drawn from the IEC fuse symbol (template part generic/fuse-blade).</summary>
    private static (MainWindowViewModel Vm, DocumentStore Store, IReadOnlyList<DeviceId> Fuses) TwoFusesFromSymbols()
    {
        var vm = NewViewModel();
        var editor = SchematicPages.For(vm.Host).Active!;
        Assert.True(editor.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse")));
        foreach (var x in new[] { 50.0, 100.0 })
        {
            editor.PointerMove(new Point2(x, 50));
            editor.PointerDown(new Point2(x, 50));
            editor.PointerUp(new Point2(x, 50));
        }

        var store = vm.Session.Store!;
        return (vm, store, [.. store.Current.Devices.Values.OrderBy(d => d.Tag).Select(d => d.Id)]);
    }

    private static Part Resolve(DocumentStore store, PartId id)
    {
        Assert.True(PartResolver.TryResolve(store.Current, store.Context.Parts, id, out var part));
        return part;
    }

    [AvaloniaFact]
    public void DevicesFromSymbols_AreShownWithoutAPart_InTheDevicesTab()
    {
        var (vm, store, fuses) = TwoFusesFromSymbols();
        var tab = new DesignTabViewModel(vm.Host) { Filter = DesignFilter.NoRealPart };

        var shown = tab.Groups.SelectMany(g => g.Devices).ToList();
        Assert.Equal(2, shown.Count);
        Assert.All(shown, d => Assert.True(d.IsGeneric));
        Assert.Equal(fuses.Order(), shown.Select(d => d.Id).Order());
    }

    [AvaloniaFact]
    public void AddFunction_GivesADeviceWithNoPart_AFunctionOfTheBlockAnswered_ShownUnplacedWithItsBlockName()
    {
        // P8 (ADR 0023 §3, EPLAN): a device with no part takes more functions from the Devices tab; the answers are the blocks.
        var (vm, store, fuses) = TwoFusesFromSymbols();
        var tab = new DesignTabViewModel(vm.Host) { Filter = DesignFilter.NoRealPart };
        var f1 = tab.Groups.SelectMany(g => g.Devices).Single(d => d.Id == fuses[0]);

        tab.AddFunctionCommand.Execute(f1);
        Assert.Equal("ADDFUNCTION", vm.CommandLine.ActiveCommandName);
        Assert.Contains(vm.CommandLine.ActiveValues, v => v.Value == "dcad/lamp");
        vm.CommandLine.Answer("dcad/lamp");

        var device = store.Current.Devices[fuses[0]];
        Assert.Equal(2, device.Functions.Count);
        Assert.Contains(device.Functions.Values, f => f.Type == FunctionTypeId.Parse("dcad/lamp"));
        var row = new DesignTabViewModel(vm.Host) { Filter = DesignFilter.NoRealPart }.Groups.SelectMany(g => g.Devices).Single(d => d.Id == fuses[0]);
        var lamp = Assert.Single(row.Functions, f => f.IsFree);
        Assert.True(lamp.CanDrag);
        Assert.False(string.IsNullOrEmpty(lamp.TypeName));
        Assert.True(store.Undo());
        Assert.Single(store.Current.Devices[fuses[0]].Functions);
    }

    [AvaloniaFact]
    public void OnePart_ForSeveralDevices_IsOneStep_AndKeepsTheirSymbols()
    {
        var (_, store, fuses) = TwoFusesFromSymbols();
        var symbolsBefore = store.Current.Sheets.Values.Single().Symbols.Count;

        var plan = PartAssignment.Plan(store.Current, store.Context.Parts, fuses, Resolve(store, Maxi));
        Assert.Equal(2, plan.Changes.Count);
        Assert.Empty(plan.NeedChangePart);
        Assert.Null(PartAssignment.Apply(store, plan, "Assign part"));

        Assert.All(fuses, id => Assert.Equal(Maxi, DeviceParts.MainId(store.Current.Devices[id])));
        Assert.Equal(symbolsBefore, store.Current.Sheets.Values.Single().Symbols.Count);
        var again = PartAssignment.Plan(store.Current, store.Context.Parts, fuses, Resolve(store, Maxi));
        Assert.Empty(again.Changes); // already theirs: nothing to change (the dialog says so)
        Assert.Empty(again.NeedChangePart);
        store.Undo(1);
        Assert.All(fuses, id => Assert.NotEqual(Maxi, DeviceParts.MainId(store.Current.Devices[id])));
    }

    [AvaloniaFact]
    public void ADeviceAPartHasNoRoomFor_KeepsItsPart_AndIsNamed()
    {
        var (_, store, fuses) = TwoFusesFromSymbols();
        var before = fuses.Select(id => DeviceParts.MainId(store.Current.Devices[id])).ToList();

        var plan = PartAssignment.Plan(store.Current, store.Context.Parts, fuses, Resolve(store, Lamp)); // a lamp draws no fuse

        Assert.Empty(plan.Changes);
        Assert.Equal(["F1", "F2"], plan.NeedChangePart);
        Assert.Null(PartAssignment.Apply(store, plan, "Assign part"));
        Assert.Equal(before, fuses.Select(id => DeviceParts.MainId(store.Current.Devices[id])));
    }
}
