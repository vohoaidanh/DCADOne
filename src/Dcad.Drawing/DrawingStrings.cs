// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;

namespace Dcad.Drawing;

/// <summary>The texts of the drawing kit (<c>Resources/DrawingStrings.resx</c> and its vi satellite): the prompts of the tools, the
/// names of the shapes they make, the messages of an import. Read with <see cref="CultureInfo.CurrentUICulture"/>.</summary>
public static class DrawingStrings
{
    private static readonly ResourceManager Resources = new("Dcad.Drawing.Resources.DrawingStrings", typeof(DrawingStrings).Assembly);

    public static string PromptLine1 => Get(nameof(PromptLine1));

    public static string PromptLine2 => Get(nameof(PromptLine2));

    public static string PromptPolyline => Get(nameof(PromptPolyline));

    public static string PromptRect1 => Get(nameof(PromptRect1));

    public static string PromptRect2 => Get(nameof(PromptRect2));

    public static string PromptCircle1 => Get(nameof(PromptCircle1));

    public static string PromptCircle2 => Get(nameof(PromptCircle2));

    public static string PromptEllipse1 => Get(nameof(PromptEllipse1));

    public static string PromptEllipse2 => Get(nameof(PromptEllipse2));

    public static string PromptEllipse3 => Get(nameof(PromptEllipse3));

    public static string PromptArc1 => Get(nameof(PromptArc1));

    public static string PromptArc2 => Get(nameof(PromptArc2));

    public static string PromptArc3 => Get(nameof(PromptArc3));

    public static string PromptText => Get(nameof(PromptText));

    public static string ShapeLine => Get(nameof(ShapeLine));

    public static string ShapePolyline => Get(nameof(ShapePolyline));

    public static string ShapeRectangle => Get(nameof(ShapeRectangle));

    public static string ShapeCircle => Get(nameof(ShapeCircle));

    public static string ShapeEllipse => Get(nameof(ShapeEllipse));

    public static string ShapeArc => Get(nameof(ShapeArc));

    public static string ShapeText => Get(nameof(ShapeText));

    public static string SvgTooLarge => Get(nameof(SvgTooLarge));

    public static string SvgInvalid => Get(nameof(SvgInvalid));

    public static string SvgNothing => Get(nameof(SvgNothing));

    public static string StepAdd => Get(nameof(StepAdd));

    public static string StepMove => Get(nameof(StepMove));

    public static string StepTurn => Get(nameof(StepTurn));

    public static string StepMirror => Get(nameof(StepMirror));

    public static string StepDelete => Get(nameof(StepDelete));

    public static string StepDuplicate => Get(nameof(StepDuplicate));

    public static string NoteLocked => Get(nameof(NoteLocked));

    public static string NoteTypedPoint => Get(nameof(NoteTypedPoint));

    public static string PromptTyped => Get(nameof(PromptTyped));

    public static string StepReshape => Get(nameof(StepReshape));

    public static string StepCopyWithStep => Get(nameof(StepCopyWithStep));

    public static string StepAlign => Get(nameof(StepAlign));

    public static string StepToFront => Get(nameof(StepToFront));

    public static string StepToBack => Get(nameof(StepToBack));

    public static string StepLock => Get(nameof(StepLock));

    public static string StepUnlock => Get(nameof(StepUnlock));

    /// <summary>Fills a text's <c>{0}</c>, <c>{1}</c> ... with <paramref name="values"/>, with the numbers of the current culture (invariant in dcad).</summary>
    public static string Format(string template, params object?[] values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(values);
        return string.Format(CultureInfo.CurrentCulture, template, values);
    }

    private static string Get(string name) => Resources.GetString(name, CultureInfo.CurrentUICulture) ?? name;
}
