// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Dcad.Sdk.Reports;

namespace Dcad.Modules.Schematic.Bom;

/// <summary>The bill of materials table (RP-04): headers in the UI's language from the one report vocabulary
/// (<see cref="ReportText"/>), a row click and *Export…* handed to the view model. Disposed by the host when its tab
/// closes, which releases its view model's subscriptions.</summary>
public sealed partial class BomTableView : UserControl, IDisposable
{
    /// <summary>The report column of each grid column, left to right.</summary>
    private static readonly string[] Keys = ["item", "qty", "maker", "mpn", "description", "category", "value", "tags"];

    public BomTableView()
    {
        InitializeComponent();
        for (var i = 0; i < Keys.Length && i < Grid.Columns.Count; i++)
        {
            Grid.Columns[i].Header = ReportText.Header(Keys[i], CultureInfo.CurrentUICulture);
        }
    }

    public void Dispose() => (DataContext as IDisposable)?.Dispose();

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (Grid.SelectedItem is BomRowViewModel row && DataContext is BomTableViewModel viewModel)
        {
            viewModel.Select(row);
        }
    }

    private void OnExport(object? sender, RoutedEventArgs e) => (DataContext as BomTableViewModel)?.Export();
}
