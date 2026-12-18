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
/// <param name="path">The groups it is listed in, the widest first (CR-40, <see cref="SymbolGroups"/>).</param>
public sealed class SymbolItem(LibrarySymbol symbol, IReadOnlyList<CatalogLevel> path)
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

    /// <summary>The second line of the row: the description (ADR 0023 §3: placing a symbol alone makes a device with no part).</summary>
    public string SecondLine => Description;

    public IReadOnlyList<CatalogLevel> Path { get; } = path;

    /// <summary>The group it stands in, by id.</summary>
    public string Category => Path[^1].Value;

    public string CategoryName => Path[^1].Label;

    public int PinCount => Symbol.Pins.Count;

    public string PinSummary => PinCount == 1 ? SchematicStrings.SymbolsPin : SchematicStrings.Format(SchematicStrings.SymbolsPins, PinCount.ToString(CultureInfo.InvariantCulture));

    /// <summary>What placing it draws: the symbol definition.</summary>
    public SymbolDef Preview => _preview.Value;

    public bool Matches(string term)
    {
        ArgumentNullException.ThrowIfNull(term);
        return Name.Contains(term, StringComparison.OrdinalIgnoreCase)
               || Symbol.Names.Values.Any(n => n.Contains(term, StringComparison.OrdinalIgnoreCase))
               || Symbol.Id.Value.Contains(term, StringComparison.OrdinalIgnoreCase)
               || Description.Contains(term, StringComparison.OrdinalIgnoreCase)
               || Path.Any(l => l.Value.Contains(term, StringComparison.OrdinalIgnoreCase) || l.Label.Contains(term, StringComparison.OrdinalIgnoreCase))
               || Symbol.Keywords.Any(k => k.Contains(term, StringComparison.OrdinalIgnoreCase));
    }
}
