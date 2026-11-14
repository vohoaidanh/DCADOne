// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Dcad.Modules.Library.Browser;

/// <summary>The Library Manager's view: layout only. It gives the pane widths back to the view model when it leaves the
/// screen and lets the view model go when the tab closes.</summary>
public sealed partial class LibraryManagerView : UserControl, IDisposable
{
    public static readonly IValueConverter Bold = new FuncValueConverter<bool, FontWeight>(bold => bold ? FontWeight.SemiBold : FontWeight.Normal);

    public static readonly IValueConverter Faint = new FuncValueConverter<bool, double>(faint => faint ? 0.45 : 1.0);

    public static readonly IValueConverter Star = new FuncValueConverter<bool, string>(on => on ? "★" : "☆");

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
    }

    public void Dispose()
    {
        SavePanes();
        (DataContext as IDisposable)?.Dispose();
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
