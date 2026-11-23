// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Dcad.Sdk.Reports;

namespace Dcad.Modules.Schematic.Electrical;

/// <summary>CR-31: the ECU pinout's view - headers from the report vocabulary, the pins grouped by connector and filtered by
/// the view model, a row click / double click handed to it. Disposed by the host when its tab closes.</summary>
public sealed partial class PinoutView : UserControl, IDisposable
{
    /// <summary>The report column of each grid column, left to right (the same headers as the export).</summary>
    private static readonly string[] Keys = ["pin", "name", "channel", "kind", "signal", "wires", "goesTo", "csa", "color", "pages"];

    public PinoutView()
    {
        InitializeComponent();
        for (var i = 0; i < Keys.Length && i < Grid.Columns.Count; i++)
        {
            Grid.Columns[i].Header = ReportText.Header(Keys[i], CultureInfo.CurrentUICulture);
        }

        DataContextChanged += (_, _) => Bind();
    }

    public void Dispose() => (DataContext as IDisposable)?.Dispose();

    private void Bind()
    {
        if (DataContext is not PinoutViewModel model)
        {
            return;
        }

        var rows = new DataGridCollectionView(model.Rows) { Filter = row => row is PinoutRowViewModel r && model.Matches(r) };
        rows.GroupDescriptions.Add(new DataGridPathGroupDescription(nameof(PinoutRowViewModel.Connector)));
        Grid.ItemsSource = rows;
        if (ColumnChoices.Children.Count == 0)
        {
            TableLayout.Attach(Grid, "pinout", Keys, model.Settings, ColumnChoices); // CR-31: the columns as the user left them
        }
        model.FilterChanged += (_, _) => rows.Refresh();
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (Grid.SelectedItem is PinoutRowViewModel row && DataContext is PinoutViewModel model)
        {
            model.Select(row);
        }
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (Grid.SelectedItem is PinoutRowViewModel row && DataContext is PinoutViewModel model)
        {
            model.Reveal(row);
        }
    }

    private void OnExport(object? sender, RoutedEventArgs e) => (DataContext as PinoutViewModel)?.Export();
}
