// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>Where the drawing of a function comes from, which says whether it may be drawn on here (D-86).</summary>
public enum DrawingSource
{
    /// <summary>The part draws it itself (made or copied here, or a writable symbol only this part uses): draw freely.</summary>
    Own,

    /// <summary>A writable library symbol other parts map too: a copy for this part, or an edit for everyone.</summary>
    Shared,

    /// <summary>A bundled or read-only library's symbol: only a copy for this part.</summary>
    ReadOnly,

    /// <summary>The map names a symbol no source has (a check error).</summary>
    Missing,
}

/// <summary>What the editing asks of the libraries and the project about a symbol (no screen, no service type).</summary>
public interface ISymbolLookup
{
    /// <summary>The symbol as the project or the libraries hold it, else null.</summary>
    LibrarySymbol? Find(SymbolRef id);

    /// <summary>True when the part's target may write this symbol (it is in that target, or the target is the project
    /// and the project holds it).</summary>
    bool IsWritable(SymbolRef id);

    /// <summary>The parts other than <paramref name="part"/> that map the symbol, in the project and the libraries.</summary>
    IReadOnlyList<PartId> UsedBy(SymbolRef id, PartId part);

    /// <summary>Those parts themselves (their maps: the save preview and SD-09 read them).</summary>
    IReadOnlyList<Part> PartsMapping(SymbolRef id, PartId part);
}

/// <summary>One function of the component: a role, the symbol that draws it and its pin map (D-82, D-85).</summary>
public sealed record ComponentFunction(string Role, PartFunction Map, LibrarySymbol? Symbol, DrawingSource Source, IReadOnlyList<PartId> UsedBy)
{
    public SymbolRef SymbolId => Map.Drawn();

    /// <summary>The drawing tools may change this drawing.</summary>
    public bool CanDraw => Source == DrawingSource.Own;

    /// <summary>The part pin a symbol pin is drawn as, or null when the map leaves it out.</summary>
    public LocalPinRef? PartPinOf(string symbolPin) => Map.Points.TryGetValue(symbolPin, out var pin) ? pin : null;

    /// <summary>The symbol pin that draws a part pin here, or null.</summary>
    public string? SymbolPinOf(LocalPinRef partPin) => Map.Points.FirstOrDefault(kv => kv.Value == partPin).Key;
}

/// <summary>The functions of a draft, in map order (the first is what placing shows first).</summary>
public static class ComponentFunctions
{
    /// <summary>
    /// The drawing a function of the editor's draft names. The editor works on drawn functions only: a part opened in it has
    /// each function's symbol resolved (<see cref="Resolved"/>), so a function with none names no drawing here.
    /// </summary>
    public static SymbolRef Drawn(this PartFunction map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return map.Symbol ?? default;
    }

    /// <summary>
    /// ADR 0023 §2 in the editor P9 replaces: <paramref name="part"/> with its functions listed (the one-block rule's too) and
    /// each one's symbol named (its block's first symbol where it names none), so the drawing tools see every function.
    /// </summary>
    public static Part Resolved(Part part, IPartCatalog catalog, ProjectDocument? project = null)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(catalog);
        var functions = project is null ? PartFunctions.Of(part, catalog) : PartFunctions.Of(project, catalog, part);
        var resolved = functions
            .Select(f => f.Symbol is not null ? f : f with { Symbol = project is null ? SymbolResolver.SymbolOf(catalog, f) : SymbolResolver.SymbolOf(project, catalog, f) })
            .ToList();
        return resolved.SequenceEqual(part.Functions) ? part : part with { Functions = [.. resolved] };
    }

    public static IReadOnlyList<ComponentFunction> Of(ComponentDraft draft, ISymbolLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(lookup);
        return [.. draft.Part.Functions.Select(map => Function(draft, lookup, map))];
    }

    /// <summary>The symbol drawing <paramref name="id"/> as the draft sees it: its own copy first, else the sources'.</summary>
    public static LibrarySymbol? Symbol(ComponentDraft draft, ISymbolLookup lookup, SymbolRef id)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(lookup);
        return draft.Symbols.TryGetValue(id, out var own) ? own : lookup.Find(id);
    }

    private static ComponentFunction Function(ComponentDraft draft, ISymbolLookup lookup, PartFunction map)
    {
        if (draft.Symbols.TryGetValue(map.Drawn(), out var own))
        {
            return new ComponentFunction(map.Id, map, own, DrawingSource.Own, []);
        }

        if (lookup.Find(map.Drawn()) is not { } symbol)
        {
            return new ComponentFunction(map.Id, map, null, DrawingSource.Missing, []);
        }

        var usedBy = lookup.UsedBy(map.Drawn(), draft.Part.Id);
        var source = !lookup.IsWritable(map.Drawn()) ? DrawingSource.ReadOnly : usedBy.Count > 0 ? DrawingSource.Shared : DrawingSource.Own;
        return new ComponentFunction(map.Id, map, symbol, source, usedBy);
    }
}
