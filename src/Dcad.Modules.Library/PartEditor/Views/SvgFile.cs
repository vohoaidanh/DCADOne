// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Dcad.Drawing;

namespace Dcad.Modules.Library.PartEditor.Views;

/// <summary>SD-10: one .svg chosen by the user, read up to the limit (a larger file is refused by the import with its reason).</summary>
internal static class SvgFile
{
    /// <param name="failed">Said when the file cannot be read.</param>
    /// <returns>The file's name and bytes; null when none was chosen or it could not be read.</returns>
    public static async Task<(string Name, byte[] Bytes)?> PickAsync(Visual over, Action<string> failed)
    {
        ArgumentNullException.ThrowIfNull(failed);
        if (TopLevel.GetTopLevel(over)?.StorageProvider is not { CanOpen: true } storage)
        {
            return null;
        }

        try
        {
            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("SVG") { Patterns = ["*.svg"] }],
            }).ConfigureAwait(true);
            if (files.Count == 0)
            {
                return null;
            }

            await using var stream = await files[0].OpenReadAsync().ConfigureAwait(true);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk).ConfigureAwait(true)) > 0 && buffer.Length <= SvgImport.MaxBytes)
            {
                buffer.Write(chunk, 0, read);
            }

            return (files[0].Name, buffer.ToArray());
        }
        catch (IOException ex)
        {
            failed(ex.Message);
        }
        catch (UnauthorizedAccessException ex)
        {
            failed(ex.Message);
        }

        return null;
    }
}
