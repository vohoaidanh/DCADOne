// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>
/// A drawing shared by many parts (ADR 0018): it knows nothing about them. A part says which of its pins each
/// symbol pin is through a <see cref="PartFunction"/>.
/// </summary>
public sealed record LibrarySymbol
{
    public required SymbolRef Id { get; init; }

    public string Description { get; init; } = string.Empty;

    /// <summary>Display names by language code (<c>en</c>, <c>vi</c>); for listing and searching only (CORE-F1).</summary>
    public ValueDictionary<string, string> Names { get; init; } = ValueDictionary<string, string>.Empty;

    /// <summary>ADR 0023: the function type the symbol draws (<c>dcad/coil</c>); its pins are the type's points in order. Null
    /// until every symbol names one (step P2).</summary>
    public FunctionTypeId? Function { get; init; }

    /// <summary>What kind of thing the symbol draws, for filtering a list; null = not stated (listed as generic).</summary>
    public ProductGroupId? Category { get; init; }

    /// <summary>Words a user may type that the name does not hold.</summary>
    public ValueList<string> Keywords { get; init; } = [];

    /// <summary>False keeps the symbol out of the Symbols tab (it is placed by a dedicated command).</summary>
    public bool Palette { get; init; } = true;

    public ValueList<Primitive> Graphics { get; init; } = [];

    public ValueList<LibrarySymbolPin> Pins { get; init; } = [];

    public ValueList<SymbolAnchor> Anchors { get; init; } = [];

    /// <summary>
    /// MD-14: the I/O kind this symbol stands for - its first required pin's kind - or null when it is not an I/O
    /// symbol. The one rule for "is an I/O symbol" (placing, joining, the device tree); derived, never stored.
    /// </summary>
    public IoKind? IoKind => Pins.FirstOrDefault(p => !p.Optional)?.IoKind;

    /// <summary>Incremented on every saved change (update detection, ADR 0012).</summary>
    public int Revision { get; init; } = 1;

    /// <summary>Library the symbol was copied from (project-embedded copies only).</summary>
    public string? SourceLibrary { get; init; }

    /// <summary>The name to list: the language's, else English, else the description, else the id's last part (SF-01).</summary>
    public string DisplayName(string language)
    {
        ArgumentNullException.ThrowIfNull(language);
        if (Names.TryGetValue(language, out var name) && name.Length > 0)
        {
            return name;
        }

        if (Names.TryGetValue("en", out var english) && english.Length > 0)
        {
            return english;
        }

        return Description.Length > 0 ? Description : Id.Id;
    }
}
