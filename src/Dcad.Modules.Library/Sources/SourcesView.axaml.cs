// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Platform.Storage;

using Dcad.Core;
namespace Dcad.Modules.Library.Sources;

/// <summary>The Libraries page's view: the window side of <see cref="ISourcesShell"/> (folder picker, file manager).
/// Disposed by the Settings dialog when the page is replaced or the dialog closes, and then lets its view model go.</summary>
public sealed partial class SourcesView : UserControl, ISourcesShell, IDisposable
{
    /// <summary>A lock that is off is drawn faint.</summary>
    public static readonly IValueConverter LockOpacity = new FuncValueConverter<bool, double>(locked => locked ? 1.0 : 0.25);

    public SourcesView() => InitializeComponent();

    public async Task<string?> PickFolderAsync(string title)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanPickFolder: true } storage)
        {
            return null;
        }

        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, AllowMultiple = false }).ConfigureAwait(true);
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    public void OpenFolder(string path)
    {
        if (TopLevel.GetTopLevel(this)?.Launcher is { } launcher && Directory.Exists(path))
        {
            BackgroundTask.Run(launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path)));
        }
    }

    public void Dispose() => (DataContext as IDisposable)?.Dispose();
}
