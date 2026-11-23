// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

/// <summary>D-109: the Properties dialog; closes when its view model says so.</summary>
public sealed partial class PropertiesDialog : Window
{
    public PropertiesDialog() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is PropertiesDialogViewModel model)
        {
            model.Closed += (_, _) => Close();
        }
    }
}
