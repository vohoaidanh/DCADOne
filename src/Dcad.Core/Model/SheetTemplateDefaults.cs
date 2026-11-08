// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>Default templates: ISO 216 sizes, ISO 5457 zones (50 mm), ISO 7200 title block fields (TB-01).</summary>
public static class SheetTemplateDefaults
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

    public static ValueList<string> Iso7200Fields { get; } =
    [
        "LegalOwner", "Title", "DocumentNumber", "Revision", "SheetNumber", "DateOfIssue",
        "CreatedBy", "CheckedBy", "ApprovedBy", "Language", "DocumentType",
    ];

    public static ValueDictionary<string, SheetTemplate> All { get; } = ValueDictionary.FromValues(
        [
            Landscape(A4LandscapeId, "A4", 297, 210, 6, 4),
            Landscape(A3LandscapeId, "A3", 420, 297, 8, 6),
            Landscape(A2LandscapeId, "A2", 594, 420, 12, 8),
            Landscape(A1LandscapeId, "A1", 841, 594, 16, 12),
        ],
        t => t.Id);

    /// <summary>All shipped templates available to be added to projects (TB-01).</summary>
    public static ValueDictionary<string, SheetTemplate> Shipped { get; } = ValueDictionary.FromValues(
        [
            Landscape(A4LandscapeId, "A4", 297, 210, 6, 4, tbWidth: 180, tbHeight: 35),
            Landscape(A3LandscapeId, "A3", 420, 297, 8, 6),
            Landscape(A2LandscapeId, "A2", 594, 420, 12, 8),
            Landscape(A1LandscapeId, "A1", 841, 594, 16, 12),
            Portrait(A4PortraitId, "A4", 210, 297, 6, 8, tbWidth: 175, tbHeight: 35),
            Landscape(A3LandscapePlainId, "A3", 420, 297, 8, 6, hasTitleBlock: false),
            // dcad/ aliases per TB-01
            Landscape(DcadA3LandscapeId, "A3", 420, 297, 10, 6),
            Landscape(DcadA4LandscapeId, "A4", 297, 210, 8, 5, tbWidth: 180, tbHeight: 35),
            Portrait(DcadA4PortraitId, "A4", 210, 297, 6, 8, tbWidth: 175, tbHeight: 35),
            Landscape(DcadA2LandscapeId, "A2", 594, 420, 12, 8),
            Landscape(DcadA3LandscapePlainId, "A3", 420, 297, 10, 6, hasTitleBlock: false),
        ],
        t => t.Id);

    private static SheetTemplate Landscape(
        string id,
        string paper,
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
            Paper = paper,
            Orientation = PaperOrientation.Landscape,
            WidthMm = width,
            HeightMm = height,
            ZoneColumns = columns,
            ZoneRows = rows,
            TitleBlockFields = hasTitleBlock ? Iso7200Fields : [],
            HasTitleBlock = hasTitleBlock,
            TitleBlockWidthMm = tbWidth,
            TitleBlockHeightMm = tbHeight,
        };

    private static SheetTemplate Portrait(
        string id,
        string paper,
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
            Paper = paper,
            Orientation = PaperOrientation.Portrait,
            WidthMm = width,
            HeightMm = height,
            ZoneColumns = columns,
            ZoneRows = rows,
            TitleBlockFields = hasTitleBlock ? Iso7200Fields : [],
            HasTitleBlock = hasTitleBlock,
            TitleBlockWidthMm = tbWidth,
            TitleBlockHeightMm = tbHeight,
        };
}
