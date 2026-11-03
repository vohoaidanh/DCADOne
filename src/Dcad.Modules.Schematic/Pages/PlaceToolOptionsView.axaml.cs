// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>SC-TOOL-02: the options of the place tool in the Properties panel's Tool tab.</summary>
public sealed partial class PlaceToolOptionsView : UserControl
{
    public PlaceToolOptionsView() => InitializeComponent();

    /// <summary>A pick is done: Space, R, M, Tab and Esc are the tool's again, not this drop-down's.</summary>
    private void OnDropDownClosed(object? sender, EventArgs e) => (DataContext as PlaceToolOptionsViewModel)?.ReturnKeysToPage();
}
