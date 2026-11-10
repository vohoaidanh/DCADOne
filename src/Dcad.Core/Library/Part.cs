// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>A library part: the *type* of something (a relay part number, a connector housing).</summary>
public sealed record Part
{
    public required PartId Id { get; init; }

    public required string Manufacturer { get; init; }

    public required string Mpn { get; init; }

    public string Description { get; init; } = string.Empty;

    public required PartCategory Category { get; init; }

    /// <summary>Capital letters a new device of this part starts its tag with (<c>R</c> for R1, R2); null = the category's (SF-09).</summary>
    public string? TagPrefix { get; init; }

    /// <summary>Makes the part the starting point of symbol-first drawing for some symbols (SF-03); null = an ordinary part.</summary>
    public PartTemplate? Template { get; init; }

    /// <summary>The template this part was made from by <see cref="PartTemplates.Derive"/> (it may be absent from the project).</summary>
    public PartId? DerivedFrom { get; init; }

    /// <summary>Category-specific attributes (rated current, voltage, power...).</summary>
    public ValueDictionary<string, string> Attributes { get; init; } = ValueDictionary<string, string>.Empty;

    public ValueList<PortDef> Ports { get; init; } = [];

    public ValueList<InternalLink> InternalLinks { get; init; } = [];

    public DynamicLinkRule DynamicLinks { get; init; }

    /// <summary>The part's own drawings; a role here wins over <see cref="SymbolMaps"/>.</summary>
    public ValueList<SymbolDef> Symbols { get; init; } = [];

    /// <summary>Roles drawn by library symbols (ADR 0018).</summary>
    public ValueList<SymbolMap> SymbolMaps { get; init; } = [];

    public Provenance? Provenance { get; init; }

    public Completeness Completeness { get; init; }

    /// <summary>Incremented on every saved change (update detection, ADR 0012).</summary>
    public int Revision { get; init; } = 1;

    /// <summary>Library the part was copied from (project-embedded copies only).</summary>
    public string? SourceLibrary { get; init; }

    public ConnectorHousingData? Housing { get; init; }

    public TerminalData? Terminal { get; init; }

    public SealData? Seal { get; init; }

    public WireTypeData? WireType { get; init; }

    public CableData? Cable { get; init; }

    public MechanicalData? Mechanical { get; init; }

    /// <summary>Plugin extension data: key <c>pluginId.type</c> to compact JSON text (ADR 0013).</summary>
    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;

    public PortDef? FindPort(string portId) => Ports.FirstOrDefault(p => p.Id == portId);

    /// <summary>The part's own symbol only; drawing a role goes through <see cref="Model.SymbolResolver"/>.</summary>
    public SymbolDef? FindSymbol(string symbolId) => Symbols.FirstOrDefault(s => s.Id == symbolId);
}
