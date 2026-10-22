// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

/// <summary>The DRC list in the Messages pane (M5-T10): clicking an issue shows it (<see cref="DrcPanelViewModel.Show"/>).</summary>
public sealed partial class DrcPaneView : UserControl
{
    public DrcPaneView()
    {
        InitializeComponent();
        Grid.SelectionChanged += (_, _) =>
        {
            if (DataContext is DrcPanelViewModel drc && Grid.SelectedItem is DrcIssueItem item)
            {
                drc.Show(item);
            }
        };
    }
}
