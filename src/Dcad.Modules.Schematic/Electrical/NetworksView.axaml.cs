// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Electrical;

/// <summary>CR-31: the Networks view; every change is its view model's. Disposed by the host when its tab closes.</summary>
public sealed partial class NetworksView : UserControl, IDisposable
{
    public NetworksView() => InitializeComponent();

    public void Dispose() => (DataContext as IDisposable)?.Dispose();

    private void OnExport(object? sender, RoutedEventArgs e) => (DataContext as NetworksViewModel)?.Export();
}
