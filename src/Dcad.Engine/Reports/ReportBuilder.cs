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
            r.DeviceTag, r.PinText, r.Channel.Name, r.Kind.ToString(), r.Signal, r.LoadTag,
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
                device.Description.Length > 0 ? device.Description : part?.Description ?? string.Empty,
                DeviceProperties.Display(document, catalog, device),
                device.Parts.Count == 0 ? NoMaker : part?.Manufacturer ?? string.Empty,
                part?.Mpn ?? DeviceParts.MainText(device),
                part?.Group.Value ?? string.Empty,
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

    /// <summary>
    /// One row per part the devices use (P7, ADR 0023 §3: every part of <see cref="Device.Parts"/>, its quantities summed), by
    /// category, maker and part number, with the value (the first device's) and the tags ("F1, F2, F5"); then, apart, one row
    /// per block and value of the devices with no part yet (no maker, no part number). Splices, ground points and inline
    /// connectors are never ordered.
    /// </summary>
    public static ReportTable Bom(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var parts = new Parts(document, catalog);
        var groups = document.Devices.Values
            .SelectMany(d => DeviceParts.Quantities(d).Select(p =>
            {
                var (id, quantity) = p;
                return (Device: d, Id: id, Quantity: quantity);
            }))
            .GroupBy(u => u.Id)
            .Select(g => (Id: g.Key, Part: parts.Of(g.Key), Qty: g.Sum(u => u.Quantity), Devices: g.Select(u => u.Device).DistinctBy(d => d.Id).OrderBy(d => d.Tag, NaturalOrder.Instance).ToList()))
            .OrderBy(g => g.Part?.Group.Value ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Part?.Manufacturer ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Part?.Mpn ?? g.Id.Value, NaturalOrder.Instance)
            .ThenBy(g => g.Id)
            .Select(g => (g.Part, g.Qty, g.Devices, Category: g.Part?.Group.Value ?? string.Empty, Maker: g.Part?.Manufacturer ?? string.Empty, Mpn: g.Part?.Mpn ?? g.Id.Value, Description: g.Part?.Description ?? string.Empty))
            .ToList();

        var partless = document.Devices.Values
            .Where(d => DeviceParts.LacksPart(d) && !ConnectionDevices.Is(d))
            .Select(d => (Device: d, Block: BlockOf(document, catalog, d), Value: ValueKey(document, catalog, d)))
            .GroupBy(u => (Type: u.Block?.Id.Value ?? string.Empty, u.Value))
            .Select(g => (
                Part: (Part?)null,
                Qty: g.Count(),
                Devices: g.Select(u => u.Device).OrderBy(d => d.Tag, NaturalOrder.Instance).ToList(),
                Category: g.First().Block is { } block ? ProductGroups.StartingWith(catalog, block.Id)?.Value ?? string.Empty : string.Empty,
                Maker: string.Empty,
                Mpn: string.Empty,
                Description: g.First().Block?.NameIn("en") ?? string.Empty))
            .OrderBy(g => g.Category, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Description, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Devices[0].Tag, NaturalOrder.Instance);

        var rows = new List<IReadOnlyList<object?>>();
        foreach (var (_, qty, devices, category, maker, mpn, description) in groups.Concat(partless))
        {
            rows.Add([rows.Count + 1, qty, maker, mpn, description, category, DeviceProperties.Display(document, catalog, devices[0]), string.Join(", ", devices.Select(d => d.Tag))]);
        }

        return new ReportTable(ReportIds.Bom, BomColumns, rows);
    }

    // What makes two devices with no part the same order line: the value shown, else every value the device holds.
    private static string ValueKey(ProjectDocument document, IPartCatalog catalog, Device device) =>
        DeviceProperties.Display(document, catalog, device) is { Length: > 0 } shown ? shown
        : string.Join(";", device.Functions.Values.SelectMany(f => f.Values).Select(v => $"{v.Key}={v.Value}").Order(StringComparer.Ordinal));

    // The block a device with no part is listed by: its main block, else its first.
    private static FunctionDefinition? BlockOf(ProjectDocument document, IPartCatalog catalog, Device device)
    {
        FunctionDefinition? first = null;
        foreach (var function in device.Functions.Values)
        {
            if (FunctionTypes.TryFind(document, catalog, function.Type, out var block))
            {
                if (block.Main)
                {
                    return block;
                }

                first ??= block;
            }
        }

        return first;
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
    }
}
