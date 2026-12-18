// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands.Extensions;

namespace Dcad.IO.Project;

/// <summary>
/// Names inside a <c>.dcad</c> project folder (docs/05-file-format.md section 1). Paths are relative and use
/// <c>/</c>; files are named by stable ids so renaming a sheet or harness never renames a file.
/// </summary>
public static class ProjectLayout
{
    public const string ProjectFile = "project.json";
    public const string DevicesFile = "devices.json";
    public const string WiresFile = "wires.json";
    public const string CablesFile = "cables.json";
    public const string NetworksFile = "networks.json";

    /// <summary>ADR 0023 §3: the project's copies of the function types it uses (a library keeps its own in <c>functions/</c>).</summary>
    public const string ProjectFunctionsFile = "functions.json";
    public const string SheetsFolder = "sheets";
    public const string HarnessesFolder = "harnesses";
    public const string PartsFolder = "parts";
    public const string SymbolsFolder = "symbols";

    /// <summary>CR-34: the plot frames of a library, <c>plotframes/&lt;namespace&gt;/&lt;name&gt;.json</c> (a project keeps its own in project.json).</summary>
    public const string PlotFramesFolder = "plotframes";

    /// <summary>CR-35 step 7: the title blocks of a library, <c>titleblocks/&lt;namespace&gt;/&lt;name&gt;.json</c> (a plot frame keeps copies).</summary>
    public const string TitleBlocksFolder = "titleblocks";

    /// <summary>CR-35: where a library kept its plot frames while they were page templates (CR-34); still read, never written.</summary>
    public const string LegacyTemplatesFolder = "templates";

    public const string ExtFolder = "ext";
    public const string BackupFolder = ".backup";
    public const string AutosaveFolder = ".autosave";
    public const string SaveMarkerFile = ".saving";
    public const string GitIgnoreFile = ".gitignore";
    public const string LibraryManifestFile = "library.json";

    /// <summary>The attribute definitions of a library (CORE-B7, PE-09), at its root.</summary>
    public const string AttributeDefsFile = "properties.json";

    /// <summary>ADR 0023: the function types of a library, one file per namespace (<c>functions/dcad.json</c>).</summary>
    public const string FunctionsFolder = "functions";

    /// <summary>ADR 0023: the product groups of a library, at its root.</summary>
    public const string ProductGroupsFile = "product-groups.json";

    /// <summary>CR-40: how a library arranges the symbols in lists, at its root.</summary>
    public const string SymbolGroupsFile = "symbol-groups.json";

    private const string JsonExtension = ".json";

    public static string SheetPath(SheetId id) => $"{SheetsFolder}/{id}{JsonExtension}";

    public static string HarnessPath(HarnessId id) => $"{HarnessesFolder}/{id}{JsonExtension}";

    /// <summary><c>parts/&lt;manufacturer&gt;/&lt;mpn&gt;.json</c>; names Windows cannot store are wrapped in <c>~</c>.</summary>
    public static string PartPath(PartId id) => $"{PartsFolder}/{Slug(id.Manufacturer)}/{Slug(id.Mpn)}{JsonExtension}";

    /// <summary><c>symbols/&lt;namespace&gt;/&lt;id&gt;.json</c>; names Windows cannot store are wrapped in <c>~</c>.</summary>
    public static string SymbolPath(SymbolRef id) => $"{SymbolsFolder}/{Slug(id.Namespace)}/{Slug(id.Id)}{JsonExtension}";

    /// <summary><c>plotframes/&lt;namespace&gt;/&lt;name&gt;.json</c> of a library plot frame id (<c>namespace/name</c>).</summary>
    public static string PlotFramePath(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        var parts = id.Split('/');
        return parts.Length == 2 ? $"{PlotFramesFolder}/{Slug(parts[0])}/{Slug(parts[1])}{JsonExtension}" : $"{PlotFramesFolder}/{Slug(id)}{JsonExtension}";
    }

    /// <summary><c>titleblocks/&lt;namespace&gt;/&lt;name&gt;.json</c> of a library title block id (<c>namespace/name</c>).</summary>
    public static string TitleBlockPath(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        var parts = id.Split('/');
        return parts.Length == 2 ? $"{TitleBlocksFolder}/{Slug(parts[0])}/{Slug(parts[1])}{JsonExtension}" : $"{TitleBlocksFolder}/{Slug(id)}{JsonExtension}";
    }

    /// <summary>Path of a plugin-owned file (<see cref="Core.Model.ProjectDocument.ExtFiles"/> key).</summary>
    public static string ExtFilePath(string extFile) => $"{ExtFolder}/{extFile}";

    /// <summary>
    /// A portable file name for a part id segment. Part ids never contain <c>~</c>, so wrapping reserved names
    /// (<c>nul</c> → <c>~nul~</c>) keeps the mapping one-to-one.
    /// </summary>
    public static string Slug(string name) => PortableFileNames.IsReserved(name) ? $"~{name}~" : name;

    /// <summary>What a relative path inside a project folder holds; <see cref="ProjectFileKind.None"/> for anything dcad does not own.</summary>
    public static ProjectFileKind Classify(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        switch (path)
        {
            case ProjectFile: return ProjectFileKind.Project;
            case DevicesFile: return ProjectFileKind.Devices;
            case WiresFile: return ProjectFileKind.Wires;
            case CablesFile: return ProjectFileKind.Cables;
            case NetworksFile: return ProjectFileKind.Networks;
            case ProjectFunctionsFile: return ProjectFileKind.FunctionTypes;
            case ProductGroupsFile: return ProjectFileKind.ProductGroups;
        }

        var segments = path.Split('/');
        if (segments.Any(s => s.Length == 0 || s[0] == '.') || !path.EndsWith(JsonExtension, StringComparison.Ordinal))
        {
            return ProjectFileKind.None;
        }

        return segments switch
        {
            [SheetsFolder, _] => ProjectFileKind.Sheet,
            [HarnessesFolder, _] => ProjectFileKind.Harness,
            [PartsFolder, _, _] => ProjectFileKind.Part,
            [SymbolsFolder, _, _] => ProjectFileKind.Symbol,
            [PlotFramesFolder, _, _] or [LegacyTemplatesFolder, _, _] => ProjectFileKind.PlotFrame,
            [TitleBlocksFolder, _, _] => ProjectFileKind.TitleBlock,
            [ExtFolder, ..] when ExtensionKeys.IsValidFilePath(path[(ExtFolder.Length + 1)..]) => ProjectFileKind.Extension,
            _ => ProjectFileKind.None,
        };
    }
}
