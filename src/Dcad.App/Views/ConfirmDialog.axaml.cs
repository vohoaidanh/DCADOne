// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Dcad.App.Services;

namespace Dcad.App.Views;

/// <summary>Save / Discard / Cancel prompt for unsaved changes, shown by <see cref="AvaloniaProjectDialogService"/>.</summary>
public sealed partial class ConfirmDialog : Window
{
    public ConfirmDialog() => InitializeComponent();

    /// <summary>The prompt for one document (D-81) instead of the project's.</summary>
    public ConfirmDialog(string message)
        : this() => MessageText.Text = message;

    private void OnSave(object? sender, RoutedEventArgs e) => Close(UnsavedChangesChoice.Save);

    private void OnDiscard(object? sender, RoutedEventArgs e) => Close(UnsavedChangesChoice.Discard);

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(UnsavedChangesChoice.Cancel);
}
