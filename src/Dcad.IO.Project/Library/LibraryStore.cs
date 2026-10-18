// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.IO.Project.Dto;
using Dcad.IO.Project.Json;
using Dcad.IO.Project.Migrations;

namespace Dcad.IO.Project.Library;

/// <summary>
/// Parts from library folders in priority order (docs/14-library-sharing.md: user/company libraries before the
/// bundled one; project copies come first through <see cref="Core.Model.PartResolver"/>). The first library
/// that has an id wins; a later different copy is reported. Invalid parts and libraries are skipped and reported.
/// Every part carries <see cref="Part.SourceLibrary"/> = its library id, so embedded copies record their origin.
/// </summary>
public sealed class LibraryStore : IPartCatalog
{
    private readonly Dictionary<PartId, Part> _parts;

    private LibraryStore(Dictionary<PartId, Part> parts, List<LibraryInfo> libraries, List<LibraryIssue> issues)
    {
        _parts = parts;
        Libraries = libraries;
        Issues = issues;
    }

    public IReadOnlyList<LibraryInfo> Libraries { get; }

    public IReadOnlyList<LibraryIssue> Issues { get; }

    /// <summary>All parts, by id.</summary>
    public IEnumerable<Part> Parts => _parts.Values.OrderBy(p => p.Id);

    /// <param name="rootsInPriorityOrder">Library folders, highest priority first (each with <c>library.json</c> and <c>parts/</c>).</param>
    /// <param name="migrations">Format migrations; the built-in ones by default.</param>
    public static LibraryStore Load(IEnumerable<string> rootsInPriorityOrder, MigrationRunner? migrations = null)
    {
        ArgumentNullException.ThrowIfNull(rootsInPriorityOrder);
        migrations ??= MigrationRunner.Default;
        var parts = new Dictionary<PartId, Part>();
        var libraries = new List<LibraryInfo>();
        var issues = new List<LibraryIssue>();
        foreach (var root in rootsInPriorityOrder)
        {
            var library = ReadManifest(root, issues, migrations);
            if (library is null)
            {
                continue;
            }

            if (libraries.Any(l => l.Id == library.Id))
            {
                issues.Add(new("LIBRARY_DUPLICATE", $"Library '{library.Id}' is already loaded from a higher-priority folder.", root));
                continue;
            }

            libraries.Add(library);
            LoadParts(library, parts, issues, migrations);
        }

        return new LibraryStore(parts, libraries, issues);
    }

    public bool TryGetPart(PartId id, [NotNullWhen(true)] out Part? part) => _parts.TryGetValue(id, out part);

    private static LibraryInfo? ReadManifest(string root, List<LibraryIssue> issues, MigrationRunner migrations)
    {
        var path = Path.Combine(root, ProjectLayout.LibraryManifestFile);
        if (!File.Exists(path))
        {
            issues.Add(new("LIBRARY_MANIFEST_MISSING", $"No {ProjectLayout.LibraryManifestFile}; the folder is not a dcad library.", root));
            return null;
        }

        try
        {
            var files = new Dictionary<string, JsonNode> { [ProjectLayout.LibraryManifestFile] = ProjectFormat.Parse(path, File.ReadAllBytes(path)) };
            migrations.Migrate(files);
            var dto = files[ProjectLayout.LibraryManifestFile].Deserialize<LibraryManifestDto>(DcadJson.Options)
                      ?? throw new JsonException("The file is empty.");
            return new LibraryInfo(dto.Id, dto.Name, dto.Version, dto.Author, dto.License, root);
        }
        catch (JsonException ex)
        {
            issues.Add(new("LIBRARY_MANIFEST_INVALID", ex.Message, path));
        }
        catch (ProjectFormatException ex)
        {
            issues.Add(new("LIBRARY_MANIFEST_INVALID", ex.Message, path));
        }

        return null;
    }

    private static void LoadParts(LibraryInfo library, Dictionary<PartId, Part> parts, List<LibraryIssue> issues, MigrationRunner migrations)
    {
        var partsRoot = Path.Combine(library.Root, ProjectLayout.PartsFolder);
        if (!Directory.Exists(partsRoot))
        {
            return;
        }

        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        var seenHere = new HashSet<PartId>();
        foreach (var file in Directory.EnumerateFiles(partsRoot, "*", options).Order(StringComparer.Ordinal))
        {
            var relative = Path.GetRelativePath(library.Root, file).Replace(Path.DirectorySeparatorChar, '/');
            var part = ReadPart(library, file, relative, issues, migrations);
            if (part is null)
            {
                continue;
            }

            if (!seenHere.Add(part.Id))
            {
                issues.Add(new("PART_DUPLICATE", $"Part '{part.Id}' is defined twice in library '{library.Id}'; the first file wins.", file));
                continue;
            }

            if (!parts.TryAdd(part.Id, part) && parts[part.Id] with { SourceLibrary = null } != part with { SourceLibrary = null })
            {
                issues.Add(new(
                    "PART_SHADOWED",
                    $"Part '{part.Id}' differs from the copy in higher-priority library '{parts[part.Id].SourceLibrary}', which is used.",
                    file));
            }
        }
    }

    private static Part? ReadPart(LibraryInfo library, string file, string relative, List<LibraryIssue> issues, MigrationRunner migrations)
    {
        if (ProjectLayout.Classify(relative) != ProjectFileKind.Part)
        {
            issues.Add(new("FILE_IGNORED", "Not a part file (expected parts/<manufacturer>/<mpn>.json).", file));
            return null;
        }

        if (new FileInfo(file).Length > ProjectFormat.MaxFileBytes)
        {
            issues.Add(new("PART_TOO_LARGE", "File is too large.", file));
            return null;
        }

        Part part;
        try
        {
            part = PartFile.Read(File.ReadAllBytes(file), relative, migrations) with { SourceLibrary = library.Id };
        }
        catch (ProjectFormatException ex)
        {
            issues.Add(new("PART_INVALID", ex.Message, file));
            return null;
        }

        var report = PartValidator.Validate(part);
        if (!report.IsValid)
        {
            issues.Add(new("PART_INVALID", string.Join(" ", report.Errors.Select(e => e.Message)), file));
            return null;
        }

        if (relative != ProjectLayout.PartPath(part.Id))
        {
            issues.Add(new("PART_PATH_MISMATCH", $"Part '{part.Id}' should be stored as {ProjectLayout.PartPath(part.Id)}.", file));
        }

        return part;
    }
}
