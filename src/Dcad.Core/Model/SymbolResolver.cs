// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// Finds what a role of a part draws (REP-03, ADR 0018, ADR 0020): its map onto a library symbol - there is no inline
/// part symbol and no category default; the generator is the caller's last step.
/// Everything below sees only a <see cref="SymbolDef"/>; where the drawing came from stays here.
/// </summary>
public static class SymbolResolver
{
    /// <summary>A library symbol: the project's embedded copy first, then the catalog.</summary>
    public static bool TryResolveLibrary(ProjectDocument document, IPartCatalog catalog, SymbolRef id, [NotNullWhen(true)] out LibrarySymbol? symbol)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        return document.LocalSymbols.TryGetValue(id, out symbol) || catalog.TryGetSymbol(id, out symbol);
    }

    /// <summary>The drawing of <paramref name="role"/>, or null when the part has no such role or its map cannot be applied.</summary>
    public static SymbolDef? Find(ProjectDocument document, IPartCatalog catalog, Part part, string role)
    {
        ArgumentNullException.ThrowIfNull(part);
        return PartFunctions.Find(document, catalog, part, role) is { } map
               && SymbolOf(document, catalog, map) is { } id
               && TryResolveLibrary(document, catalog, id, out var symbol)
            ? Apply(symbol, map, part)
            : null;
    }

    /// <summary>
    /// ADR 0023 §2: the symbol that draws a part function - its own, else the first symbol of its block (the project's copies
    /// first, by id, then the catalog's in its order); null when there is none (the generator draws it).
    /// </summary>
    public static SymbolRef? SymbolOf(ProjectDocument document, IPartCatalog catalog, PartFunction function)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(function);
        if (function.Symbol is { } own)
        {
            return own;
        }

        return document.LocalSymbols.Values.Where(s => s.Function == function.Type).OrderBy(s => s.Id).Select(s => (SymbolRef?)s.Id).FirstOrDefault()
               ?? catalog.Symbols.Where(s => s.Function == function.Type).Select(s => (SymbolRef?)s.Id).FirstOrDefault();
    }

    /// <summary><see cref="SymbolOf(ProjectDocument, IPartCatalog, PartFunction)"/> for a library part (no project).</summary>
    public static SymbolRef? SymbolOf(IPartCatalog catalog, PartFunction function) => SymbolOf(NoProject, catalog, function);

    /// <summary>The roles of a part that can be drawn, in part order, each once.</summary>
    public static IReadOnlyList<string> Roles(ProjectDocument document, IPartCatalog catalog, Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return PartFunctions.Of(document, catalog, part).Where(m => Find(document, catalog, part, m.Id) is not null).Select(m => m.Id)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>The functions a part draws through (ADR 0020: there is no other source; a part with none is generated).</summary>
    public static IReadOnlyList<PartFunction> Maps(ProjectDocument document, IPartCatalog catalog, Part part) =>
        PartFunctions.Of(document, catalog, part);

    /// <summary>The library symbols the drawings of a library part depend on (no project: the catalog's symbols only).</summary>
    public static IEnumerable<SymbolRef> References(IPartCatalog catalog, Part part) => References(NoProject, catalog, part);

    private static ProjectDocument NoProject { get; } = ProjectDocument.Create("library", DateTimeOffset.UnixEpoch);

    /// <summary>The library symbols the drawings of a part depend on, whether or not they resolve now.</summary>
    public static IEnumerable<SymbolRef> References(ProjectDocument document, IPartCatalog catalog, Part part)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(part);
        return PartFunctions.Of(document, catalog, part).Select(m => SymbolOf(document, catalog, m)).OfType<SymbolRef>();
    }

    /// <summary>
    /// The drawing of a placed symbol (ADR 0023 §3): its function's drawing, or null when the instance is drawn by the
    /// generator (no function, or one that does not resolve). This is the only place that decides it.
    /// </summary>
    public static SymbolDef? ForInstance(ProjectDocument document, IPartCatalog catalog, Part part, SymbolInstance instance) =>
        ForInstance(document, catalog, part, instance, (p, role) => Find(document, catalog, p, role));

    /// <summary><see cref="ForInstance(ProjectDocument, IPartCatalog, Part, SymbolInstance)"/> with a role lookup that may remember (<see cref="SymbolLookup"/>).</summary>
    internal static SymbolDef? ForInstance(ProjectDocument document, IPartCatalog catalog, Part part, SymbolInstance instance, Func<Part, string, SymbolDef?> findRole)
    {
        ArgumentNullException.ThrowIfNull(instance);
        if (instance.IsBox)
        {
            return ChannelBox.Draw(document, catalog, part, instance); // CR-50
        }

        if (instance.Function is not { } function)
        {
            return null;
        }

        var own = PartFunctions.Find(document, catalog, part, function);
        if (own is { Symbol: null } && own.Type == FunctionTypes.GroundPoint)
        {
            return Ground(document, catalog, part, own, instance);
        }

        // ADR 0023 §2, P7: the placed symbol's own choice first, then the part function's symbol, then the block's first (findRole);
        // a choice that no longer resolves falls back rather than leaving the function to the generator.
        return instance.Symbol is { } chosen && own is not null && TryResolveLibrary(document, catalog, chosen, out var symbol)
            ? Apply(symbol, own with { Symbol = chosen }, part)
            : findRole(part, function);
    }

    /// <summary>
    /// DP-12: a connection of a ground point with one point is drawn with the library symbol of its ground style; null (the
    /// generator) when it has several points or the library symbol is missing.
    /// </summary>
    private static SymbolDef? Ground(ProjectDocument document, IPartCatalog catalog, Part part, PartFunction function, SymbolInstance instance)
    {
        var id = GroundStyle.SymbolOf(GroundStyle.Of(document, instance));
        if (function.Points.Count != 1 || !TryResolveLibrary(document, catalog, id, out var symbol) || symbol.Pins.Count != 1)
        {
            return null;
        }

        var map = function with { Symbol = id, Points = ValueDictionary<string, LocalPinRef>.Empty.SetItem(symbol.Pins[0].Id, function.Points.Values.Single()) };
        return Apply(symbol, map, part);
    }

    /// <summary>
    /// The function an instance draws: its function when the part has it and it resolves, else null (a generated instance,
    /// or a function drawn by the generator because its points do not apply).
    /// </summary>
    public static string? DrawnRole(ProjectDocument document, IPartCatalog catalog, Part part, SymbolInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return instance.Function is { } role
               && (instance.Symbol is null ? Find(document, catalog, part, role) : ForInstance(document, catalog, part, instance)) is not null
            ? role
            : null;
    }

    /// <summary>
    /// ADR 0023 §3 invariant 4: <paramref name="instance"/> with its chosen symbol kept only while that symbol draws the block of
    /// the function it draws on <paramref name="device"/> - a symbol that joins another device or follows a part change to a
    /// function of another block (an NO contact onto a changeover) draws as that function's own.
    /// </summary>
    public static SymbolInstance KeepChoice(ProjectDocument document, IPartCatalog catalog, Device device, SymbolInstance instance)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(instance);
        if (instance.Symbol is not { } chosen || !TryResolveLibrary(document, catalog, chosen, out var library))
        {
            return instance;
        }

        return instance.Function is { } id && device.Functions.TryGetValue(id, out var function) && FunctionTypes.ForSymbol(library) == function.Type
            ? instance
            : instance with { Symbol = null };
    }

    /// <summary>
    /// The roles of <paramref name="device"/> some placed symbol draws, by a symbol or by the generator (MD-01: a piece is
    /// placed when it is drawn). The one definition of "placed" that joining and the device pieces share.
    /// </summary>
    public static IReadOnlySet<string> PlacedRoles(ProjectDocument document, IPartCatalog catalog, DeviceId device)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Devices.TryGetValue(device, out var owner) || !DeviceParts.TryBody(document, catalog, owner, out var part))
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        return document.Sheets.Values.SelectMany(s => s.Symbols.Values)
            .Where(s => s.DeviceId == device)
            .SelectMany(s => s.Functions)
            .Where(role => PartFunctions.Find(document, catalog, part, role) is not null)
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// The pins a placed symbol shows, in drawing order: a resolved function's pins, else the points of the function it draws
    /// (a connection of a ground point drawn by the generator), else every pin of the part.
    /// </summary>
    public static IReadOnlyList<LocalPinRef> ShownPins(ProjectDocument document, IPartCatalog catalog, Part part, Device device, SymbolInstance instance) =>
        ShownPins(ForInstance(document, catalog, part, instance), part, device, instance);

    /// <summary><see cref="ShownPins(ProjectDocument, IPartCatalog, Part, Device, SymbolInstance)"/> for a drawing already resolved.</summary>
    public static IReadOnlyList<LocalPinRef> ShownPins(SymbolDef? drawing, Part part, Device device, SymbolInstance instance)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(instance);
        if (drawing is not null)
        {
            return drawing.PinAnchors.Select(a => a.Pin).Distinct().ToList();
        }

        // ADR 0023 §3: the device holds its functions with their pins - the function the generator draws shows its own.
        return instance.Function is { } id && device.Functions.TryGetValue(id, out var function)
            ? [.. function.Points.OrderBy(p => p.Key, PartFunctions.DynamicOrder.Instance).Select(p => p.Value)]
            : DevicePins.Of(device, part).ToList();
    }

    /// <summary>
    /// The symbol in the part's own pin names; null when the map misses a required pin. An optional pin the map leaves
    /// out is not drawn, nor are the graphics bound to it (ADR 0020 §6).
    /// </summary>
    private static SymbolDef? Apply(LibrarySymbol symbol, PartFunction map, Part part)
    {
        var anchors = new List<SymbolPinAnchor>(symbol.Pins.Count);
        var hidden = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pin in symbol.Pins)
        {
            if (!map.Points.TryGetValue(pin.Id, out var partPin))
            {
                if (!pin.Optional)
                {
                    return null;
                }

                hidden.Add(pin.Id);
                continue;
            }

            anchors.Add(new SymbolPinAnchor(partPin, pin.Position, pin.Outward));
        }

        return new SymbolDef
        {
            Id = map.Id,
            Graphics = hidden.Count == 0 ? symbol.Graphics : ValueList.From(symbol.Graphics.Where(g => g.Pin is not { } owner || !hidden.Contains(owner))),
            PinAnchors = ValueList.From(anchors),
            Anchors = symbol.Anchors,

            IsPartial = PartPins.Enumerate(part).Any(p => !anchors.Exists(a => a.Pin == p)),
        };
    }
}
