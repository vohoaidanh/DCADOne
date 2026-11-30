// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering.Frames;
using Dcad.Core.Model;
using Dcad.Modules.Library.PlotFrames;

namespace Dcad.Modules.Library.Frames;

/// <summary>
/// ADR 0022 D2b: the Properties section of the selected element of a plot frame or a title block - a table of
/// <see cref="EditorField{T}"/>s per kind. Every field reads the element by its id through an <see cref="ElementList{T}"/> and writes one
/// named <see cref="ElementList{T}.Element"/> edit. A new element kind adds a case to <see cref="For"/>.
/// </summary>
public static class ElementFields
{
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

    /// <summary>The section of the element with this id; null for an id the state has no element for.</summary>
    public static EditorSection<T>? For<T>(ElementList<T> list, T state, string id)
    {
        ArgumentNullException.ThrowIfNull(list);
        return list.Find(state, id) switch
        {
            LineElement => new EditorSection<T>("line", () => PlotFrameStrings.SectionLine,
            [
                Number<T, LineElement>(list, id, "x1", () => PlotFrameStrings.FieldX1, e => e.X1, (e, v) => e with { X1 = v }),
                Number<T, LineElement>(list, id, "y1", () => PlotFrameStrings.FieldY1, e => e.Y1, (e, v) => e with { Y1 = v }),
                Number<T, LineElement>(list, id, "x2", () => PlotFrameStrings.FieldX2, e => e.X2, (e, v) => e with { X2 = v }),
                Number<T, LineElement>(list, id, "y2", () => PlotFrameStrings.FieldY2, e => e.Y2, (e, v) => e with { Y2 = v }),
                Number<T, LineElement>(list, id, "lineWidth", () => PlotFrameStrings.FieldLineWidth, e => e.Pen.WidthMm, (e, v) => e with { Pen = e.Pen with { WidthMm = v } }, 0.05, 10),
                Role<T, LineElement>(list, id, e => e.Pen.Role, (e, r) => e with { Pen = e.Pen with { Role = r } }),
            ]),
            RectangleElement => new EditorSection<T>("rectangle", () => PlotFrameStrings.SectionRectangle,
            [
                Number<T, RectangleElement>(list, id, "x", () => PlotFrameStrings.FieldX, e => e.X, (e, v) => e with { X = v }),
                Number<T, RectangleElement>(list, id, "y", () => PlotFrameStrings.FieldY, e => e.Y, (e, v) => e with { Y = v }),
                Number<T, RectangleElement>(list, id, "width", () => PlotFrameStrings.FormWidth, e => e.Width, (e, v) => e with { Width = v }, 0),
                Number<T, RectangleElement>(list, id, "height", () => PlotFrameStrings.FormHeight, e => e.Height, (e, v) => e with { Height = v }, 0),
                Number<T, RectangleElement>(list, id, "lineWidth", () => PlotFrameStrings.FieldLineWidth, e => e.Pen.WidthMm, (e, v) => e with { Pen = e.Pen with { WidthMm = v } }, 0.05, 10),
                Role<T, RectangleElement>(list, id, e => e.Pen.Role, (e, r) => e with { Pen = e.Pen with { Role = r } }),
                Choice<T, RectangleElement>(list, id, "filled", () => PlotFrameStrings.FieldFilled, () => [PlotFrameStrings.Yes, PlotFrameStrings.No],
                    e => e.Filled ? PlotFrameStrings.Yes : PlotFrameStrings.No, (e, text) => e with { Filled = text == PlotFrameStrings.Yes }),
            ]),
            TextElement => new EditorSection<T>("text", () => PlotFrameStrings.SectionText,
            [
                Text(list, id),
                Insert(list, id),
                Number<T, TextElement>(list, id, "x", () => PlotFrameStrings.FieldX, e => e.X, (e, v) => e with { X = v }),
                Number<T, TextElement>(list, id, "y", () => PlotFrameStrings.FieldY, e => e.Y, (e, v) => e with { Y = v }),
                Number<T, TextElement>(list, id, "letterHeight", () => PlotFrameStrings.FieldLetterHeight, e => e.HeightMm, (e, v) => e with { HeightMm = v }, 0.2, 200),
                Choice<T, TextElement>(list, id, "anchor", () => PlotFrameStrings.FieldAnchor, () => [.. Anchors.Select(a => a.Name())],
                    e => Anchors.First(a => a.Anchor == e.Anchor).Name(), (e, text) => Anchors.FirstOrDefault(a => a.Name() == text) is { Name: not null } a ? e with { Anchor = a.Anchor } : e),
                Number<T, TextElement>(list, id, "rotation", () => PlotFrameStrings.FieldRotation, e => e.RotationDeg, (e, v) => e with { RotationDeg = v }, -360, 360, "°"),
                Number<T, TextElement>(list, id, "maxWidth", () => PlotFrameStrings.FieldMaxWidth, e => e.MaxWidthMm, (e, v) => e with { MaxWidthMm = v }, 0),
                Role<T, TextElement>(list, id, e => e.Role, (e, r) => e with { Role = r }),
            ]),
            PolylineElement => new EditorSection<T>("polyline", () => PlotFrameStrings.SectionPolyline,
            [
                EditorFields.ReadOnly<T>("points", () => PlotFrameStrings.FieldPoints, s => Find<T, PolylineElement>(list, s, id)?.Points.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty),
                YesNo<T, PolylineElement>(list, id, "closed", () => PlotFrameStrings.FieldClosed, e => e.Closed, (e, v) => e with { Closed = v, Filled = v && e.Filled }),
                YesNo<T, PolylineElement>(list, id, "filled", () => PlotFrameStrings.FieldFilled, e => e.Filled, (e, v) => e with { Filled = v && e.Closed }),
                Number<T, PolylineElement>(list, id, "lineWidth", () => PlotFrameStrings.FieldLineWidth, e => e.Pen.WidthMm, (e, v) => e with { Pen = e.Pen with { WidthMm = v } }, 0.05, 10),
                Role<T, PolylineElement>(list, id, e => e.Pen.Role, (e, r) => e with { Pen = e.Pen with { Role = r } }),
            ]),
            CircleElement => new EditorSection<T>("circle", () => PlotFrameStrings.SectionCircle,
            [
                Number<T, CircleElement>(list, id, "x", () => PlotFrameStrings.FieldCentreX, e => e.X, (e, v) => e with { X = v }),
                Number<T, CircleElement>(list, id, "y", () => PlotFrameStrings.FieldCentreY, e => e.Y, (e, v) => e with { Y = v }),
                Number<T, CircleElement>(list, id, "radius", () => PlotFrameStrings.FieldRadius, e => e.Radius, (e, v) => e with { Radius = v }, 0.1),
                YesNo<T, CircleElement>(list, id, "filled", () => PlotFrameStrings.FieldFilled, e => e.Filled, (e, v) => e with { Filled = v }),
                Number<T, CircleElement>(list, id, "lineWidth", () => PlotFrameStrings.FieldLineWidth, e => e.Pen.WidthMm, (e, v) => e with { Pen = e.Pen with { WidthMm = v } }, 0.05, 10),
                Role<T, CircleElement>(list, id, e => e.Pen.Role, (e, r) => e with { Pen = e.Pen with { Role = r } }),
            ]),
            ArcElement => new EditorSection<T>("arc", () => PlotFrameStrings.SectionArc,
            [
                Number<T, ArcElement>(list, id, "x", () => PlotFrameStrings.FieldCentreX, e => e.X, (e, v) => e with { X = v }),
                Number<T, ArcElement>(list, id, "y", () => PlotFrameStrings.FieldCentreY, e => e.Y, (e, v) => e with { Y = v }),
                Number<T, ArcElement>(list, id, "radius", () => PlotFrameStrings.FieldRadius, e => e.Radius, (e, v) => e with { Radius = v }, 0.1),
                Number<T, ArcElement>(list, id, "start", () => PlotFrameStrings.FieldStartAngle, e => e.StartDeg, (e, v) => e with { StartDeg = v }, -360, 360, "°"),
                Number<T, ArcElement>(list, id, "sweep", () => PlotFrameStrings.FieldSweep, e => e.SweepDeg, (e, v) => e with { SweepDeg = v == 0 ? e.SweepDeg : v }, -360, 360, "°"),
                Number<T, ArcElement>(list, id, "lineWidth", () => PlotFrameStrings.FieldLineWidth, e => e.Pen.WidthMm, (e, v) => e with { Pen = e.Pen with { WidthMm = v } }, 0.05, 10),
                Role<T, ArcElement>(list, id, e => e.Pen.Role, (e, r) => e with { Pen = e.Pen with { Role = r } }),
            ]),
            _ => null,
        };
    }

    private static TElement? Find<T, TElement>(ElementList<T> list, T state, string id)
        where TElement : FrameElement => list.Find(state, id) as TElement;

    private static EditorField<T> Number<T, TElement>(ElementList<T> list, string id, string key, Func<string> label, Func<TElement, double> read, Func<TElement, double, TElement> change, double min = -5000, double max = 5000, string unit = "mm")
        where TElement : FrameElement => EditorFields.Number<T>(key, label, s => Find<T, TElement>(list, s, id) is { } e ? read(e) : 0,
            v => list.Element(id, label(), EditorFields.Show(v), e => e is TElement t ? change(t, v) : e), min, max, unit);

    private static EditorField<T> Choice<T, TElement>(ElementList<T> list, string id, string key, Func<string> label, Func<IReadOnlyList<string>> choices, Func<TElement, string> read, Func<TElement, string, TElement> change)
        where TElement : FrameElement => new(key, label, FieldKind.Choice, s => Find<T, TElement>(list, s, id) is { } e ? read(e) : string.Empty,
            (_, text) => FieldWrites.Of(list.Element(id, label(), text, e => e is TElement t ? change(t, text) : e)), Choices: choices);

    private static EditorField<T> YesNo<T, TElement>(ElementList<T> list, string id, string key, Func<string> label, Func<TElement, bool> read, Func<TElement, bool, TElement> change)
        where TElement : FrameElement => Choice<T, TElement>(list, id, key, label, () => [PlotFrameStrings.Yes, PlotFrameStrings.No],
            e => read(e) ? PlotFrameStrings.Yes : PlotFrameStrings.No, (e, text) => change(e, text == PlotFrameStrings.Yes));

    private static EditorField<T> Role<T, TElement>(ElementList<T> list, string id, Func<TElement, PenRole> read, Func<TElement, PenRole, TElement> change)
        where TElement : FrameElement => Choice<T, TElement>(list, id, "colour", () => PlotFrameStrings.FieldColour, () => [.. Roles.Select(r => r.Name())],
            e => Roles.First(r => r.Role == read(e)).Name(), (e, text) => Roles.FirstOrDefault(r => r.Name() == text) is { Name: not null } r ? change(e, r.Role) : e);

    private static EditorField<T> Text<T>(ElementList<T> list, string id) => new("text", () => PlotFrameStrings.FieldText, FieldKind.Text,
        s => Find<T, TextElement>(list, s, id)?.Text ?? string.Empty,
        (_, text) => FieldWrites.Of(list.Element(id, PlotFrameStrings.FieldText, text, e => e is TextElement t ? t with { Text = text } : e)));

    /// <summary>The field picker: choosing an expression adds it to the end of the text; the field itself always reads empty.</summary>
    private static EditorField<T> Insert<T>(ElementList<T> list, string id) => new("insert", () => PlotFrameStrings.FieldInsert, FieldKind.Choice, _ => string.Empty,
        (_, expression) => string.IsNullOrEmpty(expression)
            ? default
            : FieldWrites.Of(list.Element(id, PlotFrameStrings.FieldText, expression, e => e is TextElement t ? t with { Text = t.Text + expression } : e)),
        Choices: () => FrameContent.Suggestions);
}
