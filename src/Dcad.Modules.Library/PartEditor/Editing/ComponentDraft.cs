// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>
/// What the component editor edits (D-90): the part and the symbols it draws itself - made here, copied here from a
/// shared one, or a writable symbol only this part uses. They are saved together, the symbols first (D-82). A symbol
/// the part maps but does not own is not in <see cref="Symbols"/>; it is read from the project or the libraries.
/// </summary>
public sealed record ComponentDraft(Part Part)
{
    public ValueDictionary<SymbolRef, LibrarySymbol> Symbols { get; init; } = ValueDictionary<SymbolRef, LibrarySymbol>.Empty;

    public ComponentDraft WithPart(Part part) => part.Equals(Part) ? this : this with { Part = part };

    public ComponentDraft WithSymbol(LibrarySymbol symbol) =>
        Symbols.TryGetValue(symbol.Id, out var held) && held.Equals(symbol) ? this : this with { Symbols = Symbols.SetItem(symbol.Id, symbol) };

    public ComponentDraft WithoutSymbol(SymbolRef id) => Symbols.ContainsKey(id) ? this with { Symbols = Symbols.Remove(id) } : this;

    /// <summary>The symbols that differ from <paramref name="baseline"/>: what a save writes.</summary>
    public IReadOnlyList<LibrarySymbol> ChangedSince(ComponentDraft baseline)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        return [.. Symbols.Values.Where(s => !baseline.Symbols.TryGetValue(s.Id, out var was) || !was.Equals(s)).OrderBy(s => s.Id)];
    }
}

/// <summary>An edit of the whole draft (a symbol and the part in one step: placing a pin makes both, D-85).</summary>
public sealed class ComponentEdit(string description, Func<ComponentDraft, ComponentDraft> apply) : IPartEdit
{
    public string Description { get; } = description;

    public ComponentDraft Apply(ComponentDraft draft) => apply(draft);
}
