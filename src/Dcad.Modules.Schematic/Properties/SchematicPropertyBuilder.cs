// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Globalization;
using Dcad.Canvas.Avalonia;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Properties;

/// <summary>
/// The Schematic module's Properties (D-72, moved from the App with CR-12): devices, symbols, wires, splices, off-sheet
/// arrows, texts, labels, graphics, and the page when nothing else is selected - each kind its own section. Built once
/// per selection; the fields read the document they are given, so they follow every change. A multi-selection edits
/// the fields its entities share; the shell runs each edit as one transaction.
/// </summary>
internal sealed partial class SchematicPropertyBuilder
{
    private static readonly string[] Rotations = ["0", "90", "180", "270"];

    private readonly IUiHost _host;
    private readonly DocumentStore _store;
    private readonly Selected _selection;
    private readonly List<SymbolInstanceId> _symbols;
    private (DeviceId Splice, int Lines)? _spliceShown;

    public SchematicPropertyBuilder(PropertyContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _host = context.Host;
        _store = context.Store;
        _selection = new Selected(context.Selection);
        _symbols = [.. _selection.Symbols];
    }

    public PropertyContent? Build()
    {
        var document = _store.Current;
        var selection = _selection;
        var devices = selection.Devices.Where(document.Devices.ContainsKey).OrderBy(id => document.Devices[id].Tag, StringComparer.Ordinal).ToList();
        var wires = selection.Wires.Where(document.Wires.ContainsKey).ToList();
        var symbols = _symbols;
        var texts = selection.Of(EntityKind.Text).Select(id => new TextNoteId(id)).ToList();
        var labels = selection.Of(EntityKind.Label).Select(id => new SignalLabelId(id)).ToList();
        var graphics = selection.Of(EntityKind.SheetGraphic).Select(id => new SheetGraphicId(id)).ToList();
        var arrows = selection.Of(EntityKind.WireGraphic).Select(id => new WireGraphicId(id)).ToList();

        var sections = new List<PropertySection>();
        if (devices.Count > 0)
        {
            sections.Add(DeviceSection(devices));
            if (devices.Count == 1 && TechnicalSection(devices[0]) is { } technical)
            {
                sections.Add(technical);
            }
        }

        if (devices.Count > 0)
        {
            sections.Add(DeviceMoreSection(devices));
        }

        if (symbols.Count > 0)
        {
            if (symbols.Count == 1 && ChannelSection(symbols[0]) is { } channel)
            {
                sections.Add(channel); // CR-51
            }

            sections.Add(SymbolSection(symbols));
            if (TextsSection(symbols) is { } symbolTexts)
            {
                sections.Add(symbolTexts); // CR-19
            }
        }

        if (wires.Count > 0)
        {
            sections.AddRange(WireSections(wires));
        }

        if (texts.Count > 0)
        {
            sections.Add(TextSection(texts));
        }

        if (labels.Count > 0)
        {
            sections.Add(LabelSection(labels));
        }

        if (graphics.Count > 0)
        {
            sections.Add(GraphicSection(graphics));
        }

        if (arrows.Count == 1 && OffSheetSection(document, arrows[0]) is { } offSheet)
        {
            sections.Add(offSheet);
        }

        if (devices.Count == 1 && document.Devices[devices[0]] is { } device && IsSplice(document, device))
        {
            sections.Add(SpliceSection(device.Id));
        }

        if (devices.Count == 0 && wires.Count == 0 && symbols.Count == 0 && arrows.Count == 0 && texts.Count == 0 && labels.Count == 0 && graphics.Count == 0
            && (selection.Sheet ?? SchematicPages.For(_host).Active?.SheetId) is { } sheet && document.Sheets.ContainsKey(sheet) // CR-55: nothing selected is the page
            && (_host.ActiveDocument?.Kind ?? PageDocumentKind.KindId) == PageDocumentKind.KindId) // CR-25: not over a table
        {
            sections.AddRange(PageSections(document, sheet));
        }

        var preview = symbols.Count > 0 ? null : PreviewOf(document, devices, symbols); // CR-55: what is picked on the page is seen there
        if (sections.Count == 0 && preview is null)
        {
            return null;
        }

        return new PropertyContent
        {
            Sections = sections,
            IsMixed = IsMixed(selection.Items),
            Header = d => SummaryOf(selection.Items) ?? HeaderOf(d, selection.In(d)),
            Detail = d => DetailOf(d, selection.In(d)),
            Preview = preview is null ? null : new SymbolPreview { Symbol = preview },
            Actions = PartActionFor(document, devices, symbols),
            Pages = PagesFor(document, devices, wires),
            RebuildWhen = NeedsRebuild,
        };
    }

    /// <summary>D-109: the dialog's own pages - one device's connections and symbols, one wire's ends.</summary>
    private IReadOnlyList<PropertyPage> PagesFor(ProjectDocument document, List<DeviceId> devices, List<WireId> wires)
    {
        if (devices.Count == 1 && wires.Count == 0)
        {
            var links = new Lazy<DeviceLinksViewModel>(() => new DeviceLinksViewModel(_host, _store.Current, _store.Context.Parts, devices[0]));
            return
            [
                new PropertyPage(SchematicStrings.UiConnections, () => new DeviceConnectionsView { DataContext = links.Value }),
                new PropertyPage(SchematicStrings.UiSymbols, () => new DeviceSymbolsView { DataContext = links.Value }),
            ];
        }

        return wires.Count == 1 && devices.Count == 0 && document.Wires.ContainsKey(wires[0])
            ? [new PropertyPage(SchematicStrings.PropertiesWireEnds, () => new WireEndsView { DataContext = new WireEndsViewModel(_host, _store, wires[0]) })]
            : [];
    }

    /// <summary>CR-25: one device shown - *Assign part…* while it has a temporary part, *Change part…* once it has a real one; before it,
    /// for a channel box, *Choose channels…* (CR-50).</summary>
    private static List<PropertyAction> PartActionFor(ProjectDocument document, List<DeviceId> devices, List<SymbolInstanceId> symbols)
    {
        var symbol = symbols.Count == 1 ? document.Sheets.Values.Select(s => s.Symbols.GetValueOrDefault(symbols[0])).FirstOrDefault(s => s is not null) : null;
        var device = devices.Count == 1 ? document.Devices[devices[0]]
            : devices.Count == 0 && symbol is not null && document.Devices.TryGetValue(symbol.DeviceId, out var owner) ? owner : null;
        if (device is null)
        {
            return [];
        }

        var temporary = DeviceParts.MainId(device) is null;
        var part = new PropertyAction(temporary ? SchematicStrings.DeviceAssignCommercialPart : SchematicStrings.DeviceChangePart, "CHANGEPART");
        List<PropertyAction> actions = temporary ? [part] : [part, new PropertyAction(SchematicStrings.DeviceEditPart, "EDITCOMPONENT")]; // CR-55
        return symbol is { IsBox: true } ? [new PropertyAction(SchematicStrings.ContextChooseChannels + "…", "CHANNELBOX"), .. actions] : actions; // CR-50
    }

    // The sections themselves depend on more than the values: a device's part gives the Value field, the preview and a
    // symbol's variant choices; a symbol's variant or binding gives its preview and Channel rows; a splice has a line per
    // wire. Any of those changing rebuilds the sections.
    private bool NeedsRebuild(DocumentChangedEventArgs e)
    {
        var spliceChanged = _spliceShown is { } shown && !e.Changes.Wires.IsEmpty && e.After.Wires.Values.Count(w => w.Touches(shown.Splice)) != shown.Lines;
        var partChanged = e.Changes.Devices.Modified.Any(id => !DeviceParts.SameParts(e.Before.Devices[id], e.After.Devices[id])
            && (_selection.Devices.Contains(id) || _symbols.Count > 0));
        var pageChanged = _pageShown is { } page && RowsOf(e.After, page.Page) != page.Rows; // CR-46: another frame, or a value taken away
        return spliceChanged || partChanged || pageChanged || _symbols.Any(id => DrawnDifferently(e.Before, e.After, id));
    }

    private bool DrawnDifferently(ProjectDocument before, ProjectDocument after, SymbolInstanceId id)
    {
        var (was, now) = (SymbolIn(before, id), SymbolIn(after, id));
        return was is not null && now is not null
            && (was.Function != now.Function || !was.Box.Equals(now.Box)
                || SymbolLock.IsLocked(was) != SymbolLock.IsLocked(now)); // DP-G3: Lock / Unlock makes the place fields read only or not
    }

    /// <summary>The page each selected symbol is on, found once: symbols never move between pages, so a field reads its
    /// symbol with one lookup instead of a scan of every page on every document change.</summary>
    private readonly Dictionary<SymbolInstanceId, SheetId> _symbolPages = [];

    private SymbolInstance? SymbolIn(ProjectDocument document, SymbolInstanceId id)
    {
        if (!_symbolPages.TryGetValue(id, out var page))
        {
            if (document.Sheets.Values.FirstOrDefault(s => s.Symbols.ContainsKey(id)) is not { } sheet)
            {
                return null;
            }

            _symbolPages[id] = page = sheet.Id;
        }

        return document.Sheets.TryGetValue(page, out var on) && on.Symbols.TryGetValue(id, out var symbol) ? symbol : null;
    }

    /// <summary>Live preview symbol for a single selected device or symbol (SH-09, PN-11).</summary>
    private SymbolDef? PreviewOf(ProjectDocument document, List<DeviceId> devices, List<SymbolInstanceId> symbols)
    {
        var parts = _store.Context.Parts;
        if (symbols.Count == 1
            && document.Sheets.Values.SelectMany(s => s.Symbols.Values.Where(sym => sym.Id == symbols[0])).FirstOrDefault() is { } symMatch
            && document.Devices.TryGetValue(symMatch.DeviceId, out var symDevice)
            && DeviceParts.TryBody(document, parts, symDevice, out var symPart))
        {
            // The selected symbol as drawn (ADR 0021 §2), not the part's first role.
            return SymbolResolver.ForInstance(document, parts, symPart, symMatch)
                ?? new DefaultSymbolGenerator().Generate(symPart, [.. SymbolResolver.ShownPins(null, symPart, symDevice, symMatch)]);
        }

        if (devices.Count == 1 && symbols.Count == 0 && document.Devices.TryGetValue(devices[0], out var dev)
            && DeviceParts.TryBody(document, parts, dev, out var devPart))
        {
            var roles = SymbolResolver.Roles(document, parts, devPart);
            var role = roles.Count > 0 ? roles[0] : string.Empty;
            return SymbolResolver.Find(document, parts, devPart, role)
                ?? new DefaultSymbolGenerator().Generate(devPart, [.. DevicePins.Of(dev, devPart)]);
        }

        return null;
    }

    /// <summary>"3 symbols, 2 wires" when several things are selected (SC-PROP-09); a symbol's device is not counted beside it.</summary>
    public static string? SummaryOf(IEnumerable<EntityRef> selection)
    {
        var present = KindsIn(new Selected(selection));
        if (present.Sum(k => k.Count) < 2)
        {
            return null;
        }

        return string.Join(", ", present.Select(k => (k.Count == 1 ? k.One : k.Many).Replace("{0}", k.Count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)));
    }

    /// <summary>The selection holds more than one kind of thing (SC-PROP-09).</summary>
    public static bool IsMixed(IEnumerable<EntityRef> selection) => KindsIn(new Selected(selection)).Count > 1;

    private static List<(int Count, string One, string Many)> KindsIn(Selected selection)
    {
        var kinds = new (int Count, string One, string Many)[]
        {
            (selection.Symbols.Count, SchematicStrings.PropertiesCountSymbol, SchematicStrings.PropertiesCountSymbols),
            (selection.Wires.Count, SchematicStrings.PropertiesCountWire, SchematicStrings.PropertiesCountWires),
            (selection.Symbols.IsEmpty ? selection.Devices.Count : 0, SchematicStrings.PropertiesCountDevice, SchematicStrings.PropertiesCountDevices),
            (selection.Of(EntityKind.Label).Count(), SchematicStrings.PropertiesCountLabel, SchematicStrings.PropertiesCountLabels),
            (selection.Of(EntityKind.Text).Count(), SchematicStrings.PropertiesCountText, SchematicStrings.PropertiesCountTexts),
            (selection.Of(EntityKind.SheetGraphic).Count(), SchematicStrings.PropertiesCountGraphic, SchematicStrings.PropertiesCountGraphics),
            (selection.Of(EntityKind.WireGraphic).Count(), SchematicStrings.PropertiesCountArrow, SchematicStrings.PropertiesCountArrows),
        };
        return kinds.Where(k => k.Count > 0).ToList();
    }

    private static PropertyField Field(
        string label,
        Func<ProjectDocument, IReadOnlyList<string>> read,
        Func<ProjectDocument, string, PropertyEdit>? write = null,
        IReadOnlyList<string>? options = null,
        string? unit = null,
        Func<ProjectDocument, IReadOnlyList<string>>? suggestions = null,
        string? hint = null,
        bool clearable = false) =>
        ReferenceEquals(options, Toggle)
            ? new(label, read, write) { IsToggle = true, Hint = hint }
            : new(label, read, write, options) { Unit = unit is null ? null : _ => unit, Suggestions = suggestions, Hint = hint, Clearable = clearable };

    private static string Title(string kind, int count) => count == 1 ? kind : $"{kind} ({count})";

    /// <summary>"Wire 14", or a splice's tag: the header of one thing selected (SC-PROP-03, SC-PROP-04).</summary>
    private string? HeaderOf(ProjectDocument document, Selected selection)
    {
        if (selection.Wires.Count == 1 && selection.Devices.IsEmpty && selection.Symbols.IsEmpty)
        {
            return $"{SchematicStrings.PropertiesWire} {document.Wires[selection.Wires.First()].Number}";
        }

        if (selection.Devices.Count == 1 && selection.Wires.IsEmpty && IsSplice(document, document.Devices[selection.Devices.First()]))
        {
            return document.Devices[selection.Devices.First()].Tag;
        }

        // CR-25: one device (with or without its symbol picked) is named, as in the Properties dialog's title.
        if (selection.Devices.Count == 1 && selection.Wires.IsEmpty && selection.Symbols.Count <= 1)
        {
            return $"{SchematicStrings.PropertiesDevice} {document.Devices[selection.Devices.First()].Tag}";
        }

        var texts = selection.Items.Where(i => i.Kind == EntityKind.Text).Select(i => new TextNoteId(i.Id)).ToList();
        if (texts.Count == 1 && selection.Symbols.IsEmpty && selection.Wires.IsEmpty && selection.Devices.IsEmpty)
        {
            return SchematicStrings.PropertiesText;
        }

        var labels = selection.Items.Where(i => i.Kind == EntityKind.Label).Select(i => new SignalLabelId(i.Id)).ToList();
        if (labels.Count == 1 && selection.Symbols.IsEmpty && selection.Wires.IsEmpty && selection.Devices.IsEmpty)
        {
            var label = document.Sheets.Values.SelectMany(s => s.Labels.Values).FirstOrDefault(l => l.Id == labels[0]);
            return label is not null ? $"{SchematicStrings.PropertiesLabel} {label.SignalName}" : SchematicStrings.PropertiesLabel;
        }

        var graphics = selection.Items.Where(i => i.Kind == EntityKind.SheetGraphic).Select(i => new SheetGraphicId(i.Id)).ToList();
        if (graphics.Count == 1 && selection.Symbols.IsEmpty && selection.Wires.IsEmpty && selection.Devices.IsEmpty)
        {
            var g = document.Sheets.Values.SelectMany(s => s.Graphics.Values).FirstOrDefault(x => x.Id == graphics[0]);
            return g is not null ? PrimitiveName(g.Primitive) : SchematicStrings.PropertiesGraphic;
        }

        return null;
    }

    private bool IsSplice(ProjectDocument document, Device device) =>
        DeviceParts.TryBody(document, _store.Context.Parts, device, out var part) && part.Group == ProductGroupId.Splice;

    private static string PinText(ProjectDocument document, PinRef pin) =>
        document.Devices.TryGetValue(pin.Device, out var device) ? $"{device.Tag}.{pin.Port}.{pin.Pin}" : $"?.{pin.Port}.{pin.Pin}";

    private static string WireSpec(ProjectDocument document, Wire wire) =>
        $"{wire.Number} · {WireSizes.Label(wire.CsaMm2, document.Settings.WireSizeDisplay)} {wire.Color}";

    /// <summary>"K1.X1.87 → E1.X1.1 · 1.5 RD" for one wire, "Splice · 3 wires" for one splice.</summary>
    private string? DetailOf(ProjectDocument document, Selected selection)
    {
        if (selection.Wires.Count == 1 && selection.Devices.IsEmpty && selection.Symbols.IsEmpty)
        {
            var wire = document.Wires[selection.Wires.First()];
            return $"{PinText(document, wire.A)} → {PinText(document, wire.B)} · {WireSizes.Label(wire.CsaMm2, document.Settings.WireSizeDisplay)} {wire.Color}"; // CR-24
        }

        if (selection.Devices.Count == 1 && selection.Wires.IsEmpty && selection.Symbols.Count <= 1
            && !IsSplice(document, document.Devices[selection.Devices.First()])
            && DeviceParts.TryMain(document, _store.Context.Parts, document.Devices[selection.Devices.First()], out var part))
        {
            return string.IsNullOrWhiteSpace(part.Description) ? part.Id.Value : $"{part.Id.Value} · {part.Description}";
        }

        if (selection.Devices.Count == 1 && selection.Wires.IsEmpty && IsSplice(document, document.Devices[selection.Devices.First()]))
        {
            var splice = selection.Devices.First();
            var count = document.Wires.Values.Count(w => w.Touches(splice));
            return SchematicStrings.PropertiesSpliceDetail.Replace("{0}", count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        }

        // A label, graphic or text alone: a selection with anything else beside it has the summary header and no detail.
        if (selection.Items.Count != 1)
        {
            return null;
        }

        var only = selection.Items.First();
        if (only.Kind == EntityKind.Label)
        {
            var label = document.Sheets.Values.SelectMany(s => s.Labels.Values).FirstOrDefault(l => l.Id == new SignalLabelId(only.Id));
            return label?.AttachedWireId is { } wid && document.Wires.TryGetValue(wid, out var w)
                ? SchematicStrings.Format(SchematicStrings.PropLabelOnWire, w.Number)
                : SchematicStrings.PropLabelDetached;
        }

        return only.Kind switch
        {
            EntityKind.SheetGraphic => SchematicStrings.PropertiesGraphic,
            EntityKind.Text => SchematicStrings.PropertiesText,
            _ => null,
        };
    }

    private void SetLastCsa(double csa) => SchematicPages.For(_host).WireDefaults.LastCsaMm2 = csa;

    private void SetLastColor(string color) => SchematicPages.For(_host).WireDefaults.LastColor = color;

    private static string YesNo(bool value) => value ? PropertyField.True : PropertyField.False;

    /// <summary>D-110: passed as a field's options, it makes the field a check box.</summary>
    private static readonly IReadOnlyList<string> Toggle = [PropertyField.False, PropertyField.True];

    private static string Mm(double value) => Math.Round(value, 2).ToString(CultureInfo.InvariantCulture);

    /// <summary>CR-28: the step a typed position lands on - 0.5 mm, a fifth of the 2.5 mm grid pins sit on.</summary>
    internal const double PositionStepMm = 0.5;

    /// <summary>CR-28: a typed X or Y on <see cref="PositionStepMm"/> (30.26 → 30.5), so a symbol typed into place stays
    /// on the drawing's raster and its pins keep lining up with wires.</summary>
    internal static double OnPositionStep(double mm) => Math.Round(mm / PositionStepMm, MidpointRounding.AwayFromZero) * PositionStepMm;

    /// <summary>The selection by kind, as the sections read it.</summary>
    private sealed class Selected
    {
        public Selected(IEnumerable<EntityRef> items)
        {
            Items = [.. items];
            Devices = [.. Of(EntityKind.Device).Select(id => new DeviceId(id))];
            Wires = [.. Of(EntityKind.Wire).Select(id => new WireId(id))];
            Symbols = [.. Of(EntityKind.Symbol).Select(id => new SymbolInstanceId(id))];
            Sheet = Of(EntityKind.Sheet).Select(id => (SheetId?)new SheetId(id)).FirstOrDefault();
        }

        public ImmutableHashSet<EntityRef> Items { get; }

        public ImmutableHashSet<DeviceId> Devices { get; }

        public ImmutableHashSet<WireId> Wires { get; }

        public ImmutableHashSet<SymbolInstanceId> Symbols { get; }

        public SheetId? Sheet { get; }

        public IEnumerable<Guid> Of(string kind) => Items.Where(i => i.Kind == kind).Select(i => i.Id);

        /// <summary>What still exists in <paramref name="document"/> (the header is re-read before the selection is pruned).</summary>
        public Selected In(ProjectDocument document) => new(Items.Where(i => i.Kind switch
        {
            EntityKind.Device => document.Devices.ContainsKey(new DeviceId(i.Id)),
            EntityKind.Wire => document.Wires.ContainsKey(new WireId(i.Id)),
            EntityKind.Sheet => document.Sheets.ContainsKey(new SheetId(i.Id)),
            _ => true,
        }));
    }
}
