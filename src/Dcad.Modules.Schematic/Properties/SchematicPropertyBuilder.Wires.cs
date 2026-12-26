// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Properties;

/// <summary>The Wire section, a splice's wires and an off-sheet arrow (SC-PROP-03 … SC-PROP-05).</summary>
internal sealed partial class SchematicPropertyBuilder
{
    // Wires

    /// <summary>SC-PROP-04: the wires of a splice, one line each.</summary>
    private PropertySection SpliceSection(DeviceId splice)
    {
        var count = _store.Current.Wires.Values.Count(w => w.Touches(splice));
        _spliceShown = (splice, count);
        return new PropertySection(
            SchematicStrings.PropertiesSpliceWires,
            [.. Enumerable.Range(0, count).Select(i => Field(
                SchematicStrings.PropertiesWire,
                d => d.Wires.Values.Where(w => w.Touches(splice)).OrderBy(w => w.Number, StringComparer.Ordinal).Select(w => WireSpec(d, w)).Skip(i).Take(1).ToList()))]);
    }

    /// <summary>SC-PROP-05: an off-sheet arrow: its wire, the other end, and the way it points.</summary>
    private PropertySection? OffSheetSection(ProjectDocument document, WireGraphicId id)
    {
        var sheet = document.Sheets.Values.FirstOrDefault(s => s.WireGraphics.ContainsKey(id));
        if (sheet is null || !document.Wires.ContainsKey(sheet.WireGraphics[id].WireId)
            || (sheet.WireGraphics[id].Start is not OffSheetAnchor && sheet.WireGraphics[id].End is not OffSheetAnchor))
        {
            return null;
        }

        var sheetId = sheet.Id;
        WireGraphic? Graphic(ProjectDocument d) => d.Sheets.TryGetValue(sheetId, out var s) && s.WireGraphics.TryGetValue(id, out var g) ? g : null;
        static OffSheetAnchor? Arrow(WireGraphic g) => g.Start as OffSheetAnchor ?? g.End as OffSheetAnchor;

        Direction[] directions = [Direction.Left, Direction.Right, Direction.Up, Direction.Down];
        static string DirectionLabel(Direction direction) => direction switch
        {
            Direction.Left => SchematicStrings.PropertiesDirectionLeft,
            Direction.Right => SchematicStrings.PropertiesDirectionRight,
            Direction.Up => SchematicStrings.PropertiesDirectionUp,
            Direction.Down => SchematicStrings.PropertiesDirectionDown,
            _ => direction.ToString(),
        };

        string OtherEnd(ProjectDocument d)
        {
            if (Graphic(d) is not { } g || !d.Wires.TryGetValue(g.WireId, out var wire))
            {
                return string.Empty;
            }

            var here = (g.Start as PinGraphicAnchor ?? g.End as PinGraphicAnchor) is { } pin && d.Sheets[sheetId].Symbols.TryGetValue(pin.Symbol, out var symbol)
                ? new PinRef(symbol.DeviceId, pin.Pin.Port, pin.Pin.Pin)
                : wire.A;
            var other = wire.A == here ? wire.B : wire.A;

            // Where the canvas's cross-reference says it continues, also for a break with no drawing on the far page.
            var page = CrossReferenceCache.For(d, _store.Context.Parts).OffSheetReferences.FirstOrDefault(r => r.Graphic == id)?.Target?.SheetNumber;
            return page is { } number
                ? string.Create(CultureInfo.InvariantCulture, $"{SchematicStrings.PropertiesPage} {number} · {PinText(d, other)}")
                : PinText(d, other);
        }

        return new PropertySection(SchematicStrings.PropertiesOffSheet,
        [
            Field(SchematicStrings.PropertiesWireNumber, d => Graphic(d) is { } g && d.Wires.TryGetValue(g.WireId, out var w) ? [w.Number] : []),
            Field(SchematicStrings.PropertiesOffSheetOther, d => [OtherEnd(d)]),
            Field(SchematicStrings.PropertiesOffSheetDirection, d => Graphic(d) is { } g && Arrow(g) is { } a ? [DirectionLabel(a.Direction)] : [],
                (d, v) => Graphic(d) is { } g && Arrow(g) is { } a && directions.Where(x => DirectionLabel(x) == v).Cast<Direction?>().FirstOrDefault() is { } direction
                    ? PropertyEdit.Of([new UpdateWireGraphic(sheetId, g.Start is OffSheetAnchor
                        ? g with { Start = a with { Direction = direction } }
                        : g with { End = a with { Direction = direction } })])
                    : PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidChoice, v)),
                [.. directions.Select(DirectionLabel)]),
        ]);
    }

    private static IEnumerable<WireGraphic> DrawingsOf(ProjectDocument document, WireId wire) =>
        document.Sheets.Values.SelectMany(s => s.WireGraphics.Values).Where(g => g.WireId == wire);

    /// <summary>Manual if any drawing of the wire is, since that is what a reset would change.</summary>
    private static string RoutingOf(ProjectDocument document, WireId wire) =>
        DrawingsOf(document, wire).Any(g => g.Routing == WireRouting.Manual) ? SchematicStrings.PropertiesRoutingManual : SchematicStrings.PropertiesRoutingAuto;

    private static string SegmentsOf(ProjectDocument document, WireId wire) =>
        DrawingsOf(document, wire).FirstOrDefault(g => g.Routing == WireRouting.Manual) is { } manual
            ? (manual.Vertices.Count + 1).ToString(CultureInfo.InvariantCulture)
            : "—";

    /// <summary>Only Auto is a choice: going Manual happens by reshaping, because the router's path is not in the document.</summary>
    private static PropertyEdit ResetRouting(ProjectDocument document, List<WireId> ids) =>
        PropertyEdit.Of(document.Sheets.Values.SelectMany(sheet =>
        {
            var manual = sheet.WireGraphics.Values.Where(g => g.Routing == WireRouting.Manual && ids.Contains(g.WireId)).Select(g => g.Id).ToList();
            return manual.Count == 0 ? [] : new IDocumentCommand[] { new SetWireRouting(sheet.Id, ValueList.From(manual), WireRouting.Auto) };
        }));

    /// <summary>CR-55: what a wire is asked for - number, size, colour, signal; the rest folded under More.</summary>
    private IEnumerable<PropertySection> WireSections(List<WireId> ids)
    {
        string[] few =
        [
            SchematicStrings.PropertiesWireNumberLocked, SchematicStrings.PropertiesWireFrom, SchematicStrings.PropertiesWireTo, SchematicStrings.PropertiesWireType,
            SchematicStrings.PropertiesWireTwist, SchematicStrings.PropertiesWireRouting, SchematicStrings.PropertiesWireSegments,
        ];
        var all = WireFields(ids);
        yield return new PropertySection(Title(SchematicStrings.PropertiesWire, ids.Count), [.. all.Where(x => !few.Contains(x.Label))]);
        yield return new PropertySection(SchematicStrings.PropertiesDeviceMore, [.. all.Where(x => few.Contains(x.Label))]) { StartsFolded = true };
    }

    private IReadOnlyList<PropertyField> WireFields(List<WireId> ids)
    {
        IReadOnlyList<string> Read(ProjectDocument d, Func<Wire, string> value) =>
            ids.Where(d.Wires.ContainsKey).Select(id => value(d.Wires[id])).ToList();

        PropertyEdit Update(ProjectDocument d, Func<Wire, Wire> change) =>
            PropertyEdit.Of(ids.Where(d.Wires.ContainsKey).Select(id => d.Wires[id]).Select(old => (Old: old, New: change(old)))
                .Where(p => p.New != p.Old).Select(p => (IDocumentCommand)new UpdateWire(p.New)));

        static string Pin(ProjectDocument d, PinRef pin) =>
            d.Devices.TryGetValue(pin.Device, out var device) ? $"{device.Tag}.{pin.Port}.{pin.Pin}" : $"?.{pin.Port}.{pin.Pin}";

        return
        [
            // RP-07: a padlock after the label while every wire shown is locked.
            Field(SchematicStrings.PropertiesWireNumber + (ids.All(id => _store.Current.Wires.TryGetValue(id, out var w) && w.NumberLocked) ? " 🔒" : string.Empty),
                d => Read(d, w => w.Number),
                ids.Count == 1 ? (d, v) => string.IsNullOrWhiteSpace(v) ? PropertyEdit.Invalid(SchematicStrings.PropWireNeedsNumber) : Update(d, w => w with { Number = v.Trim() }) : null),
            Field(SchematicStrings.PropertiesWireNumberLocked, d => Read(d, w => YesNo(w.NumberLocked)),
                (d, v) => Update(d, w => w with { NumberLocked = v == PropertyField.True }), Toggle, hint: SchematicStrings.HintWireNumberLocked),
            Field(SchematicStrings.PropertiesWireFrom, d => Read(d, w => Pin(d, w.A))),
            Field(SchematicStrings.PropertiesWireTo, d => Read(d, w => Pin(d, w.B))),
            // CR-25: read and typed in the project's wire size (mm² or AWG, CR-24); a size left as it was is not rewritten.
            new PropertyField(SchematicStrings.PropertiesWireCsa, d => Read(d, w => WireSizes.Number(w.CsaMm2, d.Settings.WireSizeDisplay)),
                (d, v) => WireSizes.TryParse(v, out var csa, d.Settings.WireSizeDisplay) && csa > 0
                    ? Update(d, w => WireSizes.Number(w.CsaMm2, d.Settings.WireSizeDisplay) == v.Trim() ? w : w with { CsaMm2 = csa }) with { Applied = () => SetLastCsa(csa) }
                    : PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidCsa, v)))
            {
                Suggestions = d => [.. WireSizes.Standard(d.Settings.WireSizeDisplay).Select(s => WireSizes.Number(s, d.Settings.WireSizeDisplay))],
                Unit = d => d.Settings.WireSizeDisplay == WireSizeDisplay.Awg ? "AWG" : "mm²",
            },
            // CR-28: the insulation colour and a tracer stripe, each picked from the project's colour table (two-colour
            // wires: YE/GN = yellow with a green stripe); stored as one colour text, "YE" or "YE/GN".
            new PropertyField(SchematicStrings.PropertiesWireColor, d => Read(d, w => BaseOf(w.Color)),
                (d, v) => string.IsNullOrWhiteSpace(v)
                    ? PropertyEdit.Invalid(SchematicStrings.PropWireNeedsColor)
                    : Update(d, w => w with { Color = Compose(v, StripeOf(w.Color)) }) with { Applied = () => SetLastColor(v.Trim().ToUpperInvariant()) },
                [])
            {
                Swatches = ColourSwatches,
                Hint = SchematicStrings.HintWireColour,
            },
            new PropertyField(SchematicStrings.PropertiesWireStripe, d => Read(d, w => StripeOf(w.Color)),
                (d, v) => Update(d, w => w with { Color = Compose(BaseOf(w.Color), v) }),
                [])
            {
                Swatches = d => [new ColourSwatch(string.Empty, 0, SchematicStrings.PropertiesNoStripe), .. ColourSwatches(d)],
                Hint = SchematicStrings.HintWireStripe,
            },
            // CR-32: the name is drawn as the wire's labels (Pages.SignalNames); "(none)" takes it and them away.
            Field(SchematicStrings.PropertiesWireSignal, d => Read(d, w => w.SignalName ?? string.Empty),
                (d, v) => PropertyEdit.Of(Pages.SignalNames.Set(d, _store.Context.Parts, ids, v)), suggestions: SignalNames,
                hint: SchematicStrings.HintWireSignal, clearable: true),
            Field(SchematicStrings.PropertiesWireType, d => Read(d, w => w.WireTypePartId?.Value ?? string.Empty),
                (d, v) => string.IsNullOrWhiteSpace(v) ? Update(d, w => w with { WireTypePartId = null })
                    : PartId.TryParse(v.Trim(), out var type) ? Update(d, w => w with { WireTypePartId = type })
                    : PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidPartId, v)),
                suggestions: WireTypes, hint: SchematicStrings.HintWireType),
            Field(SchematicStrings.PropertiesWireTwist, d => Read(d, w => w.TwistGroup ?? string.Empty),
                (d, v) => Update(d, w => w with { TwistGroup = string.IsNullOrWhiteSpace(v) ? null : v.Trim() }),
                suggestions: d => Distinct(d.Wires.Values.Select(w => w.TwistGroup)), hint: SchematicStrings.HintWireTwist, clearable: true),
            // CR-32: the shield group and the marker text wait for the cable work (multi-core and shielded cables): kept in the
            // file, not offered until they do something.
            Field(SchematicStrings.PropertiesWireRouting, d => Read(d, w => RoutingOf(d, w.Id)),
                (d, v) => v == SchematicStrings.PropertiesRoutingAuto ? ResetRouting(d, ids) : PropertyEdit.None,
                [SchematicStrings.PropertiesRoutingAuto, SchematicStrings.PropertiesRoutingManual], hint: SchematicStrings.HintWireRouting),
            Field(SchematicStrings.PropertiesWireSegments, d => Read(d, w => SegmentsOf(d, w.Id))),
        ];
    }

    /// <summary>CR-28: a wire colour's base ("YE" of "YE/GN").</summary>
    internal static string BaseOf(string colour) => colour.Split('/', 2)[0].Trim();

    /// <summary>CR-28: a wire colour's tracer stripe ("GN" of "YE/GN"); empty for a one-colour wire.</summary>
    internal static string StripeOf(string colour) => colour.Split('/', 2) is [_, var stripe] ? stripe.Trim() : string.Empty;

    /// <summary>CR-28: a colour from its base and stripe; no stripe (or the same colour) = the base alone.</summary>
    internal static string Compose(string baseColour, string stripe)
    {
        var (b, s) = (baseColour.Trim().ToUpperInvariant(), stripe.Trim().ToUpperInvariant());
        return s.Length == 0 || s == b ? b : $"{b}/{s}";
    }

    /// <summary>CR-28: the wire types (cable materials) the library and the project have, by part id.</summary>
    private IReadOnlyList<string> WireTypes(ProjectDocument document) =>
        Distinct(_store.Context.Parts.Parts.Concat(document.LocalParts.Values).Where(p => p.Group == ProductGroupId.WireType).Select(p => (string?)p.Id.Value));

    /// <summary>CR-25: the signal names the project's wires and labels have, offered while typing one.</summary>
    internal static IReadOnlyList<string> SignalNames(ProjectDocument document) =>
        Distinct(document.Wires.Values.Select(w => w.SignalName).Concat(document.Sheets.Values.SelectMany(s => s.Labels.Values.Select(l => (string?)l.SignalName))));

    private static IReadOnlyList<string> Distinct(IEnumerable<string?> values) =>
        [.. values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!).Distinct(StringComparer.Ordinal).Order(StringComparer.OrdinalIgnoreCase)];

    /// <summary>S9: the project's colour table as a palette, in code order, named in the UI language when it has a name.</summary>
    internal static IReadOnlyList<ColourSwatch> ColourSwatches(ProjectDocument document) =>
        [.. document.ColorTable.Values.OrderBy(c => c.Code, StringComparer.Ordinal).Select(c => new ColourSwatch(c.Code, c.Rgb, NameOf(c)))];

    private static string NameOf(ColorDefinition colour)
    {
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return colour.Names.TryGetValue(language, out var name) || colour.Names.TryGetValue("en", out name) ? $"{colour.Code} · {name}" : colour.Code;
    }
}
