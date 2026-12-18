// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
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
    private readonly Dictionary<string, PlotFrame> _templates;
    private readonly Dictionary<string, TitleBlock> _titleBlocks;

    private LibraryStore(Dictionary<PartId, Part> parts, Dictionary<SymbolRef, LibrarySymbol> symbols, Dictionary<string, PlotFrame> templates, Dictionary<string, TitleBlock> titleBlocks, List<LibraryInfo> libraries, List<LibraryIssue> issues, Holders holders, List<AttributeDef> attributeDefs, List<FunctionDefinition> functionTypes, List<ProductGroup> productGroups, List<SymbolGroupLayer> symbolGroups)
    {
        _parts = parts;
        _symbols = symbols;
        _templates = templates;
        _titleBlocks = titleBlocks;
        AttributeDefs = attributeDefs;
        FunctionTypes = functionTypes;
        ProductGroups = productGroups;
        SymbolGroupLayers = symbolGroups;
        Libraries = libraries;
        Issues = issues;
        PartHolders = holders.Parts.ToDictionary(e => e.Key, e => (IReadOnlyList<string>)e.Value);
        SymbolHolders = holders.Symbols.ToDictionary(e => e.Key, e => (IReadOnlyList<string>)e.Value);
        PlotFrameHolders = holders.PlotFrames.ToDictionary(e => e.Key, e => (IReadOnlyList<string>)e.Value);
        TitleBlockHolders = holders.TitleBlocks.ToDictionary(e => e.Key, e => (IReadOnlyList<string>)e.Value);
    }

    /// <summary>Every library (by id, in priority order) that holds a valid copy of a part - the used one and the shadowed ones.</summary>
    public IReadOnlyDictionary<PartId, IReadOnlyList<string>> PartHolders { get; }

    /// <summary>Every library (by id, in priority order) that holds a valid copy of a symbol.</summary>
    public IReadOnlyDictionary<SymbolRef, IReadOnlyList<string>> SymbolHolders { get; }

    /// <summary>CR-34: every library (by id, in priority order) that holds a valid copy of a plot frame.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> PlotFrameHolders { get; }

    /// <summary>CR-35 step 7: every library (by id, in priority order) that holds a valid copy of a title block.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> TitleBlockHolders { get; }

    public IReadOnlyList<LibraryInfo> Libraries { get; }

    /// <summary>The attribute definitions of every library (CORE-B7), merged by key: the highest-priority library's wins.</summary>
    public IReadOnlyList<AttributeDef> AttributeDefs { get; }

    /// <summary>ADR 0023: the function types of every library, merged by id - the highest-priority library's wins.</summary>
    public IReadOnlyList<FunctionDefinition> FunctionTypes { get; }

    /// <summary>ADR 0023: the product groups of every library, merged by id - the highest-priority library's wins.</summary>
    public IReadOnlyList<ProductGroup> ProductGroups { get; }

    /// <summary>CR-40: each library's <c>symbol-groups.json</c>, in priority order.</summary>
    public IReadOnlyList<SymbolGroupLayer> SymbolGroupLayers { get; }

    public IReadOnlyList<LibraryIssue> Issues { get; }

    /// <summary>All parts, by id.</summary>
    public IEnumerable<Part> Parts => _parts.Values.OrderBy(p => p.Id);

    /// <summary>All symbols, by id.</summary>
    public IEnumerable<LibrarySymbol> Symbols => _symbols.Values.OrderBy(s => s.Id);

    /// <summary>CR-34: all plot frames, by id; each carries the library it came from.</summary>
    public IEnumerable<PlotFrame> PlotFrames => _templates.Values.OrderBy(t => t.Id, StringComparer.Ordinal);

    /// <summary>CR-35 step 7: all title blocks, by id; each carries the library it came from.</summary>
    public IEnumerable<TitleBlock> TitleBlocks => _titleBlocks.Values.OrderBy(t => t.Id, StringComparer.Ordinal);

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
        var holders = new Holders();
        foreach (var library in libraries)
        {
            LoadSymbols(library, symbols, issues, migrations, holders);
        }

        foreach (var library in libraries)
        {
            LoadParts(library, parts, symbols, issues, migrations, holders);
        }

        var templates = new Dictionary<string, PlotFrame>(StringComparer.Ordinal);
        foreach (var library in libraries)
        {
            LoadPlotFrames(library, templates, issues, migrations, holders);
        }

        var titleBlocks = new Dictionary<string, TitleBlock>(StringComparer.Ordinal);
        foreach (var library in libraries)
        {
            LoadTitleBlocks(library, titleBlocks, issues, migrations, holders);
        }

        var functionTypes = LoadVocabulary(libraries, issues, l => Directory.Exists(Path.Combine(l.Root, ProjectLayout.FunctionsFolder))
            ? Directory.EnumerateFiles(Path.Combine(l.Root, ProjectLayout.FunctionsFolder), "*.json").Order(StringComparer.Ordinal) : [],
            FunctionTypesFile.Read, t => t.Id, "FUNCTION_TYPES_INVALID");
        foreach (var type in functionTypes)
        {
            issues.AddRange(Dcad.Core.Library.FunctionTypes.Validate(type).Select(e => new LibraryIssue(e.Code, e.Message, e.Subject)));
        }

        CheckSymbolFunctions(symbols.Values, functionTypes, issues);
        var attributeDefs = LoadAttributeDefs(libraries, issues);
        foreach (var part in parts.Values)
        {
            issues.AddRange(Dcad.Core.Library.FunctionTypes.CheckPart(part, id => functionTypes.FirstOrDefault(t => t.Id == id), attributeDefs)
                .Select(e => new LibraryIssue(e.Code, e.Message, e.Subject)));
        }

        var productGroups = LoadVocabulary(libraries, issues, l => [Path.Combine(l.Root, ProjectLayout.ProductGroupsFile)],
            ProductGroupsFile.Read, g => g.Id, "PRODUCT_GROUPS_INVALID");
        var groups = new InMemoryPartCatalog([], productGroups: productGroups);
        issues.AddRange(Dcad.Core.Library.ProductGroups.Validate(groups).Select(e => new LibraryIssue(e.Code, e.Message, e.Subject)));
        if (productGroups.Count > 0)
        {
            issues.AddRange(parts.Values.SelectMany(p => PartKinds.Check(p, groups)).Select(e => new LibraryIssue(e.Code, e.Message, e.Subject)));
        }

        var symbolGroups = libraries.SelectMany(l => LoadVocabulary<SymbolGroupLayer, string?>(
            [l],
            issues,
            from => [Path.Combine(from.Root, ProjectLayout.SymbolGroupsFile)],
            (bytes, path) => [SymbolGroupsFile.Read(bytes, path) with { SourceLibrary = l.Id }],
            layer => layer.SourceLibrary,
            "SYMBOL_GROUPS_INVALID")).ToList();
        issues.AddRange(new SymbolGroups(symbolGroups).Problems.Select(e => new LibraryIssue(e.Code, e.Message, e.Subject)));
        return new LibraryStore(parts, symbols, templates, titleBlocks, libraries, issues, holders, attributeDefs, functionTypes, productGroups, symbolGroups);
    }

    /// <summary>ADR 0023: function types or product groups of every library, the first library's copy of an id kept.</summary>
    private static List<T> LoadVocabulary<T, TKey>(
        List<LibraryInfo> libraries,
        List<LibraryIssue> issues,
        Func<LibraryInfo, IEnumerable<string>> files,
        Func<byte[], string, IReadOnlyList<T>> read,
        Func<T, TKey> key,
        string invalidCode)
    {
        var items = new List<T>();
        var seen = new HashSet<TKey>();
        foreach (var path in libraries.SelectMany(files).Where(File.Exists))
        {
            try
            {
                items.AddRange(read(File.ReadAllBytes(path), path).Where(item => seen.Add(key(item))));
            }
            catch (JsonException ex)
            {
                issues.Add(new(invalidCode, ex.Message, path));
            }
            catch (ProjectFormatException ex)
            {
                issues.Add(new(invalidCode, ex.Message, path));
            }
        }

        return items;
    }

    /// <summary>ADR 0023 §2: a symbol names a function type the libraries have, and its pins are that type's points by name.</summary>
    private static void CheckSymbolFunctions(IEnumerable<LibrarySymbol> symbols, List<FunctionDefinition> types, List<LibraryIssue> issues)
    {
        foreach (var symbol in symbols.Where(s => s.Function is not null))
        {
            var type = types.Concat(Dcad.Core.Library.FunctionTypes.BuiltIn).FirstOrDefault(t => t.Id == symbol.Function);
            if (type is null)
            {
                issues.Add(new("SYMBOL_FUNCTION_UNKNOWN", $"Symbol '{symbol.Id}' draws the function type '{symbol.Function}', which no library has.", $"symbol:{symbol.Id}"));
            }
            else if (!type.Accepts(symbol.Pins.Select(p => p.Id)))
            {
                issues.Add(new("SYMBOL_FUNCTION_POINTS", $"Symbol '{symbol.Id}' has the pins {string.Join(", ", symbol.Pins.Select(p => p.Id))}; its function type '{type.Id}' has the points {string.Join(", ", type.Points)}.", $"symbol:{symbol.Id}"));
            }
        }
    }

    private static List<AttributeDef> LoadAttributeDefs(List<LibraryInfo> libraries, List<LibraryIssue> issues)
    {
        var defs = new List<AttributeDef>();
        foreach (var library in libraries)
        {
            var path = Path.Combine(library.Root, ProjectLayout.AttributeDefsFile);
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                defs.AddRange(AttributeDefsFile.Read(File.ReadAllBytes(path), path).Where(d => defs.All(have => have.Key != d.Key)));
            }
            catch (JsonException ex)
            {
                issues.Add(new("ATTRIBUTE_DEFS_INVALID", ex.Message, path));
            }
            catch (ProjectFormatException ex)
            {
                issues.Add(new("ATTRIBUTE_DEFS_INVALID", ex.Message, path));
            }
        }

        return defs;
    }

    /// <summary>The <c>library.json</c> of one folder without loading its parts; null when it is missing or invalid.</summary>
    public static LibraryInfo? ReadInfo(string root, MigrationRunner? migrations = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        return ReadManifest(root, [], migrations ?? MigrationRunner.Default);
    }

    public bool TryGetPart(PartId id, [NotNullWhen(true)] out Part? part) => _parts.TryGetValue(id, out part);

    public bool TryGetSymbol(SymbolRef id, [NotNullWhen(true)] out LibrarySymbol? symbol) => _symbols.TryGetValue(id, out symbol);

    public bool TryGetTemplate(string id, [NotNullWhen(true)] out PlotFrame? template) => _templates.TryGetValue(id, out template);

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

    private static void LoadParts(LibraryInfo library, Dictionary<PartId, Part> parts, Dictionary<SymbolRef, LibrarySymbol> symbols, List<LibraryIssue> issues, MigrationRunner migrations, Holders holders)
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

            Holders.Add(holders.Parts, part.Id, library.Id);

            if (!parts.TryAdd(part.Id, part) && parts[part.Id] with { SourceLibrary = null } != part with { SourceLibrary = null })
            {
                issues.Add(new(
                    "PART_SHADOWED",
                    $"Part '{part.Id}' differs from the copy in higher-priority library '{parts[part.Id].SourceLibrary}', which is used.",
                    file));
            }
        }
    }

    private static void LoadSymbols(LibraryInfo library, Dictionary<SymbolRef, LibrarySymbol> symbols, List<LibraryIssue> issues, MigrationRunner migrations, Holders holders)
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

            Holders.Add(holders.Symbols, symbol.Id, library.Id);

            if (!symbols.TryAdd(symbol.Id, symbol) && symbols[symbol.Id] with { SourceLibrary = null } != symbol with { SourceLibrary = null })
            {
                issues.Add(new(
                    "SYMBOL_SHADOWED",
                    $"Symbol '{symbol.Id}' differs from the copy in higher-priority library '{symbols[symbol.Id].SourceLibrary}', which is used.",
                    file));
            }
        }
    }

    private static void LoadPlotFrames(LibraryInfo library, Dictionary<string, PlotFrame> templates, List<LibraryIssue> issues, MigrationRunner migrations, Holders holders)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        var seenHere = new HashSet<string>(StringComparer.Ordinal);
        var files = new[] { ProjectLayout.PlotFramesFolder, ProjectLayout.LegacyTemplatesFolder }
            .Select(folder => Path.Combine(library.Root, folder))
            .Where(Directory.Exists)
            .SelectMany(root => Directory.EnumerateFiles(root, "*", options).Order(StringComparer.Ordinal));
        foreach (var file in files)
        {
            var relative = Path.GetRelativePath(library.Root, file).Replace(Path.DirectorySeparatorChar, '/');
            var template = ReadTemplate(library, file, relative, issues, migrations);
            if (template is null)
            {
                continue;
            }

            if (!seenHere.Add(template.Id))
            {
                issues.Add(new("FRAME_DUPLICATE", $"Plot frame '{template.Id}' is defined twice in library '{library.Id}'; the first file wins.", file));
                continue;
            }

            Holders.Add(holders.PlotFrames, template.Id, library.Id);
            if (!templates.TryAdd(template.Id, template) && templates[template.Id] with { SourceLibrary = null } != template with { SourceLibrary = null })
            {
                issues.Add(new(
                    "FRAME_SHADOWED",
                    $"Plot frame '{template.Id}' differs from the copy in higher-priority library '{templates[template.Id].SourceLibrary}', which is used.",
                    file));
            }
        }
    }

    private static void LoadTitleBlocks(LibraryInfo library, Dictionary<string, TitleBlock> blocks, List<LibraryIssue> issues, MigrationRunner migrations, Holders holders)
    {
        var root = Path.Combine(library.Root, ProjectLayout.TitleBlocksFolder);
        if (!Directory.Exists(root))
        {
            return;
        }

        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        var seenHere = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(root, "*", options).Order(StringComparer.Ordinal))
        {
            var relative = Path.GetRelativePath(library.Root, file).Replace(Path.DirectorySeparatorChar, '/');
            var block = ReadTitleBlock(library, file, relative, issues, migrations);
            if (block is null)
            {
                continue;
            }

            if (!seenHere.Add(block.Id))
            {
                issues.Add(new("TITLEBLOCK_DUPLICATE", $"Title block '{block.Id}' is defined twice in library '{library.Id}'; the first file wins.", file));
                continue;
            }

            Holders.Add(holders.TitleBlocks, block.Id, library.Id);
            if (!blocks.TryAdd(block.Id, block) && blocks[block.Id] with { SourceLibrary = null } != block with { SourceLibrary = null })
            {
                issues.Add(new(
                    "TITLEBLOCK_SHADOWED",
                    $"Title block '{block.Id}' differs from the copy in higher-priority library '{blocks[block.Id].SourceLibrary}', which is used.",
                    file));
            }
        }
    }

    private static TitleBlock? ReadTitleBlock(LibraryInfo library, string file, string relative, List<LibraryIssue> issues, MigrationRunner migrations)
    {
        if (ProjectLayout.Classify(relative) != ProjectFileKind.TitleBlock)
        {
            issues.Add(new("FILE_IGNORED", "Not a title block file (expected titleblocks/<namespace>/<name>.json).", file));
            return null;
        }

        if (new FileInfo(file).Length > ProjectFormat.MaxFileBytes)
        {
            issues.Add(new("TITLEBLOCK_TOO_LARGE", "File is too large.", file));
            return null;
        }

        TitleBlock block;
        try
        {
            block = TitleBlockFile.Read(File.ReadAllBytes(file), relative, migrations);
        }
        catch (ProjectFormatException ex)
        {
            issues.Add(new("TITLEBLOCK_INVALID", ex.Message, file));
            return null;
        }

        var errors = FrameValidator.Validate(block, forLibrary: true);
        if (errors.Count > 0)
        {
            issues.Add(new("TITLEBLOCK_INVALID", string.Join(" ", errors.Select(e => e.Message)), file));
            return null;
        }

        if (relative != ProjectLayout.TitleBlockPath(block.Id))
        {
            issues.Add(new("TITLEBLOCK_PATH_MISMATCH", $"Title block '{block.Id}' should be stored as {ProjectLayout.TitleBlockPath(block.Id)}.", file));
        }

        return block with { SourceLibrary = library.Id };
    }

    private static PlotFrame? ReadTemplate(LibraryInfo library, string file, string relative, List<LibraryIssue> issues, MigrationRunner migrations)
    {
        if (ProjectLayout.Classify(relative) != ProjectFileKind.PlotFrame)
        {
            issues.Add(new("FILE_IGNORED", "Not a template file (expected templates/<namespace>/<name>.json).", file));
            return null;
        }

        if (new FileInfo(file).Length > ProjectFormat.MaxFileBytes)
        {
            issues.Add(new("FRAME_TOO_LARGE", "File is too large.", file));
            return null;
        }

        PlotFrame template;
        try
        {
            template = PlotFrameFile.Read(File.ReadAllBytes(file), relative, migrations) with { SourceLibrary = library.Id };
        }
        catch (ProjectFormatException ex)
        {
            issues.Add(new("FRAME_INVALID", ex.Message, file));
            return null;
        }

        var errors = FrameValidator.Validate(template, forLibrary: true);
        if (errors.Count > 0)
        {
            issues.Add(new("FRAME_INVALID", string.Join(" ", errors.Select(e => e.Message)), file));
            return null;
        }

        if (relative != ProjectLayout.PlotFramePath(template.Id))
        {
            issues.Add(new("FRAME_PATH_MISMATCH", $"Plot frame '{template.Id}' should be stored as {ProjectLayout.PlotFramePath(template.Id)}.", file));
        }

        return template;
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

        var errors = PartValidator.Validate(part).Errors.Concat(SymbolValidator.CheckFunctions(part, symbols.GetValueOrDefault)).ToList();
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

    private sealed class Holders
    {
        public Dictionary<PartId, List<string>> Parts { get; } = [];

        public Dictionary<SymbolRef, List<string>> Symbols { get; } = [];

        public Dictionary<string, List<string>> PlotFrames { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, List<string>> TitleBlocks { get; } = new(StringComparer.Ordinal);

        public static void Add<TKey>(Dictionary<TKey, List<string>> map, TKey id, string library)
            where TKey : notnull
        {
            if (!map.TryGetValue(id, out var list))
            {
                map[id] = list = [];
            }

            list.Add(library);
        }
    }
}
