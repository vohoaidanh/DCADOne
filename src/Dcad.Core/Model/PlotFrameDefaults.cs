// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>Default plot frames: ISO 216 sizes, ISO 5457 zones, the ISO 7200 title block (TB-01).</summary>
public static class PlotFrameDefaults
{
    public const string A4LandscapeId = "A4-landscape";
    public const string A3LandscapeId = "A3-landscape";
    public const string A2LandscapeId = "A2-landscape";
    public const string A1LandscapeId = "A1-landscape";
    public const string A4PortraitId = "A4-portrait";
    public const string A3LandscapePlainId = "A3-landscape-plain";

    public const string DcadA3LandscapeId = "dcad/a3-landscape";
    public const string DcadA4LandscapeId = "dcad/a4-landscape";
    public const string DcadA4PortraitId = "dcad/a4-portrait";
    public const string DcadA2LandscapeId = "dcad/a2-landscape";
    public const string DcadA3LandscapePlainId = "dcad/a3-landscape-plain";

    /// <summary>TB-10: the cover page frame - the project's name, description and data, the revision history and the title block.</summary>
    public const string DcadA3CoverId = "dcad/a3-cover";

    public static ValueList<string> Iso7200Fields => StandardTitleBlock.Fields;

    public static ValueDictionary<string, PlotFrame> All { get; } = ValueDictionary.FromValues(
        [
            Make(A4LandscapeId, "A4", PaperOrientation.Landscape, 297, 210, 6, 4),
            Make(A3LandscapeId, "A3", PaperOrientation.Landscape, 420, 297, 8, 6),
            Make(A2LandscapeId, "A2", PaperOrientation.Landscape, 594, 420, 12, 8),
            Make(A1LandscapeId, "A1", PaperOrientation.Landscape, 841, 594, 16, 12),
        ],
        t => t.Id);

    /// <summary>All shipped plot frames available to be added to projects (TB-01).</summary>
    public static ValueDictionary<string, PlotFrame> Shipped { get; } = ValueDictionary.FromValues(
        [
            Make(A4LandscapeId, "A4", PaperOrientation.Landscape, 297, 210, 6, 4, tbWidth: 180, tbHeight: 35),
            Make(A3LandscapeId, "A3", PaperOrientation.Landscape, 420, 297, 8, 6),
            Make(A2LandscapeId, "A2", PaperOrientation.Landscape, 594, 420, 12, 8),
            Make(A1LandscapeId, "A1", PaperOrientation.Landscape, 841, 594, 16, 12),
            Make(A4PortraitId, "A4", PaperOrientation.Portrait, 210, 297, 6, 8, tbWidth: 175, tbHeight: 35),
            Make(A3LandscapePlainId, "A3", PaperOrientation.Landscape, 420, 297, 8, 6, hasTitleBlock: false),
            // dcad/ aliases per TB-01
            Make(DcadA3LandscapeId, "A3", PaperOrientation.Landscape, 420, 297, 10, 6),
            Make(DcadA4LandscapeId, "A4", PaperOrientation.Landscape, 297, 210, 8, 5, tbWidth: 180, tbHeight: 35),
            Make(DcadA4PortraitId, "A4", PaperOrientation.Portrait, 210, 297, 6, 8, tbWidth: 175, tbHeight: 35),
            Make(DcadA2LandscapeId, "A2", PaperOrientation.Landscape, 594, 420, 12, 8),
            Make(DcadA3LandscapePlainId, "A3", PaperOrientation.Landscape, 420, 297, 10, 6, hasTitleBlock: false),
            Cover(),
        ],
        t => t.Id);

    /// <summary>TB-10: an A3 cover - every text an expression, so the cover follows the project (PG-14).</summary>
    private static PlotFrame Cover()
    {
        var frame = Make(DcadA3CoverId, "A3", PaperOrientation.Landscape, 420, 297, 10, 6);
        var history = new TitleBlockPlacement { Block = RevisionHistoryBlock.Create(5), OffsetYMm = frame.TitleBlocks[0].Block.HeightMm };
        List<FrameElement> elements =
        [
            new TextElement { Id = "cover-name", X = 210, Y = 220, Text = "{Project.Name}", Anchor = TextAnchor.Center, HeightMm = 12, MaxWidthMm = 340 },
            new TextElement { Id = "cover-description", X = 210, Y = 200, Text = "{Project.Description}", Anchor = TextAnchor.Center, HeightMm = 5, MaxWidthMm = 340 },
            new LineElement { Id = "cover-rule", X1 = 70, Y1 = 188, X2 = 350, Y2 = 188, Pen = FramePen.Medium },
        ];
        (string Caption, string Value)[] rows =
        [
            ("{caption.Company}", "{Company}"), ("{caption.Customer}", "{Customer}"), ("{caption.Vehicle}", "{Vehicle}"),
            ("{caption.DocumentNumber}", "{Project.Number}"), ("{caption.ProjectAuthor}", "{Author}"), ("{caption.Date}", "{Date}"),
        ];
        for (var i = 0; i < rows.Length; i++)
        {
            var y = 172 - (i * 9);
            elements.Add(new TextElement { Id = $"cover-caption-{i}", X = 120, Y = y, Text = rows[i].Caption, Anchor = TextAnchor.MiddleLeft, HeightMm = 3.5, Role = PenRole.Caption });
            elements.Add(new TextElement { Id = $"cover-value-{i}", X = 190, Y = y, Text = rows[i].Value, Anchor = TextAnchor.MiddleLeft, HeightMm = 4, MaxWidthMm = 160 });
        }

        return frame with { TitleBlocks = [.. frame.TitleBlocks, history], Elements = [.. elements] };
    }

    private static PlotFrame Make(
        string id,
        string paper,
        PaperOrientation orientation,
        double width,
        double height,
        int columns,
        int rows,
        bool hasTitleBlock = true,
        double tbWidth = 180,
        double tbHeight = 40) =>
        new()
        {
            Id = id,
            Format = new PageFormat
            {
                Paper = paper,
                Orientation = orientation,
                WidthMm = width,
                HeightMm = height,
                Grid = new ReferenceGrid { Columns = columns, Rows = rows },
            },
            TitleBlocks = hasTitleBlock ? [new TitleBlockPlacement { Block = StandardTitleBlock.Create(tbWidth, tbHeight) }] : [],
        };
}
