// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.IO.Compression;
using System.Text.Json;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project.Dto;
using Dcad.IO.Project.Json;

namespace Dcad.IO.Project.Library;

/// <summary>What a package holds, read before anything is written (LB-33).</summary>
public sealed record PackageInfo(string Id, string Name, string? Version, int Parts, int Symbols)
{
    /// <summary>CR-34: the plot frames in the package.</summary>
    public int PlotFrames { get; init; }

    /// <summary>CR-35 step 7: the title blocks in the package.</summary>
    public int TitleBlocks { get; init; }
}

/// <summary>
/// <c>.dcadlib</c> (14-library-sharing.md §2, §4; LB-32, LB-33): a zip of a library folder - <c>library.json</c>, an
/// optional <c>properties.json</c>, <c>parts/</c>, <c>symbols/</c>, <c>plotframes/</c> and <c>titleblocks/</c>. Export writes every file in canonical form;
/// import checks the whole package first (no absolute path, no <c>..</c>, at most 20 000 entries and 200 MB unpacked,
/// every JSON file a valid manifest, part or symbol) and writes nothing when one check fails.
/// </summary>
public static class LibraryPackage
{
    public const string Extension = ".dcadlib";

    public const int MaxEntries = 20_000;

    public const long MaxUnpackedBytes = 200L * 1024 * 1024;

    /// <summary>Writes a package of <paramref name="parts"/> and <paramref name="symbols"/> under a manifest.</summary>
    /// <param name="vocabulary">ADR 0023: the library's function types and product groups as files (<see cref="VocabularyOf"/>).</param>
    public static void Export(Stream output, string id, string name, string? version, IEnumerable<Part> parts, IEnumerable<LibrarySymbol> symbols, byte[]? attributeDefs = null, IEnumerable<PlotFrame>? templates = null, IEnumerable<TitleBlock>? titleBlocks = null, IReadOnlyDictionary<string, byte[]>? vocabulary = null)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(symbols);
        if (!LibraryFolder.IsValidId(id))
        {
            throw new ArgumentException($"'{id}' is not a valid library id.", nameof(id));
        }

        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        var manifest = new LibraryManifestDto { FormatVersion = ProjectDocument.CurrentFormatVersion, Id = id, Name = name, Version = version ?? "0.1.0", License = "Proprietary" };
        Add(zip, ProjectLayout.LibraryManifestFile, DcadJson.Serialize(manifest));
        if (attributeDefs is not null)
        {
            Add(zip, ProjectLayout.AttributeDefsFile, attributeDefs);
        }

        foreach (var (path, bytes) in (vocabulary ?? new Dictionary<string, byte[]>()).OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            Add(zip, path, bytes);
        }

        foreach (var part in parts.OrderBy(p => p.Id))
        {
            Add(zip, ProjectLayout.PartPath(part.Id), PartFile.Write(part with { SourceLibrary = null }));
        }

        foreach (var symbol in symbols.OrderBy(s => s.Id))
        {
            Add(zip, ProjectLayout.SymbolPath(symbol.Id), SymbolFile.Write(symbol with { SourceLibrary = null }));
        }

        foreach (var template in (templates ?? []).OrderBy(t => t.Id, StringComparer.Ordinal))
        {
            Add(zip, ProjectLayout.PlotFramePath(template.Id), PlotFrameFile.Write(template));
        }

        foreach (var block in (titleBlocks ?? []).OrderBy(t => t.Id, StringComparer.Ordinal))
        {
            Add(zip, ProjectLayout.TitleBlockPath(block.Id), TitleBlockFile.Write(block));
        }
    }

    /// <summary>ADR 0023: the function type files (<c>functions/*.json</c>) and the product groups and symbol groups files of a library folder, by
    /// their path inside the library.</summary>
    public static IReadOnlyDictionary<string, byte[]> VocabularyOf(string libraryRoot)
    {
        ArgumentNullException.ThrowIfNull(libraryRoot);
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        var functions = Path.Combine(libraryRoot, ProjectLayout.FunctionsFolder);
        if (Directory.Exists(functions))
        {
            foreach (var file in Directory.EnumerateFiles(functions, "*.json"))
            {
                files[$"{ProjectLayout.FunctionsFolder}/{Path.GetFileName(file)}"] = File.ReadAllBytes(file);
            }
        }

        foreach (var name in new[] { ProjectLayout.ProductGroupsFile, ProjectLayout.SymbolGroupsFile })
        {
            var path = Path.Combine(libraryRoot, name);
            if (File.Exists(path))
            {
                files[name] = File.ReadAllBytes(path);
            }
        }

        return files;
    }

    /// <summary>Checks the whole package; the reason names the entry that failed (nothing is written).</summary>
    /// <exception cref="InvalidDataException">The package breaks a rule of 14 §4.</exception>
    public static PackageInfo Inspect(Stream package)
    {
        ArgumentNullException.ThrowIfNull(package);
        PackageInfo? info = null;
        Read(package, (_, _) => { }, i => info = i);
        return info!;
    }

    /// <summary>Checks the package, then writes it into the empty folder <paramref name="target"/> (made when missing).</summary>
    /// <exception cref="InvalidDataException">The package breaks a rule; nothing is written.</exception>
    /// <exception cref="IOException">The target is not empty.</exception>
    public static PackageInfo Extract(Stream package, string target)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(target);
        if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
        {
            throw new IOException($"The folder '{target}' is not empty.");
        }

        var files = new List<(string Path, byte[] Bytes)>();
        PackageInfo? info = null;
        Read(package, (path, bytes) => files.Add((path, bytes)), i => info = i);
        var root = Path.GetFullPath(target);
        foreach (var (path, bytes) in files)
        {
            var full = Path.GetFullPath(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"'{path}' leaves the target folder.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, bytes);
        }

        return info!;
    }

    // Every check first (the bytes are kept), then the files are handed over in order.
    private static void Read(Stream package, Action<string, byte[]> file, Action<PackageInfo> done)
    {
        ZipArchive zip;
        try
        {
            zip = new ZipArchive(package, ZipArchiveMode.Read, leaveOpen: true);
        }
        catch (InvalidDataException)
        {
            throw new InvalidDataException("The file is not a .dcadlib package (not a zip).");
        }

        using (zip)
        {
            if (zip.Entries.Count > MaxEntries)
            {
                throw new InvalidDataException($"The package has {zip.Entries.Count} entries; at most {MaxEntries} are read.");
            }

            var files = new List<(string Path, byte[] Bytes)>();
            long total = 0;
            LibraryManifestDto? manifest = null;
            var (parts, symbols, templates, titleBlocks) = (0, 0, 0, 0);
            foreach (var entry in zip.Entries)
            {
                var path = entry.FullName.Replace('\\', '/');
                if (path.EndsWith('/'))
                {
                    continue; // a folder entry
                }

                if (path.StartsWith('/') || Path.IsPathRooted(path) || path.Contains(':', StringComparison.Ordinal)
                    || path.Split('/').Any(segment => segment is ".." or "."))
                {
                    throw new InvalidDataException($"'{entry.FullName}' is not a relative path inside the package.");
                }

                total += entry.Length;
                if (total > MaxUnpackedBytes || entry.Length > MaxUnpackedBytes)
                {
                    throw new InvalidDataException($"The package unpacks to more than {MaxUnpackedBytes / (1024 * 1024)} MB (at '{path}').");
                }

                if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    continue; // only the library's JSON files are written
                }

                var bytes = ReadAll(entry, path);
                try
                {
                    switch (ProjectLayout.Classify(path))
                    {
                        case ProjectFileKind.Part:
                            PartFile.Read(bytes, path);
                            parts++;
                            break;
                        case ProjectFileKind.Symbol:
                            SymbolFile.Read(bytes, path);
                            symbols++;
                            break;
                        case ProjectFileKind.PlotFrame:
                            var template = PlotFrameFile.Read(bytes, path);
                            if (FrameValidator.Validate(template, forLibrary: true) is [var invalid, ..])
                            {
                                throw new InvalidDataException(invalid.Message);
                            }

                            templates++;
                            break;
                        case ProjectFileKind.TitleBlock:
                            var block = TitleBlockFile.Read(bytes, path);
                            if (FrameValidator.Validate(block, forLibrary: true) is [var wrong, ..])
                            {
                                throw new InvalidDataException(wrong.Message);
                            }

                            titleBlocks++;
                            break;
                        default:
                            if (path == ProjectLayout.LibraryManifestFile)
                            {
                                manifest = ProjectFormat.Parse(path, bytes).Deserialize<LibraryManifestDto>(DcadJson.Options) ?? throw new JsonException("The file is empty.");
                            }
                            else if (path == ProjectLayout.AttributeDefsFile)
                            {
                                AttributeDefsFile.Read(bytes, path);
                            }
                            else if (path == ProjectLayout.ProductGroupsFile)
                            {
                                ProductGroupsFile.Read(bytes, path);
                            }
                            else if (path == ProjectLayout.SymbolGroupsFile)
                            {
                                SymbolGroupsFile.Read(bytes, path);
                            }
                            else if (path.StartsWith(ProjectLayout.FunctionsFolder + "/", StringComparison.Ordinal) && path.Count(c => c == '/') == 1)
                            {
                                FunctionTypesFile.Read(bytes, path);
                            }
                            else
                            {
                                throw new InvalidDataException($"'{path}' is not a file of a library (library.json, properties.json, product-groups.json, symbol-groups.json, functions/, parts/, symbols/, plotframes/, titleblocks/).");
                            }

                            break;
                    }
                }
                catch (Exception ex) when (ex is JsonException or ProjectFormatException or FormatException or ArgumentException)
                {
                    throw new InvalidDataException($"'{path}': {ex.Message}", ex);
                }

                files.Add((path, bytes));
            }

            if (manifest is null || !LibraryFolder.IsValidId(manifest.Id))
            {
                throw new InvalidDataException($"The package has no valid {ProjectLayout.LibraryManifestFile}.");
            }

            foreach (var (path, bytes) in files)
            {
                file(path, bytes);
            }

            done(new PackageInfo(manifest.Id, manifest.Name, manifest.Version, parts, symbols) { PlotFrames = templates, TitleBlocks = titleBlocks });
        }
    }

    private static byte[] ReadAll(ZipArchiveEntry entry, string path)
    {
        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxUnpackedBytes)
            {
                throw new InvalidDataException($"'{path}' unpacks to more than its stated size.");
            }
        }

        return buffer.ToArray();
    }

    private static void Add(ZipArchive zip, string path, byte[] bytes)
    {
        var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
        using var stream = entry.Open();
        stream.Write(bytes);
    }
}
