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

    /// <summary>ADR 0023 §2: the product group the part belongs to, which gives its kind, tag prefix and technical-data fields.</summary>
    public required ProductGroupId Group { get; init; }

    /// <summary>Capital letters a new device of this part starts its tag with (<c>R</c> for R1, R2); null = the group's (SF-09).</summary>
    public string? TagPrefix { get; init; }

    /// <summary>
    /// The symbols for which this part is what placing the symbol alone creates (ADR 0020 §3, MD-11). Any part may
    /// claim a symbol, a template or a real one; the first in catalog priority wins.
    /// </summary>
    public ValueList<SymbolRef> DefaultFor { get; init; } = [];

    /// <summary>Makes the part a template that takes a value and derives parts from it (SF-05); null = an ordinary part.</summary>
    public PartTemplate? Template { get; init; }

    /// <summary>The template this part was made from by <see cref="PartTemplates.Derive"/> (it may be absent from the project).</summary>
    public PartId? DerivedFrom { get; init; }

    /// <summary>ADR 0023 §2: the technical data by property id (rated current, voltage …), numbers in their quantity's base unit (CR-19).</summary>
    public ValueDictionary<string, string> Properties { get; init; } = ValueDictionary<string, string>.Empty;

    /// <summary>
    /// ADR 0023 §2 (CR-19): the part's own extra fields - definitions for property ids no library definition has (a name, a
    /// kind and, for a number, a quantity). A library definition of the same id wins (<see cref="PartAttributes.DefinitionOf"/>).
    /// </summary>
    public ValueList<AttributeDef> FreeProperties { get; init; } = [];

    /// <summary>
    /// CR-19: the text fields a symbol of this part shows when placed, besides the tag, the value and the pin numbers
    /// (<c>description</c>, <c>attr:ratedCurrent</c>, …); a placed symbol may show or hide any of them on its own.
    /// </summary>
    public ValueList<string> ShownTexts { get; init; } = [];

    /// <summary>
    /// CR-21: how the texts of this part's symbols look, by field (<c>tag</c>, <c>attr:power</c>) or by kind
    /// (<see cref="Model.TextField.Kinds"/>: every pin number, every property); a field's own entry wins over its kind's. A
    /// placed symbol's own style wins over both (<see cref="Model.SymbolTextFields.StyleOf"/>).
    /// </summary>
    public ValueDictionary<string, Model.TextStyle> TextStyles { get; init; } = ValueDictionary<string, Model.TextStyle>.Empty;

    /// <summary>ADR 0023 §2: the part's connection points - ports and their pins, the maker's names.</summary>
    public ValueList<PortDef> ConnectionPoints { get; init; } = [];

    public ValueList<InternalLink> InternalLinks { get; init; } = [];

    public DynamicLinkRule DynamicLinks { get; init; }

    /// <summary>ADR 0023 §2: the functions the part has (EPLAN's function templates); a part with none is drawn by the generator.</summary>
    public ValueList<PartFunction> Functions { get; init; } = [];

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

    public PortDef? FindPort(string portId) => ConnectionPoints.FirstOrDefault(p => p.Id == portId);
}
