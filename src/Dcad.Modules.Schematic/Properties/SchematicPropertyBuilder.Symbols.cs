// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Commands;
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
            if (!double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var target))
            {
                return PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidCoordinate, v));
            }

            return PerSymbol(d, (sheet, s) =>
            {
                var delta = x ? new Point2(target - s.Position.X, 0) : new Point2(0, target - s.Position.Y);
                return delta == Point2.Origin ? null : new MoveSymbols(sheet, [s.Id], delta);
            });
        }

        // DP-G3: a locked symbol's place, turn and mirror are read only (the label says why); Unlock to move it.
        var locked = Find(_store.Current).Any(x => SymbolLock.IsLocked(x.Symbol));
        string Place(string label) => locked ? $"{label} 🔒" : label;
        Func<ProjectDocument, string, PropertyEdit>? Movable(Func<ProjectDocument, string, PropertyEdit> write) =>
            locked ? null : (d, v) => Find(d).Any(x => SymbolLock.IsLocked(x.Symbol)) ? PropertyEdit.Invalid(SchematicStrings.SymbolLockedTip) : write(d, v);

        return new PropertySection(Title(SchematicStrings.PropertiesSymbol, ids.Count),
        [
            Field(SchematicStrings.PropertiesSymbolDevice, d => Read(d, s => d.Devices.TryGetValue(s.DeviceId, out var device) ? device.Tag : "?")),
            VariantField(Find, Read, PerSymbol),
            .. ChannelFields(ids),
            SecondLineField(Read, PerSymbol),
            .. GroundFields(Find, Read, PerSymbol),
            Field(Place("X"), d => Read(d, s => Mm(s.Position.X)), Movable((d, v) => Coordinate(d, v, x: true))),
            Field(Place("Y"), d => Read(d, s => Mm(s.Position.Y)), Movable((d, v) => Coordinate(d, v, x: false))),
            Field(Place(SchematicStrings.PropertiesSymbolRotation), d => Read(d, s => s.Rotation.ToDegrees().ToString(CultureInfo.InvariantCulture)),
                Movable((d, v) => Array.IndexOf(Rotations, v) is var target and >= 0
                    ? PerSymbol(d, (sheet, s) => (target - (int)s.Rotation + 4) % 4 is var by and > 0 ? new RotateSymbols(sheet, [s.Id], (Rotation)by) : null)
                    : PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidRotation, v))),
                Rotations),
            Field(Place(SchematicStrings.PropertiesSymbolMirrored), d => Read(d, s => YesNo(s.Mirrored)),
                Movable((d, v) => PerSymbol(d, (sheet, s) => s.Mirrored != (v == SchematicStrings.PropertiesYes) ? new MirrorSymbols(sheet, [s.Id]) : null)),
                [SchematicStrings.PropertiesNo, SchematicStrings.PropertiesYes]),
        ]);
    }

    /// <summary>
    /// MD-14: for one bound symbol, a Channel row per symbol pin - the device's pins its kind fits, free ones and the
    /// current one, from <see cref="SymbolChannels"/>. A change runs BindSymbolPins: wire ends move by symbol pin, one undo step.
    /// </summary>
    private IEnumerable<PropertyField> ChannelFields(List<SymbolInstanceId> ids)
    {
        if (ids.Count != 1)
        {
            return [];
        }

        return SymbolChannels.Of(_store.Current, _store.Context.Parts, ids[0]).Select(row => Field(
            row.Label,
            d => [row.Read(d)],
            (d, v) => row.Write(d, v) is { } command ? PropertyEdit.Of([command]) : PropertyEdit.None,
            row.Choices));
    }

    /// <summary>SY-22: the roles every selected symbol can draw; a symbol with none has only the generated one.</summary>
    private PropertyField VariantField(
        Func<ProjectDocument, List<(SheetId Sheet, SymbolInstance Symbol)>> find,
        Func<ProjectDocument, Func<SymbolInstance, string>, IReadOnlyList<string>> read,
        Func<ProjectDocument, Func<SheetId, SymbolInstance, IDocumentCommand?>, PropertyEdit> perSymbol)
    {
        string Label(string? role) => role ?? SchematicStrings.PropertiesVariantGenerated;
        IReadOnlyList<string> Roles(ProjectDocument d, SymbolInstance s) =>
            d.Devices.TryGetValue(s.DeviceId, out var device) && PartResolver.TryResolve(d, _store.Context.Parts, device.PartId, out var part)
                ? SymbolResolver.Roles(d, _store.Context.Parts, part)
                : [];

        var document = _store.Current;
        var shared = find(document).Select(x => Roles(document, x.Symbol)).Aggregate((IEnumerable<string>?)null, (all, roles) => all is null ? roles : all.Intersect(roles))?.ToList() ?? [];
        return Field(
            SchematicStrings.PropertiesSymbolVariant,
            d => read(d, s => Label(s.SymbolId)),
            (d, v) => perSymbol(d, (sheet, s) =>
            {
                var role = v == SchematicStrings.PropertiesVariantGenerated ? null : v;
                return s.SymbolId == role ? null : new SetSymbolVariant(sheet, s.Id, role);
            }),
            [.. shared, SchematicStrings.PropertiesVariantGenerated]);
    }

    /// <summary>DP-12: when every selected symbol is a ground point's, its style - the project's or its own.</summary>
    private IEnumerable<PropertyField> GroundFields(
        Func<ProjectDocument, List<(SheetId Sheet, SymbolInstance Symbol)>> find,
        Func<ProjectDocument, Func<SymbolInstance, string>, IReadOnlyList<string>> read,
        Func<ProjectDocument, Func<SheetId, SymbolInstance, IDocumentCommand?>, PropertyEdit> perSymbol)
    {
        var document = _store.Current;
        bool IsGround(SymbolInstance s) =>
            document.Devices.TryGetValue(s.DeviceId, out var device) && PartResolver.TryResolve(document, _store.Context.Parts, device.PartId, out var part)
            && part.Category == PartCategory.GroundPoint;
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

    /// <summary>SY-14: an optional second text line under the tag.</summary>
    private PropertyField SecondLineField(
        Func<ProjectDocument, Func<SymbolInstance, string>, IReadOnlyList<string>> read,
        Func<ProjectDocument, Func<SheetId, SymbolInstance, IDocumentCommand?>, PropertyEdit> perSymbol)
    {
        string Label(string? line) => line switch
        {
            SymbolTexts.SecondLineDescription => SchematicStrings.PropertiesSecondLineDescription,
            SymbolTexts.SecondLinePart => SchematicStrings.PropertiesSecondLinePart,
            SymbolTexts.SecondLineValue => SchematicStrings.PropertiesSecondLineValue,
            _ => SchematicStrings.PropertiesSecondLineNone,
        };

        // A device whose part is derived from a template shows its value unless the symbol chose another line (SF-04).
        bool DeviceHasValue(ProjectDocument d, SymbolInstance s) =>
            d.Devices.TryGetValue(s.DeviceId, out var device) && ValueOf(d, device) is { Part.DerivedFrom: not null };

        return Field(
            SchematicStrings.PropertiesSymbolSecondLine,
            d => read(d, s => Label(SymbolTexts.EffectiveSecondLine(s, DeviceHasValue(d, s)))),
            (d, v) => perSymbol(d, (_, s) =>
            {
                var line = v == SchematicStrings.PropertiesSecondLineDescription ? SymbolTexts.SecondLineDescription
                    : v == SchematicStrings.PropertiesSecondLinePart ? SymbolTexts.SecondLinePart
                    : v == SchematicStrings.PropertiesSecondLineValue ? SymbolTexts.SecondLineValue
                    : null;
                var hasValue = DeviceHasValue(d, s);
                if (SymbolTexts.EffectiveSecondLine(s, hasValue) == line)
                {
                    return null;
                }

                var stored = line ?? (hasValue ? SymbolTexts.SecondLineNone : null);
                return new SetExtensionData(EntityRef.Of(s.Id), SymbolTexts.SecondLineKey, stored is null ? null : $"\"{stored}\"");
            }),
            [SchematicStrings.PropertiesSecondLineNone, SchematicStrings.PropertiesSecondLineDescription, SchematicStrings.PropertiesSecondLinePart, SchematicStrings.PropertiesSecondLineValue]);
    }
}
