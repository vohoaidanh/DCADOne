// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.Browser.Arranging;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Browser;

/// <summary>The Library Manager's view: layout only. The keys of the action table run here (not while typing in a box);
/// a double-click on a row is Edit (CR-56). It gives the pane widths back to the view model when it leaves the screen and lets
/// the view model go when the tab closes.</summary>
public sealed partial class LibraryManagerView : UserControl, IDisposable
{
    public static readonly IValueConverter Bold = new FuncValueConverter<bool, FontWeight>(bold => bold ? FontWeight.SemiBold : FontWeight.Normal);

    public static readonly IValueConverter Faint = new FuncValueConverter<bool, double>(faint => faint ? 0.45 : 1.0);

    public static readonly IValueConverter Star = new FuncValueConverter<bool, string>(on => on ? "★" : "☆");

    public static readonly IValueConverter Gesture = new FuncValueConverter<string?, KeyGesture?>(text => text is null ? null : KeyGesture.Parse(text));

    /// <summary>CR-42: the picture of a toolbar action, by its id.</summary>
    public static readonly IValueConverter ActionIcon = new FuncValueConverter<string?, Geometry?>(id => Geometry.Parse(id switch
    {
        "newpart" or "newsymbol" => "M 7 1 V 13 M 1 7 H 13",
        "edit" => "M 1.5 12.5 L 2.3 9.4 L 10 1.7 L 12.3 4 L 4.6 11.7 Z",
        "place" => "M 7 1 V 9 M 3.8 5.8 L 7 9 L 10.2 5.8 M 1 13 H 13",
        "movetogroup" => "M 1 7 H 12.5 M 8 2.5 L 12.5 7 L 8 11.5",
        "resetplace" => "M 2 1.5 V 5 H 5.5 M 2 5 A 5.6 5.6 0 1 1 1.6 8.6",
        "duplicate" => "M 4.5 4.5 H 13 V 13 H 4.5 Z M 9.5 4.5 V 1 H 1 V 9.5 H 4.5",
        "delete" => "M 1.5 3.2 H 12.5 M 5 3.2 V 1 H 9 V 3.2 M 2.8 3.2 L 3.6 13 H 10.4 L 11.2 3.2",
        _ => "M 2 7 H 12",
    }));

    public static readonly IValueConverter Indent = new FuncValueConverter<int, Thickness>(depth => new Thickness(depth * 16, 0, 0, 0));

    /// <summary>Something else stands in its place; it keeps its size and what was scrolled to.</summary>
    public static readonly IValueConverter Gone = new FuncValueConverter<bool, double>(gone => gone ? 0.0 : 1.0);

    private const double PaneGap = 8;

    private TreeNodeViewModel? _dropTarget;

    public LibraryManagerView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is LibraryManagerViewModel vm)
            {
                ShowTree(vm);
                vm.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(vm.IsTreeShown))
                    {
                        SavePanes();
                        ShowTree(vm);
                    }
                };
                vm.Tree.EditStarted += (_, node) => Dispatcher.UIThread.Post(() => FocusName(node), DispatcherPriority.Background); // after the menu has closed
                Panes.ColumnDefinitions[4].Width = new GridLength(Math.Clamp(vm.Panes.Details, 240, 500));
            }
        };
        DetachedFromVisualTree += (_, _) => SavePanes();
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Bubble);
        Rows.DoubleTapped += (_, _) => (DataContext as LibraryManagerViewModel)?.EditAction.Run();
        Cards.DoubleTapped += (_, _) => (DataContext as LibraryManagerViewModel)?.EditAction.Run();

        // D-100: a card or a row dragged onto a page is placed there.
        foreach (var list in new Control[] { Cards, Rows })
        {
            Dcad.Canvas.Avalonia.RowDrag.Attach<EntryRowViewModel>(
                list, row => (DataContext as LibraryManagerViewModel)?.DragTextOf(row), e => (DataContext as LibraryManagerViewModel)?.DragFailed(e));
        }

        // CR-41: a symbol tapped is shown again in place of the group, also when it is the one already selected.
        foreach (var list in new Control[] { Cards, Rows })
        {
            list.Tapped += (_, e) =>
            {
                if (Dcad.Canvas.Avalonia.RowDrag.RowAt<EntryRowViewModel>(e) is not null)
                {
                    (DataContext as LibraryManagerViewModel)?.Arranging.CloseGroupCommand.Execute(null);
                }
            };
        }

        // CR-41: while arranging, a symbol dropped on a group goes there, and a group tapped is shown to be changed.
        Groups.AddHandler(DragDrop.DragOverEvent, OnDragOverGroup);
        Groups.AddHandler(DragDrop.DragLeaveEvent, (_, _) => MarkDropTarget(null));
        Groups.AddHandler(DragDrop.DropEvent, OnDropOnGroup);

        // CR-44: the right button opens the group's menu and leaves what the page shows as it is.
        Groups.AddHandler(PointerPressedEvent, (_, e) => e.Handled |= e.GetCurrentPoint(Groups).Properties.IsRightButtonPressed && e.Source is not TextBox, RoutingStrategies.Tunnel);
        Groups.AddHandler(ContextRequestedEvent, OnGroupMenu);
        Groups.KeyDown += (_, e) =>
        {
            if (e is { Key: Key.F2, Handled: false } && e.Source is not TextBox && DataContext is LibraryManagerViewModel vm)
            {
                e.Handled = vm.GroupMenu.Rename(vm.Tree.SelectedNode);
            }
        };
        Groups.Tapped += (_, e) =>
        {
            if (DataContext is LibraryManagerViewModel { Arranging.IsActive: true } vm && Dcad.Canvas.Avalonia.RowDrag.RowAt<TreeNodeViewModel>(e) is { } node)
            {
                vm.Arranging.ShowGroup(node.Data.Scope.Category);
            }
        };
    }

    public void Dispose()
    {
        SavePanes();
        (DataContext as IDisposable)?.Dispose();
    }

    private void ShowTree(LibraryManagerViewModel vm)
    {
        Panes.ColumnDefinitions[0].Width = new GridLength(vm.IsTreeShown ? Math.Clamp(vm.Panes.Tree, 210, 420) : 0);
        Panes.ColumnDefinitions[1].Width = new GridLength(vm.IsTreeShown ? PaneGap : 0);
    }

    private void OnGroupMenu(object? sender, ContextRequestedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<TextBox>(includeSelf: true) is not null || DataContext is not LibraryManagerViewModel vm)
        {
            return;
        }

        e.Handled = true;
        var node = Dcad.Canvas.Avalonia.RowDrag.RowAt<TreeNodeViewModel>(e);
        var items = vm.GroupMenu.Of(node);
        if (items.Count == 0)
        {
            return;
        }

        var menu = new ContextMenu { ItemsSource = items.Select(MenuLine).ToList() };
        menu.Closed += (_, _) => MarkDropTarget(null);
        MarkDropTarget(node); // which group the menu is about
        menu.Open(Groups);
    }

    private static Control MenuLine(GroupMenuItem item) => item == GroupMenuItem.Separator
        ? new Separator()
        : new MenuItem
        {
            Header = new TextBlock { Text = item.Label }, // a text, so an underscore in a name is not an access key
            Command = item.Command,
            InputGesture = item.Gesture is { } gesture ? KeyGesture.Parse(gesture) : null,
            IsEnabled = item.Command is not null || item.Items is not null,
            ItemsSource = item.Items?.Select(MenuLine).ToList(),
        };

    private void FocusName(TreeNodeViewModel node)
    {
        Groups.UpdateLayout(); // the rows of a group just opened
        if (Groups.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(b => b.DataContext == node) is { } box)
        {
            box.BringIntoView();
            box.Focus();
            box.SelectAll();
        }
    }

    private void OnNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Escape)
        {
            (DataContext as LibraryManagerViewModel)?.Tree.EndEdit(keep: e.Key == Key.Enter);
            Groups.Focus();
        }

        // The tree opens, closes and walks its rows with these.
        e.Handled |= e.Key is Key.Enter or Key.Escape or Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End;
    }

    private void OnNameLostFocus(object? sender, RoutedEventArgs e) => (DataContext as LibraryManagerViewModel)?.Tree.EndEdit(keep: true);

    private static LibrarySymbol? SymbolOf(DragEventArgs e, LibraryManagerViewModel vm) =>
        PlacementText.Read(e.DataTransfer.TryGetText()).Symbol is { } id ? vm.State.Index.Symbols.FirstOrDefault(s => !s.IsShadowed && s.Symbol?.Id == id)?.Symbol : null;

    private void OnDragOverGroup(object? sender, DragEventArgs e)
    {
        var node = DataContext is LibraryManagerViewModel { Arranging.IsActive: true } vm && SymbolOf(e, vm) is not null
            && Dcad.Canvas.Avalonia.RowDrag.RowAt<TreeNodeViewModel>(e) is { Data.Scope.Category: not null } over ? over : null;
        MarkDropTarget(node);
        e.DragEffects = node is null ? DragDropEffects.None : DragDropEffects.Copy;
        e.Handled = true;
    }

    private void OnDropOnGroup(object? sender, DragEventArgs e)
    {
        var node = _dropTarget;
        MarkDropTarget(null);
        e.Handled = true;
        if (node is not null && DataContext is LibraryManagerViewModel vm && SymbolOf(e, vm) is { } symbol && SymbolGroupId.TryParse(node.Data.Scope.Category, out var group))
        {
            vm.Arranging.Move(symbol, group);
        }
    }

    private void MarkDropTarget(TreeNodeViewModel? node)
    {
        if (_dropTarget != node)
        {
            _dropTarget?.IsDropTarget = false;
            _dropTarget = node;
            node?.IsDropTarget = true;
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || DataContext is not LibraryManagerViewModel vm)
        {
            return;
        }

        if (vm.Arranging.Moving is { } moving)
        {
            var command = e.Key switch { Key.Escape => moving.CancelCommand, Key.Enter => moving.MoveCommand, _ => null };
            if (command?.CanExecute(null) == true)
            {
                command.Execute(null);
                e.Handled = true;
            }

            return;
        }

        if (vm.Arranging.HasPendingRemoval)
        {
            if (e.Key is Key.Escape or Key.Enter)
            {
                (e.Key == Key.Enter ? vm.Arranging.ConfirmRemovalCommand : vm.Arranging.CancelRemovalCommand).Execute(null);
                e.Handled = true;
            }

            return;
        }

        // A question or the copy panel is open: Enter answers it, Esc cancels it, and no other action runs meanwhile.
        if (vm.HasPendingDelete || vm.HasCopy)
        {
            if (e.Key == Key.Escape)
            {
                if (vm.HasCopy)
                {
                    vm.Copy!.CancelCommand.Execute(null);
                }
                else
                {
                    vm.CancelDeleteCommand.Execute(null);
                }

                e.Handled = true;
            }
            else if (e.Key == Key.Enter && vm.HasPendingDelete && !vm.HasCopy)
            {
                vm.ConfirmDeleteCommand.Execute(null);
                e.Handled = true;
            }

            return;
        }

        if (e is { Key: Key.F, KeyModifiers: KeyModifiers.Control })
        {
            Search.Focus();
            Search.SelectAll();
            e.Handled = true;
            return;
        }

        if (e.Source is TextBox)
        {
            return;
        }

        foreach (var action in vm.Actions)
        {
            if (action.Gesture is { } gesture && KeyGesture.Parse(gesture).Matches(e) && action.CanRun())
            {
                action.Run();
                e.Handled = true;
                return;
            }
        }
    }

    private void SavePanes()
    {
        if (DataContext is LibraryManagerViewModel vm)
        {
            var widths = new PaneWidths(Panes.ColumnDefinitions[0].ActualWidth, Panes.ColumnDefinitions[4].ActualWidth);
            if (widths.Tree > 0 && widths.Details > 0 && widths != vm.Panes)
            {
                vm.SavePanes(widths);
            }
        }
    }
}
