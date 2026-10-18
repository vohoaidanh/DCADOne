// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>Default templates: ISO 216 landscape sizes, ISO 5457 zones (50 mm), ISO 7200 title block fields.</summary>
public static class SheetTemplateDefaults
{
    public const string A4LandscapeId = "A4-landscape";
    public const string A3LandscapeId = "A3-landscape";
    public const string A2LandscapeId = "A2-landscape";
    public const string A1LandscapeId = "A1-landscape";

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

    private static SheetTemplate Landscape(string id, string paper, double width, double height, int columns, int rows) =>
        new()
        {
            Id = id,
            Paper = paper,
            Orientation = PaperOrientation.Landscape,
            WidthMm = width,
            HeightMm = height,
            ZoneColumns = columns,
            ZoneRows = rows,
            TitleBlockFields = Iso7200Fields,
        };
}
