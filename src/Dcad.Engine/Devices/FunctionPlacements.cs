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

/// <summary>What a piece of a device does, from the part's internal links between its pins (MD-01).</summary>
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

    public FunctionKind Kind { get; init; }

    /// <summary>The part pins of the piece, in drawing order.</summary>
    public required ValueList<LocalPinRef> Pins { get; init; }

    /// <summary>The I/O kind of a pin piece's channel, if the part gives one.</summary>
    public IoKind? IoKind { get; init; }

    /// <summary>The maker's channel name of a pin piece (<c>HS_03</c>), else empty.</summary>
    public string Channel { get; init; } = string.Empty;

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
            if (!DeviceParts.TryMain(document, catalog, device, out var part))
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
    /// Whether a part with <paramref name="roles"/> can hold the role pieces of <paramref name="pieces"/> that are
    /// placed, kind by kind (MD-07): a changeover can stand in for a missing NO or NC (D-55), nothing else swaps.
    /// </summary>
    public static bool CanHold(IEnumerable<FunctionPlacement> pieces, IEnumerable<FunctionPlacement> roles)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        ArgumentNullException.ThrowIfNull(roles);
        var need = pieces.Where(p => p.Role is not null && !p.IsFree).GroupBy(p => p.Kind).ToDictionary(g => g.Key, g => g.Count());
        var have = roles.Where(p => p.Role is not null).GroupBy(p => p.Kind).ToDictionary(g => g.Key, g => g.Count());
        int Need(FunctionKind kind) => need.GetValueOrDefault(kind);
        int Have(FunctionKind kind) => have.GetValueOrDefault(kind);
        if (Have(FunctionKind.Coil) < Need(FunctionKind.Coil) || Have(FunctionKind.Other) < Need(FunctionKind.Other) || Have(FunctionKind.Changeover) < Need(FunctionKind.Changeover))
        {
            return false;
        }

        var spareChangeovers = Have(FunctionKind.Changeover) - Need(FunctionKind.Changeover);
        var missing = Math.Max(0, Need(FunctionKind.NormallyOpen) - Have(FunctionKind.NormallyOpen))
            + Math.Max(0, Need(FunctionKind.NormallyClosed) - Have(FunctionKind.NormallyClosed));
        return missing <= spareChangeovers;
    }

    private static List<FunctionPlacement> Pieces(ProjectDocument document, IPartCatalog catalog, Part part, Device device, List<(SymbolInstance Instance, SheetId Sheet, SheetZone Zone)> placed, SymbolLookup symbols)
    {
        var links = DevicePins.Links(document, catalog, device, part).ToList();
        var pieces = new List<FunctionPlacement>();
        var covered = new HashSet<LocalPinRef>();
        foreach (var map in PartFunctions.Of(document, catalog, part).DistinctBy(m => m.Id))
        {
            var drawing = symbols.Find(part, map.Id);
            var pins = drawing is not null ? drawing.PinAnchors.Select(a => a.Pin).Distinct().ToList() : map.Points.Values.Distinct().ToList();
            covered.UnionWith(pins);
            pieces.Add(new FunctionPlacement
            {
                Role = map.Id,
                Kind = KindOf(pins, links),
                Pins = ValueList.From(pins),
                Placements = ValueList.From(placed
                    .Where(p => drawing is not null && p.Instance.Function == map.Id)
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
            var channel = PartPins.FindPinDef(part, pin)?.Io;
            pieces.Add(new FunctionPlacement
            {
                Pin = pin,
                Pins = [pin],
                IoKind = channel?.Kind,
                Channel = channel?.ChannelName ?? string.Empty,
                Placements = ValueList.From(shown.Where(s => s.Pins.Contains(pin)).Select(s => new FunctionLocation(s.Instance.Id, s.Sheet, s.Zone))),
            });
        }

        return pieces;
    }

    private static FunctionKind KindOf(List<LocalPinRef> pins, List<InternalLink> links)
    {
        var inside = links.Where(l => pins.Contains(l.A) && pins.Contains(l.B)).Select(l => l.Kind).ToHashSet();
        return inside.Contains(InternalLinkKind.Coil) ? FunctionKind.Coil
            : inside.Contains(InternalLinkKind.ContactNO) && inside.Contains(InternalLinkKind.ContactNC) ? FunctionKind.Changeover
            : inside.Contains(InternalLinkKind.ContactNO) ? FunctionKind.NormallyOpen
            : inside.Contains(InternalLinkKind.ContactNC) ? FunctionKind.NormallyClosed
            : FunctionKind.Other;
    }

    private sealed class Entry
    {
        public Built? Result;
    }

    private sealed record Built(object Catalog, IReadOnlyDictionary<DeviceId, IReadOnlyList<FunctionPlacement>> Pieces);
}
