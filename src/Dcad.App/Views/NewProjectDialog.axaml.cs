// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Dcad.App.Localization;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

/// <summary>Project name and parent folder of a new project, shown by <see cref="Services.AvaloniaProjectDialogService"/>.
/// Closes with the folder to create, or null when cancelled.</summary>
public sealed partial class NewProjectDialog : Window
{
    public NewProjectDialog() => InitializeComponent();

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        NameBox.Focus();
        NameBox.SelectAll();
    }

    // async void: nothing may escape, or the app goes down. A picker that fails leaves the typed folder as it was.
    [SuppressMessage("Design", "CA1031", Justification = "Fault barrier: native pickers fail with exception types of their own.")]
    private async void OnBrowse(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not NewProjectViewModel viewModel)
        {
            return;
        }

        try
        {
            var options = new FolderPickerOpenOptions { Title = Strings.NewProjectFolder, AllowMultiple = false };
            if (Directory.Exists(viewModel.ParentFolder))
            {
                options.SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(viewModel.ParentFolder);
            }

            var folders = await StorageProvider.OpenFolderPickerAsync(options);
            if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } folder)
            {
                viewModel.ParentFolder = folder;
            }
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            System.Diagnostics.Trace.TraceWarning($"Folder picker failed: {ex.Message}");
        }
    }

    private void OnCreate(object? sender, RoutedEventArgs e) => Close((DataContext as NewProjectViewModel)?.TargetFolder);

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}
