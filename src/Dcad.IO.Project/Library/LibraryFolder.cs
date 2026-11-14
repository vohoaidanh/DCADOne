// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.RegularExpressions;
using Dcad.Core.Model;
using Dcad.IO.Project.Dto;
using Dcad.IO.Project.Json;

namespace Dcad.IO.Project.Library;

/// <summary>
/// File operations on one library folder (LB-02): create it, probe whether it can be written, write one file
/// atomically. Reading a set of libraries is <see cref="LibraryStore.Load"/>.
/// </summary>
public static partial class LibraryFolder
{
    /// <summary>The file a write probe creates and deletes in a library's root.</summary>
    public const string WriteProbeFile = ".dcad-write-test";

    /// <summary>A library id: lower-case words joined by dots (<c>user.local</c>, <c>acme.harness-parts</c>).</summary>
    public static bool IsValidId(string id) => id is not null && IdPattern().IsMatch(id);

    /// <summary>True when <paramref name="root"/> holds a <c>library.json</c>.</summary>
    public static bool IsLibrary(string root) => File.Exists(Path.Combine(root, ProjectLayout.LibraryManifestFile));

    /// <summary>
    /// Makes an empty library at <paramref name="root"/>: <c>library.json</c> (version 0.1.0, license Proprietary) and
    /// empty <c>parts/</c> and <c>symbols/</c>. The folder must be empty or absent.
    /// </summary>
    /// <exception cref="ArgumentException">The id is not valid.</exception>
    /// <exception cref="IOException">The folder is not empty, or cannot be written.</exception>
    public static void Create(string root, string id, string name, string? author)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(name);
        if (!IsValidId(id))
        {
            throw new ArgumentException($"'{id}' is not a valid library id.", nameof(id));
        }

        if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any())
        {
            throw new IOException($"The folder '{root}' is not empty.");
        }

        Directory.CreateDirectory(Path.Combine(root, ProjectLayout.PartsFolder));
        Directory.CreateDirectory(Path.Combine(root, ProjectLayout.SymbolsFolder));
        var manifest = new LibraryManifestDto
        {
            FormatVersion = ProjectDocument.CurrentFormatVersion,
            Id = id,
            Name = name,
            Version = "0.1.0",
            Author = string.IsNullOrWhiteSpace(author) ? null : author,
            License = "Proprietary",
        };
        WriteAtomically(Path.Combine(root, ProjectLayout.LibraryManifestFile), DcadJson.Serialize(manifest));
    }

    /// <summary>Whether a file can be created and deleted in <paramref name="root"/> (LB-01's write probe).</summary>
    public static bool CanWrite(string root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var probe = Path.Combine(root, WriteProbeFile);
        try
        {
            File.WriteAllBytes(probe, []);
            File.Delete(probe);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Writes <paramref name="bytes"/> to a temp file beside <paramref name="path"/>, then renames it over it.</summary>
    public static void WriteAtomically(string path, byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(bytes);
        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(folder);
        var temp = Path.Combine(folder, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    [GeneratedRegex("^[a-z0-9]+(\\.[a-z0-9-]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();
}
