// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Modules.Library.Frames;
using Dcad.Modules.Library.PlotFrames.Editing;

namespace Dcad.Modules.Library.PlotFrames.Editor;

/// <summary>The sections of the Properties column of the plot frame editor, in order. Add a section, or a field to one, here.</summary>
public static class FrameEditorSections
{
    private static EditorSection<PlotFrame> General { get; } = new("general", () => PlotFrameStrings.SectionGeneral,
    [
        EditorFields.ReadOnly<PlotFrame>("id", () => PlotFrameStrings.FormId, f => f.Id),
        new("nameEn", () => PlotFrameStrings.FormName, FieldKind.Text, f => f.Names.GetValueOrDefault("en", string.Empty),
            (_, text) => FieldWrites.Of(FrameEdits.Name("en", PlotFrameStrings.FormName, text))),
        new("nameVi", () => PlotFrameStrings.FormNameVi, FieldKind.Text, f => f.Names.GetValueOrDefault("vi", string.Empty),
            (_, text) => FieldWrites.Of(FrameEdits.Name("vi", PlotFrameStrings.FormNameVi, text))),
        new("description", () => PlotFrameStrings.FormDescription, FieldKind.Text, f => f.Description, (_, text) => FieldWrites.Of(FrameEdits.Description(text))),
    ]);

    private static EditorSection<PlotFrame> PageFormat { get; } = new("pageFormat", () => PlotFrameStrings.SectionPageFormat,
    [
        new("paper", () => PlotFrameStrings.FormPaper, FieldKind.Choice, f => PaperChoice(f), (f, text) => FieldWrites.Of(FrameEdits.Paper(text, f.Format.Orientation)),
            Choices: () => PlotFrameDraft.PaperNames),
        new("orientation", () => PlotFrameStrings.FormOrientation, FieldKind.Choice,
            f => f.Format.Orientation == PaperOrientation.Landscape ? PlotFrameStrings.OrientationLandscape : PlotFrameStrings.OrientationPortrait,
            (f, text) => FieldWrites.Of(FrameEdits.Paper(PaperChoice(f), text == PlotFrameStrings.OrientationPortrait ? PaperOrientation.Portrait : PaperOrientation.Landscape)),
            Choices: () => [PlotFrameStrings.OrientationLandscape, PlotFrameStrings.OrientationPortrait]),
        Number("width", () => PlotFrameStrings.FormWidth, f => f.Format.WidthMm, FrameEdits.Width, 1, 5000, "mm", f => PaperChoice(f) == PlotFrameDraft.CustomPaperName),
        Number("height", () => PlotFrameStrings.FormHeight, f => f.Format.HeightMm, FrameEdits.Height, 1, 5000, "mm", f => PaperChoice(f) == PlotFrameDraft.CustomPaperName),
        Number("marginLeft", () => PlotFrameStrings.FormMarginLeft, f => f.Format.MarginLeftMm, v => FrameEdits.Margin(MarginSide.Left, v), 0, 500, "mm"),
        Number("marginTop", () => PlotFrameStrings.FormMarginTop, f => f.Format.MarginTopMm, v => FrameEdits.Margin(MarginSide.Top, v), 0, 500, "mm"),
        Number("marginRight", () => PlotFrameStrings.FormMarginRight, f => f.Format.MarginRightMm, v => FrameEdits.Margin(MarginSide.Right, v), 0, 500, "mm"),
        Number("marginBottom", () => PlotFrameStrings.FormMarginBottom, f => f.Format.MarginBottomMm, v => FrameEdits.Margin(MarginSide.Bottom, v), 0, 500, "mm"),
        Number("strip", () => PlotFrameStrings.FormStrip, f => f.Format.Grid.StripWidthMm, FrameEdits.Strip, 0, 100, "mm"),
        Number("columns", () => PlotFrameStrings.FormZoneColumns, f => f.Format.Grid.Columns, v => FrameEdits.Columns((int)v), 1, FrameValidator.MaxColumns, whole: true),
        Number("rows", () => PlotFrameStrings.FormZoneRows, f => f.Format.Grid.Rows, v => FrameEdits.Rows((int)v), 1, FrameValidator.MaxRows, whole: true),
    ]);

    /// <summary>The sections that need nothing but the frame, in order. Declared after them: static properties start in the order they are written.</summary>
    public static IReadOnlyList<EditorSection<PlotFrame>> All { get; } = [General, PageFormat];

    /// <summary>The whole column: <see cref="All"/>, then the title blocks, which offer what <paramref name="library"/> holds.</summary>
    public static IReadOnlyList<EditorSection<PlotFrame>> For(Func<IReadOnlyList<TitleBlock>> library) => [.. All, TitleBlockFields.Frame(library)];

    /// <summary>The paper's name as the paper choice lists it: a preset's, else Custom.</summary>
    private static string PaperChoice(PlotFrame frame) =>
        PlotFrameDraft.Presets.Any(p => p.Name == frame.Format.Paper) ? frame.Format.Paper : PlotFrameDraft.CustomPaperName;

    private static EditorField<PlotFrame> Number(string key, Func<string> label, Func<PlotFrame, double> read, Func<double, IEdit<PlotFrame>> edit, double min, double max, string? unit = null, Func<PlotFrame, bool>? enabled = null, bool whole = false) =>
        EditorFields.Number(key, label, read, edit, min, max, unit, enabled, whole);
}
