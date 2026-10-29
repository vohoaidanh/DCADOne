// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;

namespace Dcad.Modules.Schematic.Wires;

/// <summary>The Wires table (read-only wire list; bulk edit is M6-T1). Disposed by the host when its tab closes, which
/// releases its view model's subscriptions.</summary>
public sealed partial class WireListView : UserControl, IDisposable
{
    public WireListView() => InitializeComponent();

    public void Dispose() => (DataContext as IDisposable)?.Dispose();
}
