// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Engine.CrossReferences;

/// <summary>
/// Computes device and off-sheet cross-references (docs/06-harness-engine.md section 3). Zones use the
/// sheet template zone grid; a symbol position (not its full geometry) is used as its location, and a
/// wire graphic start anchor position approximates the graphic position when pairing off-sheet breaks.
/// Sheets whose template is missing are ignored (reported separately by DocumentValidator).
/// </summary>
public static class CrossReferenceBuilder
{
    public static CrossReferenceSet Build(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);

        var templates = document.Sheets.Values
            .Where(s => document.SheetTemplates.ContainsKey(s.TemplateId))
            .ToDictionary(s => s.Id, s => document.SheetTemplates[s.TemplateId]);

        var locations = BuildLocations(document, templates);
        return new CrossReferenceSet
        {
            DeviceReferences = BuildDeviceReferences(document, catalog, locations),
            OffSheetReferences = BuildOffSheetReferences(document, catalog, templates, locations),
        };
    }

    /// <summary>Zone = column number (1-based) plus row letter (A at the top), per docs/06 section 3.</summary>
    public static string ComputeZone(SheetTemplate template, Point2 position)
    {
        var columnWidth = template.WidthMm / template.ZoneColumns;
        var rowHeight = template.HeightMm / template.ZoneRows;
        var column = columnWidth > 0 ? (int)Math.Floor(position.X / columnWidth) + 1 : 1;
        column = Math.Clamp(column, 1, template.ZoneColumns);
        var rowFromTop = rowHeight > 0 ? (int)Math.Floor((template.HeightMm - position.Y) / rowHeight) : 0;
        rowFromTop = Math.Clamp(rowFromTop, 0, template.ZoneRows - 1);
        return $"{column}{(char)('A' + rowFromTop)}";
    }

    private static Dictionary<SymbolInstanceId, Loc> BuildLocations(ProjectDocument document, Dictionary<SheetId, SheetTemplate> templates)
    {
        var result = new Dictionary<SymbolInstanceId, Loc>();
        foreach (var sheet in document.Sheets.Values)
        {
            if (!templates.TryGetValue(sheet.Id, out var template))
            {
                continue;
            }

            foreach (var symbol in sheet.Symbols.Values)
            {
                var zone = new SheetZone(sheet.Number, ComputeZone(template, symbol.Position));
                result[symbol.Id] = new Loc(symbol, zone);
            }
        }

        return result;
    }

    private static ValueList<DeviceCrossReference> BuildDeviceReferences(
        ProjectDocument document, IPartCatalog catalog, Dictionary<SymbolInstanceId, Loc> locations)
    {
        var result = new List<DeviceCrossReference>();
        var functions = Devices.DeviceFunctions.All(document, catalog);
        // A bound I/O symbol (ADR 0021) is known by its channel, like an EPLAN PLC connection point: it neither lists the
        // device's other symbols nor is listed by them, so a controller drawn as forty points carries no forty-entry lists.
        foreach (var group in locations.Values.Where(l => l.Instance.Kind != SymbolInstanceKind.Bound).GroupBy(l => l.Device))
        {
            var instances = group.ToList();

            // MD-04: a relay drawn by roles - the coil lists every contact of the part, spare ones too.
            if (functions.TryGetValue(group.Key, out var pieces) && TryRoleImage(document, pieces, out var coils, out var contacts, out var lines))
            {
                if (instances.Count < 2 && lines.Count == 0)
                {
                    continue;
                }

                foreach (var instance in instances)
                {
                    var others = coils.Contains(instance.Symbol) ? contacts : contacts.Contains(instance.Symbol) ? coils : null;
                    var reference = ToReference(instance, others is null ? OtherLocations(instances, instance) : LocationsOf(instances, others));
                    result.Add(coils.Contains(instance.Symbol) ? reference with { Contacts = lines } : reference);
                }

                continue;
            }

            if (instances.Count < 2)
            {
                continue;
            }

            if (document.Devices.TryGetValue(group.Key, out var device)
                && PartResolver.TryResolve(document, catalog, device.PartId, out var part)
                && TryClassifyRelay(document, catalog, part, device, instances, out var coil, out var contact))
            {
                var image = ContactImage(document, catalog, part, device, instances, contact);
                foreach (var instance in instances)
                {
                    var others = coil.Contains(instance.Symbol) ? contact : contact.Contains(instance.Symbol) ? coil : null;
                    var reference = ToReference(instance, others is null ? OtherLocations(instances, instance) : LocationsOf(instances, others));
                    result.Add(coil.Contains(instance.Symbol) ? reference with { Contacts = image } : reference);
                }

                continue;
            }

            foreach (var instance in instances)
            {
                result.Add(ToReference(instance, OtherLocations(instances, instance)));
            }
        }

        return ValueList.From(result.OrderBy(r => r.Location.SheetNumber).ThenBy(r => r.SymbolInstance));
    }

    /// <summary>
    /// A device whose coil is placed as a role: the coil and contact symbols and the contact image, one line per contact
    /// role in part order - one per placement, or a spare line (D-52; hidden by the project setting).
    /// </summary>
    private static bool TryRoleImage(
        ProjectDocument document,
        IReadOnlyList<Devices.DeviceFunction> pieces,
        out HashSet<SymbolInstanceId> coils,
        out HashSet<SymbolInstanceId> contacts,
        out ValueList<ContactImageLine> lines)
    {
        var coilPieces = pieces.Where(p => p.Role is not null && p.Kind == Devices.FunctionKind.Coil).ToList();
        var contactPieces = pieces.Where(p => p.Role is not null && p.Kind is Devices.FunctionKind.NormallyOpen or Devices.FunctionKind.NormallyClosed or Devices.FunctionKind.Changeover).ToList();
        coils = [.. coilPieces.SelectMany(p => p.Placements).Select(p => p.Symbol)];
        contacts = [.. contactPieces.SelectMany(p => p.Placements).Select(p => p.Symbol)];
        var spare = document.Settings.Drawing.ShowSpareContacts;
        lines = ValueList.From(contactPieces.SelectMany(p => p.IsFree
            ? spare ? [new ContactImageLine(p.PinText, null, p.Kind)] : []
            : p.Placements.Select(at => new ContactImageLine(p.PinText, at.Location, p.Kind))));
        return coils.Count > 0 && contactPieces.Count > 0;
    }

    /// <summary>True when the part has coil/contact internal links and partial symbols that each show only one role.</summary>
    private static bool TryClassifyRelay(ProjectDocument document, IPartCatalog catalog, Part part, Device device, List<Loc> instances, out HashSet<SymbolInstanceId> coil, out HashSet<SymbolInstanceId> contact)
    {
        coil = [];
        contact = [];
        var shownPins = instances.ToDictionary(i => i.Symbol, i => ShownPins(document, catalog, part, device, i));
        foreach (var link in PartPins.EffectiveInternalLinks(part, device.DynamicPinCount))
        {
            if (link.Kind is not (InternalLinkKind.Coil or InternalLinkKind.ContactNO or InternalLinkKind.ContactNC))
            {
                continue;
            }

            var target = link.Kind == InternalLinkKind.Coil ? coil : contact;
            foreach (var instance in instances.Where(i => shownPins[i.Symbol].Contains(link.A) || shownPins[i.Symbol].Contains(link.B)))
            {
                target.Add(instance.Symbol);
            }
        }

        return coil.Count > 0 && contact.Count > 0 && !coil.Overlaps(contact);
    }

    private static ValueList<ContactImageLine> ContactImage(ProjectDocument document, IPartCatalog catalog, Part part, Device device, List<Loc> instances, HashSet<SymbolInstanceId> contact)
    {
        var contacts = instances.Where(i => contact.Contains(i.Symbol)).Select(i => (Instance: i, Shown: ShownPins(document, catalog, part, device, i))).ToList();
        var links = PartPins.EffectiveInternalLinks(part, device.DynamicPinCount).Where(l => l.Kind is InternalLinkKind.ContactNO or InternalLinkKind.ContactNC).ToList();
        var lines = new List<ContactImageLine>();
        foreach (var link in links)
        {
            lines.AddRange(contacts
                .Where(c => c.Shown.Contains(link.A) && c.Shown.Contains(link.B))
                .Select(c => new ContactImageLine($"{link.A.Pin}-{link.B.Pin}", c.Instance.Location)));
        }

        // A symbol showing only part of a contact is still where that contact is drawn: it lists the pins it has.
        foreach (var (instance, shown) in contacts.Where(c => !links.Any(l => c.Shown.Contains(l.A) && c.Shown.Contains(l.B))))
        {
            var pins = links.SelectMany(l => new[] { l.A, l.B }).Where(shown.Contains).Select(p => p.Pin).Distinct();
            lines.Add(new ContactImageLine(string.Join("-", pins), instance.Location));
        }

        return ValueList.From(lines);
    }

    private static HashSet<LocalPinRef> ShownPins(ProjectDocument document, IPartCatalog catalog, Part part, Device device, Loc instance) =>
        [.. SymbolResolver.ShownPins(document, catalog, part, device, instance.Instance)];

    private static List<SheetZone> OtherLocations(List<Loc> instances, Loc self) =>
        instances.Where(i => i.Symbol != self.Symbol).Select(i => i.Location).OrderBy(z => z.SheetNumber).ThenBy(z => z.Zone, StringComparer.Ordinal).ToList();

    private static List<SheetZone> LocationsOf(List<Loc> instances, HashSet<SymbolInstanceId> ids) =>
        instances.Where(i => ids.Contains(i.Symbol)).Select(i => i.Location).OrderBy(z => z.SheetNumber).ThenBy(z => z.Zone, StringComparer.Ordinal).ToList();

    private static DeviceCrossReference ToReference(Loc instance, List<SheetZone> others) =>
        new()
        {
            SymbolInstance = instance.Symbol,
            Device = instance.Device,
            Location = instance.Location,
            Others = ValueList.From(others),
        };

    private static ValueList<OffSheetCrossReference> BuildOffSheetReferences(
        ProjectDocument document, IPartCatalog catalog, Dictionary<SheetId, SheetTemplate> templates, Dictionary<SymbolInstanceId, Loc> locations)
    {
        var breaks = new List<(SheetId Sheet, WireGraphicId Graphic, bool AtStart, WireId Wire, SheetZone Zone)>();
        foreach (var sheet in document.Sheets.Values)
        {
            if (!templates.TryGetValue(sheet.Id, out var template))
            {
                continue;
            }

            foreach (var graphic in sheet.WireGraphics.Values)
            {
                if (graphic.Start is OffSheetAnchor start)
                {
                    breaks.Add((sheet.Id, graphic.Id, true, graphic.WireId, new SheetZone(sheet.Number, ComputeZone(template, start.Position))));
                }

                if (graphic.End is OffSheetAnchor end)
                {
                    breaks.Add((sheet.Id, graphic.Id, false, graphic.WireId, new SheetZone(sheet.Number, ComputeZone(template, end.Position))));
                }
            }
        }

        var result = new List<OffSheetCrossReference>();
        foreach (var group in breaks.GroupBy(b => b.Wire))
        {
            var list = group.ToList();
            foreach (var current in list)
            {
                var others = list.Where(o => o.Graphic != current.Graphic || o.AtStart != current.AtStart).ToList();
                result.Add(new OffSheetCrossReference
                {
                    Sheet = current.Sheet,
                    Graphic = current.Graphic,
                    AtStart = current.AtStart,
                    Location = current.Zone,
                    Target = others.Count == 1 ? others[0].Zone : others.Count == 0 ? FarPinLocation(document, catalog, locations, current.Sheet, current.Graphic) : null,
                });
            }
        }

        return ValueList.From(result.OrderBy(r => r.Location.SheetNumber).ThenBy(r => r.Graphic).ThenBy(r => !r.AtStart));
    }

    /// <summary>
    /// A break with no matching break elsewhere (the wire is drawn on one sheet only, e.g. finished from a pin
    /// list): its target is where the wire's far pin is drawn - the first symbol, on another sheet, showing it.
    /// </summary>
    private static SheetZone? FarPinLocation(
        ProjectDocument document, IPartCatalog catalog, Dictionary<SymbolInstanceId, Loc> locations, SheetId sheetId, WireGraphicId graphicId)
    {
        var sheet = document.Sheets[sheetId];
        var graphic = sheet.WireGraphics[graphicId];
        if (!document.Wires.TryGetValue(graphic.WireId, out var wire)
            || DocumentPins(graphic).FirstOrDefault() is not { } near
            || !sheet.Symbols.TryGetValue(near.Symbol, out var nearSymbol))
        {
            return null;
        }

        var nearPin = new PinRef(nearSymbol.DeviceId, near.Pin.Port, near.Pin.Pin);
        var far = wire.A == nearPin ? wire.B : wire.A;
        if (!document.Devices.TryGetValue(far.Device, out var device) || !PartResolver.TryResolve(document, catalog, device.PartId, out var part))
        {
            return null;
        }

        return locations.Values
            .Where(l => l.Device == far.Device && l.Location.SheetNumber != sheet.Number && ShownPins(document, catalog, part, device, l).Contains(far.Local))
            .Select(l => (SheetZone?)l.Location)
            .OrderBy(z => z!.Value.SheetNumber)
            .ThenBy(z => z!.Value.Zone, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private static IEnumerable<PinGraphicAnchor> DocumentPins(WireGraphic graphic) => new[] { graphic.Start, graphic.End }.OfType<PinGraphicAnchor>();

    private sealed record Loc(SymbolInstance Instance, SheetZone Location)
    {
        public SymbolInstanceId Symbol => Instance.Id;

        public DeviceId Device => Instance.DeviceId;

        public string? SymbolId => Instance.SymbolId;
    }
}
