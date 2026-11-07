// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Wires;

/// <summary>The Wires table (read-only wire list; bulk edit is M6-T1; Del deletes the selected wires, CR-06). Disposed by
/// the host when its tab closes, which releases its view model's subscriptions.</summary>
public sealed partial class WireListView : UserControl, IDisposable
{
    public WireListView()
    {
        InitializeComponent();
        // Seen on the way down: the DataGrid marks Del handled itself, so a bubbling handler never gets it.
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete || e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift) || DataContext is not WireListViewModel viewModel)
        {
            return;
        }

        e.Handled = true; // not the page's DELETE behind the table
        viewModel.Delete([.. Grid.SelectedItems.OfType<WireRow>().Select(r => r.Id)]);
    }

    public void Dispose() => (DataContext as IDisposable)?.Dispose();
}
