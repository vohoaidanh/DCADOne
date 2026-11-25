// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.Modules.Library.Frames;

namespace Dcad.Modules.Library.PlotFrames.Editing;

/// <summary>One named change of a plot frame (CR-35): an <see cref="IEdit{T}"/> of a <see cref="PlotFrame"/>.</summary>
public interface IFrameEdit : IEdit<PlotFrame>;

/// <summary>An edit of a plot frame made of a function.</summary>
public sealed class FrameEdit(string description, Func<PlotFrame, PlotFrame> apply) : Edit<PlotFrame>(description, apply), IFrameEdit;

/// <summary>The side of the page a margin is on.</summary>
public enum MarginSide
{
    Left,
    Top,
    Right,
    Bottom,
}

/// <summary>The named edits of a plot frame: the page format, the general fields and the drawn elements (ADR 0022 D2b).</summary>
public static class FrameEdits
{
    private static string Describe(string label, string value) => PlotFrameStrings.Format(PlotFrameStrings.EditDescription, label, value);

    /// <summary>A paper (and its orientation): a preset sets the size and the reference grid, a Custom paper keeps both.</summary>
    public static IFrameEdit Paper(string name, PaperOrientation orientation) => new FrameEdit(Describe(PlotFrameStrings.FormPaper, name), frame =>
    {
        var format = frame.Format with { Paper = name, Orientation = orientation };
        if (PlotFrameDraft.Presets.FirstOrDefault(p => p.Name == name) is { } preset)
        {
            var landscape = orientation == PaperOrientation.Landscape;
            format = format with
            {
                WidthMm = landscape ? preset.WidthMm : preset.HeightMm,
                HeightMm = landscape ? preset.HeightMm : preset.WidthMm,
                Grid = format.Grid with { Columns = landscape ? preset.ZoneColumns : preset.ZoneRows, Rows = landscape ? preset.ZoneRows : preset.ZoneColumns },
            };
        }

        return frame with { Format = format };
    });

    public static IFrameEdit Width(double mm) => Format(PlotFrameStrings.FormWidth, mm, f => f with { WidthMm = mm });

    public static IFrameEdit Height(double mm) => Format(PlotFrameStrings.FormHeight, mm, f => f with { HeightMm = mm });

    public static IFrameEdit Margin(MarginSide side, double mm) => side switch
    {
        MarginSide.Left => Format(PlotFrameStrings.FormMarginLeft, mm, f => f with { MarginLeftMm = mm }),
        MarginSide.Top => Format(PlotFrameStrings.FormMarginTop, mm, f => f with { MarginTopMm = mm }),
        MarginSide.Right => Format(PlotFrameStrings.FormMarginRight, mm, f => f with { MarginRightMm = mm }),
        _ => Format(PlotFrameStrings.FormMarginBottom, mm, f => f with { MarginBottomMm = mm }),
    };

    public static IFrameEdit Columns(int count) => Grid(PlotFrameStrings.FormZoneColumns, count, g => g with { Columns = count });

    public static IFrameEdit Rows(int count) => Grid(PlotFrameStrings.FormZoneRows, count, g => g with { Rows = count });

    public static IFrameEdit Strip(double mm) => Grid(PlotFrameStrings.FormStrip, mm, g => g with { StripWidthMm = mm });

    /// <summary>The display name in a language; empty takes the name away.</summary>
    public static IFrameEdit Name(string language, string label, string text) => new FrameEdit(Describe(label, text), frame =>
    {
        var names = frame.Names.Where(n => n.Key != language).ToList();
        if (!string.IsNullOrWhiteSpace(text))
        {
            names.Add(new KeyValuePair<string, string>(language, text.Trim()));
        }

        return frame with { Names = ValueDictionary.Create(names) };
    });

    public static IFrameEdit Description(string text) =>
        new FrameEdit(Describe(PlotFrameStrings.FormDescription, text), frame => frame with { Description = text.Trim() });

    /// <summary>The elements of a plot frame and their named edits.</summary>
    public static ElementList<PlotFrame> Elements { get; } = new(f => f.Elements, (f, elements) => f with { Elements = elements });

    private static FrameEdit Format(string label, double value, Func<PageFormat, PageFormat> change) =>
        new(Describe(label, value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)), frame => frame with { Format = change(frame.Format) });

    private static FrameEdit Grid<T>(string label, T value, Func<ReferenceGrid, ReferenceGrid> change) =>
        new(Describe(label, Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty), frame => frame with { Format = frame.Format with { Grid = change(frame.Format.Grid) } });
}
