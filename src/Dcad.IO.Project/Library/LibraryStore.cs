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
/// Parts and symbols from library folders in priority order (docs/14-library-sharing.md: user/company libraries before the
/// bundled one; project copies come first through <see cref="Core.Model.PartResolver"/>). The first library
/// that has an id wins; a later different copy is reported. Invalid parts, symbols and libraries are skipped and
/// reported, and so is a part whose map names a symbol no library has. Every part and symbol carries its library
/// id (<see cref="Part.SourceLibrary"/>), so embedded copies record their origin.
/// </summary>
public sealed class LibraryStore : IPartCatalog
{
    private readonly Dictionary<PartId, Part> _parts;
    private readonly Dictionary<SymbolRef, LibrarySymbol> _symbols;

    private LibraryStore(Dictionary<PartId, Part> parts, Dictionary<SymbolRef, LibrarySymbol> symbols, List<LibraryInfo> libraries, List<LibraryIssue> issues)
    {
        _parts = parts;
        _symbols = symbols;
        Libraries = libraries;
        Issues = issues;
    }

    public IReadOnlyList<LibraryInfo> Libraries { get; }

    public IReadOnlyList<LibraryIssue> Issues { get; }

    /// <summary>All parts, by id.</summary>
    public IEnumerable<Part> Parts => _parts.Values.OrderBy(p => p.Id);

    /// <summary>All symbols, by id.</summary>
    public IEnumerable<LibrarySymbol> Symbols => _symbols.Values.OrderBy(s => s.Id);

    /// <param name="rootsInPriorityOrder">Library folders, highest priority first (each with <c>library.json</c>, <c>parts/</c> and <c>symbols/</c>).</param>
    /// <param name="migrations">Format migrations; the built-in ones by default.</param>
    public static LibraryStore Load(IEnumerable<string> rootsInPriorityOrder, MigrationRunner? migrations = null)
    {
        ArgumentNullException.ThrowIfNull(rootsInPriorityOrder);
        migrations ??= MigrationRunner.Default;
        var parts = new Dictionary<PartId, Part>();
        var symbols = new Dictionary<SymbolRef, LibrarySymbol>();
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
        }

        // Symbols first: a part may use a symbol of any library, and a part whose map cannot be applied is skipped
        // like any invalid part, so a lower library's copy can take its place.
        foreach (var library in libraries)
        {
            LoadSymbols(library, symbols, issues, migrations);
        }

        foreach (var library in libraries)
        {
            LoadParts(library, parts, symbols, issues, migrations);
        }

        return new LibraryStore(parts, symbols, libraries, issues);
    }

    public bool TryGetPart(PartId id, [NotNullWhen(true)] out Part? part) => _parts.TryGetValue(id, out part);

    public bool TryGetSymbol(SymbolRef id, [NotNullWhen(true)] out LibrarySymbol? symbol) => _symbols.TryGetValue(id, out symbol);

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

    private static void LoadParts(LibraryInfo library, Dictionary<PartId, Part> parts, Dictionary<SymbolRef, LibrarySymbol> symbols, List<LibraryIssue> issues, MigrationRunner migrations)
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
            var part = ReadPart(library, file, relative, symbols, issues, migrations);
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

    private static void LoadSymbols(LibraryInfo library, Dictionary<SymbolRef, LibrarySymbol> symbols, List<LibraryIssue> issues, MigrationRunner migrations)
    {
        var symbolsRoot = Path.Combine(library.Root, ProjectLayout.SymbolsFolder);
        if (!Directory.Exists(symbolsRoot))
        {
            return;
        }

        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        var seenHere = new HashSet<SymbolRef>();
        foreach (var file in Directory.EnumerateFiles(symbolsRoot, "*", options).Order(StringComparer.Ordinal))
        {
            var relative = Path.GetRelativePath(library.Root, file).Replace(Path.DirectorySeparatorChar, '/');
            var symbol = ReadSymbol(library, file, relative, issues, migrations);
            if (symbol is null)
            {
                continue;
            }

            if (!seenHere.Add(symbol.Id))
            {
                issues.Add(new("SYMBOL_DUPLICATE", $"Symbol '{symbol.Id}' is defined twice in library '{library.Id}'; the first file wins.", file));
                continue;
            }

            if (!symbols.TryAdd(symbol.Id, symbol) && symbols[symbol.Id] with { SourceLibrary = null } != symbol with { SourceLibrary = null })
            {
                issues.Add(new(
                    "SYMBOL_SHADOWED",
                    $"Symbol '{symbol.Id}' differs from the copy in higher-priority library '{symbols[symbol.Id].SourceLibrary}', which is used.",
                    file));
            }
        }
    }

    private static LibrarySymbol? ReadSymbol(LibraryInfo library, string file, string relative, List<LibraryIssue> issues, MigrationRunner migrations)
    {
        if (ProjectLayout.Classify(relative) != ProjectFileKind.Symbol)
        {
            issues.Add(new("FILE_IGNORED", "Not a symbol file (expected symbols/<namespace>/<id>.json).", file));
            return null;
        }

        if (new FileInfo(file).Length > ProjectFormat.MaxFileBytes)
        {
            issues.Add(new("SYMBOL_TOO_LARGE", "File is too large.", file));
            return null;
        }

        LibrarySymbol symbol;
        try
        {
            symbol = SymbolFile.Read(File.ReadAllBytes(file), relative, migrations) with { SourceLibrary = library.Id };
        }
        catch (ProjectFormatException ex)
        {
            issues.Add(new("SYMBOL_INVALID", ex.Message, file));
            return null;
        }

        var errors = SymbolValidator.Validate(symbol);
        if (errors.Count > 0)
        {
            issues.Add(new("SYMBOL_INVALID", string.Join(" ", errors.Select(e => e.Message)), file));
            return null;
        }

        if (relative != ProjectLayout.SymbolPath(symbol.Id))
        {
            issues.Add(new("SYMBOL_PATH_MISMATCH", $"Symbol '{symbol.Id}' should be stored as {ProjectLayout.SymbolPath(symbol.Id)}.", file));
        }

        return symbol;
    }

    private static Part? ReadPart(LibraryInfo library, string file, string relative, Dictionary<SymbolRef, LibrarySymbol> symbols, List<LibraryIssue> issues, MigrationRunner migrations)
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

        var errors = PartValidator.Validate(part).Errors.Concat(SymbolValidator.CheckMaps(part, symbols.GetValueOrDefault)).ToList();
        if (errors.Count > 0)
        {
            issues.Add(new("PART_INVALID", string.Join(" ", errors.Select(e => e.Message)), file));
            return null;
        }

        if (relative != ProjectLayout.PartPath(part.Id))
        {
            issues.Add(new("PART_PATH_MISMATCH", $"Part '{part.Id}' should be stored as {ProjectLayout.PartPath(part.Id)}.", file));
        }

        return part;
    }
}
