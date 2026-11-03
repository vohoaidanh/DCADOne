// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.RegularExpressions;

namespace Dcad.Core.Commands.Extensions;

/// <summary>
/// Extension keys are <c>pluginId.type</c>: lower-case segments separated by dots (ADR 0013).
/// Plugin-owned files are <c>pluginId/name.json</c> below the project's <c>ext/</c> folder.
/// </summary>
public static partial class ExtensionKeys
{
    private const int MaxFilePathLength = 200;

    public static bool IsValid(string? key) => key is not null && KeyPattern().IsMatch(key);

    /// <summary>A key dcad itself keeps on an entity (<c>dcad.ui.*</c>, docs/ui/decisions.md): no plugin's data to report.</summary>
    public static bool IsAppOwned(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return key.StartsWith("dcad.ui.", StringComparison.Ordinal);
    }

    /// <summary>The plugin id of a valid key: everything before the last dot (<c>acme.panel.rail</c> → <c>acme.panel</c>).</summary>
    public static string PluginIdOf(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        var dot = key.LastIndexOf('.');
        return dot < 0 ? key : key[..dot];
    }

    /// <summary>
    /// True for a portable, lower-case path below <c>ext/</c>: a plugin id folder, optional sub folders and a
    /// <c>.json</c> file name; no <c>..</c>, no absolute paths, no names reserved by Windows.
    /// </summary>
    public static bool IsValidFilePath(string? path)
    {
        if (path is null || path.Length > MaxFilePathLength || !path.EndsWith(".json", StringComparison.Ordinal))
        {
            return false;
        }

        var segments = path.Split('/');
        return segments.Length >= 2
               && PluginIdPattern().IsMatch(segments[0])
               && segments.Skip(1).All(s => FileSegmentPattern().IsMatch(s))
               && !segments.Any(PortableFileNames.IsReserved);
    }

    /// <summary>The plugin id (first folder) of a valid <see cref="IsValidFilePath">file path</see>.</summary>
    public static string PluginIdOfFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var slash = path.IndexOf('/', StringComparison.Ordinal);
        return slash < 0 ? path : path[..slash];
    }

    [GeneratedRegex(@"^[a-z0-9][a-z0-9-]*(\.[a-z0-9][a-z0-9-]*)+$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyPattern();

    [GeneratedRegex(@"^[a-z0-9][a-z0-9-]*(\.[a-z0-9][a-z0-9-]*)*$", RegexOptions.CultureInvariant)]
    private static partial Regex PluginIdPattern();

    [GeneratedRegex(@"^[a-z0-9][a-z0-9_-]*(\.[a-z0-9][a-z0-9_-]*)*$", RegexOptions.CultureInvariant)]
    private static partial Regex FileSegmentPattern();
}
