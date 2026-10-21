// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Core.Commands;
using Dcad.Core.Model;

namespace Dcad.App.Tests;

/// <summary>M5-T6: the real dialog window binds to its view model and closes itself after creating the device.</summary>
public sealed class NewDeviceDialogSmokeTests
{
    private static NewDeviceViewModel NewViewModel(out DocumentStore store)
    {
        store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        return new NewDeviceViewModel(store, TestParts.Catalog.Parts);
    }

    [AvaloniaFact]
    public void Dialog_ListsTheOfferedParts_AndClosesAfterCreate()
    {
        var viewModel = NewViewModel(out var store);
        var dialog = new NewDeviceDialog { DataContext = viewModel };
        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        try
        {
            dialog.Show();

            var grid = Assert.Single(dialog.GetVisualDescendants().OfType<DataGrid>());
            Assert.Same(viewModel.Picker.Results, grid.ItemsSource);

            viewModel.Picker.Select(TestParts.Lamp.Id);
            Assert.Equal(viewModel.Picker.SelectedPart, grid.SelectedItem);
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
}
