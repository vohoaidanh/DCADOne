// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

public sealed partial class MainWindow : Window
{
    private bool _confirmedClose;

    public MainWindow()
    {
        InitializeComponent();
        Closing += OnClosing;
        Opened += OnOpened;
    }

    /// <summary>Crash recovery (M5-T12): once the window is up, offer any autosave a previous session left behind.</summary>
    private async void OnOpened(object? sender, EventArgs e)
    {
        Opened -= OnOpened;
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        // async void: nothing may escape. Recovery reads files that may be locked or gone; it reports, never throws.
        try
        {
            await viewModel.Session.RecoverAfterCrashAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            viewModel.Session.LastError = ex.Message;
        }
    }

    private void OnExit(object? sender, RoutedEventArgs e) => Close();

    private void OnMinimize(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximize(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    /// <summary>Edit > Settings: one tab per registered settings page (M5-T13).</summary>
    private async void OnSettings(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            await new SettingsDialog(viewModel.CreateSettingsPages()).ShowDialog(this);
        }
    }

    /// <summary>
    /// Cancels the close, resolves unsaved changes asynchronously, then closes for real if the user
    /// didn't cancel (Window.Closing has no async form, so this is the usual two-step pattern).
    /// </summary>
    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_confirmedClose || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        e.Cancel = true;
        if (await viewModel.Session.ResolveUnsavedChangesAsync())
        {
            _confirmedClose = true;
            Close();
        }
    }
}
