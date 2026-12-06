// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;

namespace Dcad.App.Tests;

/// <summary>M5-T6 done-when: the dialog "creates device with harness connectors".</summary>
public sealed class NewDeviceViewModelTests
{
    private static DocumentStore NewStore(params Device[] devices)
    {
        var context = new CommandContext(TestParts.Catalog);
        var document = ProjectDocument.Create("Test", DateTimeOffset.UtcNow);
        foreach (var device in devices)
        {
            var result = new AddDevice(device).Apply(document, context);
            Assert.True(result.Succeeded, result.ToString());
            document = result.Document;
        }

        return new DocumentStore(document, context);
    }

    private static NewDeviceViewModel NewDialog(DocumentStore store) => new(store);

    private static void SelectPart(NewDeviceViewModel dialog, PartId id) => Assert.True(dialog.Select(id));

    [Fact]
    public void Create_FromALibraryPart_AddsTheDeviceWithAHarnessConnectorPerPort_AndEmbedsThePart()
    {
        var store = NewStore();
        var dialog = NewDialog(store);
        SelectPart(dialog, TestParts.Lamp.Id);
        dialog.Description = "Left headlamp";

        dialog.CreateCommand.Execute(null);

        var device = Assert.Single(store.Current.Devices.Values);
        Assert.Equal("E1", device.Tag);
        Assert.Equal(TestParts.Lamp.Id, DeviceParts.MainId(device));
        Assert.Equal("Left headlamp", device.Description);
        var connector = Assert.Single(device.HarnessConnectors.Values);
        Assert.Equal("X1", connector.PortId);
        Assert.Equal("E1.X1", connector.Tag);
        Assert.True(store.Current.LocalParts.ContainsKey(TestParts.Lamp.Id));
        Assert.Equal(device.Id, dialog.CreatedDeviceId);
        Assert.Null(dialog.Error);
    }

    [Fact]
    public void Create_IsOneUndoStep()
    {
        var store = NewStore();
        var before = store.Current;
        var dialog = NewDialog(store);
        SelectPart(dialog, TestParts.Lamp.Id);

        dialog.CreateCommand.Execute(null);
        store.Undo();

        Assert.Equal(before, store.Current);
        Assert.False(store.CanUndo);
    }

    [Fact]
    public void Create_RaisesCreated_SoTheDialogCanClose()
    {
        var dialog = NewDialog(NewStore());
        SelectPart(dialog, TestParts.Relay.Id);
        var raised = 0;
        dialog.Created += (_, _) => raised++;

        dialog.CreateCommand.Execute(null);

        Assert.Equal(1, raised);
    }

    [Fact]
    public void SelectingAPart_SuggestsTheNextFreeTagForItsCategory()
    {
        var dialog = NewDialog(NewStore(new Device { Id = DeviceId.New(), Tag = "K1", Parts = DeviceParts.Only(TestParts.Relay.Id) }));

        SelectPart(dialog, TestParts.Relay.Id);

        Assert.Equal("K2", dialog.Tag);
    }

    [Fact]
    public void ATagTypedByTheUser_IsNotReplacedWhenAnotherPartIsSelected()
    {
        var dialog = NewDialog(NewStore());
        SelectPart(dialog, TestParts.Relay.Id);

        dialog.Tag = "K10";
        SelectPart(dialog, TestParts.Lamp.Id);

        Assert.Equal("K10", dialog.Tag);
    }

    [Fact]
    public void ClearingTheTag_LetsTheSuggestionTakeOverAgain()
    {
        var dialog = NewDialog(NewStore());
        SelectPart(dialog, TestParts.Relay.Id);
        dialog.Tag = "K10";

        dialog.Tag = string.Empty;
        SelectPart(dialog, TestParts.Lamp.Id);

        Assert.Equal("E1", dialog.Tag);
    }

    [Fact]
    public void Create_IsDisabled_UntilAPartIsChosen_AndWithAnEmptyTag()
    {
        var dialog = NewDialog(NewStore());
        Assert.False(dialog.CreateCommand.CanExecute(null));

        SelectPart(dialog, TestParts.Lamp.Id);
        Assert.True(dialog.CreateCommand.CanExecute(null));

        dialog.Tag = "   ";
        Assert.False(dialog.CreateCommand.CanExecute(null));
    }

    [Fact]
    public void Create_WithATagAlreadyInUse_ShowsAnError_AndAddsNothing()
    {
        var store = NewStore(new Device { Id = DeviceId.New(), Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) });
        var dialog = NewDialog(store);
        SelectPart(dialog, TestParts.Lamp.Id);
        dialog.Tag = "E1";

        dialog.CreateCommand.Execute(null);

        Assert.Single(store.Current.Devices);
        Assert.NotNull(dialog.Error);
        Assert.Null(dialog.CreatedDeviceId);
    }

    [Fact]
    public void ATakenTagOrABadPinCount_IsShownWhileTyping_AndDisablesCreate()
    {
        // docs/ui SH-20: validation errors inline, OK disabled while invalid.
        var store = NewStore(new Device { Id = DeviceId.New(), Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) });
        var dialog = NewDialog(store);
        dialog.UseTemporaryDeviceCommand.Execute(null);

        dialog.Tag = "e1";
        Assert.Contains("already used", dialog.Error, StringComparison.Ordinal);
        Assert.False(dialog.CreateCommand.CanExecute(null));

        dialog.Tag = "E2";
        Assert.Null(dialog.Error);
        Assert.True(dialog.CreateCommand.CanExecute(null));

        dialog.PinCount = 1000;
        Assert.NotNull(dialog.Error);
        Assert.False(dialog.CreateCommand.CanExecute(null));

        dialog.PinCount = 4;
        Assert.Null(dialog.Error);
        Assert.True(dialog.CreateCommand.CanExecute(null));
    }

    [Fact]
    public void Create_WithATagThatDiffersOnlyInCase_IsTreatedAsTaken()
    {
        var store = NewStore(new Device { Id = DeviceId.New(), Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) });
        var dialog = NewDialog(store);
        SelectPart(dialog, TestParts.Lamp.Id);
        dialog.Tag = "e1";

        dialog.CreateCommand.Execute(null);

        Assert.Single(store.Current.Devices);
        Assert.Contains("e1", dialog.Error, StringComparison.Ordinal);
        Assert.Contains("already used", dialog.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void ATypedPinCount_IsKept_WhenAnotherPartWithDynamicPinsIsChosen()
    {
        var dialog = NewDialog(NewStore());
        dialog.UseTemporaryDeviceCommand.Execute(null);
        dialog.PinCount = 12;

        Assert.True(dialog.Select(BuiltInParts.Splice));

        Assert.True(dialog.NeedsPinCount);
        Assert.Equal(12, dialog.PinCount);
    }

    [Fact]
    public void TemporaryTwoPinPart_CreatesAGenericTwoPinDevice_WithoutAPinCount()
    {
        var store = NewStore();
        var dialog = NewDialog(store);

        dialog.UseTemporaryTwoPinPartCommand.Execute(null);
        Assert.False(dialog.NeedsPinCount);
        dialog.CreateCommand.Execute(null);

        var device = Assert.Single(store.Current.Devices.Values);
        Assert.Equal(BuiltInParts.Generic2Pin, DeviceParts.MainId(device));
        Assert.Equal(0, device.DynamicPinCount);
        Assert.Equal("P", Assert.Single(device.HarnessConnectors.Values).PortId);
    }

    [Fact]
    public void TemporaryDevice_UsesTheChosenPinCount()
    {
        var store = NewStore();
        var dialog = NewDialog(store);

        dialog.UseTemporaryDeviceCommand.Execute(null);
        Assert.True(dialog.NeedsPinCount);
        Assert.Equal(2, dialog.PinCount);
        dialog.PinCount = 6;
        dialog.CreateCommand.Execute(null);

        var device = Assert.Single(store.Current.Devices.Values);
        Assert.Equal(BuiltInParts.GenericDevice, DeviceParts.MainId(device));
        Assert.Equal(6, device.DynamicPinCount);
    }

    [Theory]
    [InlineData(2.5)]
    [InlineData(-1)]
    [InlineData(1000)]
    public void Create_WithAnInvalidPinCount_ShowsAnError_AndAddsNothing(double pins)
    {
        var store = NewStore();
        var dialog = NewDialog(store);
        dialog.UseTemporaryDeviceCommand.Execute(null);

        dialog.PinCount = (decimal)pins;
        dialog.CreateCommand.Execute(null);

        Assert.Empty(store.Current.Devices);
        Assert.NotNull(dialog.Error);
    }

    [Fact]
    public void Create_StoresTheChosenLocationCode()
    {
        var store = NewStore();
        var dialog = NewDialog(store);
        SelectPart(dialog, TestParts.Lamp.Id);

        dialog.SelectedLocation = dialog.Locations.Single(l => l.Code == "engine_bay");
        dialog.CreateCommand.Execute(null);

        Assert.Equal("engine_bay", Assert.Single(store.Current.Devices.Values).Location);
    }

    [Fact]
    public void Locations_StartWithNone_ThenTheProjectsLocationList()
    {
        var store = NewStore();
        var dialog = NewDialog(store);

        Assert.Null(dialog.Locations[0].Code);
        Assert.Null(dialog.SelectedLocation?.Code);
        Assert.Equal(store.Current.Locations.Count + 1, dialog.Locations.Count);
    }
}
