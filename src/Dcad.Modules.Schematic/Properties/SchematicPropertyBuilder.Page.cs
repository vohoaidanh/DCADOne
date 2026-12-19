// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Canvas.Rendering.Frames;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Properties;

/// <summary>What a page holds besides symbols and wires - texts, signal labels, graphics - and the page itself (SC-PROP-06 … SC-PROP-08).</summary>
internal sealed partial class SchematicPropertyBuilder
{
    // Texts (SC-PROP-07)

    private static readonly string[] TextHeights = ["1.8", "2.5", "3.5", "5.0", "7.0"];
    // The choices are shown in the UI language and mapped back to the value (a label is never parsed as an enum name).
    private static (HorizontalAlign Value, string Label)[] Alignments =>
        [(HorizontalAlign.Left, SchematicStrings.PropAlignLeft), (HorizontalAlign.Center, SchematicStrings.PropAlignCenter), (HorizontalAlign.Right, SchematicStrings.PropAlignRight)];

    private static (DashStyle Value, string Label)[] DashStyles =>
        [(DashStyle.Solid, SchematicStrings.PropDashSolid), (DashStyle.Dash, SchematicStrings.PropDashDash), (DashStyle.Dot, SchematicStrings.PropDashDot), (DashStyle.DashDot, SchematicStrings.PropDashDashDot)];

    private static string LabelOf<T>((T Value, string Label)[] choices, T value)
        where T : struct, Enum => choices.Where(c => EqualityComparer<T>.Default.Equals(c.Value, value)).Select(c => c.Label).FirstOrDefault() ?? value.ToString();

    private static T? ValueOf<T>((T Value, string Label)[] choices, string label)
        where T : struct, Enum => choices.Where(c => string.Equals(c.Label, label.Trim(), StringComparison.OrdinalIgnoreCase)).Select(c => (T?)c.Value).FirstOrDefault();

    private static PropertySection TextSection(List<TextNoteId> ids)
    {
        List<(SheetId Sheet, TextNote Note)> Find(ProjectDocument d) =>
            d.Sheets.Values.SelectMany(s => s.Texts.Values.Where(x => ids.Contains(x.Id)).Select(x => (s.Id, x))).ToList();

        IReadOnlyList<string> Read(ProjectDocument d, Func<TextNote, string> value) => Find(d).Select(x => value(x.Note)).ToList();

        PropertyEdit PerText(ProjectDocument d, Func<SheetId, TextNote, IDocumentCommand?> command) =>
            PropertyEdit.Of(Find(d).Select(x => command(x.Sheet, x.Note)).OfType<IDocumentCommand>());

        PropertyEdit Coordinate(ProjectDocument d, string v, bool isX)
        {
            if (!double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var typed))
            {
                return PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidCoordinate, v));
            }

            var target = OnPositionStep(typed);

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
                    : PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidHeight, v)),
                suggestions: _ => TextHeights, unit: "mm"),
            Field(SchematicStrings.PropertiesAlign, d => Read(d, t => LabelOf(Alignments, t.HAlign)),
                (d, v) => ValueOf(Alignments, v) is { } a
                    ? PerText(d, (sheet, t) => t.HAlign == a ? null : new UpdateText(sheet, t with { HAlign = a }))
                    : PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidChoice, v)),
                [.. Alignments.Select(c => c.Label)]),
            Field(SchematicStrings.PropertiesSymbolRotation, d => Read(d, t => t.Rotation.ToDegrees().ToString(CultureInfo.InvariantCulture)),
                (d, v) => Array.IndexOf(Rotations, v) is var target and >= 0
                    ? PerText(d, (sheet, t) => (int)t.Rotation == target ? null : new UpdateText(sheet, t with { Rotation = (Rotation)target }))
                    : PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidRotation, v)),
                Rotations),
            Field(SchematicStrings.PropertiesBold, d => Read(d, t => YesNo(t.Bold)),
                (d, v) => PerText(d, (sheet, t) => t.Bold == (v == PropertyField.True) ? null : new UpdateText(sheet, t with { Bold = v == PropertyField.True })),
                Toggle),
            Field(SchematicStrings.PropertiesItalic, d => Read(d, t => YesNo(t.Italic)),
                (d, v) => PerText(d, (sheet, t) => t.Italic == (v == PropertyField.True) ? null : new UpdateText(sheet, t with { Italic = v == PropertyField.True })),
                Toggle),
            Field(SchematicStrings.PropertiesFrame, d => Read(d, t => YesNo(t.Framed)),
                (d, v) => PerText(d, (sheet, t) => t.Framed == (v == PropertyField.True) ? null : new UpdateText(sheet, t with { Framed = v == PropertyField.True })),
                Toggle),
            Field("X", d => Read(d, t => Mm(t.Position.X)), (d, v) => Coordinate(d, v, isX: true), unit: "mm"),
            Field("Y", d => Read(d, t => Mm(t.Position.Y)), (d, v) => Coordinate(d, v, isX: false), unit: "mm"),
        ]);
    }

    // Signal labels (SC-PROP-06)

    private static readonly string[] LabelHeights = ["1.8", "2.5", "3.5"];

    private PropertySection LabelSection(List<SignalLabelId> ids)
    {
        List<(SheetId Sheet, SignalLabel Label)> Find(ProjectDocument d) =>
            d.Sheets.Values.SelectMany(s => s.Labels.Values.Where(x => ids.Contains(x.Id)).Select(x => (s.Id, x))).ToList();

        IReadOnlyList<string> Read(ProjectDocument d, Func<SignalLabel, string> value) => Find(d).Select(x => value(x.Label)).ToList();

        PropertyEdit PerLabel(ProjectDocument d, Func<SheetId, SignalLabel, IDocumentCommand?> command) =>
            PropertyEdit.Of(Find(d).Select(x => command(x.Sheet, x.Label)).OfType<IDocumentCommand>());

        PropertyEdit Coordinate(ProjectDocument d, string v, bool isX)
        {
            if (!double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var typed))
            {
                return PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidCoordinate, v));
            }

            var target = OnPositionStep(typed);

            return PerLabel(d, (sheet, l) =>
            {
                var delta = isX ? new Point2(target - l.Position.X, 0) : new Point2(0, target - l.Position.Y);
                return delta == Point2.Origin ? null : new MoveSheetItems(sheet, ValueList.From([EntityRef.Of(l.Id)]), delta);
            });
        }

        return new PropertySection(Title(SchematicStrings.PropertiesLabel, ids.Count),
        [
            // CR-32: a label shows its wire's signal name: renamed, the wire and all its labels follow; "(none)" takes the name
            // and the labels away. A label on no wire is only its own text, which cannot be empty.
            Field(SchematicStrings.PropertiesSignal, d => Read(d, l => l.SignalName),
                (d, v) =>
                {
                    var found = Find(d);
                    var unattached = found.Where(x => x.Label.AttachedWireId is null).ToList();
                    if (string.IsNullOrWhiteSpace(v) && unattached.Count > 0)
                    {
                        return PropertyEdit.Invalid(SchematicStrings.PropSignalEmpty);
                    }

                    var wires = found.Select(x => x.Label.AttachedWireId).OfType<WireId>().Distinct().ToList();
                    return PropertyEdit.Of([
                        .. Pages.SignalNames.Set(d, _store.Context.Parts, wires, v),
                        .. unattached.Where(x => x.Label.SignalName != v.Trim()).Select(IDocumentCommand (x) => new UpdateLabel(x.Sheet, x.Label with { SignalName = v.Trim() })),
                    ]);
                },
                suggestions: SignalNames, clearable: true),
            Field(SchematicStrings.PropertiesHeight, d => Read(d, l => Mm(l.HeightMm)),
                (d, v) => double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var h) && h > 0
                    ? PerLabel(d, (sheet, l) => Math.Abs(l.HeightMm - h) < 1e-6 ? null : new UpdateLabel(sheet, l with { HeightMm = h }))
                    : PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidHeight, v)),
                suggestions: _ => LabelHeights, unit: "mm"),
            Field(SchematicStrings.PropertiesSymbolRotation, d => Read(d, l => l.Rotation.ToDegrees().ToString(CultureInfo.InvariantCulture)),
                (d, v) => Array.IndexOf(Rotations, v) is var target and >= 0
                    ? PerLabel(d, (sheet, l) => (int)l.Rotation == target ? null : new UpdateLabel(sheet, l with { Rotation = (Rotation)target }))
                    : PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidRotation, v)),
                Rotations),
            Field(SchematicStrings.PropertiesNet, d => Read(d, l => l.AttachedWireId is { } wid && d.Wires.TryGetValue(wid, out var w) ? (w.SignalName ?? w.Number) : "—")),
            Field("X", d => Read(d, l => Mm(l.Position.X)), (d, v) => Coordinate(d, v, isX: true), unit: "mm"),
            Field("Y", d => Read(d, l => Mm(l.Position.Y)), (d, v) => Coordinate(d, v, isX: false), unit: "mm"),
        ]);
    }

    // Sheet Graphics (SC-PROP-08)

    private static readonly string[] LineWidths = ["0.25", "0.35", "0.50", "0.70", "1.00"];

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
                    : PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidWidth, v)),
                suggestions: _ => LineWidths, unit: "mm"),
            Field(SchematicStrings.PropertiesDash, d => Read(d, g => LabelOf(DashStyles, g.Primitive.Style?.Dash ?? DashStyle.Solid)),
                (d, v) => ValueOf(DashStyles, v) is { } ds
                    ? PerGraphic(d, (sheet, g) => new UpdateSheetGraphic(sheet, g with { Primitive = g.Primitive with { Style = (g.Primitive.Style ?? new PrimitiveStyle()) with { Dash = ds == DashStyle.Solid ? null : ds } } }))
                    : PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidChoice, v)),
                [.. DashStyles.Select(c => c.Label)]),
            Field(SchematicStrings.PropertiesStroke, d => Read(d, g => g.Primitive.Style?.Stroke is { } s ? $"#{s:X6}" : string.Empty),
                (d, v) => ParseColorEdit(d, v, (g, color) => g with { Primitive = g.Primitive with { Style = (g.Primitive.Style ?? new PrimitiveStyle()) with { Stroke = color } } }, PerGraphic, allowNone: false)),
            Field(SchematicStrings.PropertiesFill, d => Read(d, g => g.Primitive.Style?.Fill is { } f ? $"#{f:X6}" : SchematicStrings.PropNone),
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
        if (allowNone && (trimmed.Equals(SchematicStrings.PropNone, StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("None", StringComparison.OrdinalIgnoreCase) || trimmed.Length == 0))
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

        return PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidColor, input));
    }

    private static string PrimitiveName(Primitive p) => p switch
    {
        RectanglePrimitive => SchematicStrings.PropShapeRectangle,
        CirclePrimitive => SchematicStrings.PropShapeCircle,
        EllipsePrimitive => SchematicStrings.PropShapeEllipse,
        LinePrimitive => SchematicStrings.PropShapeLine,
        PolylinePrimitive => SchematicStrings.PropShapePolyline,
        ArcPrimitive => SchematicStrings.PropShapeArc,
        PathPrimitive => SchematicStrings.PropShapePath,
        TextPrimitive => SchematicStrings.PropShapeText,
        _ => p.GetType().Name,
    };

    // Page (CR-46): what is the page's own, then the fields its plot frame prints, by group, and what it holds besides.

    private static readonly SheetKind[] Kinds = [SheetKind.Schematic, SheetKind.Overview, SheetKind.Cover, SheetKind.Contents, SheetKind.DeviceList, SheetKind.Graphic];

    /// <summary>The page shown and the rows it was given; another frame, or an edited one, gives others.</summary>
    private (SheetId Page, string Rows)? _pageShown;

    private static string RowsOf(ProjectDocument document, SheetId id) => document.Sheets.TryGetValue(id, out var sheet)
        ? string.Join('\n', PageFields.Of(document, sheet, FrameOf(document, sheet)).Select(r => $"{r.Field.Key}|{r.Date?.Key}|{r.IsPrinted}|{r.IsEditable(sheet)}|{FrameFieldNames.Of(r.Field)}|{string.Join(',', r.Field.Choices)}"))
        : string.Empty;

    private static PlotFrame? FrameOf(ProjectDocument document, Sheet sheet) => document.PlotFrames.GetValueOrDefault(sheet.PlotFrameId);

    private IEnumerable<PropertySection> PageSections(ProjectDocument document, SheetId id)
    {
        _pageShown = (id, RowsOf(document, id));
        var sheet = document.Sheets[id];
        yield return PageSection(id);

        var rows = PageFields.Of(document, sheet, FrameOf(document, sheet));
        foreach (var group in new[] { FieldGroup.Document, FieldGroup.Project, FieldGroup.SignOff, FieldGroup.Own })
        {
            var fields = rows.Where(r => r.IsPrinted && r.Field.Group == group).Select(r => PageRow(id, r, r.IsEditable(sheet))).ToList();
            if (fields.Count > 0)
            {
                yield return new PropertySection(FrameFieldNames.Of(group), fields)
                {
                    Links = group == FieldGroup.Project ? [new PropertyAction(SchematicStrings.PageProjectProperties, "PROJECTPROPERTIES")] : [],
                };
            }
        }

        yield return new PropertySection(SchematicStrings.PropertiesPlotFrame, [Field(SchematicStrings.PropertiesPlotFrame, d => OfPage(d, id, s => s.PlotFrameId))])
        {
            Links = [new PropertyAction(SchematicStrings.PageFrameChange, "PLOTFRAME"), new PropertyAction(SchematicStrings.PageFrameOpen, "EDITPLOTFRAME " + sheet.PlotFrameId)],
            Summary = d => d.Sheets.TryGetValue(id, out var s) && FrameOf(d, s)?.Format is { } format
                ? SchematicStrings.Format(SchematicStrings.PagePaperSummary, format.Paper, format.Orientation == PaperOrientation.Portrait ? SchematicStrings.PagePortrait : SchematicStrings.PageLandscape)
                : null,
            StartsFolded = true,
        };

        var kept = rows.Where(r => !r.IsPrinted).Select(r => PageRow(id, r, editable: true, SchematicStrings.PageFieldsKeptHint)).ToList();
        if (kept.Count > 0)
        {
            yield return new PropertySection($"{SchematicStrings.PageFieldsKept} ({kept.Count})", kept) { StartsFolded = true };
        }
    }

    private static IReadOnlyList<string> OfPage(ProjectDocument document, SheetId id, Func<Sheet, string> value) =>
        document.Sheets.TryGetValue(id, out var sheet) ? [value(sheet)] : [];

    private static PropertyEdit EditPage(ProjectDocument document, SheetId id, Func<Sheet, Sheet> change) =>
        document.Sheets.TryGetValue(id, out var sheet) && change(sheet) is var changed && changed != sheet ? PropertyEdit.Of([new UpdateSheet(changed)]) : PropertyEdit.None;

    private static PropertySection PageSection(SheetId id)
    {
        var title = FrameFields.Find(FrameFields.Title)!;
        return new PropertySection(SchematicStrings.PropertiesSheet,
        [
            Field(SchematicStrings.PropertiesSheetNumber, d => OfPage(d, id, s => s.Number.ToString(CultureInfo.InvariantCulture)), (d, v) =>
                !int.TryParse(v.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < 1 ? PropertyEdit.Invalid(SchematicStrings.PageNumberWhole)
                : d.Sheets.Values.Any(s => s.Id != id && s.Number == number) ? PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PageNumberInUse, number))
                : EditPage(d, id, s => s with { Number = number })),
            new PropertyField(SchematicStrings.PropertiesSheetTitle, d => OfPage(d, id, s => s.Title),
                (d, v) => d.Sheets.TryGetValue(id, out var sheet) && sheet.Title != v.Trim() ? PropertyEdit.Of([new RenameSheet(id, v.Trim())]) : PropertyEdit.None)
            {
                Warning = d => TooSmall(d, id, title),
            },
            Field(SchematicStrings.PageTypeField, d => OfPage(d, id, s => FrameFieldNames.Of(s.Kind)),
                (d, v) => EditPage(d, id, s => Kinds.FirstOrDefault(k => FrameFieldNames.Of(k) == v, s.Kind) is var kind ? s with { Kind = kind } : s),
                [.. Kinds.Select(k => FrameFieldNames.Of(k))]),
        ])
        {
            Links = [new PropertyAction(SchematicStrings.PageValuesLink, "PAGEVALUES")],
        };
    }

    private static string? TooSmall(ProjectDocument document, SheetId id, FrameField field) =>
        document.Sheets.TryGetValue(id, out var sheet) && FrameOf(document, sheet) is { } frame && FrameTextFit.TooSmall(frame, document, sheet, field) is { } height
            ? SchematicStrings.Format(SchematicStrings.PageFieldTooSmall, height.ToString("0.0", CultureInfo.InvariantCulture)) : null;

    private static PropertyField PageRow(SheetId id, PageField row, bool editable, string? hint = null)
    {
        var field = row.Field;
        var label = FrameFieldNames.Of(field);
        if (!editable)
        {
            return Field(label, d => OfPage(d, id, s => FrameFields.ValueOf(d, s, field)));
        }

        PropertyField Text(FrameField f, string name, PropertyField? beside = null) => new(name,
            d => OfPage(d, id, s => FrameFields.PageValue(s, f)),
            (d, v) => EditPage(d, id, s => FrameFields.WithPageValue(s, f, v)))
        {
            Fallback = f.Owner == FieldOwner.Page ? null : d => FrameFields.ProjectValue(d, f),
            Example = f.Kind == FrameFieldKind.Date ? "YYYY-MM-DD" : null,
            Suggestions = f.Kind == FrameFieldKind.Choice ? _ => f.Choices : null,
            Warning = d => TooSmall(d, id, f),
            Beside = beside,
            Hint = hint,
        };

        return Text(field, label, row.Date is { } date ? Text(date, FrameFieldNames.Of(date)) : null);
    }
}
