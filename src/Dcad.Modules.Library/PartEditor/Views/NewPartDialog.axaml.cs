// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.PartEditor.Views;

/// <summary>The New part dialog (PE-01, CR-52 c): closes when its view model is done; the same view model may be shown again (a symbol
/// was drawn meanwhile). Every decision is in <see cref="NewPartViewModel"/>.</summary>
public sealed partial class NewPartDialog : Window
{
    private NewPartViewModel? _viewModel;

    public NewPartDialog() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.Closed -= OnDone;
            _viewModel.ChannelsAdded -= OnChannelsAdded;
        }

        _viewModel = DataContext as NewPartViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Closed += OnDone;
            _viewModel.ChannelsAdded += OnChannelsAdded;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (_viewModel is not null)
        {
            _viewModel.Closed -= OnDone;
            _viewModel.ChannelsAdded -= OnChannelsAdded;
        }
    }

    /// <summary>The run just added is scrolled into view once: following each selected line would lay the table out for every one.</summary>
    private void OnChannelsAdded(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() => ChannelList.ScrollIntoView(ChannelList.ItemCount - 1), DispatcherPriority.Loaded); // once the table has its new length

    /// <summary>Delete takes the selected lines away. A key binding would come before the cell that is typed in, so this is the key's event,
    /// which a text box keeps.</summary>
    private void OnChannelsKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && e.Source is not TextBox && _viewModel is { HasPicked: true })
        {
            _viewModel.RemovePickedCommand.Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>*Can also be*, from the strip or from a line: the list for the selected channels.</summary>
    private void OnAlsoClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is not null && sender is Button button && this.FindResource("AlsoFlyout") is Flyout { Content: Control list } flyout)
        {
            _viewModel.ReadAlso(button.DataContext as PartChannelViewModel);
            list.DataContext = _viewModel;
            flyout.ShowAt(button);
        }
    }

    private void OnDone(object? sender, EventArgs e) => Close();
}
