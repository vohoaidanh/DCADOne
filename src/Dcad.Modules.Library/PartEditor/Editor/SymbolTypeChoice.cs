// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>A function type to choose for a symbol (CR-52 b): its name in the UI language and the points it has.</summary>
public sealed record SymbolTypeChoice(FunctionDefinition Type)
{
    public string Name { get; } = Type.NameIn(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    /// <summary>"1, 2" for a few points, else how many; any number for a dynamic type.</summary>
    public string Points { get; } = Type.IsDynamic ? LibraryStrings.TypeAnyPoints
        : Type.Points.Count <= 5 ? string.Join(", ", Type.Points)
        : LibraryStrings.Format(LibraryStrings.TypePointCount, Type.Points.Count);

    public string Label => $"{Name}  ({Points})";

    /// <summary>Every word is in the id or a name, with or without accents.</summary>
    public bool Matches(string words) =>
        SymbolStarts.WithoutAccents(words).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).All(w =>
            Type.Id.Value.Contains(w, StringComparison.OrdinalIgnoreCase)
            || Type.Names.Values.Append(Name).Any(n => SymbolStarts.WithoutAccents(n).Contains(w, StringComparison.OrdinalIgnoreCase)));

    /// <summary>What a symbol may draw: the libraries' types and the built-in ones but the splice, whose dot dcad draws; by name.</summary>
    public static IReadOnlyList<SymbolTypeChoice> All(IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var order = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: true);
        return [.. catalog.FunctionTypes.Concat(FunctionTypes.BuiltIn).DistinctBy(t => t.Id).Where(t => t.Id != FunctionTypes.Splice)
            .Select(t => new SymbolTypeChoice(t)).OrderBy(c => c.Name, order)];
    }
}
