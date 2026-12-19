// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.Modules.Library.Frames;
using Dcad.Sdk.Library;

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

    /// <summary>
    /// CR-35 step 7: a copy of a library title block placed in the frame - in the lower right corner of the drawing area, above the
    /// blocks already there (a revision history on top of the title block).
    /// </summary>
    public static IFrameEdit AddTitleBlock(TitleBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        var copy = block with { SourceLibrary = null };
        return new FrameEdit(PlotFrameStrings.Format(PlotFrameStrings.StepAddTitleBlock, block.Id), frame =>
        {
            var below = frame.TitleBlocks.Where(p => p.Corner == PlacementCorner.BottomRight).Sum(p => p.Block.HeightMm);
            return frame with { TitleBlocks = [.. frame.TitleBlocks, new TitleBlockPlacement { Block = copy, OffsetYMm = below }] };
        });
    }

    /// <summary>CR-36 d: a title block put where the user dropped it (<see cref="TitleBlockPlacing"/>).</summary>
    public static IFrameEdit AddTitleBlock(TitleBlockPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        var copy = placement with { Block = placement.Block with { SourceLibrary = null } };
        return new FrameEdit(PlotFrameStrings.Format(PlotFrameStrings.StepAddTitleBlock, copy.Block.Id), frame => frame with { TitleBlocks = [.. frame.TitleBlocks, copy] });
    }

    /// <summary>CR-36 d: every placement of one of the blocks <paramref name="ids"/> draws <paramref name="block"/> from now on (it was edited);
    /// where it sits stays.</summary>
    public static IFrameEdit ReplaceTitleBlock(IReadOnlyCollection<string> ids, TitleBlock block)
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(block);
        var copy = block with { SourceLibrary = null };
        return new FrameEdit(PlotFrameStrings.Format(PlotFrameStrings.StepEditTitleBlock, copy.Id), frame => frame with
        {
            TitleBlocks = [.. frame.TitleBlocks.Select(p => ids.Contains(p.Block.Id) ? p with { Block = copy } : p)],
        });
    }

    /// <summary>The placements at <paramref name="indexes"/> taken away.</summary>
    public static IFrameEdit RemoveTitleBlocks(string description, IReadOnlyCollection<int> indexes) =>
        new FrameEdit(description, frame => frame with { TitleBlocks = [.. frame.TitleBlocks.Where((_, i) => !indexes.Contains(i))] });

    /// <summary>The placements at <paramref name="indexes"/> moved on the paper; their offsets follow, measured from their own corner.</summary>
    public static IFrameEdit MoveTitleBlocks(string description, IReadOnlyCollection<int> indexes, Point2 by) =>
        new FrameEdit(description, frame => frame with
        {
            TitleBlocks = [.. frame.TitleBlocks.Select((p, i) => indexes.Contains(i) ? Moved(frame, p, by) : p)],
        });

    /// <summary>The corner a placement sits against; its offsets stay, so it goes to the other corner.</summary>
    public static IFrameEdit TitleBlockCorner(int index, PlacementCorner corner, string cornerName) =>
        new FrameEdit(Describe(PlotFrameStrings.FieldCorner, cornerName), frame => WithPlacement(frame, index, p => p with { Corner = corner }));

    /// <summary>
    /// Every placement whose block the library holds differently (or only <paramref name="index"/>) takes the library's copy - the
    /// frame's copy is the one drawn until this is asked for (CR-35 decision 5).
    /// </summary>
    public static IFrameEdit UpdateTitleBlocks(IReadOnlyList<TitleBlock> library, int? index = null)
    {
        ArgumentNullException.ThrowIfNull(library);
        return new FrameEdit(PlotFrameStrings.StepUpdateTitleBlocks, frame => frame with
        {
            TitleBlocks = [.. frame.TitleBlocks.Select((p, i) => (index is null || index == i) && PlotFrameCatalog.NewerBlock(p.Block, library) is { } newer ? p with { Block = newer } : p)],
        });
    }

    /// <summary>The placements whose block the library holds differently.</summary>
    public static IReadOnlyList<int> Outdated(PlotFrame frame, IReadOnlyList<TitleBlock> library)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(library);
        return [.. frame.TitleBlocks.Select((p, i) => (p, i)).Where(x => PlotFrameCatalog.NewerBlock(x.p.Block, library) is not null).Select(x => x.i)];
    }

    /// <summary>The frame with the placement at <paramref name="index"/> changed; the frame itself for an index it lacks.</summary>
    public static PlotFrame WithPlacement(PlotFrame frame, int index, Func<TitleBlockPlacement, TitleBlockPlacement> change)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(change);
        return index < 0 || index >= frame.TitleBlocks.Count ? frame : frame with { TitleBlocks = [.. frame.TitleBlocks.Select((p, i) => i == index ? change(p) : p)] };
    }

    private static TitleBlockPlacement Moved(PlotFrame frame, TitleBlockPlacement placement, Point2 by)
    {
        var box = frame.BoundsOf(placement);
        return frame.PlacedAt(placement, new Point2(box.MinX + by.X, box.MinY + by.Y));
    }

    /// <summary>The elements of a plot frame and their named edits.</summary>
    public static ElementList<PlotFrame> Elements { get; } = new(f => f.Elements, (f, elements) => f with { Elements = elements });

    private static FrameEdit Format(string label, double value, Func<PageFormat, PageFormat> change) =>
        new(Describe(label, value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)), frame => frame with { Format = change(frame.Format) });

    private static FrameEdit Grid<T>(string label, T value, Func<ReferenceGrid, ReferenceGrid> change) =>
        new(Describe(label, Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty), frame => frame with { Format = frame.Format with { Grid = change(frame.Format.Grid) } });
}
