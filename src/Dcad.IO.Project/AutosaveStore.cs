// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text.Json;
using Dcad.Core.Model;

namespace Dcad.IO.Project;

/// <summary>An autosaved, unsaved state of a project and when it was written.</summary>
public sealed record AutosaveSnapshot(ProjectDocument Document, DateTimeOffset SavedAt);

/// <summary>
/// Autosave snapshots in a project's <c>.autosave/</c> folder (docs/05-file-format.md section 1, docs/07-ui-ux.md
/// section 9; ignored by git). A snapshot is the full project file set in <c>.autosave/&lt;UTC timestamp&gt;/</c>,
/// completed by an <c>autosave.json</c> marker written last, so a snapshot cut off by a crash is never offered;
/// older snapshots are deleted once a newer one is complete. The project's own files are never touched: recovering
/// means opening the snapshot as unsaved changes, which the user then saves (or discards).
/// </summary>
public sealed class AutosaveStore(TimeProvider? timeProvider = null)
{
    public const string MarkerFile = "autosave.json";

    private const int MarkerFormatVersion = 1;
    private const string FolderFormat = "yyyyMMdd'T'HHmmssfff'Z'";

    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;

    /// <summary>Writes <paramref name="document"/> as the newest snapshot of the project in <paramref name="projectFolder"/>.</summary>
    public void Write(string projectFolder, ProjectDocument document)
    {
        ArgumentException.ThrowIfNullOrEmpty(projectFolder);
        ArgumentNullException.ThrowIfNull(document);
        var savedAt = _time.GetUtcNow();
        var root = Path.Combine(projectFolder, ProjectLayout.AutosaveFolder);
        var snapshot = Path.Combine(root, savedAt.UtcDateTime.ToString(FolderFormat, CultureInfo.InvariantCulture));
        if (Directory.Exists(snapshot))
        {
            Directory.Delete(snapshot, recursive: true);
        }

        foreach (var (relative, bytes) in ProjectFormat.Serialize(document))
        {
            var path = Path.Combine(snapshot, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            WriteDurable(path, bytes);
        }

        Directory.CreateDirectory(snapshot);
        WriteDurable(Path.Combine(snapshot, MarkerFile), Marker(savedAt));

        foreach (var older in Directory.EnumerateDirectories(root).Where(d => !string.Equals(d, snapshot, StringComparison.Ordinal)).ToList())
        {
            TryDeleteDirectory(older);
        }
    }

    /// <summary>The newest complete, readable snapshot of the project in <paramref name="projectFolder"/>, or null.</summary>
    public static AutosaveSnapshot? TryLoad(string projectFolder)
    {
        ArgumentException.ThrowIfNullOrEmpty(projectFolder);
        var root = Path.Combine(projectFolder, ProjectLayout.AutosaveFolder);
        if (!Directory.Exists(root))
        {
            return null;
        }

        foreach (var snapshot in Directory.EnumerateDirectories(root).OrderByDescending(d => d, StringComparer.Ordinal))
        {
            var marker = Path.Combine(snapshot, MarkerFile);
            if (!File.Exists(marker))
            {
                continue;
            }

            try
            {
                var savedAt = ReadMarker(File.ReadAllBytes(marker));
                var files = Directory.EnumerateFiles(snapshot, "*", SearchOption.AllDirectories)
                    .Where(f => !string.Equals(f, marker, StringComparison.Ordinal))
                    .ToDictionary(f => Path.GetRelativePath(snapshot, f).Replace(Path.DirectorySeparatorChar, '/'), File.ReadAllBytes, StringComparer.Ordinal);
                return new AutosaveSnapshot(ProjectFormat.Deserialize(files).Document, savedAt);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ProjectFormatException or FormatException or KeyNotFoundException)
            {
                // Unreadable: try an older complete snapshot, if any.
            }
        }

        return null;
    }

    /// <summary>Deletes every snapshot (after a save, or when the user discards the changes). Best effort.</summary>
    public static void Delete(string projectFolder)
    {
        ArgumentException.ThrowIfNullOrEmpty(projectFolder);
        var root = Path.Combine(projectFolder, ProjectLayout.AutosaveFolder);
        if (Directory.Exists(root))
        {
            TryDeleteDirectory(root);
        }
    }

    private static byte[] Marker(DateTimeOffset savedAt)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("formatVersion", MarkerFormatVersion);
            writer.WriteString("savedUtc", savedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
            writer.WriteEndObject();
        }

        return buffer.ToArray();
    }

    private static DateTimeOffset ReadMarker(byte[] bytes)
    {
        using var json = JsonDocument.Parse(bytes);
        return DateTimeOffset.Parse(json.RootElement.GetProperty("savedUtc").GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
    }

    private static void WriteDurable(string path, byte[] bytes)
    {
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough);
        stream.Write(bytes);
        stream.Flush(flushToDisk: true);
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (IOException)
        {
            // Best effort: a leftover snapshot is replaced by the next one and never outranks a newer complete one.
        }
        catch (UnauthorizedAccessException)
        {
            // Same as above.
        }
    }
}
