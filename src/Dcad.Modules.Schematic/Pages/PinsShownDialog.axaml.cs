// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>SR-SYM-06 (CR-28): the Pins shown dialog; closes when its view model says so.</summary>
public sealed partial class PinsShownDialog : Window
{
    public PinsShownDialog() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is PinsShownViewModel model)
        {
            model.Closed += (_, _) => Close();
        }
    }
}
