// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.PartEditor.Views;

/// <summary>The New part dialog (PE-01, CR-52 c): closes when its view model is done; the same view model may be shown again (a symbol
/// was drawn meanwhile). Every decision is in <see cref="NewPartViewModel"/>.</summary>
public sealed partial class NewPartDialog : Window
{
    private NewPartViewModel? _viewModel;

    private string _makerTyped = string.Empty;

    private PartChannelViewModel? _lastPicked;

    public NewPartDialog()
    {
        InitializeComponent();
        MakerBox.TextChanged += (_, _) => CompleteMaker();
        AddHandler(KeyDownEvent, OnPasteKey, RoutingStrategies.Tunnel);
        ChannelList.AddHandler(KeyDownEvent, OnCellKey, RoutingStrategies.Tunnel);
    }

    /// <summary>A known maker is completed as it is typed, the rest selected: typing on replaces it, Tab keeps it. No list drops down over
    /// the next field.</summary>
    private void CompleteMaker()
    {
        var typed = MakerBox.Text ?? string.Empty;
        var longer = typed.Length == _makerTyped.Length + 1 && typed.StartsWith(_makerTyped, StringComparison.Ordinal); // a letter added at the end, not one taken away
        _makerTyped = typed;
        if (longer && MakerBox.IsFocused && MakerBox.CaretIndex == typed.Length && _viewModel?.MakerFor(typed) is { } maker && maker.Length > typed.Length)
        {
            MakerBox.Text = maker;
            _makerTyped = typed;
            MakerBox.SelectionStart = typed.Length;
            MakerBox.SelectionEnd = maker.Length;
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.Closed -= OnDone;
            _viewModel.KindChosen -= OnKindChosen;
            _viewModel.ChannelsAdded -= OnChannelsAdded;
        }

        _viewModel = DataContext as NewPartViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Closed += OnDone;
            _viewModel.KindChosen += OnKindChosen;
            _viewModel.ChannelsAdded += OnChannelsAdded;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (_viewModel is not null)
        {
            _viewModel.Closed -= OnDone;
            _viewModel.KindChosen -= OnKindChosen;
            _viewModel.ChannelsAdded -= OnChannelsAdded;
        }
    }

    /// <summary>CR-55: the kind picked, the hands go on typing - the maker, or the number when the maker is there already.</summary>
    private void OnKindChosen(object? sender, EventArgs e) => Dispatcher.UIThread.Post(
        () =>
        {
            if (string.IsNullOrWhiteSpace(_viewModel?.Maker))
            {
                MakerBox.Focus();
            }
            else if (string.IsNullOrWhiteSpace(_viewModel.PartNumber))
            {
                NumberBox.Focus();
            }
        },
        DispatcherPriority.Loaded); // once the form shows

    /// <summary>The run just added is scrolled into view once: following each selected line would lay the table out for every one.</summary>
    private void OnChannelsAdded(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() => ChannelList.ScrollIntoView(ChannelList.ItemCount - 1), DispatcherPriority.Loaded); // once the table has its new length

    /// <summary>A line is ticked for itself, the others stay; Shift ticks all from the last one.</summary>
    private void OnPickLine(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control { DataContext: PartChannelViewModel line } || _viewModel is not { } page)
        {
            return;
        }

        e.Handled = true; // the list would take this line alone
        var at = page.Channels.IndexOf(line);
        var from = e.KeyModifiers.HasFlag(KeyModifiers.Shift) && _lastPicked is { } last && page.Channels.IndexOf(last) is >= 0 and var held ? held : at;
        var pick = !page.PickedChannels.Contains(line);
        foreach (var each in page.Channels.Skip(Math.Min(from, at)).Take(Math.Abs(from - at) + 1).ToList())
        {
            if (pick && !page.PickedChannels.Contains(each))
            {
                page.PickedChannels.Add(each);
            }
            else if (!pick)
            {
                page.PickedChannels.Remove(each);
            }
        }

        _lastPicked = line;
    }

    private void OnPickAll(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        _viewModel?.PickAll();
    }

    /// <summary>Enter and the arrows go on in the same column, as in a spreadsheet; Enter would save the part else.</summary>
    private void OnCellKey(object? sender, KeyEventArgs e)
    {
        var way = e.Key switch { Key.Enter or Key.Down => 1, Key.Up => -1, _ => 0 };
        if (way == 0 || e.KeyModifiers != KeyModifiers.None || _viewModel is null
            || (e.Source as Visual)?.FindAncestorOfType<TextBox>(includeSelf: true) is not { DataContext: PartChannelViewModel line } cell || !cell.Classes.Contains("cell"))
        {
            return;
        }

        e.Handled = true;
        var next = _viewModel.Channels.IndexOf(line) + way;
        if (next < 0 || next >= _viewModel.Channels.Count)
        {
            return;
        }

        static int Place(TextBox box) => (box.GetVisualAncestors().OfType<ListBoxItem>().FirstOrDefault()?.GetVisualDescendants().OfType<TextBox>().ToList() ?? []).IndexOf(box);
        var place = Place(cell);
        ChannelList.ScrollIntoView(next);
        ChannelList.UpdateLayout();
        if (ChannelList.ContainerFromIndex(next)?.GetVisualDescendants().OfType<TextBox>().ElementAtOrDefault(place) is { IsEffectivelyVisible: true } there)
        {
            there.Focus();
            there.SelectAll();
        }
    }

    private async void OnPastePins(object? sender, RoutedEventArgs e) => _viewModel?.PastePins(await ClipboardTextAsync().ConfigureAwait(true));

    /// <summary>Ctrl+V anywhere on the page: a copied table goes to the pins, a word into the field that is typed in.</summary>
    private async void OnPasteKey(object? sender, KeyEventArgs e)
    {
        if (e is not { Key: Key.V, KeyModifiers: KeyModifiers.Control } || _viewModel is not { ShowsChannels: true } page)
        {
            return;
        }

        e.Handled = true;
        var field = (e.Source as Visual)?.FindAncestorOfType<TextBox>(includeSelf: true);
        var text = await ClipboardTextAsync().ConfigureAwait(true);
        if (PinTable.IsTable(text) || field is null)
        {
            page.PastePins(text);
        }
        else
        {
            field.Paste();
        }
    }

    /// <summary>The copied text; a clipboard another program holds is as good as an empty one, and the page says there is no table.</summary>
    private async Task<string?> ClipboardTextAsync()
    {
        try
        {
            return Clipboard is { } clipboard ? await clipboard.TryGetTextAsync().ConfigureAwait(true) : null;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException or InvalidOperationException or TimeoutException)
        {
            return null;
        }
    }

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
