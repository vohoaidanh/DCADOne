// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>The Tool tab while the wire tool runs (SC-TOOL-01).</summary>
public sealed partial class WireToolOptionsView : UserControl
{
    public WireToolOptionsView() => InitializeComponent();

    private void OnDropDownClosed(object? sender, EventArgs e) => (DataContext as WireToolOptionsViewModel)?.ReturnKeys();

    private void OnClicked(object? sender, RoutedEventArgs e) => (DataContext as WireToolOptionsViewModel)?.ReturnKeys();
}
