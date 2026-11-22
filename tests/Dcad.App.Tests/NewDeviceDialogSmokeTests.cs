// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;

namespace Dcad.App.Tests;

/// <summary>M5-T6, D-74: the module's dialog window binds to its view model and closes itself after creating the device.</summary>
public sealed class NewDeviceDialogSmokeTests
{
    private static NewDeviceViewModel NewViewModel(out DocumentStore store)
    {
        store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        return new NewDeviceViewModel(store);
    }

    [AvaloniaFact]
    public void Dialog_ShowsTheChosenPart_AndClosesAfterCreate()
    {
        var viewModel = NewViewModel(out var store);
        var dialog = new NewDeviceDialog { DataContext = viewModel };
        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        try
        {
            dialog.Show();
            Assert.Contains(dialog.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == Dcad.Modules.Schematic.SchematicStrings.NewDeviceNoPart);

            Assert.True(viewModel.Select(TestParts.Lamp.Id));
            Assert.Contains(dialog.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.StartsWith(TestParts.Lamp.Id.Value, StringComparison.Ordinal) == true);
            viewModel.CreateCommand.Execute(null);

            Assert.True(closed);
            Assert.Single(store.Current.Devices);
        }
        finally
        {
            if (!closed)
            {
                dialog.Close();
            }
        }
    }

    [AvaloniaFact]
    public void ChoosePart_ClosesTheDialog_ForThePartSelectionDialog()
    {
        var viewModel = NewViewModel(out _);
        var dialog = new NewDeviceDialog { DataContext = viewModel };
        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        dialog.Show();

        viewModel.ChoosePartCommand.Execute(null);

        Assert.True(closed);
        Assert.True(viewModel.WantsPart);
    }

    [AvaloniaFact]
    public void Dialog_ShowsThePinCountOnlyForAPartWithDynamicPins()
    {
        var viewModel = NewViewModel(out _);
        var dialog = new NewDeviceDialog { DataContext = viewModel };
        try
        {
            dialog.Show();
            var pinCount = Assert.Single(dialog.GetVisualDescendants().OfType<NumericUpDown>());

            viewModel.UseTemporaryTwoPinPartCommand.Execute(null);
            Assert.False(pinCount.IsVisible);

            viewModel.UseTemporaryDeviceCommand.Execute(null);
            Assert.True(pinCount.IsVisible);
            Assert.Equal(2m, pinCount.Value);
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public void CR23_TheLastLocation_IsOfferedAgain_WhileTheProjectHasIt()
    {
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));

        Assert.Equal("dash", new NewDeviceViewModel(store, "dash").SelectedLocation?.Code);
        Assert.Null(new NewDeviceViewModel(store, "gone").SelectedLocation?.Code);
    }
}
