// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Threading;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

/// <summary>The History tab's content (SH-29); all behaviour is in <see cref="ViewModels.HistoryViewModel"/>.</summary>
public sealed partial class HistoryPaneView : UserControl
{
    public HistoryPaneView()
    {
        InitializeComponent();
    }

    /// <summary>Keeps the current row in view; a row already on screen does not move the list.</summary>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is HistoryViewModel viewModel)
        {
            // Posted: the tab may only be about to appear, and an invisible list cannot scroll.
            viewModel.Refreshed += (_, _) => Dispatcher.UIThread.Post(() => Rows.ScrollIntoView(viewModel.CurrentIndex), DispatcherPriority.Loaded);
        }
    }
}
