// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Model;
using Dcad.Modules.Library.PlotFrames.Editing;

namespace Dcad.Modules.Library.PlotFrames.Editor;

/// <summary>How a field of the Properties column is entered.</summary>
public enum FrameFieldKind
{
    Text,
    Number,
    Choice,
    ReadOnly,
}

/// <summary>What typing into a field did: the edit it makes, or why it could not.</summary>
public readonly record struct FieldWrite(IFrameEdit? Edit, string? Error)
{
    public static FieldWrite Of(IFrameEdit? edit) => new(edit, null);

    public static FieldWrite Invalid(string message) => new(null, message);
}

/// <summary>
/// One field of the Properties column: its label, how it is entered, how it reads from the frame and what typing into it does.
/// The column is a table of these (<see cref="FrameEditorSections"/>), so a field is added, moved or hidden by changing the table,
/// never a window.
/// </summary>
public sealed record FrameField(
    string Key,
    Func<string> Label,
    FrameFieldKind Kind,
    Func<PlotFrame, string> Read,
    Func<PlotFrame, string, FieldWrite> Write,
    Func<IReadOnlyList<string>>? Choices = null,
    string? Unit = null,
    Func<PlotFrame, bool>? IsEnabled = null);

/// <summary>A titled group of fields.</summary>
public sealed record FrameEditorSection(string Id, Func<string> Title, IReadOnlyList<FrameField> Fields);

/// <summary>The sections of the Properties column of the plot frame editor, in order. Add a section, or a field to one, here.</summary>
public static class FrameEditorSections
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private static FrameEditorSection General { get; } = new("general", () => PlotFrameStrings.SectionGeneral,
    [
        new("id", () => PlotFrameStrings.FormId, FrameFieldKind.ReadOnly, f => f.Id, (_, _) => default),
        new("nameEn", () => PlotFrameStrings.FormName, FrameFieldKind.Text, f => f.Names.GetValueOrDefault("en", string.Empty),
            (_, text) => FieldWrite.Of(FrameEdits.Name("en", PlotFrameStrings.FormName, text))),
        new("nameVi", () => PlotFrameStrings.FormNameVi, FrameFieldKind.Text, f => f.Names.GetValueOrDefault("vi", string.Empty),
            (_, text) => FieldWrite.Of(FrameEdits.Name("vi", PlotFrameStrings.FormNameVi, text))),
        new("description", () => PlotFrameStrings.FormDescription, FrameFieldKind.Text, f => f.Description, (_, text) => FieldWrite.Of(FrameEdits.Description(text))),
    ]);

    private static FrameEditorSection PageFormat { get; } = new("pageFormat", () => PlotFrameStrings.SectionPageFormat,
    [
        new("paper", () => PlotFrameStrings.FormPaper, FrameFieldKind.Choice, f => PaperChoice(f), (f, text) => FieldWrite.Of(FrameEdits.Paper(text, f.Format.Orientation)),
            Choices: () => PlotFrameDraft.PaperNames),
        new("orientation", () => PlotFrameStrings.FormOrientation, FrameFieldKind.Choice,
            f => f.Format.Orientation == PaperOrientation.Landscape ? PlotFrameStrings.OrientationLandscape : PlotFrameStrings.OrientationPortrait,
            (f, text) => FieldWrite.Of(FrameEdits.Paper(PaperChoice(f), text == PlotFrameStrings.OrientationPortrait ? PaperOrientation.Portrait : PaperOrientation.Landscape)),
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

    /// <summary>The sections, in order. Declared after them: static properties start in the order they are written.</summary>
    public static IReadOnlyList<FrameEditorSection> All { get; } = [General, PageFormat];

    /// <summary>The paper's name as the paper choice lists it: a preset's, else Custom.</summary>
    private static string PaperChoice(PlotFrame frame) =>
        PlotFrameDraft.Presets.Any(p => p.Name == frame.Format.Paper) ? frame.Format.Paper : PlotFrameDraft.CustomPaperName;

    /// <summary>A field for a number: read, checked against its range, made into an edit.</summary>
    internal static FrameField Number(string key, Func<string> label, Func<PlotFrame, double> read, Func<double, IFrameEdit> edit, double min, double max, string? unit = null, Func<PlotFrame, bool>? enabled = null, bool whole = false) =>
        new(key, label, FrameFieldKind.Number, f => read(f).ToString("0.##", Invariant), (_, text) =>
        {
            if (!double.TryParse(text.Trim(), NumberStyles.Float, Invariant, out var value) || double.IsNaN(value) || (whole && value != Math.Floor(value)))
            {
                return FieldWrite.Invalid(PlotFrameStrings.NotANumber);
            }

            return value < min || value > max
                ? FieldWrite.Invalid(PlotFrameStrings.Format(PlotFrameStrings.OutOfRange, min.ToString("0.##", Invariant), max.ToString("0.##", Invariant)))
                : FieldWrite.Of(edit(value));
        }, Unit: unit, IsEnabled: enabled);
}
