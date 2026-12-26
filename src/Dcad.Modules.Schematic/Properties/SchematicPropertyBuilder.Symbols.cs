// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Extensions;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Properties;

/// <summary>The Symbol section (SY-14, SY-22, MD-14): device, variant, channels, second line, place.</summary>
internal sealed partial class SchematicPropertyBuilder
{
    // Symbols

    private PropertySection SymbolSection(List<SymbolInstanceId> ids)
    {
        List<(SheetId Sheet, SymbolInstance Symbol)> Find(ProjectDocument d) =>
            [.. ids.Select(id => (Id: id, Symbol: SymbolIn(d, id))).Where(x => x.Symbol is not null).Select(x => (_symbolPages[x.Id], x.Symbol!))];

        IReadOnlyList<string> Read(ProjectDocument d, Func<SymbolInstance, string> value) => Find(d).Select(x => value(x.Symbol)).ToList();

        PropertyEdit PerSymbol(ProjectDocument d, Func<SheetId, SymbolInstance, IDocumentCommand?> command) =>
            PropertyEdit.Of(Find(d).Select(x => command(x.Sheet, x.Symbol)).OfType<IDocumentCommand>());

        PropertyEdit Coordinate(ProjectDocument d, string v, bool x)
        {
            if (!double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var typed))
            {
                return PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidCoordinate, v));
            }

            var target = OnPositionStep(typed);

            return PerSymbol(d, (sheet, s) =>
            {
                var delta = x ? new Point2(target - s.Position.X, 0) : new Point2(0, target - s.Position.Y);
                return delta == Point2.Origin ? null : new MoveSymbols(sheet, [s.Id], delta);
            });
        }

        // DP-G3: a locked symbol's place, turn and mirror are read only (the label says why); Unlock to move it.
        var locked = Find(_store.Current).Any(x => SymbolLock.IsLocked(x.Symbol));
        var boxes = Find(_store.Current).Any(x => x.Symbol.IsBox); // CR-50: a box is not turned
        string Place(string label) => locked ? $"{label} 🔒" : label;
        Func<ProjectDocument, string, PropertyEdit>? Movable(Func<ProjectDocument, string, PropertyEdit> write) =>
            locked ? null : (d, v) => Find(d).Any(x => SymbolLock.IsLocked(x.Symbol)) ? PropertyEdit.Invalid(SchematicStrings.SymbolLockedTip) : write(d, v);

        Func<ProjectDocument, string, PropertyEdit>? Turnable(Func<ProjectDocument, string, PropertyEdit> write) => boxes ? null : Movable(write);

        return new PropertySection(Title(SchematicStrings.PropertiesSymbol, ids.Count),
        [
            VariantField(Find, Read, PerSymbol),
            .. GroundFields(Find, Read, PerSymbol),
            Field(Place("X"), d => Read(d, s => Mm(s.Position.X)), Movable((d, v) => Coordinate(d, v, x: true)), unit: "mm"),
            Field(Place("Y"), d => Read(d, s => Mm(s.Position.Y)), Movable((d, v) => Coordinate(d, v, x: false)), unit: "mm"),
            Field(Place(SchematicStrings.PropertiesSymbolRotation), d => Read(d, s => s.Rotation.ToDegrees().ToString(CultureInfo.InvariantCulture)),
                Turnable((d, v) => Array.IndexOf(Rotations, v) is var target and >= 0
                    ? PerSymbol(d, (sheet, s) => (target - (int)s.Rotation + 4) % 4 is var by and > 0 ? new RotateSymbols(sheet, [s.Id], (Rotation)by) : null)
                    : PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidRotation, v))),
                Rotations),
            Field(Place(SchematicStrings.PropertiesSymbolMirrored), d => Read(d, s => YesNo(s.Mirrored)),
                Turnable((d, v) => PerSymbol(d, (sheet, s) => s.Mirrored != (v == PropertyField.True) ? new MirrorSymbols(sheet, [s.Id]) : null)),
                Toggle),
        ])
        { StartsFolded = true }; // CR-55: the mouse and R do this on the page
    }

    /// <summary>CR-51: what is said of the one I/O channel a symbol draws - its signal, what it goes to, and which way its pin points; null for
    /// any other symbol.</summary>
    private PropertySection? ChannelSection(SymbolInstanceId id)
    {
        var catalog = _store.Context.Parts;
        (Device Device, DeviceChannel Channel)? Read(ProjectDocument d) =>
            SymbolIn(d, id) is { } symbol && symbol.Only is { } function && d.Devices.TryGetValue(symbol.DeviceId, out var device)
            && DeviceIo.Find(d, catalog, device, function) is { } channel ? (device, channel) : null;
        if (Read(_store.Current) is null)
        {
            return null;
        }

        PropertyEdit Change(ProjectDocument d, Func<DeviceFunction, DeviceFunction> change)
        {
            if (Read(d) is not { } now)
            {
                return PropertyEdit.None;
            }

            var old = now.Device.Functions[now.Channel.Function];
            var changed = change(old);
            return changed == old ? PropertyEdit.None : PropertyEdit.Of([new SetFunction(now.Device.Id, now.Channel.Function, changed)]);
        }

        PropertyEdit Load(ProjectDocument d, string tag) =>
            tag.Trim() is not { Length: > 0 } typed ? Change(d, f => f with { Load = null })
            : d.Devices.Values.FirstOrDefault(x => string.Equals(x.Tag, typed, StringComparison.OrdinalIgnoreCase)) is { } load ? Change(d, f => f with { Load = load.Id })
            : PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropNoDeviceWithTag, typed));

        var fields = new List<PropertyField>
        {
            Field(SchematicStrings.TextChannelSignal, d => Read(d) is { } now ? [now.Channel.Signal] : [], (d, v) => Change(d, f => f with { Signal = v.Trim() })),
            Field(SchematicStrings.TextChannelLoad, d => Read(d) is { } now ? [now.Channel.Load is { } load && d.Devices.TryGetValue(load, out var to) ? to.Tag : string.Empty] : [],
                Load, suggestions: d => [.. d.Devices.Values.Select(x => x.Tag).Order(StringComparer.OrdinalIgnoreCase)]),
        };
        if (SymbolIn(_store.Current, id) is { IsBox: true })
        {
            string[] ways = [SchematicStrings.BoxSideBottom, SchematicStrings.BoxSideRight, SchematicStrings.BoxSideTop, SchematicStrings.BoxSideLeft];
            fields.Add(Field(
                SchematicStrings.BoxSide,
                d => SymbolIn(d, id) is { IsBox: true } s
                    ? [ways[s.Box[0].Side switch { BoxSide.Right => 1, BoxSide.Top => 2, BoxSide.Left => 3, _ => 0 }]]
                    : [],
                (d, v) => SymbolIn(d, id) is { IsBox: true } s && Array.IndexOf(ways, v) is >= 0 and var way
                    && ChannelBox.Turned(null, (Rotation)way, mirror: false) is var side && side != s.Box[0].Side
                    ? PropertyEdit.Of([new SetBox(_symbolPages[id], id, [s.Box[0] with { Side = side }])])
                    : PropertyEdit.None,
                ways));
        }

        return new PropertySection(SchematicStrings.PropertiesChannel, fields);
    }

    /// <summary>SY-22: the roles every selected symbol can draw; a symbol with none has only the generated one.</summary>
    private PropertyField VariantField(
        Func<ProjectDocument, List<(SheetId Sheet, SymbolInstance Symbol)>> find,
        Func<ProjectDocument, Func<SymbolInstance, string>, IReadOnlyList<string>> read,
        Func<ProjectDocument, Func<SheetId, SymbolInstance, IDocumentCommand?>, PropertyEdit> perSymbol)
    {
        if (find(_store.Current).Any(x => x.Symbol.IsBox))
        {
            return Field(SchematicStrings.PropertiesSymbolVariant, d => read(d, s => BoxText(s)));
        }

        string Label(string? role) => role ?? SchematicStrings.PropertiesVariantGenerated;
        IReadOnlyList<string> Roles(ProjectDocument d, SymbolInstance s) =>
            d.Devices.TryGetValue(s.DeviceId, out var device) && DeviceParts.TryBody(d, _store.Context.Parts, device, out var part)
                ? SymbolResolver.Roles(d, _store.Context.Parts, part)
                : [];

        var document = _store.Current;
        var shared = find(document).Select(x => Roles(document, x.Symbol)).Aggregate((IEnumerable<string>?)null, (all, roles) => all is null ? roles : all.Intersect(roles))?.ToList() ?? [];
        return Field(
            SchematicStrings.PropertiesSymbolVariant,
            d => read(d, s => Label(s.Function)),
            (d, v) => perSymbol(d, (sheet, s) =>
            {
                var role = v == SchematicStrings.PropertiesVariantGenerated ? null : v;
                return s.Function == role ? null : new SetSymbolVariant(sheet, s.Id, role);
            }),
            [.. shared, SchematicStrings.PropertiesVariantGenerated]);
    }

    /// <summary>What a box draws in a word: the one channel of a card, else how many.</summary>
    internal static string BoxText(SymbolInstance symbol) =>
        symbol.Box.Count > 1 ? SchematicStrings.Format(SchematicStrings.BoxChannels, symbol.Box.Count) : symbol.Only ?? string.Empty;

    /// <summary>DP-12: when every selected symbol is a ground point's, its style - the project's or its own.</summary>
    private IEnumerable<PropertyField> GroundFields(
        Func<ProjectDocument, List<(SheetId Sheet, SymbolInstance Symbol)>> find,
        Func<ProjectDocument, Func<SymbolInstance, string>, IReadOnlyList<string>> read,
        Func<ProjectDocument, Func<SheetId, SymbolInstance, IDocumentCommand?>, PropertyEdit> perSymbol)
    {
        var document = _store.Current;
        bool IsGround(SymbolInstance s) =>
            document.Devices.TryGetValue(s.DeviceId, out var device) && DeviceParts.TryBody(document, _store.Context.Parts, device, out var part)
            && part.Group == ProductGroupId.GroundPoint;
        var symbols = find(document);
        if (symbols.Count == 0 || !symbols.TrueForAll(x => IsGround(x.Symbol)))
        {
            return [];
        }

        string Label(ProjectDocument d, string? style) => style is null
            ? SchematicStrings.Format(SchematicStrings.PropertiesGroundProject, SchematicStrings.GroundStyleName(d.Settings.Drawing.GroundSymbol))
            : SchematicStrings.GroundStyleName(style);

        return
        [
            Field(
                SchematicStrings.PropertiesGroundStyle,
                d => read(d, s => Label(d, GroundStyle.Own(s))),
                (d, v) => perSymbol(d, (_, s) =>
                {
                    var style = GroundStyle.All.FirstOrDefault(g => SchematicStrings.GroundStyleName(g) == v);
                    return GroundStyle.Own(s) == style ? null : new SetExtensionData(EntityRef.Of(s.Id), GroundStyle.Key, style is null ? null : $"\"{style}\"");
                }),
                [Label(document, null), .. GroundStyle.All.Select(SchematicStrings.GroundStyleName)]),
        ];
    }
}
