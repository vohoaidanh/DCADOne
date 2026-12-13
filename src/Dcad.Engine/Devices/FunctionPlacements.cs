// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.CompilerServices;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.CrossReferences;

namespace Dcad.Engine.Devices;

/// <summary>What a piece of a device does, as its block's links say (MD-01, ADR 0023 §8; <see cref="FunctionKinds.Of"/>).</summary>
public enum FunctionKind
{
    Other,
    Coil,
    NormallyOpen,
    NormallyClosed,
    Changeover,
}

/// <summary>Where one piece of a device is drawn.</summary>
public sealed record FunctionLocation(SymbolInstanceId Symbol, SheetId Sheet, SheetZone Location);

/// <summary>
/// One piece of a device (MD-01): a role its part declares (a function piece: coil, contact), or one pin no role covers
/// (a channel piece: an ECU output, a connector pin). Free when no placed symbol draws it.
/// </summary>
public sealed record FunctionPlacement
{
    /// <summary>The role, for a function piece; null for a pin piece.</summary>
    public string? Role { get; init; }

    /// <summary>The pin, for a pin piece; null for a function piece.</summary>
    public LocalPinRef? Pin { get; init; }

    /// <summary>The piece's block, for a function piece; null for a pin piece.</summary>
    public FunctionTypeId? Type { get; init; }

    /// <summary>What the block's links make it: a coil, a contact or other.</summary>
    public FunctionKind Kind { get; init; }

    /// <summary>Other blocks the part function may be (ADR 0023 invariant 2), for a function piece.</summary>
    public ValueList<FunctionTypeId> Alternatives { get; init; } = [];

    /// <summary>The block is the main piece of its device (a coil), whose place the auxiliary pieces refer to.</summary>
    public bool IsMain { get; init; }

    /// <summary>The part pins of the piece, in drawing order.</summary>
    public required ValueList<LocalPinRef> Pins { get; init; }

    /// <summary>Every placed symbol that draws the piece, by page and zone.</summary>
    public ValueList<FunctionLocation> Placements { get; init; } = [];

    public bool IsFree => Placements.Count == 0;

    /// <summary>The pins as written in a contact image or a tree (<c>30-87a-87</c>).</summary>
    public string PinText => string.Join("-", Pins.Select(p => p.Pin));
}

/// <summary>
/// The pieces of devices (MD-01), derived from the document, never stored. Role pieces follow the part's map order;
/// pin pieces follow the part's pin order. Every placed symbol is read through <see cref="SymbolResolver"/>, so what
/// is "placed" is exactly what is drawn (ADR 0021 §2). Worked out once per document snapshot and catalog and shared
/// by every reader (the cross-reference builder, the device tree, Properties, placing, part change, join).
/// </summary>
public static class FunctionPlacements
{
    private static readonly ConditionalWeakTable<ProjectDocument, Entry> Cache = new();

    public static IReadOnlyList<FunctionPlacement> Of(ProjectDocument document, IPartCatalog catalog, DeviceId device) =>
        All(document, catalog).GetValueOrDefault(device) ?? [];

    public static IReadOnlyDictionary<DeviceId, IReadOnlyList<FunctionPlacement>> All(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var entry = Cache.GetValue(document, _ => new Entry());
        if (Volatile.Read(ref entry.Result) is { } hit && ReferenceEquals(hit.Catalog, catalog.Revision))
        {
            return hit.Pieces;
        }

        var revision = catalog.Revision;
        var built = Build(document, catalog);
        Volatile.Write(ref entry.Result, new Built(revision, built));
        return built;
    }

    private static Dictionary<DeviceId, IReadOnlyList<FunctionPlacement>> Build(ProjectDocument document, IPartCatalog catalog)
    {
        var symbols = new SymbolLookup(document, catalog);
        var placedBy = new Dictionary<DeviceId, List<(SymbolInstance Instance, SheetId Sheet, SheetZone Zone)>>();
        foreach (var sheet in document.Sheets.Values)
        {
            document.PlotFrames.TryGetValue(sheet.PlotFrameId, out var template);
            foreach (var symbol in sheet.Symbols.Values)
            {
                var zone = new SheetZone(sheet.Number, template is null ? "?" : CrossReferenceBuilder.ComputeZone(template, symbol.Position));
                if (!placedBy.TryGetValue(symbol.DeviceId, out var list))
                {
                    placedBy[symbol.DeviceId] = list = [];
                }

                list.Add((symbol, sheet.Id, zone));
            }
        }

        var result = new Dictionary<DeviceId, IReadOnlyList<FunctionPlacement>>();
        foreach (var device in document.Devices.Values)
        {
            if (!DeviceParts.TryBody(document, catalog, device, out var part))
            {
                continue;
            }

            var placements = (placedBy.GetValueOrDefault(device.Id) ?? [])
                .OrderBy(p => p.Zone.SheetNumber).ThenBy(p => p.Zone.Zone, StringComparer.Ordinal).ThenBy(p => p.Instance.Id.Value)
                .ToList();
            result[device.Id] = Pieces(document, catalog, part, device, placements, symbols);
        }

        return result;
    }

    /// <summary>The role pieces a part declares, with no placements: what a device of this part could hold.</summary>
    public static IReadOnlyList<FunctionPlacement> RolesOf(ProjectDocument document, IPartCatalog catalog, Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        var device = new Device { Id = DeviceId.New(), Tag = string.Empty, Parts = DeviceParts.Only(part.Id) };
        return Pieces(document, catalog, part, device, [], new SymbolLookup(document, catalog)).Where(p => p.Role is not null).ToList();
    }

    /// <summary>
    /// P7, MD-07: whether a part with <paramref name="roles"/> can hold the role pieces of <paramref name="pieces"/> that are
    /// placed, each in a role of its own: of the same block, else one that allows the block (ADR 0023 invariant 2), else a
    /// changeover for an NO or NC contact (D-55). The kind alone is not enough - a horn does not hold a lamp.
    /// </summary>
    public static bool CanHold(IEnumerable<FunctionPlacement> pieces, IEnumerable<FunctionPlacement> roles)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        ArgumentNullException.ThrowIfNull(roles);
        var need = pieces.Where(p => p.Role is not null && !p.IsFree).ToList();
        var open = roles.Where(p => p.Role is not null).ToList();
        Func<FunctionPlacement, FunctionPlacement, bool>[] passes =
        [
            (piece, role) => role.Type == piece.Type,
            (piece, role) => piece.Type is { } type && role.Alternatives.Contains(type),
            (piece, role) => piece.Kind is FunctionKind.NormallyOpen or FunctionKind.NormallyClosed && role.Kind == FunctionKind.Changeover,
        ];
        foreach (var pass in passes)
        {
            foreach (var piece in need.ToList())
            {
                if (open.FirstOrDefault(role => pass(piece, role)) is { } taken)
                {
                    open.Remove(taken);
                    need.Remove(piece);
                }
            }
        }

        return need.Count == 0;
    }

    private static List<FunctionPlacement> Pieces(ProjectDocument document, IPartCatalog catalog, Part part, Device device, List<(SymbolInstance Instance, SheetId Sheet, SheetZone Zone)> placed, SymbolLookup symbols)
    {
        var pieces = new List<FunctionPlacement>();
        var covered = new HashSet<LocalPinRef>();
        foreach (var map in PartFunctions.Of(document, catalog, part).DistinctBy(m => m.Id))
        {
            var drawing = symbols.Find(part, map.Id);
            var pins = drawing is not null ? drawing.PinAnchors.Select(a => a.Pin).Distinct().ToList() : map.Points.Values.Distinct().ToList();
            covered.UnionWith(pins);
            FunctionTypes.TryFind(document, catalog, map.Type, out var block);
            pieces.Add(new FunctionPlacement
            {
                Role = map.Id,
                Type = map.Type,
                Alternatives = map.Alternatives,
                Kind = FunctionKinds.Of(block),
                IsMain = block?.Main == true,
                Pins = ValueList.From(pins),
                Placements = ValueList.From(placed
                    .Where(p => p.Instance.Function == map.Id)
                    .Select(p => new FunctionLocation(p.Instance.Id, p.Sheet, p.Zone))),
            });
        }

        // Pins no role covers are pieces of their own, placed by the symbols that show them and draw no role.
        var shown = placed
            .Where(p => symbols.DrawnRole(part, p.Instance) is null)
            .Select(p => (p.Instance, p.Sheet, p.Zone, Pins: symbols.ShownPins(part, device, p.Instance).ToHashSet()))
            .ToList();
        foreach (var pin in DevicePins.Of(device, part).Where(p => !covered.Contains(p)))
        {
            pieces.Add(new FunctionPlacement
            {
                Pin = pin,
                Pins = [pin],
                Placements = ValueList.From(shown.Where(s => s.Pins.Contains(pin)).Select(s => new FunctionLocation(s.Instance.Id, s.Sheet, s.Zone))),
            });
        }

        return pieces;
    }

    private sealed class Entry
    {
        public Built? Result;
    }

    private sealed record Built(object Catalog, IReadOnlyDictionary<DeviceId, IReadOnlyList<FunctionPlacement>> Pieces);
}

/// <summary>P7 (ADR 0023 §8): what a block is by its links - one rule for every reader of coils and contacts.</summary>
public static class FunctionKinds
{
    public static FunctionKind Of(FunctionDefinition? block)
    {
        var kinds = block?.Links.Select(l => l.Kind).ToHashSet() ?? [];
        return kinds.Contains(InternalLinkKind.Coil) ? FunctionKind.Coil
            : kinds.Contains(InternalLinkKind.ContactNO) && kinds.Contains(InternalLinkKind.ContactNC) ? FunctionKind.Changeover
            : kinds.Contains(InternalLinkKind.ContactNO) ? FunctionKind.NormallyOpen
            : kinds.Contains(InternalLinkKind.ContactNC) ? FunctionKind.NormallyClosed
            : FunctionKind.Other;
    }
}
