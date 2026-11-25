// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Canvas.Rendering.Frames;
using Dcad.Core.Model;
using Dcad.Modules.Library.PlotFrames.Editing;

namespace Dcad.Modules.Library.PlotFrames.Editor;

/// <summary>
/// ADR 0022 D2b: the Properties section of the selected element of a plot frame - a table of <see cref="FrameField"/>s per kind, as
/// <see cref="FrameEditorSections"/> is for the page. Every field reads the element by its id from the frame and writes one named
/// <see cref="FrameEdits.Element"/>. A new element kind adds a case to <see cref="For"/>.
/// </summary>
public static class ElementFields
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private static readonly (PenRole Role, Func<string> Name)[] Roles =
    [
        (PenRole.Frame, () => PlotFrameStrings.PenFrame), (PenRole.Light, () => PlotFrameStrings.PenLight),
        (PenRole.Text, () => PlotFrameStrings.PenText), (PenRole.Caption, () => PlotFrameStrings.PenCaption),
    ];

    private static readonly (TextAnchor Anchor, Func<string> Name)[] Anchors =
    [
        (TextAnchor.TopLeft, () => PlotFrameStrings.AnchorTopLeft), (TextAnchor.TopCenter, () => PlotFrameStrings.AnchorTopCenter),
        (TextAnchor.TopRight, () => PlotFrameStrings.AnchorTopRight), (TextAnchor.MiddleLeft, () => PlotFrameStrings.AnchorMiddleLeft),
        (TextAnchor.Center, () => PlotFrameStrings.AnchorCenter), (TextAnchor.MiddleRight, () => PlotFrameStrings.AnchorMiddleRight),
        (TextAnchor.BottomLeft, () => PlotFrameStrings.AnchorBottomLeft), (TextAnchor.BottomCenter, () => PlotFrameStrings.AnchorBottomCenter),
        (TextAnchor.BottomRight, () => PlotFrameStrings.AnchorBottomRight),
    ];

    /// <summary>The section of the item with this id: an element's fields, a title block's note; null for an id the frame lacks.</summary>
    public static FrameEditorSection? For(PlotFrame frame, string id)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (FrameDrawing.IsPlacement(id))
        {
            return new FrameEditorSection("titleBlock", () => PlotFrameStrings.SectionTitleBlock,
            [
                new("hint", () => PlotFrameStrings.SectionTitleBlock, FrameFieldKind.ReadOnly, _ => PlotFrameStrings.TitleBlockHint, (_, _) => default),
            ]);
        }

        return frame.Elements.FirstOrDefault(e => e.Id == id) switch
        {
            LineElement => new FrameEditorSection("line", () => PlotFrameStrings.SectionLine,
            [
                Number<LineElement>(id, "x1", () => PlotFrameStrings.FieldX1, e => e.X1, (e, v) => e with { X1 = v }),
                Number<LineElement>(id, "y1", () => PlotFrameStrings.FieldY1, e => e.Y1, (e, v) => e with { Y1 = v }),
                Number<LineElement>(id, "x2", () => PlotFrameStrings.FieldX2, e => e.X2, (e, v) => e with { X2 = v }),
                Number<LineElement>(id, "y2", () => PlotFrameStrings.FieldY2, e => e.Y2, (e, v) => e with { Y2 = v }),
                Number<LineElement>(id, "lineWidth", () => PlotFrameStrings.FieldLineWidth, e => e.Pen.WidthMm, (e, v) => e with { Pen = e.Pen with { WidthMm = v } }, 0.05, 10),
                Role<LineElement>(id, e => e.Pen.Role, (e, r) => e with { Pen = e.Pen with { Role = r } }),
            ]),
            RectangleElement => new FrameEditorSection("rectangle", () => PlotFrameStrings.SectionRectangle,
            [
                Number<RectangleElement>(id, "x", () => PlotFrameStrings.FieldX, e => e.X, (e, v) => e with { X = v }),
                Number<RectangleElement>(id, "y", () => PlotFrameStrings.FieldY, e => e.Y, (e, v) => e with { Y = v }),
                Number<RectangleElement>(id, "width", () => PlotFrameStrings.FormWidth, e => e.Width, (e, v) => e with { Width = v }, 0),
                Number<RectangleElement>(id, "height", () => PlotFrameStrings.FormHeight, e => e.Height, (e, v) => e with { Height = v }, 0),
                Number<RectangleElement>(id, "lineWidth", () => PlotFrameStrings.FieldLineWidth, e => e.Pen.WidthMm, (e, v) => e with { Pen = e.Pen with { WidthMm = v } }, 0.05, 10),
                Role<RectangleElement>(id, e => e.Pen.Role, (e, r) => e with { Pen = e.Pen with { Role = r } }),
                Choice<RectangleElement>(id, "filled", () => PlotFrameStrings.FieldFilled, () => [PlotFrameStrings.Yes, PlotFrameStrings.No],
                    e => e.Filled ? PlotFrameStrings.Yes : PlotFrameStrings.No, (e, text) => e with { Filled = text == PlotFrameStrings.Yes }),
            ]),
            TextElement => new FrameEditorSection("text", () => PlotFrameStrings.SectionText,
            [
                Text(id),
                Insert(id),
                Number<TextElement>(id, "x", () => PlotFrameStrings.FieldX, e => e.X, (e, v) => e with { X = v }),
                Number<TextElement>(id, "y", () => PlotFrameStrings.FieldY, e => e.Y, (e, v) => e with { Y = v }),
                Number<TextElement>(id, "letterHeight", () => PlotFrameStrings.FieldLetterHeight, e => e.HeightMm, (e, v) => e with { HeightMm = v }, 0.2, 200),
                Choice<TextElement>(id, "anchor", () => PlotFrameStrings.FieldAnchor, () => [.. Anchors.Select(a => a.Name())],
                    e => Anchors.First(a => a.Anchor == e.Anchor).Name(), (e, text) => Anchors.FirstOrDefault(a => a.Name() == text) is { Name: not null } a ? e with { Anchor = a.Anchor } : e),
                Number<TextElement>(id, "rotation", () => PlotFrameStrings.FieldRotation, e => e.RotationDeg, (e, v) => e with { RotationDeg = v }, -360, 360, "°"),
                Number<TextElement>(id, "maxWidth", () => PlotFrameStrings.FieldMaxWidth, e => e.MaxWidthMm, (e, v) => e with { MaxWidthMm = v }, 0),
                Role<TextElement>(id, e => e.Role, (e, r) => e with { Role = r }),
            ]),
            _ => null,
        };
    }

    private static T? Find<T>(PlotFrame frame, string id)
        where T : FrameElement => frame.Elements.FirstOrDefault(e => e.Id == id) as T;

    private static FrameField Number<T>(string id, string key, Func<string> label, Func<T, double> read, Func<T, double, T> change, double min = -5000, double max = 5000, string unit = "mm")
        where T : FrameElement => FrameEditorSections.Number(key, label, f => Find<T>(f, id) is { } e ? read(e) : 0,
            v => FrameEdits.Element(id, label(), v.ToString("0.##", Invariant), e => e is T t ? change(t, v) : e), min, max, unit);

    private static FrameField Choice<T>(string id, string key, Func<string> label, Func<IReadOnlyList<string>> choices, Func<T, string> read, Func<T, string, T> change)
        where T : FrameElement => new(key, label, FrameFieldKind.Choice, f => Find<T>(f, id) is { } e ? read(e) : string.Empty,
            (_, text) => FieldWrite.Of(FrameEdits.Element(id, label(), text, e => e is T t ? change(t, text) : e)), Choices: choices);

    private static FrameField Role<T>(string id, Func<T, PenRole> read, Func<T, PenRole, T> change)
        where T : FrameElement => Choice<T>(id, "colour", () => PlotFrameStrings.FieldColour, () => [.. Roles.Select(r => r.Name())],
            e => Roles.First(r => r.Role == read(e)).Name(), (e, text) => Roles.FirstOrDefault(r => r.Name() == text) is { Name: not null } r ? change(e, r.Role) : e);

    private static FrameField Text(string id) => new("text", () => PlotFrameStrings.FieldText, FrameFieldKind.Text,
        f => Find<TextElement>(f, id)?.Text ?? string.Empty,
        (_, text) => FieldWrite.Of(FrameEdits.Element(id, PlotFrameStrings.FieldText, text, e => e is TextElement t ? t with { Text = text } : e)));

    /// <summary>The field picker: choosing an expression adds it to the end of the text; the field itself always reads empty.</summary>
    private static FrameField Insert(string id) => new("insert", () => PlotFrameStrings.FieldInsert, FrameFieldKind.Choice, _ => string.Empty,
        (_, expression) => string.IsNullOrEmpty(expression)
            ? default
            : FieldWrite.Of(FrameEdits.Element(id, PlotFrameStrings.FieldText, expression, e => e is TextElement t ? t with { Text = t.Text + expression } : e)),
        Choices: () => FrameContent.Suggestions);
}
