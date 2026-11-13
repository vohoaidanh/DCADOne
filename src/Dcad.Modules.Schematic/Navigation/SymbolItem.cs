// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>One row of the Symbols tab, with its symbol preview (CR-07, Step S2).</summary>
public sealed class SymbolItem(LibrarySymbol symbol, string? defaultPart = null)
{
    private readonly Lazy<SymbolDef> _preview = new(() => new SymbolDef
    {
        Id = "symbol",
        Graphics = symbol.Graphics,
        PinAnchors = ValueList.From(symbol.Pins.Select(p => new SymbolPinAnchor(new LocalPinRef("P", p.Id), p.Position, p.Outward))),
        Anchors = symbol.Anchors,
    });

    public LibrarySymbol Symbol { get; } = symbol;

    public SymbolRef Id => Symbol.Id;

    /// <summary>The name in the UI language, else English, else the description, else the id's last part (SF-01).</summary>
    public string Name => Symbol.DisplayName(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    public string Description => Symbol.Description;

    /// <summary>MD-11: what placing the symbol alone makes - <c>micro-relay-5pin · Generic ◇</c>; empty when no part claims it.</summary>
    public string DefaultPart { get; } = defaultPart ?? string.Empty;

    /// <summary>The second line of the row: the default part, else the description.</summary>
    public string SecondLine => DefaultPart.Length > 0 ? DefaultPart : Description;

    /// <summary>What the library says the symbol is; a symbol that says nothing is generic (CORE-F1).</summary>
    public PartCategory Category => Symbol.Category ?? PartCategory.Generic;

    public int PinCount => Symbol.Pins.Count;

    public string PinSummary => PinCount == 1 ? SchematicStrings.SymbolsPin : SchematicStrings.SymbolsPins.Replace("{0}", PinCount.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

    /// <summary>What placing it draws: the symbol definition.</summary>
    public SymbolDef Preview => _preview.Value;

    public bool Matches(string term)
    {
        ArgumentNullException.ThrowIfNull(term);
        return Name.Contains(term, StringComparison.OrdinalIgnoreCase)
               || Symbol.Names.Values.Any(n => n.Contains(term, StringComparison.OrdinalIgnoreCase))
               || Symbol.Id.Value.Contains(term, StringComparison.OrdinalIgnoreCase)
               || Description.Contains(term, StringComparison.OrdinalIgnoreCase)
               || Category.Value.Contains(term, StringComparison.OrdinalIgnoreCase)
               || SchematicStrings.PartCategoryName(Category).Contains(term, StringComparison.OrdinalIgnoreCase)
               || Symbol.Keywords.Any(k => k.Contains(term, StringComparison.OrdinalIgnoreCase));
    }
}
