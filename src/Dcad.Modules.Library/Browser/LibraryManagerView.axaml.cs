// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Dcad.Modules.Library.Browser;

/// <summary>The Library Manager's view: layout only. The keys of the action table run here (not while typing in a box);
/// a double-click on a row is Place. It gives the pane widths back to the view model when it leaves the screen and lets
/// the view model go when the tab closes.</summary>
public sealed partial class LibraryManagerView : UserControl, IDisposable
{
    public static readonly IValueConverter Bold = new FuncValueConverter<bool, FontWeight>(bold => bold ? FontWeight.SemiBold : FontWeight.Normal);

    public static readonly IValueConverter Faint = new FuncValueConverter<bool, double>(faint => faint ? 0.45 : 1.0);

    public static readonly IValueConverter Star = new FuncValueConverter<bool, string>(on => on ? "★" : "☆");

    public static readonly IValueConverter Gesture = new FuncValueConverter<string?, KeyGesture?>(text => text is null ? null : KeyGesture.Parse(text));

    public static readonly IValueConverter EditBorder = new FuncValueConverter<bool, Thickness>(edit => edit ? new Thickness(1) : new Thickness(0));

    public LibraryManagerView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is LibraryManagerViewModel vm)
            {
                Panes.ColumnDefinitions[0].Width = new GridLength(Math.Clamp(vm.Panes.Tree, 150, 400));
                Panes.ColumnDefinitions[4].Width = new GridLength(Math.Clamp(vm.Panes.Details, 240, 500));
            }
        };
        DetachedFromVisualTree += (_, _) => SavePanes();
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Bubble);
        Rows.DoubleTapped += (_, _) => (DataContext as LibraryManagerViewModel)?.PlaceAction.Run();
        Cards.DoubleTapped += (_, _) => (DataContext as LibraryManagerViewModel)?.PlaceAction.Run();

        // D-100: a card or a row dragged onto a page is placed there.
        foreach (var list in new Control[] { Cards, Rows })
        {
            Dcad.Canvas.Avalonia.RowDrag.Attach<EntryRowViewModel>(
                list, row => (DataContext as LibraryManagerViewModel)?.DragTextOf(row), e => (DataContext as LibraryManagerViewModel)?.DragFailed(e),
                row => (DataContext as LibraryManagerViewModel)?.Dropped(row));
        }
    }

    public void Dispose()
    {
        SavePanes();
        (DataContext as IDisposable)?.Dispose();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || DataContext is not LibraryManagerViewModel vm)
        {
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
