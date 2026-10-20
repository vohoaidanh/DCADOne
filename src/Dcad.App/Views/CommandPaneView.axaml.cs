// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Specialized;
using Avalonia.Controls;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

public sealed partial class CommandPaneView : UserControl
{
    public CommandPaneView() => InitializeComponent();

    /// <summary>Keeps the newest entry visible as <see cref="CommandLineViewModel.History"/> grows (plain data binding doesn't auto-scroll a ListBox).</summary>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is not CommandLineViewModel viewModel)
        {
            return;
        }

        viewModel.History.CollectionChanged += (_, args) => OnHistoryChanged(viewModel, args);
    }

    private void OnHistoryChanged(CommandLineViewModel viewModel, NotifyCollectionChangedEventArgs args)
    {
        if (args.Action != NotifyCollectionChangedAction.Add || viewModel.History.Count == 0)
        {
            return;
        }

        HistoryList.ScrollIntoView(viewModel.History[^1]);
    }
}
