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
    private HistoryViewModel? _followed;

    public HistoryPaneView()
    {
        InitializeComponent();
    }

    /// <summary>Keeps the current row in view; a row already on screen does not move the list.</summary>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_followed is { } previous)
        {
            previous.Refreshed -= OnRefreshed; // a new context must not leave the old one holding this view
        }

        _followed = DataContext as HistoryViewModel;
        if (_followed is { } viewModel)
        {
            viewModel.Refreshed += OnRefreshed;
        }
    }

    // Posted: the tab may only be about to appear, and an invisible list cannot scroll.
    private void OnRefreshed(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() => Rows.ScrollIntoView((_followed ?? (HistoryViewModel?)sender)?.CurrentIndex ?? 0), DispatcherPriority.Loaded);
}
