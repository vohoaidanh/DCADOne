// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>
/// The window of the two selection dialogs (DL-09, DL-10): the search box has the focus with its text selected; Up / Down
/// move in the rows from it and Ctrl+F comes back to it; Enter or a double-click on a row places; Esc cancels.
/// </summary>
public sealed partial class CatalogSelectionDialog : Window
{
    /// <summary>A marked favourite or not.</summary>
    public static readonly IValueConverter Star = new FuncValueConverter<bool, string>(on => on ? "★" : "☆");

    private CatalogSelectionViewModel? _viewModel;

    public CatalogSelectionDialog()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.Accepted -= OnAccepted;
            }

            _viewModel = DataContext as CatalogSelectionViewModel;
            if (_viewModel is not null)
            {
                _viewModel.Accepted += OnAccepted;
            }
        };
        Opened += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
        });
        SearchBox.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Down or Key.Up && _viewModel is { } vm)
            {
                vm.MoveSelection(e.Key == Key.Down ? 1 : -1);
                if (vm.SelectedRow is { } row)
                {
                    RowList.ScrollIntoView(row);
                }

                e.Handled = true;
            }
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.F && e.KeyModifiers == KeyModifiers.Control)
            {
                SearchBox.Focus();
                SearchBox.SelectAll();
                e.Handled = true;
            }
            else if (e.Key == Key.D && e.KeyModifiers == KeyModifiers.Control)
            {
                _viewModel?.ToggleFavouriteCommand.Execute(null);
                e.Handled = true;
            }
        };
        RowList.DoubleTapped += (_, e) =>
        {
            if ((e.Source as Avalonia.StyledElement)?.DataContext is CatalogRow row && _viewModel is { } vm
                && (e.Source as Avalonia.Visual)?.FindAncestorOfType<Button>(includeSelf: true) is null) // two quick clicks on the star place nothing
            {
                vm.SelectedRow = row;
                vm.AcceptCommand.Execute(null);
            }
        };
    }

    private void OnAccepted(object? sender, EventArgs e) => Close();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
