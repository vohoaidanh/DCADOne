// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Properties;

/// <summary>What a page holds besides symbols and wires - texts, signal labels, graphics - and the page itself (SC-PROP-06 … SC-PROP-08).</summary>
internal sealed partial class SchematicPropertyBuilder
{
    // Texts (SC-PROP-07)

    private static readonly string[] TextHeights = ["1.8", "2.5", "3.5", "5.0", "7.0"];
    private static readonly string[] Alignments = ["Left", "Center", "Right"];

    private static PropertySection TextSection(List<TextNoteId> ids)
    {
        List<(SheetId Sheet, TextNote Note)> Find(ProjectDocument d) =>
            d.Sheets.Values.SelectMany(s => s.Texts.Values.Where(x => ids.Contains(x.Id)).Select(x => (s.Id, x))).ToList();

        IReadOnlyList<string> Read(ProjectDocument d, Func<TextNote, string> value) => Find(d).Select(x => value(x.Note)).ToList();

        PropertyEdit PerText(ProjectDocument d, Func<SheetId, TextNote, IDocumentCommand?> command) =>
            PropertyEdit.Of(Find(d).Select(x => command(x.Sheet, x.Note)).OfType<IDocumentCommand>());

        PropertyEdit Coordinate(ProjectDocument d, string v, bool isX)
        {
            if (!double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var target))
            {
                return PropertyEdit.Invalid($"'{v}' is not a coordinate in mm.");
            }

            return PerText(d, (sheet, t) =>
            {
                var delta = isX ? new Point2(target - t.Position.X, 0) : new Point2(0, target - t.Position.Y);
                return delta == Point2.Origin ? null : new MoveSheetItems(sheet, ValueList.From([EntityRef.Of(t.Id)]), delta);
            });
        }

        return new PropertySection(Title(SchematicStrings.PropertiesText, ids.Count),
        [
            Field(SchematicStrings.PropertiesText, d => Read(d, t => t.Text),
                (d, v) => PerText(d, (sheet, t) => t.Text == v ? null : new UpdateText(sheet, t with { Text = v }))),
            Field(SchematicStrings.PropertiesHeight, d => Read(d, t => Mm(t.HeightMm)),
                (d, v) => double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var h) && h > 0
                    ? PerText(d, (sheet, t) => Math.Abs(t.HeightMm - h) < 1e-6 ? null : new UpdateText(sheet, t with { HeightMm = h }))
                    : PropertyEdit.Invalid($"'{v}' is not a height in mm."),
                TextHeights),
            Field(SchematicStrings.PropertiesAlign, d => Read(d, t => t.HAlign.ToString()),
                (d, v) => Enum.TryParse<HorizontalAlign>(v, true, out var a)
                    ? PerText(d, (sheet, t) => t.HAlign == a ? null : new UpdateText(sheet, t with { HAlign = a }))
                    : PropertyEdit.Invalid($"'{v}' is not a valid alignment."),
                Alignments),
            Field(SchematicStrings.PropertiesSymbolRotation, d => Read(d, t => t.Rotation.ToDegrees().ToString(CultureInfo.InvariantCulture)),
                (d, v) => Array.IndexOf(Rotations, v) is var target and >= 0
                    ? PerText(d, (sheet, t) => (int)t.Rotation == target ? null : new UpdateText(sheet, t with { Rotation = (Rotation)target }))
                    : PropertyEdit.Invalid($"'{v}' is not 0, 90, 180 or 270."),
                Rotations),
            Field(SchematicStrings.PropertiesBold, d => Read(d, t => YesNo(t.Bold)),
                (d, v) => PerText(d, (sheet, t) => t.Bold == (v == SchematicStrings.PropertiesYes) ? null : new UpdateText(sheet, t with { Bold = v == SchematicStrings.PropertiesYes })),
                [SchematicStrings.PropertiesNo, SchematicStrings.PropertiesYes]),
            Field(SchematicStrings.PropertiesItalic, d => Read(d, t => YesNo(t.Italic)),
                (d, v) => PerText(d, (sheet, t) => t.Italic == (v == SchematicStrings.PropertiesYes) ? null : new UpdateText(sheet, t with { Italic = v == SchematicStrings.PropertiesYes })),
                [SchematicStrings.PropertiesNo, SchematicStrings.PropertiesYes]),
            Field(SchematicStrings.PropertiesFrame, d => Read(d, t => YesNo(t.Framed)),
                (d, v) => PerText(d, (sheet, t) => t.Framed == (v == SchematicStrings.PropertiesYes) ? null : new UpdateText(sheet, t with { Framed = v == SchematicStrings.PropertiesYes })),
                [SchematicStrings.PropertiesNo, SchematicStrings.PropertiesYes]),
            Field("X", d => Read(d, t => Mm(t.Position.X)), (d, v) => Coordinate(d, v, isX: true)),
            Field("Y", d => Read(d, t => Mm(t.Position.Y)), (d, v) => Coordinate(d, v, isX: false)),
        ]);
    }

    // Signal labels (SC-PROP-06)

    private static readonly string[] LabelHeights = ["1.8", "2.5", "3.5"];

    private static PropertySection LabelSection(List<SignalLabelId> ids)
    {
        List<(SheetId Sheet, SignalLabel Label)> Find(ProjectDocument d) =>
            d.Sheets.Values.SelectMany(s => s.Labels.Values.Where(x => ids.Contains(x.Id)).Select(x => (s.Id, x))).ToList();

        IReadOnlyList<string> Read(ProjectDocument d, Func<SignalLabel, string> value) => Find(d).Select(x => value(x.Label)).ToList();

        PropertyEdit PerLabel(ProjectDocument d, Func<SheetId, SignalLabel, IDocumentCommand?> command) =>
            PropertyEdit.Of(Find(d).Select(x => command(x.Sheet, x.Label)).OfType<IDocumentCommand>());

        PropertyEdit Coordinate(ProjectDocument d, string v, bool isX)
        {
            if (!double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var target))
            {
                return PropertyEdit.Invalid($"'{v}' is not a coordinate in mm.");
            }

            return PerLabel(d, (sheet, l) =>
            {
                var delta = isX ? new Point2(target - l.Position.X, 0) : new Point2(0, target - l.Position.Y);
                return delta == Point2.Origin ? null : new MoveSheetItems(sheet, ValueList.From([EntityRef.Of(l.Id)]), delta);
            });
        }

        return new PropertySection(Title(SchematicStrings.PropertiesLabel, ids.Count),
        [
            Field(SchematicStrings.PropertiesSignal, d => Read(d, l => l.SignalName),
                (d, v) => string.IsNullOrWhiteSpace(v)
                    ? PropertyEdit.Invalid("A signal name cannot be empty.")
                    : PerLabel(d, (sheet, l) => l.SignalName == v.Trim() ? null : new UpdateLabel(sheet, l with { SignalName = v.Trim() }))),
            Field(SchematicStrings.PropertiesHeight, d => Read(d, l => Mm(l.HeightMm)),
                (d, v) => double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var h) && h > 0
                    ? PerLabel(d, (sheet, l) => Math.Abs(l.HeightMm - h) < 1e-6 ? null : new UpdateLabel(sheet, l with { HeightMm = h }))
                    : PropertyEdit.Invalid($"'{v}' is not a height in mm."),
                LabelHeights),
            Field(SchematicStrings.PropertiesSymbolRotation, d => Read(d, l => l.Rotation.ToDegrees().ToString(CultureInfo.InvariantCulture)),
                (d, v) => Array.IndexOf(Rotations, v) is var target and >= 0
                    ? PerLabel(d, (sheet, l) => (int)l.Rotation == target ? null : new UpdateLabel(sheet, l with { Rotation = (Rotation)target }))
                    : PropertyEdit.Invalid($"'{v}' is not 0, 90, 180 or 270."),
                Rotations),
            Field(SchematicStrings.PropertiesNet, d => Read(d, l => l.AttachedWireId is { } wid && d.Wires.TryGetValue(wid, out var w) ? (w.SignalName ?? w.Number) : "—")),
            Field("X", d => Read(d, l => Mm(l.Position.X)), (d, v) => Coordinate(d, v, isX: true)),
            Field("Y", d => Read(d, l => Mm(l.Position.Y)), (d, v) => Coordinate(d, v, isX: false)),
        ]);
    }

    // Sheet Graphics (SC-PROP-08)

    private static readonly string[] LineWidths = ["0.25", "0.35", "0.50", "0.70", "1.00"];
    private static readonly string[] DashStyles = ["Solid", "Dash", "Dot", "DashDot"];

    private static PropertySection GraphicSection(List<SheetGraphicId> ids)
    {
        List<(SheetId Sheet, SheetGraphic Graphic)> Find(ProjectDocument d) =>
            d.Sheets.Values.SelectMany(s => s.Graphics.Values.Where(x => ids.Contains(x.Id)).Select(x => (s.Id, x))).ToList();

        IReadOnlyList<string> Read(ProjectDocument d, Func<SheetGraphic, string> value) => Find(d).Select(x => value(x.Graphic)).ToList();

        PropertyEdit PerGraphic(ProjectDocument d, Func<SheetId, SheetGraphic, IDocumentCommand?> command) =>
            PropertyEdit.Of(Find(d).Select(x => command(x.Sheet, x.Graphic)).OfType<IDocumentCommand>());

        return new PropertySection(Title(SchematicStrings.PropertiesGraphic, ids.Count),
        [
            Field(SchematicStrings.PropertiesShapeKind, d => Read(d, g => PrimitiveName(g.Primitive))),
            Field(SchematicStrings.PropertiesLineWidth, d => Read(d, g => Mm(g.Primitive.Style?.StrokeWidthMm ?? 0.25)),
                (d, v) => double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var w) && w > 0
                    ? PerGraphic(d, (sheet, g) => new UpdateSheetGraphic(sheet, g with { Primitive = g.Primitive with { Style = (g.Primitive.Style ?? new PrimitiveStyle()) with { StrokeWidthMm = w } } }))
                    : PropertyEdit.Invalid($"'{v}' is not a width in mm."),
                LineWidths),
            Field(SchematicStrings.PropertiesDash, d => Read(d, g => (g.Primitive.Style?.Dash ?? DashStyle.Solid).ToString()),
                (d, v) => Enum.TryParse<DashStyle>(v, true, out var ds)
                    ? PerGraphic(d, (sheet, g) => new UpdateSheetGraphic(sheet, g with { Primitive = g.Primitive with { Style = (g.Primitive.Style ?? new PrimitiveStyle()) with { Dash = ds == DashStyle.Solid ? null : ds } } }))
                    : PropertyEdit.Invalid($"'{v}' is not a valid dash style."),
                DashStyles),
            Field(SchematicStrings.PropertiesStroke, d => Read(d, g => g.Primitive.Style?.Stroke is { } s ? $"#{s:X6}" : string.Empty),
                (d, v) => ParseColorEdit(d, v, (g, color) => g with { Primitive = g.Primitive with { Style = (g.Primitive.Style ?? new PrimitiveStyle()) with { Stroke = color } } }, PerGraphic, allowNone: false)),
            Field(SchematicStrings.PropertiesFill, d => Read(d, g => g.Primitive.Style?.Fill is { } f ? $"#{f:X6}" : "None"),
                (d, v) => ParseColorEdit(d, v, (g, color) => g with { Primitive = g.Primitive with { Style = (g.Primitive.Style ?? new PrimitiveStyle()) with { Fill = color } } }, PerGraphic, allowNone: true)),
        ]);
    }

    private static PropertyEdit ParseColorEdit(
        ProjectDocument d,
        string input,
        Func<SheetGraphic, uint?, SheetGraphic> updater,
        Func<ProjectDocument, Func<SheetId, SheetGraphic, IDocumentCommand?>, PropertyEdit> perGraphic,
        bool allowNone)
    {
        var trimmed = input.Trim();
        if (allowNone && (trimmed.Equals("None", StringComparison.OrdinalIgnoreCase) || trimmed.Length == 0))
        {
            return perGraphic(d, (sheet, g) => new UpdateSheetGraphic(sheet, updater(g, null)));
        }

        if (trimmed.StartsWith('#'))
        {
            trimmed = trimmed[1..];
        }

        if (uint.TryParse(trimmed, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            return perGraphic(d, (sheet, g) => new UpdateSheetGraphic(sheet, updater(g, rgb)));
        }

        return PropertyEdit.Invalid($"'{input}' is not a valid hex color (e.g. #FF0000).");
    }

    private static string PrimitiveName(Primitive p) => p switch
    {
        RectanglePrimitive => "Rectangle",
        CirclePrimitive => "Circle",
        EllipsePrimitive => "Ellipse",
        LinePrimitive => "Line",
        PolylinePrimitive => "Polyline",
        ArcPrimitive => "Arc",
        PathPrimitive => "Path",
        TextPrimitive => "Text",
        _ => p.GetType().Name,
    };

    // Sheet

    private static PropertySection SheetSection(SheetId id)
    {
        IReadOnlyList<string> Read(ProjectDocument d, Func<Sheet, string> value) =>
            d.Sheets.TryGetValue(id, out var sheet) ? [value(sheet)] : [];

        PropertyEdit UpdateTbField(ProjectDocument d, string fieldKey, string val)
        {
            if (!d.Sheets.TryGetValue(id, out var sheet))
            {
                return PropertyEdit.None;
            }

            var current = sheet.TitleBlock.TryGetValue(fieldKey, out var cur) ? cur : string.Empty;
            if (string.Equals(current, val.Trim(), StringComparison.Ordinal))
            {
                return PropertyEdit.None;
            }

            var updatedSheet = sheet with
            {
                TitleBlock = sheet.TitleBlock.SetItem(fieldKey, val.Trim()),
            };
            return PropertyEdit.Of([new UpdateSheet(updatedSheet)]);
        }

        return new PropertySection(SchematicStrings.PropertiesSheet,
        [
            Field(SchematicStrings.PropertiesSheetNumber, d => Read(d, s => s.Number.ToString(CultureInfo.InvariantCulture))),
            Field(SchematicStrings.PropertiesSheetTitle, d => Read(d, s => s.Title),
                (d, v) => d.Sheets.TryGetValue(id, out var sheet) && sheet.Title != v.Trim() ? PropertyEdit.Of([new RenameSheet(id, v.Trim())]) : PropertyEdit.None),
            Field(SchematicStrings.PropertiesSheetTemplate, d => Read(d, s => s.TemplateId)),
            Field(SchematicStrings.PropertiesSheetDrawnBy, d => Read(d, s => s.TitleBlock.TryGetValue("CreatedBy", out var v) ? v : string.Empty),
                (d, v) => UpdateTbField(d, "CreatedBy", v)),
            Field(SchematicStrings.PropertiesSheetCheckedBy, d => Read(d, s => s.TitleBlock.TryGetValue("CheckedBy", out var v) ? v : string.Empty),
                (d, v) => UpdateTbField(d, "CheckedBy", v)),
            Field(SchematicStrings.PropertiesSheetDate, d => Read(d, s => s.TitleBlock.TryGetValue("DateOfIssue", out var v) ? v : string.Empty),
                (d, v) => UpdateTbField(d, "DateOfIssue", v)),
            Field(SchematicStrings.PropertiesSheetRevision, d => Read(d, s => s.TitleBlock.TryGetValue("Revision", out var v) ? v : string.Empty),
                (d, v) => UpdateTbField(d, "Revision", v)),
        ]);
    }
}
