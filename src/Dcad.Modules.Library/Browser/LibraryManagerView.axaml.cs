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

    public static readonly IValueConverter EditBackground = new FuncValueConverter<bool, IBrush>(edit => edit ? Brushes.White : Brushes.Transparent);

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
    }

    public void Dispose()
    {
        SavePanes();
        (DataContext as IDisposable)?.Dispose();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.Source is TextBox || DataContext is not LibraryManagerViewModel vm || vm.HasCopy)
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
