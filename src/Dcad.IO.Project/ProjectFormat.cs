// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using System.Text.Json.Nodes;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands.Extensions;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using Dcad.IO.Project.Dto;
using Dcad.IO.Project.Json;
using Dcad.IO.Project.Library;
using Dcad.IO.Project.Mapping;

namespace Dcad.IO.Project;

/// <summary>
/// Converts a <see cref="ProjectDocument"/> to and from the files of a project folder, in memory
/// (docs/05-file-format.md). Writing is deterministic: the same document always yields the same bytes.
/// </summary>
public static class ProjectFormat
{
    /// <summary>Files larger than this are refused (untrusted input, docs/11-agent-guide.md rule 15).</summary>
    public const int MaxFileBytes = 64 * 1024 * 1024;

    /// <summary>All files of the project, keyed by relative path, in ordinal path order.</summary>
    /// <exception cref="InvalidOperationException">The document holds data no file can represent (orphan topology, unsafe ext path).</exception>
    public static IReadOnlyDictionary<string, byte[]> Serialize(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [ProjectLayout.ProjectFile] = DcadJson.Serialize(ProjectFileMapper.ToDto(document)),
            [ProjectLayout.DevicesFile] = DcadJson.Serialize(DeviceMapper.ToDto(document)),
            [ProjectLayout.WiresFile] = DcadJson.Serialize(WireMapper.ToDto(document)),
            [ProjectLayout.CablesFile] = DcadJson.Serialize(WireMapper.CablesToDto(document)),
            [ProjectLayout.NetworksFile] = DcadJson.Serialize(WireMapper.NetworksToDto(document)),
            [ProjectLayout.ProjectFunctionsFile] = DcadJson.Serialize(FunctionTypesFile.ToDto(document.LocalFunctionTypes.Values)),
            [ProjectLayout.ProductGroupsFile] = DcadJson.Serialize(ProductGroupsFile.ToDto(document.LocalProductGroups.Values)),
        };

        foreach (var sheet in document.Sheets.Values)
        {
            files.Add(ProjectLayout.SheetPath(sheet.Id), DcadJson.Serialize(SheetMapper.ToDto(sheet)));
        }

        foreach (var harness in document.Harnesses.Values)
        {
            var topology = document.Topologies.TryGetValue(harness.TopologyId, out var t)
                ? t
                : throw new InvalidOperationException($"Harness {harness.Tag} has no topology '{harness.TopologyId}'.");
            files.Add(ProjectLayout.HarnessPath(harness.Id), DcadJson.Serialize(HarnessMapper.ToDto(harness, topology)));
        }

        var owned = document.Harnesses.Values.Select(h => h.TopologyId).ToHashSet();
        foreach (var orphan in document.Topologies.Keys.Where(id => !owned.Contains(id)))
        {
            throw new InvalidOperationException($"Topology '{orphan}' does not belong to a harness and cannot be saved.");
        }

        foreach (var part in document.LocalParts.Values)
        {
            files.Add(ProjectLayout.PartPath(part.Id), DcadJson.Serialize(PartMapper.ToDto(part)));
        }

        foreach (var symbol in document.LocalSymbols.Values)
        {
            files.Add(ProjectLayout.SymbolPath(symbol.Id), DcadJson.Serialize(SymbolMapper.ToDto(symbol)));
        }

        foreach (var (path, json) in document.ExtFiles)
        {
            if (!ExtensionKeys.IsValidFilePath(path))
            {
                throw new InvalidOperationException($"'{path}' is not a safe extension file path.");
            }

            files.Add(ProjectLayout.ExtFilePath(path), DcadJson.Serialize(Map.Element(json)));
        }

        return files;
    }

    /// <summary>Reads a project from its files (relative path → bytes). Unknown paths are ignored and reported.</summary>
    /// <exception cref="ProjectFormatException">A file is missing, malformed or inconsistent.</exception>
    /// <exception cref="ProjectVersionException">The project was written by a newer dcad.</exception>
    public static ProjectLoadResult Deserialize(IReadOnlyDictionary<string, byte[]> files, ProjectReadOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        options ??= ProjectReadOptions.Default;
        var issues = new List<ProjectIssue>();
        var versioned = new SortedDictionary<string, JsonNode>(StringComparer.Ordinal);
        var extFiles = new List<KeyValuePair<string, string>>();
        var legacy = false;
        foreach (var (path, bytes) in files.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            var kind = ProjectLayout.Classify(path);
            if (kind == ProjectFileKind.None)
            {
                issues.Add(new ProjectIssue(ProjectIssueSeverity.Warning, "FILE_IGNORED", "File is not part of the project format and was ignored.", path));
                continue;
            }

            if (kind == ProjectFileKind.Extension)
            {
                extFiles.Add(new(path[(ProjectLayout.ExtFolder.Length + 1)..], DcadJson.Normalize(ParseAny(path, bytes))));
            }
            else
            {
                var node = Parse(path, bytes);
                legacy |= Library.LegacyPlotFrames.Upgrade(path, node);
                versioned.Add(path, node);
            }
        }

        if (!versioned.ContainsKey(ProjectLayout.ProjectFile))
        {
            throw new ProjectFormatException(ProjectLayout.ProjectFile, "The project file is missing.", null);
        }

        var originalVersion = options.Migrations.Migrate(versioned);
        var reader = new FileReader(files, versioned, migrated: originalVersion != options.Migrations.CurrentVersion, fromNodes: legacy);
        if (reader.Migrated)
        {
            issues.Add(new ProjectIssue(
                ProjectIssueSeverity.Info,
                "PROJECT_MIGRATED",
                $"Upgraded from format version {originalVersion} to {options.Migrations.CurrentVersion}; saving writes the new version.",
                ProjectLayout.ProjectFile));
        }

        var document = Read(reader, versioned.Keys) with { ExtFiles = ValueDictionary.Create(extFiles) };
        issues.AddRange(DocumentValidator.Validate(document, options.Catalog)
            .Select(e => new ProjectIssue(ProjectIssueSeverity.Error, e.Code, e.Message, e.Subject)));
        var plugins = ExtensionInventory.PluginIds(document);
        issues.AddRange(plugins.Select(id => new ProjectIssue(
            ProjectIssueSeverity.Info,
            "EXT_PLUGIN_DATA",
            $"The project contains data of plugin '{id}'; it is kept unchanged even if the plugin is not installed.",
            id)));
        return new ProjectLoadResult(document, issues, originalVersion, plugins);
    }

    /// <summary>Parses a dcad file, which must hold a JSON value other than <c>null</c>.</summary>
    internal static JsonNode Parse(string path, byte[] bytes) =>
        ParseAny(path, bytes) ?? throw new ProjectFormatException(path, "The file contains only 'null'.", null);

    /// <summary>Parses any JSON file (plugin files may hold <c>null</c>).</summary>
    internal static JsonNode? ParseAny(string path, byte[] bytes)
    {
        if (bytes.Length > MaxFileBytes)
        {
            throw new ProjectFormatException(path, $"File is larger than {MaxFileBytes / (1024 * 1024)} MiB.", null);
        }

        try
        {
            return DcadJson.Parse(bytes);
        }
        catch (JsonException ex)
        {
            throw ProjectFormatException.FromJson(path, ex);
        }
    }

    private static ProjectDocument Read(FileReader reader, IEnumerable<string> paths)
    {
        var document = reader.Read<ProjectFileDto, ProjectDocument>(ProjectLayout.ProjectFile, ProjectFileMapper.FromDto);
        var sheets = new List<(string Path, Sheet Value)>();
        var harnesses = new List<(string Path, Harness Value)>();
        var topologies = new List<(string Path, Topology Value)>();
        var parts = new List<(string Path, Part Value)>();
        var symbols = new List<(string Path, LibrarySymbol Value)>();
        foreach (var path in paths)
        {
            switch (ProjectLayout.Classify(path))
            {
                case ProjectFileKind.Devices:
                    document = document with { Devices = reader.Read<DevicesFileDto, ValueDictionary<DeviceId, Device>>(path, DeviceMapper.FromDto) };
                    break;
                case ProjectFileKind.Wires:
                    document = document with { Wires = reader.Read<WiresFileDto, ValueDictionary<WireId, Wire>>(path, WireMapper.FromDto) };
                    break;
                case ProjectFileKind.Cables:
                    document = document with { Cables = reader.Read<CablesFileDto, ValueDictionary<CableId, Cable>>(path, WireMapper.CablesFromDto) };
                    break;
                case ProjectFileKind.Networks:
                    document = document with { Networks = reader.Read<NetworksFileDto, ValueDictionary<NetworkId, BusNetwork>>(path, WireMapper.NetworksFromDto) };
                    break;
                case ProjectFileKind.FunctionTypes:
                    document = document with
                    {
                        LocalFunctionTypes = Map.Index(reader.Read<FunctionTypesFileDto, IReadOnlyList<FunctionDefinition>>(path, FunctionTypesFile.FromDto), t => t.Id, "function type"),
                    };
                    break;
                case ProjectFileKind.ProductGroups:
                    document = document with
                    {
                        LocalProductGroups = Map.Index(reader.Read<ProductGroupsFileDto, IReadOnlyList<ProductGroup>>(path, ProductGroupsFile.FromDto), g => g.Id, "product group"),
                    };
                    break;
                case ProjectFileKind.Sheet:
                    sheets.Add((path, reader.Read<SheetFileDto, Sheet>(path, SheetMapper.FromDto)));
                    break;
                case ProjectFileKind.Harness:
                    var (harness, topology) = reader.Read<HarnessFileDto, (Harness, Topology)>(path, HarnessMapper.FromDto);
                    harnesses.Add((path, harness));
                    topologies.Add((path, topology));
                    break;
                case ProjectFileKind.Part:
                    parts.Add((path, reader.Read<PartFileDto, Part>(path, PartMapper.FromDto)));
                    break;
                case ProjectFileKind.Symbol:
                    symbols.Add((path, reader.Read<SymbolFileDto, LibrarySymbol>(path, SymbolMapper.FromDto)));
                    break;
            }
        }

        return document with
        {
            Sheets = Unique(sheets, s => s.Id, "sheet"),
            Harnesses = Unique(harnesses, h => h.Id, "harness"),
            Topologies = Unique(topologies, t => t.Id, "topology"),
            LocalParts = Unique(parts, p => p.Id, "part"),
            LocalSymbols = Unique(symbols, s => s.Id, "symbol"),
        };
    }

    /// <summary>Entities read from several files; the same id in two files is an error naming both files.</summary>
    private static ValueDictionary<TKey, T> Unique<TKey, T>(List<(string Path, T Value)> items, Func<T, TKey> key, string what)
        where TKey : notnull
    {
        var paths = new Dictionary<TKey, string>();
        foreach (var (path, value) in items)
        {
            if (!paths.TryAdd(key(value), path))
            {
                throw new ProjectFormatException(path, $"Duplicate {what} id '{key(value)}' (also in {paths[key(value)]}).", null);
            }
        }

        return ValueDictionary.FromValues(items.Select(i => i.Value), key);
    }

    /// <summary>Deserializes file DTOs: from the original bytes (exact line numbers) unless migrations changed the content.</summary>
    private sealed class FileReader(IReadOnlyDictionary<string, byte[]> bytes, IReadOnlyDictionary<string, JsonNode> nodes, bool migrated, bool fromNodes)
    {
        public bool Migrated => migrated;

        public TResult Read<TDto, TResult>(string path, Func<TDto, TResult> map)
            where TDto : class
        {
            try
            {
                var dto = migrated || fromNodes
                    ? nodes[path].Deserialize<TDto>(DcadJson.Options)
                    : JsonSerializer.Deserialize<TDto>(WithoutBom(bytes[path]), DcadJson.Options);
                return map(dto ?? throw new JsonException("The file is empty."));
            }
            catch (JsonException ex)
            {
                throw ProjectFormatException.FromJson(path, ex);
            }
            catch (Exception ex) when (ex is InvalidDataException or NotSupportedException)
            {
                throw new ProjectFormatException(path, ex.Message, ex);
            }
        }

        private static ReadOnlySpan<byte> WithoutBom(byte[] data) =>
            data.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]) ? data.AsSpan(3) : data;
    }
}
