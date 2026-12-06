// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// The whole project as one immutable snapshot (ADR 0005). Every edit produces a new snapshot through an
/// <c>IDocumentCommand</c>; derived data (nets, routes, DRC) is never stored here.
/// </summary>
public sealed record ProjectDocument
{
    public const int CurrentFormatVersion = 1;

    public required ProjectMeta Meta { get; init; }

    public ProjectSettings Settings { get; init; } = new();

    public ValueDictionary<string, Location> Locations { get; init; } = ValueDictionary<string, Location>.Empty;

    public ValueDictionary<string, ColorDefinition> ColorTable { get; init; } = ValueDictionary<string, ColorDefinition>.Empty;

    public ValueDictionary<DeviceId, Device> Devices { get; init; } = ValueDictionary<DeviceId, Device>.Empty;

    public ValueDictionary<WireId, Wire> Wires { get; init; } = ValueDictionary<WireId, Wire>.Empty;

    public ValueDictionary<CableId, Cable> Cables { get; init; } = ValueDictionary<CableId, Cable>.Empty;

    public ValueDictionary<NetworkId, BusNetwork> Networks { get; init; } = ValueDictionary<NetworkId, BusNetwork>.Empty;

    public ValueDictionary<SheetId, Sheet> Sheets { get; init; } = ValueDictionary<SheetId, Sheet>.Empty;

    public ValueDictionary<string, PlotFrame> PlotFrames { get; init; } = ValueDictionary<string, PlotFrame>.Empty;

    public ValueDictionary<HarnessId, Harness> Harnesses { get; init; } = ValueDictionary<HarnessId, Harness>.Empty;

    public ValueDictionary<TopologyId, Topology> Topologies { get; init; } = ValueDictionary<TopologyId, Topology>.Empty;

    public ValueDictionary<string, VariantOption> Options { get; init; } = ValueDictionary<string, VariantOption>.Empty;

    public ValueDictionary<string, VariantConfiguration> Configurations { get; init; } = ValueDictionary<string, VariantConfiguration>.Empty;

    public ValueList<Revision> Revisions { get; init; } = [];

    /// <summary>Custom parts and embedded copies of used library parts (ADR 0012).</summary>
    public ValueDictionary<PartId, Part> LocalParts { get; init; } = ValueDictionary<PartId, Part>.Empty;

    /// <summary>Embedded copies of the library symbols the local parts use (ADR 0018).</summary>
    public ValueDictionary<SymbolRef, LibrarySymbol> LocalSymbols { get; init; } = ValueDictionary<SymbolRef, LibrarySymbol>.Empty;

    /// <summary>ADR 0023 §3: embedded copies of the function types the project's parts and devices use, so it opens with no library.</summary>
    public ValueDictionary<FunctionTypeId, FunctionDefinition> LocalFunctionTypes { get; init; } = ValueDictionary<FunctionTypeId, FunctionDefinition>.Empty;

    /// <summary>ADR 0023 §3: embedded copies of the product groups the project's parts are in, with the groups above them.</summary>
    public ValueDictionary<ProductGroupId, ProductGroup> LocalProductGroups { get; init; } = ValueDictionary<ProductGroupId, ProductGroup>.Empty;

    /// <summary>
    /// Plugin-owned collections stored under <c>ext/</c> in the project folder (ADR 0013), keyed by the path
    /// below <c>ext/</c> (<c>pluginId/name.json</c>, see <see cref="Commands.Extensions.ExtensionKeys.IsValidFilePath"/>);
    /// values are compact JSON. Kept even when the owning plugin is not installed.
    /// </summary>
    public ValueDictionary<string, string> ExtFiles { get; init; } = ValueDictionary<string, string>.Empty;

    /// <summary>A new project with default locations, IEC 60757 colors and ISO sheet templates.</summary>
    public static ProjectDocument Create(string name, DateTimeOffset createdAt) =>
        new()
        {
            Meta = new ProjectMeta { Name = name, CreatedAt = createdAt },
            Locations = DefaultLocations.All,
            ColorTable = ColorPresets.Iec60757,
            PlotFrames = PlotFrameDefaults.All,
        };
}
