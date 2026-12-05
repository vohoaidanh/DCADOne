// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Electrical;

namespace Dcad.Engine.Reports;

/// <summary>
/// RP-03 (M6-T2): the device list, the wire list and the bill of materials of a document - pure functions of the
/// document and the catalog (and the nets, for the wire list's signal), in a deterministic order, with no UI types and
/// nothing localized: the column headers and the category names are the renderer's, in the chosen language. Wire length,
/// harness and terminals (06 §7) join <see cref="WireList"/> with U4.
/// </summary>
public static class ReportBuilder
{
    /// <summary>The maker of a part that stands in for a real one (SF-07): there is nothing to buy yet.</summary>
    public const string NoMaker = "—";

    private static readonly ReportColumn[] DeviceColumns =
    [
        new("tag", ReportValueKind.Text), new("description", ReportValueKind.Text), new("value", ReportValueKind.Text),
        new("maker", ReportValueKind.Text), new("mpn", ReportValueKind.Text), new("category", ReportValueKind.Text),
        new("location", ReportValueKind.Text), new("parent", ReportValueKind.Text), new("pages", ReportValueKind.Text),
    ];

    private static readonly ReportColumn[] WireColumns =
    [
        new("number", ReportValueKind.Text), new("signal", ReportValueKind.Text), new("csa", ReportValueKind.Number),
        new("color", ReportValueKind.Text), new("type", ReportValueKind.Text), new("from", ReportValueKind.Text),
        new("to", ReportValueKind.Text), new("pages", ReportValueKind.Text), new("locked", ReportValueKind.Boolean),
    ];

    private static readonly ReportColumn[] BomColumns =
    [
        new("item", ReportValueKind.Count), new("qty", ReportValueKind.Count), new("maker", ReportValueKind.Text),
        new("mpn", ReportValueKind.Text), new("description", ReportValueKind.Text), new("category", ReportValueKind.Text),
        new("value", ReportValueKind.Text), new("tags", ReportValueKind.Text),
    ];

    /// <summary>Built-in parts with nothing to buy: a splice, a body ground point, the inline connector placeholder.</summary>
    public static bool IsLeftOutOfBom(PartId part) =>
        part == BuiltInParts.Splice || part == BuiltInParts.GroundPoint || part == BuiltInParts.InlineConnector;

    /// <summary>The report <paramref name="id"/> (<see cref="ReportIds"/>); null for an id dcad does not build.</summary>
    public static ReportTable? Build(string id, ProjectDocument document, IPartCatalog catalog) => id switch
    {
        ReportIds.Devices => DeviceList(document, catalog),
        ReportIds.Wires => WireList(document, catalog),
        ReportIds.Bom => Bom(document, catalog),
        ReportIds.IoList => IoListReport(document, catalog),
        ReportIds.Pinout => PinoutReport(document, catalog),
        ReportIds.Networks => NetworksReport(document),
        _ => null,
    };

    // CR-31: the kind and status cells hold the enum names (IoKind, IoStatus); ReportText names them in a language.
    private static readonly ReportColumn[] IoColumns =
    [
        new("device", ReportValueKind.Text), new("pin", ReportValueKind.Text), new("channel", ReportValueKind.Text),
        new("kind", ReportValueKind.Text), new("signal", ReportValueKind.Text), new("load", ReportValueKind.Text),
        new("loadCurrent", ReportValueKind.Number), new("rating", ReportValueKind.Number), new("status", ReportValueKind.Text),
        new("notes", ReportValueKind.Text),
    ];

    private static readonly ReportColumn[] PinoutColumns =
    [
        new("device", ReportValueKind.Text), new("pin", ReportValueKind.Text), new("name", ReportValueKind.Text),
        new("channel", ReportValueKind.Text), new("kind", ReportValueKind.Text), new("signal", ReportValueKind.Text),
        new("wires", ReportValueKind.Text), new("goesTo", ReportValueKind.Text), new("csa", ReportValueKind.Number),
        new("color", ReportValueKind.Text), new("pages", ReportValueKind.Text),
    ];

    private static readonly ReportColumn[] NetworkColumns =
    [
        new("network", ReportValueKind.Text), new("bus", ReportValueKind.Text), new("bitrate", ReportValueKind.Count),
        new("members", ReportValueKind.Text), new("terminations", ReportValueKind.Text),
    ];

    /// <summary>CR-31: the I/O list - every channel of every controller, its load and status.</summary>
    public static ReportTable IoListReport(ProjectDocument document, IPartCatalog catalog) =>
        new(ReportIds.IoList, IoColumns, [.. Electrical.IoList.Build(document, catalog).Select(r => (IReadOnlyList<object?>)
        [
            r.DeviceTag, $"{r.Pin.Port}.{r.Pin.Pin}", r.Channel.ChannelName, r.Kind.ToString(), r.Signal, r.LoadTag,
            r.LoadCurrentA, r.RatingA, r.Status.ToString(), r.Notes,
        ])]);

    /// <summary>CR-31: the pinout of every controller, one after the other.</summary>
    public static ReportTable PinoutReport(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        var rows = new List<IReadOnlyList<object?>>();
        foreach (var device in Electrical.IoList.Controllers(document, catalog))
        {
            rows.AddRange(Electrical.Pinout.Build(document, catalog, device.Id).Select(r => (IReadOnlyList<object?>)
            [
                device.Tag, $"{r.Pin.Port}.{r.Pin.Pin}", r.Name, r.ChannelName, r.Kind?.ToString() ?? string.Empty, r.Signal,
                r.Wires, r.GoesTo, r.CsaMm2, r.Colour, r.Pages,
            ]));
        }

        return new ReportTable(ReportIds.Pinout, PinoutColumns, rows);
    }

    /// <summary>CR-31: the networks by name, with their members' tags and where they are terminated.</summary>
    public static ReportTable NetworksReport(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        string Tag(DeviceId? id) => id is { } d && document.Devices.TryGetValue(d, out var device) ? device.Tag : "—";
        return new ReportTable(ReportIds.Networks, NetworkColumns, [.. document.Networks.Values
            .OrderBy(n => n.Name, NaturalOrder.Instance)
            .Select(n => (IReadOnlyList<object?>)
            [
                n.Name, n.Kind.ToString(), n.BitrateKbps,
                string.Join(", ", n.Members.Select(m => Tag(m.Device))),
                string.Join(", ", n.Terminations.Select(t => $"{Tag(t.Device)} {t.ResistanceOhm.ToString(System.Globalization.CultureInfo.InvariantCulture)} Ω")),
            ])]);
    }

    /// <summary>Every device by tag (natural order): what it is, where it is and the pages that draw it ("1, 3").</summary>
    public static ReportTable DeviceList(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var parts = new Parts(document, catalog);
        var pages = DevicePages(document);
        var rows = new List<IReadOnlyList<object?>>(document.Devices.Count);
        foreach (var device in document.Devices.Values.OrderBy(d => d.Tag, NaturalOrder.Instance).ThenBy(d => d.Id))
        {
            var part = DeviceParts.MainId(device) is { } partId ? parts.Of(partId) : null;
            var parent = device.ParentId is { } parentId && document.Devices.TryGetValue(parentId, out var p) ? p.Tag : string.Empty;
            rows.Add(
            [
                device.Tag,
                device.Description.Length > 0 ? device.Description : parts.DescriptionOf(part),
                parts.ValueOf(part),
                Parts.MakerOf(part),
                part?.Mpn ?? DeviceParts.MainText(device),
                part?.Category.Value ?? string.Empty,
                device.Location ?? string.Empty,
                parent,
                PageList(pages, device.Id),
            ]);
        }

        return new ReportTable(ReportIds.Devices, DeviceColumns, rows);
    }

    /// <summary>Every wire by number (natural order): its signal (the net's name), CSA as a number, colour, wire type,
    /// both ends as TAG.PORT.PIN, the pages that draw it and whether its number is locked.</summary>
    public static ReportTable WireList(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var parts = new Parts(document, catalog);
        var nets = DerivedModel.For(document, catalog).Nets;
        var pages = new Dictionary<WireId, SortedSet<int>>();
        foreach (var sheet in document.Sheets.Values)
        {
            foreach (var graphic in sheet.WireGraphics.Values)
            {
                Add(pages, graphic.WireId, sheet.Number);
            }
        }

        string End(PinRef pin) =>
            (document.Devices.TryGetValue(pin.Device, out var device) ? device.Tag : "?") + "." + pin.Port + "." + pin.Pin;

        var rows = new List<IReadOnlyList<object?>>(document.Wires.Count);
        foreach (var wire in document.Wires.Values.OrderBy(w => w.Number, NaturalOrder.Instance).ThenBy(w => w.Id))
        {
            var type = wire.WireTypePartId is { } typeId ? parts.Of(typeId)?.Mpn ?? typeId.Value : string.Empty;
            rows.Add(
            [
                wire.Number,
                nets.TryGetByWire(wire.Id)?.SignalName ?? wire.SignalName ?? string.Empty,
                wire.CsaMm2,
                wire.Color,
                type,
                End(wire.A),
                End(wire.B),
                PageList(pages, wire.Id),
                wire.NumberLocked,
            ]);
        }

        return new ReportTable(ReportIds.Wires, WireColumns, rows);
    }

    /// <summary>One row per part the devices use (built-in splices and grounds left out), by category, maker and part
    /// number, with the quantity and the tags ("F1, F2, F5"); a part that stands in for a real one has no maker and its
    /// template's description.</summary>
    public static ReportTable Bom(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var parts = new Parts(document, catalog);
        var groups = document.Devices.Values
            .Where(d => DeviceParts.MainId(d) is { } id && !IsLeftOutOfBom(id))
            .GroupBy(d => DeviceParts.MainId(d)!.Value)
            .Select(g => (Id: g.Key, Part: parts.Of(g.Key), Tags: g.Select(d => d.Tag).Order(NaturalOrder.Instance).ToList()))
            .Select(g => (g.Id, g.Part, g.Tags, Category: g.Part?.Category.Value ?? string.Empty, Maker: Parts.MakerOf(g.Part), Mpn: g.Part?.Mpn ?? g.Id.Value))
            .OrderBy(g => g.Category, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Maker, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Mpn, NaturalOrder.Instance)
            .ThenBy(g => g.Id)
            .ToList();

        var rows = new List<IReadOnlyList<object?>>(groups.Count);
        for (var i = 0; i < groups.Count; i++)
        {
            var (_, part, tags, category, maker, mpn) = groups[i];
            rows.Add([i + 1, tags.Count, maker, mpn, parts.DescriptionOf(part), category, parts.ValueOf(part), string.Join(", ", tags)]);
        }

        return new ReportTable(ReportIds.Bom, BomColumns, rows);
    }

    private static Dictionary<DeviceId, SortedSet<int>> DevicePages(ProjectDocument document)
    {
        var pages = new Dictionary<DeviceId, SortedSet<int>>();
        foreach (var sheet in document.Sheets.Values)
        {
            foreach (var symbol in sheet.Symbols.Values)
            {
                Add(pages, symbol.DeviceId, sheet.Number);
            }
        }

        return pages;
    }

    private static void Add<TKey>(Dictionary<TKey, SortedSet<int>> pages, TKey key, int number)
        where TKey : notnull
    {
        if (!pages.TryGetValue(key, out var numbers))
        {
            pages[key] = numbers = [];
        }

        numbers.Add(number);
    }

    private static string PageList<TKey>(Dictionary<TKey, SortedSet<int>> pages, TKey key)
        where TKey : notnull =>
        pages.TryGetValue(key, out var numbers)
            ? string.Join(", ", numbers.Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            : string.Empty;

    /// <summary>Parts resolved once per report (project, then catalog, then built-in), with what a report shows of them.</summary>
    private sealed class Parts(ProjectDocument document, IPartCatalog catalog)
    {
        private readonly Dictionary<PartId, Part?> _parts = [];

        public Part? Of(PartId id)
        {
            if (!_parts.TryGetValue(id, out var part))
            {
                _parts[id] = part = PartResolver.TryResolve(document, catalog, id, out var found) ? found : null;
            }

            return part;
        }

        public static string MakerOf(Part? part) => part is null ? string.Empty : IsStandIn(part) ? NoMaker : part.Manufacturer;

        /// <summary>A part derived from a template (SF-05) reads as its template; a plain part of a symbol as itself.</summary>
        public string DescriptionOf(Part? part) =>
            part is null ? string.Empty
            : part.DerivedFrom is { } template && Of(template) is { Description.Length: > 0 } source ? source.Description
            : part.Description;

        public string ValueOf(Part? part)
        {
            if (part is null)
            {
                return string.Empty;
            }

            var read = part.DerivedFrom is { } template && Of(template) is { } source ? PartTemplates.DisplayValue(part, source, document.Settings) : string.Empty;
            return read.Length > 0 ? read : PartTemplates.DisplayValue(part, document.Settings);
        }

        // SF-07: a template, a part derived from one, a symbol's plain part, or a built-in generic placeholder.
        private static bool IsStandIn(Part part) =>
            PartTemplates.IsGeneric(part) || part.Id == BuiltInParts.Generic2Pin || part.Id == BuiltInParts.GenericDevice;
    }
}
